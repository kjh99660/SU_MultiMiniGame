public enum MinigameResult
{
    None,
    Success,
    Failure
}

// 미니게임 한 종류의 규칙. 성공과 패배 판정만 맡고, 배치와 연출은 런 시스템이 처리한다.
public interface IMinigameRule
{
    // bossMode면 마녀의 집 안에서 진행한다. 이때는 성공으로 끝나지 않고 버티는 쪽이다.
    void Begin(bool bossMode);

    // 입력을 받는 미니게임만 호출된다. 호출되지 않는 동안은 멈춰 있다.
    MinigameResult Tick(float deltaTime);

    void Interact(int playerIndex);
}

// 자리 표시용 규칙. 일반 진행에서는 정해진 시간이 지나면 성공한다.
// 마녀의 집에서는 스스로 끝나지 않는다. 패배는 개발용 키로 확인한다.
public sealed class PlaceholderMinigameRule : IMinigameRule
{
    private readonly float _duration;
    private float _elapsed;
    private bool _bossMode;

    public PlaceholderMinigameRule(float duration)
    {
        _duration = duration;
    }

    public void Begin(bool bossMode)
    {
        _bossMode = bossMode;
        _elapsed = 0f;
    }

    public MinigameResult Tick(float deltaTime)
    {
        if (_bossMode) return MinigameResult.None;

        _elapsed += deltaTime;
        return _elapsed >= _duration ? MinigameResult.Success : MinigameResult.None;
    }

    public void Interact(int playerIndex)
    {
    }
}
