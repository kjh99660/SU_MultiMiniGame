using System;
using System.Collections.Generic;

// 아케이드 관문 1묶음(5종). 프로토타입 HTML의 scenes.shatter, rail, mirrors, hunt, aegis를 옮겼다.
// 좌표와 공통 계산은 ArcadeRule 참고. 수치는 프로토타입 그대로다.

// 맞물림 금고: 검이 SPACE를 누르고 있으면 손잡이가 돌고, 금빛 홈이 겹칠 때 지팡이가 ENTER로 핀을 꽂는다. 핀 2개
public sealed class ArcadeShatterRule : ArcadeRule
{
    private int _n;
    private bool _pinning;
    private double _elapsed;
    private double _spin;
    private double _gate;
    private double _travel;
    private bool _meshed;

    public ArcadeShatterRule(int seed) : base(seed)
    {
        A = new Actor(182, 339);
        B = new Actor(776, 339) { Face = -1 };
        _spin = Between(0, Tau);
        _gate = _spin + Between(1.25, 2.45);
    }

    public override string Id => "shatter";
    public override string Name => "맞물림 금고";
    public override float Duration => 8f;
    public override bool Settled => _pinning && _n == 1;
    protected override int Milestone => _n;
    public override float Progress => (float)((_n + (_pinning && _n < 2 ? 0.7 : _meshed && _n < 2 ? 0.3 : 0)) / 2.0);

    public override string Hint => _meshed
        ? "홈이 겹쳤어요. 검은 손을 떼고 지팡이는 ENTER로 핀을 꽂아요."
        : "1P SPACE 꾹: 손잡이를 돌려 금빛 홈에 맞추기 · 2P 홈이 겹치면 ENTER";

    protected override bool Step(Pad p1, Pad p2, double dt)
    {
        _elapsed += dt;
        if (!_pinning)
        {
            if (p1.On)
            {
                double step = dt * (2.46 + Power * 0.10);
                _spin += step;
                _travel += step;
            }

            _meshed = _travel > 0.52 && Math.Abs(Shortest(_spin, _gate)) < 0.52 + (Magic + Power) * 0.045;
            if (p2.Action)
            {
                if (_meshed)
                {
                    _pinning = true;
                    _elapsed = 0;
                }
                else
                {
                    Hit();
                }
            }

            return false;
        }

        if (_elapsed < 0.42) return false;

        Hit();
        _n++;
        if (_n == 2) return true;

        _gate = _spin + Between(1.85, 3.1);
        _pinning = false;
        _travel = 0;
        _meshed = false;
        _elapsed = 0;
        return false;
    }

    public override void GetMarkers(List<RuleMarker> markers)
    {
        // 금고 다이얼. 홈이 겹치면 빛난다.
        markers.Add(Marker(480, 290, 0.7f, -1, _meshed));
        markers.Add(Marker(A.X, A.Y, 0.35f, 0, !_pinning && !_meshed));
        markers.Add(Marker(B.X, B.Y, 0.35f, 1, _meshed));
    }
}

// 광산 특급: 첫 광석은 지팡이가 봉인을 풀고 검이 깬다. 두 번째는 해골을 검이 띄우고 지팡이가 공중에서 쏜다.
public sealed class ArcadeRailRule : ArcadeRule
{
    private enum Phase
    {
        Sealed,
        Open,
        Skull,
        Air
    }

    private int _n;
    private Phase _phase;
    private double _ex;
    private double _ey;
    private double _catchY;
    private double _wait;
    private double _fly;
    private double _fromX;
    private double _fromY;

    public ArcadeRailRule(int seed) : base(seed)
    {
        A = new Actor(275, Lane(1));
        B = new Actor(143, Lane(1));
        Wave();
    }

    public override string Id => "rail";
    public override string Name => "광산 특급";
    public override float Duration => 9f;
    protected override int Milestone => _n;
    public override float Progress => _n == 2 ? 1f : (float)(_n * 0.5 + (_phase == Phase.Open || _phase == Phase.Air ? 0.25 : 0));

    private static double Lane(int k)
    {
        return 173 + k * 103;
    }

    private static readonly string[] LaneNames = { "위", "중간", "아래" };

    public override string Hint
    {
        get
        {
            double y = _phase == Phase.Air ? _catchY : _ey;
            string lane = LaneNames[Math.Max(0, Math.Min(2, (int)Math.Round((y - 173) / 103)))];
            string who = _phase == Phase.Sealed ? "2P ↑↓로 맞추고 ENTER로 봉인 풀기" : _phase == Phase.Air ? "2P ↑↓로 맞추고 ENTER로 공중의 해골 쏘기" : "1P W/S로 맞추고 가까이 오면 SPACE";
            return lane + " 선로가 목표예요. " + who;
        }
    }

    private void Wave()
    {
        int track = (int)Math.Floor(Roll() * 3);
        _ex = 798;
        _ey = Lane(track);
        _catchY = Lane((track + 1 + (int)Math.Floor(Roll() * 2)) % 3);
        _phase = _n == 0 ? Phase.Sealed : Phase.Skull;
        _wait = 0;
        _fly = 0;
    }

    private bool Ready()
    {
        bool wand = _phase == Phase.Sealed || _phase == Phase.Air;
        bool air = _phase == Phase.Air;
        Actor actor = wand ? B : A;
        double target = air ? _catchY : _ey;
        double tolerance = air ? 62 + Magic * 7 : wand ? 54 + Magic * 6 : 53 + Power * 5;
        bool aligned = Math.Abs(actor.Y - target) < tolerance;
        bool inRange = air ? _fly >= 0.54 : _ex < actor.X + (wand ? 554 + Magic * 25 : 160 + Power * 12);
        return aligned && inRange;
    }

    protected override bool Step(Pad p1, Pad p2, double dt)
    {
        Move(A, 0, p1.Y, dt, Speed * 1.24, 275, 275, Lane(0), Lane(2));
        Move(B, 0, p2.Y, dt, Speed * 1.24, 143, 143, Lane(0), Lane(2));

        if (_phase == Phase.Air)
        {
            _fly += dt;
            double k = Clamp(_fly / 0.87, 0, 1);
            _ex = Lerp(_fromX, 221, k);
            _ey = Lerp(_fromY, _catchY, k);
            if (p2.Action && Ready())
            {
                _n = 2;
                Hit();
                return true;
            }

            if (_fly > 1.85)
            {
                Hit();
                Wave();
            }

            return false;
        }

        _ex = Math.Max(319, _ex - dt * (_phase == Phase.Open ? 283 : 325));
        if (_ex == 319)
        {
            _wait += dt;
            if (_wait > 1.57 + ShieldMod * 0.20)
            {
                _ex = 638;
                _wait = 0;
                Hit();
            }
        }

        bool ready = Ready();
        if (_phase == Phase.Sealed && p2.Action && ready)
        {
            _phase = Phase.Open;
            _wait = 0;
            Hit();
        }
        else if (_phase != Phase.Sealed && p1.Action && ready)
        {
            Hit();
            if (_n == 0)
            {
                _n = 1;
                Wave();
            }
            else
            {
                _phase = Phase.Air;
                _fromX = _ex;
                _fromY = _ey;
                _fly = 0;
            }
        }

        return false;
    }

    public override void GetMarkers(List<RuleMarker> markers)
    {
        bool ready = Ready();
        bool wand = _phase == Phase.Sealed || _phase == Phase.Air;
        markers.Add(Marker(_ex, _ey, 0.45f, wand ? 1 : 0, ready));
        if (_phase == Phase.Air) markers.Add(Marker(221, _catchY, 0.4f, 1, ready));
        for (int k = 0; k < 3; k++) markers.Add(Marker(820, Lane(k), 0.12f, -1, false));
    }
}

// 반사 광선포: 검이 W/S로 위아래 문양을 고르고 SPACE를 누르고 있으면 거울이 고정된다. 지팡이가 거울 높이를 맞춰 ENTER. 문양 2개
public sealed class ArcadeMirrorsRule : ArcadeRule
{
    private int _n;
    private double _angle;
    private int _receiver = -1;
    private readonly double _offset;
    private readonly int _firstReceiver;
    private readonly int _topRune;
    private bool _braced;

    public ArcadeMirrorsRule(int seed) : base(seed)
    {
        _offset = Between(0, Tau);
        _firstReceiver = Roll() < 0.5 ? 0 : 1;
        _topRune = Roll() < 0.5 ? 0 : 1;
        A = new Actor(443, 330);
        B = new Actor(167, Between(177, 386));
    }

    public override string Id => "mirrors";
    public override string Name => "반사 광선포";
    public override float Duration => 9f;
    protected override int Milestone => _n;
    public override float Progress => _n / 2f;

    private int Wanted => _n == 0 ? _firstReceiver : 1 - _firstReceiver;

    public override string Hint => "1P " + (Wanted == 1 ? "S로 아래" : "W로 위") + " 문양을 골라 SPACE 꾹 · 2P ↑↓로 거울 높이에 맞춰 ENTER";

    private double MirrorY => 281 + 22 * Math.Sin(T * 1.07 + _offset);
    private double Mid => 273 + 8 * Math.Sin(T * 1.25 + _offset);

    private double ReceiverY(int index)
    {
        return index == 0 ? Mid - 83 : Mid + 83;
    }

    private int Aligned()
    {
        double endY = MirrorY + Math.Tan(_angle) * 324;
        for (int i = 0; i < 2; i++)
        {
            if (Math.Abs(ReceiverY(i) - endY) < 34 + Power * 6) return i;
        }

        return -1;
    }

    protected override bool Step(Pad p1, Pad p2, double dt)
    {
        Move(B, 0, p2.Y, dt, Speed, 167, 167, 137, 422);
        if (p1.Y != 0) _receiver = p1.Y < 0 ? 0 : 1;
        if (_receiver >= 0)
        {
            double tilt = Math.Atan2(ReceiverY(_receiver) - MirrorY, 799 - 475);
            _angle = Lerp(_angle, tilt, 1 - Math.Exp(-dt * 15));
        }

        A.Y = MirrorY + 66;
        _braced = p1.On;
        if (!p2.Action) return false;

        bool arrived = Math.Abs(B.Y - MirrorY) <= 38 + Magic * 6;
        if (!arrived) return false;

        Hit();
        if (_braced && Aligned() == Wanted)
        {
            _n++;
            if (_n == 2) return true;
        }

        return false;
    }

    public override void GetMarkers(List<RuleMarker> markers)
    {
        int aligned = Aligned();
        markers.Add(Marker(475, MirrorY, 0.4f, -1, _braced && aligned == Wanted));
        for (int i = 0; i < 2; i++) markers.Add(Marker(799, ReceiverY(i), 0.35f, 0, i == Wanted));
        markers.Add(Marker(B.X + 60, MirrorY, 0.25f, 1, Math.Abs(B.Y - MirrorY) <= 38));
    }
}

// 도깨비 야바위: 지팡이가 ENTER로 유령을 비춰 열쇠를 찾고, 섞인 뒤 검이 A·D로 골라 SPACE. 나온 도둑을 지팡이가 ENTER 꾹으로 붙잡는다.
public sealed class ArcadeHuntRule : ArcadeRule
{
    private static readonly double[] Cups = { 250, 480, 710 };
    private static readonly string[] Positions = { "왼쪽", "가운데", "오른쪽" };

    private enum Phase
    {
        Peek,
        Shuffle,
        Choose,
        Chase
    }

    private readonly double _wispOffset;
    private Phase _phase;
    private double _elapsed;
    private int _key;
    private readonly int[] _order = { 0, 1, 2 };
    private int _step;
    private readonly int[][] _swaps = new int[3][];
    private bool _revealed;
    private double _seenFor;
    private int _focus = -1;
    private double _inspectFor;
    private bool _lens;
    private double _capture;
    private bool _tethered;
    private double _wispTime;
    private double _origin;
    private readonly List<int> _empty = new List<int>();

    public ArcadeHuntRule(int seed) : base(seed)
    {
        A = new Actor(479, 372);
        B = new Actor(480, 306);
        _wispOffset = Between(-0.4, 0.4);
        _key = (int)Math.Floor(Between(0, 3));
        for (int i = 0; i < 3; i++)
        {
            int a = (int)Math.Floor(Between(0, 3));
            _swaps[i] = new[] { a, (a + 1 + (int)Math.Floor(Between(0, 2))) % 3 };
        }
    }

    public override string Id => "hunt";
    public override string Name => "도깨비 야바위";
    public override float Duration => 9f;
    protected override int Milestone => _phase == Phase.Chase ? 1 : 0;
    public override float Progress => (float)(_phase == Phase.Chase ? 0.52 + _capture * 0.47 : _phase == Phase.Choose ? 0.32 : _revealed ? 0.16 : 0);

    public override string Hint
    {
        get
        {
            if (_phase == Phase.Chase) return "2P ENTER를 꾹 누르고 유령을 따라가요.";
            if (_phase == Phase.Choose) return "1P A·D로 열쇠 든 유령에게 가서 SPACE";
            if (!_revealed) return "2P 방향키로 유령에게 가서 ENTER 꾹: 열쇠 비추기";
            return "열쇠는 " + Positions[Array.IndexOf(_order, _key)] + " 유령에게 있어요. 섞일 때 눈을 떼지 마세요.";
        }
    }

    private void CupPos(int slot, out double x, out double y)
    {
        x = Cups[slot];
        y = 261;
        if (_phase != Phase.Shuffle) return;

        int a = _swaps[_step][0];
        int b = _swaps[_step][1];
        if (slot != a && slot != b) return;

        double k = Clamp(_elapsed / 0.48, 0, 1);
        double ease = k * k * (3 - 2 * k);
        int dest = slot == a ? b : a;
        x = Lerp(x, Cups[dest], ease);
        y += Math.Sin(Math.PI * k) * (slot == a ? -48 : 48);
    }

    private void Wisp(out double x, out double y)
    {
        double left = Clamp(_origin - 104, 124, 594);
        x = left + 100 + 94 * Math.Sin(_wispTime * 2.13 + _wispOffset);
        y = 254 + 62 * Math.Sin(_wispTime * 2.51);
    }

    protected override bool Step(Pad p1, Pad p2, double dt)
    {
        Move(A, p1.X, 0, dt, Speed * 1.11, 170, 790, 372, 372);
        Move(B, p2.X, p2.Y, dt, Speed * 1.12, 89, 873, 123, 427);
        _elapsed += dt;

        if (_phase == Phase.Peek || _phase == Phase.Shuffle)
        {
            _lens = p2.On;
            int nearest = -1;
            double best = 160 + Magic * 12;
            if (_lens)
            {
                for (int k = 0; k < 3; k++)
                {
                    CupPos(k, out double cx, out double cy);
                    double d = Dist(B.X, B.Y, cx, cy);
                    if (d < best)
                    {
                        best = d;
                        nearest = k;
                    }
                }
            }

            _inspectFor = nearest == _focus ? _inspectFor + dt : 0;
            _focus = nearest;
            if (nearest >= 0 && _order[nearest] == _key && _inspectFor >= 0.075 && !_revealed)
            {
                _revealed = true;
                Hit();
            }
        }

        switch (_phase)
        {
            case Phase.Peek:
                if (_revealed) _seenFor += dt;
                if (_seenFor >= 0.61)
                {
                    _phase = Phase.Shuffle;
                    _elapsed = 0;
                }
                break;

            case Phase.Shuffle:
                if (_elapsed >= 0.48)
                {
                    int a = _swaps[_step][0];
                    int b = _swaps[_step][1];
                    int swap = _order[a];
                    _order[a] = _order[b];
                    _order[b] = swap;
                    _step++;
                    _elapsed = 0;
                    if (_step == _swaps.Length)
                    {
                        _phase = Phase.Choose;
                        _focus = -1;
                        _lens = false;
                    }
                }
                break;

            case Phase.Choose:
                if (p1.Action)
                {
                    int choice = 0;
                    for (int k = 1; k < 3; k++)
                    {
                        if (Math.Abs(Cups[k] - A.X) < Math.Abs(Cups[choice] - A.X)) choice = k;
                    }

                    if (Math.Abs(Cups[choice] - A.X) < 85 + Power * 11)
                    {
                        if (_order[choice] == _key)
                        {
                            _phase = Phase.Chase;
                            _elapsed = 0;
                            _wispTime = 0;
                            _origin = Cups[choice];
                            Hit();
                        }
                        else if (!_empty.Contains(choice))
                        {
                            _empty.Add(choice);
                            Hit();
                        }
                    }
                }
                break;

            case Phase.Chase:
                _wispTime += dt * (_tethered ? 0.70 : 1);
                Wisp(out double qx, out double qy);
                _lens = p2.On;
                _tethered = _lens && Dist(B.X, B.Y, qx, qy) < 140 + Magic * 13;
                _capture = Clamp(_capture + dt * (_tethered ? 1.43 : -0.49), 0, 1);
                if (_capture >= 1)
                {
                    Hit();
                    return true;
                }
                break;
        }

        return false;
    }

    public override void GetMarkers(List<RuleMarker> markers)
    {
        if (_phase == Phase.Chase)
        {
            Wisp(out double qx, out double qy);
            markers.Add(Marker(qx, qy, 0.45f, 1, _tethered));
            return;
        }

        for (int k = 0; k < 3; k++)
        {
            CupPos(k, out double x, out double y);
            bool keyHere = _order[k] == _key && (_phase == Phase.Peek && _revealed);
            markers.Add(Marker(x, y, 0.5f, _phase == Phase.Choose ? 0 : 1, keyHere || _focus == k));
        }
    }
}

// 영혼 올가미: 둘이 핵 양쪽에서 행동 키를 누르고 있으면 줄이 걸린다. 같이 움직여 핵을 빛나는 홈으로 끈다. 홈 2개. 핵이 쏘는 탄에 맞으면 잠깐 멈춘다.
public sealed class ArcadeAegisRule : ArcadeRule
{
    private sealed class Bolt
    {
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public bool Spent;
    }

    private double _coreX;
    private double _coreY;
    private double _coreVx;
    private double _coreVy;
    private double _socketX;
    private double _socketY;
    private readonly double _nextSocketX;
    private readonly double _nextSocketY;
    private int _stops;
    private double _startDistance;
    private double _pulse = 0.70;
    private double _turn;
    private readonly List<Bolt> _bolts = new List<Bolt>();
    private bool _linked;
    private bool _onCore;
    private double _attach;
    private double _energy;
    private double _seated;
    private double _stun;
    private double _invincible;

    public ArcadeAegisRule(int seed) : base(seed)
    {
        _coreX = Between(428, 526);
        _coreY = Between(248, 312);
        A = new Actor(_coreX - 132, _coreY + 29);
        B = new Actor(_coreX + 132, _coreY + 36);
        int side = (int)Math.Floor(Roll() * 4);
        double[] sx = { 140, -140, 37, -38 };
        double[] sy = { 28, -28, -110, 103 };
        double[] nx = { 125, -125, 99, -99 };
        double[] ny = { 73, -73, -83, 87 };
        _socketX = _coreX + sx[side];
        _socketY = _coreY + sy[side];
        _nextSocketX = _coreX - nx[side];
        _nextSocketY = _coreY - ny[side];
        _startDistance = Dist(_coreX, _coreY, _socketX, _socketY);
        _turn = Between(0, Tau);
    }

    public override string Id => "aegis";
    public override string Name => "영혼 올가미";
    public override float Duration => 8f;
    protected override int Milestone => _stops;
    public override float Progress => (float)_energy;

    public override string Hint
    {
        get
        {
            double dx = _socketX - _coreX;
            double dy = _socketY - _coreY;
            string side = Math.Abs(dx) > Math.Abs(dy) ? (dx < 0 ? "왼쪽" : "오른쪽") : dy < 0 ? "위" : "아래";
            return (_onCore ? "줄이 걸렸어요. 함께 " : "핵 양쪽에서 1P SPACE · 2P ENTER 꾹 · ") + "이번 홈은 핵에서 " + side + "쪽";
        }
    }

    private static double ThreadDistance(double ax, double ay, double bx, double by, double px, double py)
    {
        double dx = bx - ax;
        double dy = by - ay;
        double len = dx * dx + dy * dy;
        if (len < 1) return double.PositiveInfinity;

        double u = ((px - ax) * dx + (py - ay) * dy) / len;
        if (u < 0.16 || u > 0.84) return double.PositiveInfinity;

        return Math.Sqrt(Math.Pow(px - ax - dx * u, 2) + Math.Pow(py - ay - dy * u, 2));
    }

    protected override bool Step(Pad p1, Pad p2, double dt)
    {
        Move(A, p1.X, p1.Y, dt, Speed);
        Move(B, p2.X, p2.Y, dt, Speed);
        _pulse -= dt;
        _stun = Math.Max(0, _stun - dt);
        _invincible = Math.Max(0, _invincible - dt);

        if (_pulse <= 0)
        {
            _pulse = 1.13;
            _turn += 0.37;
            for (int k = 0; k < 8; k++)
            {
                double angle = _turn + k * Tau / 8;
                _bolts.Add(new Bolt { X = _coreX, Y = _coreY, Vx = Math.Cos(angle) * 187, Vy = Math.Sin(angle) * 187 });
            }
        }

        _bolts.RemoveAll(o => o.X <= 0 || o.X >= 960 || o.Y <= 50 || o.Y >= 513 || o.Spent);
        for (int i = 0; i < _bolts.Count; i++)
        {
            Bolt o = _bolts[i];
            o.X += o.Vx * dt;
            o.Y += o.Vy * dt;
            if (_invincible <= 0 && (Dist(o.X, o.Y, A.X, A.Y) < 18 || Dist(o.X, o.Y, B.X, B.Y) < 18))
            {
                o.Spent = true;
                Hit();
                _stun = 0.24;
                _invincible = 1.05 + ShieldMod * 0.25;
            }
        }

        double separation = Dist(A.X, A.Y, B.X, B.Y);
        bool strain = separation > 371 + 12 * (Power + Magic) || separation < 89;
        _linked = p1.On && p2.On && (_stun <= 0 || _onCore) && !strain;
        if (!_linked) _onCore = false;

        if (_linked && !_onCore && ThreadDistance(A.X, A.Y, B.X, B.Y, _coreX, _coreY) < 43 + (Power + Magic) * 4)
        {
            double dx = B.X - A.X;
            double dy = B.Y - A.Y;
            _attach = Clamp(((_coreX - A.X) * dx + (_coreY - A.Y) * dy) / (separation * separation), 0.20, 0.80);
            _onCore = true;
            Hit();
        }

        if (_onCore && _stun <= 0)
        {
            double x = Lerp(A.X, B.X, _attach);
            double y = Lerp(A.Y, B.Y, _attach);
            _coreVx += (x - _coreX) * 71 * dt;
            _coreVy += (y - _coreY) * 71 * dt;
            if (Dist(_coreX, _coreY, _socketX, _socketY) < 45 + Magic * 3)
            {
                _coreVx += (_socketX - _coreX) * 58 * dt;
                _coreVy += (_socketY - _coreY) * 58 * dt;
            }
        }

        double drag = Math.Exp(-(_onCore ? 12 : 7) * dt);
        _coreVx *= drag;
        _coreVy *= drag;
        _coreX = Clamp(_coreX + _coreVx * dt, 125, 835);
        _coreY = Clamp(_coreY + _coreVy * dt, 134, 425);

        double gap = Dist(_coreX, _coreY, _socketX, _socketY);
        _seated = _onCore && gap < 39 + Magic * 3 ? Math.Min(0.26, _seated + dt) : Math.Max(0, _seated - dt * 2.5);
        _energy = (_stops + Clamp(0.86 * (1 - gap / _startDistance) + 0.14 * _seated / 0.26, 0, 1)) * 0.5;
        if (_seated < 0.26) return false;

        _stops++;
        Hit();
        if (_stops == 2)
        {
            _energy = 1;
            return true;
        }

        _socketX = _nextSocketX;
        _socketY = _nextSocketY;
        _startDistance = Dist(_coreX, _coreY, _socketX, _socketY);
        _seated = 0;
        _energy = 0.5;
        return false;
    }

    public override void GetMarkers(List<RuleMarker> markers)
    {
        markers.Add(Marker(_coreX, _coreY, 0.45f, -1, _onCore));
        markers.Add(Marker(_socketX, _socketY, 0.5f, -1, true));
        for (int i = 0; i < _bolts.Count; i++) markers.Add(Marker(_bolts[i].X, _bolts[i].Y, 0.12f, -1, false));
    }
}
