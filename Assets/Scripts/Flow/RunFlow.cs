using System.Collections.Generic;

// 생성한 미니게임 맵 하나의 정보. GameRunHelper가 프리팹에서 읽어 넘긴다.
public struct StageInfo
{
    public bool IsValid;
    public string Name;
    public CameraViewType View;
    public WorldPosition Origin;
    // 하늘 이름(Resources/Sky)
    public string Sky;
}

// 캠페인 진행 상태와 미니게임 칸. GameFlowSystem이 소유한다.
// 진행: 미친 폭주 광차(0) → 대장간(1) → 지하 감옥(2) → 마녀의 회전 결계(3).
// 무엇을 할지는 FlowEventHandler가 정하고, 이 클래스는 상태와 방 진행만 맡는다.
public sealed class RunFlow
{
    public const int RoomCount = 3;
    public const int BossStage = 3;
    public const int RoomNeeded = 3;
    public const int BossNeeded = 2;

    public static readonly string[] StageNames = { "미친 폭주 광차", "대장간", "지하 감옥", "마녀의 회전 결계" };

    public int StageIndex;
    // 입력을 받는 칸. 없으면 -1. 방은 0, 마녀의 회전 결계는 지금 구역
    public int ActiveSlot = -1;
    // 방의 남은 시간(초)
    public float TimeLeft;
    // 방 소개 카드를 보는 중. 행동 키를 누르거나 카드가 사라지면 방이 시작된다(프로토타입의 brief → 시작).
    public bool Briefing;
    // 소개 카드 뒤 3·2·1 카운트다운 남은 시간(초)과 마지막으로 보여 준 숫자
    public float OpeningLeft;
    public int OpeningShown;
    public float BriefAge;
    // 방 번호별 패배 횟수. 패배 변신 후보를 번갈아 고르는 데 쓴다.
    public readonly int[] Losses = new int[RoomCount];

    // 패배 변신 연출 중에 바꿀 플레이어와 형태
    public int PendingPlayer = -1;
    public string PendingForm;

    private readonly List<IMinigameRule> _rules = new List<IMinigameRule>();
    private readonly List<StageInfo> _stages = new List<StageInfo>();

    public bool IsBoss => StageIndex >= BossStage;
    public int SlotCount => _rules.Count;
    public int ExpectedSlotCount => IsBoss ? RoomCount : 1;

    // 방 번호(0 광산, 1 대장간, 그 밖 지하 감옥)와 미션 번호로 규칙을 만든다.
    // 방으로 쓸 때 미션 번호는 0이며, 결계 구역에서는 WitchHouse가 고른 미션을 쓴다.
    // 소개 카드와 ESC 규칙 화면의 방 그림(Resources/UIIcons/<이름>)
    public static string IconOf(IMinigameRule rule)
    {
        if (rule is CartRule) return "cart";
        if (rule is ForgeRule) return "forge";
        if (rule is PrisonRule) return "prison";
        return null;
    }

    public static IMinigameRule CreateRule(int room, int mode, RuleContext context)
    {
        switch (room)
        {
            case 0:
                return new CartRule(mode, context);

            case 1:
                return new ForgeRule(mode, context);

            default:
                return new PrisonRule(mode, context);
        }
    }

    // 방을 진행한다. 결과가 나오거나 시간이 다 되면 이벤트로 알린다.
    public void TickRoom(float deltaTime, GameFlowSystem flow, PlayerInput p1, PlayerInput p2)
    {
        IMinigameRule rule = GetRule(0);
        if (IsBoss || rule == null) return;

        TimeLeft -= deltaTime;
        MinigameResult result = rule.Tick(deltaTime, p1, p2);
        if (result == MinigameResult.None && TimeLeft <= 0f)
        {
            TimeLeft = 0f;
            result = MinigameResult.Failure;
        }

        if (result != MinigameResult.None) flow.Enqueue(new MinigameFinishedEvent { Result = result });
    }

    public void AddSlot(IMinigameRule rule, StageInfo info)
    {
        _rules.Add(rule);
        _stages.Add(info);
    }

    // 같은 맵에서 규칙만 바꾼다. 아케이드 연습과 기억 태엽에서 쓴다.
    public void ReplaceRule(int slot, IMinigameRule rule)
    {
        if (slot >= 0 && slot < _rules.Count && rule != null) _rules[slot] = rule;
    }

    public IMinigameRule GetRule(int slot)
    {
        return slot >= 0 && slot < _rules.Count ? _rules[slot] : null;
    }

    public StageInfo GetStage(int slot)
    {
        return slot >= 0 && slot < _stages.Count ? _stages[slot] : default;
    }

    public void ResetLosses()
    {
        for (int i = 0; i < Losses.Length; i++)
        {
            Losses[i] = 0;
        }
    }

    public void Clear()
    {
        _rules.Clear();
        _stages.Clear();
        ActiveSlot = -1;
        Briefing = false;
        OpeningLeft = 0f;
    }
}
