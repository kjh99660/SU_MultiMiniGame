// 게임 흐름 이벤트의 처리를 모두 이 파일에 둔다. 이벤트가 무엇을 바꾸는지는 이 파일만 보면 알 수 있어야 한다.
//
// 규칙
// - 처리 메서드는 private void Handle(이벤트타입 e) 형태로 쓴다. GameFlowSystem이 Main.Awake 초기화 때 리플렉션으로 연결한다.
// - 이벤트 타입 하나에 Handle 메서드 하나. 처리 메서드가 없는 이벤트는 초기화 때 오류 로그로 알린다.
// - 처리 중에는 새 이벤트를 발행하지 않는다. GameFlowSystem.Enqueue가 거부한다.
//   이어지는 일이 필요하면 상태만 바꾸고, 다음 이벤트는 하위 객체(RunFlow, WitchHouse, TransitionFlow, SequenceFlow)의 Tick이 발행하게 한다.
// - 여러 Handle에서 같이 쓰는 처리는 이 파일 아래쪽의 private 메서드로 둔다.
//
// 캠페인 흐름 (프로토타입 HTML 기준)
// 미친 폭주 광차 → 대장간 → 지하 감옥 → 마녀의 회전 결계
// - 방 시작: 소개 카드 → 3·2·1(1.2초) → 탑승!/시작!
// - 방 성공: 두 플레이어 강화 +1(최대 3) → 승리 변신(무작위 한 명을 그 방의 프랍으로, 강화 유지) → 다음 방
// - 방 패배(시간 초과 포함): 마녀가 방별 일정(FormCatalog.Failures)에서 바꿀 수 있는 첫 형태로 한 명을 바꾼다(강화 0) → 다음 방
// - 시작: 인트로 컷씬(CutsceneFlow) → 첫 방
// - 마녀의 회전 결계: 지금 형태로 판정한다. 승리하면 원래 모습으로 → 아웃트로 컷씬 → 인트로부터 새 캠페인
// - 마녀의 회전 결계 패배: 패배 장면 → 「결계 재도전」(형태와 강화 유지) 또는 「처음부터 다시」(방별 패배 횟수 유지)
//
// 아케이드 흐름 (GameMode.Arcade, 진행 규칙은 ArcadeFlow)
// - 시작: 원정 준비 → 컷씬 → 관문(또는 최종전) 배치 → ArcadeFlow가 소개, 카운트다운, 플레이, 결과
// - 관문 결과(MinigameFinished)는 ArcadeFlow.CloseResult로 넘긴다. 돌파 보상, 상점, 이벤트, 재도전은 ArcadeFlow가 진행한다.
// - 다음 관문이 필요하면 ArcadeRoomRequested → 컷씬
//
// 클래스 이름이 EventHandler가 아닌 이유: System.EventHandler와 이름이 겹쳐 using System이 있는 파일에서 모호해진다.
public sealed class FlowEventHandler
{
    private static readonly string[][] WitchLines =
    {
        new[] { "너무 쉬운가?", "다른 게임으로!" },
        new[] { "제법인데? 그럼 이건 어때?", "리버스 인외!" }
    };

    private readonly GameFlowSystem _flow;

    public FlowEventHandler(GameFlowSystem flow)
    {
        _flow = flow;
    }

    private RunFlow Run => _flow.Run;
    private static UIFeed Feed => Main.Instance.UI.Feed;

    // 게임을 처음부터 시작한다. 형태와 강화는 기본으로 되돌린다. 모드는 이때 Main에서 읽는다.
    private void Handle(RunStartRequestedEvent e)
    {
        _flow.Mode = Main.Instance.Mode;
        Main.Instance.Data.ResetPlayers();
        Feed.Clear();
        if (_flow.Mode == GameMode.Arcade)
        {
            Run.StageIndex = 0;
            _flow.Arcade.Start(_flow.Random);
            _flow.Stages.Log("아케이드 원정 시작 · " + _flow.Arcade.Route[0].Name + " → " + _flow.Arcade.Route[1].Name + " → " + _flow.Arcade.Route[2].Name + " → 마녀의 역류");
            BeginCutscene(CutsceneKind.Intro);
            return;
        }

        if (!e.KeepLosses) Run.ResetLosses();
        Run.StageIndex = 0;
        // 프로토타입처럼 원정을 새로 시작할 때는 인트로부터(결계 패배 뒤 「처음부터 다시」는 인트로 없이 바로)
        if (e.KeepLosses) BeginTransition();
        else BeginCutscene(CutsceneKind.Intro);
    }

    // 인트로가 끝나면 첫 방(아케이드는 첫 관문)으로, 아웃트로가 끝나면 새 원정(인트로부터)으로
    private void Handle(CutsceneFinishedEvent e)
    {
        if (_flow.Phase != GamePhase.Cutscene) return;

        if (e.Kind == CutsceneKind.Intro)
        {
            BeginTransition();
            return;
        }

        Main.Instance.Data.ResetPlayers();
        Run.ResetLosses();
        Run.StageIndex = 0;
        if (_flow.Mode == GameMode.Arcade) _flow.Arcade.Start(_flow.Random);
        BeginCutscene(CutsceneKind.Intro);
    }

    // 화면이 가려진 동안 이전 단계를 정리하고 다음 단계를 만든다.
    // 방은 맵 하나를 전체 화면으로, 마녀의 회전 결계는 세 구역을 만들고 정면 구역만 비춘다.
    private void Handle(TransitionCoveredEvent e)
    {
        if (_flow.Phase != GamePhase.Transitioning) return;

        ClearStage();

        if (_flow.Mode == GameMode.Arcade)
        {
            ArcadeFlow arcade = _flow.Arcade;
            StageInfo stage = _flow.Stages.Spawn(arcade.IsBoss ? ArcadeFlow.BossRoom : ArcadeFlow.StageRoom, 0);
            if (!stage.IsValid) return;

            Main.Instance.Units.SpawnPlayers(0);
            Run.AddSlot(arcade.CreateRule(), stage);
            Main.Instance.Camera.ShowSingle(stage.View, stage.Origin, stage.Sky);
            Main.Instance.Audio.PlayMusic(arcade.IsBoss ? MusicTrack.Battle : MusicTrack.Castle);
            return;
        }

        Main.Instance.Audio.PlayMusic(Run.IsBoss ? MusicTrack.Battle : MusicTrack.Castle);
        if (!Run.IsBoss)
        {
            RuleContext context = CreateContext(RunFlow.RoomNeeded, false, Main.Instance.Data.GetFormIds());
            if (!SpawnSlot(Run.StageIndex, 0, 0, context, out StageInfo info)) return;

            Run.TimeLeft = Run.GetRule(0).Duration;
            Main.Instance.Camera.ShowSingle(info.View, info.Origin, info.Sky);
            ShowBrief((Run.StageIndex + 1) + "번째 방 · " + Run.TimeLeft.ToString("0") + "초 · SPACE 또는 ENTER로 시작", Run.GetRule(0), 8f);
            _flow.Stages.Log((Run.StageIndex + 1) + "번째 방: " + Run.GetRule(0).Name + " · " + Run.TimeLeft + "초");
            return;
        }

        // 결계 구역은 지금 형태와 강화 레벨로 판정한다(새 시안). 저주를 받으면 ApplyForms로 바꾼다.
        string[] forms = Main.Instance.Data.GetFormIds();
        for (int i = 0; i < RunFlow.RoomCount; i++)
        {
            RuleContext context = CreateContext(RunFlow.BossNeeded, true, forms);
            if (!SpawnSlot(i, i, _flow.Witch.PickMode(i), context, out _)) return;
        }

        StageInfo front = Run.GetStage(0);
        Main.Instance.Camera.ShowSingle(front.View, front.Origin, front.Sky);
        _flow.Stages.Log("마녀의 회전 결계: " + WitchHouse.Duration + "초 안에 구역마다 " + RunFlow.BossNeeded + "번씩 성공하기");
    }

    // 컷씬이 열리면 게임플레이를 시작한다. 마녀의 회전 결계는 정면 구역 카운트다운부터 시작한다.
    private void Handle(TransitionOpenedEvent e)
    {
        if (_flow.Phase != GamePhase.Transitioning) return;

        if (Run.SlotCount != Run.ExpectedSlotCount)
        {
            _flow.Stages.LogError("미니게임을 배치하지 못해 진행을 멈춥니다.");
            _flow.Phase = GamePhase.Ready;
            return;
        }

        _flow.Phase = GamePhase.Playing;
        if (_flow.Mode == GameMode.Arcade)
        {
            Run.ActiveSlot = -1;
            _flow.Arcade.BeginRoom(_flow);
            return;
        }

        Run.ActiveSlot = 0;
        if (Run.IsBoss)
        {
            // 결계 전경 연출이 끝난 뒤에 첫 구역 설명을 띄운다.
            ShowBrief("마녀의 회전 결계 · " + WitchHouse.Duration.ToString("0") + "초 안에 구역마다 " + RunFlow.BossNeeded + "번 · 정면 구역", Run.GetRule(0), 3.2f);
            _flow.Witch.Begin();
            Main.Instance.Audio.Play(SoundId.Boss);
            return;
        }

        // 방은 소개 카드를 본 뒤 시작한다(GameFlowSystem.TickBrief).
        Run.Briefing = true;
        Run.BriefAge = 0f;
        Run.OpeningLeft = 0f;
    }

    // 방 결과: 성공은 강화 연출, 패배는 마녀의 변신 연출로 이어진다.
    private void Handle(MinigameFinishedEvent e)
    {
        if (!_flow.IsPlaying) return;

        if (_flow.Mode == GameMode.Arcade)
        {
            _flow.Arcade.CloseResult(e.Result);
            return;
        }

        if (Run.IsBoss) return;

        FinishRoom(e.Result);
    }

    private void Handle(DebugMinigameResultEvent e)
    {
        if (!_flow.IsPlaying) return;

        if (_flow.Mode == GameMode.Arcade) _flow.Arcade.Force(e.Result);
        else if (Run.IsBoss) _flow.Witch.Force(e.Result);
        else FinishRoom(e.Result);
    }

    // 연출이 형태를 바꿀 시점
    private void Handle(SequenceBoundEvent e)
    {
        if (_flow.Phase != GamePhase.Sequence) return;

        GameDataSystem data = Main.Instance.Data;
        if (e.Kind == SequenceKind.Upgrade)
        {
            for (int i = 0; i < data.Players.Length; i++) data.Players[i].Upgrade();
            _flow.Stages.Log("강화! 1P +" + data.Players[0].Level + " · 2P +" + data.Players[1].Level);
            Feed.ShowBanner("강화!  1P +" + data.Players[0].Level + "  ·  2P +" + data.Players[1].Level, BannerTone.Good, 1.3f);
            return;
        }

        if ((e.Kind == SequenceKind.FailureSpell || e.Kind == SequenceKind.VictorySpell) && Run.PendingPlayer >= 0)
        {
            data.Players[Run.PendingPlayer].SetForm(Run.PendingForm, e.Kind == SequenceKind.VictorySpell);
            Main.Instance.Units.RefreshAppearance();
            _flow.Stages.Log("리버스 인외! " + (Run.PendingPlayer + 1) + "P가 " + data.Players[Run.PendingPlayer].Form.Name + "(으)로 바뀌었어요");
            Feed.ShowBanner((Run.PendingPlayer + 1) + "P가 " + data.Players[Run.PendingPlayer].Form.Name + "(으)로!", BannerTone.Witch, 1.6f);
            Run.PendingPlayer = -1;
            Run.PendingForm = null;
        }
    }

    // 연출이 끝나면 다음 단계로
    private void Handle(SequenceFinishedEvent e)
    {
        if (_flow.Phase != GamePhase.Sequence) return;

        switch (e.Kind)
        {
            case SequenceKind.Upgrade:
                if (BeginVictorySpell()) return;
                Run.StageIndex++;
                BeginTransition();
                return;

            case SequenceKind.VictorySpell:
            case SequenceKind.FailureSpell:
                Run.StageIndex++;
                BeginTransition();
                return;

            case SequenceKind.Defeat:
                if (e.Choice == 0)
                {
                    // 결계 재도전: 형태와 강화를 그대로 두고 마녀의 회전 결계만 다시
                    BeginTransition();
                    return;
                }

                RestartCampaign(true);
                return;
        }
    }

    // 결계가 돌아 새 구역이 정면에 왔다. 입력과 카메라를 그 구역으로 옮긴다.
    private void Handle(WitchSectorEnteredEvent e)
    {
        if (!_flow.IsPlaying || !Run.IsBoss) return;

        Main.Instance.Input.ClearGameplay();
        Run.ActiveSlot = e.Sector;
        StageInfo stage = Run.GetStage(e.Sector);
        Main.Instance.Camera.ShowSingle(stage.View, stage.Origin, stage.Sky);
        ShowBrief("정면 구역 · " + RunFlow.StageNames[e.Sector], Run.GetRule(e.Sector), 3f);
        _flow.Stages.Log("정면 구역: " + RunFlow.StageNames[e.Sector] + " · " + _flow.Witch.Status(Run));
    }

    // 마녀의 대사. 표시 UI가 생기면 여기서 띄운다.
    private void Handle(WitchTalkEvent e)
    {
        if (!Run.IsBoss) return;

        _flow.Stages.Log("마녀: " + WitchLines[(int)e.Kind][e.Step]);
        Feed.Say("마녀", WitchLines[(int)e.Kind][e.Step], e.Step == 0 ? 1.8f : 1.3f);
        // 프로토타입은 음성 합성으로 대사를 읽고, 음성이 없으면 짧은 소리를 낸다. 명령(두 번째 줄)은 Cast 소리
        Main.Instance.Audio.Play(e.Step == 1 ? SoundId.WitchCast : SoundId.WitchTaunt);
    }

    // 저주가 걸렸다. 강화 레벨은 유지한다.
    private void Handle(WitchCurseBoundEvent e)
    {
        if (!Run.IsBoss || e.Player < 0 || string.IsNullOrEmpty(e.FormId)) return;

        PlayerData player = Main.Instance.Data.Players[e.Player];
        player.SetForm(e.FormId, true);
        Main.Instance.Units.RefreshAppearance();
        ApplyForms();
        Main.Instance.Units.SetMood(e.Player, FaceMood.Hurt, 1.6f);
        _flow.Stages.Log((e.Player + 1) + "P가 " + player.Form.Name + "(으)로 바뀌었어요 (강화 +" + player.Level + " 유지)");
        Feed.ShowBanner((e.Player + 1) + "P가 " + player.Form.Name + "(으)로!", BannerTone.Witch, 1.6f);
    }

    // 결계를 다 깼다: 두 사람이 원래 모습(검·지팡이)으로. 강화는 유지
    private void Handle(WitchFinaleBoundEvent e)
    {
        if (!Run.IsBoss) return;

        PlayerData[] players = Main.Instance.Data.Players;
        for (int i = 0; i < players.Length && i < FormCatalog.BaseForms.Length; i++) players[i].SetForm(FormCatalog.BaseForms[i].Id, true);
        Main.Instance.Units.RefreshAppearance();
        Main.Instance.Units.SetMood(-1, FaceMood.Normal, 0f);
        ApplyForms();
        _flow.Stages.Log("원래 모습으로! 1P 검 +" + players[0].Level + " · 2P 지팡이 +" + players[1].Level);
    }

    // 마녀의 회전 결계 결과
    private void Handle(BossFinishedEvent e)
    {
        if (!_flow.IsPlaying || !Run.IsBoss) return;

        _flow.Stages.Log(e.Won ? "결계 돌파!" : "시간 초과. 결계 돌파 실패");
        if (e.Won)
        {
            // 「결계 돌파!」 연출(WitchHouse 마지막)은 이미 끝났다. 아웃트로 컷씬으로
            Main.Instance.Audio.Play(SoundId.Win);
            BeginCutscene(CutsceneKind.Outro);
            return;
        }

        Main.Instance.Audio.Play(e.Won ? SoundId.Win : SoundId.Lose);
        Feed.HideIntro();
        Feed.ShowBanner(e.Won ? "결계 돌파!" : "시간 초과… 결계 돌파 실패", e.Won ? BannerTone.Good : BannerTone.Bad, 2.6f);
        if (e.Won) Feed.Flash(1f, 0.86f, 0.45f, 0.55f, 0.7f);
        else Feed.Flash(0.9f, 0.15f, 0.2f, 0.55f, 0.8f);
        if (!e.Won) Main.Instance.Units.SetMood(-1, FaceMood.Cry, 0f);
        BeginSequence(SequenceKind.Defeat);
    }

    // 아케이드: 다음 관문(재도전 포함)이나 최종전으로
    private void Handle(ArcadeRoomRequestedEvent e)
    {
        if (!_flow.IsPlaying || _flow.Mode != GameMode.Arcade) return;

        BeginTransition();
    }

    // ---- 공통 처리 ----

    private void FinishRoom(MinigameResult result)
    {
        if (result == MinigameResult.Success || result == MinigameResult.Failure)
        {
            bool won = result == MinigameResult.Success;
            Main.Instance.Audio.Play(won ? SoundId.Win : SoundId.Lose);
            Feed.HideIntro();
            Feed.ShowBanner(won ? "성공!" : "실패…", won ? BannerTone.Good : BannerTone.Bad, 1.6f);
            // 성공은 금빛, 실패는 붉은 번쩍임과 흔들림
            if (won) Feed.Flash(1f, 0.86f, 0.45f, 0.45f, 0.45f);
            else Feed.Flash(0.9f, 0.15f, 0.2f, 0.5f, 0.55f);
            Main.Instance.Units.Pulse(-1, !won);
            if (!won) Main.Instance.Units.SetMood(-1, FaceMood.Hurt, 1.2f);
        }

        if (result == MinigameResult.Success)
        {
            _flow.Stages.Log(RunFlow.StageNames[Run.StageIndex] + " 성공");
            BeginSequence(SequenceKind.Upgrade);
            return;
        }

        if (result != MinigameResult.Failure) return;

        int room = Run.StageIndex;
        string form = FormCatalog.PickFailureForm(room, Main.Instance.Data.GetFormIds(), Run.Losses[room], out int player);
        Run.Losses[room]++;
        if (player < 0)
        {
            // 바꿀 형태가 없으면 변신 없이 다음 방으로
            Run.StageIndex++;
            BeginTransition();
            return;
        }

        Run.PendingPlayer = player;
        Run.PendingForm = form;
        // 벌받을 사람은 아픈 표정(방이 바뀌어 유닛을 다시 만들 때까지)
        Main.Instance.Units.SetMood(player, FaceMood.Hurt, 0f);

        _flow.Stages.Log(RunFlow.StageNames[room] + " 실패 · 마녀: 둘이 손발이 영 안 맞는군. 어디, 누굴 벌줄까?");
        BeginSequence(SequenceKind.FailureSpell);
    }

    // 방 성공 강화 뒤 승리 변신. 바꿀 형태가 없으면 false
    private bool BeginVictorySpell()
    {
        int room = Run.StageIndex;
        if (room < 0 || room >= RunFlow.RoomCount) return false;

        int player = _flow.Random.Next(2);
        string form = FormCatalog.PickRandomForm(room, Main.Instance.Data.GetFormIds(), _flow.Random, ref player);
        if (form == null) return false;

        Run.PendingPlayer = player;
        Run.PendingForm = form;
        Feed.ShowBanner("쌍둥이의 무기 강화 · 1P +" + Main.Instance.Data.Players[0].Level + "  /  2P +" + Main.Instance.Data.Players[1].Level, BannerTone.Good, 1.2f);
        BeginSequence(SequenceKind.VictorySpell);
        return true;
    }

    // 마녀의 회전 결계 구역 규칙에 지금 형태를 알린다(저주, 원래 모습으로).
    private void ApplyForms()
    {
        string[] ids = Main.Instance.Data.GetFormIds();
        for (int i = 0; i < Run.SlotCount; i++)
        {
            if (Run.GetRule(i) is IRuleForms rule) rule.SetForms(ids);
        }
    }

    // 게임플레이를 멈추고 인트로·아웃트로 컷씬을 재생한다. 끝나면 CutsceneFinished
    private void BeginCutscene(CutsceneKind kind)
    {
        _flow.Witch.Stop();
        _flow.Sequence.Stop();
        Run.ActiveSlot = -1;
        Feed.Clear();
        Main.Instance.Input.ClearGameplay();
        Main.Instance.Audio.PlayMusic(MusicTrack.Castle);
        _flow.Phase = GamePhase.Cutscene;
        _flow.Cutscene.Play(kind);
        _flow.Stages.Log(kind == CutsceneKind.Intro ? "인트로" : "아웃트로");
    }

    // 게임플레이를 멈추고 연출을 재생한다. 이후는 SequenceBound, SequenceFinished 이벤트가 이어 간다.
    private void BeginSequence(SequenceKind kind)
    {
        _flow.Witch.Stop();
        Run.ActiveSlot = -1;
        _flow.Phase = GamePhase.Sequence;
        _flow.Sequence.Play(kind);
    }

    // 게임플레이를 멈추고 컷씬을 시작한다. 이후는 TransitionCovered, TransitionOpened 이벤트가 이어 간다.
    private void BeginTransition()
    {
        _flow.Witch.Stop();
        _flow.Sequence.Stop();
        Run.ActiveSlot = -1;
        _flow.Phase = GamePhase.Transitioning;
        if (_flow.Mode == GameMode.Campaign && Run.IsBoss) PrepareBossMap();
        _flow.Transition.Play();
    }

    // 마녀의 회전 결계에 들어갈 때는 가려진 동안 결계 전경을 보여 준다(WitchOverview).
    private void PrepareBossMap()
    {
        _flow.Transition.ShowOverview = true;
    }

    // 처리 중에는 이벤트를 발행할 수 없으므로 RunStartRequested 처리와 같은 일을 직접 한다.
    private void RestartCampaign(bool keepLosses)
    {
        Main.Instance.Data.ResetPlayers();
        if (!keepLosses) Run.ResetLosses();
        Run.StageIndex = 0;
        BeginTransition();
    }

    // 방(구역) 소개 카드. 규칙이 IRuleBrief면 미션 설명과 1P·2P 할 일을 함께 보여 준다.
    private static void ShowBrief(string heading, IMinigameRule rule, float seconds)
    {
        if (rule == null) return;

        IRuleBrief brief = rule as IRuleBrief;
        Feed.ShowIntro(heading, rule.Name, brief?.Verb, brief?.Sword, brief?.Wand, seconds, RunFlow.IconOf(rule));
    }

    private RuleContext CreateContext(int needed, bool boss, string[] formIds)
    {
        return new RuleContext
        {
            FormIds = formIds,
            Levels = Main.Instance.Data.GetLevels(),
            Needed = needed,
            Boss = boss,
            Seed = _flow.Random.Next()
        };
    }

    private bool SpawnSlot(int room, int slot, int mode, RuleContext context, out StageInfo info)
    {
        info = _flow.Stages.Spawn(room, slot);
        if (!info.IsValid) return false;

        Main.Instance.Units.SpawnPlayers(slot);
        Run.AddSlot(RunFlow.CreateRule(room, mode, context), info);
        return true;
    }

    private void ClearStage()
    {
        Main.Instance.Camera.SetTint(0f, 0f, 0f, 0f);
        Main.Instance.Units.DespawnAll();
        _flow.Stages.DespawnAll();
        Run.Clear();
    }
}
