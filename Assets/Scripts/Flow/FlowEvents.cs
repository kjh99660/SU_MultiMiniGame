// 게임 흐름 이벤트. Unity 이벤트나 C# event가 아니라, 한 프레임 동안 발생한 일을 담아 두는 Command다.
// 이벤트는 데이터만 담는다. 무엇을 하는지는 모두 EventHandler.cs(FlowEventHandler)에 있다.
// 새 이벤트를 추가하면 FlowEventHandler에 같은 타입을 받는 Handle 메서드를 반드시 추가한다.
public interface IFlowEvent
{
}

// 캠페인을 처음(광산)부터 시작해 달라는 요청
public sealed class RunStartRequestedEvent : IFlowEvent
{
    // 마녀의 회전 결계 패배 후 재시작이면 true. 방별 패배 횟수를 유지한다.
    public bool KeepLosses;
}

// 컷씬이 화면을 완전히 가렸다.
public sealed class TransitionCoveredEvent : IFlowEvent
{
}

// 컷씬이 끝나 화면이 다시 열렸다.
public sealed class TransitionOpenedEvent : IFlowEvent
{
}

// 방(광산, 대장간, 지하 감옥)의 결과가 나왔다. 시간 초과는 Failure다.
public sealed class MinigameFinishedEvent : IFlowEvent
{
    public MinigameResult Result;
}

// 연출(강화, 패배 변신, 패배 장면, 승리)이 형태를 바꿀 시점에 닿았다.
public sealed class SequenceBoundEvent : IFlowEvent
{
    public SequenceKind Kind;
}

// 연출이 끝났다.
public sealed class SequenceFinishedEvent : IFlowEvent
{
    public SequenceKind Kind;
    // 패배 장면 뒤 선택: 0 결계 재도전, 1 처음부터 다시
    public int Choice;
}

// 마녀의 회전 결계: 결계가 돌아 새 구역에 들어섰다.
public sealed class WitchSectorEnteredEvent : IFlowEvent
{
    public int Sector;
}

// 마녀의 대사 시점. 대사 표시와 소리는 이 이벤트로 처리한다.
public sealed class WitchTalkEvent : IFlowEvent
{
    public WitchTalkKind Kind;
    public int Step;
}

// 마녀의 저주가 플레이어를 프랍으로 바꿀 시점에 닿았다. 강화 레벨은 유지된다.
public sealed class WitchCurseBoundEvent : IFlowEvent
{
    public int Player;
    public string FormId;
}

// 마녀의 회전 결계가 끝났다.
public sealed class BossFinishedEvent : IFlowEvent
{
    public bool Won;
}

// 아케이드: 다음 관문(재도전 포함)이나 최종전을 열어 달라는 요청. 무엇을 열지는 ArcadeFlow가 갖고 있다.
public sealed class ArcadeRoomRequestedEvent : IFlowEvent
{
}

// 개발용. 진행 중인 방이나 마녀의 회전 결계의 결과를 강제로 낸다.
public sealed class DebugMinigameResultEvent : IFlowEvent
{
    public MinigameResult Result;
}

// 마녀의 회전 결계를 다 깼다: 「원래 모습으로!」 두 사람이 검과 지팡이로 돌아갈 시점(강화 유지)
public sealed class WitchFinaleBoundEvent : IFlowEvent
{
}

// 인트로·아웃트로 컷씬이 끝났다(끝까지 봤거나 ESC로 건너뜀).
public sealed class CutsceneFinishedEvent : IFlowEvent
{
    public CutsceneKind Kind;
}

// 스토리 원정: 다음 관문(재도전 포함)을 열어 달라는 요청. 무엇을 열지는 StoryFlow(원정)가 갖고 있다.
public sealed class StoryRoomRequestedEvent : IFlowEvent
{
}

// 스토리 원정: 결계를 이겨 엔딩으로 간다. 부위 10/10이면 진 엔딩
public sealed class StoryEndedEvent : IFlowEvent
{
    public bool TrueEnding;
}
