using System;
using System.Collections.Generic;

// 아케이드 관문(미니게임) 규칙의 공통 부분. 프로토타입 HTML의 HellMinis.create를 옮겼다.
// 관문 좌표는 프로토타입 무대와 같은 960×540 픽셀 좌표이며 y는 아래가 +다.
// 월드로 옮길 때는 ((x − 480) × 0.0125, 0, (270 − y) × 0.0125)로 바꾼다. 아케이드 맵(Arcade 프리팹) 바닥이 이 크기다.
// 아케이드는 형태 보정이 없다. 프로토타입 mods(power, magic, shield, speed)가 모두 0인 값으로 고정했다.
public abstract class ArcadeRule : IMinigameRule, IRuleCues
{
    public const double Tau = Math.PI * 2.0;
    public const float WorldScale = 0.0125f;

    protected const double Power = 0.0;
    protected const double Magic = 0.0;
    protected const double ShieldMod = 0.0;
    protected const double Speed = 373.0;

    // 프로토타입 입력 하나. Y는 아래가 +다.
    protected struct Pad
    {
        public double X;
        public double Y;
        public bool Action;
        public bool Held;
        public bool On => Action || Held;
    }

    protected sealed class Actor
    {
        public double X;
        public double Y;
        public int Face = 1;

        public Actor(double x, double y)
        {
            X = x;
            Y = y;
        }
    }

    private uint _rng;
    private MinigameResult _outcome;

    protected Actor A;
    protected Actor B;
    // 관문이 시작된 뒤 흐른 시간
    protected double T;

    protected ArcadeRule(int seed)
    {
        _rng = unchecked((uint)seed);
    }

    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract float Duration { get; }
    // 진행도 0 ~ 1
    public abstract float Progress { get; }
    // 결과가 정해져 시간이 더 흐르지 않는 구간
    public virtual bool Settled => false;
    public abstract string Hint { get; }

    // 목표 단계 수와 지금 단계(HellGoals)
    public int Needed => Steps;
    public int Complete => _outcome == MinigameResult.Success ? Steps : Math.Min(Steps, Milestone);
    protected virtual int Steps => 2;
    protected abstract int Milestone { get; }
    public int ActorCount => 2;

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        if (_outcome != MinigameResult.None) return _outcome;

        double dt = RuleMath.Clamp(deltaTime, 0f, 0.1f);
        T += dt;
        bool win = Step(ToPad(p1), ToPad(p2), dt);
        if (win) _outcome = MinigameResult.Success;
        return _outcome;
    }

    // 개발용, 아케이드 진행용. 결과를 강제로 정한다.
    public void Force(MinigameResult result)
    {
        if (_outcome == MinigameResult.None) _outcome = result;
    }

    // 이기면 true
    protected abstract bool Step(Pad p1, Pad p2, double dt);

    private static Pad ToPad(PlayerInput input)
    {
        return new Pad { X = input.X, Y = -input.Y, Action = input.Action, Held = input.Held };
    }

    // 프로토타입 roll(): Math.imul(1664525, rng) + 1013904223
    protected double Roll()
    {
        _rng = unchecked(1664525u * _rng + 1013904223u);
        return _rng / 4294967296.0;
    }

    // 프로토타입 hit()은 효과 연출용으로 난수를 하나 쓴다. 같은 시드에서 같은 결과가 나오도록 그 자리에서 난수를 하나 버린다.
    // 프로토타입 hit()은 화면을 0.11만큼 덜컹이게 한다(HellMiniStage 카메라: 진폭 jolt × 0.32, 광산 특급은 위아래 × 0.43). 흔들림이 많다는 피드백으로 0.6배
    protected void Hit()
    {
        Roll();
        _cues.Add(RuleCue.Jolt(0.11f, (Id == "rail" ? 0.43f : 0.32f) * 0.6f, Id == "rail"));
    }

    private readonly List<RuleCue> _cues = new List<RuleCue>();

    public void DrainCues(List<RuleCue> cues)
    {
        cues.AddRange(_cues);
        _cues.Clear();
    }

    protected double Between(double lo, double hi)
    {
        return lo + Roll() * (hi - lo);
    }

    protected static double Clamp(double value, double lo, double hi)
    {
        return value < lo ? lo : value > hi ? hi : value;
    }

    protected static double Lerp(double a, double b, double t)
    {
        return a + (b - a) * t;
    }

    protected static double Dist(double ax, double ay, double bx, double by)
    {
        double dx = ax - bx;
        double dy = ay - by;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    protected static double Shortest(double a, double b)
    {
        return Math.Atan2(Math.Sin(a - b), Math.Cos(a - b));
    }

    // 프로토타입 move(): 기본 범위는 [55, 905] × [128, 437]
    protected static void Move(Actor p, double x, double y, double dt, double speed, double minX = 55, double maxX = 905, double minY = 128, double maxY = 437)
    {
        double d = Math.Max(1.0, Math.Sqrt(x * x + y * y));
        p.X = Clamp(p.X + x / d * speed * dt, minX, maxX);
        p.Y = Clamp(p.Y + y / d * speed * dt, minY, maxY);
        if (x != 0) p.Face = Math.Sign(x);
    }

    public static WorldPosition World(double x, double y, double height = 0)
    {
        return new WorldPosition((float)((x - 480.0) * WorldScale), (float)height, (float)((270.0 - y) * WorldScale));
    }

    public WorldPosition GetActor(int index)
    {
        Actor actor = index == 0 ? A : B;
        return World(actor.X, actor.Y);
    }

    public abstract void GetMarkers(List<RuleMarker> markers);

    protected static RuleMarker Marker(double x, double y, float radius, int player, bool active)
    {
        return new RuleMarker { Position = World(x, y), Radius = radius, Player = player, Active = active };
    }
}
