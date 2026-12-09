using System;
using System.Collections.Generic;

// 미친 폭주 광차. 새 시안(2026-12-07) HellRunawayCart(makeSimulation)와 HellCartCrossfire(형태별 공격)를 옮겼다.
// 이전의 1인칭 결전(조준 사격)과 자동 정차는 없앴다.
// - 조종: 두 사람이 같은 방향을 함께 눌러야 속도(W·↑ 가속, S·↓ 감속)와 선로(A·← / D·→)가 바뀐다. 서로 다르면 무시
// - 도약: 끊어진 선로에 금빛 표식이 켜지면 SPACE와 ENTER를 함께(0.36초 안에) 눌러 뛰어넘는다. 밧줄 형태는 멀리서 「밧줄 도약」
// - 공격: 적(고블린·유령)은 광차를 쫓아와 공격을 준비(windup)하는 동안만 맞는다. 누구든 공격할 수 있다.
//   1P는 가까운 적(곡괭이·망치는 바위도), 2P는 선로 폭 안의 먼 적과 날아오는 마법탄을 맡는다. 유령 해골은 두 사람 모두 맞혀야 쓰러진다.
//   형태마다 공격이 다르다(Profile, FormTools): 망치 충격파, 나무통 돌진, 횃불·양동이 넓은 파동, 랜턴 탐조광(치명타), 결정 3연쇄, 열쇠 고속탄 등
//   협동 콤보: 물 젖은 적 → 증기 폭발, 불붙은 적 → 점화 폭발, 비춘 적 → 조명 치명타, 표시된 적 → 올가미·분쇄
// - 방패 형태가 있으면 피해 한 번을 막는다(7초마다).
// - 정차: 마지막 구간(18)에 들어오면 화살표 선로에 맞추고 둘 다 S·↓를 0.65초 누르고 있어야 정차선에서 멈춘다. 못 멈추면 체력 -1
// - 방: 코스 432, 체력 5, 88초. 결계 구역(trial): 짧은 코스(43)를 목표 횟수만큼, 체력 3, 전 선로 틈을 도약으로 넘고 정차해야 1회
// 위치: 광차는 맵의 CartZ에 머물고, 앞쪽 위험물을 남은 거리만큼 앞(+z)에 그린다.
public sealed class CartRule : IMinigameRule, IRuleSounds, IRuleBrief, IRuleVisuals, IRuleCues, IRuleHud, IRuleForms, IRuleCamera
{
    private const float GapRadius = 2.07f;
    private const float JumpLanding = 0.55f;
    private const float JumpGrace = 0.36f;
    private const float ChaseSpeed = 2.55f;
    private const float WindupTime = 1.35f;
    private const float StrikeReach = 3.3f;
    private const float RockContact = 2.65f;
    private const float BoltSpeed = 6.8f;
    private const float BoltLaunchRange = 31f;
    private const float BoostGain = 1.35f;
    private const float BoostMax = 2f;
    private const float ComboMax = 2.6f;
    private const float BoostDecay = 0.28f;
    private const float Minimum = 3.15f;
    private const float HopDuration = 0.30f;
    private const float LightDuration = 0.82f;
    private const float LightThreshold = 0.36f;
    private const float HammerWindup = 0.16f;
    private const float SeatZ = 0.13f;
    private const float BrakeRequired = 0.65f;
    private const float BrakeSpeed = 4.10f;

    // 화면 배치(임시값)
    private const float LaneSpacing = 1.5f;
    private const float CartZ = -2.4f;
    // 남은 거리 1을 화면 0.5로 그린다(시안은 1:1, 선로 폭 2.98 → 우리 1.5라 절반). 0.2였을 때는 위험물이 느리게 다가와 속도감이 없었다.
    private const float AheadScale = 0.5f;
    // 선로·장식을 그리는 앞쪽 끝(시안 cameraFar 76 × 0.5)
    private const float ViewFar = 36f;
    // 시안 카메라 값에 곱하는 배율(시안 선로 폭 2.98 → 1.5)
    private const float CameraScale = 0.5f;
    private const float ModelScale = 0.55f;
    // 유령 해골(수문장)은 다른 적보다 크게 그린다. 판정 범위는 그대로
    private const float GateScale = 1.5f;
    private const float CartFloor = 0.45f;
    private const float JumpHeight = 1.1f;
    private const float HopHeight = 0.3f;
    private const float RailLength = 1.848f;
    // 바퀴 중심(새 광차 아트 2026-12-09, 모델 단위). 변환할 때 광차 길이를 옛 광차와 같은 3.26으로 맞췄다.
    private const float WheelX = 0.826f;
    private const float WheelY = 0.311f;
    private const float WheelZ = 0.685f;
    private const float DecorSpacing = 2.6f;
    private const float DecorX = 3.6f;
    // 갱목(광산등 달린 새 아트): 들보가 길어서(모델 8) 선로 밖에서 끝나도록 바깥으로 빼고 조금 줄인다. 장식 두 칸에 한 쌍
    private const float TimberX = 4.7f;
    private const float TimberScale = 0.3f;
    // 바닥 타일(mine_floor, 12 x 4)
    private const float FloorTile = 4f;
    private static readonly string[] Amethysts = { "amethyst_01", "amethyst_02", "amethyst_03", "amethyst_04" };
    // 선로 위 바위(아트 돌 5종, 2026-12-09). 폭 1.6으로 맞춰 변환했고 높이는 모양마다 다르다.
    private static readonly string[] BoulderModels = { "stone_01", "stone_02", "stone_03", "stone_04", "stone_05" };
    private const float BurstTime = 0.35f;
    private const float SlashTime = 0.26f;
    private const float LungeTime = 0.3f;
    private const float LungeDistance = 0.5f;
    private const float SlashSweep = 55f;
    private const float DefeatTime = 0.55f;
    private const float DustTime = 0.45f;
    private const float CrashTime = 0.6f;
    private const float ShakeTime = 0.45f;

    private static readonly float[,] Tunes =
    {
        // cruise, max, acceleration, steering, reach, melee
        { 6.35f, 10.3f, 4.7f, 3.7f, 19f, 6.35f },
        { 5.90f, 9.65f, 4.3f, 3.5f, 20f, 6.10f },
        { 6.77f, 10.8f, 5.15f, 4.3f, 19.5f, 6.80f }
    };

    private static readonly string[] TrialNames = { "광차 제동과 도약", "유령 선로", "유령 해골 수문장" };
    private static readonly string[] TrialVerbs =
    {
        "같은 방향으로 함께 조종하고, 틈에서 SPACE와 ENTER를 함께 눌러 뛰어넘어요.\n화살표 선로에서 둘 다 S와 ↓를 누르고 있으면 정차해요.",
        "SPACE와 ENTER를 함께 눌러 틈을 뛰어넘어요.\n유령은 누구든 공격할 수 있어요.\n화살표 선로에서 함께 정차해요.",
        "SPACE와 ENTER를 함께 눌러 틈을 뛰어넘어요.\n유령 해골은 두 사람 모두 맞혀야 쓰러져요.\n화살표 선로에서 함께 정차해요."
    };

    private enum HazardType
    {
        Rock,
        Pit,
        Monster,
        Ward,
        Skeleton,
        Bolt
    }

    private enum HazardStatus
    {
        Hidden,
        Ahead,
        Windup,
        Passed,
        Hit,
        Broken
    }

    private enum Phase
    {
        Boarding,
        Rails,
        Ambush,
        Braking,
        Resolving,
        Won,
        Lost
    }

    private sealed class Hazard
    {
        public int Id;
        public HazardType Type;
        public float At;
        public float Ahead;
        public float Lane;
        public int[] Lanes;
        public bool Dual;
        public readonly bool[] Strikes = new bool[2];
        public HazardStatus Status;
        public float Windup;
        public float AttackMotion;
        public bool Armed;
        public bool Pending;
        public bool Warning;
        public bool Launched;
        public int StrikeLane;
        public float BurnUntil;
        public float DouseUntil;
        public float TagUntil;
        public string TagForm;
        public float ExposedUntil;
        public float Light;
    }

    private enum AttackPhase
    {
        Windup,
        Strike,
        Miss,
        Beam,
        Flight,
        Impact
    }

    private sealed class Attack
    {
        public AttackPhase Phase;
        public string Form;
        public float Age;
        public float Duration;
        public int TargetId = -1;
        public float TargetLane;
        public float FromLane;
        public float FromAt;
        public float ToAt;
        public float At;
        public bool Connected;
    }

    private sealed class Burst
    {
        public float Lane;
        public float At;
        public float Age;
    }

    private sealed class Defeat
    {
        public string Model;
        public float Lane;
        public float At;
        public float Age;
        public float Side;
    }

    private sealed class Crash
    {
        public string Model;
        public float Lane;
        public float Side;
        public float Age;
    }

    private struct JumpInput
    {
        public bool Held;
        public bool Spent;
        public bool Blocked;
        public float Until;
    }

    // 형태별 공격 값(HellCartCrossfire.forms). NaN이면 기본값
    private struct Profile
    {
        public float Reach;
        public float Range;
        public float Lane;
        public float Cooldown;
        public float Speed;
    }

    private readonly List<Burst> _bursts = new List<Burst>();
    private readonly List<Defeat> _defeats = new List<Defeat>();
    private readonly List<Crash> _crashes = new List<Crash>();
    private readonly List<RuleCue> _cues = new List<RuleCue>();
    private readonly List<string> _sounds = new List<string>();
    private readonly HashSet<int> _pitCalled = new HashSet<int>();

    private readonly Random _random;
    private Random _retry;
    private readonly bool _trial;
    private readonly int _mode;
    private readonly string[] _ids = new string[2];
    private readonly float _cruise;
    private readonly float _max;
    private readonly float _acceleration;
    private readonly float _steering;
    private readonly float _baseReach;
    private readonly float _baseMelee;
    private readonly int _maxHp;
    private readonly float _length;
    private readonly float _stopZone;
    private readonly float _warningRange;
    private readonly float _duration;

    private readonly float[] _cooldown = new float[2];
    private readonly float[] _attack = new float[2];
    private readonly Attack[] _combat = new Attack[2];
    private readonly JumpInput[] _jumpInputs = new JumpInput[2];
    private readonly float[] _ax = new float[2];
    private readonly float[] _az = new float[2];
    private readonly bool[] _boarded = new bool[2];
    private readonly float[] _boarding = new float[2];

    private List<Hazard> _hazards;
    private int _nextId;
    private Phase _phase;
    private float _phaseTime;
    private float _elapsed;
    private float _clock;
    private float _distance;
    private float _speed;
    private float _boost;
    private float _ram;
    private float _lane = 1f;
    private int _targetLane = 1;
    private float _laneWait;
    private float _hopTime;
    private float _jump;
    private float _jumpAge;
    private int _jumpTarget = -1;
    private bool _grapple;
    private bool _trialJump;
    private float _reset;
    private int _hp;
    private bool _result;
    private string _reason = "";
    private float _guardCooldown;
    private float _guardPulse;
    private int _brakeLane;
    private float _brakeHold;
    private bool _brakeBuffered;
    private float _dust = -1f;
    private float _shake;
    private int _steerAgree;
    private int _accelAgree;
    private float _beamLight;

    public CartRule(int mode, RuleContext context)
    {
        _random = new Random(context.Seed);
        _trial = context.Boss;
        _mode = context.Boss ? (mode < 0 || mode > 2 ? 0 : mode) : 0;
        Needed = context.Boss ? context.Needed : 1;
        _ids[0] = FormOf(RuleMath.FormId(context.FormIds, 0), 0);
        _ids[1] = FormOf(RuleMath.FormId(context.FormIds, 1), 1);

        _cruise = Tunes[_mode, 0];
        _max = Tunes[_mode, 1];
        _acceleration = Tunes[_mode, 2];
        _steering = Tunes[_mode, 3];
        _baseReach = Tunes[_mode, 4];
        _baseMelee = Tunes[_mode, 5];
        _maxHp = _trial ? 3 : 5;
        _length = _trial ? 43f : 432f;
        _stopZone = _trial ? 14f : 18f;
        _warningRange = _trial ? BoltLaunchRange : 39f;
        _duration = _trial ? 92f : 88f;
        _hp = _maxHp;

        double stopRoll = _random.NextDouble();
        _brakeLane = (int)Math.Floor(stopRoll * 3);
        _retry = _trial ? new Random((int)(stopRoll * int.MaxValue)) : null;
        _hazards = Route(_random, 0);

        if (_trial)
        {
            _phase = Phase.Rails;
            _speed = _cruise;
            _boarded[0] = _boarded[1] = true;
            _ax[0] = SeatX(0);
            _ax[1] = SeatX(1);
            _az[0] = _az[1] = SeatZ;
        }
        else
        {
            _phase = Phase.Boarding;
            _ax[0] = -1.64f;
            _az[0] = -1.16f;
            _ax[1] = 1.64f;
            _az[1] = -1.16f;
        }

        for (int i = 0; i < 2; i++) _jumpInputs[i].Until = float.NegativeInfinity;
        UpdateHazards();
    }

    // ---- 형태 ----

    // 광차에서 쓰는 형태 이름(가족). 공격이 정해지지 않은 형태는 기본 무기처럼
    public static string CartForm(string id, int player) => FormOf(id, player);

    private static string FormOf(string id, int player)
    {
        string family = FormTools.Family(id);
        switch (family)
        {
            case "sword":
            case "wand":
            case "pickaxe":
            case "hammer":
            case "rope":
            case "shield":
            case "barrel":
            case "torch":
            case "bucket":
            case "lantern":
            case "crystal":
            case "key":
                return family;
            default:
                return player == 0 ? "sword" : "wand";
        }
    }

    private static Profile ProfileOf(string form)
    {
        Profile p = new Profile { Reach = 0f, Range = 0f, Lane = float.NaN, Cooldown = float.NaN, Speed = 1f };
        switch (form)
        {
            case "pickaxe": p.Reach = 1.6f; break;
            case "hammer": p.Reach = 0.8f; p.Lane = 1.08f; p.Cooldown = 0.65f; break;
            case "rope": p.Reach = 3f; p.Range = 3f; p.Lane = 1.13f; break;
            case "shield": p.Reach = 0.7f; p.Lane = 0.78f; break;
            case "barrel": p.Reach = 2.4f; p.Lane = 0.49f; break;
            case "torch": p.Range = -10f; p.Speed = 1.34f; break;
            case "bucket": p.Lane = 0.84f; p.Range = 1f; p.Speed = 0.78f; break;
            case "lantern": p.Range = 1f; p.Cooldown = 1.12f; break;
            case "crystal": p.Range = 2f; p.Cooldown = 0.46f; break;
            case "key": p.Range = 3f; p.Lane = 0.28f; p.Speed = 5f; break;
        }

        return p;
    }

    private float Melee(string form) => _baseMelee + 1.5f + ProfileOf(form).Reach;
    private float ReachOf(string form) => _baseReach + (_trial ? 1f : 0f) + ProfileOf(form).Range * 0.5f;

    private static float LaneHit(string form)
    {
        float lane = ProfileOf(form).Lane;
        return float.IsNaN(lane) ? 0.49f : lane;
    }

    private static bool BreaksRock(string form) => form == "pickaxe" || form == "hammer";
    private float MeleeRange => Melee(_ids[0]);
    private float WandRange => ReachOf(_ids[1]);
    private bool HasShield => _ids[0] == "shield" || _ids[1] == "shield";
    private bool GuardReady => HasShield && _guardCooldown <= 0f;

    public void SetForms(string[] formIds)
    {
        for (int i = 0; i < 2; i++)
        {
            string id = FormOf(RuleMath.FormId(formIds, i), i);
            if (id == _ids[i]) continue;
            _ids[i] = id;
            _cooldown[i] = 0f;
            _combat[i] = null;
        }
    }

    public bool HoldsTurn => false;

    // ---- 정보 ----

    public string Name => "미친 폭주 광차" + (_trial ? " · " + TrialNames[_mode] : "");
    public float Duration => _duration;
    public int Complete { get; private set; }
    public int Needed { get; private set; }
    public int ActorCount => 2;

    public string Verb => _trial ? TrialVerbs[_mode] : "두 사람이 같은 방향 키를 함께 눌러야 광차가 빨라지고 선로를 바꿔요.\n끊어진 선로에 금빛 표식이 켜지면 SPACE와 ENTER를 함께 눌러 뛰어넘어요.\n다가오는 적은 누구든 공격할 수 있고, 유령 해골은 두 사람 모두 맞혀야 쓰러져요.\n마지막에는 화살표 선로에 맞춘 뒤 둘 다 S와 ↓를 눌러 정차해요.";
    public string Sword => "1P   WASD 2P와 같은 방향  ·  SPACE " + FormTools.CartAction(_ids[0]) + "  ·  SPACE+ENTER 함께 도약";
    public string Wand => "2P   방향키 1P와 같은 방향  ·  ENTER " + FormTools.CartAction(_ids[1]) + "  ·  SPACE+ENTER 함께 도약";

    // 광차 뒤에서 따라가는 카메라(방만. 결계 구역은 위에서 내려다보는 기본 카메라).
    // 시안 cameraFor(뒤 5.42·높이 3.76) × 0.5는 너무 낮아 탄 사람에 앞이 가렸다(피드백). 뒤 3.6·높이 3.6에서 앞 5를 내려다본다(약 22도).
    // 빠를수록 시야각이 2.4도까지 넓어진다(rush). 탑승·결과 때는 더 높이 들어 올린다(park). 시안의 출렁임(bounce)은 흔들림이 많아 뺐다.
    private const float ChaseHeight = 3.6f;
    private const float ChaseBack = 3.6f;
    private const float ChaseLook = 5f;
    private bool Riding => _phase == Phase.Rails || _phase == Phase.Ambush || _phase == Phase.Braking;
    private float _park = 1f;

    public bool OverridePose => !_trial;

    public WorldPosition Eye
    {
        get
        {
            float x = LaneX(_lane);
            float park = Ease(_park);
            float ex = Lerp(x * 0.85f, RuleMath.Clamp(x * 0.9f - 1f, -1.25f, 1.25f), park);
            float ey = Lerp(ChaseHeight, 5f, park) + _jump * JumpHeight * 0.28f;
            float ez = Lerp(-ChaseBack, -5.2f, park);
            return new WorldPosition(ex, ey, CartZ + ez);
        }
    }

    public WorldPosition Target
    {
        get
        {
            float x = LaneX(_lane);
            float park = Ease(_park);
            return new WorldPosition(Lerp(x * 0.85f, x * 0.79f, park), 0.4f, CartZ + Lerp(ChaseLook, 1.4f, park));
        }
    }

    public float Fov => Lerp(52f + (Riding ? RuleMath.Clamp01(_speed / _max) * 2.4f : 0f), 50f, Ease(_park));

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public float Wheels => _phase == Phase.Rails || _phase == Phase.Ambush || _phase == Phase.Braking ? _speed / _max : 0f;

    public void DrainSounds(List<string> sounds)
    {
        sounds.AddRange(_sounds);
        _sounds.Clear();
    }

    public void DrainCues(List<RuleCue> cues)
    {
        cues.AddRange(_cues);
        _cues.Clear();
    }

    // ---- HUD 그림(IRuleHud) ----

    public int Health => Math.Max(0, _hp);
    public int HealthMax => _maxHp;
    public float Course => RuleMath.Clamp01(_distance / _length);
    // 정차 구역 시작
    public int CourseMarkCount => 1;
    public float CourseMark(int index) => (_length - _stopZone) / _length;

    private bool BrakeConfirmed => _brakeHold >= BrakeRequired;

    public string Hint
    {
        get
        {
            if (_phase == Phase.Boarding)
            {
                return (_boarded[0] ? "1P 탑승 완료" : "1P D로 광차에") + " · " + (_boarded[1] ? "2P 탑승 완료" : "2P ←로 광차에");
            }

            if (_phase == Phase.Resolving || _phase == Phase.Won || _phase == Phase.Lost)
            {
                return _result ? null : _reason == "timeout" ? "시간 초과" : _reason == "overrun" ? "정차 실패" : "광차 파손";
            }

            if (_phase == Phase.Braking)
            {
                return BrakeConfirmed ? "정차 중 · 키를 놓아도 돼요" : "A/D + ←/→ 같은 방향으로 화살표 선로 · S + ↓ 함께 유지 · 정차";
            }

            JumpCue(out _, out _, out bool reserved, out bool grapple);
            if (reserved || _jumpTarget >= 0) return grapple ? "SPACE + ENTER · 함께 밧줄 도약" : "SPACE + ENTER · 함께 도약!";

            Hazard team = TeamThreat();
            if (team != null) return TeamLabel(team);

            Hazard[] wanted = Targets();
            string a = wanted[0] != null ? "1P SPACE " + FormTools.CartAction(_ids[0]) : "1P WASD 같은 방향 함께";
            string b = wanted[1] != null ? "2P ENTER " + FormTools.CartAction(_ids[1]) : "2P 방향키 같은 방향 함께";
            return a + " · " + b;
        }
    }

    private Hazard TeamThreat()
    {
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            if (h.Dual && Attackable(h) && h.Ahead <= WandRange) return h;
        }

        return null;
    }

    private static string TeamLabel(Hazard enemy)
    {
        if (enemy.Strikes[0] || enemy.Strikes[1]) return (enemy.Strikes[0] ? 2 : 1) + "P 남음 · 유령 해골 협동 공격";
        return "SPACE + ENTER · 유령 해골 협동 공격";
    }

    // ---- 코스 ----

    private void Add(List<Hazard> list, HazardType type, float at, int lane, int[] lanes = null)
    {
        bool creature = type == HazardType.Monster || type == HazardType.Ward || type == HazardType.Skeleton;
        list.Add(new Hazard
        {
            Id = _nextId++,
            Type = type,
            At = at,
            Ahead = at,
            Lane = lane,
            Lanes = lanes ?? new[] { lane },
            Dual = type == HazardType.Skeleton,
            Status = creature ? HazardStatus.Hidden : HazardStatus.Ahead
        });
    }

    private static int RandomLane(Random random)
    {
        return (int)Math.Floor(random.NextDouble() * 3);
    }

    private static readonly int[] AllLanes = { 0, 1, 2 };

    private static int[] Without(int lane)
    {
        List<int> lanes = new List<int>();
        for (int i = 0; i < 3; i++)
        {
            if (i != lane) lanes.Add(i);
        }

        return lanes.ToArray();
    }

    private List<Hazard> Route(Random random, int round)
    {
        List<Hazard> list = new List<Hazard>();
        if (_trial)
        {
            Add(list, HazardType.Rock, 6f, RandomLane(random));
            Add(list, HazardType.Pit, 14f, 1, AllLanes);
            HazardType[] enemies = { HazardType.Monster, HazardType.Ward, HazardType.Skeleton };
            Add(list, enemies[_mode], 36f, RandomLane(random));
            return list;
        }

        Add(list, HazardType.Rock, 23 + random.Next(3), 1);
        int shelf = RandomLane(random);
        int[] remaining = Without(shelf);
        if (random.NextDouble() < 0.5) Array.Reverse(remaining);
        Add(list, HazardType.Rock, 44f, shelf);
        Add(list, HazardType.Pit, 68f, 1, AllLanes);
        Add(list, HazardType.Rock, 93f, remaining[0]);
        Add(list, HazardType.Pit, 113 + random.Next(3), remaining[1]);

        Add(list, HazardType.Rock, 139 + random.Next(5), RandomLane(random));
        HazardType first = random.NextDouble() < 0.5 ? HazardType.Monster : HazardType.Ward;
        HazardType second = first == HazardType.Monster ? HazardType.Ward : HazardType.Monster;
        Add(list, first, 166 + random.Next(5), RandomLane(random));
        Add(list, second, 193 + random.Next(5), RandomLane(random));
        Add(list, HazardType.Skeleton, 211 + random.Next(4), RandomLane(random));
        Add(list, HazardType.Bolt, 237f, (shelf + 1) % 3);

        Add(list, HazardType.Rock, 254f, remaining[1]);
        Add(list, HazardType.Pit, 269f, 1, AllLanes);
        int firstPass = shelf == 0 ? 2 : 0;
        int lastPass = 2 - firstPass;
        Add(list, HazardType.Rock, 296f, 1, Without(firstPass));
        Add(list, HazardType.Pit, 309f, 1, AllLanes);
        Add(list, second, 334 + random.Next(4), RandomLane(random));
        Add(list, HazardType.Bolt, 342f, firstPass);
        Add(list, HazardType.Rock, 351f, 1, Without(lastPass));
        Add(list, HazardType.Skeleton, 373 + random.Next(4), RandomLane(random));
        Add(list, HazardType.Pit, 385f, lastPass);
        Add(list, HazardType.Rock, 393f, 1);
        Add(list, HazardType.Pit, 402f, 1, AllLanes);
        Add(list, first, 416 + random.Next(4), RandomLane(random));
        return list;
    }

    private static bool Creature(Hazard h) => h.Type == HazardType.Monster || h.Type == HazardType.Ward || h.Type == HazardType.Skeleton;
    private static bool Resolved(Hazard h) => h.Status == HazardStatus.Broken || h.Status == HazardStatus.Passed || h.Status == HazardStatus.Hit;
    private static bool Attackable(Hazard h) => h.Status == HazardStatus.Windup || h.Type == HazardType.Bolt && h.Launched && !Resolved(h);
    private bool Illuminated(Hazard h) => h.ExposedUntil > _elapsed;
    private float ApproachScale(Hazard h) => Illuminated(h) ? 0.46f : h.DouseUntil > _elapsed ? 0.40f : 1f;

    private Hazard Find(int id)
    {
        if (id < 0) return null;
        for (int i = 0; i < _hazards.Count; i++)
        {
            if (_hazards[i].Id == id) return _hazards[i];
        }

        return null;
    }

    private void UpdateHazards()
    {
        float meleeRange = MeleeRange;
        float wandRange = WandRange;
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            h.Ahead = h.At - _distance;
            h.Warning = h.Status != HazardStatus.Hidden && !Resolved(h) && h.Ahead <= _warningRange && h.Ahead >= -0.65f;
            bool rock = h.Type == HazardType.Rock && BreaksRock(_ids[0]) && !Resolved(h);
            bool valid = (Attackable(h) || rock) && h.Ahead >= -0.12f;
            float closing = _speed + (Creature(h) ? ChaseSpeed : 0f);
            h.Armed = valid && !h.Pending && h.Ahead <= (rock ? meleeRange + closing * 0.18f : wandRange);
        }
    }

    // ---- 진행 ----

    private void Boost(float gain = BoostGain, float max = BoostMax)
    {
        if (_hp <= 0 || _phase == Phase.Braking) return;
        _boost = Math.Max(_boost, Math.Min(max, _boost + gain));
    }

    private void RewardCombo(string kind)
    {
        Boost(kind == "critical" ? 1.35f : kind == "shatter" ? 1.15f : 0.95f, ComboMax);
        string label;
        switch (kind)
        {
            case "quenchSteam": label = "증기 폭발"; break;
            case "ignition": label = "점화 폭발"; break;
            case "critical": label = "조명 치명타"; break;
            case "tether": label = "올가미 당기기"; break;
            default: label = "분쇄"; break;
        }

        _cues.Add(RuleCue.Banner("협동 콤보 · " + label, BannerTone.Good, 1f));
        _cues.Add(RuleCue.Flash(1f, 0.85f, 0.5f, 0.25f, 0.2f));
    }

    private void Ram()
    {
        _ram = 0.55f;
    }

    private void Dodge()
    {
        Boost();
    }

    private void SetPhase(Phase phase)
    {
        _phase = phase;
        _phaseTime = 0f;
        switch (phase)
        {
            case Phase.Rails:
                _sounds.Add(SoundId.CartDepart);
                if (!_trial) _cues.Add(RuleCue.Tint(0f, 0f, 0f, 0f));
                break;
            case Phase.Ambush:
                _sounds.Add(SoundId.CartAmbush);
                _cues.Add(RuleCue.Banner("몬스터 습격", BannerTone.Bad, 1.1f));
                _cues.Add(RuleCue.Tint(0.42f, 0.08f, 0.1f, 0.4f));
                break;
            case Phase.Braking:
                _sounds.Add(SoundId.CartBrake);
                _cues.Add(RuleCue.Banner("정차 · 화살표 선로에서 S + ↓", BannerTone.Normal, 1.2f));
                _cues.Add(RuleCue.Tint(0.3f, 0.2f, 0.08f, 0.3f));
                break;
        }
    }

    private void Finish(bool win, string reason)
    {
        _result = win;
        _reason = reason;
        if (win) Complete = Needed;
        _combat[0] = _combat[1] = null;
        SetPhase(Phase.Resolving);
        _sounds.Add(win ? SoundId.Win : SoundId.Lose);
        if (win) _cues.Add(RuleCue.Banner("도착!", BannerTone.Good, 1.2f));
    }

    private bool Damage(Hazard hazard)
    {
        if (_hp <= 0) return false;
        if (hazard != null && GuardReady)
        {
            _guardCooldown = 7f;
            _guardPulse = 1f;
            _sounds.Add(SoundId.CartShield);
            _cues.Add(RuleCue.Banner("이지스 · 방어 성공!", BannerTone.Good, 0.9f));
            return true;
        }

        _hp--;
        _ram = 0f;
        _speed = Math.Max(0f, _speed - 1.65f);
        if (_boost > 0f)
        {
            _speed = Math.Max(0f, _speed - _boost);
            _boost = 0f;
        }

        _shake = ShakeTime;
        _sounds.Add(SoundId.CartHit);
        // 프로토타입: 맞으면 카메라가 뒤로 밀리며 들린다(recoil = hit³)
        _cues.Add(RuleCue.Kick(CameraScale));
        _cues.Add(RuleCue.Flash(1f, 0.2f, 0.2f, 0.3f, 0.2f));
        _cues.Add(RuleCue.Hurt(0));
        _cues.Add(RuleCue.Hurt(1));
        return false;
    }

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        _clock += deltaTime;
        // 탑승·결과 때 카메라를 들어 올리고(0.96초), 달릴 때 광차 뒤로 내린다.
        bool parked = _phase == Phase.Boarding || _phase == Phase.Resolving || _phase == Phase.Won || _phase == Phase.Lost;
        _park = MoveToward(_park, parked ? 1f : 0f, deltaTime / 0.96f);
        if (_trial && Complete >= Needed) return MinigameResult.Success;
        if (_phase == Phase.Won) return MinigameResult.Success;
        if (_phase == Phase.Lost) return MinigameResult.Failure;

        _elapsed += deltaTime;
        _phaseTime += deltaTime;
        _boost = Math.Max(0f, _boost - deltaTime * BoostDecay);
        _ram = Math.Max(0f, _ram - deltaTime);
        _guardCooldown = Math.Max(0f, _guardCooldown - deltaTime);
        _guardPulse = Math.Max(0f, _guardPulse - deltaTime * 2.25f);
        float previousHop = _hopTime;
        _hopTime = Math.Max(0f, _hopTime - deltaTime);
        if (previousHop > 0f && _hopTime <= 0f) _sounds.Add(SoundId.CartLand);
        _laneWait = Math.Max(0f, _laneWait - deltaTime);
        for (int i = 0; i < 2; i++)
        {
            _cooldown[i] = Math.Max(0f, _cooldown[i] - deltaTime);
            _attack[i] = Math.Max(0f, _attack[i] - deltaTime * 3.25f);
        }

        for (int i = 0; i < _hazards.Count; i++) _hazards[i].AttackMotion = Math.Max(0f, _hazards[i].AttackMotion - deltaTime * 3.3f);
        AgeEffects(deltaTime);
        CallPits();

        if (_phase == Phase.Resolving)
        {
            _speed = MoveToward(_speed, 0f, deltaTime * 8f);
            _jump = MoveToward(_jump, 0f, deltaTime * 2.2f);
            if (_phaseTime < 1.65f) return MinigameResult.None;

            _phase = _result ? Phase.Won : Phase.Lost;
            return _result ? MinigameResult.Success : MinigameResult.Failure;
        }

        if (_trial && _reset > 0f)
        {
            _reset = Math.Max(0f, _reset - deltaTime);
            return MinigameResult.None;
        }

        if (_phase == Phase.Boarding)
        {
            Boarding(deltaTime, p1, p2);
            return MinigameResult.None;
        }

        return Driving(deltaTime, p1, p2);
    }

    private void AgeEffects(float deltaTime)
    {
        for (int i = 0; i < _bursts.Count; i++) _bursts[i].Age += deltaTime;
        _bursts.RemoveAll(burst => burst.Age >= BurstTime);
        for (int i = 0; i < _defeats.Count; i++) _defeats[i].Age += deltaTime;
        _defeats.RemoveAll(defeat => defeat.Age >= DefeatTime);
        for (int i = 0; i < _crashes.Count; i++) _crashes[i].Age += deltaTime;
        _crashes.RemoveAll(crash => crash.Age >= CrashTime);
        _shake = Math.Max(0f, _shake - deltaTime);
        if (_dust >= 0f)
        {
            _dust += deltaTime;
            if (_dust >= DustTime) _dust = -1f;
        }
    }

    // 틈이 경고 거리에 들어오면 한 번 "함께 도약 준비"
    private void CallPits()
    {
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            if (h.Type != HazardType.Pit || !h.Warning || Resolved(h) || !_pitCalled.Add(h.Id)) continue;
            _cues.Add(RuleCue.Banner("틈 접근 · 함께 도약 준비", BannerTone.Bad, 0.9f));
        }
    }

    private static float MoveToward(float value, float target, float step)
    {
        return value + RuleMath.Clamp(target - value, -step, step);
    }

    private static float SeatX(int i)
    {
        return i == 1 ? 0.55f : -0.55f;
    }

    private void Boarding(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        PlayerInput[] inputs = { p1, p2 };
        for (int i = 0; i < 2; i++)
        {
            if (_boarded[i]) continue;

            float x = SeatX(i);
            if (_boarding[i] <= 0f)
            {
                float dx = inputs[i].X;
                float dz = inputs[i].Y;
                if (dx == 0f && dz == 0f && inputs[i].Held)
                {
                    dx = x - _ax[i];
                    dz = SeatZ - _az[i];
                }

                float step = 3.6f * deltaTime / Math.Max(1f, (float)Math.Sqrt(dx * dx + dz * dz));
                _ax[i] = RuleMath.Clamp(_ax[i] + dx * step, -3.6f, 3.6f);
                _az[i] = RuleMath.Clamp(_az[i] + dz * step, -2.6f, 2.9f);
                if (RuleMath.Distance(_ax[i], _az[i], x, SeatZ) > 0.65f) continue;
            }

            _boarding[i] = Math.Min(1f, _boarding[i] + deltaTime / 0.26f);
            _ax[i] = MoveToward(_ax[i], x, deltaTime * 3.6f);
            _az[i] = MoveToward(_az[i], SeatZ, deltaTime * 3.6f);
            if (_boarding[i] >= 1f)
            {
                _ax[i] = x;
                _az[i] = SeatZ;
                _boarded[i] = true;
            }
        }

        if (_boarded[0] && _boarded[1])
        {
            _cues.Add(RuleCue.Banner("탑승!", BannerTone.Good, 0.8f));
            SetPhase(Phase.Rails);
        }
    }

    // 1P: 가까운 적(곡괭이·망치는 바위도), 2P: 선로 폭 안의 마법탄 또는 적(랜턴은 빛줄기 안)
    private Hazard[] Targets()
    {
        Hazard[] wanted = new Hazard[2];
        string blade = _ids[0];
        string wand = _ids[1];
        float spread = Math.Max(0.60f, float.IsNaN(ProfileOf(wand).Lane) ? 0f : ProfileOf(wand).Lane);
        float bestClose = float.MaxValue;
        float bestBolt = float.MaxValue;
        float bestRanged = float.MaxValue;
        Hazard bolt = null;
        Hazard ranged = null;
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            if (!h.Armed) continue;

            bool close = (Creature(h) && !h.Strikes[0] || h.Type == HazardType.Rock && BreaksRock(blade))
                && h.Ahead <= Melee(blade) + (h.DouseUntil > _elapsed ? 2.4f : 0f) + (_speed + ChaseSpeed) * 0.18f && Aligned(h, blade);
            if (close && h.Ahead < bestClose)
            {
                bestClose = h.Ahead;
                wanted[0] = h;
            }

            if (wand == "lantern")
            {
                if (!h.Strikes[1] && InLight(h, _lane) && h.Ahead < bestRanged)
                {
                    bestRanged = h.Ahead;
                    ranged = h;
                }

                continue;
            }

            if (h.Type == HazardType.Bolt && Math.Abs(h.Lane - _lane) <= spread && h.Ahead < bestBolt)
            {
                bestBolt = h.Ahead;
                bolt = h;
            }

            if (Attackable(h) && !h.Strikes[1] && Math.Abs(h.Lane - _lane) <= spread && h.Ahead < bestRanged)
            {
                bestRanged = h.Ahead;
                ranged = h;
            }
        }

        wanted[1] = bolt ?? ranged;
        return wanted;
    }

    private bool Aligned(Hazard h, string form)
    {
        float hit = LaneHit(form);
        if (h.Type == HazardType.Rock)
        {
            for (int i = 0; i < h.Lanes.Length; i++)
            {
                if (Math.Abs(h.Lanes[i] - _lane) <= hit) return true;
            }

            return false;
        }

        return Math.Abs(h.Lane - _lane) <= hit;
    }

    private bool InLight(Hazard h, float lane)
    {
        return Attackable(h) && (h.Type != HazardType.Bolt || h.Launched) && h.Ahead >= -0.12f
            && h.Ahead <= ReachOf("lantern") && Math.Abs(h.Lane - lane) <= 0.40f + Math.Max(0f, h.Ahead) * 0.095f;
    }

    private bool Illuminate(Hazard h, float deltaTime)
    {
        if (!Illuminated(h)) h.Light = 0f;
        h.ExposedUntil = _elapsed + 2.6f;
        h.Light += deltaTime;
        return h.Light >= LightThreshold;
    }

    private void Mark(Hazard h, string form)
    {
        h.TagUntil = _elapsed + 5f;
        h.TagForm = form;
        h.BurnUntil = form == "torch" ? _elapsed + 5f : 0f;
        h.DouseUntil = form == "bucket" ? _elapsed + 5f : 0f;
    }

    private string Combo(Hazard h, string form)
    {
        if (h.DouseUntil > _elapsed) return "quenchSteam";
        if (h.BurnUntil > _elapsed) return "ignition";
        if (Illuminated(h)) return "critical";
        if (h.TagUntil > _elapsed)
        {
            if (form == "rope" || h.TagForm == "rope") return "tether";
            if (form == "pickaxe") return "shatter";
        }

        return null;
    }

    private void Impact(Hazard enemy, int player, string form)
    {
        enemy.Pending = false;
        if (enemy.Type == HazardType.Rock)
        {
            enemy.Status = HazardStatus.Broken;
            enemy.Armed = false;
            _bursts.Add(new Burst { Lane = Aligned(enemy, form) ? _lane : enemy.Lane, At = enemy.At });
            _sounds.Add(SoundId.CartBreak);
            _cues.Add(RuleCue.Banner("바위 분쇄 · 가속!", BannerTone.Good, 0.7f));
            Boost();
            return;
        }

        if (enemy.Type == HazardType.Bolt)
        {
            enemy.Status = HazardStatus.Broken;
            enemy.Armed = false;
            _bursts.Add(new Burst { Lane = enemy.Lane, At = enemy.At });
            _sounds.Add(SoundId.CartParry);
            if (form == "key")
            {
                Boost(1.65f, ComboMax);
                _cues.Add(RuleCue.Banner("봉인 해제 · 가속!", BannerTone.Good, 0.7f));
            }

            return;
        }

        if (enemy.Dual)
        {
            if (enemy.Strikes[player]) return;
            if (player == 1 && form != "lantern") Mark(enemy, form);
            enemy.Strikes[player] = true;
            _sounds.Add(SoundId.CartShield);
            if (!enemy.Strikes[0] || !enemy.Strikes[1]) return;
        }

        string team = enemy.Dual ? Combo(enemy, form) : null;
        enemy.Status = HazardStatus.Broken;
        enemy.Armed = false;
        if (form == "barrel") enemy.At += 1.25f;
        _sounds.Add(SoundId.CartBreak);
        _bursts.Add(new Burst { Lane = enemy.Lane, At = enemy.At });
        _defeats.Add(new Defeat { Model = HazardModel(enemy), Lane = enemy.Lane, At = enemy.At, Side = enemy.Lane < 1f ? -1f : 1f });
        _cues.Add(RuleCue.Act(player));
        if (enemy.Dual) _cues.Add(RuleCue.Banner("유령 해골 분쇄", BannerTone.Good, 0.9f));
        Boost();
        if (team != null) RewardCombo(team);
    }

    private void BeginAttack(PlayerInput[] inputs)
    {
        Hazard[] wanted = Targets();
        for (int i = 0; i < 2; i++)
        {
            if (!inputs[i].Action || _cooldown[i] > 0f || _jumpInputs[i].Blocked) continue;
            Attack active = _combat[i];
            if (active != null && (active.Phase == AttackPhase.Windup || active.Phase == AttackPhase.Flight || active.Phase == AttackPhase.Beam)) continue;
            Hazard enemy = wanted[i];
            JumpCue(out int pit, out _, out _, out _);
            if (enemy == null && pit >= 0) continue;

            string form = _ids[i];
            float cooldown = ProfileOf(form).Cooldown;
            _cooldown[i] = float.IsNaN(cooldown) ? (form == "barrel" ? 0.85f : 0.21f) : cooldown;
            _attack[i] = 1f;
            if (enemy != null && !Creature(enemy)) enemy.Pending = true;

            Attack attack = new Attack
            {
                Form = form,
                TargetId = enemy != null ? enemy.Id : -1,
                TargetLane = enemy != null ? enemy.Lane : _lane,
                FromLane = _lane
            };

            if (i == 0)
            {
                attack.Phase = AttackPhase.Windup;
                attack.Duration = 0.51f;
                _sounds.Add(SoundId.CartSwing);
                if (form == "barrel") Ram();
            }
            else if (form == "lantern")
            {
                attack.Phase = AttackPhase.Beam;
                attack.FromAt = _distance + 0.66f;
                attack.ToAt = _distance + WandRange;
                attack.At = attack.FromAt;
                attack.Duration = LightDuration;
                _sounds.Add(SoundId.CartBolt);
            }
            else
            {
                float fromAhead = enemy != null ? Math.Min(0.66f, enemy.Ahead * 0.40f) : 0.66f;
                attack.Phase = AttackPhase.Flight;
                attack.FromAt = _distance + fromAhead;
                attack.ToAt = enemy != null ? enemy.At : _distance + WandRange;
                attack.At = attack.FromAt;
                float closing = enemy != null && enemy.Type == HazardType.Bolt ? BoltSpeed : enemy != null && Creature(enemy) ? ChaseSpeed : 0f;
                attack.Duration = Math.Max(form == "key" ? 0.018f : 0.10f, (attack.ToAt - attack.FromAt) / (34f * ProfileOf(form).Speed + closing));
                _sounds.Add(SoundId.CartBolt);
                if (form == "barrel") Ram();
            }

            _combat[i] = attack;
        }
    }

    private bool Reachable(Hazard h, string form)
    {
        return !Resolved(h) && Aligned(h, form) && h.Ahead <= Melee(form) + (h.DouseUntil > _elapsed ? 2.4f : 0f) && h.Ahead >= -0.12f;
    }

    private void AdvanceAttacks(float deltaTime)
    {
        Attack swipe = _combat[0];
        if (swipe != null)
        {
            swipe.Age += deltaTime;
            if (swipe.Phase == AttackPhase.Windup && swipe.Age >= (swipe.Form == "hammer" ? HammerWindup : 0.080f)) ResolveSwipe(swipe);
            if (swipe.Age >= swipe.Duration) _combat[0] = null;
        }

        Attack bolt = _combat[1];
        if (bolt == null) return;

        bolt.Age += deltaTime;
        if (bolt.Phase == AttackPhase.Beam)
        {
            float step = Math.Min(deltaTime, Math.Max(0f, bolt.Duration - bolt.Age + deltaTime));
            for (int i = 0; i < _hazards.Count; i++)
            {
                Hazard h = _hazards[i];
                if (h.Strikes[1] || !InLight(h, bolt.FromLane)) continue;
                if (Illuminate(h, step))
                {
                    Impact(h, 1, "lantern");
                    bolt.Connected = true;
                }
            }

            _beamLight = RuleMath.Clamp01(bolt.Age / bolt.Duration);
            if (bolt.Age >= bolt.Duration) _combat[1] = null;
            return;
        }

        if (bolt.Phase == AttackPhase.Flight)
        {
            Hazard enemy = Find(bolt.TargetId);
            if (enemy != null) bolt.ToAt = enemy.At;
            float travel = Math.Min(1f, bolt.Age / bolt.Duration);
            bolt.At = bolt.FromAt + (bolt.ToAt - bolt.FromAt) * travel;
            if (travel >= 1f) ResolveShot(bolt, enemy);
        }

        if (bolt.Phase != AttackPhase.Flight && bolt.Age - bolt.Duration >= 0.24f) _combat[1] = null;
    }

    private void ResolveSwipe(Attack swipe)
    {
        Hazard enemy = Find(swipe.TargetId);
        string form = swipe.Form;
        bool rock = enemy != null && enemy.Type == HazardType.Rock && BreaksRock(form);
        bool valid = enemy != null && (Attackable(enemy) || rock && !Resolved(enemy));
        List<Hazard> bolts = new List<Hazard>();
        if (form == "barrel" || form == "bucket")
        {
            for (int i = 0; i < _hazards.Count; i++)
            {
                if (_hazards[i].Type == HazardType.Bolt && Reachable(_hazards[i], form)) bolts.Add(_hazards[i]);
            }
        }

        if (form == "hammer")
        {
            // 망치 충격파: 닿는 바위 하나와 적 둘까지
            List<Hazard> hits = new List<Hazard>();
            for (int i = 0; i < _hazards.Count && hits.Count == 0; i++)
            {
                if (_hazards[i].Type == HazardType.Rock && Reachable(_hazards[i], form)) hits.Add(_hazards[i]);
            }

            int enemies = 0;
            for (int i = 0; i < _hazards.Count && enemies < 2; i++)
            {
                Hazard h = _hazards[i];
                if (Creature(h) && Attackable(h) && Reachable(h, form))
                {
                    hits.Add(h);
                    enemies++;
                }
            }

            if (hits.Count > 0 || !valid || swipe.Age >= 0.44f)
            {
                if (enemy != null) enemy.Pending = false;
                swipe.Phase = hits.Count > 0 ? AttackPhase.Strike : AttackPhase.Miss;
                if (hits.Count > 0)
                {
                    swipe.TargetId = hits[0].Id;
                    swipe.Connected = true;
                    _cues.Add(RuleCue.Banner("망치 충격파 · 가속!", BannerTone.Good, 0.7f));
                }

                for (int i = 0; i < hits.Count; i++) Impact(hits[i], 0, form);
                if (hits.Count > 0) Boost(1.85f, ComboMax);
            }

            return;
        }

        if (valid && Reachable(enemy, form))
        {
            swipe.Phase = AttackPhase.Strike;
            swipe.Connected = true;
            Hazard second = null;
            for (int i = 0; i < _hazards.Count && second == null; i++)
            {
                Hazard h = _hazards[i];
                if (h == enemy || !Creature(h) || !Attackable(h) || h.Ahead < -0.12f) continue;
                bool hit = form == "barrel"
                    ? h.Lane == enemy.Lane && h.Ahead >= enemy.Ahead - 2f && h.Ahead - enemy.Ahead <= 7f
                    : (form == "torch" || form == "bucket") && h.Ahead <= Melee(form) && Math.Abs(h.Lane - _lane) <= LaneHit(form);
                if (hit) second = h;
            }

            Impact(enemy, 0, form);
            if (second != null) Impact(second, 0, form);
            for (int i = 0; i < bolts.Count; i++) Impact(bolts[i], 0, form);
        }
        else if (bolts.Count > 0)
        {
            swipe.Phase = AttackPhase.Strike;
            if (enemy != null) enemy.Pending = false;
            for (int i = 0; i < bolts.Count; i++) Impact(bolts[i], 0, form);
        }
        else if (!valid || swipe.Age >= 0.44f)
        {
            if (enemy != null) enemy.Pending = false;
            swipe.Phase = AttackPhase.Miss;
        }
    }

    private void ResolveShot(Attack bolt, Hazard enemy)
    {
        if (enemy != null) enemy.Pending = false;
        string form = bolt.Form;
        bool wide = form == "torch" || form == "bucket";
        Hazard hit = enemy != null && Attackable(enemy) ? enemy : null;
        List<Hazard> others = new List<Hazard>();
        if (wide)
        {
            for (int i = 0; i < _hazards.Count; i++)
            {
                Hazard h = _hazards[i];
                if (h == enemy || !Attackable(h)) continue;
                if (h.At >= bolt.FromAt - 0.12f && h.At <= bolt.FromAt + ReachOf(form) && Math.Abs(h.Lane - bolt.TargetLane) <= 1f && Math.Abs(h.At - bolt.ToAt) <= 7f) others.Add(h);
            }
        }

        List<Hazard> hits = new List<Hazard>();
        if (form == "crystal")
        {
            // 굴절탄: 맞은 적에서 가장 가까운 적으로 두 번 더 튕긴다.
            if (hit != null)
            {
                hits.Add(hit);
                while (hits.Count < 3)
                {
                    Hazard source = hits[hits.Count - 1];
                    Hazard next = null;
                    float best = float.MaxValue;
                    for (int i = 0; i < _hazards.Count; i++)
                    {
                        Hazard h = _hazards[i];
                        if (hits.Contains(h) || !Attackable(h) || h.Ahead < -0.12f || h.At > bolt.FromAt + ReachOf(form)) continue;
                        float d = (float)Math.Sqrt((source.Lane - h.Lane) * (source.Lane - h.Lane) * 9f + (source.At - h.At) * (source.At - h.At));
                        if (d < best)
                        {
                            best = d;
                            next = h;
                        }
                    }

                    if (next == null) break;
                    hits.Add(next);
                }
            }
        }
        else
        {
            if (hit != null && (form != "bucket" || hit.Type != HazardType.Bolt)) hits.Add(hit);
            for (int i = 0; i < others.Count && hits.Count < 2; i++)
            {
                if (form != "bucket" || others[i].Type != HazardType.Bolt) hits.Add(others[i]);
            }

            if (form == "bucket")
            {
                if (hit != null && hit.Type == HazardType.Bolt) hits.Add(hit);
                for (int i = 0; i < others.Count; i++)
                {
                    if (others[i].Type == HazardType.Bolt) hits.Add(others[i]);
                }
            }
        }

        bolt.Connected = hits.Count > 0;
        bolt.Phase = bolt.Connected ? AttackPhase.Impact : AttackPhase.Miss;
        for (int i = 0; i < hits.Count; i++) Impact(hits[i], 1, form);
    }

    private void Steer(float deltaTime, int intent)
    {
        if (intent == 0)
        {
            _laneWait = 0f;
        }
        else if (_laneWait <= 0f)
        {
            int next = Math.Max(0, Math.Min(2, _targetLane + intent));
            if (next != _targetLane)
            {
                _targetLane = next;
                _hopTime = HopDuration;
                _sounds.Add(SoundId.CartSwitch);
            }

            _laneWait = 0.48f;
        }

        _lane = MoveToward(_lane, _targetLane, _steering * deltaTime);
    }

    private bool Occupies(Hazard h, float atLane)
    {
        for (int i = 0; i < h.Lanes.Length; i++)
        {
            if (Math.Abs(h.Lanes[i] - atLane) < 0.53f) return true;
        }

        return false;
    }

    private bool HasLane(Hazard h, int lane)
    {
        for (int i = 0; i < h.Lanes.Length; i++)
        {
            if (h.Lanes[i] == lane) return true;
        }

        return false;
    }

    // 다가오는 틈과 도약 가능 여부. ready: 지금 함께 누르면 뛴다, reserved: 곧 뛸 차례(공격 키가 도약으로 쓰인다)
    private void JumpCue(out int pitId, out bool ready, out bool reserved, out bool grapple)
    {
        pitId = -1;
        ready = reserved = false;
        grapple = _ids[0] == "rope";
        Hazard pit = null;
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            if (h.Type != HazardType.Pit || !h.Warning || h.Ahead < GapRadius) continue;
            if (!HasLane(h, _targetLane) && !Occupies(h, _lane)) continue;
            pit = h;
            break;
        }

        if (pit == null) return;

        pitId = pit.Id;
        float edge = pit.Ahead - GapRadius;
        float time = pit.Lanes.Length == 3 || grapple ? 1.15f : 0.86f;
        float eta = edge / Math.Max(_speed, Minimum);
        ready = _jumpTarget < 0 && eta <= time;
        reserved = eta <= time + JumpGrace;
    }

    private bool JumpReserved()
    {
        if (_jumpTarget >= 0) return true;
        JumpCue(out _, out _, out bool reserved, out _);
        return reserved;
    }

    private bool BeginJump()
    {
        JumpCue(out int pitId, out bool ready, out _, out bool grapple);
        if (!ready) return false;

        Attack swing = _combat[0];
        if (swing != null && swing.Phase == AttackPhase.Windup)
        {
            Hazard enemy = Find(swing.TargetId);
            if (enemy != null) enemy.Pending = false;
            _combat[0] = null;
        }

        _jumpTarget = pitId;
        _jumpAge = 0f;
        _grapple = grapple;
        _attack[0] = _attack[1] = 1f;
        _sounds.Add(SoundId.CartJump);
        _cues.Add(RuleCue.Banner(grapple ? "함께 밧줄 도약!" : "함께 도약!", BannerTone.Good, 0.7f));
        _cues.Add(RuleCue.Act(0));
        _cues.Add(RuleCue.Act(1));
        return true;
    }

    // 두 사람의 방향 입력(같을 때만 반영)과 함께 도약
    private void RideInput(PlayerInput p1, PlayerInput p2)
    {
        bool reserved = JumpReserved();
        PlayerInput[] inputs = { p1, p2 };
        bool[] jump = new bool[2];
        for (int i = 0; i < 2; i++)
        {
            ref JumpInput state = ref _jumpInputs[i];
            bool held = inputs[i].Held;
            bool tap = !held && inputs[i].Action;
            if (held && !state.Held || tap)
            {
                state.Until = _elapsed + JumpGrace;
                state.Spent = false;
                state.Blocked = false;
            }

            if (reserved && (held || tap)) state.Blocked = true;
            state.Held = held;
            jump[i] = !state.Spent && (held || state.Until >= _elapsed);
        }

        if (jump[0] && jump[1] && BeginJump())
        {
            _jumpInputs[0].Spent = true;
            _jumpInputs[1].Spent = true;
        }

        int x0 = Math.Sign(p1.X);
        int x1 = Math.Sign(p2.X);
        int y0 = Math.Sign(p1.Y);
        int y1 = Math.Sign(p2.Y);
        _steerAgree = x0 == x1 ? x0 : 0;
        _accelAgree = y0 == y1 ? y0 : 0;
    }

    private void AdvanceJump(float deltaTime)
    {
        if (_jumpTarget < 0) return;

        _jumpAge += deltaTime;
        Hazard pit = Find(_jumpTarget);
        if (pit == null)
        {
            _jumpTarget = -1;
            return;
        }

        float across = RuleMath.Clamp01((_distance - pit.At + GapRadius) / (2f * GapRadius));
        float landing = RuleMath.Clamp01((_distance - pit.At - GapRadius) / JumpLanding);
        float rise = _distance < pit.At - GapRadius ? Ease(RuleMath.Clamp01(_jumpAge / (_grapple ? 0.29f : 0.15f))) : 1f;
        _jump = ((_grapple ? 0.55f : 0.70f) + (_grapple ? 0.55f : 0.30f) * (float)Math.Sin(across * Math.PI)) * rise * (1f - Ease(landing));
        if (landing >= 1f)
        {
            _jumpTarget = -1;
            _jumpAge = 0f;
            _jump = 0f;
            _dust = 0f;
            _sounds.Add(SoundId.CartLand);
        }
    }

    private static float Ease(float t)
    {
        t = RuleMath.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private void Travel(float deltaTime, float fromLane)
    {
        float previous = _distance;
        float next = previous + _speed * deltaTime;
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            if (Resolved(h) || Creature(h)) continue;

            if (h.Type == HazardType.Pit)
            {
                float near = h.At - GapRadius;
                float far = h.At + GapRadius;
                if (next < near) continue;

                bool jumped = _jumpTarget == h.Id;
                if (previous < far && Occupies(h, _lane) && !jumped)
                {
                    h.Status = HazardStatus.Hit;
                    _cues.Add(RuleCue.Banner("끊어진 선로에 추락", BannerTone.Bad, 0.9f));
                    Damage(h);
                    Collide(null, _lane);
                }
                else if (next >= far)
                {
                    h.Status = HazardStatus.Passed;
                    if (jumped) Boost();
                    else Dodge();
                }

                if (jumped && h.Lanes.Length == 3) _trialJump = true;
                continue;
            }

            if (h.Type == HazardType.Bolt) continue;

            float contact = h.Type == HazardType.Rock ? RockContact : 0f;
            if (next < h.At - contact) continue;

            if (!Occupies(h, _lane))
            {
                h.Status = HazardStatus.Passed;
                Dodge();
            }
            else
            {
                h.Status = HazardStatus.Broken;
                _cues.Add(RuleCue.Banner("바위 충돌", BannerTone.Bad, 0.8f));
                if (!Damage(h)) Collide(BoulderModels[h.Id % BoulderModels.Length], _lane);
            }
        }

        _distance = next;
    }

    private void MoveThreats(float deltaTime)
    {
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            if (Resolved(h)) continue;

            if (h.Type == HazardType.Bolt)
            {
                if (h.Ahead <= BoltLaunchRange)
                {
                    if (!h.Launched)
                    {
                        h.Launched = true;
                        _sounds.Add(SoundId.CartHostileShot);
                    }

                    h.At -= BoltSpeed * deltaTime * ApproachScale(h);
                    // 광차에 닿으면 피해
                    if (h.At - _distance <= 0.4f)
                    {
                        if (Occupies(h, _lane) && _jumpTarget < 0)
                        {
                            h.Status = HazardStatus.Hit;
                            _cues.Add(RuleCue.Banner("마법탄 피격", BannerTone.Bad, 0.8f));
                            Damage(h);
                        }
                        else
                        {
                            h.Status = HazardStatus.Passed;
                            Dodge();
                        }
                    }
                }

                continue;
            }

            if (!Creature(h)) continue;

            if (h.Status == HazardStatus.Hidden)
            {
                if (h.Ahead > (_trial ? 22f : 35f)) continue;
                h.Status = HazardStatus.Ahead;
            }

            if (h.Status == HazardStatus.Ahead)
            {
                float speed = ChaseSpeed * ApproachScale(h);
                h.At -= speed * deltaTime;
                if (h.Ahead <= 22f) h.Lane = MoveToward(h.Lane, _lane, deltaTime * speed * 0.56f);
                if (h.At - _distance > StrikeReach + (_speed + ChaseSpeed) * 0.95f) continue;
                h.Status = HazardStatus.Windup;
                h.StrikeLane = (int)Math.Round(_lane);
                _cues.Add(RuleCue.Banner("공격 예고 · 공격하거나 피하기", BannerTone.Bad, 0.7f));
            }

            if (h.Status == HazardStatus.Windup)
            {
                h.Windup = Math.Min(1f, h.Windup + deltaTime / WindupTime);
                h.Lane = MoveToward(h.Lane, h.StrikeLane, deltaTime * 3f);
                h.At = Math.Max(_distance + _speed * deltaTime + 1.65f, h.At - ChaseSpeed * deltaTime);
            }
        }
    }

    private void StrikeThreats()
    {
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            if (h.Status != HazardStatus.Windup || h.Windup < 1f) continue;

            h.AttackMotion = 1f;
            if (h.At - _distance <= StrikeReach && Math.Abs(_lane - h.StrikeLane) < 0.54f && _jumpTarget < 0)
            {
                h.Status = HazardStatus.Hit;
                string who = h.Type == HazardType.Monster ? "고블린" : h.Type == HazardType.Ward ? "유령" : "유령 해골";
                _cues.Add(RuleCue.Banner(who + " 공격에 맞음", BannerTone.Bad, 0.8f));
                if (!Damage(h)) Collide(null, h.Lane);
            }
            else
            {
                h.Status = HazardStatus.Passed;
                _cues.Add(RuleCue.Banner("피하기 성공 · 가속!", BannerTone.Good, 0.6f));
                Dodge();
            }
        }
    }

    private bool ResetTrial(bool success)
    {
        if (success) Complete++;
        if (Complete >= Needed) return true;

        for (int i = 0; i < 2; i++)
        {
            _jumpInputs[i].Until = float.NegativeInfinity;
            _jumpInputs[i].Spent = true;
            _jumpInputs[i].Blocked = true;
        }

        _brakeLane = RandomLane(_retry);
        _brakeHold = 0f;
        _brakeBuffered = false;
        _distance = 0f;
        _speed = _cruise;
        _hp = _maxHp;
        _jump = 0f;
        _jumpAge = 0f;
        _jumpTarget = -1;
        _trialJump = false;
        _boost = 0f;
        _hopTime = 0f;
        _combat[0] = _combat[1] = null;
        _ram = 0f;
        _guardCooldown = 0f;
        _reset = success ? 0.52f : 0.76f;
        _hazards = Route(_retry, Complete);
        _pitCalled.Clear();
        _phase = Phase.Rails;
        _phaseTime = 0f;
        _cues.Add(RuleCue.Banner(success ? "통과!" : "다시!", success ? BannerTone.Good : BannerTone.Bad, 0.8f));
        UpdateHazards();
        return false;
    }

    // 정차: 화살표 선로에 맞추고 둘 다 감속을 0.65초 유지(속도가 충분히 줄어든 상태에서)
    private MinigameResult Braking(float deltaTime)
    {
        bool aligned = Math.Abs(_lane - _brakeLane) < 0.42f;
        if (!BrakeConfirmed)
        {
            _brakeHold = aligned && _accelAgree < 0 && _speed <= BrakeSpeed ? Math.Min(BrakeRequired, _brakeHold + deltaTime) : 0f;
            if (BrakeConfirmed)
            {
                _sounds.Add(SoundId.CartBrake);
                _cues.Add(RuleCue.Banner("정차 중", BannerTone.Good, 0.8f));
            }
        }

        if (_distance < _length) return MinigameResult.None;

        _distance = _length;
        if (_trial && !_trialJump) return ResetTrial(false) ? MinigameResult.Success : MinigameResult.None;
        if (BrakeConfirmed)
        {
            if (_trial) return ResetTrial(true) ? MinigameResult.Success : MinigameResult.None;
            Finish(true, "stopped");
        }
        else if (!_brakeBuffered)
        {
            _brakeBuffered = true;
            _speed = 0f;
            _cues.Add(RuleCue.Banner("정차 실패 · 체력 −1", BannerTone.Bad, 1f));
            Damage(null);
            if (_hp <= 0)
            {
                if (_trial) return ResetTrial(false) ? MinigameResult.Success : MinigameResult.None;
                Finish(false, "overrun");
            }
        }

        return MinigameResult.None;
    }

    private MinigameResult Driving(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        RideInput(p1, p2);
        int accelerate = _accelAgree;
        bool settling = _phase == Phase.Braking && BrakeConfirmed;
        float bonus = _phase == Phase.Braking ? 0f : Math.Max(_boost, _ram > 0f ? 1.25f : 0f);
        float target = settling || accelerate < 0 ? Minimum : (accelerate > 0 ? _max : _cruise) + bonus;
        bool rolling = !_trial && _phase == Phase.Rails && _phaseTime <= 0.62f;
        float motor = rolling ? _cruise * Ease(_phaseTime / 0.62f) : target;
        bool stationBrake = _phase == Phase.Braking && (settling || accelerate < 0);
        float rate = rolling ? 9.5f : stationBrake ? _acceleration * 1.6f : accelerate != 0 || bonus > 0f && _speed < target ? _acceleration : 1.95f;
        _speed = _brakeBuffered ? 0f : MoveToward(_speed, Math.Min(target, motor), deltaTime * rate);

        float fromLane = _lane;
        Steer(deltaTime, settling ? 0 : _steerAgree);
        MoveThreats(deltaTime);
        UpdateHazards();
        AdvanceAttacks(deltaTime);
        if (!JumpReserved()) BeginAttack(new[] { p1, p2 });
        Travel(deltaTime, fromLane);
        AdvanceJump(deltaTime);
        StrikeThreats();

        if (_hp <= 0)
        {
            if (_trial) return ResetTrial(false) ? MinigameResult.Success : MinigameResult.None;
            Finish(false, "crash");
            return MinigameResult.None;
        }

        if (_phase == Phase.Rails)
        {
            for (int i = 0; i < _hazards.Count; i++)
            {
                Hazard h = _hazards[i];
                if (Creature(h) && (h.Status == HazardStatus.Ahead || h.Status == HazardStatus.Windup))
                {
                    SetPhase(Phase.Ambush);
                    break;
                }
            }
        }

        if (_distance >= _length - _stopZone && _phase != Phase.Braking) SetPhase(Phase.Braking);
        if (_phase == Phase.Braking)
        {
            MinigameResult result = Braking(deltaTime);
            if (result != MinigameResult.None) return result;
        }

        UpdateHazards();
        return MinigameResult.None;
    }

    // ---- 좌표 ----

    private float LaneX(float lane)
    {
        return (lane - 1f) * LaneSpacing;
    }

    public WorldPosition GetActor(int index)
    {
        if (!_boarded[index]) return new WorldPosition(_ax[index], 0f, CartZ + _az[index]);

        float lunge = index == 0 ? Lunge() : 0f;
        return new WorldPosition(LaneX(_lane) + Shake + SeatX(index), Lift + CartFloor, CartZ + SeatZ + lunge);
    }

    public void GetMarkers(List<RuleMarker> markers)
    {
        if (_phase == Phase.Boarding)
        {
            for (int i = 0; i < 2; i++)
            {
                markers.Add(new RuleMarker { Position = new WorldPosition(SeatX(i), 0f, CartZ + SeatZ), Radius = 0.4f, Player = i, Active = _boarded[i] });
            }

            return;
        }

        Hazard[] wanted = Targets();
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            if (Resolved(h) || h.Status == HazardStatus.Hidden || h.Ahead > _warningRange || h.Ahead < -0.65f) continue;

            float z = CartZ + h.Ahead * AheadScale;
            bool active = wanted[0] == h || wanted[1] == h;
            int player = wanted[0] == h ? 0 : wanted[1] == h ? 1 : -1;
            if (h.Type == HazardType.Rock || h.Type == HazardType.Pit)
            {
                for (int j = 0; j < h.Lanes.Length; j++)
                {
                    markers.Add(new RuleMarker { Position = new WorldPosition(LaneX(h.Lanes[j]), 0f, z), Radius = h.Type == HazardType.Pit ? 0.7f : 0.45f, Player = player, Active = active });
                }
            }
            else
            {
                markers.Add(new RuleMarker { Position = new WorldPosition(LaneX(h.Lane), 0f, z), Radius = 0.45f, Player = player, Active = active || Attackable(h) });
            }
        }
    }

    // ---- 3D 오브젝트 ----

    private float Lift
    {
        get
        {
            float hop = _hopTime > 0f ? (float)Math.Sin(Math.PI * (1f - _hopTime / HopDuration)) * HopHeight : 0f;
            return _jump * JumpHeight + hop + 0.21f * CameraScale * Recoil;
        }
    }

    private float AheadZ(float ahead)
    {
        return CartZ + ahead * AheadScale;
    }

    private static void Add(List<RuleVisual> visuals, string model, float x, float y, float z, float scale = ModelScale, float yaw = 0f, float pitch = 0f)
    {
        visuals.Add(new RuleVisual { Model = model, Position = new WorldPosition(x, y, z), Scale = scale, Yaw = yaw, Pitch = pitch });
    }

    private enum IdleKind
    {
        Goblin,
        Ghost,
        Skeleton
    }

    // 적 대기 동작(idle). seed로 적마다 박자를 어긋나게 하고, 공격 준비 중에는 몸을 뒤로 젖혔다가(attack) 덤빈다.
    private void AddIdle(List<RuleVisual> visuals, string model, float x, float y, float z, IdleKind kind, float seed, float grow, float windup, float attack)
    {
        grow = Math.Max(0.05f, grow);
        float t = _clock + seed * 0.73f;
        float lift;
        float yaw;
        float pitch;
        float scale;
        switch (kind)
        {
            case IdleKind.Goblin:
                lift = Math.Abs((float)Math.Sin(t * 5.2f)) * 0.07f;
                yaw = (float)Math.Sin(t * 1.7f) * 10f;
                pitch = (float)Math.Sin(t * 10.4f) * 2.5f;
                scale = 1f + (float)Math.Cos(t * 10.4f) * 0.025f;
                break;
            case IdleKind.Ghost:
                lift = 0.08f + (float)Math.Sin(t * 2.3f) * 0.09f;
                yaw = (float)Math.Sin(t * 0.9f) * 16f;
                pitch = (float)Math.Sin(t * 2.3f + 1f) * 5f;
                scale = 1f + (float)Math.Sin(t * 1.6f) * 0.04f;
                break;
            default:
                lift = Math.Abs((float)Math.Sin(t * 8f)) * 0.025f;
                yaw = (float)Math.Sin(t * 2.6f) * 6f;
                pitch = (float)Math.Sin(t * 3.1f) * 4f;
                scale = 1f;
                break;
        }

        pitch += -windup * 18f + attack * 35f;
        scale *= 1f + windup * 0.12f;
        float size = kind == IdleKind.Skeleton ? GateScale : 1f;
        Add(visuals, model, x, y + lift, z, ModelScale * scale * grow * size, 180f + yaw, pitch);
    }

    public void GetVisuals(List<RuleVisual> visuals)
    {
        // 선로: 광차가 달린 거리만큼 뒤로 흐른다.
        float offset = (-_distance * AheadScale) % RailLength;
        if (offset < 0f) offset += RailLength;
        for (int lane = 0; lane < 3; lane++)
        {
            for (float z = -4.2f + offset; z < ViewFar; z += RailLength) Add(visuals, "runaway_rail", LaneX(lane), 0.03f, z);
        }

        // 바닥(Minefloor 텍스처 타일): 선로와 같은 속도로 흐른다. 방 프리팹의 Floor 평면 바로 위에 깐다.
        float floorOffset = (-_distance * AheadScale) % FloorTile;
        if (floorOffset < 0f) floorOffset += FloorTile;
        for (float z = -4.2f + floorOffset - FloorTile; z < ViewFar + FloorTile; z += FloorTile) Add(visuals, "mine_floor", 0f, 0.005f, z, 1f);

        Decor(visuals);
        SpeedVisuals(visuals);

        // 광차와 바퀴
        float x = LaneX(_lane) + Shake;
        float lift = Lift;
        Add(visuals, "fx_shadow", x, 0.04f, CartZ, ModelScale * Math.Max(0.45f, 1f - lift * 0.35f));
        Add(visuals, "runaway_cart_body", x, lift, CartZ);
        CartEffects(visuals, x);
        float spin = _distance * AheadScale / (WheelY * ModelScale) * 57.2958f;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int end = -1; end <= 1; end += 2)
            {
                Add(visuals, "runaway_wheel", x + side * WheelX * ModelScale, lift + WheelY * ModelScale, CartZ + end * WheelZ * ModelScale, ModelScale, side < 0 ? 180f : 0f, side < 0 ? -spin : spin);
            }
        }

        // 방패(이지스): 준비되면 광차 앞에 방패, 막으면 번쩍
        if (HasShield && (GuardReady || _guardPulse > 0f))
        {
            Add(visuals, "runaway_monster_shield", x, lift + 0.35f, CartZ + 1.1f, ModelScale * (1f + _guardPulse * 0.4f), 0f);
        }

        // 위험물
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard h = _hazards[i];
            if (Resolved(h) || h.Status == HazardStatus.Hidden || h.Ahead > _warningRange + 2f || h.Ahead < -0.65f) continue;

            float z = AheadZ(h.Ahead);
            float grow = Ease(RuleMath.Clamp01((_warningRange + 2f - h.Ahead) / 3f));
            switch (h.Type)
            {
                case HazardType.Rock:
                    for (int j = 0; j < h.Lanes.Length; j++) Add(visuals, BoulderModels[(h.Id + j) % BoulderModels.Length], LaneX(h.Lanes[j]), 0f, z, ModelScale * Math.Max(0.05f, grow), (h.Id * 67 + j * 113) % 360);
                    break;
                case HazardType.Pit:
                    for (int j = 0; j < h.Lanes.Length; j++)
                    {
                        float lx = LaneX(h.Lanes[j]);
                        Add(visuals, "runaway_chasm", lx, 0f, z, 1f);
                        if (!h.Warning) continue;

                        // 함께 도약 표식: 도약할 수 있으면 금빛, 아직이면 빨간 화살
                        JumpCue(out int pitId, out bool ready, out _, out _);
                        bool gold = pitId == h.Id && ready;
                        float blink = 0.85f + 0.25f * (float)Math.Abs(Math.Sin(_clock * 8f));
                        for (int k = 1; k <= 3; k++) Add(visuals, gold ? "cart_jump_mark" : "runaway_warn", lx, 0.27f, AheadZ(h.Ahead - GapRadius - k * 1.6f), blink);
                    }
                    break;
                case HazardType.Bolt:
                    if (h.Launched) Add(visuals, "spectral_bolt", LaneX(h.Lane), 0.8f, z, 0.8f, 180f);
                    break;
                default:
                {
                    string model = HazardModel(h);
                    IdleKind kind = h.Type == HazardType.Monster ? IdleKind.Goblin : h.Type == HazardType.Ward ? IdleKind.Ghost : IdleKind.Skeleton;
                    float windup = h.Status == HazardStatus.Windup ? h.Windup : 0f;
                    AddIdle(visuals, model, LaneX(h.Lane), 0f, z, kind, h.Id, grow, windup, h.AttackMotion);
                    // 지금 맞을 수 있는 적(공격 준비 중)은 급소가 빛난다. 유령 해골은 맞힌 사람 수만큼
                    if (h.Status == HazardStatus.Windup)
                    {
                        float pulse = 0.45f + 0.15f * (float)Math.Sin(_clock * 14f);
                        Add(visuals, "weak_point", LaneX(h.Lane), kind == IdleKind.Skeleton ? 1.4f : 0.9f, z - 0.2f, pulse, 180f);
                    }

                    if (h.Dual)
                    {
                        for (int p = 0; p < 2; p++)
                        {
                            if (!h.Strikes[p]) continue;
                            Add(visuals, p == 0 ? "forge_plate_mark_sword" : "forge_plate_mark_wand", LaneX(h.Lane) + (p == 0 ? -0.35f : 0.35f), 1.9f, z, 1.4f, _clock * 180f % 360f);
                        }
                    }

                    if (h.BurnUntil > _elapsed) Add(visuals, "forge_flame", LaneX(h.Lane), 0.6f, z, 0.35f, _clock * 90f % 360f);
                    if (h.DouseUntil > _elapsed) Add(visuals, "forge_steam", LaneX(h.Lane), 1.0f, z, 1f);
                    break;
                }
            }
        }

        // 정차: 마지막 구간에서 화살표 선로와 정차선
        if (_phase == Phase.Braking || _length - _distance < _warningRange)
        {
            float ahead = _length - _distance;
            float blink = 0.9f + 0.2f * (float)Math.Abs(Math.Sin(_clock * 6f));
            for (int k = 0; k < 6; k++)
            {
                float a = ahead - _stopZone + k * (_stopZone / 6f);
                if (a < -0.5f || a > _warningRange) continue;
                Add(visuals, "cart_stop_arrow", LaneX(_brakeLane), 0.05f, AheadZ(a), BrakeConfirmed ? 1.2f : blink);
            }

            if (ahead < _warningRange) Add(visuals, "fx_finish", 0f, 0.03f, AheadZ(ahead), 1f);
        }

        // 부딪혀 튕겨 나가는 위험물과 충돌 효과
        for (int i = 0; i < _crashes.Count; i++)
        {
            Crash crash = _crashes[i];
            float t = crash.Age / CrashTime;
            float cx = LaneX(crash.Lane);
            float cz = CartZ + 1.0f;
            if (crash.Model != null)
            {
                Add(visuals, crash.Model, cx + crash.Side * t * 2.2f, (float)Math.Sin(Math.PI * t) * 1.6f, cz + t * 1.4f, ModelScale * (1f - 0.4f * t), 180f + crash.Side * t * 200f, -t * 420f);
            }

            if (crash.Age < BurstTime) Add(visuals, "weak_point", cx, 0.6f, cz - 0.2f, 0.4f + crash.Age / BurstTime * 1.2f, 180f);
        }

        // 1P 공격: 대상(없으면 사거리 앞) 쪽으로 궤적
        Attack swipe = _combat[0];
        if (swipe != null && swipe.Age < SlashTime)
        {
            Hazard enemy = Find(swipe.TargetId);
            WorldPosition target = enemy != null
                ? new WorldPosition(LaneX(enemy.Type == HazardType.Rock ? _lane : enemy.Lane), 0.9f, AheadZ(enemy.Ahead))
                : new WorldPosition(LaneX(_lane) + SeatX(0), 0.9f, AheadZ(MeleeRange * 0.56f));
            AddSlash(visuals, Chest(0), target, swipe.Age / SlashTime);
            if (swipe.Form == "hammer" && swipe.Connected) Add(visuals, "fx_dust", LaneX(_lane), 0.1f, AheadZ(2f), 2f * (swipe.Age / SlashTime) + 0.5f);
        }

        // 2P 공격: 마법탄(형태별 모양) 또는 랜턴 빛줄기
        Attack bolt = _combat[1];
        if (bolt != null)
        {
            if (bolt.Phase == AttackPhase.Beam)
            {
                float reach = (bolt.ToAt - bolt.FromAt) * _beamLight;
                for (float a = 0f; a < reach; a += 1.4f)
                {
                    float at = bolt.FromAt + a - _distance;
                    float spread = 0.40f + Math.Max(0f, at) * 0.095f;
                    Add(visuals, "ov_orb", LaneX(bolt.FromLane), 0.9f, AheadZ(at), 0.8f + spread * 0.6f);
                }
            }
            else if (bolt.Phase == AttackPhase.Flight)
            {
                float t = Math.Min(1f, bolt.Age / Math.Max(0.01f, bolt.Duration));
                float at = bolt.FromAt + (bolt.ToAt - bolt.FromAt) * t;
                float lane = bolt.FromLane + (bolt.TargetLane - bolt.FromLane) * t;
                string model = bolt.Form == "torch" ? "forge_flame" : bolt.Form == "bucket" ? "forge_steam" : "wand_bolt";
                Add(visuals, model, LaneX(lane), lift + 0.8f, AheadZ(at - _distance), bolt.Form == "torch" ? 0.5f : 0.7f);
            }
        }

        for (int i = 0; i < _bursts.Count; i++)
        {
            Burst burst = _bursts[i];
            float grow = 0.3f + burst.Age / BurstTime * 0.9f;
            Add(visuals, "weak_point", LaneX(burst.Lane), 0.7f, AheadZ(burst.At - _distance), grow, 180f);
        }

        for (int i = 0; i < _defeats.Count; i++)
        {
            Defeat defeat = _defeats[i];
            if (defeat.Model == null) continue;

            float t = defeat.Age;
            float k = t / DefeatTime;
            Add(visuals, defeat.Model, LaneX(defeat.Lane) + defeat.Side * t * 2.2f, t * 3.2f - t * t * 4f, AheadZ(defeat.At - _distance) + t * 0.6f,
                ModelSize(defeat.Model) * (1f - k * 0.7f), 180f + defeat.Side * t * 720f, -t * 260f);
        }
    }

    // 빠를 때(순항 속도보다 빠르면) 선로 양옆으로 흐르는 속도선
    private void SpeedVisuals(List<RuleVisual> visuals)
    {
        float over = _speed - _cruise - 0.6f;
        if (over <= 0f) return;

        int count = Math.Min(14, 5 + (int)(over * 3f));
        float travelled = _distance * AheadScale * 1.7f;
        for (int k = 0; k < count; k++)
        {
            float z = CartZ + 22f - ((travelled + k * 1.83f) % 24f);
            float side = k % 2 == 0 ? -1f : 1f;
            float x = side * (2.35f + (k * 0.37f) % 0.6f);
            Add(visuals, "fx_streak", x, 0.35f + (k % 3) * 0.3f, z, 1f + over * 0.15f);
        }
    }

    // 광차 주변 효과: 착지 흙먼지, 제동 불꽃
    private void CartEffects(List<RuleVisual> visuals, float x)
    {
        if (_dust >= 0f)
        {
            float t = _dust;
            for (int k = 0; k < 8; k++)
            {
                double angle = k * Math.PI / 4;
                float r = 0.6f + t * 2.2f;
                Add(visuals, "fx_dust", x + (float)Math.Cos(angle) * r, 0.05f + t * 0.4f, CartZ + (float)Math.Sin(angle) * r * 0.8f, 1.6f - t * 2.4f);
            }
        }

        if (_phase == Phase.Braking && _accelAgree < 0 && _speed > 0.5f)
        {
            int sparks = Math.Min(8, (int)(_speed * 1.2f));
            for (int k = 0; k < sparks; k++)
            {
                float phase = (_clock * 3.1f + k * 0.37f) % 1f;
                float side = k % 2 == 0 ? -1f : 1f;
                Add(visuals, "forge_spark", x + side * (WheelX * ModelScale + 0.05f + phase * 0.3f), 0.1f + phase * 0.5f - phase * phase * 0.6f,
                    CartZ - WheelZ * ModelScale - phase * 0.9f, 1.2f - phase);
            }
        }
    }

    // 선로 양옆 장식. 선로와 같은 속도로 흐르고, 판정과는 상관없다.
    private void Decor(List<RuleVisual> visuals)
    {
        float travelled = _distance * AheadScale;
        float offset = -travelled % DecorSpacing;
        if (offset < 0f) offset += DecorSpacing;
        int first = (int)Math.Floor(travelled / DecorSpacing);
        for (int k = 0; ; k++)
        {
            float z = -4.2f + offset + k * DecorSpacing;
            if (z > ViewFar) break;
            float mid = z + DecorSpacing * 0.5f;
            int n = first + k;
            if (((n % 2) + 2) % 2 == 0)
            {
                Add(visuals, "mine_timber", -TimberX, 0f, z, TimberScale, -90f);
                Add(visuals, "mine_timber", TimberX, 0f, z, TimberScale, 90f);
            }
            Add(visuals, "woodbox", -DecorX + 0.25f, 0f, mid, 0.3f, n * 23 % 40 - 20);
            // 왼쪽 갱목 사이에 가끔 돌 무더기(stone_06)
            if (((n % 3) + 3) % 3 == 1) Add(visuals, "stone_06", -DecorX + 0.6f, 0f, z + DecorSpacing * 0.2f, 0.5f, n * 53 % 360);
            // 자수정 4종(아트 2026-12-09)을 돌아가며. 크기 차이는 원본 그대로(01 큰 무리 → 04 작은 한 개)
            Add(visuals, Amethysts[((n % 4) + 4) % 4], DecorX - 0.5f, 0f, mid, 0.5f, n * 71 % 360);
        }
    }

    // ---- 충돌 ----

    private void Collide(string model, float lane)
    {
        _shake = ShakeTime;
        float side = lane < 1f ? -1f : lane > 1f ? 1f : (_random.NextDouble() < 0.5 ? -1f : 1f);
        _crashes.Add(new Crash { Model = model, Lane = lane, Side = side });
    }

    // 좌우로 떨던 흔들림은 없앴다(너무 흔들린다는 피드백). 대신 맞으면 광차가 살짝 들린다(Lift의 Recoil).
    private float Shake => 0f;
    private float Recoil => _shake > 0f ? (float)Math.Pow(_shake / ShakeTime, 3) : 0f;

    private static float ModelSize(string model)
    {
        return model == "runaway_skeleton" ? ModelScale * GateScale : ModelScale;
    }

    private static string HazardModel(Hazard h)
    {
        switch (h.Type)
        {
            case HazardType.Rock: return "stone_02";
            case HazardType.Monster: return "runaway_monster";
            case HazardType.Ward: return "runaway_ward";
            case HazardType.Skeleton: return "runaway_skeleton";
            case HazardType.Bolt: return "spectral_bolt";
            default: return null;
        }
    }

    // ---- 공격 대상 화살표 ----

    private const float ArrowHeight = 0.9f;

    public void GetArrows(List<RuleArrow> arrows)
    {
        if (_phase == Phase.Boarding || _phase == Phase.Resolving || _phase == Phase.Won || _phase == Phase.Lost) return;

        Hazard[] wanted = Targets();
        for (int i = 0; i < 2; i++)
        {
            Hazard h = wanted[i];
            if (h == null) continue;

            float lane = h.Type == HazardType.Rock ? _lane : h.Lane;
            WorldPosition to = new WorldPosition(LaneX(lane), ArrowHeight, AheadZ(h.Ahead));
            arrows.Add(new RuleArrow { From = Chest(i), To = to, Player = i, Ready = true });
        }
    }

    private WorldPosition Chest(int player)
    {
        WorldPosition feet = GetActor(player);
        return new WorldPosition(feet.X, feet.Y + 0.9f, feet.Z + 0.3f);
    }

    // 칼날 궤적(내장 모델 "@slash"). from에서 target 방향으로, progress 0 → 1 동안 한쪽에서 반대쪽으로 휘두른다.
    private static void AddSlash(List<RuleVisual> visuals, WorldPosition from, WorldPosition target, float progress)
    {
        float dx = target.X - from.X;
        float dz = target.Z - from.Z;
        float distance = (float)Math.Sqrt(dx * dx + dz * dz);
        float radius = Math.Max(0.8f, Math.Min(3.2f, distance));
        float yaw = (float)(Math.Atan2(dx, dz) * 57.2958) + SlashSweep * (2f * progress - 1f);
        visuals.Add(new RuleVisual { Model = "@slash", Position = new WorldPosition(from.X, target.Y, from.Z), Scale = radius, Yaw = yaw });
    }

    private float Lunge()
    {
        Attack swipe = _combat[0];
        if (swipe == null || swipe.Age >= LungeTime) return 0f;
        return (float)Math.Sin(Math.PI * swipe.Age / LungeTime) * LungeDistance;
    }

    // ---- 공격 판정 범위(히트박스) ----

    private const float HitboxShowTime = 0.35f;
    private const float HitboxFloor = 0.03f;

    private static RuleHitbox Rect(float x0, float x1, float z0, float z1, int player, bool active)
    {
        return new RuleHitbox
        {
            Center = new WorldPosition((x0 + x1) * 0.5f, HitboxFloor, (z0 + z1) * 0.5f),
            SizeX = Math.Abs(x1 - x0),
            SizeY = 0f,
            SizeZ = Math.Abs(z1 - z0),
            Player = player,
            Active = active
        };
    }

    // 공격하는 순간의 실제 범위. 1P: 지금 선로 ± 형태 폭, 앞 근접 사거리. 2P: 쏜 선로 ± 퍼짐, 앞 사거리
    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
        if (_phase == Phase.Boarding || _phase == Phase.Resolving || _phase == Phase.Won || _phase == Phase.Lost) return;

        Attack swipe = _combat[0];
        if (swipe != null && swipe.Age < HitboxShowTime)
        {
            float x = LaneX(_lane) + Shake;
            float half = LaneHit(swipe.Form) * LaneSpacing;
            hitboxes.Add(Rect(x - half, x + half, AheadZ(0f), AheadZ(Melee(swipe.Form)), 0, swipe.Connected));
        }

        Attack bolt = _combat[1];
        if (bolt != null && bolt.Age < bolt.Duration + 0.24f)
        {
            float lane = ProfileOf(bolt.Form).Lane;
            float spread = Math.Max(0.60f, float.IsNaN(lane) ? 0f : lane);
            float x = LaneX(bolt.FromLane);
            float half = spread * LaneSpacing;
            hitboxes.Add(Rect(x - half, x + half, AheadZ(0f), AheadZ(WandRange), 1, bolt.Connected));
        }
    }
}
