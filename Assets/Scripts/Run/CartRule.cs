using System;
using System.Collections.Generic;
using CoopHell;

// 미친 폭주 광차 화면. 판정은 기획 패키지의 CoopHell.CartRoom(웹 runaway-cart.js를 옮긴 순수 C#)이 하고,
// 이 클래스는 그 상태를 읽어 3D 오브젝트, 카메라, HUD, 안내 문구를 만든다(2026-12-12 기획 패키지 채택).
// - 조종: 두 사람이 같은 방향을 함께 눌러야 속도(W·↑ 가속, S·↓ 감속)와 선로(A·← / D·→)가 바뀐다.
// - 도약: 끊어진 선로에 금빛 표식이 켜지면 SPACE와 ENTER를 함께 눌러 뛰어넘는다.
// - 공격: 고블린은 1P, 유령은 2P만 맞힐 수 있다. 유령 해골 수문장은 머리 위 표식(검·지팡이)을 왼쪽부터 순서대로 맞힌다.
// - 정차: 마지막 구간에 들어오면 화살표 선로에서 둘 다 S·↓
// - 방: 코스 640, 체력 5, 108초. 결계 구역(trial): 코스 43을 목표 횟수만큼
// 위치: 광차는 맵의 CartZ에 머물고, 앞쪽 위험물을 남은 거리만큼 앞(+z)에 그린다.
public sealed class CartRule : IMinigameRule, IRuleSounds, IRuleBrief, IRuleVisuals, IRuleCues, IRuleHud, IRuleForms, IRuleCamera, IRuleGuide
{
    private const float GapRadius = 2.07f;
    private const float HopHeight = 0.3f;
    private const float LaneSpacing = 1.5f;
    private const float CartZ = -2.4f;
    // 남은 거리 1을 화면 0.5로 그린다(시안 선로 폭 2.98 → 우리 1.5라 절반).
    private const float AheadScale = 0.5f;
    private const float ViewFar = 36f;
    private const float CameraScale = 0.5f;
    private const float ModelScale = 0.55f;
    // 낭떠러지 모델(runaway_chasm, 크기 1)은 테두리 레일 토막이 0.34~0.39 높이라 그대로 두면 선로(위 0.25)보다 떠 보인다. 선로 높이에 맞춰 내린다.
    private const float ChasmY = -0.14f;
    // 유령 해골(수문장)은 다른 적보다 크게 그린다. 판정 범위는 그대로
    private const float GateScale = 1.5f;
    private const float CartFloor = 0.45f;
    private const float SeatZ = 0.13f;
    private const float JumpHeight = 1.1f;
    private const float RailLength = 1.848f;
    // 바퀴 중심(새 광차 아트 2026-12-09, 모델 단위)
    private const float WheelX = 0.826f;
    private const float WheelY = 0.311f;
    private const float WheelZ = 0.685f;
    private const float DecorSpacing = 2.6f;
    private const float DecorX = 3.6f;
    // 갱목(광산등 달린 새 아트): 들보가 길어서 선로 밖에서 끝나도록 바깥으로 빼고 조금 줄인다. 장식 두 칸에 한 쌍
    private const float TimberX = 4.7f;
    private const float TimberScale = 0.3f;
    // 바닥 타일(mine_floor, 12 x 4)
    private const float FloorTile = 4f;
    private static readonly string[] Amethysts = { "amethyst_01", "amethyst_02", "amethyst_03", "amethyst_04" };
    // 선로 위 바위(아트 돌 5종)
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
    private const float GuardTime = 0.5f;

    private static readonly string[] TrialNames = { "광차 제동과 도약", "유령 선로", "유령 해골 수문장" };
    private static readonly string[] TrialVerbs =
    {
        "같은 방향으로 함께 조종하고, 틈에서 SPACE와 ENTER를 함께 눌러 뛰어넘어요.\n화살표 선로에서 둘 다 S와 ↓를 누르고 있으면 정차해요.",
        "SPACE와 ENTER로 함께 도약하세요.\n유령은 2P가 지팡이로 공격하세요.\n화살표에서 함께 정차하세요.",
        "SPACE와 ENTER로 함께 도약하고, 해골의 검과 지팡이 표식을 왼쪽부터 순서대로 공격하세요.\n화살표에서 함께 정차하세요."
    };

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

    private readonly CartRoom _room;
    private readonly bool _trial;
    private readonly float _cruise;
    private readonly float _max;
    private readonly float _stopZone;
    private readonly float _warningRange;
    private readonly List<Burst> _bursts = new List<Burst>();
    private readonly List<Defeat> _defeats = new List<Defeat>();
    private readonly List<Crash> _crashes = new List<Crash>();
    private readonly List<RuleCue> _cues = new List<RuleCue>();
    private readonly List<string> _signals = new List<string>();
    private readonly Dictionary<int, RailState> _states = new Dictionary<int, RailState>();
    private float _clock;
    private float _dust = -1f;
    private float _shake;
    private float _guardPulse;
    private float _park;
    private int _side = 1;
    private int _lastHealth;
    private string _feedback;
    private bool _feedbackDanger;
    private float _feedbackAge = 99f;

    public CartRoom Room => _room;
    // 튜토리얼 배지(기획 웹 cart-lesson). StoryFlow가 판정 전에 Advance를 부른다.
    public CartGuide Guide { get; } = new CartGuide();

    public CartRule(CartRoom room)
    {
        _room = room;
        _trial = room.Trial;
        _cruise = Cruise(room.Mode);
        _max = Max(room.Mode);
        _stopZone = _trial ? 14f : 18f;
        _warningRange = _trial ? 31f : 39f;
        _lastHealth = room.Health;
        room.Signal += OnSignal;
        for (int i = 0; i < room.Hazards.Count; i++) _states[room.Hazards[i].Id] = room.Hazards[i].State;
    }

    private static float Cruise(int mode) => mode == 1 ? 5.90f : mode == 2 ? 6.77f : 6.35f;
    private static float Max(int mode) => mode == 1 ? 9.65f : mode == 2 ? 10.8f : 10.3f;

    private void OnSignal(string id, int seat)
    {
        _signals.Add(id);
    }

    // ---- 형태 ----

    // 광차에서 쓰는 형태 이름(가족)
    public static string CartForm(string id, int player)
    {
        string family = FormTools.Family(id);
        return string.IsNullOrEmpty(family) ? (player == 0 ? "sword" : "wand") : family;
    }

    // 형태는 판정(CartRoom)이 원정 몸 상태에서 읽는다. 결계의 형태 교정은 BossRoom이 바꾼다.
    public void SetForms(string[] formIds)
    {
    }

    public bool HoldsTurn => false;

    public string Name => "미친 폭주 광차" + (_trial ? " · " + TrialNames[Math.Max(0, Math.Min(2, _room.Mode))] : "");
    public float Duration => (float)_room.Duration;
    public int Complete => _trial ? _room.Complete : _room.Result == Outcome.Won ? 1 : 0;
    public int Needed => _room.Needed;
    public int ActorCount => 2;

    public string Verb => _trial ? TrialVerbs[Math.Max(0, Math.Min(2, _room.Mode))] : "두 사람이 같은 방향 키를 함께 눌러야 광차가 빨라지고 선로를 바꿔요.\n끊어진 선로에 금빛 표식이 켜지면 SPACE와 ENTER를 함께 눌러 뛰어넘어요.\n고블린은 1P, 유령은 2P가 맡고, 유령 해골은 머리 위 표식 순서대로 공격해요.\n마지막에는 화살표 선로에 맞춘 뒤 둘 다 S와 ↓를 눌러 정차해요.";
    public string Sword => "1P   WASD 2P와 같은 방향  ·  SPACE " + FormTools.CartAction(_room.Forms[0]) + "  ·  SPACE+ENTER 함께 도약";
    public string Wand => "2P   방향키 1P와 같은 방향  ·  ENTER " + FormTools.CartAction(_room.Forms[1]) + "  ·  SPACE+ENTER 함께 도약";

    // 판정은 StoryFlow가 원정(Expedition)으로 진행한다. 이 화면은 결과를 내지 않는다.
    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        return MinigameResult.None;
    }

    // 매 프레임(판정을 진행한 뒤) 연출 시간과 효과를 갱신한다.
    public void Sync(float deltaTime)
    {
        _clock += deltaTime;
        _shake = Math.Max(0f, _shake - deltaTime);
        _guardPulse = Math.Max(0f, _guardPulse - deltaTime);
        if (_dust >= 0f)
        {
            _dust += deltaTime;
            if (_dust > DustTime) _dust = -1f;
        }

        AgeEffects(deltaTime);

        bool damaged = false;
        _feedbackAge += deltaTime;
        for (int i = 0; i < _signals.Count; i++)
        {
            string boost = Boost(_signals[i]);
            if (boost != null) Notify(boost, false);
            switch (_signals[i])
            {
                case "land":
                    _dust = 0f;
                    break;
                case "hit":
                    damaged = true;
                    break;
                case "shieldBlock":
                    _guardPulse = GuardTime;
                    _cues.Add(RuleCue.Flash(0.55f, 0.85f, 1f, 0.35f, 0.25f));
                    break;
            }
        }

        _signals.Clear();
        if (_room.Health < _lastHealth) damaged = true;
        _lastHealth = _room.Health;
        if (damaged)
        {
            _shake = ShakeTime;
            _cues.Add(RuleCue.Kick(CameraScale));
            _cues.Add(RuleCue.Hurt(0));
            _cues.Add(RuleCue.Hurt(1));
        }

        // 이번 프레임에 끝난 위험물: 부서지면 날아가고, 부딪히면 튕겨 나간다.
        List<RailHazard> hazards = _room.Hazards;
        for (int i = 0; i < hazards.Count; i++)
        {
            RailHazard h = hazards[i];
            _states.TryGetValue(h.Id, out RailState before);
            _states[h.Id] = h.State;
            if (before == h.State || !h.Resolved || h.State == RailState.Passed) continue;
            if (h.Type == Obstacle.Pit) continue;

            bool crash = h.State == RailState.Hit || damaged && h.Type == Obstacle.Rock;
            if (crash && damaged) Notify(Impact(h.Type) + " · 체력 −1", true);
            string model = HazardModel(h);
            float lane = h.Type == Obstacle.Rock ? (float)_room.Lane : (float)h.Lane;
            if (crash)
            {
                _side = -_side;
                float side = lane < 1f ? -1f : lane > 1f ? 1f : _side;
                _crashes.Add(new Crash { Model = h.Creature || h.Type == Obstacle.Rock ? model : null, Lane = lane, Side = side });
                continue;
            }

            _bursts.Add(new Burst { Lane = lane, At = (float)h.At });
            if (h.Type != Obstacle.Bolt)
            {
                _side = -_side;
                _defeats.Add(new Defeat { Model = model, Lane = lane, At = (float)h.At, Side = _side });
            }
        }

        // 부딪힌 위험물을 못 찾았으면(틈 추락 등) 틈 추락으로 알린다.
        if (damaged && !(_feedbackDanger && _feedbackAge == 0f)) Notify((_room.Pit != null || _room.Jump > 0 ? Impact(Obstacle.Pit) : "충돌") + " · 체력 −1", true);

        // 카메라: 도착(결과)부터 높은 정차 시점으로 약 1초에 걸쳐 올라간다(웹 cameraFor의 park). 탑승 중에는 광차 바로 뒤.
        float park = _room.Phase == RailPhase.Resolving || _room.Phase == RailPhase.Won || _room.Phase == RailPhase.Lost ? 1f : 0f;
        _park += (park - _park) * Math.Min(1f, deltaTime * 2.4f);
    }

    private void AgeEffects(float deltaTime)
    {
        for (int i = _bursts.Count - 1; i >= 0; i--)
        {
            _bursts[i].Age += deltaTime;
            if (_bursts[i].Age > BurstTime) _bursts.RemoveAt(i);
        }

        for (int i = _defeats.Count - 1; i >= 0; i--)
        {
            _defeats[i].Age += deltaTime;
            if (_defeats[i].Age > DefeatTime) _defeats.RemoveAt(i);
        }

        for (int i = _crashes.Count - 1; i >= 0; i--)
        {
            _crashes[i].Age += deltaTime;
            if (_crashes[i].Age > CrashTime) _crashes.RemoveAt(i);
        }
    }

    // ---- 계기판 알림(웹 cart-feedback) ----

    private const float FeedbackTime = 1.25f;

    private void Notify(string text, bool danger)
    {
        // 충돌 알림이 떠 있는 동안 가속 알림으로 덮지 않는다.
        if (!danger && _feedbackDanger && _feedbackAge < FeedbackTime) return;
        _feedback = text;
        _feedbackDanger = danger;
        _feedbackAge = 0f;
    }

    private static string Impact(Obstacle type)
    {
        switch (type)
        {
            case Obstacle.Rock: return "바위 충돌";
            case Obstacle.Pit: return "끊어진 선로에 추락";
            case Obstacle.Monster: return "고블린 공격에 맞음";
            case Obstacle.Ward: return "유령 공격에 맞음";
            case Obstacle.Skeleton: return "유령 해골 공격에 맞음";
            default: return "마법탄 피격";
        }
    }

    private string Boost(string signal)
    {
        if (_trial) return null;
        switch (signal)
        {
            case "break": return "격파 · 가속!";
            case "dodge": return "회피 · 가속!";
            case "land": return _room.Phase == RailPhase.Rails || _room.Phase == RailPhase.Ambush ? "도약 성공 · 가속!" : null;
            case "rockBreak": return "바위 분쇄 · 가속!";
            case "barrelRam": return "통 돌진 · 가속!";
            case "shockwave": return "망치 충격파 · 가속!";
            case "keyUnlock": return "봉인 해제 · 가속!";
            case "coopCombo": return "협동 콤보!";
            case "shieldBlock": return "이지스 · 방어 성공!";
            default: return null;
        }
    }

    // ---- 튜토리얼 배지(IRuleGuide) ----

    public string GuideKey(int player) => Guide.Key(player);
    public string GuideIcon => Guide.Icon;
    public string GuideBreak => Guide.BreakKey;
    public bool GuideLesson => Guide.Lesson;
    public bool GuideAbove => Guide.Boarding;

    public string RideLabel
    {
        get
        {
            if (_room.Result == Outcome.Lost || _room.Pending == Outcome.Lost) return "운행 종료";
            switch (_room.Phase)
            {
                case RailPhase.Boarding: return "탑승";
                case RailPhase.Rails: return "폭주";
                case RailPhase.Ambush: return "몬스터 습격";
                case RailPhase.Braking: return "정차";
                case RailPhase.Lost: return "운행 종료";
                default: return "도착";
            }
        }
    }

    public string Feedback => _feedbackAge < FeedbackTime ? _feedback : null;
    public bool FeedbackDanger => _feedbackDanger;

    // ---- 카메라 ----

    // 기획 웹 빌드 cameraFor(2026-12-12)를 옮긴 시점. 웹 좌표(선로 폭 2.98)를 우리 좌표(1.5)로 CameraScale배 한다.
    // 높이와 각도는 개발 담당 지시로 고정: 높이 3, 아래로 30도(아래 EyeHeight·Pitch). 뒤 거리·좌우 따라가기·시야각은 웹 값.
    // - 달리는 중: 광차 뒤 5.15(웹)에서 광차 선로를 따라간다. 시야각 47.4(속도에 따라 +2.4).
    // - 탑승 중: 0.42초에 걸쳐 뒤 5.42→5.15로 다가오고 0.35 더 뒤. 출발 후 0.62초에 걸쳐 풀린다.
    // - 도착(결과)부터: 뒤 8.05(웹), 시야각 49.6으로 물러난다.
    // 결계 구역(trial)은 위에서 내려다보는 기본 카메라
    private bool Riding => _room.Phase == RailPhase.Rails || _room.Phase == RailPhase.Ambush || _room.Phase == RailPhase.Braking;
    private float Lane => (float)_room.Lane;
    private float Speed => (float)_room.Speed;
    private float Distance => (float)_room.Distance;

    public bool OverridePose => !_trial;

    // 웹 좌표의 광차 x
    private float WebX => LaneX(Lane) / CameraScale;
    private float Park => Ease(_park);
    private float Load => _room.Phase == RailPhase.Boarding ? Ease((float)_room.PhaseTime / 0.42f) : 1f;
    private float BoardingLean => _room.Phase == RailPhase.Boarding ? 1f : _room.Phase == RailPhase.Rails ? 1f - Ease((float)_room.PhaseTime / 0.62f) : 0f;
    private float Rush => Riding ? RuleMath.Clamp01(Speed / _max) * (1f - Park) : 0f;

    // 2026-12-12 개발 담당 지시: 카메라 높이 Y 3(미니게임 기준점 기준), 아래로 30도. x·z와 시야각은 웹 cameraFor 그대로
    private const float EyeHeight = 3f;
    private const float Pitch = 30f;
    private const float LookDistance = 5f;

    public WorldPosition Eye
    {
        get
        {
            float x = WebX;
            float park = Park;
            float bounce = Riding ? 0.09f * (float)Math.Sin(Distance * 5.7f) * Speed * 0.09f * CameraScale : 0f;
            float ex = Lerp(x, RuleMath.Clamp(x * 0.9f - 1.98f, -2.5f, 2.5f), park);
            float ez = Lerp(Lerp(-5.42f, -5.15f, Load) - 0.35f * BoardingLean, -8.05f, park);
            float ey = EyeHeight + Lift * 0.28f + bounce;
            return new WorldPosition(ex * CameraScale, ey, CartZ + ez * CameraScale);
        }
    }

    // 눈에서 아래로 30도 방향(좌우는 웹처럼 정차 시점에서 광차 쪽으로 조금 돌림)
    public WorldPosition Target
    {
        get
        {
            WorldPosition eye = Eye;
            float park = Park;
            float tx = Lerp(WebX, WebX * 0.79f, park) * CameraScale;
            float rad = Pitch * (float)Math.PI / 180f;
            float down = (float)Math.Sin(rad) * LookDistance;
            float ahead = (float)Math.Cos(rad) * LookDistance;
            return new WorldPosition(tx, eye.Y - down, eye.Z + ahead);
        }
    }

    public float Fov => Lerp(47.4f + Rush * 2.4f, 49.6f, Park);

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float Ease(float t)
    {
        t = RuleMath.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    // 소리는 판정(CartRoom.Sound)이 원정을 거쳐 StoryFlow로 낸다.
    public float Wheels => Riding ? Speed / _max : 0f;

    public void DrainSounds(List<string> sounds)
    {
    }

    public void DrainCues(List<RuleCue> cues)
    {
        cues.AddRange(_cues);
        _cues.Clear();
    }

    // ---- HUD 그림(IRuleHud) ----

    public int Health => Math.Max(0, _room.Health);
    public int HealthMax => _room.MaxHealth;
    public float Course => RuleMath.Clamp01(Distance / (float)_room.Length);
    // 정차 구역 시작
    public int CourseMarkCount => 1;
    public float CourseMark(int index) => ((float)_room.Length - _stopZone) / (float)_room.Length;

    public string Hint
    {
        get
        {
            RailPhase phase = _room.Phase;
            if (phase == RailPhase.Boarding)
            {
                return (_room.Actors[0].Boarded ? "1P 탑승 완료" : "1P D로 광차에") + " · " + (_room.Actors[1].Boarded ? "2P 탑승 완료" : "2P ←로 광차에");
            }

            if (phase == RailPhase.Resolving || phase == RailPhase.Won || phase == RailPhase.Lost)
            {
                if (_room.Pending == Outcome.Won) return null;
                return _room.Reason == "timeout" ? "시간 초과" : "광차 파손";
            }

            if (phase == RailPhase.Braking)
            {
                return _room.Stopped ? "정차 중 · 키를 놓아도 돼요" : "A/D + ←/→ 같은 방향으로 화살표 선로 · S + ↓ 함께 유지 · 정차";
            }

            if (_room.Reserved || _room.Pit != null) return _room.Forms[0] == "rope" ? "SPACE + ENTER · 함께 밧줄 도약" : "SPACE + ENTER · 함께 도약!";

            RailHazard team = TeamThreat();
            if (team != null) return (team.Index + 1) + "/" + team.Steps + " · " + (team.Owner + 1) + "P " + (team.Owner == 0 ? "검" : "지팡이") + " 차례";

            RailHazard a = _room.Target(0);
            RailHazard b = _room.Target(1);
            string first = a != null ? "1P SPACE " + FormTools.CartAction(_room.Forms[0]) : "1P WASD 같은 방향 함께";
            string second = b != null ? "2P ENTER " + FormTools.CartAction(_room.Forms[1]) : "2P 방향키 같은 방향 함께";
            return first + " · " + second;
        }
    }

    private RailHazard TeamThreat()
    {
        List<RailHazard> hazards = _room.Hazards;
        for (int i = 0; i < hazards.Count; i++)
        {
            RailHazard h = hazards[i];
            if (h.Dual && h.Attackable && h.Ahead <= _room.SpellRange) return h;
        }

        return null;
    }

    // ---- 액터와 자리 표시 ----

    private static float LaneX(float lane)
    {
        return (lane - 1f) * LaneSpacing;
    }

    private static float SeatX(int i)
    {
        return i == 1 ? 0.55f : -0.55f;
    }

    public WorldPosition GetActor(int index)
    {
        CartRoom.Actor actor = _room.Actors[index];
        if (!actor.Boarded) return new WorldPosition((float)actor.X, (float)actor.Board * CartFloor, CartZ - (float)actor.Z);

        float lunge = index == 0 ? Lunge() : 0f;
        return new WorldPosition(LaneX(Lane) + SeatX(index), Lift + CartFloor, CartZ + SeatZ + lunge);
    }

    public void GetMarkers(List<RuleMarker> markers)
    {
        if (_room.Phase == RailPhase.Boarding)
        {
            for (int i = 0; i < 2; i++)
            {
                markers.Add(new RuleMarker { Position = new WorldPosition(SeatX(i), 0f, CartZ + SeatZ), Radius = 0.4f, Player = i, Active = _room.Actors[i].Boarded });
            }

            return;
        }

        RailHazard a = _room.Target(0);
        RailHazard b = _room.Target(1);
        List<RailHazard> hazards = _room.Hazards;
        for (int i = 0; i < hazards.Count; i++)
        {
            RailHazard h = hazards[i];
            if (h.Resolved || h.State == RailState.Hidden || h.Ahead > _warningRange || h.Ahead < -0.65) continue;

            float z = AheadZ((float)h.Ahead);
            bool active = a == h || b == h;
            int player = a == h ? 0 : b == h ? 1 : h.Owner;
            if (h.Type == Obstacle.Rock || h.Type == Obstacle.Pit)
            {
                for (int j = 0; j < 3; j++)
                {
                    if (!h.Covers(j)) continue;
                    markers.Add(new RuleMarker { Position = new WorldPosition(LaneX(j), 0f, z), Radius = h.Type == Obstacle.Pit ? 0.7f : 0.45f, Player = active ? player : -1, Active = active });
                }
            }
            else
            {
                markers.Add(new RuleMarker { Position = new WorldPosition(LaneX((float)h.Lane), 0f, z), Radius = 0.45f, Player = player, Active = active || h.Attackable });
            }
        }
    }

    // ---- 3D 오브젝트 ----

    private float Lift => (float)_room.Jump * JumpHeight + (float)_room.Hop * HopHeight + 0.21f * CameraScale * Recoil;

    private float Recoil => _shake > 0f ? (float)Math.Pow(_shake / ShakeTime, 3) : 0f;

    private static float AheadZ(float ahead)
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

    // 적 대기 동작(idle). seed로 적마다 박자를 어긋나게 하고, 공격 준비 중에는 몸을 뒤로 젖힌다.
    private void AddIdle(List<RuleVisual> visuals, string model, float x, float y, float z, IdleKind kind, float seed, float grow, float windup)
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

        pitch += -windup * 18f;
        scale *= 1f + windup * 0.12f;
        float size = kind == IdleKind.Skeleton ? GateScale : 1f;
        Add(visuals, model, x, y + lift, z, ModelScale * scale * grow * size, 180f + yaw, pitch);
    }

    public void GetVisuals(List<RuleVisual> visuals)
    {
        float distance = Distance;

        // 선로: 광차가 달린 거리만큼 뒤로 흐른다. 틈이 있는 칸은 비운다.
        float offset = (-distance * AheadScale) % RailLength;
        if (offset < 0f) offset += RailLength;
        for (int lane = 0; lane < 3; lane++)
        {
            for (float z = -4.2f + offset; z < ViewFar; z += RailLength)
            {
                if (InGap(lane, z)) continue;
                Add(visuals, "runaway_rail", LaneX(lane), 0.03f, z);
            }
        }

        // 바닥(Minefloor 텍스처 타일): 선로와 같은 속도로 흐른다.
        float floorOffset = (-distance * AheadScale) % FloorTile;
        if (floorOffset < 0f) floorOffset += FloorTile;
        for (float z = -4.2f + floorOffset - FloorTile; z < ViewFar + FloorTile; z += FloorTile) Add(visuals, "mine_floor", 0f, 0.005f, z, 1f);

        Decor(visuals);
        SpeedVisuals(visuals);

        // 광차와 바퀴
        float x = LaneX(Lane);
        float lift = Lift;
        Add(visuals, "fx_shadow", x, 0.04f, CartZ, ModelScale * Math.Max(0.45f, 1f - lift * 0.35f));
        Add(visuals, "runaway_cart_body", x, lift, CartZ);
        CartEffects(visuals, x);
        float spin = distance * AheadScale / (WheelY * ModelScale) * 57.2958f;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int end = -1; end <= 1; end += 2)
            {
                Add(visuals, "runaway_wheel", x + side * WheelX * ModelScale, lift + WheelY * ModelScale, CartZ + end * WheelZ * ModelScale, ModelScale, side < 0 ? 180f : 0f, side < 0 ? -spin : spin);
            }
        }

        // 방패: 준비되면 광차 앞에 방패, 막으면 번쩍
        if (_room.GuardReady || _guardPulse > 0f)
        {
            Add(visuals, "runaway_monster_shield", x, lift + 0.35f, CartZ + 1.1f, ModelScale * (1f + _guardPulse * 0.8f), 0f);
        }

        // 위험물
        List<RailHazard> hazards = _room.Hazards;
        RailHazard pit = _room.FindPit();
        bool jumpReady = _room.JumpWindow();
        for (int i = 0; i < hazards.Count; i++)
        {
            RailHazard h = hazards[i];
            if (h.Resolved || h.State == RailState.Hidden || h.Ahead > _warningRange + 2f || h.Ahead < -0.65) continue;

            float ahead = (float)h.Ahead;
            float z = AheadZ(ahead);
            float grow = Ease(RuleMath.Clamp01((_warningRange + 2f - ahead) / 3f));
            switch (h.Type)
            {
                case Obstacle.Rock:
                    for (int j = 0; j < 3; j++)
                    {
                        if (!h.Covers(j)) continue;
                        Add(visuals, BoulderModels[(h.Id + j) % BoulderModels.Length], LaneX(j), 0f, z, ModelScale * Math.Max(0.05f, grow), (h.Id * 67 + j * 113) % 360);
                    }

                    break;
                case Obstacle.Pit:
                    for (int j = 0; j < 3; j++)
                    {
                        if (!h.Covers(j)) continue;
                        float lx = LaneX(j);
                        Add(visuals, "runaway_chasm", lx, ChasmY, z, 1f);
                        if (!h.Warning) continue;

                        // 함께 도약 표식: 도약할 수 있으면 금빛, 아직이면 빨간 화살
                        bool gold = pit == h && jumpReady;
                        float blink = 0.85f + 0.25f * (float)Math.Abs(Math.Sin(_clock * 8f));
                        for (int k = 1; k <= 3; k++) Add(visuals, gold ? "cart_jump_mark" : "runaway_warn", lx, 0.27f, AheadZ(ahead - GapRadius - k * 1.6f), blink);
                    }

                    break;
                case Obstacle.Bolt:
                    if (h.Launched) Add(visuals, "spectral_bolt", LaneX((float)h.Lane), 0.8f, z, 0.8f, 180f);
                    break;
                default:
                {
                    string model = HazardModel(h);
                    IdleKind kind = h.Type == Obstacle.Monster ? IdleKind.Goblin : h.Type == Obstacle.Ward ? IdleKind.Ghost : IdleKind.Skeleton;
                    float windup = h.State == RailState.Windup ? (float)h.Windup : 0f;
                    float lane = (float)h.Lane;
                    AddIdle(visuals, model, LaneX(lane), 0f, z, kind, h.Id, grow, windup);
                    if (h.SnaredUntil > _room.Elapsed) Add(visuals, "forge_plate_mark_sword", LaneX(lane), 0.5f, z, 1.6f, _clock * 240f % 360f);

                    // 지금 맞을 수 있는 적(공격 준비 중)은 급소가 빛난다.
                    if (h.State == RailState.Windup)
                    {
                        float pulse = 0.45f + 0.15f * (float)Math.Sin(_clock * 14f);
                        Add(visuals, "weak_point", LaneX(lane), kind == IdleKind.Skeleton ? 1.4f : 0.9f, z - 0.2f, pulse, 180f);
                    }

                    // 맡은 사람 표식: 고블린 검(1P), 유령 지팡이(2P), 유령 해골은 남은 순서(왼쪽부터, 지금 차례가 크게)
                    if (h.Dual)
                    {
                        int steps = Math.Max(1, h.Steps);
                        for (int s = h.Index; s < steps; s++)
                        {
                            int owner = (h.Pattern >> s) & 1;
                            float px = LaneX(lane) + (s - (steps - 1) * 0.5f) * 0.42f;
                            float size = s == h.Index ? 1.5f : 0.9f;
                            Add(visuals, owner == 0 ? "forge_plate_mark_sword" : "forge_plate_mark_wand", px, 2.05f, z, size, s == h.Index ? _clock * 180f % 360f : 0f);
                        }
                    }
                    else if (h.State == RailState.Windup)
                    {
                        Add(visuals, h.Owner == 0 ? "forge_plate_mark_sword" : "forge_plate_mark_wand", LaneX(lane), 1.5f, z, 1f, _clock * 120f % 360f);
                    }

                    if (h.BurnUntil > _room.Elapsed) Add(visuals, "forge_flame", LaneX(lane), 0.6f, z, 0.35f, _clock * 90f % 360f);
                    if (h.DouseUntil > _room.Elapsed || h.Overheated) Add(visuals, "forge_steam", LaneX(lane), 1.0f, z, 1f);
                    break;
                }
            }
        }

        // 정차: 마지막 구간에서 화살표 선로와 정차선
        float length = (float)_room.Length;
        if (_room.Phase == RailPhase.Braking || length - distance < _warningRange)
        {
            float ahead = length - distance;
            float blink = 0.9f + 0.2f * (float)Math.Abs(Math.Sin(_clock * 6f));
            for (int k = 0; k < 6; k++)
            {
                float a = ahead - _stopZone + k * (_stopZone / 6f);
                if (a < -0.5f || a > _warningRange) continue;
                Add(visuals, "cart_stop_arrow", LaneX(_room.StopLane), 0.05f, AheadZ(a), _room.Stopped ? 1.2f : blink);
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
        CartRoom.Motion swipe = _room.Combat[0];
        if (swipe != null && swipe.Phase != "jump" && swipe.Age < SlashTime)
        {
            RailHazard enemy = swipe.Target;
            WorldPosition target = enemy != null
                ? new WorldPosition(LaneX(enemy.Type == Obstacle.Rock ? Lane : (float)enemy.Lane), 0.9f, AheadZ((float)enemy.Ahead))
                : new WorldPosition(LaneX(Lane) + SeatX(0), 0.9f, AheadZ((float)_room.MeleeRange * 0.56f));
            AddSlash(visuals, Chest(0), target, (float)swipe.Age / SlashTime);
            if (swipe.Form == "hammer" && swipe.Phase == "strike") Add(visuals, "fx_dust", LaneX(Lane), 0.1f, AheadZ(2f), 2f * ((float)swipe.Age / SlashTime) + 0.5f);
        }

        // 2P 공격: 마법탄(형태별 모양) 또는 랜턴 빛줄기
        CartRoom.Motion bolt = _room.Combat[1];
        if (bolt != null)
        {
            if (bolt.Phase == "beam")
            {
                float k = RuleMath.Clamp01((float)(bolt.Age / Math.Max(0.01, bolt.Duration)) * 2.2f);
                float reach = (float)(bolt.ToAt - bolt.FromAt) * k;
                for (float a = 0f; a < reach; a += 1.4f)
                {
                    float at = (float)bolt.FromAt + a - distance;
                    float spread = 0.40f + Math.Max(0f, at) * 0.095f;
                    Add(visuals, "ov_orb", LaneX((float)bolt.FromLane), 0.9f, AheadZ(at), 0.8f + spread * 0.6f);
                }
            }
            else if (bolt.Phase == "flight")
            {
                string model = bolt.Form == "torch" ? "forge_flame" : bolt.Form == "bucket" ? "forge_steam" : "wand_bolt";
                Add(visuals, model, LaneX((float)bolt.Lane), lift + 0.8f, AheadZ((float)bolt.At - distance), bolt.Form == "torch" ? 0.5f : 0.7f);
            }
        }

        for (int i = 0; i < _bursts.Count; i++)
        {
            Burst burst = _bursts[i];
            float grow = 0.3f + burst.Age / BurstTime * 0.9f;
            Add(visuals, "weak_point", LaneX(burst.Lane), 0.7f, AheadZ(burst.At - distance), grow, 180f);
        }

        for (int i = 0; i < _defeats.Count; i++)
        {
            Defeat defeat = _defeats[i];
            if (defeat.Model == null) continue;

            float t = defeat.Age;
            float k = t / DefeatTime;
            Add(visuals, defeat.Model, LaneX(defeat.Lane) + defeat.Side * t * 2.2f, t * 3.2f - t * t * 4f, AheadZ(defeat.At - distance) + t * 0.6f,
                ModelSize(defeat.Model) * (1f - k * 0.7f), 180f + defeat.Side * t * 720f, -t * 260f);
        }
    }

    // 선로 칸(z)이 틈 안이면 레일을 그리지 않는다.
    private bool InGap(int lane, float z)
    {
        List<RailHazard> hazards = _room.Hazards;
        for (int i = 0; i < hazards.Count; i++)
        {
            RailHazard h = hazards[i];
            if (h.Type != Obstacle.Pit || !h.Covers(lane) || h.Ahead > _warningRange + 2f || h.Ahead < -GapRadius - 1f) continue;
            if (Math.Abs(AheadZ((float)h.Ahead) - z) < GapRadius * AheadScale) return true;
        }

        return false;
    }

    // 빠를 때(순항 속도보다 빠르면) 선로 양옆으로 흐르는 속도선
    private void SpeedVisuals(List<RuleVisual> visuals)
    {
        float over = Speed - _cruise - 0.6f;
        if (over <= 0f) return;

        int count = Math.Min(14, 5 + (int)(over * 3f));
        float travelled = Distance * AheadScale * 1.7f;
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

        if (_room.Phase == RailPhase.Braking && !_room.Stopped && Speed > 0.5f && _room.Brake > 0)
        {
            int sparks = Math.Min(8, (int)(Speed * 1.2f));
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
        float travelled = Distance * AheadScale;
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
            if (((n % 3) + 3) % 3 == 1) Add(visuals, "stone_06", -DecorX + 0.6f, 0f, z + DecorSpacing * 0.2f, 0.5f, n * 53 % 360);
            Add(visuals, Amethysts[((n % 4) + 4) % 4], DecorX - 0.5f, 0f, mid, 0.5f, n * 71 % 360);
        }
    }

    private static float ModelSize(string model)
    {
        return model == "runaway_skeleton" ? ModelScale * GateScale : ModelScale;
    }

    private static string HazardModel(RailHazard h)
    {
        switch (h.Type)
        {
            case Obstacle.Rock: return "stone_02";
            case Obstacle.Monster: return "runaway_monster";
            case Obstacle.Ward: return "runaway_ward";
            case Obstacle.Skeleton: return "runaway_skeleton";
            case Obstacle.Bolt: return "spectral_bolt";
            default: return null;
        }
    }

    // ---- 공격 대상 화살표 ----

    private const float ArrowHeight = 0.9f;

    private bool Playable => _room.Phase == RailPhase.Rails || _room.Phase == RailPhase.Ambush || _room.Phase == RailPhase.Braking;

    public void GetArrows(List<RuleArrow> arrows)
    {
        if (!Playable) return;

        for (int i = 0; i < 2; i++)
        {
            RailHazard h = _room.Target(i);
            if (h == null) continue;

            float lane = h.Type == Obstacle.Rock ? Lane : (float)h.Lane;
            WorldPosition to = new WorldPosition(LaneX(lane), ArrowHeight, AheadZ((float)h.Ahead));
            arrows.Add(new RuleArrow { From = Chest(i), To = to, Player = i, Ready = true });
        }
    }

    private WorldPosition Chest(int player)
    {
        WorldPosition feet = GetActor(player);
        return new WorldPosition(feet.X, feet.Y + 0.9f, feet.Z + 0.3f);
    }

    // 칼날 궤적(내장 모델 "@slash")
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
        CartRoom.Motion swipe = _room.Combat[0];
        if (swipe == null || swipe.Phase == "jump" || swipe.Age >= LungeTime) return 0f;
        return (float)Math.Sin(Math.PI * swipe.Age / LungeTime) * LungeDistance;
    }

    // 공격 판정 범위는 판정 패키지가 내보내지 않아 그리지 않는다.
    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
    }
}
