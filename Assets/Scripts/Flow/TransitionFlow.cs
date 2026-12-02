using System;

public enum TransitionPhase
{
    Idle,
    Closing,
    Covered,
    Opening
}

// 미니게임이 바뀌거나 처음으로 돌아갈 때 화면을 가리는 컷씬. GameFlowSystem이 소유한다.
// 화면이 완전히 가려지면 TransitionCoveredEvent, 다시 열리면 TransitionOpenedEvent를 발행한다.
// 지금은 GameTransitionHelper의 검은 화면 페이드이며, 실제 컷씬이 생기면 Helper 쪽을 바꾼다.
public sealed class TransitionFlow
{
    public TransitionPhase Phase = TransitionPhase.Idle;
    public GameTransitionHelper Screen;

    // 임시값(초). DECISIONS.md 「임시값」 참고
    public float CloseDuration = 0.35f;
    public float HoldDuration = 0.15f;
    public float OpenDuration = 0.35f;

    private float _cover;
    private float _holdTime;

    public bool IsPlaying => Phase != TransitionPhase.Idle;

    public void Initialize()
    {
        Screen = new GameTransitionHelper();
        Screen.Initialize();
        Screen.SetCover(0f);
    }

    // 재생 중에 다시 호출하면 현재 가림 정도에서 다시 닫는다.
    public void Play()
    {
        _holdTime = 0f;
        Phase = TransitionPhase.Closing;
    }

    public void Tick(float deltaTime, GameFlowSystem flow)
    {
        switch (Phase)
        {
            case TransitionPhase.Closing:
                _cover = CloseDuration > 0f ? Math.Min(1f, _cover + deltaTime / CloseDuration) : 1f;
                Screen.SetCover(_cover);
                if (_cover < 1f) return;

                Phase = TransitionPhase.Covered;
                _holdTime = 0f;
                flow.Enqueue(new TransitionCoveredEvent());
                return;

            case TransitionPhase.Covered:
                _holdTime += deltaTime;
                if (_holdTime >= HoldDuration) Phase = TransitionPhase.Opening;
                return;

            case TransitionPhase.Opening:
                _cover = OpenDuration > 0f ? Math.Max(0f, _cover - deltaTime / OpenDuration) : 0f;
                Screen.SetCover(_cover);
                if (_cover > 0f) return;

                Phase = TransitionPhase.Idle;
                flow.Enqueue(new TransitionOpenedEvent());
                return;
        }
    }

    public void Cancel()
    {
        Phase = TransitionPhase.Idle;
        _cover = 0f;
        Screen?.SetCover(0f);
    }

    public void Shutdown()
    {
        Cancel();
        Screen?.Shutdown();
        Screen = null;
    }
}
