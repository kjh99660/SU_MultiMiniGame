using System;
using System.Collections.Generic;

// 지하 감옥 규칙. 프로토타입 HTML의 buildPrison을 옮겼다.
// 열쇠 하나마다 미션 하나를 푼다. 방은 세 미션을 섞은 순서로 열쇠 3개, 결계 구역은 지정 미션부터 2개.
// 0 도깨비 야바위: 유령 다섯 중 열쇠를 든 유령을 쳐서 확인하고, 다섯 번 섞인 뒤 다시 찾아 친다.
// 1 맞물림 금고: 1P가 손잡이를 돌려 금빛 홈에 맞추면, 2P가 민트 구간에서 핀을 꽂는다. 핀 2개
// 2 메아리 종탑: 한 사람이 종 3개를 원하는 순서로 연달아 치면, 순서를 다시 들려준 뒤 짝이 같은 순서로 따라 친다. 2번
//   (프로토타입은 빛난 종 하나를 치고 짝이 같은 음으로 답하는 3번이었으나 개발 담당 지시로 바꿈)
// 보드 좌표는 프로토타입 픽셀(x 153~807, y 218~392)이며, 월드에서는 중앙 기준으로 Scale을 곱하고 y를 뒤집는다.
// 깊이(z)는 DepthStretch배로 늘려 그린다(판정은 보드 좌표 그대로). 탑뷰 카메라에서 유령이 겹쳐 보이지 않게 하려는 것
// 화면: 쇠창살 벽과 횃불, 바닥 경계석, 열쇠 칸, 유령·금고·종탑 오브젝트, 사거리 점, 화살표, 효과(IRuleVisuals)
public sealed class PrisonRule : IMinigameRule, IRuleSounds, IRuleBrief, IRuleVisuals, IRuleCues
{
    public const float RoomDuration = 60f;

    private const float Scale = 0.0125f;
    private const float DepthStretch = 1.5f;
    private const float CenterX = 480f;
    private const float CenterY = 305f;
    private const float Tau = (float)(Math.PI * 2.0);
    private const float PinSweep = 1.4f;
    private const float PinBandLow = 0.42f;
    private const float PinBandHigh = 0.78f;
    private const float PadRadius = 31f;
    private const float FlameTime = 0.22f;
    private const float ShieldTime = 0.28f;
    private const float RollSpeed = 355f;
    private const float BumpRadius = 24f;

    private static readonly float[][] FixedPads = { new[] { 310f, 357f }, new[] { 650f, 357f } };
    private static readonly string[] Missions = { "도깨비 야바위", "맞물림 금고", "메아리 종탑" };
    private static readonly string[] MissionTips =
    {
        "유령을 쳐서 열쇠를 든 유령을 확인해요.\n유령들이 섞인 뒤 그 유령을 다시 찾아 쳐요.",
        "1P가 SPACE를 누르고 있다가 바늘이 금빛 홈에 오면 떼요.\n그다음 2P가 커서가 민트 칸에 들어올 때 ENTER를 눌러요.\n핀 2개를 꽂으면 금고가 열려요.",
        "한 사람이 종 3개를 원하는 순서로 연달아 쳐요.\n그 순서를 다시 들려주면 짝이 똑같은 순서로 따라 쳐요.\n틀리면 순서를 한 번 더 들려주고 처음부터 따라 쳐요.\n두 판 성공하면 열쇠를 얻어요.\n종은 1P가 A·D, 2P가 ←→로 하나씩 옮겨 고르고 SPACE·ENTER로 쳐요."
    };

    // 소개 문구는 한 문장마다 줄을 바꾼다(소개 카드와 ESC 규칙 화면).
    public string Verb => _boss ? MissionTips[_order[0]] : "미션 세 개를 하나씩 풀어 열쇠 3개를 모아요.\n야바위: 유령을 쳐서 열쇠를 든 유령을 확인하고, 섞인 뒤 그 유령을 다시 찾아 쳐요.\n금고: 1P가 SPACE를 누르고 있다가 바늘이 금빛 홈에 오면 떼요.\n그다음 2P가 커서가 민트 칸에 들어올 때 ENTER를 눌러요.\n종탑: 한 사람이 종 3개를 연달아 치면, 짝이 같은 순서로 따라 쳐요.\n종은 1P가 A·D, 2P가 ←→로 하나씩 옮겨 골라요.";
    public string Sword => "1P   WASD 이동  ·  SPACE 행동   (종탑: A·D로 종 고르기)";
    public string Wand => "2P   방향키 이동  ·  ENTER 행동   (종탑: ←→로 종 고르기)";
    private static readonly string[] Tones = { "도", "미", "솔" };

    private enum Phase
    {
        Roam,
        Reveal,
        Shuffle,
        Choose,
        Dial,
        Pin,
        Jam,
        Listen,
        Call,
        Answer
    }

    private sealed class Ghost
    {
        public int Id;
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
    }

    private readonly Random _random;
    private readonly bool _boss;
    private readonly int[] _order;
    private readonly int[] _levels = new int[2];
    private readonly string _blade;
    private readonly string _wand;
    private readonly float[] _reach = new float[2];
    private readonly float _detent;
    private readonly bool _torch;
    private readonly bool _bucket;

    private readonly float[] _ax = { 222f, 738f };
    private readonly float[] _ay = { 370f, 370f };

    private int _target;
    private Phase _phase;
    private float _age;
    private float _flash;
    private float _elapsed;
    private string _message = "";

    // 연출
    private enum FxKind
    {
        Cross,
        Puff,
        Key,
        Sparks,
        Swing
    }

    private struct Effect
    {
        public FxKind Kind;
        public float X;
        public float Y;
        public float Z;
        public int Player;
        public int Tone;
        public float Age;
    }

    private readonly List<Effect> _effects = new List<Effect>();
    private float _clickTravel;
    private readonly List<RuleCue> _cues = new List<RuleCue>();
    // 미션이 시작된 뒤 지난 시간(오브젝트가 바닥에서 솟아오르는 연출)
    private float _missionAge;
    // 마지막으로 유령을 친 사람
    private int _hitter;
    // 종 음파: 친 종 자리(플레이어, 음)와 나이. 짝에게 이어지는 빛줄기
    private int _waveTone = -1;
    private int _wavePlayer;
    private float _waveAge;

    // 야바위
    private readonly Ghost[] _ghosts = new Ghost[5];
    private int _keeper;
    private int _swaps;
    // 섞는 횟수(프로토타입 3번, 개발 담당 지시 2026-12-07로 5번)
    private const int ShuffleSwaps = 5;
    // 섞는 전체 시간은 프로토타입(0.36초 × 3번 = 1.08초) 그대로 두고, 한 번 섞는 시간을 줄인다.
    private const float SwapTime = 0.36f * 3f / ShuffleSwaps;
    private Ghost _swapP;
    private Ghost _swapQ;
    private float _swapPx;
    private float _swapPy;
    private float _swapQx;
    private float _swapQy;
    private int _stopId = -1;
    private float _stopAt;
    private bool _rolling;
    private float _rollDx;
    private float _rollDy;
    private float _rollLeft;

    // 금고
    private int _pins;
    private float _dial;
    private float _notch;
    private bool _turning;
    private float _primed;

    // 종탑
    private int _caller;
    // 종탑 한 판: 먼저 치는 사람이 고른 순서(_sequence), 친 개수, 짝이 맞힌 개수
    private const int BellNotes = 3;
    private const int BellRounds = 2;
    private const float ReplayStep = 0.45f;
    private readonly int[] _sequence = new int[BellNotes];
    private int _played;
    private int _answered;
    private readonly int[] _choice = { 1, 1 };
    private readonly float[] _lastBellX = new float[2];
    private int _hits;
    private float _charge;
    private bool _pressed;
    private bool _bellRolling;
    private float _bellRollLeft;

    public PrisonRule(int mode, RuleContext context)
    {
        _random = new Random(context.Seed);
        _boss = context.Boss;
        Needed = context.Needed;

        int start = mode < 0 || mode > 2 ? 0 : mode;
        List<int> order = new List<int> { 0, 1, 2 };
        if (_boss) order.Remove(start);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            int swap = order[i];
            order[i] = order[j];
            order[j] = swap;
        }

        if (_boss) order.Insert(0, start);
        _order = order.ToArray();

        _levels[0] = RuleMath.Level(context.Levels, 0);
        _levels[1] = RuleMath.Level(context.Levels, 1);
        _blade = RuleMath.FormId(context.FormIds, 0);
        _wand = RuleMath.FormId(context.FormIds, 1);

        float bladeBonus = _blade == "pickaxe" ? 14f : _blade == "rope" ? 39f : _blade == "shield" ? -9f : _blade == "barrel" ? 17f : 0f;
        float wandBonus = _wand == "torch" ? 8f : _wand == "bucket" ? 14f : 0f;
        _reach[0] = 65f + _levels[0] * 3f + bladeBonus;
        _reach[1] = 86f + _levels[1] * 3f + wandBonus;
        _detent = _blade == "rope" ? (float)(Math.PI / 8.0) : _blade == "pickaxe" || _blade == "barrel" ? (float)(Math.PI / 6.0) : 0f;
        _torch = _wand == "torch";
        _bucket = _wand == "bucket";

        Begin(_order[0]);
        // 첫 미션은 소개 카드 동안에도 보이도록 이미 솟아오른 상태
        _missionAge = 10f;
    }

    public string Name => "지하 감옥 · " + (_boss ? Missions[_order[0]] : "열쇠 세 개");
    public float Duration => RoomDuration;
    public int Complete { get; private set; }
    public int Needed { get; private set; }
    public int ActorCount => 2;

    public string Hint
    {
        get
        {
            string count = " (열쇠 " + Complete + "/" + Needed + ")";
            string notice = string.IsNullOrEmpty(_message) ? "" : " · " + _message;
            switch (_phase)
            {
                case Phase.Roam: return "야바위: 아무 유령이나 쳐서(SPACE·ENTER) 열쇠 든 유령 확인" + count + notice;
                case Phase.Reveal: return "야바위: 열쇠 든 유령을 기억해요" + count;
                case Phase.Shuffle: return "야바위: 유령을 눈으로 따라가요" + count;
                case Phase.Choose: return "야바위: 열쇠 든 유령을 찾아 쳐요" + count + notice;
                case Phase.Dial: return "금고: 1P SPACE 꾹 → 바늘이 금빛 홈에 오면 떼기" + count + notice;
                case Phase.Pin: return "금고: 2P 커서가 민트 칸에 올 때 ENTER" + count;
                case Phase.Jam: return "금고: 걸렸어요" + count + notice;
                case Phase.Listen: return "종탑: " + (_caller + 1) + "P가 친 순서를 잘 들어요 (" + SequenceText(BellNotes) + ")" + count;
                case Phase.Call: return "종탑: " + (_caller + 1) + "P가 종 3개를 연달아 치기 " + _played + "/" + BellNotes + " (" + (_caller == 0 ? "A·D로 고르고 SPACE" : "←→로 고르고 ENTER") + ")" + count + notice;
                default: return "종탑: " + (2 - _caller) + "P가 같은 순서로 치기 " + _answered + "/" + BellNotes + " · " + SequenceText(BellNotes) + " (" + (_caller == 1 ? "A·D로 고르고 SPACE" : "←→로 고르고 ENTER") + ")" + count + notice;
            }
        }
    }

    private float RandomFloat()
    {
        return (float)_random.NextDouble();
    }

    private void Begin(int target)
    {
        _missionAge = 0f;
        if (Complete > 0) _cues.Add(RuleCue.Banner(Missions[target] + "!", BannerTone.Normal, 1f));
        _target = target;
        _age = 0f;
        _message = "";
        _pins = 0;
        _dial = 0f;
        _turning = false;
        _primed = 0f;
        _stopId = -1;
        _rolling = false;
        _phase = target == 0 ? Phase.Roam : target == 1 ? Phase.Dial : Phase.Listen;

        if (target == 0)
        {
            _keeper = _random.Next(5);
            for (int id = 0; id < 5; id++)
            {
                float angle = (id + 0.35f + RandomFloat() * 0.32f) * Tau / 5f;
                _ghosts[id] = new Ghost
                {
                    Id = id,
                    X = 200f + id * 140f,
                    Y = 246f + RandomFloat() * 126f,
                    Vx = (float)Math.Cos(angle) * 94f,
                    Vy = (float)Math.Sin(angle) * 65f
                };
            }
        }

        if (target == 1) NextPin();

        if (target == 2)
        {
            _caller = RandomFloat() < 0.5f ? 1 : 0;
            _choice[0] = _choice[1] = 1;
            _hits = 0;
            _charge = 0f;
            _pressed = false;
            _bellRolling = false;
            NextBell();
        }
    }

    private void Feedback(string message)
    {
        _message = message;
    }

    private void Finish()
    {
        WorldPosition focus = Focus();
        _effects.Add(new Effect { Kind = FxKind.Key, X = focus.X, Y = focus.Y, Z = focus.Z, Tone = Complete });
        AddEffect(FxKind.Sparks, focus.X, focus.Y, focus.Z);
        _sounds.Add(SoundId.PrisonKey);
        Complete++;
        _flash = 0.66f;
        _cues.Add(RuleCue.Banner("열쇠 " + Complete + "/" + Needed, BannerTone.Good, 0.9f));
        _cues.Add(RuleCue.Flash(1f, 0.84f, 0.4f, 0.2f, 0.25f));
    }

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        if (Complete >= Needed)
        {
            if (!_boss && _flash > 0f)
            {
                _flash = Math.Max(0f, _flash - deltaTime);
                if (_flash > 0f) return MinigameResult.None;
            }

            return MinigameResult.Success;
        }

        _elapsed += deltaTime;
        _age += deltaTime;
        _missionAge += deltaTime;
        if (_waveTone >= 0)
        {
            _waveAge += deltaTime;
            if (_waveAge >= 0.9f) _waveTone = -1;
        }
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            Effect effect = _effects[i];
            effect.Age += deltaTime;
            if (effect.Age >= EffectTime(effect.Kind)) _effects.RemoveAt(i);
            else _effects[i] = effect;
        }

        // 프로토타입 보드는 아래쪽이 +y이므로 입력 Y를 뒤집는다.
        PlayerInput[] inputs = { p1, p2 };
        inputs[0].Y = -inputs[0].Y;
        inputs[1].Y = -inputs[1].Y;

        bool[] atBells = _target == 2 ? AtPads() : null;
        if (_flash > 0f)
        {
            _flash = Math.Max(0f, _flash - deltaTime);
            if (_flash <= 0f) Begin(_order[Complete % _order.Length]);
        }
        else
        {
            MoveActors(deltaTime, inputs, atBells);
            if (_target == 0) GhostTick(deltaTime, inputs);
            else if (_target == 2) BellTick(deltaTime, inputs, atBells);
            else VaultTick(deltaTime, p1, p2);
        }

        return Complete >= Needed && (_boss || _flash <= 0f) ? MinigameResult.Success : MinigameResult.None;
    }

    private void MoveActors(float deltaTime, PlayerInput[] inputs, bool[] atBells)
    {
        for (int i = 0; i < 2; i++)
        {
            if (i == 0 && _rolling) continue;

            float step = (224f + _levels[i] * 10f) * deltaTime;
            float minX = _target == 0 ? 153f : i == 1 ? 530f : 153f;
            float maxX = _target == 0 ? 807f : i == 1 ? 807f : 430f;
            float home = RuleMath.Clamp(_ax[i], minX, maxX) - _ax[i];
            if (home != 0f)
            {
                PlayerInput pull = new PlayerInput { X = Math.Sign(home) };
                RuleMath.Walk(ref _ax[i], ref _ay[i], pull, Math.Min(step, Math.Abs(home)), 153f, 807f, 218f, 392f);
            }
            else
            {
                PlayerInput input = atBells != null && atBells[i] ? new PlayerInput() : inputs[i];
                RuleMath.Walk(ref _ax[i], ref _ay[i], input, step, minX, maxX, 218f, 392f);
            }
        }
    }

    private bool[] AtPads()
    {
        return new[]
        {
            RuleMath.Distance(_ax[0], _ay[0], FixedPads[0][0], FixedPads[0][1]) <= PadRadius,
            RuleMath.Distance(_ax[1], _ay[1], FixedPads[1][0], FixedPads[1][1]) <= PadRadius
        };
    }

    // ---- 야바위 ----

    private Ghost Nearest(float x, float y)
    {
        Ghost best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < _ghosts.Length; i++)
        {
            float d = RuleMath.Distance(_ghosts[i].X, _ghosts[i].Y, x, y);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = _ghosts[i];
            }
        }

        return best;
    }

    private void StartSwap(bool first)
    {
        int a = first ? _keeper : _random.Next(5);
        int b = (a + 1 + _random.Next(4)) % 5;
        _swapP = _ghosts[a];
        _swapQ = _ghosts[b];
        _swapPx = _swapP.X;
        _swapPy = _swapP.Y;
        _swapQx = _swapQ.X;
        _swapQy = _swapQ.Y;
    }

    private void ResolveGhost(Ghost ghost, Phase phase)
    {
        _rolling = false;
        WorldPosition at = ToWorld(ghost.X, ghost.Y);
        if (phase == Phase.Choose && ghost.Id == _keeper)
        {
            Finish();
        }
        else
        {
            if (phase == Phase.Choose)
            {
                Feedback("다른 유령이에요");
                AddEffect(FxKind.Cross, at.X, 0.95f, at.Z);
                _sounds.Add(SoundId.PrisonMiss);
                _cues.Add(RuleCue.Hurt(_hitter));
            }
            else
            {
                AddEffect(FxKind.Puff, at.X, 0.4f, at.Z);
                _sounds.Add(SoundId.PrisonHit);
                _cues.Add(RuleCue.Act(_hitter));
            }

            _phase = Phase.Reveal;
            _age = 0f;
        }
    }

    private Ghost BarrelContact(float deltaTime, bool action, Ghost nearest)
    {
        if (action && !_rolling)
        {
            float dx = nearest.X - _ax[0];
            float dy = nearest.Y - _ay[0];
            float distance = (float)Math.Sqrt(dx * dx + dy * dy);
            if (distance <= BumpRadius) return nearest;
            if (distance <= _reach[0])
            {
                _rolling = true;
                _rollDx = dx / distance;
                _rollDy = dy / distance;
                _rollLeft = _reach[0];
            }
        }

        if (!_rolling) return null;

        float step = Math.Min(_rollLeft, RollSpeed * deltaTime);
        float x = RuleMath.Clamp(_ax[0] + _rollDx * step, 153f, 807f);
        float y = RuleMath.Clamp(_ay[0] + _rollDy * step, 218f, 392f);
        float length = RuleMath.Distance(x, y, _ax[0], _ay[0]);
        if (length <= 0f)
        {
            _rolling = false;
            return null;
        }

        float ux = (x - _ax[0]) / length;
        float uy = (y - _ay[0]) / length;
        Ghost hit = null;
        float travel = length;
        for (int i = 0; i < _ghosts.Length; i++)
        {
            float gx = _ghosts[i].X - _ax[0];
            float gy = _ghosts[i].Y - _ay[0];
            float along = gx * ux + gy * uy;
            float side = gx * uy - gy * ux;
            if (Math.Abs(side) > BumpRadius) continue;

            float radius = (float)Math.Sqrt(BumpRadius * BumpRadius - side * side);
            float contact = Math.Max(0f, along - radius);
            if (along + radius >= 0f && contact <= travel)
            {
                hit = _ghosts[i];
                travel = contact;
            }
        }

        _ax[0] += ux * travel;
        _ay[0] += uy * travel;
        _rollLeft -= step;
        if (hit != null || _rollLeft <= 0f) _rolling = false;
        return hit;
    }

    private void GhostTick(float deltaTime, PlayerInput[] inputs)
    {
        Phase phase = _phase;
        if (phase == Phase.Reveal)
        {
            if (_age >= 0.68f)
            {
                _phase = Phase.Shuffle;
                _age = 0f;
                _swaps = 0;
                StartSwap(true);
                _sounds.Add(SoundId.PrisonShuffle);
                _cues.Add(RuleCue.Duck(1.4f));
            }
            return;
        }

        if (phase == Phase.Shuffle)
        {
            float t = RuleMath.Clamp01(_age / SwapTime);
            float bow = 27f * (float)Math.Sin(Math.PI * t);
            _swapP.X = _swapPx + (_swapQx - _swapPx) * t;
            _swapP.Y = _swapPy + (_swapQy - _swapPy) * t - bow;
            _swapQ.X = _swapQx + (_swapPx - _swapQx) * t;
            _swapQ.Y = _swapQy + (_swapPy - _swapQy) * t + bow;
            if (t >= 1f)
            {
                _age = 0f;
                if (++_swaps == ShuffleSwaps) _phase = Phase.Choose;
                else
                {
                    StartSwap(false);
                    _sounds.Add(SoundId.PrisonShuffle);
                }
            }
            return;
        }

        float slow = phase == Phase.Choose ? 0.38f : 1f;
        for (int i = 0; i < _ghosts.Length; i++)
        {
            Ghost g = _ghosts[i];
            if (g.Id == _stopId) continue;

            g.X += g.Vx * deltaTime * slow;
            g.Y += g.Vy * deltaTime * slow;
            if (g.X < 177f || g.X > 783f)
            {
                g.Vx = -g.Vx;
                g.X = RuleMath.Clamp(g.X, 177f, 783f);
            }

            if (g.Y < 241f || g.Y > 383f)
            {
                g.Vy = -g.Vy;
                g.Y = RuleMath.Clamp(g.Y, 241f, 383f);
            }
        }

        for (int i = 0; i < _ghosts.Length; i++)
        {
            for (int j = i + 1; j < _ghosts.Length; j++)
            {
                Ghost a = _ghosts[i];
                Ghost b = _ghosts[j];
                float dx = b.X - a.X;
                float dy = b.Y - a.Y;
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d >= 43f) continue;

                float push = (43f - d) * 0.5f;
                float ux = d > 0f ? dx / d : 1f;
                float uy = d > 0f ? dy / d : 0f;
                if (a.Id != _stopId)
                {
                    a.X = RuleMath.Clamp(a.X - push * ux, 177f, 783f);
                    a.Y = RuleMath.Clamp(a.Y - push * uy, 241f, 383f);
                }

                if (b.Id != _stopId)
                {
                    b.X = RuleMath.Clamp(b.X + push * ux, 177f, 783f);
                    b.Y = RuleMath.Clamp(b.Y + push * uy, 241f, 383f);
                }
            }
        }

        if (_stopId >= 0)
        {
            if (_elapsed - _stopAt >= ShieldTime)
            {
                Ghost stopped = _ghosts[_stopId];
                _stopId = -1;
                ResolveGhost(stopped, phase);
            }
            return;
        }

        Ghost[] hits = new Ghost[2];
        for (int i = 0; i < 2; i++)
        {
            Ghost g = Nearest(_ax[i], _ay[i]);
            if (i == 0 && _blade == "barrel")
            {
                hits[i] = BarrelContact(deltaTime, inputs[0].Action, g);
                continue;
            }

            bool pressed = i == 0 && _blade == "rope" ? inputs[i].Release : inputs[i].Action;
            hits[i] = pressed && RuleMath.Distance(g.X, g.Y, _ax[i], _ay[i]) <= _reach[i] ? g : null;
        }

        int scorer = -1;
        if (phase == Phase.Choose)
        {
            for (int i = 0; i < 2; i++)
            {
                if (hits[i] != null && hits[i].Id == _keeper)
                {
                    scorer = i;
                    break;
                }
            }
        }

        int player = scorer >= 0 ? scorer : hits[0] != null ? 0 : hits[1] != null ? 1 : -1;
        if (player < 0) return;
        _hitter = player;

        if (player == 0 && _blade == "shield")
        {
            _stopId = hits[0].Id;
            _stopAt = _elapsed;
        }
        else
        {
            ResolveGhost(hits[player], phase);
        }
    }

    // ---- 금고 ----

    private void NextPin()
    {
        _notch = (_dial + 1.40f + RandomFloat() * 1.32f) % Tau;
    }

    private bool Aligned()
    {
        double delta = Math.Atan2(Math.Sin(_dial - _notch), Math.Cos(_dial - _notch));
        return Math.Abs(delta) <= 0.30;
    }

    private bool PinReady()
    {
        return _phase == Phase.Pin && _age >= PinBandLow * PinSweep && _age <= PinBandHigh * PinSweep;
    }

    private void MissPin(string message)
    {
        _phase = Phase.Jam;
        _age = 0f;
        _dial = (_notch - 0.71f + Tau) % Tau;
        _turning = false;
        Feedback(message);
        AddEffect(FxKind.Cross, VaultX, 2.05f, VaultZ - 0.3f);
        _sounds.Add(SoundId.PrisonJam);
        _cues.Add(RuleCue.Hurt(1));
        _cues.Add(RuleCue.Shake(0.08f, 0.2f));
    }

    private void VaultTick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        bool[] close = AtPads();
        float charge = _primed;
        if (_torch) _primed = close[1] && p2.Held ? Math.Min(1f, charge + deltaTime / FlameTime) : 0f;
        if (_bucket && close[1] && p2.Action && charge <= 0f) _primed = 1f;
        bool pin = close[1] && (_torch ? p2.Release && charge >= 1f : _bucket ? p2.Action && charge >= 1f : p2.Action);

        if (_phase == Phase.Dial)
        {
            bool turning = close[0] && (_blade == "shield" ? (p1.Action ? !_turning : _turning) : _detent <= 0f && p1.Held);
            if (turning)
            {
                float turn = deltaTime * (_blade == "shield" ? 1.32f : 2.04f);
                _dial = (_dial + turn) % Tau;
                _clickTravel += turn;
                if (_clickTravel >= 0.35f)
                {
                    _clickTravel = 0f;
                    _sounds.Add(SoundId.PrisonClick);
                }
            }

            if (_detent > 0f && close[0] && p1.Action)
            {
                _dial = (_dial + _detent) % Tau;
                _sounds.Add(SoundId.PrisonClick);
            }

            if (close[0] && !turning && (_detent > 0f ? p1.Action : _turning) && Aligned())
            {
                _phase = Phase.Pin;
                _age = 0f;
                _message = "";
                _sounds.Add(SoundId.PrisonReady);
                _cues.Add(RuleCue.Act(0));
            }

            _turning = turning;
        }
        else if (_phase == Phase.Jam)
        {
            if (_age >= 0.38f) _phase = Phase.Dial;
        }
        else if (_age >= PinSweep)
        {
            MissPin("핀을 놓쳤어요");
        }
        else if (pin)
        {
            if (_bucket) _primed = 0f;
            if (!PinReady())
            {
                MissPin(_age < PinBandLow * PinSweep ? "아직 일러요" : "핀을 놓쳤어요");
            }
            else if (++_pins == 2)
            {
                Finish();
            }
            else
            {
                AddEffect(FxKind.Sparks, VaultX, PinHeights[0], VaultZ - 0.3f);
                _sounds.Add(SoundId.PrisonPin);
                _cues.Add(RuleCue.Act(1));
                _phase = Phase.Dial;
                NextPin();
            }
        }
    }

    // ---- 종탑 ----

    private readonly List<string> _sounds = new List<string>();
    private int _preview = -1;

    public float Wheels => 0f;

    public void DrainCues(List<RuleCue> cues)
    {
        cues.AddRange(_cues);
        _cues.Clear();
    }

    public void DrainSounds(List<string> sounds)
    {
        sounds.AddRange(_sounds);
        _sounds.Clear();
    }

    // 새 판: 먼저 치는 사람이 종 3개를 고른다.
    private void NextBell()
    {
        _preview = -1;
        _played = 0;
        _answered = 0;
        _phase = Phase.Call;
        _age = 0f;
    }

    // 고른 순서를 "도 → 미 → 솔"처럼
    private string SequenceText(int count)
    {
        string text = "";
        for (int i = 0; i < count && i < _played; i++) text += (i > 0 ? " → " : "") + Tones[_sequence[i]];
        return text;
    }

    // 들려주기(Listen) 중에는 아무도 치지 않는다.
    private int BellTurn()
    {
        return _phase == Phase.Listen ? -1 : _phase == Phase.Call ? _caller : 1 - _caller;
    }

    // 짝이 따라 칠 차례에 다음으로 쳐야 할 종. 먼저 치는 사람은 아무 종이나 친다.
    private bool IsTarget(int tone)
    {
        return _phase == Phase.Answer && _answered < BellNotes && tone == _sequence[_answered];
    }

    // 들려주기에서 지금 울리는 순서(없으면 -1)
    private int ReplayIndex()
    {
        if (_phase != Phase.Listen) return -1;
        int index = (int)Math.Floor((_age - 0.25f) / ReplayStep);
        return index >= 0 && index < BellNotes ? index : -1;
    }

    private void BellTick(float deltaTime, PlayerInput[] inputs, bool[] close)
    {
        int player = BellTurn();
        // 종 고르기: 1P A·D, 2P ←→를 누를 때마다 한 칸씩 옮긴다(양 끝에서 멈춤).
        for (int i = 0; i < 2; i++)
        {
            float x = inputs[i].X;
            bool left = x < -0.25f && _lastBellX[i] >= -0.25f;
            bool right = x > 0.25f && _lastBellX[i] <= 0.25f;
            _lastBellX[i] = x;
            if (!close[i] || _bellRolling && i == player) continue;

            if (left) _choice[i] = Math.Max(0, _choice[i] - 1);
            else if (right) _choice[i] = Math.Min(2, _choice[i] + 1);
        }

        if (player < 0)
        {
            // 들려주기: 먼저 친 사람의 종루에서 고른 순서대로 다시 울린다.
            int replay = ReplayIndex();
            if (replay >= 0 && replay != _preview)
            {
                _preview = replay;
                int note = _sequence[replay];
                _sounds.Add(SoundId.Note(note));
                _effects.Add(new Effect { Kind = FxKind.Swing, Player = _caller, Tone = note });
                _waveTone = note;
                _wavePlayer = _caller;
                _waveAge = 0f;
            }

            if (_age >= 0.25f + ReplayStep * BellNotes + 0.2f)
            {
                _phase = Phase.Answer;
                _age = 0f;
                _preview = -1;
            }
            return;
        }

        if (!close[player]) return;

        PlayerInput input = inputs[player];
        string id = player == 0 ? _blade : _wand;
        bool hit;
        if (id == "rope" || id == "torch" || id == "shield")
        {
            if (input.Action) _pressed = true;
            if (_pressed && input.Held) _charge += deltaTime;
            hit = id == "shield" ? _charge >= 0.25f : input.Release && _pressed && (id == "rope" || _charge >= FlameTime);
            if (!input.Held)
            {
                _charge = 0f;
                _pressed = false;
            }
        }
        else if (id == "bucket")
        {
            hit = input.Action && _charge > 0f;
            if (input.Action) _charge = hit ? 0f : 1f;
        }
        else if (id == "barrel")
        {
            if (input.Action && !_bellRolling)
            {
                _bellRolling = true;
                _bellRollLeft = 0.36f;
            }

            hit = false;
            if (_bellRolling)
            {
                _bellRollLeft -= deltaTime;
                hit = _bellRollLeft <= 0f;
            }
        }
        else
        {
            hit = input.Action;
        }

        if (!hit) return;

        int tone = _choice[player];
        bool call = _phase == Phase.Call;
        bool correct = IsTarget(tone);
        _sounds.Add(SoundId.Note(tone));
        _effects.Add(new Effect { Kind = FxKind.Swing, Player = player, Tone = tone });
        _waveTone = tone;
        _wavePlayer = player;
        _waveAge = 0f;
        _charge = 0f;
        _pressed = false;
        _bellRolling = false;
        _cues.Add(RuleCue.Act(player));
        if (call)
        {
            // 먼저 치는 사람: 아무 종이나 3개. 다 치면 순서를 다시 들려준다.
            _message = "";
            _sequence[_played++] = tone;
            if (_played < BellNotes) return;

            _phase = Phase.Listen;
            _age = 0f;
            _preview = -1;
            return;
        }

        if (!correct)
        {
            // 틀리면 순서를 다시 들려주고 처음부터 따라 친다.
            Feedback("다시! " + SequenceText(BellNotes));
            _sounds.Add(SoundId.PrisonMiss);
            _cues.Add(RuleCue.Hurt(player));
            _answered = 0;
            _phase = Phase.Listen;
            _age = 0f;
            _preview = -1;
            return;
        }

        _message = "";
        if (++_answered < BellNotes) return;

        if (++_hits == BellRounds)
        {
            Finish();
        }
        else
        {
            _cues.Add(RuleCue.Banner("한 판 성공! " + _hits + "/" + BellRounds, BannerTone.Good, 0.9f));
            _caller = 1 - _caller;
            NextBell();
        }
    }

    // ---- 좌표 ----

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
        if (_target == 0)
        {
            for (int i = 0; i < _ghosts.Length; i++)
            {
                Ghost g = _ghosts[i];
                if (g == null) continue;

                bool reveal = _phase == Phase.Reveal && g.Id == _keeper;
                markers.Add(new RuleMarker { Position = ToWorld(g.X, g.Y), Radius = 21f * Scale, Player = -1, Active = reveal });
            }
            return;
        }

        bool[] close = AtPads();
        int lead = _target == 1 ? (_phase == Phase.Pin ? 1 : 0) : BellTurn();
        for (int i = 0; i < 2; i++)
        {
            markers.Add(new RuleMarker { Position = ToWorld(FixedPads[i][0], FixedPads[i][1]), Radius = PadRadius * Scale, Player = i, Active = lead == i && close[i] });
        }

        if (_target == 2)
        {
            // 종 세 개를 플레이어 자리 위쪽에 놓는다. 지금 고른 종은 플레이어 색
            for (int i = 0; i < 2; i++)
            {
                for (int tone = 0; tone < 3; tone++)
                {
                    // 쳐야 할 종은 표시하지 않는다. 지금 고른 종만 플레이어 색으로 크게
                    bool chosen = _choice[i] == tone;
                    markers.Add(new RuleMarker
                    {
                        Position = ToWorld(FixedPads[i][0] + (tone - 1) * 66f, 260f),
                        Radius = (chosen ? 22f : 15f) * Scale,
                        Player = chosen ? i : -1,
                        Active = false
                    });
                }
            }
        }
    }

    // ---- 3D 오브젝트 ----

    // 배치(월드 좌표)
    private const float WallZ = 2.45f;
    private const float CurbX = 4.45f;
    private const float CurbZ = 1.95f;
    private const float VaultX = 0f;
    private const float VaultZ = 0.6f;
    private const float StationGap = 0.95f;
    private const float DialRadius = 0.48f;
    private const float DialTop = 0.93f;
    private const int PinCells = 15;
    private const float BellHang = 1.58f;
    private static readonly float[] PinHeights = { 0.6f, 1.15f };

    // 미션 오브젝트 높이 보정: 시작하면 바닥에서 솟아오르고, 열쇠를 얻으면(다음 미션 전) 가라앉는다.
    private float MissionLift()
    {
        const float Depth = 1.6f;
        if (_flash > 0f) return -Smooth(1f - _flash / 0.66f) * Depth;
        return -(1f - Smooth(Math.Min(1f, _missionAge / 0.45f))) * Depth;
    }

    private static float Smooth(float t)
    {
        t = RuleMath.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float EffectTime(FxKind kind)
    {
        switch (kind)
        {
            case FxKind.Cross: return 0.6f;
            case FxKind.Puff: return 0.5f;
            case FxKind.Key: return 0.66f;
            case FxKind.Sparks: return 0.45f;
            default: return 0.8f;
        }
    }

    private bool KeyFlying(int slot)
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            if (_effects[i].Kind == FxKind.Key && _effects[i].Tone == slot) return true;
        }

        return false;
    }

    private void AddEffect(FxKind kind, float x, float y, float z)
    {
        _effects.Add(new Effect { Kind = kind, X = x, Y = y, Z = z });
    }

    // 열쇠가 튀어나오는 자리: 열쇠 든 유령, 금고, 종루 사이
    private WorldPosition Focus()
    {
        if (_target == 0 && _ghosts[_keeper] != null)
        {
            WorldPosition ghost = ToWorld(_ghosts[_keeper].X, _ghosts[_keeper].Y);
            return new WorldPosition(ghost.X, 0.7f, ghost.Z);
        }

        if (_target == 1) return new WorldPosition(VaultX, 1.9f, VaultZ - 0.3f);
        return new WorldPosition(0f, 1.6f, BellZ());
    }

    private static float BellZ()
    {
        return ToWorld(0f, 260f).Z;
    }

    private static WorldPosition Pad(int player)
    {
        return ToWorld(FixedPads[player][0], FixedPads[player][1]);
    }

    private static void Add(List<RuleVisual> visuals, string model, float x, float y, float z, float scale = 1f, float yaw = 0f, float pitch = 0f)
    {
        visuals.Add(new RuleVisual { Model = model, Position = new WorldPosition(x, y, z), Scale = scale, Yaw = yaw, Pitch = pitch });
    }

    public void GetVisuals(List<RuleVisual> visuals)
    {
        RoomVisuals(visuals);
        if (_flash <= 0f || Complete < Needed)
        {
            if (_target == 0) GhostVisuals(visuals);
            else if (_target == 1) VaultVisuals(visuals);
            else BellVisuals(visuals);
        }

        EffectVisuals(visuals);
    }

    // 쇠창살 벽, 횃불, 바닥 경계석, 열쇠 칸
    private void RoomVisuals(List<RuleVisual> visuals)
    {
        for (int i = 0; i < 4; i++) Add(visuals, "prison_bars", -3f + i * 2f, 0f, WallZ);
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

        for (int i = 0; i < Needed; i++)
        {
            float x = (i - (Needed - 1) * 0.5f) * 0.55f;
            bool owned = i < Complete && !KeyFlying(i);
            Add(visuals, owned ? "prison_key" : "prison_key_slot", x, 1.55f, WallZ - 0.2f, 0.45f, owned ? _elapsed * 120f % 360f : 0f);
        }
    }

    // 섞는 중인 유령의 t 시점 위치(GhostTick의 Shuffle과 같은 식)
    private WorldPosition SwapPosition(bool first, float t)
    {
        t = RuleMath.Clamp01(t);
        float bow = 27f * (float)Math.Sin(Math.PI * t);
        float x = first ? _swapPx + (_swapQx - _swapPx) * t : _swapQx + (_swapPx - _swapQx) * t;
        float y = first ? _swapPy + (_swapQy - _swapPy) * t - bow : _swapQy + (_swapPy - _swapQy) * t + bow;
        return ToWorld(x, y);
    }

    private void GhostVisuals(List<RuleVisual> visuals)
    {
        for (int i = 0; i < _ghosts.Length; i++)
        {
            Ghost g = _ghosts[i];
            if (g == null) continue;

            WorldPosition at = ToWorld(g.X, g.Y);
            float bob = 0.1f + (float)Math.Sin(_elapsed * 3f + g.Id * 1.3f) * 0.06f + MissionLift();
            bool reveal = _phase == Phase.Reveal && g.Id == _keeper;
            float sway = (float)Math.Sin(_elapsed * 2f + g.Id) * 12f;
            Add(visuals, reveal ? "prison_ghost_gold" : "prison_ghost", at.X, bob, at.Z, 1f, sway);
            if (reveal) Add(visuals, "prison_key", at.X, 0.85f + bob, at.Z, 0.4f, _elapsed * 180f % 360f);
        }

        // 섞을 때 두 유령이 지나간 길에 빛 잔상
        if (_phase == Phase.Shuffle && _swapP != null)
        {
            float t = _age / SwapTime;
            for (int k = 1; k <= 4; k++)
            {
                float lag = t - k * 0.09f;
                if (lag <= 0f) continue;
                float size = 1f - k * 0.18f;
                WorldPosition p = SwapPosition(true, lag);
                WorldPosition q = SwapPosition(false, lag);
                Add(visuals, "prison_wisp", p.X, 0.35f, p.Z, size);
                Add(visuals, "prison_wisp", q.X, 0.35f, q.Z, size);
            }
        }

        // 각 사람의 칠 수 있는 거리(보드 좌표의 원이라 월드에서는 깊이 방향으로 늘어난 타원)
        if (_phase == Phase.Roam || _phase == Phase.Choose)
        {
            for (int player = 0; player < 2; player++)
            {
                WorldPosition at = GetActor(player);
                float radius = _reach[player] * Scale;
                for (int k = 0; k < 16; k++)
                {
                    double angle = Math.PI * 2 * k / 16;
                    Add(visuals, "forge_dot_off", at.X + (float)Math.Sin(angle) * radius, 0.03f, at.Z + (float)Math.Cos(angle) * radius * DepthStretch, 0.8f);
                }
            }
        }
    }

    private void VaultVisuals(List<RuleVisual> visuals)
    {
        float rise = MissionLift();
        // 금고 문과 꽂힌 핀
        Add(visuals, "prison_vault", VaultX, rise, VaultZ);
        for (int i = 0; i < _pins && i < PinHeights.Length; i++) Add(visuals, "prison_pin", VaultX, PinHeights[i] + rise, VaultZ - 0.22f);

        // 1P 다이얼: 바늘이 금빛 홈 안에 들어오면 바늘도 금색(지금 떼기)
        WorldPosition pad0 = Pad(0);
        float dialZ = pad0.Z + StationGap;
        Add(visuals, "prison_pedestal", pad0.X, rise, dialZ);
        // 금빛 홈: 맞았다고 보는 범위(±0.3 라디안) 전체를 칠한다. 가운데가 가장 크다.
        for (int k = -2; k <= 2; k++)
        {
            float angle = _notch + k * 0.15f;
            Add(visuals, "prison_notch", pad0.X + (float)Math.Sin(angle) * DialRadius, DialTop + rise, dialZ + (float)Math.Cos(angle) * DialRadius, k == 0 ? 1.25f : 0.8f, angle * 57.2958f);
        }

        bool aligned = Aligned();
        float pop = aligned ? 1.45f + 0.08f * (float)Math.Sin(_elapsed * 16f) : 1.3f;
        Add(visuals, aligned ? "prison_needle_gold" : "prison_needle", pad0.X, DialTop + 0.01f + rise, dialZ, pop, _dial * 57.2958f);

        // 2P 핀 타이밍 막대: 민트 칸이 목표, 커서가 왼쪽에서 오른쪽으로 1.4초 동안 지나간다.
        WorldPosition pad1 = Pad(1);
        float standZ = pad1.Z + StationGap;
        Add(visuals, "prison_stand", pad1.X, rise, standZ);
        int cursor = _phase == Phase.Pin ? (int)Math.Floor(RuleMath.Clamp01(_age / PinSweep) * PinCells) : -1;
        bool jam = _phase == Phase.Jam;
        for (int k = 0; k < PinCells; k++)
        {
            float v = (k + 0.5f) / PinCells;
            bool band = v >= PinBandLow && v <= PinBandHigh;
            string model = jam ? "prison_cell_miss"
                : k == cursor ? (band ? "prison_cell_hit" : "prison_cell_cursor")
                : band ? "prison_cell_band" : "prison_cell_off";
            float lift = k == cursor ? 0.05f : 0f;
            Add(visuals, model, pad1.X - 0.91f + k * 0.13f, 0.86f + lift + rise, standZ);
        }
    }

    private static readonly string[] NoteModels = { "prison_note_0", "prison_note_1", "prison_note_2" };

    // 종탑: 양쪽 종루와 종(도 빨강, 미 노랑, 솔 파랑 보석이 종 위에 달림), 칠 사람이 고른 종 위의 표시,
    // 가운데 위 음표 칸 3개(먼저 친 순서가 차고, 짝이 맞힐 때마다 커짐), 들려주기 때 먼저 친 사람 종이 순서대로 울림
    private void BellVisuals(List<RuleVisual> visuals)
    {
        float bellZ = BellZ();
        float rise = MissionLift();
        int turn = BellTurn();
        int replay = ReplayIndex();
        for (int player = 0; player < 2; player++)
        {
            WorldPosition pad = Pad(player);
            Add(visuals, "prison_belfry", pad.X, rise, bellZ);
            for (int tone = 0; tone < 3; tone++)
            {
                float bx = pad.X + (tone - 1) * 66f * Scale;
                // 금색은 들려주기 때 울리는 종뿐. 따라 칠 때 쳐야 할 종은 알려주지 않는다(듣고 기억해서 친다).
                bool lit = replay >= 0 && player == _caller && _sequence[replay] == tone;
                float swing = 0f;
                for (int i = 0; i < _effects.Count; i++)
                {
                    Effect effect = _effects[i];
                    if (effect.Kind == FxKind.Swing && effect.Player == player && effect.Tone == tone)
                        swing += (float)Math.Sin(effect.Age * 16f) * 32f * (1f - effect.Age / 0.8f);
                }

                // 칠 사람이 지금 고른 종은 조금 커지고 내려온다(화살표 없음). 바닥 원은 플레이어 색
                bool chosen = turn == player && _choice[player] == tone;
                float size = chosen ? 1.18f : 1f;
                float drop = chosen ? -0.08f : 0f;
                Add(visuals, lit ? "prison_bell_gold" : "prison_bell", bx, BellHang + drop + rise, bellZ, size, 0f, swing);
                Add(visuals, NoteModels[tone], bx, BellHang + 0.08f + drop + rise, bellZ - 0.12f, 0.8f, _elapsed * 60f % 360f);
            }
        }

        // 음표 칸: 먼저 친 사람의 순서. 짝이 맞힌 칸은 커지고 위로 뜬다. 판 성공 횟수는 아래 점
        for (int i = 0; i < BellNotes; i++)
        {
            float x = (i - 1) * 0.42f;
            bool filled = i < _played;
            bool answered = _phase == Phase.Answer && i < _answered;
            bool now = replay == i;
            float scale = answered || now ? 1.35f : 1f;
            float lift = answered ? 0.12f : 0f;
            Add(visuals, filled ? NoteModels[_sequence[i]] : "prison_note_empty", x, 1.7f + lift + rise, bellZ, scale * 1.3f, filled ? _elapsed * 90f % 360f : 0f);
        }

        for (int i = 0; i < BellRounds; i++) Add(visuals, i < _hits ? "forge_dot_on" : "forge_dot_off", (i - (BellRounds - 1) * 0.5f) * 0.32f, 1.25f + rise, bellZ, 1.3f);

        // 친 종에서 퍼지는 음파 고리
        if (_waveTone >= 0)
        {
            float wx = Pad(_wavePlayer).X + (_waveTone - 1) * 66f * Scale;
            float radius = 0.25f + _waveAge * 1.3f;
            float size = 1.2f * (1f - _waveAge / 0.9f);
            for (int k = 0; k < 12; k++)
            {
                double angle = Math.PI * 2 * k / 12;
                Add(visuals, "prison_wisp", wx + (float)Math.Sin(angle) * radius, BellHang - 0.3f + rise, bellZ + (float)Math.Cos(angle) * radius, size);
            }
        }

    }

    private void EffectVisuals(List<RuleVisual> visuals)
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            Effect effect = _effects[i];
            float t = effect.Age;
            switch (effect.Kind)
            {
                case FxKind.Cross:
                {
                    float pop = t < 0.1f ? t / 0.1f : 1f;
                    Add(visuals, "prison_cross", effect.X, effect.Y + t * 0.3f, effect.Z, 1.2f * pop);
                    break;
                }
                case FxKind.Puff:
                    for (int k = 0; k < 6; k++)
                    {
                        double angle = k * Math.PI / 3;
                        float r = t * 1.4f;
                        Add(visuals, "prison_wisp", effect.X + (float)Math.Cos(angle) * r, effect.Y + t * 0.5f, effect.Z + (float)Math.Sin(angle) * r, 1.4f - t * 2f);
                    }
                    break;
                case FxKind.Key:
                {
                    // 열쇠 칸까지 포물선으로 날아간다.
                    float k = Smooth(t / 0.66f);
                    float slotX = (effect.Tone - (Needed - 1) * 0.5f) * 0.55f;
                    float x = effect.X + (slotX - effect.X) * k;
                    float y = effect.Y + (1.55f - effect.Y) * k + (float)Math.Sin(Math.PI * k) * 1.2f;
                    float z = effect.Z + (WallZ - 0.2f - effect.Z) * k;
                    Add(visuals, "prison_key", x, y, z, 0.5f - k * 0.05f, t * 720f % 360f);
                    break;
                }
                case FxKind.Sparks:
                    for (int k = 0; k < 10; k++)
                    {
                        double angle = k * 0.628 + 0.2;
                        float up = 2f + (k % 3) * 0.5f;
                        Add(visuals, "forge_spark", effect.X + (float)Math.Cos(angle) * 1.4f * t, Math.Max(0f, effect.Y + up * t - 4.9f * t * t),
                            effect.Z + (float)Math.Sin(angle) * 0.9f * t, Math.Max(0.2f, 1f - t * 1.6f));
                    }
                    break;
            }
        }
    }

    // 야바위: 사거리 안의 가장 가까운 유령까지 화살표(금색 = 지금 치면 맞음). 금고·종탑: 자기 자리로
    public void GetArrows(List<RuleArrow> arrows)
    {
        if (_flash > 0f) return;

        if (_target == 0)
        {
            if (_phase != Phase.Roam && _phase != Phase.Choose) return;

            for (int player = 0; player < 2; player++)
            {
                Ghost g = Nearest(_ax[player], _ay[player]);
                if (g == null || RuleMath.Distance(g.X, g.Y, _ax[player], _ay[player]) > _reach[player]) continue;

                WorldPosition from = GetActor(player);
                WorldPosition to = ToWorld(g.X, g.Y);
                arrows.Add(new RuleArrow { From = new WorldPosition(from.X, 0.12f, from.Z), To = new WorldPosition(to.X, 0.12f, to.Z), Player = player, Ready = true });
            }
            return;
        }

        bool[] close = AtPads();
        for (int player = 0; player < 2; player++)
        {
            if (close[player]) continue;

            WorldPosition from = GetActor(player);
            WorldPosition to = Pad(player);
            arrows.Add(new RuleArrow { From = new WorldPosition(from.X, 0.12f, from.Z), To = new WorldPosition(to.X, 0.12f, to.Z), Player = player, Ready = false });
        }
    }

    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
    }
}

