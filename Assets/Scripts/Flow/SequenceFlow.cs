using System;

public enum SequenceKind
{
    // 방 성공: 두 플레이어 강화 +1
    Upgrade,
    // 방 패배: 마녀가 한 명을 프랍으로 바꾼다.
    FailureSpell,
    // 마녀의 회전 결계 패배 장면. 끝나면 「결계 재도전」·「처음부터 다시」를 고른다(Choice).
    Defeat,
    // 마녀의 회전 결계 승리: 아웃트로(마녀가 놀라고 달아남 → TO BE CONTINUED...)
    Victory,
    // 방 성공 강화 뒤: 마녀가 무작위 한 명을 그 방의 프랍으로 바꾼다(강화 유지, 새 시안)
    VictorySpell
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
    // 승리 변신(HellDemoTransform3D.timeline): 대사 두 줄(0초, cast), cast 1.04, impact 1.34, bind 4.05, 끝 5.4
    private static readonly string[] VictoryTexts = { "제법인데? 그럼 이건 어때?", "리버스 인외!" };
    private const float VictoryCast = 1.04f;
    private const float VictoryImpact = 1.34f;
    // 아웃트로(HellIntro.outroShots): 대사 6.2초, 5.3초, 끝 제목
    private static readonly float[] OutroLines = { 0.4f, 6.6f };
    private static readonly string[] OutroTexts =
    {
        "이..이럴수가 어떻게 그 모습으로 여기까지 오다니... 이게 협동의 힘...?",
        "다음에는 더 어려운 게임들과 다양한 마법들을 준비해주지...!"
    };
    private const float OutroTitle = 11.9f;
    private static readonly string[] Choices = { "결계 재도전", "처음부터 다시" };

    public SequenceKind Kind;
    public bool IsPlaying;

    private float _time;
    private float _bind;
    private float _duration;
    private bool _bound;
    // 패배 장면 뒤 선택지(0 결계 재도전, 1 처음부터 다시)
    private bool _choosing;
    private int _choice;
    private int _lastX;
    private float _chooseAge;

    public void Play(SequenceKind kind)
    {
        Kind = kind;
        IsPlaying = true;
        _time = 0f;
        _bound = false;
        _choosing = false;
        _choice = 0;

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

            case SequenceKind.VictorySpell:
                _bind = 4.05f;
                _duration = 5.4f;
                break;

            case SequenceKind.Defeat:
                // 임시값. 장면 뒤에 선택지를 기다린다.
                _bind = 0f;
                _duration = 2.6f;
                break;

            default:
                // 아웃트로: 대사 두 줄 뒤 TO BE CONTINUED...
                _bind = 0f;
                _duration = 14.4f;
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

        if (Kind == SequenceKind.Defeat && !Choose(deltaTime)) return;

        IsPlaying = false;
        flow.Enqueue(new SequenceFinishedEvent { Kind = Kind, Choice = _choice });
    }

    // 결계 봉쇄 카드: A/D·←/→로 고르고 SPACE 또는 ENTER로 확정. 확정하면 true
    private bool Choose(float deltaTime)
    {
        UIFeed feed = Main.Instance.UI.Feed;
        GameInputSystem input = Main.Instance.Input;
        PlayerInput p1 = input.GetPlayer(0);
        PlayerInput p2 = input.GetPlayer(1);
        if (!_choosing)
        {
            _choosing = true;
            _chooseAge = 0f;
            _lastX = 0;
            input.ClearGameplay();
        }

        _chooseAge += deltaTime;
        int x = Math.Sign(p1.X != 0f ? p1.X : p2.X);
        if (x != 0 && x != _lastX) _choice = x > 0 ? 1 : 0;
        _lastX = x;
        feed.ShowIntro("최종 관문  /  실패", "결계 봉쇄", "시간 초과 · 형태와 강화 유지\nA/D 또는 ←/→로 고르고 SPACE 또는 ENTER", (_choice == 0 ? "▶ " : "    ") + Choices[0] + "  ·  지금 형태와 강화로 마녀의 회전 결계부터",
            (_choice == 1 ? "▶ " : "    ") + Choices[1] + "  ·  첫 방(미친 폭주 광차)부터", 1f, "ward");
        if (_chooseAge < 0.4f || !(p1.Action || p2.Action)) return false;

        feed.HideIntro();
        input.ClearGameplay();
        Main.Instance.Audio.Play(SoundId.Confirm);
        return true;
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

        if (Kind == SequenceKind.VictorySpell)
        {
            if (Crossed(before, now, 0f) || before <= 0f && now > 0f)
            {
                audio.Play(SoundId.WitchTaunt);
                Main.Instance.UI.Feed.Say("마녀", VictoryTexts[0], VictoryCast);
            }

            if (Crossed(before, now, VictoryCast))
            {
                audio.Play(SoundId.WitchCast);
                audio.Play(SoundId.Spell);
                Main.Instance.UI.Feed.Say("마녀", VictoryTexts[1], _bind - VictoryCast);
            }

            if (Crossed(before, now, VictoryImpact)) audio.Play(SoundId.Hit);
            if (Crossed(before, now, _bind)) audio.Play(SoundId.Note(2));
            return;
        }

        if (Kind == SequenceKind.Victory)
        {
            for (int i = 0; i < OutroLines.Length; i++)
            {
                if (!Crossed(before, now, OutroLines[i])) continue;

                audio.Play(SoundId.WitchTaunt);
                float until = i + 1 < OutroLines.Length ? OutroLines[i + 1] : OutroTitle;
                Main.Instance.UI.Feed.Say("마녀", OutroTexts[i], until - OutroLines[i] - 0.2f);
            }

            if (Crossed(before, now, OutroTitle)) Main.Instance.UI.Feed.ShowBanner("TO BE CONTINUED...", BannerTone.Good, _duration - OutroTitle);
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
