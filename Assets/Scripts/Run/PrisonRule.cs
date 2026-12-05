using System;
using System.Collections.Generic;

// 지하 감옥 규칙. 프로토타입 HTML의 buildPrison을 옮겼다.
// 열쇠 하나마다 미션 하나를 푼다. 방은 세 미션을 섞은 순서로 열쇠 3개, 결계 구역은 지정 미션부터 2개.
// 0 도깨비 야바위: 유령 다섯 중 열쇠를 든 유령을 쳐서 확인하고, 세 번 섞인 뒤 다시 찾아 친다.
// 1 맞물림 금고: 1P가 손잡이를 돌려 금빛 홈에 맞추면, 2P가 민트 구간에서 핀을 꽂는다. 핀 2개
// 2 메아리 종탑: 빛난 종 둘 중 하나를 치면 짝이 같은 음으로 답한다. 3번
// 보드 좌표는 프로토타입 픽셀(x 153~807, y 218~392)이며, 월드에서는 중앙 기준으로 Scale을 곱하고 y를 뒤집는다.
public sealed class PrisonRule : IMinigameRule, IRuleSounds, IRuleBrief
{
    public const float RoomDuration = 60f;

    private const float Scale = 0.0125f;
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
        "유령을 쳐서 열쇠를 보고, 바뀐 자리를 따라가요.",
        "다이얼을 돌려 금빛 홈에 맞추고, 짝이 핀을 꽂아요.",
        "빛난 종을 하나 치고, 짝이 같은 음으로 답해요."
    };

    public string Verb => _boss ? MissionTips[_order[0]] : "유령, 금고, 종탑에서 열쇠를 하나씩 찾아요.";
    public string Sword => "1P   WASD 이동  ·  SPACE 도구 사용";
    public string Wand => "2P   방향키 이동  ·  ENTER 도구 사용";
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

    // 야바위
    private readonly Ghost[] _ghosts = new Ghost[5];
    private int _keeper;
    private int _swaps;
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
    private readonly int[] _tones = new int[2];
    private readonly int[] _choice = { 1, 1 };
    private int _echo = -1;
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
                case Phase.Roam: return "야바위: 유령을 쳐서 열쇠 든 유령 찾기" + count + notice;
                case Phase.Reveal: return "야바위: 열쇠 든 유령을 기억해요" + count;
                case Phase.Shuffle: return "야바위: 유령을 눈으로 따라가요" + count;
                case Phase.Choose: return "야바위: 열쇠 든 유령을 쳐요" + count + notice;
                case Phase.Dial: return "금고: 1P 손잡이를 돌려 금빛 홈에 맞추기 (SPACE)" + count + notice;
                case Phase.Pin: return "금고: 2P 지금 핀 꽂기 (ENTER)" + count;
                case Phase.Jam: return "금고: 걸렸어요" + count + notice;
                case Phase.Listen: return "종탑: 빛나는 종 " + Tones[_tones[0]] + "·" + Tones[_tones[1]] + count;
                case Phase.Call: return "종탑: " + (_caller + 1) + "P가 " + Tones[_tones[0]] + " 또는 " + Tones[_tones[1]] + " 종 치기 (좌·위·우로 고르기)" + count + notice;
                default: return "종탑: " + (2 - _caller) + "P가 " + Tones[Math.Max(0, _echo)] + " 종으로 답하기" + count + notice;
            }
        }
    }

    private float RandomFloat()
    {
        return (float)_random.NextDouble();
    }

    private void Begin(int target)
    {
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
        Complete++;
        _flash = 0.66f;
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
        if (phase == Phase.Choose && ghost.Id == _keeper)
        {
            Finish();
        }
        else
        {
            if (phase == Phase.Choose) Feedback("다른 유령이에요");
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
            }
            return;
        }

        if (phase == Phase.Shuffle)
        {
            float t = RuleMath.Clamp01(_age / 0.36f);
            float bow = 27f * (float)Math.Sin(Math.PI * t);
            _swapP.X = _swapPx + (_swapQx - _swapPx) * t;
            _swapP.Y = _swapPy + (_swapQy - _swapPy) * t - bow;
            _swapQ.X = _swapQx + (_swapPx - _swapQx) * t;
            _swapQ.Y = _swapQy + (_swapPy - _swapQy) * t + bow;
            if (t >= 1f)
            {
                _age = 0f;
                if (++_swaps == 3) _phase = Phase.Choose;
                else StartSwap(false);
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
            if (turning) _dial = (_dial + deltaTime * (_blade == "shield" ? 1.32f : 2.04f)) % Tau;
            if (_detent > 0f && close[0] && p1.Action) _dial = (_dial + _detent) % Tau;
            if (close[0] && !turning && (_detent > 0f ? p1.Action : _turning) && Aligned())
            {
                _phase = Phase.Pin;
                _age = 0f;
                _message = "";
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
                _phase = Phase.Dial;
                NextPin();
            }
        }
    }

    // ---- 종탑 ----

    private readonly List<string> _sounds = new List<string>();
    private int _preview = -1;

    public float Wheels => 0f;

    public void DrainSounds(List<string> sounds)
    {
        sounds.AddRange(_sounds);
        _sounds.Clear();
    }

    private void NextBell()
    {
        _preview = -1;
        int tone = _random.Next(3);
        _tones[0] = tone;
        _tones[1] = (tone + 1 + _random.Next(2)) % 3;
        _echo = -1;
        _phase = Phase.Listen;
        _age = 0f;
    }

    private int BellTurn()
    {
        return _phase == Phase.Listen ? -1 : _phase == Phase.Call ? _caller : 1 - _caller;
    }

    private bool IsTarget(int tone)
    {
        return _phase == Phase.Answer ? tone == _echo : tone == _tones[0] || tone == _tones[1];
    }

    private void BellTick(float deltaTime, PlayerInput[] inputs, bool[] close)
    {
        int player = BellTurn();
        for (int i = 0; i < 2; i++)
        {
            if (!close[i] || _bellRolling && i == player) continue;

            if (inputs[i].X < -0.25f) _choice[i] = 0;
            else if (inputs[i].X > 0.25f) _choice[i] = 2;
            else if (inputs[i].Y < -0.25f) _choice[i] = 1;
        }

        if (player < 0)
        {
            // 들려주기: 두 종을 차례로 울린다.
            int preview = _age >= 0.26f ? 1 : 0;
            if (preview != _preview)
            {
                _preview = preview;
                _sounds.Add(SoundId.Note(_tones[preview]));
            }

            if (_age >= 0.57f)
            {
                _phase = Phase.Call;
                _age = 0f;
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
        _charge = 0f;
        _pressed = false;
        _bellRolling = false;
        if (!correct)
        {
            Feedback(call ? "빛난 종을 골라요" : Tones[_echo] + " 종으로 답해요");
            return;
        }

        _message = "";
        if (call)
        {
            _echo = tone;
            _phase = Phase.Answer;
        }
        else if (++_hits == 3)
        {
            Finish();
        }
        else
        {
            _caller = 1 - _caller;
            NextBell();
        }
    }

    // ---- 좌표 ----

    private static WorldPosition ToWorld(float x, float y)
    {
        return new WorldPosition((x - CenterX) * Scale, 0f, (CenterY - y) * Scale);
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
            // 종 세 개를 플레이어 자리 위쪽에 놓는다. 쳐야 할 종이 금색, 지금 고른 종은 플레이어 색
            int turn = BellTurn();
            for (int i = 0; i < 2; i++)
            {
                for (int tone = 0; tone < 3; tone++)
                {
                    bool target = turn == i && IsTarget(tone);
                    bool chosen = _choice[i] == tone;
                    markers.Add(new RuleMarker
                    {
                        Position = ToWorld(FixedPads[i][0] + (tone - 1) * 66f, 260f),
                        Radius = (chosen ? 22f : 15f) * Scale,
                        Player = chosen ? i : -1,
                        Active = target
                    });
                }
            }
        }
    }
}
