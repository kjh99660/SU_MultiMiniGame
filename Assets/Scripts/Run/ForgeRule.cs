using System;
using System.Collections.Generic;

// 대장간 규칙. 프로토타입 HTML의 buildForge를 옮겼다.
// 0 펄펄 대장간: 2P가 화로에서 금빛까지 달구면 1P가 표시된 끝을 친다. 양쪽을 친 뒤 2P가 물통 자리에서 담금질한다.
// 1 함께 담금질: 1P가 쇠를 잡아 압력을 채우면 2P가 신호에 맞춰 담근다.
// 2 공명 세 박자: 정해진 순서대로 두 사람이 번갈아 새긴다.
// 보드 좌표는 프로토타입 그대로(x: 좌우, y: 깊이)이며, 월드에서는 z = DepthCenter - y로 놓는다.
public sealed class ForgeRule : IMinigameRule, IRuleBrief
{
    public const float RoomDuration = 60f;

    // forgeLayout
    private static readonly float[] Stations = { -3.28f, 0f, 3.28f };
    private const float PadRadius = 0.54f;
    private const float HitOffset = 0.81f;
    private const float HearthPadX = 1.72f;
    private const float HearthPadZ = 1.12f;
    private const float BathPadX = 1.72f;
    private const float BathPadZ = 3.94f;
    private const float DepthCenter = 2.5f;

    private static readonly string[] Names = { "펄펄 대장간", "함께 담금질", "공명 세 박자" };
    private static readonly string[] Verbs =
    {
        "2P는 민트색 화로에서 금빛까지 달궈요. 1P는 금색 자리에서 표시된 끝을 쳐요. 반대쪽도 달궈서 친 뒤, 2P가 물통 자리에서 담가요.",
        "쇠를 잡아 신호에 맞춰 담가요.",
        "왼쪽 → 가운데 → 오른쪽을 새겨요."
    };
    private static readonly string[] SwordActions = { "SPACE 표시된 끝 치기", "SPACE 꾹 쇠 고정하기", "SPACE 양끝 새기기" };
    private static readonly string[] WandActions = { "ENTER 꾹 금빛까지 달구고 놓기", "ENTER 신호에 담그기", "ENTER 가운데 새기기" };

    public string Verb => Verbs[_mode];
    public string Sword => "1P   WASD 이동  ·  " + SwordActions[_mode];
    public string Wand => "2P   방향키 이동  ·  " + WandActions[_mode];
    private static readonly int[][] Patterns = { new[] { 0, 0, 1 }, new[] { 0, 1 }, new[] { 0, 1, 0 } };

    private enum Phase
    {
        Heat,
        Overheat,
        Strike,
        Flip,
        Quench,
        Brace,
        Dip,
        Echo
    }

    private readonly int _mode;
    private readonly Random _random;
    private readonly int[] _levels = new int[2];
    private readonly string _blade;
    private readonly string _wand;
    private readonly bool _measured;
    private readonly bool _levering;
    private readonly bool _hitching;
    private readonly float _hotWindow;
    private readonly float _waterWindow;
    private readonly float _clampWindow;
    private readonly float _echoWindow;

    private readonly float[] _ax = new float[2];
    private readonly float[] _ay = new float[2];

    private Phase _phase;
    private int _target;
    private int _firstSide;
    private int _beats;
    private float _heat;
    private float _settle;
    private float _pressure;
    private float _windowLeft;
    private float _flip;
    private float _flash;
    private float _press;
    private bool _prepared;
    private bool _quenchPrimed;
    private string _notice = "";

    public ForgeRule(int mode, RuleContext context)
    {
        _mode = mode < 0 || mode > 2 ? 0 : mode;
        _random = new Random(context.Seed);
        Needed = context.Needed;

        _levels[0] = RuleMath.Level(context.Levels, 0);
        _levels[1] = RuleMath.Level(context.Levels, 1);
        _blade = RuleMath.FormId(context.FormIds, 0);
        _wand = RuleMath.FormId(context.FormIds, 1);
        _measured = _wand == "torch" || _wand == "bucket";
        _levering = _blade == "pickaxe";
        _hitching = _blade == "rope";

        _hotWindow = 3f + _levels[0] * 0.18f;
        _waterWindow = 3.2f + _levels[1] * 0.16f;
        _clampWindow = 2.6f + _levels[1] * 0.16f;
        _echoWindow = 2.35f + Math.Max(_levels[0], _levels[1]) * 0.15f;

        _target = _random.Next(3);
        _firstSide = _mode == 0 ? FirstBend() : -1;
        _ax[0] = Stations[_target] - 1.43f;
        _ay[0] = 2.94f;
        _ax[1] = Stations[_target] + 1.43f;
        _ay[1] = 3.02f;

        Reset(StartPhase(), null);
        if (_mode == 0)
        {
            Pads(out float x0, out float y0, out float x1, out float y1);
            _ax[0] = x0;
            _ay[0] = y0;
            _ax[1] = x1;
            _ay[1] = y1;
        }
    }

    public string Name => "대장간 · " + Names[_mode];
    public float Duration => RoomDuration;
    public int Complete { get; private set; }
    public int Needed { get; private set; }
    public int ActorCount => 2;

    public string Hint
    {
        get
        {
            string count = " (" + Complete + "/" + Needed + ")";
            string side = StrikeSide() < 0 ? "왼쪽" : "오른쪽";
            string notice = string.IsNullOrEmpty(_notice) ? "" : " · " + _notice;
            switch (_phase)
            {
                case Phase.Heat: return "2P 화로 자리에서 금빛까지 달구기" + count + notice;
                case Phase.Overheat: return "너무 뜨거워요. 식는 중" + count;
                case Phase.Strike: return "1P " + side + " 끝 치기 (SPACE)" + count;
                case Phase.Flip: return "칼날 뒤집는 중" + count;
                case Phase.Quench: return "2P 물통 자리에서 담금질 (ENTER)" + count;
                case Phase.Brace: return "1P 고정 자리에서 SPACE 유지" + count + notice;
                case Phase.Dip: return "2P 지금 담그기 (ENTER)" + count;
                default: return (Patterns[_mode][_beats] == 0 ? "1P " + side : "2P 가운데") + " 새기기" + count + notice;
            }
        }
    }

    private Phase StartPhase()
    {
        return _mode == 0 ? Phase.Heat : _mode == 1 ? Phase.Brace : Phase.Echo;
    }

    private int FirstBend()
    {
        return _random.NextDouble() < 0.5 ? -1 : 1;
    }

    private int StrikeSide()
    {
        return _beats == 0 ? _firstSide : -_firstSide;
    }

    private void HeatBand(out float low, out float high)
    {
        float center = _beats == 0 ? 0.57f : 0.72f;
        float half = 0.12f + _levels[1] * 0.012f;
        low = center - half;
        high = center + half;
    }

    private bool InBand()
    {
        HeatBand(out float low, out float high);
        return _heat >= low && _heat <= high;
    }

    // 플레이어 번호 순서의 작업 자리
    private void Pads(out float x0, out float y0, out float x1, out float y1)
    {
        float x = Stations[_target];
        if (_mode == 0)
        {
            bool quench = _phase == Phase.Quench;
            x0 = x + StrikeSide() * HitOffset;
            y0 = 2f;
            x1 = x + (quench ? BathPadX : HearthPadX);
            y1 = quench ? BathPadZ : HearthPadZ;
            return;
        }

        if (_mode == 1)
        {
            x0 = x - 0.9f;
            y0 = 1.93f;
            x1 = x + 0.9f;
            y1 = 1.93f;
            return;
        }

        x0 = x + StrikeSide() * HitOffset;
        y0 = 2f;
        x1 = x + 1.57f;
        y1 = 0.7f;
    }

    private void Near(out bool near0, out bool near1)
    {
        Pads(out float x0, out float y0, out float x1, out float y1);
        float d0 = _blade == "barrel" && _phase == Phase.Strike
            ? RuleMath.Distance((_ax[0] - x0) * 0.72f, _ay[0], 0f, y0)
            : RuleMath.Distance(_ax[0], _ay[0], x0, y0);
        near0 = d0 <= PadRadius;
        near1 = RuleMath.Distance(_ax[1], _ay[1], x1, y1) <= PadRadius;
    }

    private void OpenWindow(Phase phase, float length)
    {
        _phase = phase;
        _windowLeft = length;
    }

    private void Reset(Phase phase, string notice)
    {
        OpenWindow(phase, 0f);
        _heat = _settle = _pressure = _flip = 0f;
        _prepared = false;
        _press = 0f;
        _quenchPrimed = false;
        if (notice != null) _notice = notice;
    }

    private void Finish()
    {
        Complete++;
        _flash = 0.38f;
        _beats = 0;
        _notice = "";
        Reset(StartPhase(), null);
        if (Complete >= Needed) return;

        int previous = _target;
        _target = (previous + (_random.NextDouble() < 0.5 ? 1 : 2)) % 3;
        if (_mode == 0) _firstSide = FirstBend();
    }

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        if (Complete >= Needed) return MinigameResult.Success;

        _flash = Math.Max(0f, _flash - deltaTime);

        // 프로토타입 보드는 위쪽이 -y이므로 입력 Y를 뒤집는다.
        PlayerInput[] inputs = { p1, p2 };
        for (int i = 0; i < 2; i++)
        {
            PlayerInput input = inputs[i];
            input.Y = -input.Y;
            RuleMath.Walk(ref _ax[i], ref _ay[i], input, deltaTime * (4.75f + _levels[i] * 0.19f), -5.48f, 5.48f, 0.55f, 4.48f);
        }

        if (_flash > 0f) return MinigameResult.None;

        Near(out bool near0, out bool near1);
        Phase phase = _phase;
        bool timed = _windowLeft > 0f;
        if (timed) _windowLeft = Math.Max(0f, _windowLeft - deltaTime);

        if (_mode == 0) TickHeatAndStrike(deltaTime, p1, p2, near0, near1, phase);
        else if (_mode == 1) TickBrace(deltaTime, p1, p2, near0, near1, phase);
        else TickEcho(p1, p2, near0, near1, timed);

        return Complete >= Needed ? MinigameResult.Success : MinigameResult.None;
    }

    private void TickHeatAndStrike(float deltaTime, PlayerInput p1, PlayerInput p2, bool near0, bool near1, Phase phase)
    {
        bool seated = _prepared;
        if (phase == Phase.Heat || phase == Phase.Strike)
        {
            if (!near0 || _levering && !p1.Held) _prepared = false;
            if (near0 && (_levering && (p1.Action || p1.Held) || _hitching && phase == Phase.Heat && p1.Action)) _prepared = true;
        }

        if (phase == Phase.Heat)
        {
            HeatBand(out float low, out float high);
            bool adding = near1 && (_measured ? (_wand == "bucket" ? p2.Release : p2.Action) : p2.Held);
            if (adding)
            {
                _settle = 0f;
                _heat = Math.Min(1f, _heat + (_measured ? 0.25f : deltaTime * (0.66f + _levels[1] * 0.05f)));
                if (_heat > high)
                {
                    _phase = Phase.Overheat;
                    _notice = "너무 뜨거워요";
                }
            }
            else if (InBand())
            {
                _settle += deltaTime;
                if (_settle >= 0.17f && near0 && (!_hitching || _prepared)) OpenWindow(Phase.Strike, _hotWindow);
            }
            else
            {
                _settle = 0f;
                if (!_measured) _heat = Math.Max(0f, _heat - deltaTime * 0.13f);
            }
            return;
        }

        if (phase == Phase.Overheat)
        {
            _heat = Math.Max(0f, _heat - deltaTime * 0.52f);
            HeatBand(out float low, out _);
            if (_heat < low)
            {
                if (_measured) _heat = 0f;
                _phase = Phase.Heat;
            }
            return;
        }

        if (phase == Phase.Strike)
        {
            _press = near0 && p1.Held ? _press + deltaTime : 0f;
            bool strike = _levering ? seated && p1.Release
                : _hitching ? seated && p1.Action
                : _blade == "shield" ? _press >= 0.25f
                : p1.Action;

            if (_windowLeft <= 0f)
            {
                Reset(Phase.Heat, "식었어요");
            }
            else if (near0 && strike)
            {
                _beats++;
                Reset(Phase.Flip, null);
                if (_beats == 2) OpenWindow(Phase.Quench, _waterWindow);
                else _flip = 0.43f;
            }
            return;
        }

        if (phase == Phase.Flip)
        {
            _flip = Math.Max(0f, _flip - deltaTime);
            if (_flip <= 0f) Reset(Phase.Heat, null);
            return;
        }

        // Quench
        if (_windowLeft <= 0f)
        {
            _beats = 0;
            Reset(Phase.Heat, "담금질을 놓쳤어요");
            return;
        }

        if (!near1) _quenchPrimed = false;
        if (near1 && p2.Action) _quenchPrimed = true;
        if (near1 && (_wand == "bucket" ? _quenchPrimed && p2.Release : p2.Action)) Finish();
    }

    private void TickBrace(float deltaTime, PlayerInput p1, PlayerInput p2, bool near0, bool near1, Phase phase)
    {
        if (!near0 || !p1.Held)
        {
            Reset(Phase.Brace, null);
        }
        else if (phase == Phase.Brace)
        {
            _pressure = Math.Min(1f, _pressure + deltaTime * (1.72f + _levels[0] * 0.16f));
            if (_pressure >= 1f) OpenWindow(Phase.Dip, _clampWindow);
        }
        else if (_windowLeft <= 0f)
        {
            Reset(Phase.Brace, "담금질을 놓쳤어요");
        }
        else if (near1 && p2.Action)
        {
            Finish();
        }
    }

    private void TickEcho(PlayerInput p1, PlayerInput p2, bool near0, bool near1, bool timed)
    {
        int next = Patterns[_mode][_beats];
        bool near = next == 0 ? near0 : near1;
        bool action = next == 0 ? p1.Action : p2.Action;

        if (timed && _windowLeft <= 0f)
        {
            _beats = 0;
            Reset(Phase.Echo, "박자를 놓쳤어요");
        }
        else if (near && action)
        {
            if (++_beats == Patterns[_mode].Length) Finish();
            else OpenWindow(Phase.Echo, _echoWindow);
        }
    }

    public WorldPosition GetActor(int index)
    {
        return new WorldPosition(_ax[index], 0f, DepthCenter - _ay[index]);
    }

    public void GetMarkers(List<RuleMarker> markers)
    {
        Pads(out float x0, out float y0, out float x1, out float y1);
        Near(out bool near0, out bool near1);

        int lead;
        if (_mode == 0) lead = _phase == Phase.Strike || _phase == Phase.Flip ? 0 : 1;
        else if (_mode == 1) lead = _phase == Phase.Dip ? 1 : 0;
        else lead = Patterns[_mode][_beats];

        markers.Add(new RuleMarker { Position = new WorldPosition(x0, 0f, DepthCenter - y0), Radius = PadRadius, Player = 0, Active = lead == 0 && near0 });
        markers.Add(new RuleMarker { Position = new WorldPosition(x1, 0f, DepthCenter - y1), Radius = PadRadius, Player = 1, Active = lead == 1 && near1 });
    }
}
