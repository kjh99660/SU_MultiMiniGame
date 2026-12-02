// 게임 흐름 이벤트. Unity 이벤트나 C# event가 아니라, 한 프레임 동안 발생한 일을 담아 두는 Command다.
// 이벤트는 데이터만 담는다. 무엇을 하는지는 모두 EventHandler.cs(FlowEventHandler)에 있다.
// 새 이벤트를 추가하면 FlowEventHandler에 같은 타입을 받는 Handle 메서드를 반드시 추가한다.
public interface IFlowEvent
{
}

// 런을 처음부터 시작해 달라는 요청
public sealed class RunStartRequestedEvent : IFlowEvent
{
}

// 컷씬이 화면을 완전히 가렸다.
public sealed class TransitionCoveredEvent : IFlowEvent
{
}

// 컷씬이 끝나 화면이 다시 열렸다.
public sealed class TransitionOpenedEvent : IFlowEvent
{
}

// 미니게임 규칙이 결과를 냈다.
public sealed class MinigameFinishedEvent : IFlowEvent
{
    public int Slot;
    public MinigameResult Result;
}

// 마녀가 다른 칸을 가리켰다.
public sealed class WitchPointedEvent : IFlowEvent
{
    public int Slot;
}

// 마녀의 집 제한시간을 버텼다.
public sealed class BossTimeUpEvent : IFlowEvent
{
}

// 플레이어가 상호작용 키를 눌렀다.
public sealed class PlayerInteractedEvent : IFlowEvent
{
    public int PlayerIndex;
}

// 개발용. 입력을 받는 미니게임의 결과를 강제로 낸다.
public sealed class DebugMinigameResultEvent : IFlowEvent
{
    public MinigameResult Result;
}
