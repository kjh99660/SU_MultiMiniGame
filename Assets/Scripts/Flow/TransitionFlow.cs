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

    // 결계 전경 소개(개발 담당 지시 2026-12-07): 가려진 동안 검은 화면 → 결계 전경이 밝아짐 → 마녀가 둘러보다 광산을 가리킴
    // → 광산으로 다가가며 어두워짐 → 게임. 시간과 모형은 WitchOverview에 있다.
    // 다음 Play에서 가려진 동안 결계 전경을 보여 줄지
    public bool ShowOverview;

    private float _cover;
    private float _holdTime;
    private bool _overviewPlaying;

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
        _overviewPlaying = false;
        Phase = TransitionPhase.Closing;
    }

    private static float Ease(float t)
    {
        t = t < 0f ? 0f : t > 1f ? 1f : t;
        return t * t * (3f - 2f * t);
    }

    // 결계 전경을 재생 중이면 가려진 뒤 흐른 시간, 아니면 -1
    public float OverviewTime => _overviewPlaying && Phase == TransitionPhase.Covered ? _holdTime : -1f;

    // 가려진 동안 결계 전경 위의 검은 화면을 연다·닫는다. 끝나면 false.
    private bool TickOverview()
    {
        float t = _holdTime;
        if (t < WitchOverview.IntroIn)
        {
            Screen.SetCover(1f - Ease(t / WitchOverview.IntroIn));
            return true;
        }

        t -= WitchOverview.IntroIn + WitchOverview.IntroLook;
        if (t < 0f)
        {
            Screen.SetCover(0f);
            return true;
        }

        if (t < WitchOverview.IntroZoom)
        {
            Screen.SetCover(Ease((t / WitchOverview.IntroZoom - 0.3f) / 0.7f));
            return true;
        }

        Screen.SetCover(1f);
        return false;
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
                _overviewPlaying = ShowOverview;
                ShowOverview = false;
                flow.Enqueue(new TransitionCoveredEvent());
                return;

            case TransitionPhase.Covered:
                _holdTime += deltaTime;
                if (_overviewPlaying)
                {
                    if (TickOverview()) return;
                    _overviewPlaying = false;
                    _cover = 1f;
                    Phase = TransitionPhase.Opening;
                    return;
                }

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
        _overviewPlaying = false;
        ShowOverview = false;
        Screen?.SetCover(0f);
        Screen?.SetFog(0f, 0f);
    }

    public void Shutdown()
    {
        Cancel();
        Screen?.Shutdown();
        Screen = null;
    }
}
