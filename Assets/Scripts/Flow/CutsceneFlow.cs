using System;

public enum CutsceneKind
{
    // 캠페인(원정) 시작 전 이야기: 성문 앞 → 왕좌의 방 → 리버스 인외! → 검과 지팡이로
    Intro,
    // 마녀의 회전 결계 승리 뒤: 마녀가 놀라고 달아남 → TO BE CONTINUED...
    Outro
}

// 컷씬 한 장면. 그림은 Resources/Cutscene/<Art>
public sealed class CutsceneShot
{
    public readonly string Id;
    public readonly string Art;
    // 뒤 배경 그림. 없으면 Art를 화면 가득 깐다. 있으면 Art는 가운데 액자로 띄운다(성문 앞 두 장면).
    public readonly string Backdrop;
    // 그림 위에 겹치는 투명 그림(검·지팡이 모형). 없으면 null
    public readonly string Overlay;
    public readonly string Scene;
    public readonly string Who;
    // sword, wand, witch, both
    public readonly string Role;
    public readonly string Line;
    // 자동으로 다음 장면으로 넘어가기까지(초). 0이면 넘어가지 않는다(끝 제목).
    public readonly float Dwell;
    public readonly string Title;

    public CutsceneShot(string id, string art, string backdrop, string overlay, string scene, string who, string role, string line, float dwell, string title = null)
    {
        Id = id;
        Art = art;
        Backdrop = backdrop;
        Overlay = overlay;
        Scene = scene;
        Who = who;
        Role = role;
        Line = line;
        Dwell = dwell;
        Title = title;
    }
}

// 인트로·아웃트로 컷씬. 프로토타입 HTML의 HellIntro를 옮겼다. GameFlowSystem이 소유한다.
// - 장면마다 정해진 시간이 지나면 저절로 넘어간다. SPACE 또는 ENTER로 바로 넘기고, ESC로 건너뛴다(GameInputCommandHandler).
// - 「리버스 인외!」 장면: 0.2초 마녀 손에 빛이 모이고 0.7초 두 줄기 빛, 0.995초 명중(두 사람이 사라진 그림으로 바뀜), 1.095초 검·지팡이 실루엣. 그 전에 넘기면 실루엣까지 건너뛴다.
// - 끝 제목(TO BE CONTINUED...) 앞에서는 0.28초 어두워진다. 끝 제목은 저절로 넘어가지 않는다.
// 끝나면 CutsceneFinishedEvent를 발행한다. 그리기는 CutscenePresenter → CutsceneView
public sealed class CutsceneFlow
{
    public const float SpellCharge = 0.2f;
    public const float SpellFire = 0.7f;
    public const float SpellImpact = 0.995f;
    public const float SpellSpawn = 1.095f;
    public const float SpellSettled = 1.73f;
    public const float TitleFade = 0.28f;
    // 자동으로 넘어간 바로 그 순간의 키 입력은 떠나는 장면 몫으로 본다.
    private const float AutoGuard = 0.21f;

    public static readonly CutsceneShot[] IntroShots =
    {
        new CutsceneShot("swordsman", "intro_swordsman", "intro_doors", null, "성문 앞", "검사", "sword", "드디어 마지막 보스만 남았군...", 4.8f),
        new CutsceneShot("mage", "intro_mage", "intro_doors", null, "성문 앞", "마법사", "wand", "이 앞에 마녀는 내가 마무리하겠어!", 5.15f),
        new CutsceneShot("throne", "intro_witch_throne", null, null, "왕좌의 방", "마녀", "witch", "반가워 용사 듀오! 검사와 마법사라... 강해보이는 조합이네", 4.15f),
        new CutsceneShot("charge", "intro_witch_charge", null, null, "왕좌의 방", "검사 & 마법사", "both", "닥쳐라 바로 죽여주지!!!", 2f),
        new CutsceneShot("cast", "intro_witch_cast", null, null, "왕좌의 방", "마녀", "witch", "리버스 인외!", 3.3f),
        new CutsceneShot("witch-taunt", "intro_witch_taunt", null, null, "왕좌의 방", "마녀", "witch", "후훗 재밌는 모습이 되었네?\n다시 원래 모습으로 돌아오고싶다면 내 미니게임들을 통과해봐.", 5.15f),
        new CutsceneShot("reveal", "intro_landing", null, "reveal_models", "왕좌 아래", "검 & 지팡이", "both", "이런 모습으로 어디까지 통과할 수 있을까...", 4.4f)
    };

    public static readonly CutsceneShot[] OutroShots =
    {
        new CutsceneShot("outro-witch-shock", "outro_witch_shock", null, "outro_models", "왕좌의 방", "마녀", "witch", "이..이럴수가 어떻게 그 모습으로 여기까지 오다니... 이게 협동의 힘...?", 6.2f),
        new CutsceneShot("outro-witch-flee", "outro_witch_flee", null, null, "왕좌의 방", "마녀", "witch", "다음에는 더 어려운 게임들과 다양한 마법들을 준비해주지...!", 5.3f),
        new CutsceneShot("outro-title", null, null, null, null, null, null, null, 0f, "TO BE CONTINUED...")
    };

    public bool IsPlaying;
    public CutsceneKind Kind;
    public int Page;
    // 지금 장면이 시작된 뒤 흐른 시간(초)
    public float Elapsed;
    public float Remaining;
    // 끝 제목 앞 어두워지기(초). 아니면 -1
    public float Fade = -1f;

    private float _sinceAuto = 99f;

    public CutsceneShot[] Shots => Kind == CutsceneKind.Intro ? IntroShots : OutroShots;
    public CutsceneShot Shot => IsPlaying && Page >= 0 && Page < Shots.Length ? Shots[Page] : null;
    public bool IsCast => Shot != null && Shot.Id == "cast";

    // 0 ~ 1. 자동 넘김까지 진행
    public float Progress
    {
        get
        {
            CutsceneShot shot = Shot;
            if (shot == null || shot.Dwell <= 0f) return 0f;
            return 1f - Remaining / shot.Dwell;
        }
    }

    public void Play(CutsceneKind kind)
    {
        Kind = kind;
        IsPlaying = true;
        Page = 0;
        Fade = -1f;
        _sinceAuto = 99f;
        Enter();
    }

    public void Stop()
    {
        IsPlaying = false;
        Fade = -1f;
    }

    // ESC
    public void Skip(GameFlowSystem flow)
    {
        if (IsPlaying) Finish(flow);
    }

    public void Tick(float deltaTime, PlayerInput p1, PlayerInput p2, GameFlowSystem flow)
    {
        if (!IsPlaying) return;

        if (Fade >= 0f)
        {
            Fade += deltaTime;
            if (Fade >= TitleFade)
            {
                Fade = -1f;
                Page++;
                Enter();
            }

            return;
        }

        float before = Elapsed;
        Elapsed += deltaTime;
        _sinceAuto += deltaTime;
        Remaining = Math.Max(0f, Remaining - deltaTime);
        PlaySpell(before, Elapsed);

        if ((p1.Action || p2.Action) && _sinceAuto >= AutoGuard)
        {
            Main.Instance.Audio.Play(SoundId.Flip);
            Advance(flow);
            return;
        }

        CutsceneShot shot = Shot;
        if (shot != null && shot.Title == null && Remaining <= 0f)
        {
            _sinceAuto = 0f;
            Next(flow);
        }
    }

    private void Advance(GameFlowSystem flow)
    {
        // 빛이 닿기 전에 누르면 실루엣이 떠오른 뒤로 건너뛴다.
        if (IsCast && Elapsed < SpellSpawn)
        {
            float before = Elapsed;
            Elapsed = SpellSettled;
            Remaining = Math.Min(Remaining, Shot.Dwell - Elapsed);
            PlaySpell(before, Elapsed);
            return;
        }

        Next(flow);
    }

    private void Next(GameFlowSystem flow)
    {
        if (Page >= Shots.Length - 1)
        {
            Finish(flow);
            return;
        }

        if (Shots[Page + 1].Title != null)
        {
            Fade = 0f;
            return;
        }

        Page++;
        Enter();
    }

    private void Enter()
    {
        Elapsed = 0f;
        Remaining = Shot != null ? Shot.Dwell : 0f;
    }

    private void Finish(GameFlowSystem flow)
    {
        IsPlaying = false;
        Fade = -1f;
        flow.Enqueue(new CutsceneFinishedEvent { Kind = Kind });
    }

    private void PlaySpell(float before, float now)
    {
        if (!IsCast) return;

        if (before < SpellFire && now >= SpellFire) Main.Instance.Audio.Play(SoundId.Spell);
        if (before < SpellImpact && now >= SpellImpact) Main.Instance.Audio.Play(SoundId.Hit);
    }
}
