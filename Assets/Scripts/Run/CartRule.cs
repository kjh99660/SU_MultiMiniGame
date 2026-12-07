using System;
using System.Collections.Generic;

// 미친 폭주 광차 규칙. 프로토타입 HTML의 HellRunawayCart(makeSimulation)를 옮겼다.
// 두 사람이 같은 광차를 탄다. 1P W/S 속도, SPACE 도약(틈 앞)과 베기(고블린, 해골 방패). 2P ←→ 선로 전환, ENTER 마법(유령, 해골)
// 방: 광차에 올라탄 뒤 선로 → 습격 → 결전(1인칭 조준, CartCrossfire) → 짧은 제동 구간에서 광차가 스스로 감속해 정차선에 멈추면 성공(안내 없음). 체력 4, 86초
// 결전 구간 조작: 1P W/S(또는 E/Q) 속도, A/D 조준(한 칸 폭), SPACE 베기(근거리만). 2P ←→ 조준, I/K 선로 전환, ENTER 사격. 공격 판정에 높이는 없다.
// 결계 구역(trial): 짧은 코스를 2번 통과. 전 선로 틈을 도약으로 넘어야 1회로 친다. 체력 3, 체력이 다 되면 코스를 다시 시작. 1인칭 조준 없음
// 위치: 광차는 맵의 CartZ에 머물고, 앞쪽 위험물을 남은 거리만큼 앞(+z)에 자리 표시로 그린다.
public sealed class CartRule : IMinigameRule, IRuleSounds, IRuleBrief, IRuleVisuals, IRuleCues, IRuleHud
{
    private const float GapRadius = 2.07f;
    private const float JumpLanding = 0.55f;
    private const float RiderSpeed = 2.55f;
    private const float CartContact = 1.35f;
    // 1P 베기 범위(앞 거리). 프로토타입은 -0.12 ~ melee였으나 광차 몸체와 겹쳐 보여 진행 방향으로 옮겼다.
    // 적(모두 광차를 향해 오는 탈것)은 CartContact에서 부딪히므로 앞쪽 끝을 1.0으로 당겨도 놓치는 적은 없다.
    private const float MeleeNear = 1.0f;
    private const float MeleeShift = 2.0f;

    // 적 대기 동작(idle) 시계. 일시정지 중에는 Tick이 불리지 않아 멈춘다.
    private float _clock;
    private const float WarningRange = 31f;
    private const float BoostGain = 1.35f;
    private const float BoostMax = 2f;
    private const float BoostDecay = 0.28f;
    private const float ExteriorFar = 61f;
    private const float ExteriorPast = -5f;
    private const float HandoffReaction = 1f;
    private const float Minimum = 3.15f;
    private const float SeatZ = 0.13f;

    // 방의 구간 길이. 습격 끝 = 1인칭 조준 시작
    private const float RailsLength = 104f;
    private const float AmbushLength = CartCrossfire.Start;
    private const float ClimaxLength = CartCrossfire.End;
    // 결전이 끝난 뒤 정차선까지(프로토타입은 CartCrossfire.Finish 477, 45만큼). 게임 요소가 없어 짧게 줄였다.
    private const float FinishLength = ClimaxLength + 12f;

    // 화면 배치(임시값)
    private const float LaneSpacing = 1.5f;
    private const float CartZ = -2.4f;
    private const float AheadScale = 0.2f;
    // 1인칭 조준 구간의 3D 배치. 표적은 실제 거리만큼 광차 앞에, 화면 좌우(x)만큼 옆에 선다.
    // 화면 x 0~1 → 폭 AimWidth, 앞 거리 → AimNear + 거리 × AimDistance. 화면 y(높이)는 쓰지 않는다.
    private const float AimWidth = 6f;
    private const float AimNear = 0.9f;
    private const float AimDistance = 0.14f;
    // 3D 모델(Resources/Visuals, 프로토타입 메시) 배치. 임시값
    private const float ModelScale = 0.55f;
    // 해골 수문장(결전의 마지막 적, 결계 「해골 수문장」의 적)은 다른 적보다 크게 그린다. 판정 범위는 그대로
    private const float GateScale = 1.5f;
    // 광차 바닥(타는 사람의 발) 높이, 도약 높이, 선로 전환 홉 높이
    private const float CartFloor = 0.45f;
    private const float JumpHeight = 1.1f;
    private const float HopHeight = 0.3f;
    private const float HopDuration = 0.30f;
    // 선로 모델 한 칸의 길이(3.36 × ModelScale)
    private const float RailLength = 1.848f;
    // 바퀴 모델(Minecart.fbx에서 분리)의 중심 위치와 반지름. 몸체 모델 좌표
    private const float WheelX = 0.844f;
    private const float WheelY = 0.288f;
    private const float WheelZ = 0.668f;
    // 선로 옆 장식(갱목, 나무상자, 자수정) 간격과 거리
    private const float DecorSpacing = 4.2f;
    private const float DecorX = 3.6f;
    private static readonly string[] BoulderModels = { "runaway_boulder", "runaway_boulder_2", "runaway_boulder_3" };
    private const float BurstTime = 0.35f;
    // 1P 베기 연출: 칼날 궤적이 보이는 시간, 내딛는 시간과 거리
    private const float SlashTime = 0.26f;
    private const float LungeTime = 0.3f;
    private const float LungeDistance = 0.5f;
    // 궤적은 이 각도(도)에서 반대쪽까지 휘두른다.
    private const float SlashSweep = 55f;

    private static readonly float[,] Tunes =
    {
        // cruise, max, acceleration, steering, reach, melee
        { 6.35f, 10.3f, 4.7f, 3.7f, 19f, 6.35f },
        { 5.90f, 9.65f, 4.3f, 3.5f, 20f, 6.10f },
        { 6.77f, 10.8f, 5.15f, 4.3f, 19.5f, 6.80f }
    };

    private static readonly string[] TrialNames = { "광차 제동과 도약", "유령 선로", "해골 수문장" };
    private static readonly string[] TrialVerbs =
    {
        "끊어진 선로가 다가오면 바닥에 빨간 화살표가 깜빡여요.\n그때 1P가 SPACE를 눌러 세 선로가 모두 끊긴 틈을 뛰어넘어요.",
        "광차로 틈을 뛰어넘으며 달려요.\n앞을 막는 유령은 2P가 ENTER 마법으로 물리쳐요.",
        "광차로 틈을 뛰어넘고 해골 수문장을 쓰러뜨려요.\n2P가 마법으로 방패를 깨면 1P가 칼로 마무리해요."
    };

    private enum HazardType
    {
        Rock,
        Pit,
        Monster,
        Ward,
        Skeleton
    }

    private enum HazardStatus
    {
        Ahead,
        Passing,
        Passed,
        Broken,
        Hit,
        Engaged
    }

    private enum Phase
    {
        Boarding,
        Rails,
        Ambush,
        Climax,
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
        public int Lane;
        public int[] Lanes;
        public bool Cart;
        // 0 = 1P(베기) 대상, 1 = 2P(마법) 대상, -1 = 공격 대상 아님
        public int Role;
        public bool Mandatory;
        public bool Shielded;
        public int SecondLane;
        public HazardStatus Status;
        public bool Armed;
        public bool Pending;
        public bool Warning;
    }

    private sealed class Attack
    {
        public float Age;
        public float Duration;
        public bool Flight;
        public bool Done;
        public int TargetId = -1;
        public float FromAt;
        public float ToAt;
        public float FromLane;
        public float ToLane;
        // 이 공격이 맞혔다(히트박스를 금색으로)
        public bool Hit;
    }

    // 부서짐 효과(선로 번호, 거리, 나이)
    private sealed class Burst
    {
        public float Lane;
        public float At;
        public float Age;
    }

    private readonly List<Burst> _bursts = new List<Burst>();

    // 처치되어 날아가는 적(모델, 선로, 거리, 나이)
    private sealed class Defeat
    {
        public string Model;
        public float Lane;
        public float At;
        public float Age;
        public float Side;
    }

    private const float DefeatTime = 0.55f;
    private const float DustTime = 0.45f;
    private readonly List<Defeat> _defeats = new List<Defeat>();
    // 착지 흙먼지 나이(음수면 없음)
    private float _dust = -1f;
    private readonly List<RuleCue> _cues = new List<RuleCue>();
    // "점프!" 예고를 이미 띄운 틈
    private readonly HashSet<int> _pitCalled = new HashSet<int>();

    // 광차와 부딪힌 위험물. Model이 있으면 튕겨 나가는 모습을 그린다.
    private sealed class Crash
    {
        public string Model;
        public float Lane;
        public float Side;
        public float Age;
    }

    private const float CrashTime = 0.6f;
    private const float ShakeTime = 0.45f;
    private readonly List<Crash> _crashes = new List<Crash>();
    // 부딪힌 뒤 광차가 흔들리는 남은 시간
    private float _shake;

    private readonly Random _random;
    private readonly bool _trial;
    private readonly int _mode;
    private readonly string _blade;
    private readonly string _wand;
    private readonly float _cruise;
    private readonly float _max;
    private readonly float _acceleration;
    private readonly float _steering;
    private readonly float _melee;
    private readonly float _reach;
    private readonly float _laneHit;
    private readonly float _shotSpeed;
    private readonly int _maxHp;
    private readonly float _baseLength;

    private readonly float[] _cooldown = new float[2];
    private readonly Attack[] _combat = new Attack[2];
    private readonly float[] _ax = new float[2];
    private readonly float[] _az = new float[2];
    private readonly bool[] _boarded = new bool[2];
    private readonly float[] _boarding = new float[2];

    private List<Hazard> _hazards;
    private readonly CartCrossfire _crossfire;
    private readonly List<string> _sounds = new List<string>();
    // 선로를 바꾼 뒤 착지까지 남은 시간(프로토타입 hopDuration 0.30초)
    private float _hopTime;
    private int _nextId;
    private Phase _phase;
    private float _phaseTime;
    private float _distance;
    private float _length;
    private float _speed;
    private float _boost;
    private float _lane = 1f;
    private int _targetLane = 1;
    private float _laneWait;
    private float _jump;
    private float _jumpAge;
    private int _jumpTarget = -1;
    private bool _trialJump;
    private float _reset;
    private int _hp;
    private float _courseDistance;
    private bool _result;
    private string _reason = "";
    private float _lastP2X;


    public CartRule(int mode, RuleContext context)
    {
        _random = new Random(context.Seed);
        _trial = context.Boss;
        _mode = context.Boss ? (mode < 0 || mode > 2 ? 0 : mode) : 0;
        Needed = context.Boss ? context.Needed : 1;

        _blade = RuleMath.FormId(context.FormIds, 0);
        _wand = RuleMath.FormId(context.FormIds, 1);
        _cruise = Tunes[_mode, 0];
        _max = Tunes[_mode, 1];
        _acceleration = Tunes[_mode, 2];
        _steering = Tunes[_mode, 3];

        float bladeMelee = _blade == "pickaxe" ? 1.6f : _blade == "rope" ? 3f : _blade == "shield" ? -0.95f : _blade == "barrel" ? 2.4f : 0f;
        float wandReach = _wand == "torch" ? -5f : _wand == "bucket" ? 1f : 0f;
        _melee = Tunes[_mode, 5] + 1.5f + bladeMelee;
        _reach = Tunes[_mode, 4] + (_trial ? 1f : 0f) + wandReach;
        _laneHit = _blade == "shield" ? 0.55f : _blade == "barrel" ? 0.35f : 0.49f;
        _shotSpeed = _wand == "torch" ? 48f : _wand == "bucket" ? 25f : 34f;
        _maxHp = _trial ? 3 : 4;
        _baseLength = _trial ? (_mode == 2 ? 62f : 55f) : FinishLength;

        _length = _baseLength;
        _hp = _maxHp;
        _hazards = Route(0);
        if (!_trial) _crossfire = new CartCrossfire(_random, _melee, _blade, _wand);

        if (_trial)
        {
            _phase = Phase.Rails;
            _speed = _cruise;
            _boarded[0] = _boarded[1] = true;
        }
        else
        {
            _phase = Phase.Boarding;
            _ax[0] = -1.64f;
            _az[0] = -1.16f;
            _ax[1] = 1.64f;
            _az[1] = -1.16f;
        }

        UpdateHazards();
    }

    public string Name => "미친 폭주 광차" + (_trial ? " · " + TrialNames[_mode] : "");
    // 방 제한시간: 프로토타입 116초에서 30초 줄임(2026-12-05 결정)
    public float Duration => _trial ? 84f : 86f;

    // 소개 문구는 한 문장마다 줄을 바꾼다(소개 카드와 ESC 규칙 화면).
    public string Verb => _trial ? TrialVerbs[_mode] : "두 사람이 한 광차를 타고 끝까지 달려요.\n2P는 ←→로 선로를 바꿔 바위를 피하고, 1P는 끊어진 선로 앞에서 SPACE로 뛰어넘어요.\n고블린은 1P가 칼로, 유령은 2P가 마법으로 물리쳐요.\n마지막 결전에서는 해골 수문장을 함께 쓰러뜨려야 해요.\n수문장을 쓰러뜨리면 광차가 알아서 멈춰요.";
    public string Sword => _trial ? "1P   W·S 속도  ·  SPACE 베기·도약" : "1P   W·S 속도  ·  SPACE 베기·도약   (결전: A·D 조준, 가까이 온 적에게 SPACE)";
    public string Wand => _trial ? "2P   ←→ 선로 바꾸기  ·  ENTER 마법" : "2P   ←→ 선로 바꾸기  ·  ENTER 마법   (결전: ←→ 조준, I·K 선로 바꾸기)";

    // 프로토타입: 결과가 나오면 바퀴 소리를 끈다.
    public float Wheels => _phase == Phase.Rails || _phase == Phase.Ambush || _phase == Phase.Climax || _phase == Phase.Braking ? _speed / _max : 0f;

    public void DrainSounds(List<string> sounds)
    {
        sounds.AddRange(_sounds);
        _sounds.Clear();
    }
    public int Complete { get; private set; }
    public int Needed { get; private set; }
    public int ActorCount => 2;

    // ---- HUD 그림(IRuleHud) ----
    private static readonly float[] CourseMarks = { RailsLength, AmbushLength, ClimaxLength };

    public int Health => Math.Max(0, _hp);
    public int HealthMax => _maxHp;
    public float Course => _length > 0f ? RuleMath.Clamp01(_distance / _length) : -1f;
    public int CourseMarkCount => _trial ? 0 : CourseMarks.Length;
    public float CourseMark(int index) => CourseMarks[index] / _length;

    public string Hint
    {
        get
        {
            // 체력은 HUD 하트(IRuleHud)로 보여 준다.
            string hp = "";
            switch (_phase)
            {
                case Phase.Boarding: return "두 사람 모두 광차에 타요 (이동해서 자리로)" + hp;
                // 제동은 게임 요소가 아니라 안내를 띄우지 않는다.
                case Phase.Braking: return null;
                case Phase.Resolving: return _result ? null : (_reason == "timeout" ? "시간 초과" : "광차 파손") + hp;
            }

            if (Cockpit)
            {
                string aim1 = _crossfire.Aim[0].Ready ? "1P 지금 SPACE 베기!" : "1P A/D 조준 · 가까이 오면 SPACE";
                string aim2 = _crossfire.Aim[1].Ready ? "2P 지금 ENTER 사격!" : "2P ←→ 조준 · I/K 선로";
                string goal = _crossfire.GoalCleared ? "수문장 격파" : "격파 " + _crossfire.DefeatedCount + "/" + _crossfire.Targets.Count;
                return aim1 + " · " + aim2 + " · " + goal + hp;
            }

            JumpCue(out int pit, out bool ready);
            Hazard[] wanted = Targets();
            string p1 = pit >= 0 ? (ready ? "1P 지금 SPACE 도약!" : "1P 도약 준비") : wanted[0] != null ? "1P SPACE " + Label(wanted[0]) : "1P W/S 속도";
            string p2 = wanted[1] != null ? "2P ENTER " + (wanted[1].Shielded ? "방패 파괴" : Label(wanted[1])) : "2P ←→ 선로";
            return p1 + " · " + p2 + hp;
        }
    }

    private static string Label(Hazard hazard)
    {
        switch (hazard.Type)
        {
            case HazardType.Rock: return "바위";
            case HazardType.Pit: return "틈";
            case HazardType.Monster: return "고블린";
            case HazardType.Ward: return "유령";
            default: return "해골 수문장";
        }
    }

    private float RandomFloat()
    {
        return (float)_random.NextDouble();
    }

    private int RandomLane()
    {
        return _random.Next(3);
    }

    private int Adjacent(int lane)
    {
        return lane == 1 ? (RandomFloat() < 0.5f ? 0 : 2) : 1;
    }

    private static readonly int[] AllLanes = { 0, 1, 2 };

    private void Add(List<Hazard> list, HazardType type, float at, int lane, int[] footprint = null, bool mandatory = false)
    {
        int role = type == HazardType.Monster ? 0 : type == HazardType.Ward || type == HazardType.Skeleton ? 1 : -1;
        bool cart = role >= 0;
        bool chained = type == HazardType.Skeleton;
        if (cart) at += 17f;

        list.Add(new Hazard
        {
            Id = _nextId++,
            Type = type,
            At = at,
            Ahead = at,
            Lane = lane,
            Lanes = footprint ?? (mandatory ? AllLanes : new[] { lane }),
            Cart = cart,
            Role = role,
            Mandatory = mandatory,
            Shielded = chained,
            SecondLane = chained ? Adjacent(lane) : -1,
            Status = HazardStatus.Ahead
        });
    }

    private List<Hazard> Route(int round)
    {
        List<Hazard> list = new List<Hazard>();
        if (_trial)
        {
            Add(list, HazardType.Rock, 9f, RandomLane());
            Add(list, HazardType.Pit, 23f, 1, AllLanes);
            if (_mode == 1) Add(list, HazardType.Ward, 40f, RandomLane(), null, true);
            else if (_mode == 2) Add(list, HazardType.Skeleton, 43f, RandomLane(), null, true);
            else Add(list, HazardType.Monster, 38f, RandomLane());
            return list;
        }

        Add(list, HazardType.Rock, 21f, RandomLane());
        int shelf = RandomLane();
        Add(list, HazardType.Rock, 39f, shelf, _mode == 1 ? new[] { shelf, Adjacent(shelf) } : new[] { shelf });
        Add(list, HazardType.Pit, 58f, 1, AllLanes);
        Add(list, HazardType.Rock, 82f, RandomLane());
        int fracture = _mode != 2 ? RandomLane() : 1;
        Add(list, HazardType.Pit, 102f, fracture, _mode == 2 ? new[] { 0, 1 } : new[] { fracture });

        bool monsterFirst = RandomFloat() < 0.5f;
        Add(list, monsterFirst ? HazardType.Monster : HazardType.Ward, 126 + _random.Next(8), RandomLane());
        Add(list, monsterFirst ? HazardType.Ward : HazardType.Monster, 151 + _random.Next(6), RandomLane());
        Add(list, HazardType.Rock, 173 + _random.Next(7), RandomLane());
        Add(list, RandomFloat() < 0.5f ? HazardType.Monster : HazardType.Ward, 198 + _random.Next(6), RandomLane());
        Add(list, RandomFloat() < 0.5f ? HazardType.Monster : HazardType.Ward, 214 + _random.Next(5), RandomLane());
        // 그 뒤는 1인칭 조준 구간(CartCrossfire)의 표적이 맡는다.
        return list;
    }

    private static bool Resolved(Hazard hazard)
    {
        return hazard.Status == HazardStatus.Broken || hazard.Status == HazardStatus.Passing || hazard.Status == HazardStatus.Passed || hazard.Status == HazardStatus.Hit;
    }

    private static bool Attackable(Hazard hazard)
    {
        return hazard.Role >= 0 && !Resolved(hazard);
    }

    private Hazard Find(int id)
    {
        for (int i = 0; i < _hazards.Count; i++)
        {
            if (_hazards[i].Id == id) return _hazards[i];
        }

        return null;
    }

    private void Boost()
    {
        if (_hp <= 0 || _phase == Phase.Braking) return;
        _boost = Math.Min(BoostMax, _boost + BoostGain);
    }

    private void UpdateHazards()
    {
        _courseDistance = _distance;
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard hazard = _hazards[i];
            hazard.Ahead = hazard.At - _distance;
            if (hazard.Status == HazardStatus.Passing && hazard.Ahead < ExteriorPast)
            {
                hazard.Status = HazardStatus.Passed;
                Boost();
            }

            hazard.Warning = !Resolved(hazard) && hazard.Ahead <= WarningRange && hazard.Ahead >= -0.65f;
            bool valid = Attackable(hazard) && hazard.Ahead >= (hazard.Role == 0 ? MeleeNear : -0.12f);
            float closing = _speed + (hazard.Status == HazardStatus.Ahead ? RiderSpeed : 0f);
            hazard.Armed = valid && !hazard.Pending && hazard.Ahead <= (hazard.Role == 0 ? MeleeFar + closing * 0.18f : _reach);
        }
    }

    // 결계 구역 코스: 광차가 늦게 와도 적이 너무 가까이 생기지 않게 미룬다.
    private void SyncTrialRoute()
    {
        if (!_trial || _distance == _courseDistance || Complete >= Needed) return;

        float minimumAhead = CartContact + (_max + BoostMax + RiderSpeed) * HandoffReaction;
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard hazard = _hazards[i];
            if (!hazard.Cart || hazard.Status != HazardStatus.Ahead) continue;

            hazard.At = Math.Max(hazard.At, _distance + minimumAhead);
            if (hazard.Mandatory) _length = Math.Max(_length, hazard.At);
        }

        UpdateHazards();
    }

    private void Finish(bool win, string reason)
    {
        _result = win;
        _reason = reason;
        _combat[0] = _combat[1] = null;
        _phase = Phase.Resolving;
        _phaseTime = 0f;
    }

    private void Damage()
    {
        if (_hp <= 0) return;

        _hp--;
        _sounds.Add(SoundId.CartHit);
        _cues.Add(RuleCue.Shake(0.22f, 0.35f));
        _cues.Add(RuleCue.Flash(0.9f, 0.2f, 0.2f, 0.28f, 0.3f));
        _cues.Add(RuleCue.Hurt(0));
        _cues.Add(RuleCue.Hurt(1));
        if (_boost > 0f)
        {
            _speed = Math.Max(0f, _speed - _boost);
            _boost = 0f;
        }
    }

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        _clock += deltaTime;
        if (_trial && Complete >= Needed) return MinigameResult.Success;
        if (_phase == Phase.Won) return MinigameResult.Success;
        if (_phase == Phase.Lost) return MinigameResult.Failure;

        SyncTrialRoute();
        _phaseTime += deltaTime;
        _boost = Math.Max(0f, _boost - deltaTime * BoostDecay);
        _laneWait = Math.Max(0f, _laneWait - deltaTime);
        for (int i = 0; i < 2; i++) _cooldown[i] = Math.Max(0f, _cooldown[i] - deltaTime);
        for (int i = 0; i < _bursts.Count; i++) _bursts[i].Age += deltaTime;
        _bursts.RemoveAll(burst => burst.Age >= BurstTime);
        for (int i = 0; i < _defeats.Count; i++) _defeats[i].Age += deltaTime;
        _defeats.RemoveAll(defeat => defeat.Age >= DefeatTime);
        if (_dust >= 0f)
        {
            _dust += deltaTime;
            if (_dust >= DustTime) _dust = -1f;
        }

        CallPits();
        for (int i = 0; i < _crashes.Count; i++) _crashes[i].Age += deltaTime;
        _crashes.RemoveAll(crash => crash.Age >= CrashTime);
        _shake = Math.Max(0f, _shake - deltaTime);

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
        }
        else
        {
            bool win = Driving(deltaTime, p1, p2);
            if (win) return MinigameResult.Success;
        }

        _lastP2X = p2.X;
        return MinigameResult.None;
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

        if (_boarded[0] && _boarded[1]) SetPhase(Phase.Rails);
    }

    private Hazard[] Targets()
    {
        Hazard[] wanted = new Hazard[2];
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard hazard = _hazards[i];
            float tolerance = hazard.Role == 0 && _blade == "shield" ? 0.53f
                : hazard.Role == 0 && _blade == "barrel" ? 0.35f
                : hazard.Role == 1 && _wand == "torch" ? 0.76f
                : 0.44f;
            if (!hazard.Armed || Math.Abs(hazard.Lane - _lane) > tolerance || hazard.Role < 0 || wanted[hazard.Role] != null) continue;

            wanted[hazard.Role] = hazard;
        }

        return wanted;
    }

    private void Impact(Hazard enemy)
    {
        enemy.Pending = false;
        if (enemy.Shielded)
        {
            enemy.Shielded = false;
            enemy.Role = 0;
            enemy.Lane = enemy.SecondLane;
            enemy.Lanes = enemy.Mandatory ? AllLanes : new[] { enemy.Lane };
            _sounds.Add(SoundId.CartShield);
            return;
        }

        _sounds.Add(SoundId.CartBreak);
        _bursts.Add(new Burst { Lane = enemy.Lane, At = enemy.At });
        _defeats.Add(new Defeat { Model = HazardModel(enemy), Lane = enemy.Lane, At = enemy.At, Side = enemy.Lane < 1f ? -1f : 1f });
        _cues.Add(RuleCue.Hitstop(0.05f));
        _cues.Add(RuleCue.Shake(0.07f, 0.15f));
        enemy.Status = HazardStatus.Broken;
        enemy.Armed = false;
        Boost();
    }

    private void BeginAttack(PlayerInput p1, PlayerInput p2, bool jumping)
    {
        Hazard[] wanted = Targets();
        PlayerInput[] inputs = { p1, p2 };
        for (int i = 0; i < 2; i++)
        {
            if (!inputs[i].Action || _cooldown[i] > 0f || i == 0 && jumping) continue;
            if (_combat[i] != null && !_combat[i].Done) continue;

            _cooldown[i] = 0.21f;
            Hazard enemy = wanted[i];
            if (enemy != null) enemy.Pending = true;

            _sounds.Add(i == 0 ? SoundId.CartSwing : SoundId.CartBolt);
            _cues.Add(RuleCue.Act(i));
            if (i == 0)
            {
                _combat[0] = new Attack { Duration = 0.51f, TargetId = enemy != null ? enemy.Id : -1 };
            }
            else
            {
                float fromAhead = enemy != null ? Math.Min(0.66f, enemy.Ahead * 0.40f) : 0.66f;
                float fromAt = _distance + fromAhead;
                float toAt = enemy != null ? enemy.At : _distance + _reach;
                float speed = _shotSpeed + (enemy != null && enemy.Status == HazardStatus.Ahead ? RiderSpeed : 0f);
                _combat[1] = new Attack
                {
                    Flight = true,
                    FromAt = fromAt,
                    ToAt = toAt,
                    FromLane = _lane,
                    ToLane = enemy != null ? enemy.Lane : _lane,
                    Duration = Math.Max(0.10f, (toAt - fromAt) / speed),
                    TargetId = enemy != null ? enemy.Id : -1
                };
            }
        }
    }

    private void AdvanceAttacks(float deltaTime)
    {
        Attack swipe = _combat[0];
        if (swipe != null)
        {
            swipe.Age += deltaTime;
            if (!swipe.Done && swipe.Age >= 0.080f)
            {
                Hazard enemy = Find(swipe.TargetId);
                bool valid = enemy != null && Attackable(enemy) && enemy.Role == 0;
                if (valid && enemy.Ahead <= MeleeFar && enemy.Ahead >= MeleeNear && Math.Abs(enemy.Lane - _lane) <= _laneHit)
                {
                    swipe.Done = true;
                    swipe.Hit = true;
                    Impact(enemy);
                }
                else if (!valid || swipe.Age >= 0.44f)
                {
                    if (enemy != null) enemy.Pending = false;
                    swipe.Done = true;
                }
            }

            if (swipe.Age >= swipe.Duration) _combat[0] = null;
        }

        Attack bolt = _combat[1];
        if (bolt == null) return;

        bolt.Age += deltaTime;
        if (bolt.Flight)
        {
            Hazard enemy = Find(bolt.TargetId);
            float travel = Math.Min(1f, bolt.Age / bolt.Duration);
            if (travel >= 1f)
            {
                bolt.Flight = false;
                bolt.Done = true;
                if (enemy != null) enemy.Pending = false;
                if (enemy != null && Attackable(enemy) && enemy.Role == 1)
                {
                    bolt.Hit = true;
                    Impact(enemy);
                }
            }
        }

        if (!bolt.Flight && bolt.Age - bolt.Duration >= 0.24f) _combat[1] = null;
    }

    private void Steer(float deltaTime, float axis, bool previous, bool nextEdge)
    {
        int intent = previous ? -1 : nextEdge ? 1 : Math.Sign(axis);
        if (intent != 0 && (previous || nextEdge || _laneWait <= 0f))
        {
            int next = Math.Max(0, Math.Min(2, _targetLane + intent));
            if (next != _targetLane)
            {
                _sounds.Add(SoundId.CartSwitch);
                _hopTime = 0.30f;
            }

            _targetLane = next;
            _laneWait = 0.31f;
        }

        _lane = MoveToward(_lane, _targetLane, _steering * deltaTime);
    }

    private bool Occupies(Hazard hazard, float atLane)
    {
        for (int i = 0; i < hazard.Lanes.Length; i++)
        {
            if (Math.Abs(hazard.Lanes[i] - atLane) < 0.53f) return true;
        }

        return false;
    }

    private bool HasLane(Hazard hazard, int lane)
    {
        return Array.IndexOf(hazard.Lanes, lane) >= 0;
    }

    private void JumpCue(out int pitId, out bool ready)
    {
        pitId = -1;
        ready = false;
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard hazard = _hazards[i];
            if (hazard.Type != HazardType.Pit || !hazard.Warning || hazard.Ahead < GapRadius) continue;
            if (!HasLane(hazard, _targetLane) && !Occupies(hazard, _lane)) continue;

            pitId = hazard.Id;
            float edge = hazard.Ahead - GapRadius;
            ready = _jumpTarget < 0 && edge <= _speed * 0.68f;
            return;
        }
    }

    private bool BeginJump(PlayerInput p1)
    {
        if (!p1.Action) return false;

        JumpCue(out int pit, out bool ready);
        if (pit < 0 || !ready) return false;

        _jumpTarget = pit;
        _jumpAge = 0f;
        _sounds.Add(SoundId.CartJump);
        _cues.Add(RuleCue.Act(0));
        return true;
    }

    private void AdvanceJump(float deltaTime)
    {
        if (_jumpTarget < 0) return;

        _jumpAge += deltaTime;
        Hazard pit = Find(_jumpTarget);
        float across = RuleMath.Clamp01((_distance - pit.At + GapRadius) / (2f * GapRadius));
        float landing = RuleMath.Clamp01((_distance - pit.At - GapRadius) / JumpLanding);
        float rise = _distance < pit.At - GapRadius ? Ease(RuleMath.Clamp01(_jumpAge / 0.15f)) : 1f;
        _jump = (0.70f + 0.30f * (float)Math.Sin(across * Math.PI)) * rise * (1f - Ease(landing));
        if (landing >= 1f)
        {
            _sounds.Add(SoundId.CartLand);
            _dust = 0f;
            _cues.Add(RuleCue.Shake(0.08f, 0.18f));
            _jumpTarget = -1;
            _jumpAge = 0f;
        }
    }

    private static float Ease(float t)
    {
        return t * t * (3f - 2f * t);
    }

    private void Travel(float deltaTime, float fromLane)
    {
        float previous = _distance;
        float next = previous + _speed * deltaTime;
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard hazard = _hazards[i];
            bool passing = hazard.Status == HazardStatus.Passing;
            if (Resolved(hazard) && !passing) continue;

            if (hazard.Type == HazardType.Pit)
            {
                float near = hazard.At - GapRadius;
                float far = hazard.At + GapRadius;
                if (next < near) continue;

                bool jumped = _jumpTarget == hazard.Id;
                if (previous < far && Occupies(hazard, _lane) && !jumped)
                {
                    hazard.Status = HazardStatus.Hit;
                    Collide(null, _lane);
                    Damage();
                }
                else if (next >= far)
                {
                    hazard.Status = HazardStatus.Passed;
                    Boost();
                }

                if (jumped && hazard.Lanes.Length == AllLanes.Length) _trialJump = true;
                continue;
            }

            if (hazard.Mandatory && next >= hazard.At - CartContact)
            {
                next = Math.Max(previous, hazard.At - CartContact);
                if (hazard.Status != HazardStatus.Engaged)
                {
                    hazard.Status = HazardStatus.Engaged;
                    Collide(null, hazard.Lane);
                    Damage();
                }

                _speed = Math.Min(_speed, Minimum * 0.55f);
                break;
            }

            float contact = hazard.Cart ? CartContact : 0f;
            if (next < hazard.At - contact) continue;

            float lane = _lane;
            float past = next - hazard.At - contact;
            if (passing && past > 0f)
            {
                float overlapTime = deltaTime - past / (_speed + RiderSpeed);
                if (overlapTime <= 0f) continue;

                lane = MoveToward(fromLane, lane, _steering * overlapTime);
            }

            if (!Occupies(hazard, lane))
            {
                hazard.Status = hazard.Cart ? HazardStatus.Passing : HazardStatus.Passed;
                if (!hazard.Cart) Boost();
            }
            else
            {
                hazard.Status = HazardStatus.Broken;
                Collide(HazardModel(hazard), lane);
                Damage();
            }
        }

        _distance = next;
    }

    // 결계 구역: 성공이면 1회, 실패면 같은 코스를 처음부터
    private bool ResetTrial(bool success)
    {
        if (success) Complete++;
        if (Complete >= Needed) return true;

        _distance = 0f;
        _length = _baseLength;
        _speed = _cruise;
        _hp = _maxHp;
        _jump = 0f;
        _jumpAge = 0f;
        _jumpTarget = -1;
        _trialJump = false;
        _boost = 0f;
        _combat[0] = _combat[1] = null;
        _reset = success ? 0.52f : 0.76f;
        _hazards = Route(Complete);
        _phase = Phase.Rails;
        _phaseTime = 0f;
        UpdateHazards();
        return false;
    }

    // 제동 구간은 입력 없이 자동으로 감속하고, 정차선에 닿으면 바로 성공
    private void Braking()
    {
        if (_distance < _length) return;

        _distance = _length;
        _speed = 0f;
        Finish(true, "stopped");
    }

    private float MeleeFar => _melee + MeleeShift;

    private bool Cockpit => _crossfire != null && _phase == Phase.Climax;

    // 결계 구역에서 목표를 채우면 true
    private bool Driving(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        bool cockpit = Cockpit;
        bool jumping = !cockpit && BeginJump(p1);
        // 결전 구간도 W/S로 속도를 바꾼다(높이 조준이 없어서). E/Q도 그대로 쓴다.
        int accelerate = cockpit && p1.Y == 0f ? Math.Sign(p1.Aux) : Math.Sign(p1.Y);
        bool braking = !_trial && _phase == Phase.Braking;
        if (braking) accelerate = 0;
        float bonus = braking ? 0f : _boost;
        // 자동 제동: 남은 거리에 비례해 목표 속도를 낮춰 정차선에서 멈춘다
        float target = braking ? RuleMath.Clamp((_length - _distance) * 1.1f, 2f, _cruise)
            : accelerate < 0 ? Minimum : (accelerate > 0 ? _max : _cruise) + bonus;
        bool rolling = !_trial && _phase == Phase.Rails && _phaseTime <= 1.08f;
        float motor = rolling ? _cruise * Ease(_phaseTime / 1.08f) : target;
        float rate = rolling ? 9.5f : braking || accelerate != 0 || bonus > 0f && _speed < target ? _acceleration : 1.95f;
        _speed = MoveToward(_speed, Math.Min(target, motor), deltaTime * rate);

        if (_hopTime > 0f)
        {
            _hopTime -= deltaTime;
            if (_hopTime <= 0f) _sounds.Add(SoundId.CartLand);
        }

        float fromLane = _lane;
        bool leftEdge = p2.X < -0.5f && _lastP2X >= -0.5f;
        bool rightEdge = p2.X > 0.5f && _lastP2X <= 0.5f;
        if (cockpit) Steer(deltaTime, p2.Aux, p2.AuxMinus, p2.AuxPlus);
        else Steer(deltaTime, p2.X, leftEdge, rightEdge);

        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard hazard = _hazards[i];
            if (!hazard.Cart || hazard.Status != HazardStatus.Ahead && hazard.Status != HazardStatus.Passing) continue;
            if (hazard.At - _distance > ExteriorFar + _speed * deltaTime) continue;

            hazard.At -= RiderSpeed * deltaTime;
        }

        UpdateHazards();
        if (!cockpit)
        {
            AdvanceAttacks(deltaTime);
            BeginAttack(p1, p2, jumping);
        }

        Travel(deltaTime, fromLane);
        AdvanceJump(deltaTime);
        if (cockpit) StepCrossfire(deltaTime, p1, p2);

        if (_trial)
        {
            if (_hp <= 0) return ResetTrial(false);
            if (_distance >= _length) return ResetTrial(_trialJump);
        }
        else
        {
            if (_hp <= 0)
            {
                Finish(false, "crash");
                return false;
            }

            if (_phase == Phase.Rails && _distance >= RailsLength) SetPhase(Phase.Ambush);
            if (_phase == Phase.Ambush && _distance >= AmbushLength)
            {
                _combat[0] = _combat[1] = null;
                SetPhase(Phase.Climax);
                _crossfire.Step(0f, _distance, _speed, default, default);
            }

            if (_phase == Phase.Climax && _distance >= ClimaxLength) SetPhase(Phase.Braking);
            if (_phase == Phase.Braking) Braking();
            if (_hp <= 0 && _phase != Phase.Resolving) Finish(false, "crash");
        }

        UpdateHazards();
        return false;
    }

    private void StepCrossfire(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        float allowed = _crossfire.Limit(_distance);
        if (allowed < _distance)
        {
            _distance = allowed;
            _speed = Math.Min(_speed, Minimum * 0.54f);
        }

        _crossfire.Step(deltaTime, _distance, _speed, p1, p2);
        _sounds.AddRange(_crossfire.Sounds);
        _crossfire.Sounds.Clear();
        for (; _crossfire.Breaks > 0; _crossfire.Breaks--) Boost();
        for (; _crossfire.Hits > 0; _crossfire.Hits--)
        {
            _shake = ShakeTime;
            Damage();
        }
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
                _cues.Add(RuleCue.Banner("습격!", BannerTone.Bad, 1.1f));
                _cues.Add(RuleCue.Tint(0.42f, 0.08f, 0.1f, 0.4f));
                break;
            case Phase.Climax:
                _sounds.Add(SoundId.CartClimax);
                _cues.Add(RuleCue.Banner("결전! 해골 수문장", BannerTone.Witch, 1.3f));
                _cues.Add(RuleCue.Tint(0.34f, 0.1f, 0.48f, 0.5f));
                _cues.Add(RuleCue.Shake(0.1f, 0.3f));
                break;
            case Phase.Braking:
                _sounds.Add(SoundId.CartBrake);
                _cues.Add(RuleCue.Tint(0.3f, 0.2f, 0.08f, 0.3f));
                break;
        }
    }

    // 틈이 경고 거리에 들어오면 한 번 "점프!"
    private void CallPits()
    {
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard hazard = _hazards[i];
            if (hazard.Type != HazardType.Pit || !hazard.Warning || Resolved(hazard) || !_pitCalled.Add(hazard.Id)) continue;

            _cues.Add(RuleCue.Banner("점프! 1P SPACE", BannerTone.Bad, 0.9f));
        }
    }

    public void DrainCues(List<RuleCue> cues)
    {
        cues.AddRange(_cues);
        _cues.Clear();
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
        // 결전에서 1P는 조준선 쪽으로 광차 안에서 몸을 옮긴다.
        float lean = index == 0 && Cockpit ? RuleMath.Clamp((_crossfire.Aim[0].X - 0.5f) * 1.2f, -0.5f, 0.5f) : 0f;
        return new WorldPosition(LaneX(_lane) + Shake + SeatX(index) + lean, Lift + CartFloor, CartZ + SeatZ + lunge);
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

        if (Cockpit)
        {
            AimMarkers(markers);
            return;
        }

        Hazard[] wanted = Targets();
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard hazard = _hazards[i];
            if (Resolved(hazard) || hazard.Ahead > WarningRange || hazard.Ahead < -0.65f) continue;

            float z = CartZ + hazard.Ahead * AheadScale;
            bool active = wanted[0] == hazard || wanted[1] == hazard;
            for (int j = 0; j < hazard.Lanes.Length; j++)
            {
                markers.Add(new RuleMarker
                {
                    Position = new WorldPosition(LaneX(hazard.Lanes[j]), 0f, z),
                    Radius = hazard.Type == HazardType.Pit ? 0.7f : 0.45f,
                    Player = hazard.Role,
                    Active = active
                });
            }
        }

    }

    // 빠를 때(순항 속도보다 빠르면) 선로 양옆으로 흐르는 속도선
    private void SpeedVisuals(List<RuleVisual> visuals)
    {
        float over = _speed - _cruise - 0.6f;
        if (over <= 0f || Cockpit) return;

        int count = Math.Min(8, 3 + (int)(over * 2f));
        float travelled = _distance * AheadScale * 1.7f;
        for (int k = 0; k < count; k++)
        {
            float z = 4.4f - ((travelled + k * 1.37f) % 8.6f);
            float side = k % 2 == 0 ? -1f : 1f;
            float x = side * (2.35f + (k * 0.37f) % 0.6f);
            Add(visuals, "fx_streak", x, 0.35f + (k % 3) * 0.3f, z, 1f + over * 0.15f);
        }
    }

    // 광차 주변 효과: 착지 흙먼지, 제동 불꽃, 도착선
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

        if (_phase == Phase.Braking && !_trial)
        {
            // 바퀴 뒤로 튀는 불꽃(속도에 비례)
            int sparks = Math.Min(8, (int)(_speed * 1.2f));
            for (int k = 0; k < sparks; k++)
            {
                float phase = (_clock * 3.1f + k * 0.37f) % 1f;
                float side = k % 2 == 0 ? -1f : 1f;
                Add(visuals, "forge_spark", x + side * (WheelX * ModelScale + 0.05f + phase * 0.3f), 0.1f + phase * 0.5f - phase * phase * 0.6f,
                    CartZ - WheelZ * ModelScale - phase * 0.9f, 1.2f - phase);
            }

            float ahead = _length - _distance;
            if (ahead < WarningRange) Add(visuals, "fx_finish", 0f, 0.03f, AheadZ(ahead), 1f);
        }
    }

    // 선로 양옆 장식. 선로와 같은 속도로 흐르고, 판정과는 상관없다.
    // 칸마다 양쪽에 갱목(팔이 선로 쪽), 칸 사이에는 왼쪽 나무상자와 오른쪽 자수정
    private void Decor(List<RuleVisual> visuals)
    {
        float travelled = _distance * AheadScale;
        float offset = -travelled % DecorSpacing;
        if (offset < 0f) offset += DecorSpacing;
        int first = (int)Math.Floor(travelled / DecorSpacing);
        for (int k = 0; ; k++)
        {
            float z = -4.2f + offset + k * DecorSpacing;
            if (z > 6f) break;
            Add(visuals, "mine_timber", -DecorX, 0f, z, 0.36f, -90f);
            Add(visuals, "mine_timber", DecorX, 0f, z, 0.36f, 90f);
            float mid = z + DecorSpacing * 0.5f;
            int n = first + k;
            Add(visuals, "woodbox", -DecorX + 0.25f, 0f, mid, 0.3f, n * 23 % 40 - 20);
            Add(visuals, n % 2 == 0 ? "amethyst_002" : "amethyst_003", DecorX - 0.1f, 0f, mid, 0.42f, n * 71 % 360);
        }
    }

    private enum IdleKind
    {
        Goblin,
        Ghost,
        Skeleton
    }

    // 1인칭 표적은 움직이므로 위치 대신 객체마다 고정된 값으로 박자를 어긋나게 한다.
    private static float IdleSeed(CartCrossfire.Target target)
    {
        return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(target) % 97;
    }

    // 적 대기 동작(idle). 모델은 그대로 두고 위치·회전·크기를 시간에 따라 흔든다. seed로 적마다 박자를 어긋나게 한다.
    // 고블린: 통통 뛰며 좌우로 고개(몸)를 돌린다. 유령: 위아래로 떠다니며 천천히 흔들리고 숨 쉬듯 커졌다 작아진다.
    // 해골: 덜그럭거리며 앞뒤로 까딱인다. 방패는 해골과 같이 움직인다.
    private void AddIdle(List<RuleVisual> visuals, string model, float x, float y, float z, IdleKind kind, float seed, bool shield = false, float shieldY = 0.7f, float grow = 1f)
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

        float size = kind == IdleKind.Skeleton ? GateScale : 1f;
        Add(visuals, model, x, y + lift, z, ModelScale * scale * grow * size, 180f + yaw, pitch);
        if (shield) Add(visuals, "runaway_monster_shield", x, (shieldY * size + lift) * grow, z - 0.25f * size, ModelScale * grow * size, 180f + yaw, pitch);
    }

    // 1인칭 화면 좌우(x)와 앞 거리를 규칙 좌표로. 높이는 고정값(판정에 높이가 없다)
    private static WorldPosition AimWorld(float x, float ahead, float height)
    {
        return new WorldPosition((x - 0.5f) * AimWidth, height, AimZ(ahead));
    }

    private static float AimZ(float ahead)
    {
        return CartZ + AimNear + Math.Max(0f, ahead) * AimDistance;
    }

    private void AimMarkers(List<RuleMarker> markers)
    {
        // 표적 바로 아래 바닥. 판정 범위는 히트박스(GetHitboxes)로 그린다.
        List<CartCrossfire.Target> targets = _crossfire.Targets;
        for (int i = 0; i < targets.Count; i++)
        {
            CartCrossfire.Target target = targets[i];
            if (!target.IsActive) continue;

            WorldPosition point = AimWorld(target.WeakX, target.Ahead, 0f);
            markers.Add(new RuleMarker
            {
                Position = new WorldPosition(point.X, 0f, point.Z),
                Radius = target.Shielded ? 0.45f : 0.35f,
                Player = target.Role,
                Active = target.Armed
            });
        }
    }

    // ---- 3D 오브젝트 ----

    // 광차가 뜬 높이: 도약 + 선로 전환 홉
    private float Lift
    {
        get
        {
            float hop = _hopTime > 0f ? (float)Math.Sin(Math.PI * (1f - _hopTime / HopDuration)) * HopHeight : 0f;
            return _jump * JumpHeight + hop;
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

    public void GetVisuals(List<RuleVisual> visuals)
    {
        // 선로: 광차가 달린 거리만큼 뒤로 흐른다.
        float offset = (-_distance * AheadScale) % RailLength;
        if (offset < 0f) offset += RailLength;
        for (int lane = 0; lane < 3; lane++)
        {
            for (float z = -4.2f + offset; z < 4.4f; z += RailLength) Add(visuals, "runaway_rail", LaneX(lane), 0.03f, z);
        }

        Decor(visuals);
        SpeedVisuals(visuals);

        // 광차와 바퀴. 탄 두 사람은 유닛(GetActor)이 같은 높이로 따라온다.
        float x = LaneX(_lane) + Shake;
        float lift = Lift;
        // 그림자: 높이 뜰수록 작아진다(도약이 높이로 보이게)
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

        if (Cockpit)
        {
            AimVisuals(visuals);
            return;
        }

        // 위험물
        for (int i = 0; i < _hazards.Count; i++)
        {
            Hazard hazard = _hazards[i];
            if (Resolved(hazard) || hazard.Ahead > WarningRange + 2f || hazard.Ahead < -0.65f) continue;

            float z = AheadZ(hazard.Ahead);
            // 멀리서 나타날 때 작게 시작해 커진다.
            float grow = Ease(RuleMath.Clamp01((WarningRange + 2f - hazard.Ahead) / 3f));
            switch (hazard.Type)
            {
                case HazardType.Rock:
                    for (int j = 0; j < hazard.Lanes.Length; j++) Add(visuals, BoulderModels[(hazard.Id + j) % BoulderModels.Length], LaneX(hazard.Lanes[j]), 0f, z, ModelScale * Math.Max(0.05f, grow), (hazard.Id * 67 + j * 113) % 360);
                    break;
                case HazardType.Pit:
                    // 끊긴 선로 아래 검은 낭떠러지(선로 한 칸 폭, 틈 길이). 경고 중에는 앞 선로에 깜빡이는 빨간 화살
                    for (int j = 0; j < hazard.Lanes.Length; j++)
                    {
                        float lx = LaneX(hazard.Lanes[j]);
                        Add(visuals, "runaway_chasm", lx, 0f, z, 1f);
                        if (!hazard.Warning) continue;

                        float blink = 0.85f + 0.25f * (float)Math.Abs(Math.Sin(_clock * 8f));
                        for (int k = 1; k <= 3; k++) Add(visuals, "runaway_warn", lx, 0.27f, AheadZ(hazard.Ahead - GapRadius - k * 1.6f), blink);
                    }
                    break;
                case HazardType.Monster:
                    AddIdle(visuals, "runaway_monster", LaneX(hazard.Lane), 0f, z, IdleKind.Goblin, hazard.Id, false, 0.7f, grow);
                    break;
                case HazardType.Ward:
                    AddIdle(visuals, "runaway_ward", LaneX(hazard.Lane), 0f, z, IdleKind.Ghost, hazard.Id, false, 0.7f, grow);
                    break;
                default:
                    AddIdle(visuals, "runaway_skeleton", LaneX(hazard.Lane), 0f, z, IdleKind.Skeleton, hazard.Id, hazard.Shielded, 0.7f, grow);
                    break;
            }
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
                Add(visuals, crash.Model, cx + crash.Side * t * 2.2f, (float)Math.Sin(Math.PI * t) * 1.6f, cz + t * 1.4f, ModelSize(crash.Model) * (1f - 0.4f * t), 180f + crash.Side * t * 200f, -t * 420f);
            }

            if (crash.Age < BurstTime) Add(visuals, "weak_point", cx, 0.6f, cz - 0.2f, 0.4f + crash.Age / BurstTime * 1.2f, 180f);
        }

        // 1P 베기: 대상(없으면 사거리 앞) 쪽으로 칼날 궤적
        Attack swipe = _combat[0];
        if (swipe != null && swipe.Age < SlashTime)
        {
            Hazard enemy = Find(swipe.TargetId);
            WorldPosition target = enemy != null
                ? new WorldPosition(LaneX(enemy.Lane), 0.9f, AheadZ(enemy.Ahead))
                : new WorldPosition(LaneX(_lane) + SeatX(0), 0.9f, AheadZ((MeleeNear + MeleeFar) * 0.5f));
            AddSlash(visuals, Chest(0), target, swipe.Age / SlashTime);
        }

        // 2P 마법탄
        Attack bolt = _combat[1];
        if (bolt != null && bolt.Flight)
        {
            float t = Math.Min(1f, bolt.Age / Math.Max(0.01f, bolt.Duration));
            float at = bolt.FromAt + (bolt.ToAt - bolt.FromAt) * t;
            float lane = bolt.FromLane + (bolt.ToLane - bolt.FromLane) * t;
            Add(visuals, "wand_bolt", LaneX(lane), lift + 0.8f, AheadZ(at - _distance), 0.7f);
        }

        // 부서짐 효과
        for (int i = 0; i < _bursts.Count; i++)
        {
            Burst burst = _bursts[i];
            float grow = 0.3f + burst.Age / BurstTime * 0.9f;
            Add(visuals, "weak_point", LaneX(burst.Lane), 0.7f, AheadZ(burst.At - _distance), grow, 180f);
        }

        // 처치된 적: 옆으로 튕겨 오르며 돌고 작아진다.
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

    // 표적 모델의 바닥 높이. 고블린·해골은 바닥, 유령은 조금 떠 있고, 화살은 허리 높이로 날아온다.
    private static float ModelBase(CartCrossfire.TargetType type)
    {
        return type == CartCrossfire.TargetType.Ghost ? 0.3f : type == CartCrossfire.TargetType.Bolt ? 0.8f : 0f;
    }

    // 1인칭 구간: 표적은 실제 거리만큼 앞, 화면 좌우만큼 옆에 선다. 마법탄은 광차에서 표적 거리까지 날아간다.
    private void AimVisuals(List<RuleVisual> visuals)
    {
        List<CartCrossfire.Target> targets = _crossfire.Targets;
        for (int i = 0; i < targets.Count; i++)
        {
            CartCrossfire.Target target = targets[i];
            if (!target.IsActive) continue;

            WorldPosition weak = AimWorld(target.WeakX, target.Ahead, 0f);
            float y = ModelBase(target.Type);
            switch (target.Type)
            {
                case CartCrossfire.TargetType.Goblin:
                    AddIdle(visuals, "runaway_monster", weak.X, y, weak.Z, IdleKind.Goblin, IdleSeed(target));
                    break;
                case CartCrossfire.TargetType.Ghost:
                    AddIdle(visuals, "runaway_ward", weak.X, y, weak.Z, IdleKind.Ghost, IdleSeed(target));
                    break;
                case CartCrossfire.TargetType.Bolt:
                    Add(visuals, "spectral_bolt", weak.X, y, weak.Z, 0.8f, 180f);
                    break;
                default:
                    AddIdle(visuals, "runaway_skeleton", weak.X, y, weak.Z, IdleKind.Skeleton, IdleSeed(target), target.Shielded, 0.7f);
                    break;
            }
        }

        // 1P 베기: 사거리 쪽 앞을 크게 휘두른다.
        IReadOnlyList<CartCrossfire.Strike> strikes = _crossfire.Strikes;
        for (int i = 0; i < strikes.Count; i++)
        {
            CartCrossfire.Strike strike = strikes[i];
            if (strike.Age >= SlashTime) continue;

            AddSlash(visuals, Chest(0), AimWorld(strike.X, _crossfire.SlashRange * 0.7f, 0.9f), strike.Age / SlashTime);
        }

        // 2P 마법탄: 출발점(화면 0.68, 0.89, 광차 앞)에서 조준점까지. 깊이는 표적 거리(없으면 사거리)
        IReadOnlyList<CartCrossfire.Shot> shots = _crossfire.Shots;
        for (int i = 0; i < shots.Count; i++)
        {
            CartCrossfire.Shot shot = shots[i];
            if (shot.Resolved) continue;

            float t = Math.Min(1f, shot.Age / Math.Max(0.01f, shot.Duration));
            float depth = shot.Target != null ? shot.Target.Ahead : _crossfire.WandRange;
            WorldPosition from = AimWorld(CartCrossfire.ShotFromX, 0f, 0.8f);
            WorldPosition to = AimWorld(shot.ToX, depth, 0.8f);
            float x = from.X + (to.X - from.X) * t;
            float y = from.Y + (to.Y - from.Y) * t;
            float z = from.Z + (to.Z - from.Z) * t;
            float yaw = (float)(Math.Atan2(to.X - from.X, to.Z - from.Z) * 57.2958);
            Add(visuals, "wand_bolt", x, y, z, 0.7f, yaw);
        }

        for (int i = 0; i < _crossfire.Crashes.Count; i++)
        {
            CartCrossfire.Crash crash = _crossfire.Crashes[i];
            float t = crash.Age / CartCrossfire.CrashTime;
            WorldPosition point = AimWorld(crash.X, crash.Ahead, 0.7f);
            float side = crash.X < 0.5f ? -1f : 1f;
            if (crash.Fling) Add(visuals, AimModel(crash.Type), point.X + side * t * 2.2f, ModelBase(crash.Type) + (float)Math.Sin(Math.PI * t) * 1.6f, point.Z + t * 1.2f, ModelScale * (1f - 0.4f * t), 180f + side * t * 200f, -t * 420f);
            if (crash.Age < CartCrossfire.BurstTime) Add(visuals, "weak_point", point.X, point.Y, point.Z, 0.4f + crash.Age / CartCrossfire.BurstTime * 1.2f, 180f);
        }

        for (int i = 0; i < _crossfire.Bursts.Count; i++)
        {
            CartCrossfire.Burst burst = _crossfire.Bursts[i];
            float grow = 0.3f + burst.Age / CartCrossfire.BurstTime * 0.9f;
            WorldPosition point = AimWorld(burst.X, burst.Ahead, 0.7f);
            Add(visuals, "weak_point", point.X, point.Y, point.Z, grow, 180f);
        }
    }

    // ---- 충돌 ----

    // 광차가 부딪혔다. 광차가 흔들리고, model이 있으면 그 오브젝트가 튕겨 나간다.
    private void Collide(string model, float lane)
    {
        _shake = ShakeTime;
        float side = lane < 1f ? -1f : lane > 1f ? 1f : (_random.NextDouble() < 0.5 ? -1f : 1f);
        _crashes.Add(new Crash { Model = model, Lane = lane, Side = side });
    }

    // 흔들림: 좌우로 빠르게 떨다가 잦아든다.
    private float Shake => _shake > 0f ? (float)Math.Sin(_shake * 70f) * 0.12f * (_shake / ShakeTime) : 0f;

    // 모델별 기본 크기(해골 수문장만 크다)
    private static float ModelSize(string model)
    {
        return model == "runaway_skeleton" ? ModelScale * GateScale : ModelScale;
    }

    private static string HazardModel(Hazard hazard)
    {
        switch (hazard.Type)
        {
            case HazardType.Rock: return "runaway_boulder";
            case HazardType.Monster: return "runaway_monster";
            case HazardType.Ward: return "runaway_ward";
            case HazardType.Skeleton: return "runaway_skeleton";
            default: return null;
        }
    }

    private static string AimModel(CartCrossfire.TargetType type)
    {
        switch (type)
        {
            case CartCrossfire.TargetType.Goblin: return "runaway_monster";
            case CartCrossfire.TargetType.Ghost: return "runaway_ward";
            case CartCrossfire.TargetType.Bolt: return "spectral_bolt";
            default: return "runaway_skeleton";
        }
    }

    // ---- 공격 대상 화살표 ----

    private const float ArrowHeight = 0.9f;

    // 1P·2P가 지금 공격할 수 있는 대상까지 화살표. 일반 주행은 선로에 맞춰 무장된 대상, 1인칭은 조준선에 걸린 대상
    public void GetArrows(List<RuleArrow> arrows)
    {
        if (_phase == Phase.Boarding || _phase == Phase.Resolving || _phase == Phase.Won || _phase == Phase.Lost) return;

        if (Cockpit)
        {
            for (int i = 0; i < 2; i++)
            {
                CartCrossfire.Reticle reticle = _crossfire.Aim[i];
                CartCrossfire.Target target = reticle.Target;
                if (target == null) continue;

                WorldPosition point = AimWorld(target.WeakX, target.Ahead, ArrowHeight);
                arrows.Add(new RuleArrow { From = Chest(i), To = point, Player = i, Ready = reticle.Ready });
            }

            return;
        }

        Hazard[] wanted = Targets();
        for (int i = 0; i < 2; i++)
        {
            Hazard hazard = wanted[i];
            if (hazard == null) continue;

            WorldPosition to = new WorldPosition(LaneX(hazard.Lane), ArrowHeight, AheadZ(hazard.Ahead));
            arrows.Add(new RuleArrow { From = Chest(i), To = to, Player = i, Ready = true });
        }
    }

    private WorldPosition Chest(int player)
    {
        WorldPosition feet = GetActor(player);
        return new WorldPosition(feet.X, feet.Y + 0.9f, feet.Z + 0.3f);
    }

    // ---- 1P 베기 연출 ----

    // 칼날 궤적(GameRunHelper의 내장 모델 "@slash": 반지름 1, 앞(+z)을 중심으로 좌우 25도인 호).
    // from에서 target 방향으로, 반지름은 target까지 거리. progress 0 → 1 동안 한쪽에서 반대쪽으로 휘두른다.
    private static void AddSlash(List<RuleVisual> visuals, WorldPosition from, WorldPosition target, float progress)
    {
        float dx = target.X - from.X;
        float dz = target.Z - from.Z;
        float distance = (float)Math.Sqrt(dx * dx + dz * dz);
        float radius = Math.Max(0.8f, Math.Min(3.2f, distance));
        float yaw = (float)(Math.Atan2(dx, dz) * 57.2958) + SlashSweep * (2f * progress - 1f);
        visuals.Add(new RuleVisual { Model = "@slash", Position = new WorldPosition(from.X, target.Y, from.Z), Scale = radius, Yaw = yaw });
    }

    // 1P가 베는 동안 앞으로 살짝 내딛는 거리
    private float Lunge()
    {
        float age = -1f;
        if (Cockpit)
        {
            IReadOnlyList<CartCrossfire.Strike> strikes = _crossfire.Strikes;
            for (int i = 0; i < strikes.Count; i++)
            {
                if (age < 0f || strikes[i].Age < age) age = strikes[i].Age;
            }
        }
        else if (_combat[0] != null)
        {
            age = _combat[0].Age;
        }

        if (age < 0f || age >= LungeTime) return 0f;

        return (float)Math.Sin(Math.PI * age / LungeTime) * LungeDistance;
    }

    // ---- 공격 판정 범위(히트박스) ----

    private const float HitboxShowTime = 0.35f;
    // 판정에 높이가 없으므로 히트박스는 바닥에 납작한 사각형으로 그린다.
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

    // 판정에 쓰는 실제 범위(바닥 평면: 좌우 × 앞 거리).
    // 일반 주행: 공격하는 순간 보인다. 1P 베기는 지금 선로 ±_laneHit, 앞 MeleeNear ~ MeleeFar. 2P 마법은 쏜 선로 ± 허용폭, 앞 _reach까지(겨눈 대상에 날아간다)
    // 1인칭: 늘 보인다. 1P는 조준선 ± 베기 폭 × 앞 SlashRange, 2P는 조준점 ± 급소 너비 × 앞 WandRange
    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
        if (_phase == Phase.Boarding || _phase == Phase.Resolving || _phase == Phase.Won || _phase == Phase.Lost) return;

        if (Cockpit)
        {
            bool striking = false;
            IReadOnlyList<CartCrossfire.Strike> strikes = _crossfire.Strikes;
            for (int i = 0; i < strikes.Count; i++) striking |= strikes[i].Age < HitboxShowTime;
            float sx = (_crossfire.Aim[0].X - 0.5f) * AimWidth;
            float sr = _crossfire.SlashHalfWidth * AimWidth;
            hitboxes.Add(Rect(sx - sr, sx + sr, AimZ(0f), AimZ(_crossfire.SlashRange), 0, _crossfire.Aim[0].Ready || striking));

            CartCrossfire.Reticle wand = _crossfire.Aim[1];
            float wx = (wand.X - 0.5f) * AimWidth;
            float rx = CartCrossfire.TypicalRadiusX * _crossfire.Spread * AimWidth;
            hitboxes.Add(Rect(wx - rx, wx + rx, AimZ(0f), AimZ(_crossfire.WandRange), 1, wand.Ready));
            return;
        }

        Attack swipe = _combat[0];
        if (swipe != null && swipe.Age < HitboxShowTime)
        {
            float x = LaneX(_lane) + Shake;
            float half = _laneHit * LaneSpacing;
            hitboxes.Add(Rect(x - half, x + half, AheadZ(MeleeNear), AheadZ(MeleeFar), 0, swipe.Hit));
        }

        Attack bolt = _combat[1];
        if (bolt != null && bolt.Age < bolt.Duration + 0.24f)
        {
            float tolerance = _wand == "torch" ? 0.76f : 0.44f;
            float x = LaneX(bolt.FromLane);
            float half = tolerance * LaneSpacing;
            hitboxes.Add(Rect(x - half, x + half, AheadZ(0f), AheadZ(_reach), 1, bolt.Hit));
        }
    }
}
