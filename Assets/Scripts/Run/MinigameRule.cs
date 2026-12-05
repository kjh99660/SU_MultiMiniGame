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
