using System;
using System.Collections.Generic;

// 대장간 규칙. 프로토타입 HTML의 buildForge를 옮겼다.
// 0 펄펄 대장간: 2P가 화로에서 금빛까지 달구면 1P가 표시된 끝을 친다. 양쪽을 친 뒤 2P가 물통 자리에서 담금질한다.
// 1 함께 담금질: 1P가 쇠를 잡아 압력을 채우면 2P가 신호에 맞춰 담근다.
// 2 공명 세 박자: 정해진 순서대로 두 사람이 번갈아 새긴다.
// 보드 좌표는 프로토타입 그대로(x: 좌우, y: 깊이)이며, 월드에서는 z = DepthCenter - y로 놓는다.
// 화면: 작업대마다 화로·물통(모루는 방 프리팹의 PropSpot), 지금 작업대의 칼날(열기에 따라 색), 칠 끝 표시, 열기 게이지,
// 제한 시간 점 고리, 망치·불티·김·연기 효과, 자리로 가야 할 사람의 화살표(IRuleVisuals)
public sealed class ForgeRule : IMinigameRule, IRuleBrief, IRuleSounds, IRuleVisuals, IRuleCues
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

    // 화면 배치(월드 좌표). 모루는 Minigame2 프리팹의 PropSpot_anvil(z 0.5, 높이 1)
    private const float AnvilZ = 0.5f;
    private const float AnvilTop = 1f;
    private const float BladeReach = 0.62f;
    private const float HearthZ = DepthCenter - HearthPadZ + 0.8f;
    private const float BathZ = DepthCenter - BathPadZ - 0.72f;
    private const float FlipTime = 0.43f;
    private const int GaugeCells = 12;
    private const int RingDots = 12;
    private const float RingRadius = 0.78f;
    private const float StrikeEffect = 0.45f;
    private const float SteamEffect = 0.8f;

    private static readonly string[] Names = { "펄펄 대장간", "함께 담금질", "공명 세 박자" };
    private static readonly string[] Verbs =
    {
        "칼날을 달구고 두드린 뒤 담금질하면 한 자루가 완성돼요.\n2P는 화로 앞 민트색 자리에서 ENTER를 꾹 눌러 칼날을 달궈요.\n게이지가 금빛 칸에 들어오면 손을 떼요.\n손을 떼면 게이지가 조금씩 내려가요.\n1P는 칼날 끝 주황색 자리에 서 있다가, 칼날이 금빛이 되면 SPACE로 내리쳐요.\n반대쪽 끝도 같은 방법으로 한 번 더 두드려요.\n마지막으로 2P가 물통 자리에서 ENTER를 누르면 담금질 끝!",
        "1P는 왼쪽 자리에서 SPACE를 꾹 눌러 쇠를 붙잡아요.\n압력 게이지가 가득 차면 2P가 오른쪽 자리에서 제한 시간 안에 ENTER로 담가요.\n1P가 손을 떼면 처음부터 다시 해야 해요.",
        "왼쪽 끝 → 가운데 → 오른쪽 끝 순서로 새겨요.\n양 끝은 1P가 SPACE로, 가운데는 2P가 ENTER로 쳐요.\n박자를 놓치면 처음부터 다시 해요."
    };
    private static readonly string[] SwordActions = { "SPACE 표시된 끝 내리치기", "SPACE 꾹 눌러 쇠 붙잡기", "SPACE 양 끝 새기기" };
    private static readonly string[] WandActions = { "ENTER 꾹 눌러 달구기, 금빛에서 떼기  ·  ENTER 담금질", "ENTER 게이지가 차면 담그기", "ENTER 가운데 새기기" };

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
    // 화로 입력을 끊었을 때 식는 빠르기: 게이지 1초에 2칸(12칸 중). 이전에는 금빛 칸 아래에서만 0.13
    private const float CoolRate = 2f / GaugeCells;
    private float _settle;
    private float _pressure;
    private float _windowLeft;
    private float _flip;
    private float _flash;
    private float _press;
    private bool _prepared;
    private bool _quenchPrimed;
    private string _notice = "";

    // 연출 상태
    private struct Effect
    {
        public bool Steam;
        public float X;
        public float Y;
        public float Z;
        public float Side;
        public float Age;
        // 불티 개수(금빛 구간 한가운데서 칠수록 많다)
        public int Sparks;
    }

    private readonly List<RuleCue> _cues = new List<RuleCue>();
    // 다음 작업대 안내(완성 직후 새 작업대 위 큰 표시) 남은 시간
    private float _guide;
    private const float GuideTime = 1.4f;
    // 완성 칼날 거치대(앞 왼쪽 구석)
    private const float RackX = -4.6f;
    private const float RackZ = -2.55f;

    private readonly List<Effect> _effects = new List<Effect>();
    private readonly List<string> _sounds = new List<string>();
    private bool _heating;
    private float _time;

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
                case Phase.Heat: return "2P 화로에서 ENTER 꾹 → 금빛 칸에서 떼기 · 1P " + side + " 끝 자리에서 대기" + count + notice;
                case Phase.Overheat: return "너무 뜨거워요! 게이지가 내려갈 때까지 식는 중" + count;
                case Phase.Strike: return "금빛! 1P " + side + " 끝을 지금 SPACE로 치기" + count;
                case Phase.Flip: return "칼날 뒤집는 중" + count;
                case Phase.Quench: return "2P 물통 자리로 가서 ENTER로 담금질" + count;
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
        Pads(out float fx0, out float fy0, out float fx1, out float fy1);
        float stationX = Stations[_target];
        if (_mode == 0) AddEffect(true, stationX + BathPadX, 0.45f, BathZ, 0f);
        else if (_mode == 1) AddEffect(true, fx1, 0.3f, DepthCenter - fy1, 0f);
        else AddEffect(true, stationX, AnvilTop, AnvilZ, 0f);
        _sounds.Add(SoundId.ForgeQuench);
        _cues.Add(RuleCue.Act(_mode == 2 ? Patterns[_mode][Math.Max(0, _beats - 1)] : 1));
        Complete++;
        if (Complete < Needed)
        {
            _cues.Add(RuleCue.Banner("한 자루 완성!  " + Complete + "/" + Needed, BannerTone.Good, 1f));
            _cues.Add(RuleCue.Flash(1f, 0.8f, 0.4f, 0.2f, 0.25f));
            _guide = GuideTime;
        }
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

        _time += deltaTime;
        _heating = false;
        _guide = Math.Max(0f, _guide - deltaTime);
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            Effect effect = _effects[i];
            effect.Age += deltaTime;
            if (effect.Age >= (effect.Steam ? SteamEffect : StrikeEffect)) _effects.RemoveAt(i);
            else _effects[i] = effect;
        }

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
            _heating = near1 && (_measured || p2.Held);
            if (adding)
            {
                _settle = 0f;
                _heat = Math.Min(1f, _heat + (_measured ? 0.25f : deltaTime * (0.66f + _levels[1] * 0.05f)));
                if (_heat > high)
                {
                    _phase = Phase.Overheat;
                    _notice = "너무 뜨거워요";
                    _sounds.Add(SoundId.ForgeOverheat);
                    _cues.Add(RuleCue.Hurt(1));
                }
            }
            else if (InBand())
            {
                // 손을 떼면 금빛 칸 안에서도 식는다(개발 담당 지시 2026-12-07). 칸을 벗어나기 전에 1P가 받아야 한다.
                if (!_measured) _heat = Math.Max(0f, _heat - deltaTime * CoolRate);
                _settle += deltaTime;
                if (_settle >= 0.17f && near0 && (!_hitching || _prepared))
                {
                    OpenWindow(Phase.Strike, _hotWindow);
                    _sounds.Add(SoundId.ForgeReady);
                }
            }
            else
            {
                _settle = 0f;
                if (!_measured) _heat = Math.Max(0f, _heat - deltaTime * CoolRate);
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
                _sounds.Add(SoundId.ForgeCool);
                _cues.Add(RuleCue.Hurt(0));
            }
            else if (near0 && strike)
            {
                int side = StrikeSide();
                AddEffect(false, Stations[_target] + side * BladeReach, AnvilTop + 0.05f, AnvilZ, side);
                // 금빛 구간 한가운데서 쳤을수록 불티가 많다(판정과는 상관없음).
                HeatBand(out float bandLow, out float bandHigh);
                float centered = 1f - Math.Min(1f, Math.Abs(_heat - (bandLow + bandHigh) * 0.5f) / Math.Max(0.01f, (bandHigh - bandLow) * 0.5f));
                Effect strikeEffect = _effects[_effects.Count - 1];
                strikeEffect.Sparks = 6 + (int)Math.Round(centered * 12f);
                _effects[_effects.Count - 1] = strikeEffect;
                _sounds.Add(SoundId.ForgeHammer);
                _cues.Add(RuleCue.Act(0));
                _cues.Add(RuleCue.Hitstop(0.05f));
                _cues.Add(RuleCue.Shake(0.06f + centered * 0.06f, 0.15f));
                _beats++;
                Reset(Phase.Flip, null);
                if (_beats == 2) OpenWindow(Phase.Quench, _waterWindow);
                else _flip = FlipTime;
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
            _sounds.Add(SoundId.ForgeCool);
            _cues.Add(RuleCue.Hurt(1));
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
            if (_pressure >= 1f)
            {
                OpenWindow(Phase.Dip, _clampWindow);
                _sounds.Add(SoundId.ForgeReady);
                _cues.Add(RuleCue.Act(0));
            }
        }
        else if (_windowLeft <= 0f)
        {
            Reset(Phase.Brace, "담금질을 놓쳤어요");
            _sounds.Add(SoundId.ForgeCool);
            _cues.Add(RuleCue.Hurt(1));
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
            _cues.Add(RuleCue.Hurt(next));
            Reset(Phase.Echo, "박자를 놓쳤어요");
            _sounds.Add(SoundId.ForgeCool);
        }
        else if (near && action)
        {
            float side = next == 0 ? StrikeSide() : 0f;
            AddEffect(false, Stations[_target] + side * BladeReach, AnvilTop + 0.05f, AnvilZ, side == 0f ? 1f : side);
            _sounds.Add(SoundId.ForgeHammer);
            _cues.Add(RuleCue.Act(next));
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

    // ---- 효과음 ----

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

    // ---- 3D 오브젝트 ----

    private void AddEffect(bool steam, float x, float y, float z, float side)
    {
        _effects.Add(new Effect { Steam = steam, X = x, Y = y, Z = z, Side = side, Age = 0f, Sparks = 10 });
    }

    private static void Add(List<RuleVisual> visuals, string model, float x, float y, float z, float scale = 1f, float yaw = 0f, float pitch = 0f)
    {
        visuals.Add(new RuleVisual { Model = model, Position = new WorldPosition(x, y, z), Scale = scale, Yaw = yaw, Pitch = pitch });
    }

    public void GetVisuals(List<RuleVisual> visuals)
    {
        // 작업대마다 화로와 물통. 지금 작업대 화로는 2P가 달구는 동안 불이 커진다.
        for (int station = 0; station < Stations.Length; station++)
        {
            float sx = Stations[station];
            Add(visuals, "forge_hearth", sx + HearthPadX, 0f, HearthZ);
            Add(visuals, "forge_bath", sx + BathPadX, 0f, BathZ);
            bool roaring = station == _target && (_heating || _phase == Phase.Overheat);
            float flicker = 1f + 0.09f * (float)Math.Sin(_time * 11f + station * 2.1f);
            Add(visuals, "forge_flame", sx + HearthPadX, 0.62f, HearthZ - 0.08f, (roaring ? 1.3f : 0.65f) * flicker, _time * 40f % 360f);
            // 화로 불빛: 달굴수록 밝다.
            Add(visuals, "@light_fire", sx + HearthPadX, 1.1f, HearthZ - 0.6f, (roaring ? 3.2f : 1.4f) * flicker);
        }

        // 완성한 칼날 거치대
        Add(visuals, "forge_rack", RackX, 0f, RackZ);
        for (int i = 0; i < Complete && i < 3; i++) Add(visuals, "forge_blade_done", RackX - 0.5f + i * 0.5f, 0.16f, RackZ);

        float x = Stations[_target];
        // 다음 작업대 안내: 새 작업대 위에 큰 표시가 내려앉는다.
        if (_guide > 0f)
        {
            float k = _guide / GuideTime;
            Add(visuals, "forge_mark", x, AnvilTop + 0.4f + k * 1.4f, AnvilZ, 1.6f + k, _time * 200f % 360f);
        }

        BladeVisual(visuals, x);
        MarkVisual(visuals, x);
        GaugeVisual(visuals, x);
        RingVisual(visuals);
        EffectVisuals(visuals);
    }

    private string BladeModel()
    {
        if (_mode == 0)
        {
            if (_phase == Phase.Overheat) return "forge_blade_over";
            if (_phase == Phase.Strike || _phase == Phase.Flip) return "forge_blade_gold";
            if (_phase == Phase.Quench) return "forge_blade_hot";
            HeatBand(out float low, out float high);
            if (_heat > high) return "forge_blade_over";
            if (_heat >= low) return "forge_blade_gold";
            return _heat < 0.22f ? "forge_blade_cold" : "forge_blade_warm";
        }

        if (_mode == 1) return _phase == Phase.Dip ? "forge_blade_gold" : _pressure > 0.5f ? "forge_blade_hot" : "forge_blade_warm";
        return _beats == 0 ? "forge_blade_hot" : "forge_blade_gold";
    }

    // 칼날: 보통은 모루 위, 담금질 차례에는 물통 위에 떠 있다. 한쪽을 치면 뒤집힌다.
    private void BladeVisual(List<RuleVisual> visuals, float x)
    {
        string model = BladeModel();
        float bob = (float)Math.Sin(_time * 4f) * 0.06f;
        if (_mode == 0 && _phase == Phase.Quench)
        {
            Add(visuals, model, x + BathPadX, 0.95f + bob, BathZ, 1f, _time * 30f % 360f);
            return;
        }

        float yaw = _mode == 0 && _beats == 1 ? 180f : 0f;
        if (_phase == Phase.Flip) yaw = 180f * (1f - _flip / FlipTime);
        float lift = _phase == Phase.Flip ? (float)Math.Sin(Math.PI * (1f - _flip / FlipTime)) * 0.35f : 0f;
        Add(visuals, model, x, AnvilTop + 0.01f + lift, AnvilZ, 1f, yaw);
    }

    // 칠 자리 위의 금색 표시. 1P가 칠 끝(공명은 2P가 칠 가운데)
    private void MarkVisual(List<RuleVisual> visuals, float x)
    {
        float bob = (float)Math.Sin(_time * 5f) * 0.08f;
        float markX;
        float scale = 1f;
        if (_mode == 0)
        {
            if (_phase != Phase.Heat && _phase != Phase.Overheat && _phase != Phase.Strike) return;
            markX = x + StrikeSide() * BladeReach;
            if (_phase == Phase.Strike) scale = 1.35f + (float)Math.Sin(_time * 14f) * 0.1f;
        }
        else if (_mode == 2)
        {
            markX = Patterns[_mode][_beats] == 0 ? x + StrikeSide() * BladeReach : x;
            if (_windowLeft > 0f) scale = 1.3f;
        }
        else
        {
            return;
        }

        Add(visuals, "forge_mark", markX, AnvilTop + 0.3f + bob, AnvilZ, scale, _time * 90f % 360f);
    }

    // 열기 게이지(대장간) 또는 압력 게이지(함께 담금질). 아래부터 칸이 차고, 금빛 칸이 목표
    private void GaugeVisual(List<RuleVisual> visuals, float x)
    {
        float value;
        float low;
        float high;
        float gx;
        float gz;
        bool over = false;
        if (_mode == 0)
        {
            if (_phase != Phase.Heat && _phase != Phase.Overheat && _phase != Phase.Strike) return;
            value = _heat;
            HeatBand(out low, out high);
            over = _phase == Phase.Overheat;
            gx = x + HearthPadX + 0.82f;
            gz = DepthCenter - HearthPadZ;
        }
        else if (_mode == 1)
        {
            value = _phase == Phase.Dip ? 1f : _pressure;
            low = 0.92f;
            high = 1.01f;
            Pads(out float x0, out float y0, out _, out _);
            gx = x0 - 0.75f;
            gz = DepthCenter - y0;
        }
        else
        {
            return;
        }

        for (int k = 0; k < GaugeCells; k++)
        {
            float v = (k + 0.5f) / GaugeCells;
            bool band = v >= low && v <= high;
            bool filled = v <= value;
            string model = over ? (filled ? "forge_seg_over" : "forge_seg_off")
                : filled ? (band ? "forge_seg_bandon" : v > high ? "forge_seg_over" : "forge_seg_heat")
                : band ? "forge_seg_band" : "forge_seg_off";
            Add(visuals, model, gx, 0.2f + k * 0.13f, gz);
        }
    }

    // 제한 시간이 있는 차례: 해야 할 사람의 자리 둘레 점이 남은 시간만큼 켜져 있다.
    private void RingVisual(List<RuleVisual> visuals)
    {
        if (_windowLeft <= 0f) return;

        Pads(out float x0, out float y0, out float x1, out float y1);
        float length;
        bool first;
        switch (_phase)
        {
            case Phase.Strike: length = _hotWindow; first = true; break;
            case Phase.Quench: length = _waterWindow; first = false; break;
            case Phase.Dip: length = _clampWindow; first = false; break;
            case Phase.Echo: length = _echoWindow; first = Patterns[_mode][_beats] == 0; break;
            default: return;
        }

        float px = first ? x0 : x1;
        float pz = DepthCenter - (first ? y0 : y1);
        int lit = (int)Math.Ceiling(_windowLeft / Math.Max(0.01f, length) * RingDots);
        for (int i = 0; i < RingDots; i++)
        {
            double angle = Math.PI * 2 * i / RingDots;
            Add(visuals, i < lit ? "forge_dot_on" : "forge_dot_off",
                px + (float)Math.Sin(angle) * RingRadius, 0.04f, pz + (float)Math.Cos(angle) * RingRadius);
        }
    }

    // 망치·불티(치기), 김(담금질), 연기(과열)
    private void EffectVisuals(List<RuleVisual> visuals)
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            Effect effect = _effects[i];
            float t = effect.Age;
            if (effect.Steam)
            {
                for (int k = 0; k < 6; k++)
                {
                    float rise = t * (1.2f + (k % 3) * 0.3f);
                    float grow = (0.8f + t * 1.8f) * (1f - t / SteamEffect * 0.6f);
                    Add(visuals, "forge_steam", effect.X + (k - 2.5f) * 0.16f, effect.Y + rise, effect.Z + (k % 2 == 0 ? 0.1f : -0.1f), grow, k * 50f);
                }
                continue;
            }

            float side = effect.Side == 0f ? 1f : effect.Side;
            if (t < 0.32f)
            {
                float swing = t < 0.1f ? 15f + 80f * t / 0.1f : 95f;
                Add(visuals, "forge_hammer", effect.X + side * 0.5f, effect.Y, effect.Z, 0.55f, 90f, -side * swing);
            }

            int sparks = Math.Max(1, effect.Sparks);
            for (int k = 0; k < sparks; k++)
            {
                double angle = k * (Math.PI * 2 / sparks) + 0.3;
                float up = 2.2f + (k % 3) * 0.5f;
                float sx = effect.X + (float)Math.Cos(angle) * 1.6f * t;
                float sy = effect.Y + up * t - 4.9f * t * t;
                float sz = effect.Z + (float)Math.Sin(angle) * 1.0f * t;
                Add(visuals, "forge_spark", sx, Math.Max(0f, sy), sz, Math.Max(0.2f, 1f - t * 1.6f));
            }
        }

        if (_mode == 0 && _phase == Phase.Overheat)
        {
            float hx = Stations[_target] + HearthPadX;
            for (int k = 0; k < 4; k++)
            {
                float cycle = (_time * 0.9f + k * 0.25f) % 1f;
                Add(visuals, "forge_smoke", hx + (k - 1.5f) * 0.12f, 1.2f + cycle * 1.4f, HearthZ - 0.1f, 0.6f + cycle * 1.4f, k * 70f);
            }
        }
    }

    // 지금 자리에 있어야 하는데 없는 사람에게 자리까지 화살표
    public void GetArrows(List<RuleArrow> arrows)
    {
        if (_flash > 0f) return;

        Pads(out float x0, out float y0, out float x1, out float y1);
        Near(out bool near0, out bool near1);
        bool need0;
        bool need1;
        switch (_phase)
        {
            case Phase.Heat:
            case Phase.Overheat:
            case Phase.Brace:
            case Phase.Dip:
                need0 = need1 = true;
                break;
            case Phase.Strike:
            case Phase.Flip:
                need0 = true;
                need1 = false;
                break;
            case Phase.Quench:
                need0 = false;
                need1 = true;
                break;
            default:
                need0 = Patterns[_mode][_beats] == 0;
                need1 = !need0;
                break;
        }

        if (need0 && !near0) arrows.Add(Arrow(0, x0, y0));
        if (need1 && !near1) arrows.Add(Arrow(1, x1, y1));
    }

    private RuleArrow Arrow(int player, float padX, float padY)
    {
        return new RuleArrow
        {
            From = new WorldPosition(_ax[player], 0.12f, DepthCenter - _ay[player]),
            To = new WorldPosition(padX, 0.12f, DepthCenter - padY),
            Player = player,
            Ready = false
        };
    }

    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
    }
}

