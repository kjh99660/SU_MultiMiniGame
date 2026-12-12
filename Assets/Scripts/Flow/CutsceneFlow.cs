using System;

public enum CutsceneKind
{
    // 캠페인(원정) 시작 전 이야기: 성문 앞 → 왕좌의 방 → 리버스 인외! → 검과 지팡이로
    Intro,
    // 마녀의 회전 결계 승리 뒤(일반 엔딩, 부위 10개 미만): 마녀가 놀라고 달아남 → 두 물건의 약속 → 회수 수
    Outro,
    // 진 엔딩(부위 10/10): 승리 → 함께 세기 → 하이파이브 → 매복
    TrueOutro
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

    // 새 기획 패키지(rules.json storyboard, 2026-12-12)의 대사와 시간(밀리초 → 초)
    public static readonly CutsceneShot[] IntroShots =
    {
        new CutsceneShot("swordsman", "intro_swordsman", "intro_doors", null, "성문 앞", "검사", "sword", "문은 내가 열게. 넌 뒤에서…", 2.52f),
        new CutsceneShot("mage", "intro_mage", "intro_doors", null, "성문 앞", "마법사", "wand", "또 혼자 가려고? 셋에 같이 뛰어!", 2.87f),
        new CutsceneShot("throne", "intro_witch_throne", null, null, "왕좌의 방", "마녀", "witch", "어머, 그럼 내가 세어 줄까?", 2.47f),
        new CutsceneShot("charge", "intro_witch_charge", null, null, "왕좌의 방", "검사", "sword", "간다! 하나, 둘…", 1.56f),
        new CutsceneShot("cast", "intro_witch_cast", null, null, "왕좌의 방", "마녀", "witch", "셋! 리버스 인외!", 2.72f),
        new CutsceneShot("witch-taunt", "intro_witch_taunt", null, null, "왕좌의 방", "마녀", "witch", "둘이 한 판 이길 때마다 한 조각씩 돌려줄게.", 3.42f),
        new CutsceneShot("reveal", "intro_landing", null, "reveal_models", "왕좌 아래", "검사", "sword", "잠깐. 나 지금 칼자루로 서 있어?", 2.96f),
        new CutsceneShot("reveal-reply", "intro_landing", null, "reveal_models", "왕좌 아래", "마법사", "wand", "손부터 찾자. 이기면 하이파이브해야지!", 3.1f)
    };

    public static readonly CutsceneShot[] OutroShots =
    {
        new CutsceneShot("outro-witch-shock", "outro_witch_shock", null, "outro_models", "왕좌의 방", "마녀", "witch", "아직 조각도 다 못 모았잖아?!", 2.88f),
        new CutsceneShot("outro-witch-flee", "outro_witch_flee", null, null, "왕좌의 방", "마녀", "witch", "나머지는… 다음에 줄게! 안녕!", 2.8f),
        new CutsceneShot("outro-duet", "intro_landing", null, "outro_models", "왕좌 아래", "검사", "sword", "야, 약속한 하이파이브는?", 2.27f),
        new CutsceneShot("outro-clink", "intro_landing", null, "outro_models", "왕좌 아래", "마법사", "wand", "이렇게 하면 되지. 짠!", 3.16f),
        new CutsceneShot("outro-title", null, null, null, null, null, null, null, 0f, "다음엔 얼굴까지!")
    };

    public static readonly CutsceneShot[] TrueOutroShots =
    {
        new CutsceneShot("outro-true-victory", "true_ending_victory", null, null, "왕좌의 방", "검사", "sword", "됐다! 두 손 다 돌아왔어!", 2.84f),
        new CutsceneShot("outro-fives", "intro_landing", null, "reveal_models", "예배당", "마법사", "wand", "그럼 약속 지켜야지. 하나, 둘…", 2.45f),
        new CutsceneShot("outro-five", "intro_landing", null, "reveal_models", "예배당", "검사와 마법사", "both", "셋!", 2.66f),
        new CutsceneShot("outro-true-ambush", "true_ending_ambush", null, null, "그들의 등 뒤", "???", "witch", "이번엔… 우리 차례군.", 4.6f),
        new CutsceneShot("outro-true-end", null, null, null, null, null, null, null, 0f, "둘이서 해냈다! 진 엔딩")
    };

    // 끝 제목 아래 한 줄(일반 엔딩: 신체 부위 회수 수). StoryFlow가 정한다.
    public string Subtitle;

    public bool IsPlaying;
    public CutsceneKind Kind;
    public int Page;
    // 지금 장면이 시작된 뒤 흐른 시간(초)
    public float Elapsed;
    public float Remaining;
    // 끝 제목 앞 어두워지기(초). 아니면 -1
    public float Fade = -1f;

    private float _sinceAuto = 99f;

    public CutsceneShot[] Shots => Kind == CutsceneKind.Intro ? IntroShots : Kind == CutsceneKind.TrueOutro ? TrueOutroShots : OutroShots;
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
