public enum SequenceKind
{
    // 방 성공: 두 플레이어 강화 +1
    Upgrade,
    // 방 패배: 마녀가 한 명을 프랍으로 바꾼다.
    FailureSpell,
    // 마녀의 회전 결계 패배 장면
    Defeat,
    // 마녀의 회전 결계 승리
    Victory
}

// 방 사이의 연출. GameFlowSystem이 소유한다.
// Bind 시점에 SequenceBoundEvent, 끝나면 SequenceFinishedEvent를 발행한다.
// 화면은 아직 없고 시간과 효과음만 있다. 시간은 프로토타입 HTML 값이다.
public sealed class SequenceFlow
{
    // 패배 변신(HellWitchFailure)의 시각(초): 마녀 대사 3줄, 주문, 명중. 변신 고정(_bind)은 8.79초
    private static readonly float[] FailureLines = { 0.6f, 2.78f, 5f };
    // HellWitchDialogue.fail
    private static readonly string[] FailureTexts = { "둘이 손발이 영 안 맞는군.", "어디, 누굴 벌줄까?", "리버스 인외!" };
    private const float FailureCast = 5.78f;
    private const float FailureImpact = 6.08f;

    public SequenceKind Kind;
    public bool IsPlaying;

    private float _time;
    private float _bind;
    private float _duration;
    private bool _bound;

    public void Play(SequenceKind kind)
    {
        Kind = kind;
        IsPlaying = true;
        _time = 0f;
        _bound = false;

        switch (kind)
        {
            case SequenceKind.Upgrade:
                // HellDemoUpgrade3D: bind 0.92, duration 2.1
                _bind = 0.92f;
                _duration = 2.1f;
                break;

            case SequenceKind.FailureSpell:
                // HellWitchFailure: 대사 3줄 뒤 주문. 변신 고정 8.79초, 끝 10.14초
                _bind = 8.79f;
                _duration = 10.14f;
                break;

            case SequenceKind.Defeat:
                // 임시값. 프로토타입의 패배 장면은 버튼으로 넘긴다.
                _bind = 0f;
                _duration = 4f;
                break;

            default:
                // 임시값. 프로토타입은 결계 돌파 카드에서 버튼으로 넘긴다.
                _bind = 0f;
                _duration = 3f;
                break;
        }
    }

    public void Tick(float deltaTime, GameFlowSystem flow)
    {
        if (!IsPlaying) return;

        float before = _time;
        _time += deltaTime;
        PlaySounds(before, _time);
        if (!_bound && _time >= _bind)
        {
            _bound = true;
            flow.Enqueue(new SequenceBoundEvent { Kind = Kind });
        }

        if (_time < _duration) return;

        IsPlaying = false;
        flow.Enqueue(new SequenceFinishedEvent { Kind = Kind });
    }

    public void Stop()
    {
        IsPlaying = false;
    }

    private static bool Crossed(float before, float now, float at)
    {
        return before < at && now >= at;
    }

    private void PlaySounds(float before, float now)
    {
        GameAudioSystem audio = Main.Instance.Audio;
        if (Kind == SequenceKind.Upgrade)
        {
            if (Crossed(before, now, _bind)) audio.Play(SoundId.CartUpgrade);
            return;
        }

        if (Kind != SequenceKind.FailureSpell) return;

        for (int i = 0; i < FailureLines.Length; i++)
        {
            if (!Crossed(before, now, FailureLines[i])) continue;

            audio.Play(i == FailureLines.Length - 1 ? SoundId.WitchCast : SoundId.WitchTaunt);
            float until = i + 1 < FailureLines.Length ? FailureLines[i + 1] : FailureImpact;
            Main.Instance.UI.Feed.Say("마녀", FailureTexts[i], until - FailureLines[i]);
        }

        if (Crossed(before, now, FailureCast)) audio.Play(SoundId.Spell);
        if (Crossed(before, now, FailureImpact)) audio.Play(SoundId.Hit);
        if (Crossed(before, now, _bind)) audio.Play(SoundId.Note(2));
    }
}
