using System;

// 마녀의 집(보스) 진행. GameFlowSystem이 소유한다.
// 제한시간을 세고, 일정 시간마다 직전과 다른 칸을 무작위로 골라 이벤트로 알린다.
public sealed class WitchHouse
{
    // 임시값(초). DECISIONS.md 「임시값」 참고
    public float Duration = 30f;
    public float PointInterval = 5f;

    public bool IsActive;
    public float Elapsed;

    private readonly Random _random;
    private float _pointTimer;

    public WitchHouse(Random random)
    {
        _random = random;
    }

    public void Begin()
    {
        IsActive = true;
        Elapsed = 0f;
        _pointTimer = PointInterval;
    }

    public void Stop()
    {
        IsActive = false;
    }

    public void Tick(float deltaTime, int currentSlot, GameFlowSystem flow)
    {
        if (!IsActive) return;

        Elapsed += deltaTime;
        if (Elapsed >= Duration)
        {
            IsActive = false;
            flow.Enqueue(new BossTimeUpEvent());
            return;
        }

        _pointTimer -= deltaTime;
        if (_pointTimer > 0f) return;

        _pointTimer = PointInterval;
        flow.Enqueue(new WitchPointedEvent { Slot = PickTarget(currentSlot) });
    }

    // 직전과 다른 칸을 무작위로 고른다. previous가 -1이면 아무 칸이나.
    public int PickTarget(int previous)
    {
        if (previous < 0) return _random.Next(RunFlow.MinigameCount);

        int next = _random.Next(RunFlow.MinigameCount - 1);
        return next >= previous ? next + 1 : next;
    }
}
