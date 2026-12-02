// 게임 흐름 이벤트의 처리를 모두 이 파일에 둔다. 이벤트가 무엇을 바꾸는지는 이 파일만 보면 알 수 있어야 한다.
//
// 규칙
// - 처리 메서드는 private void Handle(이벤트타입 e) 형태로 쓴다. GameFlowSystem이 Main.Awake 초기화 때 리플렉션으로 연결한다.
// - 이벤트 타입 하나에 Handle 메서드 하나. 처리 메서드가 없는 이벤트는 초기화 때 오류 로그로 알린다.
// - 처리 중에는 새 이벤트를 발행하지 않는다. GameFlowSystem.Enqueue가 거부한다.
//   이어지는 일이 필요하면 상태만 바꾸고, 다음 이벤트는 하위 객체(RunFlow, WitchHouse, TransitionFlow)의 Tick이 발행하게 한다.
// - 여러 Handle에서 같이 쓰는 처리는 이 파일 아래쪽의 private 메서드로 둔다.
//
// 클래스 이름이 EventHandler가 아닌 이유: System.EventHandler와 이름이 겹쳐 using System이 있는 파일에서 모호해진다.
public sealed class FlowEventHandler
{
    private readonly GameFlowSystem _flow;

    public FlowEventHandler(GameFlowSystem flow)
    {
        _flow = flow;
    }

    private RunFlow Run => _flow.Run;

    // 런을 처음부터 시작한다. 프랍 변신은 다음 단계를 만들 때 되돌린다.
    private void Handle(RunStartRequestedEvent e)
    {
        Run.StageIndex = 0;
        Run.ResetAppearanceOnLoad = true;
        BeginTransition();
    }

    // 화면이 가려진 동안 이전 단계를 정리하고 다음 단계를 만든다.
    // 일반 진행은 미니게임 하나를 전체 화면으로, 마녀의 집은 세 미니게임을 3분할로 놓는다.
    private void Handle(TransitionCoveredEvent e)
    {
        if (_flow.Phase != GamePhase.Transitioning) return;

        ClearStage();

        if (Run.ResetAppearanceOnLoad)
        {
            Run.ResetAppearanceOnLoad = false;
            Main.Instance.Units.ResetAppearance();
        }

        if (!Run.IsBoss)
        {
            if (!SpawnSlot(Run.StageIndex, 0, false, out StageInfo info)) return;

            Main.Instance.Camera.ShowSingle(info.View, info.Origin);
            _flow.Stages.Log((Run.StageIndex + 1) + "번째 미니게임: " + info.Name);
            return;
        }

        CameraViewType[] views = new CameraViewType[RunFlow.MinigameCount];
        WorldPosition[] origins = new WorldPosition[RunFlow.MinigameCount];
        for (int i = 0; i < RunFlow.MinigameCount; i++)
        {
            if (!SpawnSlot(i, i, true, out StageInfo info)) return;

            views[i] = info.View;
            origins[i] = info.Origin;
        }

        Main.Instance.Camera.ShowSplit(views, origins);
        _flow.Stages.Log("마녀의 집: " + _flow.Witch.Duration + "초 버티기");
    }

    // 컷씬이 열리면 게임플레이를 시작한다. 마녀의 집은 마녀가 첫 칸을 가리키며 시작한다.
    private void Handle(TransitionOpenedEvent e)
    {
        if (_flow.Phase != GamePhase.Transitioning) return;

        if (Run.SlotCount != Run.ExpectedSlotCount)
        {
            _flow.Stages.LogError("미니게임을 배치하지 못해 진행을 멈춥니다.");
            _flow.Phase = GamePhase.Ready;
            return;
        }

        if (Run.IsBoss)
        {
            _flow.Witch.Begin();
            PointWitch(_flow.Witch.PickTarget(-1));
        }
        else
        {
            Run.ActiveSlot = 0;
        }

        _flow.Phase = GamePhase.Playing;
    }

    // 입력을 받는 미니게임의 결과만 처리한다.
    private void Handle(MinigameFinishedEvent e)
    {
        if (!_flow.IsPlaying || e.Slot != Run.ActiveSlot) return;

        FinishMinigame(e.Result);
    }

    private void Handle(DebugMinigameResultEvent e)
    {
        if (!_flow.IsPlaying || Run.ActiveSlot < 0) return;

        FinishMinigame(e.Result);
    }

    // 마녀가 가리킨 칸으로 입력과 진행을 옮긴다.
    private void Handle(WitchPointedEvent e)
    {
        if (!_flow.IsPlaying || !Run.IsBoss) return;

        PointWitch(e.Slot);
    }

    // 마녀의 집을 버텼다. 런을 마치고 처음으로 돌아간다.
    private void Handle(BossTimeUpEvent e)
    {
        if (!_flow.IsPlaying || !Run.IsBoss) return;

        _flow.Stages.Log("마녀의 집 승리. 처음으로 돌아갑니다");
        Run.StageIndex = 0;
        Run.ResetAppearanceOnLoad = true;
        BeginTransition();
    }

    // 입력을 받는 칸의 유닛과 규칙에만 전달한다.
    private void Handle(PlayerInteractedEvent e)
    {
        int slot = Run.ActiveSlot;
        if (!_flow.IsPlaying || slot < 0) return;

        Main.Instance.Units.Interact(slot, e.PlayerIndex);
        Run.Interact(slot, e.PlayerIndex);
    }

    // ---- 공통 처리 ----

    // 미니게임 성공: 다음 미니게임으로. 마녀의 집에서는 그 칸만 다시 시작한다.
    // 미니게임 패배: 프랍으로 바뀌고 다음 미니게임으로. 마녀의 집에서는 마녀의 집 처음부터.
    private void FinishMinigame(MinigameResult result)
    {
        int slot = Run.ActiveSlot;

        if (result == MinigameResult.Success)
        {
            if (Run.IsBoss)
            {
                Run.RestartRule(slot);
                return;
            }

            _flow.Stages.Log((Run.StageIndex + 1) + "번째 미니게임 성공");
            Run.StageIndex++;
            BeginTransition();
            return;
        }

        if (result == MinigameResult.Failure)
        {
            _flow.Stages.Log(Run.IsBoss ? "마녀의 집 패배. 처음부터 다시" : (Run.StageIndex + 1) + "번째 미니게임 패배");
            TransformPlayers(slot);

            if (!Run.IsBoss) Run.StageIndex++;
            BeginTransition();
        }
    }

    // 게임플레이를 멈추고 컷씬을 시작한다. 이후는 TransitionCovered, TransitionOpened 이벤트가 이어 간다.
    private void BeginTransition()
    {
        _flow.Witch.Stop();
        Run.ActiveSlot = -1;
        _flow.Phase = GamePhase.Transitioning;
        _flow.Transition.Play();
    }

    private bool SpawnSlot(int minigameIndex, int slot, bool bossMode, out StageInfo info)
    {
        info = _flow.Stages.Spawn(minigameIndex, slot);
        if (!info.IsValid) return false;

        Main.Instance.Units.SpawnPlayers(slot, info.Spawns);
        Run.AddSlot(info, bossMode);
        return true;
    }

    private void ClearStage()
    {
        Main.Instance.Units.DespawnAll();
        _flow.Stages.DespawnAll();
        Run.Clear();
    }

    private void PointWitch(int slot)
    {
        Main.Instance.Input.ClearGameplay();
        Run.ActiveSlot = slot;
        Main.Instance.Camera.Highlight(slot);
        _flow.Stages.Log("마녀가 " + (slot + 1) + "번 칸을 가리킵니다");
    }

    // 두 플레이어가 각자 그 칸의 변신 가능한 프랍 중 하나로 바뀐다. 런이 끝날 때까지 유지된다.
    private void TransformPlayers(int slot)
    {
        System.Collections.Generic.List<string> keys = _flow.Stages.GetTransformablePropKeys(slot);
        if (keys.Count == 0) return;

        GameUnitSystem units = Main.Instance.Units;
        for (int i = 0; i < units.PlayerCount; i++)
        {
            units.TransformInto(i, keys[_flow.Random.Next(keys.Count)]);
        }
    }
}
