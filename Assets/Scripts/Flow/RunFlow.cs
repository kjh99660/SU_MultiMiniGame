using System.Collections.Generic;

// 생성한 미니게임 하나의 정보. GameRunHelper가 프리팹에서 읽어 넘긴다.
public struct StageInfo
{
    public bool IsValid;
    public string Name;
    public CameraViewType View;
    public float Duration;
    public WorldPosition Origin;
    // 플레이어 번호 순서의 시작 위치
    public WorldPosition[] Spawns;
}

// 런 진행 상태와 미니게임 칸. GameFlowSystem이 소유한다.
// 진행 순서: 미니게임 1 → 2 → 3 → 마녀의 집 → 처음. 무엇을 할지는 FlowEventHandler가 정하고, 이 클래스는 상태만 들고 있다.
public sealed class RunFlow
{
    public const int MinigameCount = 3;

    // 0~2는 미니게임, 3은 마녀의 집
    public int StageIndex;
    // 입력이 들어가는 칸. 없으면 -1
    public int ActiveSlot = -1;
    // 다음 단계를 만들 때 프랍 변신을 되돌린다.
    public bool ResetAppearanceOnLoad;

    private readonly List<IMinigameRule> _rules = new List<IMinigameRule>();
    private readonly List<CameraViewType> _views = new List<CameraViewType>();

    public bool IsBoss => StageIndex >= MinigameCount;
    public int SlotCount => _rules.Count;
    public int ExpectedSlotCount => IsBoss ? MinigameCount : 1;

    // 입력을 받는 칸의 규칙만 진행하고, 결과가 나오면 이벤트로 알린다.
    public void Tick(float deltaTime, GameFlowSystem flow)
    {
        if (!IsValidSlot(ActiveSlot)) return;

        MinigameResult result = _rules[ActiveSlot].Tick(deltaTime);
        if (result == MinigameResult.None) return;

        flow.Enqueue(new MinigameFinishedEvent { Slot = ActiveSlot, Result = result });
    }

    public void AddSlot(StageInfo info, bool bossMode)
    {
        IMinigameRule rule = CreateRule(info);
        rule.Begin(bossMode);
        _rules.Add(rule);
        _views.Add(info.View);
    }

    // 미니게임 규칙이 생기면 여기서 종류에 맞는 규칙을 만든다.
    private static IMinigameRule CreateRule(StageInfo info)
    {
        return new PlaceholderMinigameRule(info.Duration);
    }

    public void RestartRule(int slot)
    {
        if (!IsValidSlot(slot)) return;

        _rules[slot].Begin(IsBoss);
    }

    public void Interact(int slot, int playerIndex)
    {
        if (!IsValidSlot(slot)) return;

        _rules[slot].Interact(playerIndex);
    }

    // 유닛 이동 평면. 3D 탑뷰 미니게임은 바닥(XZ), 2D 미니게임은 화면 평면(XY)
    public bool MovesOnGround(int slot)
    {
        return IsValidSlot(slot) && _views[slot] == CameraViewType.TiltedTop3D;
    }

    public void Clear()
    {
        _rules.Clear();
        _views.Clear();
        ActiveSlot = -1;
    }

    private bool IsValidSlot(int slot)
    {
        return slot >= 0 && slot < _rules.Count;
    }
}
