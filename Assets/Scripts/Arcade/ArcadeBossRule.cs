using System;
using System.Collections.Generic;

// 아케이드 최종전 「마녀의 역류」. 프로토타입 HTML의 HellFusionBoss를 옮겼다.
// 마녀가 탄을 쏘면 이번 원정에서 지나온 세 관문의 장치(축소판)를 차례로 거쳐 탄을 강화하고, 금빛 박자에 둘이 반격한다.
// 1파는 장치 1개, 2파는 2개, 3파는 3개를 거친다. 3파까지 맞히면 승리. 42초
// 장치에서 6.8초 안에 조작을 못 하거나 반격 박자를 놓치면 탄이 튕긴다(부엉이 깃털이 있으면 한 번 되찾아 준다).
// 좌표는 프로토타입 3D 좌표이며 월드로 옮길 때 z 부호만 뒤집는다(프로토타입은 마녀가 -z, 이 프로젝트는 +z가 안쪽).
public sealed class ArcadeBossRule : IMinigameRule
{
    private const double Tau = Math.PI * 2.0;
    private const double Power = 0.0;
    private const double Magic = 0.0;
    private const double ShieldMod = 0.0;
    private const double SpeedMod = 1.0;

    private static readonly double[][] Slots = { new[] { -2.7, 0.79, 1.05 }, new[] { 0, 0.91, -0.10 }, new[] { 2.7, 0.79, 1.05 } };
    private static readonly double[] CastPoint = { 0, 2.52, -2.77 };
    private static readonly double[] Heart = { 0, 2.87, -3.09 };
    private static readonly string[] Sides = { "왼쪽", "가운데", "오른쪽" };
    private static readonly string[] Tones = { "낮은 음", "가운데 음", "높은 음" };

    // 장치 이름, 질량, 양력, 회전
    private struct Tag
    {
        public string Name;
        public double Mass;
        public double Lift;
        public double Spin;

        public Tag(string name, double mass, double lift, double spin)
        {
            Name = name;
            Mass = mass;
            Lift = lift;
            Spin = spin;
        }
    }

    private static readonly Dictionary<string, Tag> Tags = new Dictionary<string, Tag>
    {
        { "shatter", new Tag("금고", 0.23, -0.10, 0.38) },
        { "rail", new Tag("선로", 0.60, -0.18, 0.13) },
        { "forge", new Tag("모루", 0.47, -0.12, 0.08) },
        { "mirrors", new Tag("반사경", -0.13, 0.35, -0.23) },
        { "volley", new Tag("토스", -0.18, 0.64, 0.26) },
        { "bridge", new Tag("도개교", 0.35, 0.06, -0.42) },
        { "hunt", new Tag("도깨비", -0.23, 0.33, 0.41) },
        { "brew", new Tag("솥", 0.42, 0.05, -0.18) },
        { "bells", new Tag("종탑", 0.21, 0.12, 0.54) },
        { "aegis", new Tag("올가미", -0.08, 0.28, -0.54) },
        { "siege", new Tag("투석기", 0.55, 0.37, 0.16) },
        { "portrait", new Tag("사진기", -0.10, 0.22, -0.12) },
        { "glass", new Tag("유리관", -0.23, 0.45, 0.48) },
        { "post", new Tag("인장", 0.18, -0.05, -0.22) },
        { "floe", new Tag("빙판", 0.22, 0.18, -0.44) },
        { "tram", new Tag("분기기", 0.38, -0.13, 0.27) },
        { "loom", new Tag("베틀", -0.19, 0.18, -0.51) },
        { "drill", new Tag("착암기", 0.56, -0.25, 0.72) },
        { "lanterns", new Tag("등불", -0.11, 0.33, 0.21) },
        { "resonance", new Tag("공명판", 0.13, 0.32, -0.35) }
    };

    private static readonly string[] Names =
    {
        "shatter", "rail", "forge", "mirrors", "volley", "bridge", "hunt", "brew", "bells", "aegis",
        "siege", "portrait", "glass", "post", "floe", "tram", "loom", "drill", "lanterns", "resonance"
    };

    private enum Phase
    {
        Cast,
        Incoming,
        Transfer,
        Retry,
        Work,
        Counter,
        Miss,
        Ward,
        Return,
        Impact
    }

    private struct Pad
    {
        public double X;
        public double Y;
        public bool Hit;
        public bool On;
    }

    private sealed class Work
    {
        public string Id;
        public double T;
        public int Phase;
        public double Value;
        public double Tool;
        public bool Armed;
        public readonly double[] X = new double[2];
        public readonly double[] Y = new double[2];
        public readonly int[] Selector = { 1, 1 };
        public readonly int[] Facing = new int[2];
        public readonly bool[] On = new bool[2];
        public readonly bool[] Flags = new bool[2];
        public double Offset;
        public double Goal;
        public int Side;
        public int Note;
        public double Aim;
        public double Width;
    }

    private readonly string[] _route = new string[3];
    private readonly int _birth;
    private int _wave;
    private int _index;
    private Phase _phase;
    private double _elapsed;
    private double _remaining;
    private Work _work;
    private double _pressure;
    private readonly double[] _counter = new double[2];
    private double _joinUntil = -1;
    private Phase _returnTo;

    private readonly double[] _ballP = new double[3];
    private readonly double[] _ballV = new double[3];
    private double _mass;
    private double _lift;
    private double _spin;
    private int _layers;
    private double _flight;
    private double _gravity;
    private double _departure;

    private bool _ward;
    private MinigameResult _outcome;

    // route: 이번 원정의 관문 Id 순서. 장치가 없는 Id는 건너뛰고 모자라면 장치 목록 앞에서 채운다.
    public ArcadeBossRule(IList<string> route, int seed, bool ward)
    {
        int count = 0;
        for (int i = 0; route != null && i < route.Count && count < 3; i++)
        {
            string id = route[i];
            if (id == null || !Tags.ContainsKey(id) || Array.IndexOf(_route, id) >= 0) continue;
            _route[count++] = id;
        }

        for (int i = 0; i < Names.Length && count < 3; i++)
        {
            if (Array.IndexOf(_route, Names[i]) >= 0) continue;
            _route[count++] = Names[i];
        }

        _birth = ((seed % 3) + 3) % 3;
        _remaining = Duration;
        _ward = ward;
        BeginWave();
    }

    public string Name => "마녀의 역류";
    public float Duration => 42f;
    public int Complete => _outcome == MinigameResult.Success ? 3 : _wave;
    public int Needed => 3;
    public int ActorCount => 2;
    // 부엉이 깃털을 썼다.
    public bool WardSpent { get; private set; }
    public float Remaining => (float)_remaining;
    // 마지막 반격이 날아가는 중. 시간이 더 흐르지 않는다.
    public bool Settled => _wave == 2 && (_phase == Phase.Return || _phase == Phase.Impact);

    public float Progress
    {
        get
        {
            if (_outcome == MinigameResult.Success) return 1f;
            int n = _wave;
            double value = (n * (n + 1) * 0.5 + n + _layers + (_phase == Phase.Return || _phase == Phase.Impact ? 0.70 : 0)) / 9.0;
            return (float)Math.Max(0, Math.Min(0.99, value));
        }
    }

    public string Hint
    {
        get
        {
            if (_phase == Phase.Work)
            {
                Help(out string a, out string b);
                return Tags[_work.Id].Name + " · 1P: " + a + " / 2P: " + b;
            }

            if (_phase == Phase.Counter) return Opening ? "지금! 1P SPACE · 2P ENTER로 반격" : "금빛 틈에 1P SPACE, 2P ENTER. 동시에 누르지 않아도 돼요.";

            string path = "";
            for (int i = 0; i <= _wave && i < 3; i++) path += (i > 0 ? " → " : "") + Tags[_route[i]].Name;
            return (_wave + 1) + "번째 마녀탄 · " + path;
        }
    }

    public void Force(MinigameResult result)
    {
        if (_outcome == MinigameResult.None) _outcome = result;
    }

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        if (_outcome != MinigameResult.None) return _outcome;

        bool committed = Settled;
        double d = RuleMath.Clamp(deltaTime, 0f, 0.1f);
        if (!committed) d = Math.Min(d, _remaining);
        if (!committed) _remaining = Math.Max(0, _remaining - d);

        if (Step(d, ToPad(p1), ToPad(p2))) _outcome = MinigameResult.Success;
        else if (_remaining <= 0 && !Settled) _outcome = MinigameResult.Failure;

        return _outcome;
    }

    private static Pad ToPad(PlayerInput input)
    {
        return new Pad { X = input.X, Y = -input.Y, Hit = input.Action, On = input.Action || input.Held };
    }

    private static double Clamp(double value, double lo, double hi)
    {
        return value < lo ? lo : value > hi ? hi : value;
    }

    private static bool Norm(double n, double target, double tolerance)
    {
        return Math.Abs(n - target) <= tolerance;
    }

    // ---- 탄의 흐름 ----

    private double[] Destination()
    {
        double[] p = Slots[_index];
        return new[] { p[0], p[1] + 0.91, p[2] + 0.02 };
    }

    private void BeginWave()
    {
        _index = 0;
        _phase = Phase.Cast;
        _elapsed = 0;
        Array.Copy(CastPoint, _ballP, 3);
        Array.Clear(_ballV, 0, 3);
        _mass = 1;
        _spin = 0;
        _lift = 0;
        _layers = 0;
    }

    private void Fly(Phase phase, double[] to, double duration, double arc)
    {
        _gravity = arc * (1 + 0.18 * _mass - 0.21 * _lift);
        _phase = phase;
        _elapsed = 0;
        _flight = duration;
        _departure = phase == Phase.Transfer ? 0.24 : phase == Phase.Return ? 0.16 : 0;
        for (int i = 0; i < 3; i++) _ballV[i] = (to[i] - _ballP[i]) / duration + (i == 1 ? _gravity * duration * 0.5 : 0);
    }

    private bool Travel(double dt)
    {
        if (_departure > 0)
        {
            double hold = Math.Min(_departure, dt);
            _departure -= hold;
            dt -= hold;
        }

        double step = Math.Min(dt, _flight - _elapsed);
        for (int j = 0; j < 3; j++) _ballP[j] += _ballV[j] * step - (j == 1 ? 0.5 * _gravity * step * step : 0);
        _ballV[1] -= _gravity * step;
        _elapsed += step;
        return _elapsed >= _flight - 0.0001;
    }

    private Work Mechanism()
    {
        int side = (_wave + _index + _birth) % 2 != 0 ? 1 : -1;
        string id = _route[_index];
        return new Work
        {
            Id = id,
            Offset = side * 0.7,
            Goal = side * Clamp(0.56 + 0.12 * _spin - 0.045 * (_mass - 1), 0.40, 0.76),
            Side = side,
            Note = (_birth + _wave + _index) % 3,
            Aim = 0.30 + Magic * 0.04,
            Width = 0.28 + Power * 0.035
        };
    }

    private void Dock()
    {
        Array.Copy(Destination(), _ballP, 3);
        _work = Mechanism();
        _phase = Phase.Work;
        _elapsed = 0;
        _pressure = 6.8 + ShieldMod * 1.1;
        _counter[0] = _counter[1] = 0;
    }

    private void BeginCounter()
    {
        _phase = Phase.Counter;
        _elapsed = 0;
        _counter[0] = _counter[1] = 0;
        _joinUntil = -1;
        Array.Copy(Destination(), _ballP, 3);
    }

    private bool GoldBeat => _elapsed % (2.05 - 0.045 * _wave) >= 0.34 && _elapsed % (2.05 - 0.045 * _wave) <= 1.39 + 0.08 * ShieldMod;
    private bool Opening => GoldBeat || _elapsed <= _joinUntil;

    private void Commit()
    {
        Tag tag = Tags[_work.Id];
        _layers++;
        _mass += tag.Mass;
        _lift += tag.Lift;
        _spin += tag.Spin * _work.Side;
        if (_index < _wave)
        {
            _index++;
            Fly(Phase.Transfer, Destination(), 0.65 + 0.10 * _mass, 5.7);
        }
        else
        {
            BeginCounter();
        }
    }

    private void Backlash()
    {
        _counter[0] = _counter[1] = 0;
        _returnTo = _phase;
        _elapsed = 0;
        double[] p = Destination();
        if (_ward)
        {
            _ward = false;
            WardSpent = true;
            Fly(Phase.Ward, p, 0.60, 8.0);
            return;
        }

        Fly(Phase.Miss, new[] { p[0] + (_index == 2 ? -0.91 : 0.91), 0.21, p[2] + 0.69 }, 0.51, 8.1);
    }

    private void Resume()
    {
        if (_returnTo == Phase.Counter)
        {
            BeginCounter();
        }
        else if (_phase == Phase.Ward)
        {
            Array.Copy(Destination(), _ballP, 3);
            _phase = Phase.Work;
            _elapsed = 0;
            _pressure = 6.8 + ShieldMod * 1.1;
        }
        else
        {
            Dock();
        }
    }

    // 이기면 true
    private bool Step(double dt, Pad a, Pad b)
    {
        switch (_phase)
        {
            case Phase.Cast:
                _elapsed += dt;
                if (_elapsed > 0.83) Fly(Phase.Incoming, Destination(), 0.85, 5.6);
                break;

            case Phase.Incoming:
            case Phase.Transfer:
            case Phase.Retry:
                if (Travel(dt))
                {
                    if (_phase == Phase.Retry) Resume();
                    else Dock();
                }
                break;

            case Phase.Work:
            {
                Work k = _work;
                k.T += dt;
                _elapsed += dt;
                _pressure -= dt;
                Controls(k, a, b, dt);
                bool done = Operate(k, a, b, dt);
                k.On[0] = a.On;
                k.On[1] = b.On;
                if (done) Commit();
                else if (_pressure <= 0) Backlash();
                break;
            }

            case Phase.Counter:
                _elapsed += dt;
                if ((a.Hit || b.Hit) && GoldBeat) _joinUntil = Math.Max(_joinUntil, _elapsed + 0.36);
                if (a.Hit) _counter[0] = 1.12 + Power * 0.1;
                if (b.Hit) _counter[1] = 1.12 + Magic * 0.1;
                _counter[0] = Math.Max(0, _counter[0] - dt);
                _counter[1] = Math.Max(0, _counter[1] - dt);
                if (_counter[0] > 0 && _counter[1] > 0)
                {
                    if (Opening) Fly(Phase.Return, Heart, 0.69 + 0.095 * _mass - 0.09 * _lift, 7.2);
                    else Backlash();
                    break;
                }

                if (_elapsed > 3.55 + ShieldMod * 0.55) Backlash();
                break;

            case Phase.Miss:
                if (Travel(dt)) Fly(Phase.Retry, Destination(), 0.58, 7.2);
                break;

            case Phase.Ward:
                if (Travel(dt)) Resume();
                break;

            case Phase.Return:
                if (Travel(dt))
                {
                    _phase = Phase.Impact;
                    _elapsed = 0;
                }
                break;

            case Phase.Impact:
                _elapsed += dt;
                if (_elapsed > 0.68)
                {
                    _wave++;
                    if (_wave >= 3) return true;
                    BeginWave();
                }
                break;
        }

        return false;
    }

    // ---- 장치 ----

    private void Controls(Work k, Pad a, Pad b, double dt)
    {
        for (int j = 0; j < 2; j++)
        {
            Pad p = j == 0 ? a : b;
            k.X[j] = Clamp(k.X[j] + p.X * dt * 1.25 * SpeedMod, -1, 1);
            if (k.Id == "mirrors" && j == 0)
            {
                if (p.Y != 0) k.Y[j] = Math.Sign(p.Y) * Math.Abs(k.Goal);
            }
            else
            {
                k.Y[j] = Clamp(k.Y[j] + p.Y * dt * 1.25 * SpeedMod, -1, 1);
            }

            if (p.X != 0)
            {
                k.Facing[j] = Math.Sign(p.X);
                k.Selector[j] = p.X < 0 ? 0 : 2;
            }
            else if (p.Y < -0.2)
            {
                k.Selector[j] = 1;
            }
        }
    }

    private void GoldBand(Work k, out double lo, out double hi)
    {
        switch (k.Id)
        {
            case "shatter": lo = 0.38 - Power * 0.025; hi = 0.72 + Power * 0.025; return;
            case "forge": lo = 0.45 - Magic * 0.02; hi = 0.85 + Magic * 0.02; return;
            case "glass": lo = 0.46 - Magic * 0.02; hi = 0.84 + Magic * 0.02; return;
            case "siege": lo = 0.55; hi = 1; return;
            case "volley": lo = 0; hi = 0.71; return;
            default: lo = 0; hi = 0.65; return;
        }
    }

    private bool InBand(Work k)
    {
        GoldBand(k, out double lo, out double hi);
        return k.Value >= lo && k.Value <= hi;
    }

    private double Coil(Work k)
    {
        return 0.5 + 0.5 * Math.Sin(k.T * (3.2 + _spin * 0.27) + k.Offset);
    }

    private bool Operate(Work k, Pad a, Pad b, double dt)
    {
        switch (k.Id)
        {
            case "shatter":
                if (a.On)
                {
                    k.Armed = true;
                    k.Value = (k.Value + dt * (InBand(k) ? 0.40 : 0.74) * (1 + 0.06 * _spin)) % 1;
                }

                k.Flags[0] = k.Armed && InBand(k);
                k.Flags[1] = false;
                return k.Flags[0] && !a.On && b.Hit;

            case "rail":
                k.Flags[0] = Norm(k.Y[0], k.Goal, k.Width);
                k.Flags[1] = Norm(k.Y[1], k.Goal, k.Aim);
                if (k.Phase == 0 && b.Hit && k.Flags[1]) k.Phase = 1;
                return k.Phase != 0 && a.Hit && k.Flags[0];

            case "forge":
                k.Value = Clamp(k.Value + dt * (b.On ? 0.82 : -0.36) / (0.93 + 0.07 * _mass), 0, 0.78);
                k.Flags[0] = k.Phase > 0;
                k.Flags[1] = InBand(k);
                if (k.Phase == 0 && a.Hit && k.Flags[1]) k.Phase = 1;
                return k.Phase != 0 && b.Hit && !a.Hit;

            case "mirrors":
                k.Flags[0] = a.On && Norm(k.Y[0], k.Goal, k.Width);
                k.Flags[1] = Norm(k.Y[1], -k.Goal * 0.67, k.Aim);
                return k.Flags[0] && k.Flags[1] && b.Hit;

            case "volley":
                k.Value = Coil(k);
                if (k.Phase == 0 && a.Hit && InBand(k))
                {
                    k.Phase = 1;
                    k.Tool = k.T;
                }

                if (k.Phase == 1 && b.Hit && Norm(k.X[1], k.Goal, k.Aim) && k.T - k.Tool > 0.12)
                {
                    k.Phase = 2;
                    k.Tool = k.T;
                }

                return k.Phase == 2 && a.Hit && k.T - k.Tool > 0.09;

            case "bridge":
                if (a.X != 0) k.Facing[0] = Math.Sign(a.X);
                k.Flags[0] = a.On && k.Facing[0] == k.Side;
                k.Flags[1] = Norm(k.X[1], -k.Goal, k.Aim);
                k.Value = Clamp(k.Value + dt * (k.Flags[0] ? 3.0 : -2), 0, 1);
                return k.Value > 0.62 && k.Flags[0] && k.Flags[1] && b.Hit;

            case "hunt":
                if (k.Phase == 0 && b.On)
                {
                    k.Value += dt;
                    if (k.Value >= 0.18) k.Phase = 1;
                }

                if (k.Phase == 1 && a.Hit && k.Selector[0] == k.Note)
                {
                    k.Phase = 2;
                    k.Value = 0;
                }

                if (k.Phase == 2)
                {
                    k.Flags[1] = Norm(k.X[1], k.Goal + 0.12 * Math.Sin(k.T * 2.6), k.Aim + 0.06);
                    k.Value = Clamp(k.Value + dt * (b.On && k.Flags[1] ? 2.6 : -1.1), 0, 1);
                    return k.Value >= 1;
                }

                return false;

            case "brew":
                k.Flags[0] = Norm(k.X[0], k.Goal, k.Width);
                k.Flags[1] = Norm(k.X[1], k.Goal, k.Aim);
                if (k.Phase == 0 && b.On && k.Flags[1]) k.Armed = true;
                if (k.Armed && !b.On)
                {
                    k.Armed = false;
                    if (k.Flags[1])
                    {
                        k.Phase = 1;
                        k.Tool = k.T;
                    }
                }

                if (k.Phase != 0)
                {
                    double drop = k.T - k.Tool;
                    if (drop >= 0.14 && drop <= 0.49 && k.Flags[0] && a.On) return true;
                    if (drop > 0.49) k.Phase = 0;
                }

                return false;

            case "bells":
                if (k.Phase == 0 && a.Hit && k.Selector[0] == k.Note) k.Phase = 1;
                return k.Phase != 0 && b.Hit && k.Selector[1] == k.Note;

            case "aegis":
                if (k.Phase == 0 && a.On && b.On && a.X < -0.1 && b.X > 0.1) k.Phase = 1;
                if (k.Phase != 0 && a.On && b.On && a.X * k.Side > 0.15 && b.X * k.Side > 0.15) k.Value += dt * 2.7;
                return k.Value >= 1;

            case "siege":
                if (k.Phase == 0 && a.On)
                {
                    k.Armed = true;
                    k.Value = Clamp(k.Value + dt * 0.91, 0, 1);
                }

                k.Flags[0] = InBand(k);
                k.Flags[1] = Norm(k.Y[1], k.Goal, k.Aim);
                if (k.Armed && !a.On)
                {
                    k.Armed = false;
                    if (k.Flags[0]) k.Phase = 1;
                    else k.Value = 0;
                }

                return k.Phase != 0 && k.Flags[1] && b.Hit;

            case "portrait":
                if (a.On && k.Selector[0] == k.Note) k.Value = Clamp(k.Value + dt * 2.6, 0, 1);
                else k.Value = 0;
                k.Flags[0] = k.Value >= 0.93;
                k.Flags[1] = Norm(k.X[1], k.Goal, k.Aim);
                return k.Flags[0] && k.Flags[1] && b.Hit;

            case "glass":
            {
                bool sealed_ = !b.On && InBand(k);
                k.Value = Clamp(k.Value + dt * (b.On ? 0.65 : sealed_ ? 0 : -0.29), 0, 1);
                if (a.X * k.Side > 0.1 && k.Value > 0.14) k.Tool += Math.Abs(a.X) * dt * 2.7;
                k.Flags[0] = k.Tool > 0.61;
                k.Flags[1] = InBand(k);
                return k.Flags[0] && k.Flags[1] && !b.On && a.Hit;
            }

            case "post":
                if (a.Hit && k.Selector[0] == k.Note) k.Phase = 1;
                k.Flags[0] = k.Phase != 0;
                k.Flags[1] = k.Selector[1] == k.Note;
                return k.Phase != 0 && k.Flags[1] && b.Hit;

            case "floe":
                if (k.Phase == 0 && a.Hit && Norm(k.X[0], k.Goal, k.Width) && Norm(k.Y[0], -k.Goal * 0.52, k.Width)) k.Phase = 1;
                if (k.Phase != 0 && b.On && Norm(k.Y[1], k.Goal, k.Aim)) k.Value += dt * 2.1;
                return k.Value >= 1;

            case "tram":
                if (b.Hit && k.Facing[1] == k.Side) k.Phase = 1;
                k.Value = Coil(k);
                return k.Phase != 0 && a.Hit && InBand(k);

            case "loom":
            {
                int row = k.Phase == 0 ? k.Side : -k.Side;
                int dye = k.Phase == 0 ? k.Note : 2 - k.Note;
                if (a.On && Norm(k.Y[0], row * 0.55, k.Width) && b.Hit && k.Selector[1] == dye) k.Phase++;
                return k.Phase >= 2;
            }

            case "drill":
                k.Flags[1] = b.On && k.Selector[1] == k.Note;
                if (k.Flags[1]) k.Phase = 1;
                if (k.Flags[1] && a.On && Norm(k.X[0], k.Goal, k.Width)) k.Value += dt * 2.25 / (0.84 + 0.16 * _mass);
                return k.Value >= 1;

            case "lanterns":
                k.Flags[0] = Norm(k.X[0], k.Goal, k.Width) && a.On;
                k.Flags[1] = Norm(k.Y[1], -k.Goal, k.Aim) && b.On;
                k.Value = Clamp(k.Value + dt * (k.Flags[0] && k.Flags[1] ? 2.75 : -0.9), 0, 1);
                return k.Value >= 0.88;

            case "resonance":
                if (k.Phase == 0 && b.Hit && k.Selector[1] == k.Note)
                {
                    k.Phase = 1;
                    k.Tool = k.T;
                }

                return k.Phase != 0 && k.T - k.Tool > 0.12 && a.Hit && Norm(k.X[0], k.Goal, k.Width);
        }

        return false;
    }

    // 장치별 안내(프로토타입 help)
    private void Help(out string a, out string b)
    {
        Work k = _work;
        double g = k.Goal;
        string side = k.Side < 0 ? "왼쪽" : "오른쪽";
        string dir = k.Side < 0 ? "A" : "D";
        string ws = g < 0 ? "위" : "아래";
        string Key(int j, int l) => (j == 1 ? new[] { "←", "↑", "→" } : new[] { "A", "W", "D" })[l];
        string Aim(int j, bool horizontal, double target, string ready)
        {
            double delta = target - (horizontal ? k.X[j] : k.Y[j]);
            if (Math.Abs(delta) < (j == 1 ? k.Aim : k.Width) * 0.91) return ready;
            string key = j == 1 ? (horizontal ? (delta > 0 ? "→" : "←") : (delta > 0 ? "↓" : "↑")) : (horizontal ? (delta > 0 ? "D" : "A") : (delta > 0 ? "S" : "W"));
            return key + " " + (horizontal ? "가로 조준" : "높이 조준");
        }

        switch (k.Id)
        {
            case "shatter":
                a = k.Flags[0] ? "손잡이에서 손 떼기" : "SPACE 유지 · 금빛 홈까지 회전";
                b = k.Flags[0] && !k.On[0] ? "ENTER · 핀 꽂기" : "검이 홈에 멈추면 ENTER";
                return;
            case "rail":
                a = Aim(0, false, g, k.Phase != 0 ? "SPACE · 광석 베기" : "봉인이 풀릴 때까지 대기");
                b = Aim(1, false, g, k.Phase != 0 ? "봉인 해제" : "ENTER · 봉인 깨기");
                return;
            case "forge":
                a = k.Phase != 0 ? "담금질 대기" : k.Flags[1] ? "SPACE · 지금 두드리기" : "금빛이면 SPACE";
                b = k.Phase != 0 ? (k.On[1] ? "ENTER 뗐다 눌러 담금질" : "ENTER · 담금질") : "ENTER 꾹 · 달구기";
                return;
            case "mirrors":
                a = k.Flags[0] ? "SPACE 꾹 · 거울 고정" : "W는 위, S는 아래 · SPACE 꾹";
                b = Aim(1, false, -g * 0.67, k.Flags[0] ? "ENTER · 발사" : "거울이 고정되면 ENTER") + " " + (ws == "위" ? "위 △" : "아래 ◇");
                return;
            case "volley":
                a = k.Phase == 0 ? (k.Value < 0.71 ? "SPACE · 올려치기" : "공이 내려올 때 SPACE") : k.Phase == 2 ? "SPACE · 마무리 스매시" : "토스 기다리기";
                b = k.Phase == 1 ? Aim(1, true, g, "ENTER · 검에게 토스") : "민트 고리에서 토스 준비";
                return;
            case "bridge":
                a = dir + " · " + side + " 보고 SPACE 유지";
                b = Aim(1, true, -g, k.Value > 0.62 ? "ENTER · 방패 반격" : "방패 뒤에서 기다리기");
                return;
            case "hunt":
                a = k.Phase == 0 ? "열쇠 든 유령을 기억해!" : k.Phase == 1 ? Key(0, k.Note) + " · " + Sides[k.Note] + " 유령에 SPACE" : "도둑을 놓치지 마!";
                b = k.Phase < 2 ? "ENTER 꾹 · 열쇠 비추기" : Aim(1, true, g + 0.12 * Math.Sin(k.T * 2.6), "ENTER 꾹 · 유령 잡기");
                return;
            case "brew":
                a = Aim(0, true, g, "SPACE 꾹 · 솥 받치기");
                b = k.Phase != 0 ? "호박이 떨어지는 중" : Aim(1, true, g, k.Armed && k.Flags[0] && k.On[0] ? "ENTER 떼기 · 호박 놓기" : "ENTER 꾹 · 호박 들기");
                return;
            case "bells":
                a = k.Phase != 0 ? "지팡이 차례" : Key(0, k.Note) + " · " + Tones[k.Note] + " SPACE";
                b = k.Phase != 0 ? Key(1, k.Note) + " · 같은 음 ENTER" : "검의 음 듣기";
                return;
            case "aegis":
                a = k.Phase == 0 ? "A + SPACE 유지 · 왼쪽 매듭" : dir + " + SPACE · 함께 끌기";
                b = k.Phase == 0 ? "→ + ENTER 유지 · 오른쪽 매듭" : (k.Side < 0 ? "←" : "→") + " + ENTER · 함께 끌기";
                return;
            case "siege":
                a = k.Phase != 0 ? "탄 유도 기다리기" : k.Value >= 0.55 ? "SPACE 떼기 · 투석" : "SPACE 유지 · 투석기 당기기";
                b = Aim(1, false, g, k.Phase != 0 ? "ENTER · 점화" : "탄 유도 준비");
                return;
            case "portrait":
                a = Key(0, k.Note) + " + SPACE 유지 · " + new[] { "왼쪽 베기", "치켜들기", "오른쪽 베기" }[k.Note];
                b = Aim(1, true, g, k.Flags[0] ? "ENTER · 촬영" : "포즈 고정 기다리기");
                return;
            case "glass":
                a = k.Flags[0] && k.Flags[1] && !k.On[1] ? "SPACE · 틀 닫기" : dir + " 꾹 · 관 돌리기";
                b = k.Flags[1] ? "ENTER 떼고 크기 유지" : "ENTER 꾹 · 유리 불기";
                return;
            case "post":
                a = k.Phase != 0 ? "도장 찍었어!" : Key(0, k.Note) + " · " + new[] { "달", "별", "왕관" }[k.Note] + " 도장 SPACE";
                b = Key(1, k.Note) + " · " + Sides[k.Note] + " 우편함 ENTER";
                return;
            case "floe":
                a = Norm(k.X[0], g, k.Width) ? Aim(0, false, -g * 0.52, k.Phase != 0 ? "구조 완료" : "SPACE · 유령 태우기") : Aim(0, true, g, "");
                b = Aim(1, false, g, "ENTER 꾹 · 줄 감기");
                return;
            case "tram":
                a = k.Phase != 0 ? (k.Value < 0.65 ? "SPACE · 지금 제동" : "금빛 제동선 기다리기") : "분기 고정 대기";
                b = (k.Side < 0 ? "←" : "→") + " + ENTER · 선로 고정";
                return;
            case "loom":
            {
                int row = k.Phase == 0 ? k.Side : -k.Side;
                int dye = k.Phase == 0 ? k.Note : 2 - k.Note;
                a = Aim(0, false, row * 0.55, "SPACE 유지 · 날실 열기");
                b = Key(1, dye) + " · " + new[] { "해", "달", "별" }[dye] + " 실로 ENTER";
                return;
            }
            case "drill":
                a = Aim(0, true, g, "SPACE 꾹 · 균열 뚫기");
                b = Key(1, k.Note) + " + ENTER 꾹 · 균열 비추기";
                return;
            case "lanterns":
                a = Aim(0, true, g, "SPACE 유지 · 인형 고정");
                b = Aim(1, false, -g, "ENTER 유지 · 등불 고정");
                return;
            default:
                a = Aim(0, true, g, k.Phase != 0 ? "SPACE · 발판 도약" : "깃발 기다리기");
                b = Key(1, k.Note) + " · " + Sides[k.Note] + " 깃발 ENTER";
                return;
        }
    }

    // ---- 좌표 ----

    private static WorldPosition World(double x, double y, double z)
    {
        return new WorldPosition((float)x, (float)y, (float)-z);
    }

    // 두 사람은 탄이 향하는(또는 머무는) 장치 앞에 선다.
    public WorldPosition GetActor(int index)
    {
        double[] p = Slots[Math.Max(0, Math.Min(2, _index))];
        return World(p[0] + (index == 0 ? -0.55 : 0.55), 0, p[2] + 0.75);
    }

    public void GetMarkers(List<RuleMarker> markers)
    {
        for (int i = 0; i < 3; i++)
        {
            double[] p = Slots[i];
            bool active = i == _index && _phase == Phase.Work;
            markers.Add(new RuleMarker { Position = World(p[0], 0, p[2]), Radius = 0.7f, Player = -1, Active = active });
        }

        markers.Add(new RuleMarker { Position = World(_ballP[0], 0, _ballP[2]), Radius = 0.25f, Player = -1, Active = _phase == Phase.Counter && Opening });
        if (_phase == Phase.Counter)
        {
            for (int i = 0; i < 2; i++) markers.Add(new RuleMarker { Position = GetActor(i), Radius = 0.3f, Player = i, Active = _counter[i] > 0 });
        }
    }
}
