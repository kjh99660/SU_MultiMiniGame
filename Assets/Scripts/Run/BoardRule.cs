using System;
using System.Collections.Generic;
using CoopHell;
using Point = CoopHell.Match.Point;

// 변신 관문(분기판) 10종 화면. 판정은 기획 패키지의 CoopHell.Match(branch-minigames.js)가 하고,
// 이 클래스는 그 상태를 읽어 배경, 소품, 표식과 안내 문구를 만든다(2026-12-12 기획 패키지 채택).
// 보는 방식은 패키지의 ArcadePlaytest(Draw, DrawBoard)를 옮겼다.
// 좌표: 판정의 논리 화면 960 × 540(오른쪽·아래가 양수)을 바닥 XZ로 바꾼다.
//  x = (px − 480) × Unit, z = (315 − py) × Unit. 패키지 모델(ch_*)은 50px = 1이라 ModelScale(Unit × 50)로 줄여 그린다.
public sealed class BoardRule : IMinigameRule, IRuleBrief, IRuleSounds, IRuleVisuals, IRuleCues, IRuleForms, IRuleCamera
{
    private const float Unit = 0.0125f;
    private const float ModelScale = Unit * 50f;
    private const float OriginX = 480f;
    private const float OriginY = 315f;

    private readonly Match _match;
    private readonly string _id;
    private readonly bool _boss;
    private readonly List<RuleCue> _cues = new List<RuleCue>();
    private float _clock;
    private int _lastComplete;

    public Match Match => _match;
    public string Id => _id;

    public BoardRule(Match match, bool boss)
    {
        _match = match;
        _id = match.Board.id;
        _boss = boss;
    }

    public string Name => _match.Board.title;
    public float Duration => (float)_match.TimeLeft;
    public int Complete => _match.Complete;
    public int Needed => _match.Needed;
    public int ActorCount => 2;

    // 소개 카드: 한 줄 목표와 좌석별 동사(rules.json boards.roles)
    public string Verb => _match.Board.objective;
    public string Sword => "1P   " + Keys(0);
    public string Wand => "2P   " + Keys(1);

    private string Keys(int seat)
    {
        Board board = _match.Board;
        for (int i = 0; i < board.roles.Length; i++)
        {
            Roles row = board.roles[i];
            if (row.left == _match.Form(0) && row.right == _match.Form(1) && row.keys != null && seat < row.keys.Length) return row.keys[seat];
        }

        return seat == 0 ? "WASD + SPACE" : "방향키 + ENTER";
    }

    public void SetForms(string[] formIds)
    {
    }

    public bool HoldsTurn => false;

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        return MinigameResult.None;
    }

    public void Sync(float deltaTime)
    {
        _clock += deltaTime;
        if (_match.Complete > _lastComplete)
        {
            _lastComplete = _match.Complete;
            _cues.Add(RuleCue.Act(0));
            _cues.Add(RuleCue.Act(1));
            _cues.Add(RuleCue.Flash(1f, 0.86f, 0.45f, 0.3f, 0.25f));
        }
    }

    // ---- 카메라(패키지 ArcadePlaytest.Open을 같은 비율로 줄임). 결계 구역은 맵 기본 카메라 ----

    public bool OverridePose => !_boss;
    public WorldPosition Eye => new WorldPosition(0f, 14.15f * ModelScale, -16.4f * ModelScale);
    public WorldPosition Target => new WorldPosition(0f, 0.48f * ModelScale, 0.05f * ModelScale);
    public float Fov => 28.6f;

    public float Wheels => 0f;

    public void DrainSounds(List<string> sounds)
    {
    }

    public void DrainCues(List<RuleCue> cues)
    {
        cues.AddRange(_cues);
        _cues.Clear();
    }

    private static WorldPosition At(double x, double y, float h = 0f)
    {
        return new WorldPosition(((float)x - OriginX) * Unit, h * ModelScale, (OriginY - (float)y) * Unit);
    }

    private static WorldPosition At(Point p, float h = 0f)
    {
        return At(p.X, p.Y, h);
    }

    public WorldPosition GetActor(int index)
    {
        Seat seat = index == 0 ? _match.First : _match.Second;
        float jump = _match.Flash > 0 ? 0.44f * Math.Abs((float)Math.Sin(_match.Flash * 4.5f)) : 0f;
        if (_id == "sledGale")
        {
            Match.SledState s = _match.Sled;
            Point dir = new Point(Math.Cos(s.Heading), Math.Sin(s.Heading));
            return At(index == 0 ? s.At + dir * 24 : s.At - dir * 24, 0.23f);
        }

        return At(seat.X, seat.Y, 0.04f + jump);
    }

    public void GetMarkers(List<RuleMarker> markers)
    {
    }

    private static void Add(List<RuleVisual> visuals, string model, WorldPosition at, float scale = 1f, float yaw = 0f, float pitch = 0f)
    {
        visuals.Add(new RuleVisual { Model = model, Position = at, Scale = scale * ModelScale, Yaw = yaw, Pitch = pitch });
    }

    // 고리(원판 표식): 패키지 prop_hoop(반지름 0.8)
    private static void Ring(List<RuleVisual> visuals, WorldPosition at, float radius)
    {
        Add(visuals, "ch_prop_hoop", at, radius / 0.8f);
    }

    // 두 점 사이 줄(빛줄기, 밧줄). 작은 구슬을 늘어놓는다.
    private static void Stroke(List<RuleVisual> visuals, WorldPosition from, WorldPosition to, string model, float size, float step = 0.35f)
    {
        float dx = to.X - from.X;
        float dy = to.Y - from.Y;
        float dz = to.Z - from.Z;
        float length = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        int count = Math.Max(1, (int)(length / step));
        for (int k = 0; k <= count; k++)
        {
            float t = (float)k / count;
            visuals.Add(new RuleVisual { Model = model, Position = new WorldPosition(from.X + dx * t, from.Y + dy * t, from.Z + dz * t), Scale = size });
        }
    }

    public void GetVisuals(List<RuleVisual> visuals)
    {
        Add(visuals, "ch_backdrop_" + _id, new WorldPosition(0f, 0f, 0f));
        float pulse = 1f + 0.09f * (float)Math.Sin(_clock * 6.28f);
        Point p = new Point(_match.First.X, _match.First.Y);
        Point q = new Point(_match.Second.X, _match.Second.Y);
        switch (_id)
        {
            case "magnetCrane": DrawCrane(visuals); break;
            case "ghostDrum": DrawDrum(visuals); break;
            case "duckParade": DrawDuck(visuals); break;
            case "cakeFlight": DrawCake(visuals); break;
            case "lanternLabyrinth": DrawLantern(visuals, p, q, pulse); break;
            case "steamSluice": DrawWater(visuals, p, q, pulse); break;
            case "shieldVolley": DrawVolley(visuals, p, pulse); break;
            case "sledGale": DrawSled(visuals, pulse); break;
            case "barrelBlast": DrawBarrel(visuals, p, pulse); break;
            case "ghostTether": DrawTether(visuals, p, q, pulse); break;
        }
    }

    private void DrawCrane(List<RuleVisual> visuals)
    {
        Match.CraneState c = _match.Crane;
        Add(visuals, "ch_plate", At(c.Goal, 372), c.Nest ? 1.12f : 1f);
        Add(visuals, "ch_chick", At(c.X, c.Y, c.Carry ? 0.5f : 0.18f), 1.21f, 180f);
    }

    private void DrawDrum(List<RuleVisual> visuals)
    {
        Match.DrumState d = _match.Drum;
        Add(visuals, "ch_prop_mallet", At(d.Mallet, 315, 0.72f));
        // 힘 게이지: 금빛 구슬 줄(준비되면 금빛, 아니면 빨강)
        bool ready = d.Power >= StoryFlow.Rules.tuning.ghostDrum.windup;
        int dots = (int)Math.Round(d.Power * 10);
        for (int k = 0; k < dots; k++) visuals.Add(new RuleVisual { Model = ready ? "forge_dot_on" : "forge_dot_off", Position = new WorldPosition(-1.65f * ModelScale + k * 0.18f, 0.06f, -1.5f * ModelScale), Scale = 1f });
        Add(visuals, "ch_prop_hoop", At(618, 320, 0.72f), _match.StrikeNow ? 1.1f : 0.93f, 0f, 65f);
        for (int i = 0; i < 3; i++)
        {
            float lift = i < _match.Complete ? 1.34f : 0.56f;
            visuals.Add(new RuleVisual { Model = "ch_prop_ghost", Position = new WorldPosition((i - 1) * 2.8f * ModelScale, lift * ModelScale, 1.85f * ModelScale), Scale = 0.81f * ModelScale });
        }
    }

    private void DrawDuck(List<RuleVisual> visuals)
    {
        Match.DuckState u = _match.Duck;
        float jump = _match.Flash > 0 ? 0.44f * Math.Abs((float)Math.Sin(_match.Flash * 4.5f)) : 0f;
        Add(visuals, "ch_plate", At(u.Goal, 332));
        Add(visuals, "ch_duck", At(u.Goal, 332, 0.2f + jump), 1.23f, 180f);
        if (u.Open) Ring(visuals, At(_match.Second.X, 395), u.Dry ? 1.6f : 1.3f);
    }

    private void DrawCake(List<RuleVisual> visuals)
    {
        Match.CakeState c = _match.Cake;
        Add(visuals, "ch_plate", At(c.Goal, 364));
        float air = 0.27f + 1.89f * (float)Math.Sin(c.Air * Math.PI);
        Add(visuals, "ch_prop_pancake", At(c.X, c.Y, air), 1f, 0f, 360f * Math.Min(1f, (float)c.Air / 0.55f));
    }

    private void DrawLantern(List<RuleVisual> visuals, Point p, Point q, float pulse)
    {
        Match.LanternState l = _match.Lantern;
        if (l.On)
        {
            double angle = Math.Atan2(l.Direction.Y, l.Direction.X);
            for (int i = -1; i <= 1; i++)
            {
                Point ray = new Point(Math.Cos(angle + 0.5 * i), Math.Sin(angle + 0.5 * i));
                Stroke(visuals, At(q, 0.5f), At(q + ray * 300, 0.5f), "ov_orb", i == 0 ? 0.9f : 0.55f, 0.5f);
            }
        }

        for (int i = 0; i < l.Cores.Count; i++)
        {
            Match.Core c = l.Cores[i];
            if (c.Cut) continue;
            Add(visuals, c.Lit ? "ch_prop_crystal" : "ch_prop_ghost", At(c.At, 0.83f * pulse), c.Lit ? 1.18f : 1f);
            Ring(visuals, At(c.At), c.Lit ? 1.78f : 0.84f);
        }
    }

    private void DrawWater(List<RuleVisual> visuals, Point p, Point q, float pulse)
    {
        Match.SluiceState s = _match.Sluice;
        for (int i = 0; i < s.Bolts.Count; i++)
        {
            Match.WaterBolt bolt = s.Bolts[i];
            if (bolt.Cut) continue;
            bool blue = bolt.Cold(_match.Elapsed);
            WorldPosition top = At(bolt.X, 182, 0.81f * pulse);
            Add(visuals, "ch_prop_crystal", top, 1.18f);
            if (!blue) Add(visuals, "forge_flame", At(bolt.X, 182, 0.3f), 1f / ModelScale * 0.5f, _clock * 90f % 360f);
            else Add(visuals, "forge_steam", At(bolt.X, 182, 1.2f), 1f / ModelScale);
            Ring(visuals, At(bolt.X, 415), Math.Abs(q.X - bolt.X) <= 60 ? 1.6f : 1.4f);
        }

        if (s.Charge > 0) Stroke(visuals, At(q, 0.47f), At(q + new Point(0, -185 * s.Charge), 0.65f), "forge_steam", 0.6f, 0.4f);
    }

    private void DrawVolley(List<RuleVisual> visuals, Point p, float pulse)
    {
        Match.ShieldState v = _match.Volley;
        for (int i = 0; i < v.Turrets.Count; i++)
        {
            Match.Turret eye = v.Turrets[i];
            if (eye.DownAt.HasValue) continue;
            Add(visuals, "ch_prop_eye", At(eye.At), 1f, 90f * eye.Wall);
            bool firing = eye.Phase == Match.EyePhase.Fire;
            WorldPosition eyeAt = At(eye.At, 1.37f);
            eyeAt = new WorldPosition(eyeAt.X - eye.Wall * 0.73f * ModelScale, eyeAt.Y, eyeAt.Z);
            visuals.Add(new RuleVisual { Model = i != v.Active ? "prison_rune_locked" : firing ? "forge_dot_on" : "forge_dot_off", Position = eyeAt, Scale = 1.4f });
            if (i == v.Active && eye.Phase != Match.EyePhase.Closed) Stroke(visuals, eyeAt, At(p, 0.83f), firing ? "forge_spark" : "forge_dot_off", firing ? 1f : 0.5f, 0.3f);
        }

        Ring(visuals, At(v.Shelter), 1.26f * pulse);
        if (v.Covering) Ring(visuals, At(p, 0.11f), 1.52f);
    }

    private void DrawSled(List<RuleVisual> visuals, float pulse)
    {
        Match.SledState s = _match.Sled;
        Add(visuals, "ch_prop_sled", At(s.At, 0.01f), 1f, -(float)s.Heading * 57.29578f + 90f);
        Point dir = new Point(Math.Cos(s.Heading), Math.Sin(s.Heading));
        for (int i = 0; i < s.Pillars.Count; i++) Add(visuals, "ch_prop_crystal", At(s.Pillars[i], 0.98f), 1.92f);
        for (int i = s.Next; i < s.Rings.Count; i++) Ring(visuals, At(s.Rings[i]), i == s.Next ? pulse : 1f);
        if (s.HazardY.HasValue) Add(visuals, "ch_prop_imp", At(480, s.HazardY.Value, 0.81f));
        Stroke(visuals, At(s.At, 0.19f), At(s.At + dir * 125, 0.19f), s.Braking ? "forge_dot_off" : "forge_dot_on", 0.8f, 0.3f);
        Stroke(visuals, At(s.At, 0.1f), At(s.Target, 0.1f), "prison_trail_wand", 0.7f, 0.3f);
    }

    private void DrawBarrel(List<RuleVisual> visuals, Point p, float pulse)
    {
        Match.BarrelState b = _match.Barrel;
        for (int i = 0; i < 3; i++)
        {
            if (b.Broken[i]) continue;
            WorldPosition at = At(250 + 230 * i, 172, 0f);
            visuals.Add(new RuleVisual { Model = i == b.Target ? "prison_bars" : "prison_curb", Position = at, Scale = i == b.Target ? 0.9f : 1.2f });
            if (i == b.Target) Add(visuals, "@light_fire", At(250 + 230 * i, 172, 2f), 1.6f / ModelScale);
        }

        if (b.Guard != null) visuals.Add(new RuleVisual { Model = "prison_curb", Position = At(b.Guard.X, 265, 0.31f), Scale = 2.2f });
        if (b.Lit) Ring(visuals, At(p), 1.3f * pulse);
        if (b.Lit) Add(visuals, "forge_flame", At(p, 1.3f), 0.5f / ModelScale, _clock * 120f % 360f);
        if (b.Charge > 0) Stroke(visuals, At(p, 0.2f), At(p + b.Aim * (120 + b.Charge * 240), 0.2f), b.Lit ? "forge_dot_on" : "forge_dot_off", 0.8f, 0.3f);
    }

    private void DrawTether(List<RuleVisual> visuals, Point p, Point q, float pulse)
    {
        Match.TetherState r = _match.Rope;
        Stroke(visuals, At(p, 0.58f), At(q, 0.58f), r.Taut ? "forge_dot_on" : "prison_rail", r.Taut ? 0.9f : 0.6f, 0.3f);
        for (int i = 0; i < r.Ghosts.Count; i++)
        {
            Match.Ghost ghost = r.Ghosts[i];
            if (ghost.DeadAt.HasValue) continue;
            Add(visuals, ghost.Cursed ? "ch_prop_imp" : "ch_prop_ghost", At(ghost.At, 0.84f * pulse));
            if (ghost.Snared) Ring(visuals, At(ghost.At), 1f);
        }
    }

    public string Hint
    {
        get
        {
            if (_match.Done.HasValue || _match.Result != Outcome.Playing) return null;
            if (_match.Flash > 0) return "호흡 척척!";
            switch (_id)
            {
                case "magnetCrane":
                {
                    Match.CraneState c = _match.Crane;
                    return c.Accept ? "1P SPACE 떼기" : c.Carry ? "별로 이동 · 2P는 별 아래에서 ENTER 꾹" : "1P 병아리 위로 SPACE 꾹 · 2P 별 아래로";
                }
                case "ghostDrum":
                {
                    Match.DrumState d = _match.Drum;
                    return _match.StrikeNow ? "2P 지금 ENTER!" : d.Flying ? "초록 원을 기다려요" : d.Power >= StoryFlow.Rules.tuning.ghostDrum.windup ? "1P SPACE 떼기" : "1P SPACE 꾹";
                }
                case "duckParade":
                {
                    Match.DuckState u = _match.Duck;
                    return !u.Dry ? "2P 우산 아래로(ENTER)" : Math.Abs(u.Goal - _match.First.X) <= StoryFlow.Rules.tuning.duckParade.reach ? "1P 오리 앞에서 SPACE" : "나란히 오리 쪽으로!";
                }
                case "cakeFlight":
                {
                    Match.CakeState c = _match.Cake;
                    return c.Flying ? (Math.Abs(c.X - c.Goal) < StoryFlow.Rules.tuning.cakeFlight.radius ? "접시에서 멈춰요!" : "2P ENTER 꾹 · 접시까지 이동")
                        : c.Bake >= StoryFlow.Rules.tuning.cakeFlight.ready ? "1P 지금 SPACE!" : "금빛을 기다려요";
                }
                case "lanternLabyrinth":
                {
                    Match.LanternState l = _match.Lantern;
                    bool lit = false;
                    bool ready = false;
                    Point p = new Point(_match.First.X, _match.First.Y);
                    for (int i = 0; i < l.Cores.Count; i++)
                    {
                        Match.Core c = l.Cores[i];
                        if (c.Cut || !c.Lit) continue;
                        lit = true;
                        ready |= Point.Distance(p, c.At) <= 72;
                    }

                    return ready ? "1P 지금 SPACE!" : lit ? "1P 빛 속 핵에게!" : "2P ENTER 꾹 · 빛으로 핵 찾기";
                }
                case "steamSluice":
                {
                    Match.SluiceState s = _match.Sluice;
                    bool cold = false;
                    bool close = false;
                    Point p = new Point(_match.First.X, _match.First.Y);
                    for (int i = 0; i < s.Bolts.Count; i++)
                    {
                        Match.WaterBolt bolt = s.Bolts[i];
                        if (bolt.Cut || !bolt.Cold(_match.Elapsed)) continue;
                        cold = true;
                        close |= Point.Distance(p, new Point(bolt.X, 182)) <= 72;
                    }

                    return close ? "1P 지금 SPACE!" : cold ? "1P 파란 빗장 앞으로!" : "2P 빗장 바로 아래에서 식히기";
                }
                case "shieldVolley":
                {
                    Match.ShieldState v = _match.Volley;
                    return v.Turn ? (v.Eye.Wall > 0 ? "1P D로 돌기" : "1P A로 돌기") : !v.Covering ? "1P SPACE 꾹" :
                        !v.Hidden ? "2P 원 안으로" : v.Eye.Phase == Match.EyePhase.Fire ? "2P ENTER 연타!" : "금빛을 기다려요";
                }
                case "sledGale":
                    return _match.Sled.Braking ? "브레이크!" : "1P 민트색 길로 조종 · 2P 밀어 줘!";
                case "barrelBlast":
                {
                    Match.BarrelState b = _match.Barrel;
                    return !b.Lit ? "2P 통 가까이에서 ENTER(점화)" : b.Charge > 0.65 ? "1P 금빛 문으로 SPACE 떼기" : "1P SPACE 꾹 · 조준";
                }
                case "ghostTether":
                {
                    Match.TetherState r = _match.Rope;
                    bool danger = false;
                    int caught = 0;
                    for (int i = 0; i < r.Ghosts.Count; i++)
                    {
                        Match.Ghost g = r.Ghosts[i];
                        if (g.DeadAt.HasValue || !g.Snared) continue;
                        if (g.Cursed) danger = true;
                        else caught++;
                    }

                    return danger ? "빨간 유령! 1P SPACE 떼기" : caught >= r.Need ? "2P 지금 ENTER!" :
                        _match.Elapsed < r.RecoverUntil ? "줄 회복 중" : "줄에 유령 " + r.Need + "마리 걸기(1P SPACE 꾹)";
                }
            }

            return null;
        }
    }

    public void GetArrows(List<RuleArrow> arrows)
    {
    }

    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
    }
}
