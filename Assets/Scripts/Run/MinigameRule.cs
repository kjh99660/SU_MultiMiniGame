using System;
using System.Collections.Generic;

public enum MinigameResult
{
    None,
    Success,
    Failure
}

// 규칙을 만들 때 넘기는 값
public struct RuleContext
{
    // 플레이어 번호 순서의 형태 Id와 강화 레벨
    public string[] FormIds;
    public int[] Levels;
    // 목표 완료 횟수. 방은 3, 마녀의 회전 결계 구역은 2
    public int Needed;
    // 마녀의 회전 결계 구역으로 쓰인다.
    public bool Boss;
    public int Seed;
}

// 바닥에 그리는 자리 표시. 플레이어가 서야 할 곳, 지금 행동할 곳을 보여 준다.
public struct RuleMarker
{
    // 규칙 좌표(미니게임 기준점에서의 상대 위치)
    public WorldPosition Position;
    public float Radius;
    // 0 = 1P, 1 = 2P, -1 = 공용
    public int Player;
    // 지금 행동할 자리면 true
    public bool Active;
}

// 미니게임 한 종류의 규칙. 순수 로직이며 액터(플레이어) 위치도 규칙이 갖는다.
// 좌표는 미니게임 기준점에서의 상대 위치이며 바닥은 XZ 평면이다.
public interface IMinigameRule
{
    string Name { get; }
    // 방으로 쓸 때의 제한시간(초). 마녀의 회전 결계에서는 쓰지 않는다.
    float Duration { get; }
    int Complete { get; }
    int Needed { get; }
    int ActorCount { get; }

    // 입력을 받는 동안만 호출된다. 호출되지 않는 동안은 멈춰 있다.
    MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2);

    WorldPosition GetActor(int index);
    void GetMarkers(List<RuleMarker> markers);

    // 디버그용 안내 문구. 바뀌면 로그로 남긴다.
    string Hint { get; }
}

// 규칙이 그리는 3D 오브젝트 하나(광차, 위험물, 발사체, 부서짐 효과 등). 바닥 자리 표시보다 실제 모습에 가깝다.
public struct RuleVisual
{
    // Assets/Resources/Visuals 안의 모델 이름(확장자 없이)
    public string Model;
    // 규칙 좌표(미니게임 기준점에서의 상대 위치). 모델의 바닥 기준점
    public WorldPosition Position;
    public float Scale;
    // Y축 회전(도). 0이면 모델의 +z가 맵 안쪽(+z)을 본다.
    public float Yaw;
    // X축 회전(도). 바퀴 회전 등
    public float Pitch;
}

// 플레이어에서 지금 공격할 수 있는 대상까지 그리는 화살표
public struct RuleArrow
{
    // 규칙 좌표. 화살표 꼬리와 머리
    public WorldPosition From;
    public WorldPosition To;
    // 0 = 1P, 1 = 2P
    public int Player;
    // 지금 누르면 맞는다(금색)
    public bool Ready;
}

// 공격 판정 범위(히트박스). 판정에 쓰는 실제 범위를 축에 맞춘 상자로 그린다.
public struct RuleHitbox
{
    // 규칙 좌표. 상자의 가운데와 크기
    public WorldPosition Center;
    public float SizeX;
    public float SizeY;
    public float SizeZ;
    // 0 = 1P, 1 = 2P
    public int Player;
    // 지금 누르면 맞는다, 또는 방금 맞혔다(금색)
    public bool Active;
}

// 3D 오브젝트를 그리는 규칙. Flow가 매 프레임 입력을 받는 칸의 오브젝트를 GameRunHelper로 그린다.
public interface IRuleVisuals
{
    void GetVisuals(List<RuleVisual> visuals);
    // 입력을 받는 칸에서만 부른다.
    void GetArrows(List<RuleArrow> arrows);
    // 입력을 받는 칸에서만 부른다.
    void GetHitboxes(List<RuleHitbox> hitboxes);
}

// 효과음을 내는 규칙. Flow가 매 프레임 입력을 받는 칸의 소리를 꺼내 GameAudioSystem으로 재생한다.
// 소리 이름은 SoundId 참고
public interface IRuleSounds
{
    // 쌓인 소리를 sounds에 옮기고 비운다.
    void DrainSounds(List<string> sounds);
    // 광차 바퀴 소리 속도. 0이면 멈춤, 1이 최고 속도
    float Wheels { get; }
}

// 방(구역)을 시작할 때 화면에 띄우는 소개. 문구는 프로토타입의 미션 설명(verb, description)이다.
public interface IRuleBrief
{
    // 한 줄 목표
    string Verb { get; }
    // 1P, 2P가 할 일
    string Sword { get; }
    string Wand { get; }
}

// 규칙이 Flow에 요청하는 연출 신호. Flow가 매 프레임 입력을 받는 칸의 신호를 꺼내 처리한다.
// Banner: 큰 글자. Shake: 카메라 흔들림. Flash: 화면 번쩍임. Hitstop: 잠깐 멈춤. Hurt: 그 사람이 실수(아픈 표정, 움찔).
// Act: 그 사람이 행동(통통 튐). Duck: 음악을 잠깐 낮춤. Tint: 배경색 물들이기
public enum RuleCueKind
{
    Banner,
    Shake,
    Flash,
    Hitstop,
    Hurt,
    Act,
    Duck,
    // 배경색 물들이기(구간 분위기). Amount가 세기(0이면 원래 색)
    Tint,
    // 카메라 떨림(대장간 단조 완성). Time이 길이
    Shudder,
    // 카메라 밀림(광차 피해)
    Kick,
    // 카메라 덜컹(아케이드 관문 hit). Amount 세기, R 진폭 배율, G가 1이면 위아래만
    Jolt
}

public struct RuleCue
{
    public RuleCueKind Kind;
    public string Text;
    public BannerTone Tone;
    // 세기(흔들림 크기, 번쩍임 투명도)
    public float Amount;
    // 지속 시간(초)
    public float Time;
    // 0 = 1P, 1 = 2P
    public int Player;
    public float R;
    public float G;
    public float B;

    public static RuleCue Banner(string text, BannerTone tone, float time = 1.1f)
    {
        return new RuleCue { Kind = RuleCueKind.Banner, Text = text, Tone = tone, Time = time };
    }

    public static RuleCue Shudder(float time)
    {
        return new RuleCue { Kind = RuleCueKind.Shudder, Time = time };
    }

    // scale: 시안 카메라 대비 배율(광차 뒤따라가는 카메라 0.5)
    public static RuleCue Kick(float scale = 1f)
    {
        return new RuleCue { Kind = RuleCueKind.Kick, Amount = scale };
    }

    public static RuleCue Jolt(float amount, float scale, bool vertical)
    {
        return new RuleCue { Kind = RuleCueKind.Jolt, Amount = amount, R = scale, G = vertical ? 1f : 0f };
    }

    public static RuleCue Shake(float amount, float time = 0.25f)
    {
        return new RuleCue { Kind = RuleCueKind.Shake, Amount = amount, Time = time };
    }

    public static RuleCue Flash(float r, float g, float b, float alpha = 0.35f, float time = 0.25f)
    {
        return new RuleCue { Kind = RuleCueKind.Flash, R = r, G = g, B = b, Amount = alpha, Time = time };
    }

    public static RuleCue Hitstop(float time = 0.06f)
    {
        return new RuleCue { Kind = RuleCueKind.Hitstop, Time = time };
    }

    public static RuleCue Hurt(int player)
    {
        return new RuleCue { Kind = RuleCueKind.Hurt, Player = player };
    }

    public static RuleCue Act(int player)
    {
        return new RuleCue { Kind = RuleCueKind.Act, Player = player };
    }

    public static RuleCue Tint(float r, float g, float b, float strength)
    {
        return new RuleCue { Kind = RuleCueKind.Tint, R = r, G = g, B = b, Amount = strength };
    }

    public static RuleCue Duck(float time)
    {
        return new RuleCue { Kind = RuleCueKind.Duck, Time = time };
    }
}

public interface IRuleCues
{
    // 쌓인 신호를 cues에 옮기고 비운다.
    void DrainCues(List<RuleCue> cues);
}

// HUD 그림에 쓰는 규칙 상태(광차: 공용 체력 하트, 코스 진행 막대). 없는 값은 -1
public interface IRuleHud
{
    int Health { get; }
    int HealthMax { get; }
    // 0 ~ 1. 진행 막대가 없으면 -1
    float Course { get; }
    // 진행 막대 위 구간 표시(0 ~ 1) 개수와 위치. 마지막 표시는 결전 표시(보라)
    int CourseMarkCount { get; }
    float CourseMark(int index);
}

// 규칙들이 같이 쓰는 계산
public static class RuleMath
{
    public static float Clamp(float value, float min, float max)
    {
        return value < min ? min : value > max ? max : value;
    }

    public static float Clamp01(float value)
    {
        return Clamp(value, 0f, 1f);
    }

    public static float Distance(float ax, float ay, float bx, float by)
    {
        float dx = ax - bx;
        float dy = ay - by;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    // 프로토타입의 walk(): 입력 방향으로 step만큼 움직이고 범위 안에 가둔다.
    public static void Walk(ref float x, ref float y, PlayerInput input, float step, float minX, float maxX, float minY, float maxY)
    {
        float length = (float)Math.Sqrt(input.X * input.X + input.Y * input.Y);
        float scale = step / Math.Max(1f, length);
        x = Clamp(x + input.X * scale, minX, maxX);
        y = Clamp(y + input.Y * scale, minY, maxY);
    }

    public static int Level(int[] levels, int index)
    {
        if (levels == null || index < 0 || index >= levels.Length) return 0;

        int level = levels[index];
        return level < 0 ? 0 : level > FormCatalog.MaxLevel ? FormCatalog.MaxLevel : level;
    }

    public static string FormId(string[] forms, int index)
    {
        if (forms == null || index < 0 || index >= forms.Length) return null;

        return forms[index];
    }
}

// 진행 중에 형태가 바뀔 수 있는 규칙(마녀의 회전 결계: 저주, 마지막 「원래 모습으로!」). 바뀐 플레이어의 도구 입력 상태는 새로 시작한다.
public interface IRuleForms
{
    void SetForms(string[] formIds);
    // 결계가 돌면 안 되는 순간(지하 감옥 간수 야바위 등)
    bool HoldsTurn { get; }
}

// 규칙이 매 프레임 정하는 카메라 자리(광차 방의 뒤따라가는 카메라). 입력을 받는 칸 규칙만 쓴다.
// OverridePose가 true면 맵 기준점에서 Eye 자리에서 Target을 보고 시야각 Fov로 비춘다.
// 튜토리얼 배지와 계기판 문구(기획 웹 빌드의 cart-lesson·cart-dashboard, 2026-12-12).
// HudView가 배지를 화면의 플레이어 모습 옆(Above면 머리 위)에 그린다.
public interface IRuleGuide
{
    // 플레이어별 키 글자. null이면 그 플레이어 배지를 숨긴다.
    string GuideKey(int player);
    // 배지 그림 이름(HudArt/web_glyph_<이름>). 없으면 null
    string GuideIcon { get; }
    // 1P 배지 아래 작은 글자("또는 SPACE"). 없으면 null
    string GuideBreak { get; }
    // 처음 만난 위험물이면 true(배지를 크게)
    bool GuideLesson { get; }
    // 머리 위 배지(탑승 안내)면 true, 아니면 몸 바깥쪽 옆
    bool GuideAbove { get; }
    // 계기판: 지금 운행 단계(탑승, 폭주, 정차 등). 없으면 null
    string RideLabel { get; }
    // 계기판 아래 잠깐 뜨는 알림(충돌, 가속 등). 없으면 null
    string Feedback { get; }
    bool FeedbackDanger { get; }
}

public interface IRuleCamera
{
    bool OverridePose { get; }
    WorldPosition Eye { get; }
    WorldPosition Target { get; }
    float Fov { get; }
}
