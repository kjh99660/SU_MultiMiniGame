using System;
using System.Collections.Generic;

// 미친 폭주 광차 규칙. 프로토타입 HTML의 HellRunawayCart(makeSimulation)를 옮겼다.
// 두 사람이 같은 광차를 탄다. 1P W/S 속도, SPACE 도약(틈 앞)과 베기(고블린, 해골 방패). 2P ←→ 선로 전환, ENTER 마법(유령, 해골)
// 방: 광차에 올라탄 뒤 선로 → 습격 → 절정(1인칭 조준, CartCrossfire) → 제동 구간을 지나 정차선에서 S를 유지해 멈추면 성공. 체력 4, 116초
// 절정 구간 조작: 1P W/S 조준 높이, E/Q 속도, SPACE 베기. 2P 방향키 조준, I/K 선로 전환, ENTER 사격
// 결계 구역(trial): 짧은 코스를 2번 통과. 전 선로 틈을 도약으로 넘어야 1회로 친다. 체력 3, 체력이 다 되면 코스를 다시 시작. 1인칭 조준 없음
// 위치: 광차는 맵의 CartZ에 머물고, 앞쪽 위험물을 남은 거리만큼 앞(+z)에 자리 표시로 그린다.
public sealed class CartRule : IMinigameRule
{
    private const float GapRadius = 2.07f;
    private const float JumpLanding = 0.55f;
    private const float RiderSpeed = 2.55f;
    private const float CartContact = 1.35f;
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
    private const float FinishLength = CartCrossfire.Finish;

    // 화면 배치(임시값)
    private const float LaneSpacing = 1.5f;
    private const float CartZ = -2.4f;
    private const float AheadScale = 0.2f;
    // 1인칭 조준 화면을 광차 앞 바닥에 펼쳐 그린다. 화면 x 0~1 → 폭, 화면 y 0(위)~1(아래) → 먼 쪽~가까운 쪽
    private const float AimWidth = 6f;
    private const float AimNear = 1.2f;
    private const float AimDepth = 4.5f;

    private static readonly float[,] Tunes =
    {
        // cruise, max, acceleration, steering, reach, melee
        { 6.35f, 10.3f, 4.7f, 3.7f, 19f, 6.35f },
        { 5.90f, 9.65f, 4.3f, 3.5f, 20f, 6.10f },
        { 6.77f, 10.8f, 5.15f, 4.3f, 19.5f, 6.80f }
    };

    private static readonly string[] TrialNames = { "광차 제동과 도약", "유령 선로", "해골 수문장" };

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
    }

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

    private int _brakeLane;
    private float _brakeHold;
    private bool _brakeHit;
    private const float BrakeRequired = 0.65f;
    private const float BrakeSpeed = 4.10f;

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
        _brakeLane = _trial ? 1 : _random.Next(3);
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
    public float Duration => _trial ? 84f : 116f;
    public int Complete { get; private set; }
    public int Needed { get; private set; }
    public int ActorCount => 2;

    public string Hint
    {
        get
        {
            string hp = " (체력 " + _hp + "/" + _maxHp + (_trial ? " · " + Complete + "/" + Needed : "") + ")";
            switch (_phase)
            {
                case Phase.Boarding: return "두 사람 모두 광차에 타요 (이동해서 자리로)" + hp;
                case Phase.Braking: return "1P S 유지로 정차 · 2P 정차선 선로로" + hp;
                case Phase.Resolving: return (_result ? "정차 성공" : _reason == "timeout" ? "시간 초과" : "광차 파손") + hp;
            }

            if (Cockpit)
            {
                string aim1 = _crossfire.Aim[0].Ready ? "1P 지금 SPACE 베기!" : "1P W/S 조준 · E/Q 속도";
                string aim2 = _crossfire.Aim[1].Ready ? "2P 지금 ENTER 사격!" : "2P 방향키 조준 · I/K 선로";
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
            bool valid = Attackable(hazard) && hazard.Ahead >= -0.12f;
            float closing = _speed + (hazard.Status == HazardStatus.Ahead ? RiderSpeed : 0f);
            hazard.Armed = valid && !hazard.Pending && hazard.Ahead <= (hazard.Role == 0 ? _melee + closing * 0.18f : _reach);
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
        if (_boost > 0f)
        {
            _speed = Math.Max(0f, _speed - _boost);
            _boost = 0f;
        }
    }

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        if (_trial && Complete >= Needed) return MinigameResult.Success;
        if (_phase == Phase.Won) return MinigameResult.Success;
        if (_phase == Phase.Lost) return MinigameResult.Failure;

        SyncTrialRoute();
        _phaseTime += deltaTime;
        _boost = Math.Max(0f, _boost - deltaTime * BoostDecay);
        _laneWait = Math.Max(0f, _laneWait - deltaTime);
        for (int i = 0; i < 2; i++) _cooldown[i] = Math.Max(0f, _cooldown[i] - deltaTime);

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

        if (_boarded[0] && _boarded[1])
        {
            _phase = Phase.Rails;
            _phaseTime = 0f;
        }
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
            return;
        }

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
                if (valid && enemy.Ahead <= _melee && enemy.Ahead >= -0.12f && Math.Abs(enemy.Lane - _lane) <= _laneHit)
                {
                    swipe.Done = true;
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
                if (enemy != null && Attackable(enemy) && enemy.Role == 1) Impact(enemy);
            }
        }

        if (!bolt.Flight && bolt.Age - bolt.Duration >= 0.24f) _combat[1] = null;
    }

    private void Steer(float deltaTime, float axis, bool previous, bool nextEdge)
    {
        int intent = previous ? -1 : nextEdge ? 1 : Math.Sign(axis);
        if (intent != 0 && (previous || nextEdge || _laneWait <= 0f))
        {
            _targetLane = Math.Max(0, Math.Min(2, _targetLane + intent));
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

    private void Braking(float deltaTime, int accelerate)
    {
        bool close = _length - _distance <= 18f;
        bool aligned = Math.Abs(_lane - _brakeLane) < 0.42f;
        _brakeHold = close && aligned && accelerate < 0 && _speed <= BrakeSpeed ? Math.Min(BrakeRequired, _brakeHold + deltaTime) : 0f;
        if (_distance < _length) return;

        _distance = _length;
        if (_brakeHold >= BrakeRequired)
        {
            Finish(true, "stopped");
        }
        else if (!_brakeHit)
        {
            _brakeHit = true;
            Damage();
        }

        _speed = Math.Min(_speed, Minimum * 0.43f);
    }

    private bool Cockpit => _crossfire != null && _phase == Phase.Climax;

    // 결계 구역에서 목표를 채우면 true
    private bool Driving(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        bool cockpit = Cockpit;
        bool jumping = !cockpit && BeginJump(p1);
        int accelerate = cockpit ? Math.Sign(p1.Aux) : Math.Sign(p1.Y);
        bool settling = _phase == Phase.Braking && _brakeHold >= BrakeRequired;
        float brakeSpeed = settling ? RuleMath.Clamp((_length - _distance) * 0.58f, 1.25f, Minimum) : Minimum;
        float bonus = _phase == Phase.Braking ? 0f : _boost;
        float target = accelerate < 0 ? brakeSpeed : (accelerate > 0 ? _max : _cruise) + bonus;
        bool rolling = !_trial && _phase == Phase.Rails && _phaseTime <= 1.08f;
        float motor = rolling ? _cruise * Ease(_phaseTime / 1.08f) : target;
        float rate = rolling ? 9.5f : accelerate != 0 || bonus > 0f && _speed < target ? _acceleration : 1.95f;
        _speed = MoveToward(_speed, Math.Min(target, motor), deltaTime * rate);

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
            if (_phase == Phase.Braking) Braking(deltaTime, accelerate);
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
        for (; _crossfire.Breaks > 0; _crossfire.Breaks--) Boost();
        for (; _crossfire.Hits > 0; _crossfire.Hits--) Damage();
    }

    private void SetPhase(Phase phase)
    {
        _phase = phase;
        _phaseTime = 0f;
    }

    // ---- 좌표 ----

    private float LaneX(float lane)
    {
        return (lane - 1f) * LaneSpacing;
    }

    public WorldPosition GetActor(int index)
    {
        if (!_boarded[index]) return new WorldPosition(_ax[index], 0f, CartZ + _az[index]);

        return new WorldPosition(LaneX(_lane) + SeatX(index), _jump, CartZ + SeatZ);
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

        if (!_trial && _phase == Phase.Braking)
        {
            float z = CartZ + (_length - _distance) * AheadScale;
            markers.Add(new RuleMarker { Position = new WorldPosition(LaneX(_brakeLane), 0f, z), Radius = 0.6f, Player = -1, Active = true });
        }
    }

    private static WorldPosition AimPoint(float x, float y)
    {
        return new WorldPosition((x - 0.5f) * AimWidth, 0f, CartZ + AimNear + (1f - y) * AimDepth);
    }

    private void AimMarkers(List<RuleMarker> markers)
    {
        List<CartCrossfire.Target> targets = _crossfire.Targets;
        for (int i = 0; i < targets.Count; i++)
        {
            CartCrossfire.Target target = targets[i];
            if (!target.IsActive) continue;

            markers.Add(new RuleMarker
            {
                Position = AimPoint(target.WeakX, target.WeakY),
                Radius = target.Shielded ? 0.45f : 0.35f,
                Player = target.Role,
                Active = target.Armed
            });
        }

        for (int i = 0; i < 2; i++)
        {
            CartCrossfire.Reticle reticle = _crossfire.Aim[i];
            markers.Add(new RuleMarker { Position = AimPoint(reticle.X, reticle.Y), Radius = 0.18f, Player = i, Active = reticle.Ready });
        }
    }
}
