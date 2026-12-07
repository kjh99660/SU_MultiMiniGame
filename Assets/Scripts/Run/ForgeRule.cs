using System;
using System.Collections.Generic;

// 대장간 「펄펄 대장간」. 새 시안(2026-12-07) HellDemoB.buildForge를 옮겼다. 이전 세 방식(달구기·붙잡기·새기기)은 없앴다.
// 한 번의 단조:
//  1) 둘이 각자 색 손잡이로 간다(손잡이 자리는 매번 바뀐다).
//  2) 1P A/D, 2P ←/→를 같은 방향으로 눌러 가운데 모루판을 돌린다. 서로 반대면 돌지 않는다.
//  3) 판의 표식이 타격 자리에 오면 둘이 함께 키를 놓는다(지나치면 천천히 되돌린다).
//  4) 각자 색 타격 원에서 단조한다. 절반을 채우면 원이 반대쪽으로 옮겨져 따라가야 한다.
//     형태마다 입력이 다르다(FormTools.Gesture). 동시에 치면 협동 보너스, 먼저 끝내면 짝을 돕는다.
//  5) 둘 다 다 채우면 1회. 목표 횟수(방 3, 결계 2)를 채우면 성공. 방은 60초
// 좌표: 프로토타입 판 좌표 (x, y)를 규칙 좌표 (x, -y)로 쓴다(새 시안의 판은 모루판이 원점). 모루판은 맵 가운데(반지름 1.46).
// 판 범위는 x ±4.55, y ±2.96으로 맵 바닥(12 × 7) 안에 들어온다. 손잡이 크랭크는 손잡이 자리에서 바깥쪽으로 0.72 떨어져 있다.
public sealed class ForgeRule : IMinigameRule, IRuleBrief, IRuleSounds, IRuleVisuals, IRuleCues, IRuleForms
{
    public const float RoomDuration = 60f;

    // 새 시안 판은 원점 중심이다(이전 대장간 판은 y 0~5라 2.5를 썼다). 2.5를 그대로 두면 판 절반이 바닥 뒤로 밀려난다.
    private const float DepthCenter = 0f;
    private const float CrankOffset = 0.72f;
    // 화로(프로토타입 chamber 앞 왼쪽 -4.55, 3.30)
    private const float HearthX = -4.55f;
    private const float HearthY = 3.30f;
    private const float HandleReach = 0.62f;
    private const float CenterRadius = 1.46f;
    private const float PlateRadius = 1.24f;
    private const float EdgeX = 4.55f;
    private const float EdgeY = 2.96f;
    private const float ShiftAt = 0.5f;
    private const float BrakeRate = 4.2f;
    private const float FlashTime = 0.46f;
    private const float SwingTime = 0.18f;
    private const int ProgressDots = 10;

    private static readonly string Mission = "매번 새 손잡이로 가서 둘이 같은 방향으로 모루판을 돌려요.\n판의 표식이 타격 자리에 오면 함께 키를 놓아요.\n각자 색 원에서 단조하고, 원이 옮겨지면 따라가요.\n둘 다 다 두드리면 한 자루 완성이에요.";

    // 1P(왼쪽)·2P(오른쪽) 타격 자리 후보와 손잡이 후보(프로토타입 판 좌표). 1P는 x를 뒤집는다.
    private static readonly float[,] SpotSites = { { 2.42f, -1.62f }, { 2.57f, -1.57f }, { 2.43f, 1.57f }, { 2.55f, 1.53f } };
    private static readonly float[,] HandleSites = { { 0.68f, -2.56f }, { 0.70f, 2.55f }, { 3.91f, -0.02f }, { 4.15f, 0.18f } };

    private enum Phase
    {
        Turn,
        Strike
    }

    private struct Tool
    {
        public bool Pressed;
        public bool At;
        public float HitAt;
        public float Next;
    }

    private struct Spark
    {
        public float X;
        public float Z;
        public float Age;
        public int Count;
        public bool Strong;
    }

    private readonly Random _random;
    private readonly bool _boss;
    private readonly float _power;
    private readonly float _tolerance;
    private readonly float _turnSpeed;
    private readonly string[] _forms = new string[2];
    private readonly int[] _levels = new int[2];
    private readonly ToolMotor[] _motors = new ToolMotor[2];

    private readonly float[] _ax = new float[2];
    private readonly float[] _ay = new float[2];
    private readonly bool[] _moving = new bool[2];

    private readonly float[] _hx = new float[2];
    private readonly float[] _hy = new float[2];
    private readonly int[] _handleIndex = { -1, -1 };
    private readonly List<int>[] _unusedHandles = { new List<int>(), new List<int>() };
    private readonly float[] _sx = new float[2];
    private readonly float[] _sy = new float[2];
    private readonly int[] _spotIndex = { -1, -1 };
    private readonly int[] _openingSpot = { -1, -1 };
    private readonly float[] _marks = new float[2];
    private readonly float[] _progress = new float[2];
    private readonly bool[] _shifted = new bool[2];
    private readonly Tool[] _tools = new Tool[2];
    private readonly int[] _turnInput = new int[2];

    private Phase _phase;
    private float _angle;
    private float _spin;
    private float _goal;
    private bool _recovering;
    private float _elapsed;
    private float _flash;
    private float _combo;
    private float _crank;
    private readonly float[] _swing = { -1f, -1f };
    private readonly List<Spark> _sparks = new List<Spark>();
    private readonly List<string> _sounds = new List<string>();
    private readonly List<RuleCue> _cues = new List<RuleCue>();
    private bool _brakeShown;

    public ForgeRule(int mode, RuleContext context)
    {
        _random = new Random(context.Seed);
        _boss = context.Boss;
        Needed = context.Needed;
        _power = _boss ? 1.32f : 1.12f;
        _tolerance = _boss ? 0.27f : 0.25f;
        _turnSpeed = _boss ? 1f : 0.88f;
        for (int i = 0; i < 2; i++)
        {
            _forms[i] = RuleMath.FormId(context.FormIds, i);
            _levels[i] = RuleMath.Level(context.Levels, i);
            _tools[i].HitAt = float.NegativeInfinity;
        }

        NewStock();
        for (int i = 0; i < 2; i++)
        {
            _ax[i] = _hx[i];
            _ay[i] = _hy[i];
        }
    }

    public string Name => "펄펄 대장간";
    public float Duration => RoomDuration;
    public int Complete { get; private set; }
    public int Needed { get; private set; }
    public int ActorCount => 2;

    public string Verb => Mission;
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

    public bool HoldsTurn => false;

    public string Sword => "1P   WASD 이동  ·  손잡이에서 A·D(2P와 같은 방향)  ·  " + FormTools.Key(0, _forms[0]) + " " + FormTools.ForgeAction(_forms[0]);
    public string Wand => "2P   방향키 이동  ·  손잡이에서 ←→(1P와 같은 방향)  ·  " + FormTools.Key(1, _forms[1]) + " " + FormTools.ForgeAction(_forms[1]);

    private static float Wrap(float angle)
    {
        return (float)Math.Atan2(Math.Sin(angle), Math.Cos(angle));
    }

    private float Gap => Wrap(_goal - _angle);
    private float StopGap => Gap - _spin * Math.Abs(_spin) / (2f * BrakeRate);
    private bool Playing => Complete < Needed && _flash <= 0f;

    private float Reach(int i)
    {
        float bonus;
        switch (FormTools.Family(_forms[i]))
        {
            case "rope": bonus = 0.68f; break;
            case "pickaxe": bonus = 0.10f; break;
            case "barrel": bonus = 0.29f; break;
            case "wand": bonus = 0.21f; break;
            default: bonus = 0f; break;
        }

        return 0.57f + _levels[i] * 0.027f + bonus;
    }

    private bool AtHandle(int i)
    {
        return RuleMath.Distance(_ax[i], _ay[i], _hx[i], _hy[i]) <= HandleReach;
    }

    private bool OnRing(int i)
    {
        return RuleMath.Distance(_ax[i], _ay[i], _sx[i], _sy[i]) <= Reach(i);
    }

    private bool CanAssist(int i)
    {
        return _shifted[i] && _progress[i] < 0.88f && OnRing(i);
    }

    // 망치·열쇠는 박자, 나무통은 굴리기, 양동이는 테두리, 그 밖 누르기 형태는 연타
    private string ModeOf(int i)
    {
        string family = FormTools.Family(_forms[i]);
        if (family == "hammer" || family == "key") return "beat";
        if (family == "barrel") return "roll";
        if (family == "bucket") return "rim";
        ToolGesture gesture = FormTools.Gesture(_forms[i]);
        return gesture == ToolGesture.Tap ? "mash" : gesture == ToolGesture.Hold ? "hold" : "charge";
    }

    private float Beat => _elapsed / 0.92f % 1f;
    private bool BeatReady => Beat < 0.38f;

    private static void Spot(int player, int index, out float x, out float y)
    {
        float side = player == 0 ? -1f : 1f;
        x = side * SpotSites[index, 0];
        y = SpotSites[index, 1];
    }

    private void NewStock()
    {
        for (int i = 0; i < 2; i++)
        {
            // 손잡이: 아직 안 쓴 자리 중에서(전과 다른 곳)
            List<int> pool = _unusedHandles[i];
            if (pool.Count == 0)
            {
                for (int k = 0; k < HandleSites.GetLength(0); k++) pool.Add(k);
            }

            int pick;
            do
            {
                pick = pool[_random.Next(pool.Count)];
            }
            while (pick == _handleIndex[i] && pool.Count > 1);

            pool.Remove(pick);
            _handleIndex[i] = pick;
            float side = i == 0 ? -1f : 1f;
            _hx[i] = side * HandleSites[pick, 0];
            _hy[i] = HandleSites[pick, 1];

            // 타격 자리: 전 자리, 처음 자리와 다른 곳
            int spot;
            do
            {
                spot = _random.Next(SpotSites.GetLength(0));
            }
            while (spot == _spotIndex[i] || spot == _openingSpot[i]);

            _spotIndex[i] = spot;
            _openingSpot[i] = spot;
            Spot(i, spot, out _sx[i], out _sy[i]);
            _marks[i] = (float)Math.Atan2(_sy[i], _sx[i]);
            _progress[i] = 0f;
            _shifted[i] = false;
            _tools[i] = new Tool { HitAt = float.NegativeInfinity };
            _turnInput[i] = 0;
        }

        float turn = (_boss ? 1.32f : 2.30f) + (float)_random.NextDouble() * 0.40f;
        _goal = Wrap(_angle + (_random.NextDouble() < 0.5 ? -turn : turn));
        _recovering = false;
        _phase = Phase.Turn;
        _spin = 0f;
        _brakeShown = false;
    }

    public string Hint
    {
        get
        {
            if (!Playing) return null;
            return Prompt(0) + " · " + Prompt(1);
        }
    }

    private string Prompt(int i)
    {
        string who = (i + 1) + "P ";
        if (_phase == Phase.Turn)
        {
            if (!AtHandle(i)) return who + "내 색 손잡이로";
            bool brake = Math.Abs(StopGap) <= _tolerance;
            if (brake) return who + (i == 0 ? "A/D" : "←/→") + " 놓기(표식 도착 · 함께)";
            bool conflict = _turnInput[0] != 0 && _turnInput[1] != 0 && _turnInput[0] != _turnInput[1];
            string key = StopGap < 0f ? (i == 0 ? "A" : "←") : (i == 0 ? "D" : "→");
            if (conflict) return who + "서로 반대예요 · 방향 맞추기";
            return who + key + (_recovering ? " 천천히 되돌리기" : " 둘이 같은 방향으로 돌리기");
        }

        bool helping = _progress[i] >= 1f;
        if (helping && !CanAssist(1 - i)) return who + "짝 타격 대기";
        if (!OnRing(i)) return who + (_shifted[i] ? "옮겨진 내 색 원으로" : "내 색 타격 원으로");
        return who + FormTools.Key(i, _forms[i]) + (helping ? " 짝 단조 돕기" : " 단조하기");
    }

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        _elapsed += deltaTime;
        _combo = Math.Max(0f, _combo - 2.8f * deltaTime);
        for (int i = 0; i < 2; i++)
        {
            if (_swing[i] >= 0f) _swing[i] += deltaTime;
            if (_swing[i] > SwingTime + 0.35f) _swing[i] = -1f;
        }

        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            Spark spark = _sparks[i];
            spark.Age += deltaTime;
            if (spark.Age > 0.45f) _sparks.RemoveAt(i);
            else _sparks[i] = spark;
        }

        if (Complete >= Needed)
        {
            _flash = Math.Max(0f, _flash - deltaTime);
            return _flash <= 0f || _boss ? MinigameResult.Success : MinigameResult.None;
        }

        PlayerInput[] inputs = { p1, p2 };
        bool turning = _phase == Phase.Turn;
        for (int i = 0; i < 2; i++)
        {
            _turnInput[i] = turning && AtHandle(i) && inputs[i].Y == 0f ? Math.Sign(inputs[i].X) : 0;
            Move(i, _turnInput[i] != 0 ? default : inputs[i], deltaTime);
        }

        if (_flash > 0f)
        {
            _flash = Math.Max(0f, _flash - deltaTime);
            if (_flash <= 0f) NewStock();
            return MinigameResult.None;
        }

        if (turning)
        {
            Turn(deltaTime, inputs);
            return MinigameResult.None;
        }

        bool focus = FormTools.Family(_forms[1]) == "lantern" && p2.Held && OnRing(1);
        bool[] worked = new bool[2];
        bool[] channels = new bool[2];
        for (int i = 0; i < 2; i++)
        {
            bool used = _motors[i].Step(deltaTime, inputs[i], FormTools.Gesture(_forms[i]));
            worked[i] = Work(i, inputs[i], used, deltaTime, focus);
            channels[i] = FormTools.Gesture(_forms[i]) == ToolGesture.Hold;
            if (worked[i]) _tools[i].HitAt = _elapsed;
        }

        // 둘이 0.22초 안에 같이 치면 협동 보너스
        if ((worked[0] || worked[1]) && _elapsed - _tools[0].HitAt <= 0.22f && _elapsed - _tools[1].HitAt <= 0.22f)
        {
            float bonus = _power * (channels[0] && channels[1] ? deltaTime * 0.095f : 0.032f);
            for (int i = 0; i < 2; i++)
            {
                Give(i, bonus);
                if (!channels[i]) _tools[i].HitAt = float.NegativeInfinity;
            }

            if (_combo <= 0f)
            {
                _cues.Add(RuleCue.Banner("합동 강타!", BannerTone.Good, 0.7f));
                _sounds.Add(SoundId.ForgeReady);
            }

            _combo = 1f;
        }

        // 절반을 채우면 타격 원이 같은 편 반대쪽으로 옮겨진다.
        for (int i = 0; i < 2; i++)
        {
            if (_shifted[i] || _progress[i] < ShiftAt) continue;
            int next;
            float nx;
            float ny;
            do
            {
                next = _random.Next(SpotSites.GetLength(0));
                Spot(i, next, out nx, out ny);
            }
            while (ny * _sy[i] >= 0f);

            _spotIndex[i] = next;
            _sx[i] = nx;
            _sy[i] = ny;
            _shifted[i] = true;
            _tools[i].At = false;
            _tools[i].HitAt = float.NegativeInfinity;
            _sounds.Add(SoundId.PrisonClick);
        }

        if (_progress[0] >= 1f && _progress[1] >= 1f)
        {
            Complete++;
            _flash = FlashTime;
            _sounds.Add(SoundId.ForgeQuench);
            _cues.Add(RuleCue.Banner(Complete >= Needed ? "완성!" : "단조 성공", BannerTone.Good, 0.9f));
            _cues.Add(RuleCue.Flash(1f, 0.85f, 0.5f, 0.3f, 0.25f));
            // 프로토타입: 완성 번쩍임(0.46초) 동안 카메라가 위아래로 떨린다.
            _cues.Add(RuleCue.Shudder(FlashTime));
            if (Complete >= Needed && _boss) return MinigameResult.Success;
        }

        if (!_boss && _elapsed > RoomDuration) return MinigameResult.Failure;
        return MinigameResult.None;
    }

    // 걷기. 모루 원 안으로는 들어갈 수 없고 테두리로 밀려난다. 판 좌표는 아래가 +y라서 위(+Y) 입력을 뒤집는다.
    private void Move(int i, PlayerInput input, float deltaTime)
    {
        float step = deltaTime * (4.85f + _levels[i] * 0.14f);
        float x = input.X;
        float y = -input.Y;
        float length = (float)Math.Sqrt(x * x + y * y);
        _moving[i] = length > 0f;
        if (!_moving[i]) return;

        float scale = step / Math.Max(1f, length);
        float nx = RuleMath.Clamp(_ax[i] + x * scale, -EdgeX, EdgeX);
        float ny = RuleMath.Clamp(_ay[i] + y * scale, -EdgeY, EdgeY);
        float radius = (float)Math.Sqrt(nx * nx + ny * ny);
        if (radius < CenterRadius)
        {
            float angle = (float)Math.Atan2(ny, nx);
            nx = (float)Math.Cos(angle) * CenterRadius;
            ny = (float)Math.Sin(angle) * CenterRadius;
        }

        _ax[i] = nx;
        _ay[i] = ny;
    }

    private void Turn(float deltaTime, PlayerInput[] inputs)
    {
        int left = _turnInput[0];
        int right = _turnInput[1];
        int drive = left == right ? left : 0;
        float before = Gap;
        bool returning = _recovering && drive * before > 0f;
        float wanted = drive * (returning ? 0.64f : _turnSpeed);
        float rate = drive != 0 && drive * _spin >= 0f ? 3.1f : BrakeRate;
        float next = _spin + RuleMath.Clamp(wanted - _spin, -rate * deltaTime, rate * deltaTime);
        float step = (_spin + next) * deltaTime * 0.5f;
        bool crosses = step * before > 0f && Math.Abs(step) >= Math.Abs(before);
        bool caught = returning && crosses || _recovering && before == 0f && _spin == 0f;
        _angle = caught ? _goal : Wrap(_angle + step);
        _spin = caught ? 0f : next;
        _crank += step;
        _recovering |= crosses;

        bool brake = Math.Abs(StopGap) <= _tolerance;
        if (brake && !_brakeShown && drive != 0)
        {
            _brakeShown = true;
            _sounds.Add(SoundId.PrisonReady);
        }

        if (_spin != 0f || Math.Abs(Gap) > _tolerance) return;
        if (inputs[0].X != 0f || inputs[0].Y != 0f || inputs[1].X != 0f || inputs[1].Y != 0f) return;
        if (!AtHandle(0) || !AtHandle(1)) return;

        _phase = Phase.Strike;
        _sounds.Add(SoundId.ForgeHammer);
        _cues.Add(RuleCue.Banner("지금!", BannerTone.Good, 0.6f));
    }

    private void Give(int i, float amount)
    {
        if (_progress[i] < 1f) _progress[i] = Math.Min(1f, _progress[i] + amount);
        else if (CanAssist(1 - i)) _progress[1 - i] = Math.Min(0.88f, _progress[1 - i] + amount * 0.53f);
    }

    private bool Work(int i, PlayerInput input, bool used, float deltaTime, bool focus)
    {
        ref Tool tool = ref _tools[i];
        string mode = ModeOf(i);
        ToolGesture gesture = FormTools.Gesture(_forms[i]);
        bool at = OnRing(i);
        bool atBefore = tool.At;
        bool wasHeld = tool.Pressed;
        tool.At = at;
        tool.Pressed = input.Held;
        // 누르기 형태는 누른 채로 원에 들어와도 친다.
        bool tap = used || gesture == ToolGesture.Tap && input.Held && (!wasHeld || at != atBefore);

        if (!at)
        {
            tool.HitAt = float.NegativeInfinity;
            if (input.Action && _elapsed >= tool.Next && !_moving[i])
            {
                _swing[i] = 0f;
                tool.Next = _elapsed + 0.18f;
                _sounds.Add(SoundId.ForgeCool);
            }

            return false;
        }

        if (_progress[i] >= 1f && !CanAssist(1 - i)) return false;
        if (!tap) return false;

        if (gesture == ToolGesture.Hold)
        {
            if (!wasHeld || at != atBefore) _sounds.Add(SoundId.ForgeHammer);
            Give(i, _power * deltaTime * (0.23f + _levels[i] * 0.018f));
            return true;
        }

        if (_elapsed < tool.Next) return false;

        tool.Next = _elapsed + (mode == "mash" ? 0.29f : 0.40f);
        bool strong = mode == "beat" && BeatReady;
        _swing[i] = 0f;
        float amount = _power * (strong ? 0.30f : mode == "mash" ? 0.115f : 0.225f) * (1f + _levels[i] * 0.065f) * (focus && i == 0 ? 1.5f : 1f);
        Give(i, amount);
        _sounds.Add(SoundId.ForgeHammer);
        _cues.Add(RuleCue.Act(i));
        _sparks.Add(new Spark { X = _sx[i], Z = DepthCenter - _sy[i], Count = strong ? 14 : 8, Strong = strong });
        return true;
    }

    public WorldPosition GetActor(int index)
    {
        return new WorldPosition(_ax[index], 0f, DepthCenter - _ay[index]);
    }

    public void GetMarkers(List<RuleMarker> markers)
    {
        if (!Playing) return;

        for (int i = 0; i < 2; i++)
        {
            if (_phase == Phase.Turn)
            {
                markers.Add(new RuleMarker { Position = new WorldPosition(_hx[i], 0f, DepthCenter - _hy[i]), Radius = HandleReach * 0.8f, Player = i, Active = AtHandle(i) });
            }
            else
            {
                markers.Add(new RuleMarker { Position = new WorldPosition(_sx[i], 0f, DepthCenter - _sy[i]), Radius = Reach(i) * 0.8f, Player = i, Active = OnRing(i) });
            }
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

    private const float Rad = 57.29578f;

    public void GetVisuals(List<RuleVisual> visuals)
    {
        // 가운데 돌아가는 모루판과 그 위 모루, 칼날
        float yaw = _angle * Rad;
        Add(visuals, "forge_plate", 0f, 0f, DepthCenter, 1f, yaw);
        Add(visuals, "ov_anvil", 0f, 0.12f, DepthCenter, 0.82f, yaw + 90f);
        float total = (_progress[0] + _progress[1]) * 0.5f;
        string blade = _flash > 0f ? "forge_blade_done" : total < 0.25f ? "forge_blade_cold" : total < 0.55f ? "forge_blade_warm" : total < 0.85f ? "forge_blade_hot" : "forge_blade_gold";
        Add(visuals, blade, 0f, 0.98f, DepthCenter, 0.9f, yaw);

        // 모루판 표식(시안 forgeDetail): 돌리는 동안
        // - 목표(금빛·민트 호): 판 테두리의 타격 자리 각도 ± 허용 범위. 지금 함께 놓으면 멈출 수 있으면 흰빛(brake)
        // - 바늘(1P 금빛, 2P 민트): 판과 함께 돈다. 바늘이 목표 호 안에 들어오면 함께 키를 놓는다.
        // - 손잡이 위 화살표: 돌릴 방향(A·← 왼쪽, D·→ 오른쪽)
        if (_phase == Phase.Turn && Playing)
        {
            float gap = Gap;
            bool brake = Math.Abs(StopGap) <= _tolerance;
            for (int i = 0; i < 2; i++)
            {
                Add(visuals, brake ? "forge_gate_ready" : i == 0 ? "forge_gate_sword" : "forge_gate_wand", 0f, 0f, DepthCenter, 1f, _marks[i] * Rad);
                Add(visuals, i == 0 ? "forge_pointer_sword" : "forge_pointer_wand", 0f, 0f, DepthCenter, 1f, (_marks[i] - gap) * Rad);
                if (!AtHandle(i) || brake) continue;

                float side = i == 0 ? -1f : 1f;
                float dir = StopGap < 0f ? -1f : 1f;
                float bob = 0.08f * (float)Math.Sin(_elapsed * 6f);
                Add(visuals, i == 0 ? "cart_jump_mark" : "cart_stop_arrow", _hx[i] + side * CrankOffset, 1.6f + bob, DepthCenter - _hy[i], 1.3f, dir * 90f);
            }
        }

        // 손잡이(돌리는 동안 회전)
        for (int i = 0; i < 2; i++)
        {
            float spin = _phase == Phase.Turn ? _crank * Rad * 3f : 0f;
            float side = i == 0 ? -1f : 1f;
            Add(visuals, "forge_crank", _hx[i] + side * CrankOffset, 0f, DepthCenter - _hy[i], 1f, spin);
        }

        // 타격 자리 둘레 진행 점(채운 만큼 켜짐)
        if (_phase == Phase.Strike && Playing)
        {
            for (int i = 0; i < 2; i++)
            {
                float cx = _sx[i];
                float cz = DepthCenter - _sy[i];
                int lit = (int)Math.Floor(_progress[i] * ProgressDots + 1e-4f);
                for (int k = 0; k < ProgressDots; k++)
                {
                    double a = Math.PI * 2 * k / ProgressDots;
                    Add(visuals, k < lit ? "forge_dot_on" : "forge_dot_off", cx + (float)Math.Sin(a) * 0.78f, 0.03f, cz + (float)Math.Cos(a) * 0.78f);
                }
            }
        }

        // 모루판 불빛과 앞 왼쪽 화로
        float flicker = 0.85f + 0.15f * (float)Math.Sin(_elapsed * 13f);
        Add(visuals, "@light_fire", 0f, 2.2f, DepthCenter, (_combo > 0f ? 3.4f : 2.2f) * flicker);
        float hz = DepthCenter - HearthY;
        Add(visuals, "forge_hearth", HearthX, 0f, hz, 0.8f);
        Add(visuals, "forge_flame", HearthX, 0.53f, hz - 0.05f, flicker, _elapsed * 40f % 360f);
        Add(visuals, "@light_fire", HearthX, 1.4f, hz, 1.6f * flicker);

        // 타격 불티
        for (int s = 0; s < _sparks.Count; s++)
        {
            Spark spark = _sparks[s];
            float t = spark.Age / 0.45f;
            for (int k = 0; k < spark.Count; k++)
            {
                double a = Math.PI * 2 * k / spark.Count + s;
                float r = 0.2f + t * (spark.Strong ? 1.1f : 0.8f);
                Add(visuals, "forge_spark", spark.X + (float)Math.Sin(a) * r, 0.4f + t * 0.6f - t * t * 0.7f, spark.Z + (float)Math.Cos(a) * r, 1f - t * 0.6f);
            }
        }
    }

    // 가야 할 자리(손잡이 또는 타격 원)까지 화살표
    public void GetArrows(List<RuleArrow> arrows)
    {
        if (!Playing) return;

        for (int i = 0; i < 2; i++)
        {
            bool turn = _phase == Phase.Turn;
            if (turn ? AtHandle(i) : OnRing(i) || _progress[i] >= 1f) continue;
            float tx = turn ? _hx[i] : _sx[i];
            float ty = turn ? _hy[i] : _sy[i];
            arrows.Add(new RuleArrow
            {
                From = new WorldPosition(_ax[i], 0.9f, DepthCenter - _ay[i]),
                To = new WorldPosition(tx, 0.3f, DepthCenter - ty),
                Player = i,
                Ready = false
            });
        }
    }

    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
    }
}
