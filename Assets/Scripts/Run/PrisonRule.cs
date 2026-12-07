using System;
using System.Collections.Generic;

// 지하 감옥. 새 시안(2026-12-07) HellDemoB.buildPrison을 옮겼다. 이전 미션(야바위·금고·종탑)은 없앴다.
// 세 단계를 차례로 풀어 열쇠 3개를 모으면 철문이 열린다. 방은 60초
//  1) 룬 사다리: 왼쪽(1P) 룬 1~5, 오른쪽(2P) 룬 A~E가 사다리 타기로 이어져 있다. 둘이 하나씩 눌러 이어진 짝을 모두 맞춘다.
//     틀리면 잠시 잠긴다. 결계 구역은 줄 3개 중 2짝
//  2) 쇠사슬 길: 문 앞 각자 색 선을 처음부터 끝까지 따라 걷는다. 선을 벗어나면 마지막 마디로 돌아가야 한다.
//  3) 간수 야바위: 2P가 아무 간수나 밝히면 금빛 간수가 드러나고, 1P가 그 간수를 잡는다. 간수들이 떠돌며 섞인 뒤
//     2P가 진짜 간수를 잡는다. 틀리면 다시 보여 준다.
// 결계 구역은 목표 2회이며 열쇠 3개를 다 모아야 2회가 된다(프로토타입과 같음).
// 보드 좌표는 프로토타입 픽셀(x 153~807, y 218~405)이며 월드에서는 가운데 기준으로 Scale을 곱하고 y를 뒤집는다.
// 깊이(z)는 DepthStretch배로 늘려 그린다. 거리 판정은 프로토타입처럼 y 차이에 DepthScale을 곱한다.
public sealed class PrisonRule : IMinigameRule, IRuleSounds, IRuleBrief, IRuleVisuals, IRuleCues, IRuleForms
{
    public const float RoomDuration = 60f;

    private const float Scale = 0.0125f;
    private const float DepthStretch = 1.5f;
    private const float CenterX = 480f;
    private const float CenterY = 305f;
    private const float DepthScale = 1.75f;
    private const float PathRadius = 23f;
    private const float TurnRadius = 54f;
    private const float RuneRadius = 32f;
    private const float WallZ = 2.45f;
    private const float CurbX = 4.45f;
    private const float CurbZ = 1.95f;

    private static readonly string[] StepNames = { "룬 사다리", "쇠사슬 길", "간수 야바위" };
    private static readonly string[] SignsLeft = { "1", "2", "3", "4", "5" };
    private static readonly string[] SignsRight = { "A", "B", "C", "D", "E" };

    private enum Warden
    {
        Waiting,
        Reveal,
        Catch,
        Watch,
        Shuffle,
        Guess,
        Done
    }

    private sealed class Ghost
    {
        public int Id;
        public float X;
        public float Y;
        public float Tx;
        public float Ty;
        public bool Lit;
    }

    private struct Trail
    {
        public float[] Xs;
        public float[] Ys;
        public int Next;
        public bool Off;
    }

    private struct Notice
    {
        public string Text;
        public float X;
        public float Y;
        public bool Good;
        public float At;
    }

    private struct Fx
    {
        public string Model;
        public float X;
        public float Z;
        public float Age;
    }

    private readonly Random _random;
    private readonly Random _wander;
    private readonly bool _boss;
    private readonly string[] _forms = new string[2];
    private readonly int[] _levels = new int[2];
    private readonly ToolMotor[] _motors = new ToolMotor[2];
    private readonly bool[] _used = new bool[2];
    private readonly float[] _ax = { 250f, 710f };
    private readonly float[] _ay = { 374f, 374f };

    // 룬 사다리
    private readonly float[] _rows;
    private readonly float[] _columns;
    private readonly int[] _rungs;
    private readonly int[] _links;
    private readonly int[] _armed = { -1, -1 };
    private readonly List<int[]> _pairs = new List<int[]>();
    private readonly int _sealGoal;
    private float _retryAt;

    // 쇠사슬 길
    private readonly Trail[] _trails = new Trail[2];

    // 간수 야바위
    private readonly int _ghostCount;
    private readonly int _keeper;
    private readonly float _watch;
    private readonly float _mix;
    private readonly List<Ghost> _ghosts = new List<Ghost>();
    private Warden _warden = Warden.Waiting;
    private float _wardenAge;

    private int _keys;
    private float _elapsed;
    private float _opening = -1f;
    private readonly Notice[] _notices = new Notice[2];
    private readonly List<Fx> _effects = new List<Fx>();
    private readonly List<string> _sounds = new List<string>();
    private readonly List<RuleCue> _cues = new List<RuleCue>();

    public PrisonRule(int mode, RuleContext context)
    {
        _random = new Random(context.Seed);
        _wander = new Random(context.Seed ^ 0x5bd1e995);
        _boss = context.Boss;
        Needed = context.Needed;
        for (int i = 0; i < 2; i++)
        {
            _forms[i] = RuleMath.FormId(context.FormIds, i);
            _levels[i] = RuleMath.Level(context.Levels, i);
        }

        _rows = _boss ? new[] { 254f, 311f, 368f } : new[] { 232f, 269f, 306f, 343f, 380f };
        _columns = _boss ? new[] { 303f, 421f, 539f, 657f } : new[] { 269f, 322f, 374f, 427f, 480f, 533f, 586f, 638f, 691f };
        _rungs = new int[_columns.Length];
        for (int i = 0; i < _rungs.Length; i++) _rungs[i] = (int)Math.Floor(_random.NextDouble() * (_rows.Length - 1));
        _links = new int[_rows.Length];
        for (int row = 0; row < _rows.Length; row++) _links[row] = Follow(row);
        _sealGoal = _boss ? 2 : _rows.Length;

        float[,] route = _boss
            ? new float[,] { { 448, 222 }, { 448, 282 }, { 370, 282 }, { 370, 369 }, { 283, 369 } }
            : new float[,] { { 448, 222 }, { 448, 282 }, { 370, 282 }, { 370, 351 }, { 298, 351 }, { 298, 397 }, { 225, 397 } };
        for (int p = 0; p < 2; p++)
        {
            int n = route.GetLength(0);
            _trails[p] = new Trail { Xs = new float[n], Ys = new float[n] };
            for (int k = 0; k < n; k++)
            {
                _trails[p].Xs[k] = p == 0 ? route[k, 0] : 960f - route[k, 0];
                _trails[p].Ys[k] = route[k, 1];
            }
        }

        _ghostCount = _boss ? 4 : 5;
        _keeper = _random.Next(_ghostCount);
        _watch = _boss ? 0.65f : 0.85f;
        _mix = _boss ? 1.48f : 2.45f;
    }

    // 사다리 타기: 왼쪽 줄에서 출발해 가로대를 만날 때마다 옆 줄로 건너간다.
    private int Follow(int row)
    {
        for (int i = 0; i < _rungs.Length; i++)
        {
            if (row == _rungs[i] || row == _rungs[i] + 1) row = 2 * _rungs[i] + 1 - row;
        }

        return row;
    }

    public string Name => "지하 감옥";
    public float Duration => RoomDuration;
    public int Complete { get; private set; }
    public int Needed { get; private set; }
    public int ActorCount => 2;

    public string Verb => "열쇠 3개를 모아 철문을 열어요.\n1. 룬 사다리: 사다리로 이어진 내 쪽 룬을 둘이 하나씩 눌러 짝을 맞춰요.\n2. 쇠사슬 길: 문 앞 내 색 선을 끝까지 따라 걸어요.\n3. 간수 야바위: 2P가 간수를 밝히면 1P가 금빛 간수를 잡아요.\n간수들이 섞이면 2P가 진짜 간수를 찾아 잡아요.";
    public void SetForms(string[] formIds)
    {
        for (int i = 0; i < 2; i++)
        {
            string id = RuleMath.FormId(formIds, i);
            if (id == _forms[i]) continue;
            _forms[i] = id;
            _motors[i] = default;
        }
    }

    // 간수 야바위 중에는 결계가 돌지 않는다(새 시안).
    public bool HoldsTurn => Step == 2;

    public string Sword => "1P   WASD 이동  ·  " + FormTools.Key(0, _forms[0]) + "  왼쪽 룬 누르기 → 금빛 간수 잡기";
    public string Wand => "2P   방향키 이동  ·  " + FormTools.Key(1, _forms[1]) + "  오른쪽 룬 누르기 → 간수 밝히기 · 진짜 간수 잡기";

    private int Step => Math.Min(_keys, 2);
    private bool Done => _opening >= 0f;
    private bool RuneLocked => _elapsed < _retryAt;

    private float Distance(int i, float x, float y)
    {
        float dx = _ax[i] - x;
        float dy = (_ay[i] - y) * DepthScale;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    private static float Distance(float ax, float ay, float bx, float by)
    {
        float dx = ax - bx;
        float dy = (ay - by) * DepthScale;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    private float Reach(int i)
    {
        float bonus;
        switch (FormTools.Family(_forms[i]))
        {
            case "rope": bonus = 15f; break;
            case "pickaxe":
            case "crystal":
            case "wand":
            case "lantern": bonus = 8f; break;
            default: bonus = 0f; break;
        }

        return 52f + _levels[i] * 2f + bonus;
    }

    private static float PlateX(int player)
    {
        return player == 0 ? 181f : 779f;
    }

    private bool Matched(int player, int row)
    {
        for (int i = 0; i < _pairs.Count; i++)
        {
            if (_pairs[i][player] == row) return true;
        }

        return false;
    }

    // 지금 그 사람이 행동하면 닿는 대상. kind 0 없음, 1 룬, 2 간수
    private int Target(int i, out int id, out float tx, out float ty)
    {
        id = -1;
        tx = ty = 0f;
        float best = float.MaxValue;
        int kind = 0;
        if (Step == 2 && (i == 1 ? _warden == Warden.Reveal || _warden == Warden.Guess : _warden == Warden.Catch))
        {
            for (int g = 0; g < _ghosts.Count; g++)
            {
                if (i == 0 && _ghosts[g].Id != _keeper) continue;
                float gap = Distance(i, _ghosts[g].X, _ghosts[g].Y);
                if (gap > Reach(i) || gap >= best) continue;
                best = gap;
                kind = 2;
                id = _ghosts[g].Id;
                tx = _ghosts[g].X;
                ty = _ghosts[g].Y;
            }
        }

        if (Step == 0 && !RuneLocked)
        {
            for (int row = 0; row < _rows.Length; row++)
            {
                if (Matched(i, row) || _armed[i] == row) continue;
                float gap = Distance(i, PlateX(i), _rows[row]);
                if (gap > RuneRadius || gap >= best) continue;
                best = gap;
                kind = 1;
                id = row;
                tx = PlateX(i);
                ty = _rows[row];
            }
        }

        return kind;
    }

    public string Hint
    {
        get
        {
            if (Done) return null;
            return StepNames[Step] + " · " + Prompt(0) + " · " + Prompt(1);
        }
    }

    private string Prompt(int i)
    {
        string who = (i + 1) + "P ";
        int kind = Target(i, out int id, out _, out _);
        if (kind != 0 && !_used[i])
        {
            string label = kind == 1 ? (i == 0 ? SignsLeft[id] : SignsRight[id]) + " 룬 누르기"
                : _warden == Warden.Reveal ? "간수 밝히기" : _warden == Warden.Catch ? "금빛 간수 잡기" : "간수 잡기";
            return who + FormTools.Key(i, _forms[i]) + " " + label;
        }

        if (kind != 0 && _used[i]) return who + (i == 0 ? "SPACE" : "ENTER") + " 놓고 다시 사용";

        switch (Step)
        {
            case 0:
                if (RuneLocked) return who + "룬 잠김 · 잠시 뒤 재시도";
                return who + (_armed[i] >= 0 ? "룬 선택 완료 · 짝이 누를 차례" : "사다리로 이어진 내 쪽 룬으로");
            case 1:
            {
                Trail trail = _trails[i];
                if (trail.Next >= trail.Xs.Length) return who + "내 길 완료 · 짝을 기다리기";
                if (trail.Next == 0) return who + "문 앞 내 색 출발점으로";
                return who + (trail.Off ? "마지막 마디로 돌아가기" : "내 색 선을 따라 걷기");
            }
            default:
                if (_warden == Warden.Watch) return who + "금빛 간수 기억";
                if (_warden == Warden.Shuffle) return who + "눈으로 따라가기";
                if (_warden == Warden.Reveal) return who + (i == 1 ? "아무 간수에게 접근" : "2P가 밝힐 때까지 대기");
                if (_warden == Warden.Catch) return who + (i == 0 ? "금빛 간수에게 접근" : "1P가 잡을 차례");
                if (_warden == Warden.Guess) return who + (i == 1 ? "따라간 간수에게 접근" : "2P가 고를 차례");
                return who + "대기";
        }
    }

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        _elapsed += deltaTime;
        AgeEffects(deltaTime);
        if (Done)
        {
            return _boss || _elapsed - _opening >= 1.1f ? MinigameResult.Success : MinigameResult.None;
        }

        PlayerInput[] inputs = { p1, p2 };
        for (int i = 0; i < 2; i++)
        {
            bool used = _motors[i].Step(deltaTime, inputs[i], FormTools.Gesture(_forms[i]));
            if (!inputs[i].Held) _used[i] = false;
            int kind = Target(i, out int id, out float tx, out float ty);
            if (kind == 0 || !used || _used[i]) continue;
            if (FormTools.Gesture(_forms[i]) == ToolGesture.Hold) _used[i] = true;
            Use(i, kind, id, tx, ty);
            if (Done) break;
        }

        if (!Done)
        {
            for (int i = 0; i < 2; i++)
            {
                float x = inputs[i].X;
                float y = -inputs[i].Y;
                float norm = Math.Max(1f, (float)Math.Sqrt(x * x + y * y));
                PlayerInput step = new PlayerInput { X = x / norm, Y = y / (norm * DepthScale) };
                RuleMath.Walk(ref _ax[i], ref _ay[i], step, deltaTime * ((_boss ? 263f : 224f) + _levels[i] * 8f), 153f, 807f, 218f, 405f);
            }

            if (Step == 1) FollowPaths();
            else if (Step == 2) WanderGhosts(deltaTime);
        }

        if (Done && _boss) return MinigameResult.Success;
        if (!Done && !_boss && _elapsed >= RoomDuration) return MinigameResult.Failure;
        return MinigameResult.None;
    }

    private void Use(int i, int kind, int id, float x, float y)
    {
        _cues.Add(RuleCue.Act(i));
        if (kind == 2)
        {
            Ghost keeper = _ghosts[_keeper];
            _sounds.Add(SoundId.PrisonHit);
            if (_warden == Warden.Reveal)
            {
                keeper.Lit = true;
                SetWarden(Warden.Catch);
                _sounds.Add(SoundId.PrisonReady);
            }
            else if (_warden == Warden.Guess && id == _keeper)
            {
                SetWarden(Warden.Done);
                Award(x, y);
            }
            else
            {
                // 1P가 금빛 간수를 잡으면, 또는 2P가 틀리면 금빛 간수를 다시 보여 주고 섞는다.
                if (i == 1)
                {
                    Note(i, "가짜! 금빛 간수를 다시 따라가요", x, y, false);
                    _sounds.Add(SoundId.PrisonMiss);
                    _cues.Add(RuleCue.Hurt(i));
                }

                keeper.Lit = true;
                SetWarden(Warden.Watch);
            }

            return;
        }

        _armed[i] = id;
        _sounds.Add(SoundId.PrisonClick);
        int left = _armed[0];
        int right = _armed[1];
        if (left < 0 || right < 0) return;

        _armed[0] = _armed[1] = -1;
        if (_links[left] != right)
        {
            _retryAt = _elapsed + (_boss ? 0.75f : 1.35f);
            Note(0, "짝 불일치 · 룬 잠김", PlateX(0), _rows[left], false);
            Note(1, "짝 불일치 · 룬 잠김", PlateX(1), _rows[right], false);
            _sounds.Add(SoundId.PrisonJam);
            _cues.Add(RuleCue.Hurt(0));
            _cues.Add(RuleCue.Hurt(1));
            return;
        }

        _pairs.Add(new[] { left, right });
        _sounds.Add(SoundId.PrisonPin);
        if (_pairs.Count >= _sealGoal) Award(PlateX(1), _rows[right]);
        else
        {
            Note(0, "룬 연결!", PlateX(0), _rows[left], true);
            Note(1, "룬 연결!", PlateX(1), _rows[right], true);
        }
    }

    private void SetWarden(Warden next)
    {
        _warden = next;
        _wardenAge = 0f;
        if (next == Warden.Shuffle) _sounds.Add(SoundId.PrisonShuffle);
    }

    private void Note(int i, string text, float x, float y, bool good)
    {
        _notices[i] = new Notice { Text = text, X = x, Y = y, Good = good, At = _elapsed };
    }

    private void Award(float x, float y)
    {
        _keys++;
        Complete = (int)Math.Floor(_keys * Needed / 3.0);
        _sounds.Add(SoundId.PrisonKey);
        _cues.Add(RuleCue.Banner("열쇠 " + _keys + "/3 · " + StepNames[_keys - 1], BannerTone.Good, 1f));
        WorldPosition at = ToWorld(x, y);
        _effects.Add(new Fx { Model = "prison_key", X = at.X, Z = at.Z });
        if (_keys == 2)
        {
            for (int id = 0; id < _ghostCount; id++)
            {
                Ghost g = new Ghost
                {
                    Id = id,
                    X = 244f + id * 472f / (_ghostCount - 1),
                    Y = 257f + (id % 2) * 39f + (float)_wander.NextDouble() * 16f
                };
                WanderPoint(out g.Tx, out g.Ty);
                _ghosts.Add(g);
            }

            SetWarden(Warden.Reveal);
        }

        if (_keys >= 3)
        {
            _opening = _elapsed;
            Complete = Needed;
            _cues.Add(RuleCue.Banner("철문 개방", BannerTone.Good, 1.2f));
            _cues.Add(RuleCue.Flash(1f, 0.9f, 0.6f, 0.3f, 0.3f));
            _sounds.Add(SoundId.Door);
        }
    }

    private void WanderPoint(out float x, out float y)
    {
        x = 214f + (float)_wander.NextDouble() * 532f;
        y = 237f + (float)_wander.NextDouble() * 146f;
    }

    private void WanderGhosts(float deltaTime)
    {
        float speed = _warden == Warden.Shuffle ? 113f : 67f;
        for (int k = 0; k < _ghosts.Count; k++)
        {
            Ghost g = _ghosts[k];
            float gap = Distance(g.X, g.Y, g.Tx, g.Ty);
            float step = (speed + g.Id * 4f) * deltaTime;
            if (gap <= step)
            {
                WanderPoint(out g.Tx, out g.Ty);
                continue;
            }

            float x = g.X + (g.Tx - g.X) * step / gap;
            float y = g.Y + (g.Ty - g.Y) * step / gap;
            bool blocked = false;
            for (int o = 0; o < _ghosts.Count && !blocked; o++)
            {
                Ghost other = _ghosts[o];
                if (other == g) continue;
                float near = Distance(other.X, other.Y, x, y);
                blocked = near < 64f && near < Distance(other.X, other.Y, g.X, g.Y);
            }

            if (blocked)
            {
                WanderPoint(out g.Tx, out g.Ty);
                continue;
            }

            g.X = x;
            g.Y = y;
        }

        _wardenAge += deltaTime;
        if (_warden == Warden.Watch && _wardenAge >= _watch)
        {
            _ghosts[_keeper].Lit = false;
            SetWarden(Warden.Shuffle);
        }
        else if (_warden == Warden.Shuffle && _wardenAge >= _mix)
        {
            SetWarden(Warden.Guess);
        }
    }

    private void FollowPaths()
    {
        for (int i = 0; i < 2; i++)
        {
            ref Trail trail = ref _trails[i];
            int n = trail.Xs.Length;
            if (trail.Next >= n) continue;

            float gx = trail.Xs[trail.Next];
            float gy = trail.Ys[trail.Next];
            int anchorIndex = Math.Max(0, trail.Next - 1);
            float px = trail.Xs[anchorIndex];
            float py = trail.Ys[anchorIndex];
            if (trail.Off)
            {
                if (Distance(i, px, py) <= PathRadius) trail.Off = false;
                continue;
            }

            if (Distance(i, gx, gy) <= PathRadius)
            {
                trail.Next++;
                _sounds.Add(SoundId.PrisonClick);
                continue;
            }

            if (trail.Next == 0) continue;

            // 지금 마디(가로 또는 세로 선) 위 가장 가까운 점
            float nx = gx == px ? gx : RuleMath.Clamp(_ax[i], Math.Min(gx, px), Math.Max(gx, px));
            float ny = gx == px ? RuleMath.Clamp(_ay[i], Math.Min(gy, py), Math.Max(gy, py)) : gy;
            bool turning = trail.Next > 1 && Distance(i, px, py) <= TurnRadius;
            if (!turning && Distance(i, nx, ny) > PathRadius)
            {
                trail.Off = true;
                _sounds.Add(SoundId.PrisonMiss);
                _cues.Add(RuleCue.Hurt(i));
            }
        }

        if (_trails[0].Next >= _trails[0].Xs.Length && _trails[1].Next >= _trails[1].Xs.Length)
        {
            Award(_trails[1].Xs[_trails[1].Xs.Length - 1], _trails[1].Ys[_trails[1].Ys.Length - 1]);
        }
    }

    private void AgeEffects(float deltaTime)
    {
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            Fx fx = _effects[i];
            fx.Age += deltaTime;
            if (fx.Age > 0.9f) _effects.RemoveAt(i);
            else _effects[i] = fx;
        }
    }

    private static WorldPosition ToWorld(float x, float y)
    {
        return new WorldPosition((x - CenterX) * Scale, 0f, (CenterY - y) * Scale * DepthStretch);
    }

    public WorldPosition GetActor(int index)
    {
        return ToWorld(_ax[index], _ay[index]);
    }

    public void GetMarkers(List<RuleMarker> markers)
    {
        if (Done) return;

        for (int i = 0; i < 2; i++)
        {
            if (Step == 1)
            {
                Trail trail = _trails[i];
                if (trail.Next >= trail.Xs.Length) continue;
                int at = trail.Off ? Math.Max(0, trail.Next - 1) : trail.Next;
                markers.Add(new RuleMarker { Position = ToWorld(trail.Xs[at], trail.Ys[at]), Radius = PathRadius * Scale * 1.3f, Player = i, Active = trail.Off });
                continue;
            }

            int kind = Target(i, out _, out float tx, out float ty);
            if (kind != 0) markers.Add(new RuleMarker { Position = ToWorld(tx, ty), Radius = 26f * Scale, Player = i, Active = true });
        }
    }

    public void DrainSounds(List<string> sounds)
    {
        sounds.AddRange(_sounds);
        _sounds.Clear();
    }

    public float Wheels => 0f;

    public void DrainCues(List<RuleCue> cues)
    {
        cues.AddRange(_cues);
        _cues.Clear();
    }

    private static void Add(List<RuleVisual> visuals, string model, float x, float y, float z, float scale = 1f, float yaw = 0f, float pitch = 0f)
    {
        visuals.Add(new RuleVisual { Model = model, Position = new WorldPosition(x, y, z), Scale = scale, Yaw = yaw, Pitch = pitch });
    }

    public void GetVisuals(List<RuleVisual> visuals)
    {
        RoomVisuals(visuals);
        if (Step == 0 && !Done) LadderVisuals(visuals);
        if (Step == 1 && !Done) TrailVisuals(visuals);
        if (Step == 2) GhostVisuals(visuals);

        for (int i = 0; i < _effects.Count; i++)
        {
            Fx fx = _effects[i];
            float t = fx.Age / 0.9f;
            Add(visuals, fx.Model, fx.X, 0.6f + t * 1.2f, fx.Z, 0.5f, fx.Age * 400f % 360f);
        }
    }

    // 쇠창살 벽(열쇠 3개면 가운데가 열린다), 횃불, 바닥 경계석, 열쇠 칸
    private void RoomVisuals(List<RuleVisual> visuals)
    {
        float open = Done ? Math.Min(1f, (_elapsed - _opening) / 0.8f) : 0f;
        for (int i = 0; i < 4; i++)
        {
            float x = -3f + i * 2f;
            bool door = i == 1 || i == 2;
            float shift = door ? (i == 1 ? -1f : 1f) * open * 1.6f : 0f;
            Add(visuals, "prison_bars", x + shift, 0f, WallZ);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            Add(visuals, "prison_torch", side * 4.75f, 0f, WallZ, 0.9f);
            float flicker = 1f + 0.12f * (float)Math.Sin(_elapsed * 13f + side);
            Add(visuals, "forge_flame", side * 4.75f, 0.88f, WallZ, 0.32f * flicker, _elapsed * 50f % 360f);
            Add(visuals, "@light_fire", side * 4.6f, 1.2f, WallZ - 0.4f, 1.6f * flicker);
        }

        for (int i = 0; i < 9; i++)
        {
            float x = -4f + i;
            Add(visuals, "prison_curb", x, 0f, CurbZ);
            Add(visuals, "prison_curb", x, 0f, -CurbZ);
        }

        for (int i = 0; i < 4; i++)
        {
            float z = -1.5f + i;
            Add(visuals, "prison_curb", -CurbX, 0f, z, 1f, 90f);
            Add(visuals, "prison_curb", CurbX, 0f, z, 1f, 90f);
        }

        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 0.55f;
            bool owned = i < _keys;
            Add(visuals, owned ? "prison_key" : "prison_key_slot", x, 1.55f, WallZ - 0.2f, 0.45f, owned ? _elapsed * 120f % 360f : 0f);
        }
    }

    // 사다리: 줄(가로)과 가로대(세로)를 짧은 조각으로 깐다. 맞춘 짝의 길은 금빛. 양 끝에 룬 돌(점 개수 = 번호)
    private void LadderVisuals(List<RuleVisual> visuals)
    {
        const float Seg = 16f;
        bool[,] lit = new bool[_rows.Length, _columns.Length + 1];
        bool[] litRung = new bool[_columns.Length];
        for (int p = 0; p < _pairs.Count; p++)
        {
            int row = _pairs[p][0];
            for (int c = 0; c < _columns.Length; c++)
            {
                lit[row, c] = true;
                if (row == _rungs[c] || row == _rungs[c] + 1)
                {
                    litRung[c] = true;
                    row = 2 * _rungs[c] + 1 - row;
                }
            }

            lit[row, _columns.Length] = true;
        }

        for (int r = 0; r < _rows.Length; r++)
        {
            float from = PlateX(0) + 24f;
            for (int c = 0; c <= _columns.Length; c++)
            {
                float to = c < _columns.Length ? _columns[c] : PlateX(1) - 24f;
                for (float x = from; x < to; x += Seg)
                {
                    WorldPosition at = ToWorld(x + Seg * 0.5f, _rows[r]);
                    Add(visuals, lit[r, c] ? "prison_rail_gold" : "prison_rail", at.X, 0.01f, at.Z);
                }

                from = to;
            }
        }

        for (int c = 0; c < _columns.Length; c++)
        {
            float y0 = _rows[_rungs[c]];
            float y1 = _rows[_rungs[c] + 1];
            for (float y = y0; y < y1; y += Seg / DepthStretch)
            {
                WorldPosition at = ToWorld(_columns[c], y + Seg / DepthStretch * 0.5f);
                Add(visuals, litRung[c] ? "prison_rail_gold" : "prison_rail", at.X, 0.012f, at.Z, 1f, 90f);
            }
        }

        for (int p = 0; p < 2; p++)
        {
            for (int r = 0; r < _rows.Length; r++)
            {
                WorldPosition at = ToWorld(PlateX(p), _rows[r]);
                bool matched = Matched(p, r);
                bool armed = _armed[p] == r;
                string stone = matched ? "prison_rune_gold" : armed ? (p == 0 ? "prison_rune_sword" : "prison_rune_wand") : RuneLocked ? "prison_rune_locked" : "prison_rune";
                Add(visuals, stone, at.X, 0f, at.Z);
                for (int k = 0; k <= r; k++)
                {
                    float off = (k - r * 0.5f) * 0.11f;
                    Add(visuals, "prison_rune_pip", at.X + off, 0.32f, at.Z - 0.12f);
                }
            }
        }
    }

    // 쇠사슬 길: 각자 색 선. 지나온 마디는 금빛, 남은 마디는 색
    private void TrailVisuals(List<RuleVisual> visuals)
    {
        for (int p = 0; p < 2; p++)
        {
            Trail trail = _trails[p];
            for (int k = 1; k < trail.Xs.Length; k++)
            {
                bool done = k < trail.Next;
                float x0 = trail.Xs[k - 1];
                float y0 = trail.Ys[k - 1];
                float x1 = trail.Xs[k];
                float y1 = trail.Ys[k];
                float length = Distance(x0, y0, x1, y1);
                int count = Math.Max(1, (int)(length / 14f));
                bool vertical = x0 == x1;
                for (int s = 0; s < count; s++)
                {
                    float t = (s + 0.5f) / count;
                    WorldPosition at = ToWorld(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t);
                    string model = done ? "prison_trail_done" : p == 0 ? "prison_trail_sword" : "prison_trail_wand";
                    Add(visuals, model, at.X, 0.01f, at.Z, 1f, vertical ? 90f : 0f);
                }
            }

            WorldPosition end = ToWorld(trail.Xs[trail.Xs.Length - 1], trail.Ys[trail.Ys.Length - 1]);
            Add(visuals, "prison_pedestal", end.X, 0f, end.Z, 0.35f);
        }
    }

    // 떠도는 간수(유령). 금빛 간수는 열쇠를 든다.
    private void GhostVisuals(List<RuleVisual> visuals)
    {
        for (int i = 0; i < _ghosts.Count; i++)
        {
            Ghost g = _ghosts[i];
            WorldPosition at = ToWorld(g.X, g.Y);
            float bob = 0.1f + (float)Math.Sin(_elapsed * 3f + g.Id * 1.3f) * 0.06f;
            float sway = (float)Math.Sin(_elapsed * 2f + g.Id) * 12f;
            Add(visuals, g.Lit ? "prison_ghost_gold" : "prison_ghost", at.X, bob, at.Z, 1f, sway);
            if (g.Lit) Add(visuals, "prison_key", at.X, 0.85f + bob, at.Z, 0.4f, _elapsed * 180f % 360f);
        }
    }

    // 다가갈 대상까지 화살표(행동하면 닿으면 금색)
    public void GetArrows(List<RuleArrow> arrows)
    {
        if (Done) return;

        for (int i = 0; i < 2; i++)
        {
            int kind = Target(i, out _, out float tx, out float ty);
            if (kind == 0) continue;
            WorldPosition from = GetActor(i);
            WorldPosition to = ToWorld(tx, ty);
            arrows.Add(new RuleArrow { From = new WorldPosition(from.X, 0.9f, from.Z), To = new WorldPosition(to.X, 0.5f, to.Z), Player = i, Ready = !_used[i] });
        }
    }

    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
    }
}
