using System;
using System.Collections.Generic;

// 미친 폭주 광차 절정 구간의 1인칭 조준. 프로토타입 HTML의 HellCartCrossfire를 옮겼다.
// 좌표는 프로토타입의 화면 비율 좌표다. x는 0(왼쪽) ~ 1(오른쪽), y는 0(위) ~ 1(아래).
// 판정에는 높이(y)를 쓰지 않는다(2026-12-05 결정). 좌우(x)와 앞 거리로만 판정한다.
// 1P 베기: 화면 폭 전체(BandLeft ~ BandRight)에서 사거리 안의 가장 가까운 표적을 SPACE로 벤다. 고블린과 방패가 벗겨진 해골을 맡는다.
// 2P 사격: 조준점을 좌우로만 움직이고, 조준점이 표적 급소 너비 안이면 ENTER로 맞힌다. 유령, 날아오는 화살, 해골 방패를 맡는다.
// 표적의 y 움직임은 원본대로 계산하지만 판정과 표시에는 쓰지 않는다.
// 마지막 해골 수문장을 쓰러뜨리기 전까지 광차는 수문장 앞에서 더 나아가지 못한다.
public sealed class CartCrossfire
{
    public const float Start = 224f;
    public const float End = 432f;
    public const float Finish = 477f;

    private const float StripLeft = 0.04f;
    private const float StripRight = 0.96f;
    private const float StripMinY = 0.53f;
    private const float StripMaxY = 0.86f;
    private const float StripHalfHeight = 0.064f;
    private const float CartSpeed = 2.4f;
    private const float CartContact = 0.96f;
    private const float WarningRange = 44f;
    private const float BoltSpeed = 7.1f;
    private const float ChargeTime = 1.05f;
    private const float Windup = 0.075f;

    public enum TargetType
    {
        Goblin,
        Ghost,
        Bolt,
        Skeleton
    }

    public enum TargetStatus
    {
        Warning,
        Incoming,
        Vulnerable,
        Shielded,
        Defeated,
        Hit
    }

    public sealed class Target
    {
        public TargetType Type;
        public float At;
        public float SourceAt = -1f;
        public bool Cart;
        public float BaseX;
        public float BaseY;
        public float MotionX;
        public float MotionY;
        public float PhaseOffset;
        public bool Shielded;
        // 0 = 1P(베기), 1 = 2P(사격)
        public int Role;
        public bool Visible;
        public bool Vulnerable;
        public bool Armed;
        public bool Launched;
        public int Pending;
        public TargetStatus Status = TargetStatus.Warning;
        public float Fade = 1f;
        public float Charge;
        public bool Blocked;

        public float Ahead;
        public float Depth;
        public float X;
        public float Y;
        public float RadiusX;
        public float RadiusY;
        // 맞혀야 하는 부위
        public float WeakX;
        public float WeakY;
        public float WeakRadiusX;
        public float WeakRadiusY;

        public bool IsActive => Visible && Status != TargetStatus.Defeated && Status != TargetStatus.Hit;
    }

    public sealed class Reticle
    {
        public float X;
        public float Y;
        public Target Target;
        public bool Ready;
    }

    public sealed class Strike
    {
        public float Age;
        public float Y;
        public Target Target;
        public bool Resolved;
    }

    public sealed class Shot
    {
        public float Age;
        public float Duration;
        public float ToX;
        public float ToY;
        public Target Target;
        public bool Resolved;
    }

    public readonly List<Target> Targets = new List<Target>();
    public readonly Reticle[] Aim = { new Reticle { X = 0.50f, Y = 0.68f }, new Reticle { X = 0.63f, Y = 0.39f } };

    private readonly Target _goal;
    private readonly float[] _cooldown = new float[2];
    private readonly List<Strike> _strikes = new List<Strike>();
    private readonly List<Shot> _shots = new List<Shot>();
    private readonly float _slashRange;
    private readonly float _bandLeft;
    private readonly float _bandRight;
    private readonly float _bandHalfHeight;
    private readonly float _wandRange;
    private readonly float _spread;
    private readonly float _velocity;
    private readonly bool _bucket;
    private float _time;
    private float _distance = Start;

    // 이번 Step에서 쓰러뜨린 표적 수(부스트)와 광차에 닿은 수(피해). CartRule이 읽고 0으로 되돌린다.
    public int Breaks;
    public int Hits;
    // 이번 Step의 효과음. CartRule이 옮기고 비운다.
    public readonly List<string> Sounds = new List<string>();

    // 부서짐 효과(화면 좌표, 나이). CartRule이 그린다.
    public sealed class Burst
    {
        public float X;
        public float Y;
        public float Ahead;
        public float Age;
    }

    public const float BurstTime = 0.35f;
    public readonly List<Burst> Bursts = new List<Burst>();

    // 광차와 부딪힌 표적(화면 좌표, 나이). Fling이면 튕겨 나간다(수문장은 버티고 선다).
    public sealed class Crash
    {
        public TargetType Type;
        public float X;
        public float Y;
        public float Ahead;
        public bool Fling;
        public float Age;
    }

    public const float CrashTime = 0.6f;
    public readonly List<Crash> Crashes = new List<Crash>();
    // 2P가 쏜 마법탄. 출발점은 화면 (0.68, 0.89)
    public IReadOnlyList<Shot> Shots => _shots;
    // 판정 범위(히트박스). 1P: 화면 가로 BandLeft~BandRight, 조준선 높이 ± BandHalfHeight, 앞 SlashRange까지
    // 2P: 조준점에서 표적 급소 타원(대략 가로 TypicalRadiusX, 세로 TypicalRadiusY × Spread), 앞 WandRange까지
    public float SlashRange => _slashRange;
    public float WandRange => _wandRange;
    public float BandLeft => _bandLeft;
    public float BandRight => _bandRight;
    public float BandHalfHeight => _bandHalfHeight;
    public float Spread => _spread;
    public const float TypicalRadiusX = 0.081f * 1.15f;
    public const float TypicalRadiusY = 0.103f * 1.15f;

    // 1P 베기. 조준선 높이(Y)의 가로 띠를 벤다.
    public IReadOnlyList<Strike> Strikes => _strikes;
    public const float ShotFromX = 0.68f;
    public const float ShotFromY = 0.89f;

    public CartCrossfire(Random random, float meleeRange, string blade, string wand)
    {
        _slashRange = meleeRange + 2.5f;
        _bandLeft = blade == "shield" ? 0.025f : blade == "barrel" ? 0.064f : StripLeft;
        _bandRight = blade == "shield" ? 0.975f : blade == "barrel" ? 0.936f : StripRight;
        _bandHalfHeight = blade == "shield" ? 0.079f : blade == "barrel" ? 0.053f : StripHalfHeight;
        _wandRange = wand == "torch" ? 15f : wand == "bucket" ? 24f : 25f;
        _spread = wand == "torch" ? 1.48f : wand == "bucket" ? 1.53f : 1f;
        _velocity = wand == "torch" ? 82f : wand == "bucket" ? 51f : 65f;
        _bucket = wand == "bucket";

        Course(random);
        _goal = Targets[Targets.Count - 1];
    }

    public bool GoalCleared => _goal.Status == TargetStatus.Defeated;

    public int DefeatedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Targets.Count; i++)
            {
                if (Targets[i].Status == TargetStatus.Defeated) count++;
            }

            return count;
        }
    }

    // type, at, x, y, dx, dy
    private static readonly object[][] Pattern =
    {
        new object[] { TargetType.Goblin, 258f, 0.24f, 0.58f, 0.11f, 0.028f },
        new object[] { TargetType.Goblin, 273f, 0.65f, 0.70f, 0.10f, 0.035f },
        new object[] { TargetType.Ghost, 283f, 0.72f, 0.33f, 0.10f, 0.050f },
        new object[] { TargetType.Bolt, 291f, 0.72f, 0.34f, 0.17f, 0.072f },
        new object[] { TargetType.Goblin, 309f, 0.31f, 0.64f, 0.12f, 0.038f },
        new object[] { TargetType.Ghost, 320f, 0.55f, 0.30f, 0.14f, 0.062f },
        new object[] { TargetType.Goblin, 329f, 0.77f, 0.59f, 0.16f, 0.025f },
        new object[] { TargetType.Ghost, 353f, 0.26f, 0.32f, 0.11f, 0.057f },
        new object[] { TargetType.Bolt, 364f, 0.26f, 0.34f, 0.19f, 0.053f },
        new object[] { TargetType.Goblin, 377f, 0.63f, 0.73f, 0.13f, 0.026f },
        new object[] { TargetType.Ghost, 387f, 0.73f, 0.36f, 0.093f, 0.056f },
        new object[] { TargetType.Goblin, 391f, 0.37f, 0.65f, 0.11f, 0.043f },
        new object[] { TargetType.Skeleton, 407f, 0.59f, 0.57f, 0.022f, 0.012f }
    };

    private void Course(Random random)
    {
        float mirror = random.NextDouble() < 0.5 ? -1f : 1f;
        for (int i = 0; i < Pattern.Length; i++)
        {
            object[] row = Pattern[i];
            TargetType type = (TargetType)row[0];
            float at = (float)row[1];
            float x = (float)row[2];
            float jitter = 0.93f + (float)random.NextDouble() * 0.14f;
            float sign = i == 3 || i == 4 ? -1f : 1f;
            bool cart = type != TargetType.Bolt;

            Targets.Add(new Target
            {
                Type = type,
                At = at + (cart ? 6f : 0f),
                SourceAt = cart ? -1f : at,
                Cart = cart,
                BaseX = 0.5f + (x - 0.5f) * mirror * jitter,
                BaseY = (float)row[3],
                MotionX = (float)row[4] * mirror * sign,
                MotionY = (float)row[5],
                PhaseOffset = (float)(random.NextDouble() * Math.PI * 2.0),
                Shielded = type == TargetType.Skeleton,
                Role = type == TargetType.Goblin ? 0 : 1
            });
        }
    }

    private static float Clamp01(float value)
    {
        return RuleMath.Clamp01(value);
    }

    private static float Mix(float a, float b, float t)
    {
        return a + (b - a) * t;
    }

    private static float Smooth(float t)
    {
        return t * t * (3f - 2f * t);
    }

    private void Position(Target target)
    {
        float ahead = target.At - _distance;
        if (target.Type == TargetType.Bolt && !target.Launched) ahead = 25f;

        float ratio = 1f - Clamp01(ahead / (target.Type == TargetType.Bolt ? 25f : WarningRange));
        target.Ahead = ahead;
        target.Depth = Math.Max(1.55f, ahead + 1.65f);

        if (target.Type == TargetType.Ghost)
        {
            target.X = target.BaseX + target.MotionX * 0.77f * (float)Math.Sin(_time * 1.24f + target.PhaseOffset);
            target.Y = target.BaseY + target.MotionY * 0.77f * (float)Math.Sin(_time * 1.78f + target.PhaseOffset);
        }
        else if (target.Type == TargetType.Bolt)
        {
            target.X = Mix(target.BaseX, Mix(0.50f, target.BaseX, 0.34f), Smooth(ratio));
            target.Y = target.BaseY + target.MotionY * Smooth(ratio) + 0.11f * ratio;
        }
        else
        {
            target.X = target.BaseX + target.MotionX * Smooth(ratio) * 0.54f;
            target.Y = target.BaseY + target.MotionY * (float)Math.Sin(ratio * Math.PI * 0.84);
        }

        if (target.Type == TargetType.Bolt) { target.RadiusX = 0.082f; target.RadiusY = 0.105f; }
        else if (target.Type == TargetType.Ghost) { target.RadiusX = 0.081f; target.RadiusY = 0.103f; }
        else if (target.Shielded) { target.RadiusX = 0.084f; target.RadiusY = 0.109f; }
        else { target.RadiusX = 0.075f; target.RadiusY = 0.100f; }

        float twist = target.BaseX < 0.5f ? 1f : -1f;
        float tolerance = target.Role == 1 ? 1.15f * _spread : 1f;
        target.WeakX = target.X + (target.Shielded ? 0.070f : -0.026f * (target.Role == 0 ? 1f : 0f)) * twist;
        target.WeakY = target.Y + (target.Shielded ? 0.018f : target.Role == 0 ? 0.050f : 0f);
        target.WeakRadiusX = target.RadiusX * tolerance;
        target.WeakRadiusY = target.RadiusY * tolerance;
    }

    private void UpdateTargets(float deltaTime, float speed)
    {
        for (int i = 0; i < Targets.Count; i++)
        {
            Target target = Targets[i];
            if (target.Status == TargetStatus.Defeated || target.Status == TargetStatus.Hit)
            {
                target.Fade = Math.Max(0f, target.Fade - deltaTime * 2.45f);
                if (target.Fade > 0f) Position(target);
                continue;
            }

            if (target.Type == TargetType.Bolt)
            {
                if (_distance < target.SourceAt) continue;

                target.Visible = true;
                if (!target.Launched)
                {
                    target.Charge += deltaTime;
                    if (target.Charge >= ChargeTime)
                    {
                        target.Launched = true;
                        target.At = _distance + 25f;
                        Position(target);
                        Sounds.Add(SoundId.CartHostileShot);
                    }
                }
                else
                {
                    target.At -= deltaTime * BoltSpeed;
                }
            }
            else if (target.At - _distance <= WarningRange)
            {
                target.Visible = true;
            }

            if (!target.Visible) continue;

            if (target.Cart && !target.Blocked)
            {
                float roll = Math.Min(deltaTime * CartSpeed, Math.Max(0f, target.At - _distance - (target == _goal ? 0.91f : 0f)));
                target.At -= roll;
            }

            Position(target);
            float closing = speed + (target.Type == TargetType.Bolt ? BoltSpeed : CartSpeed);
            bool inRange = target.Role == 0
                ? target.Ahead <= _slashRange
                : target.Ahead <= _wandRange && (target.Type != TargetType.Bolt || target.Launched);
            target.Vulnerable = inRange;
            target.Armed = target.Pending == 0 && (inRange || target.Role == 0 && target.Ahead <= _slashRange + closing * Windup);
            target.Status = target.Shielded ? TargetStatus.Shielded
                : inRange ? TargetStatus.Vulnerable
                : target.Type == TargetType.Bolt && !target.Launched || target.Ahead > _wandRange ? TargetStatus.Warning
                : TargetStatus.Incoming;
        }
    }

    // 2P: 조준점과 급소의 좌우 거리 / 급소 너비 반지름. 1 이하면 맞는다.
    private static float Metric(float x, Target target)
    {
        return Math.Abs(x - target.WeakX) / target.WeakRadiusX;
    }

    // 1P: 띠(화면 폭) 안이면 앞 거리에 비례한 값(가까울수록 작다, 1 미만), 밖이면 무한대
    private float SlashMetric(Target target)
    {
        if (target.WeakX < _bandLeft || target.WeakX > _bandRight) return float.PositiveInfinity;

        return Math.Max(0f, target.Ahead) / (_slashRange + 4f);
    }

    private Target Pick(int player, float x, float y, bool armedOnly)
    {
        Target nearest = null;
        float best = float.PositiveInfinity;
        for (int i = 0; i < Targets.Count; i++)
        {
            Target target = Targets[i];
            if (!target.IsActive || target.Role != player) continue;
            if (armedOnly && (!target.Armed || target.Pending > 0)) continue;

            float score = player == 1 ? Metric(x, target) : SlashMetric(target);
            if (score >= best || score > 1f) continue;

            nearest = target;
            best = score;
        }

        return nearest;
    }

    private void Impact(Target target)
    {
        if (target.Shielded)
        {
            target.Shielded = false;
            target.Role = 0;
            target.Vulnerable = target.Ahead <= _slashRange;
            target.Armed = target.Vulnerable;
            target.Status = target.Vulnerable ? TargetStatus.Vulnerable : TargetStatus.Incoming;
            Position(target);
            Sounds.Add(SoundId.CartShield);
            return;
        }

        Sounds.Add(target.Type == TargetType.Bolt ? SoundId.CartParry : SoundId.CartBreak);
        Bursts.Add(new Burst { X = target.WeakX, Y = target.WeakY, Ahead = target.Ahead });
        target.Status = TargetStatus.Defeated;
        target.Fade = 1f;
        target.Vulnerable = false;
        target.Armed = false;
        if (target.Type != TargetType.Bolt) Breaks++;
    }

    private void AdvanceAttacks(float deltaTime)
    {
        for (int i = 0; i < _strikes.Count; i++)
        {
            Strike strike = _strikes[i];
            strike.Age += deltaTime;
            if (strike.Resolved || strike.Age < Windup) continue;

            strike.Resolved = true;
            Target target = strike.Target;
            if (target != null) target.Pending--;
            if (target != null && target.IsActive && target.Role == 0 && target.Vulnerable && SlashMetric(target) <= 1f) Impact(target);
        }

        for (int i = 0; i < _shots.Count; i++)
        {
            Shot shot = _shots[i];
            shot.Age += deltaTime;
            if (shot.Resolved || shot.Age < shot.Duration) continue;

            shot.Resolved = true;
            Target target = shot.Target;
            if (target != null) target.Pending--;
            if (target != null && target.IsActive && target.Role == 1 && target.Vulnerable && Metric(shot.ToX, target) <= 1.08f) Impact(target);
        }

        _strikes.RemoveAll(strike => strike.Age >= 0.51f);
        _shots.RemoveAll(shot => shot.Age >= shot.Duration + 0.24f);
    }

    private void Shoot(int player, float speed)
    {
        if (_cooldown[player] > 0f) return;

        Reticle reticle = Aim[player];
        Target target = Pick(player, reticle.X, reticle.Y, true);
        if (target != null) target.Pending++;
        _cooldown[player] = player == 1 ? 0.23f : 0.25f;

        if (player == 0)
        {
            _strikes.Add(new Strike { Y = reticle.Y, Target = target });
            Sounds.Add(SoundId.CartSwing);
            return;
        }

        Sounds.Add(SoundId.CartBolt);

        const float FromDepth = 1.6f;
        float depth = target != null ? target.Depth : _wandRange;
        float duration = RuleMath.Clamp((depth - FromDepth) / _velocity, 0.11f, _bucket ? 0.51f : 0.38f);
        _shots.Add(new Shot { Duration = duration, ToX = reticle.X, ToY = reticle.Y, Target = target });
    }

    private void Collisions()
    {
        for (int i = 0; i < Targets.Count; i++)
        {
            Target target = Targets[i];
            if (!target.IsActive || target.Ahead > CartContact || target.Type == TargetType.Bolt && !target.Launched) continue;

            Crashes.Add(new Crash { Type = target.Type, X = target.X, Y = target.Y, Ahead = Math.Max(0f, target.Ahead), Fling = target != _goal });
            if (target == _goal)
            {
                if (target.Blocked) continue;
                target.Blocked = true;
            }
            else
            {
                target.Status = TargetStatus.Hit;
                target.Vulnerable = false;
                target.Armed = false;
                target.Fade = 1f;
            }

            Hits++;
        }
    }

    // 수문장을 쓰러뜨리기 전에는 수문장 바로 앞까지만 갈 수 있다.
    public float Limit(float travel)
    {
        return GoalCleared ? travel : Math.Min(travel, _goal.At - 0.91f);
    }

    // p1.Y, p2.X/Y는 위가 +인 입력값이다. 화면 좌표(아래가 +)로 뒤집어 쓴다.
    public void Step(float deltaTime, float travel, float speed, PlayerInput p1, PlayerInput p2)
    {
        _time += deltaTime;
        _distance = travel;
        for (int i = 0; i < Bursts.Count; i++) Bursts[i].Age += deltaTime;
        Bursts.RemoveAll(burst => burst.Age >= BurstTime);
        for (int i = 0; i < Crashes.Count; i++) Crashes[i].Age += deltaTime;
        Crashes.RemoveAll(crash => crash.Age >= CrashTime);
        UpdateTargets(deltaTime, speed);
        AdvanceAttacks(deltaTime);

        PlayerInput[] inputs = { p1, p2 };
        for (int player = 0; player < 2; player++)
        {
            Reticle reticle = Aim[player];
            PlayerInput input = inputs[player];
            _cooldown[player] = Math.Max(0f, _cooldown[player] - deltaTime);

            // 2P만 좌우로 조준한다. 높이 조준은 없다.
            if (player == 1) reticle.X = RuleMath.Clamp(reticle.X + RuleMath.Clamp(input.X, -1f, 1f) * deltaTime * 0.68f, 0.045f, 0.955f);

            if (input.Action) Shoot(player, speed);

            Target target = Pick(player, reticle.X, reticle.Y, true) ?? Pick(player, reticle.X, reticle.Y, false);
            reticle.Target = target;
            reticle.Ready = target != null && target.Armed;
        }

        Collisions();
    }
}
