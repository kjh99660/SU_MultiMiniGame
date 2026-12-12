using System;
using System.Collections.Generic;
using CoopHell;

// 지하 감옥 화면. 판정은 기획 패키지의 CoopHell.PrisonRoom(demo-b.js buildPrison)이 하고,
// 이 클래스는 그 상태를 읽어 쇠창살 방, 룬 사다리, 쇠사슬 다리, 간수 유령과 안내 문구를 만든다(2026-12-12 기획 패키지 채택).
// 세 단계를 차례로 풀어 열쇠를 모으면 철문이 열린다. 방은 60초
//  1) 룬 사다리: 왼쪽(1P) 룬과 오른쪽(2P) 룬이 사다리 타기로 이어져 있다. 둘이 하나씩 눌러 이어진 짝을 모두 맞춘다.
//  2) 쇠사슬 다리: 아래 출발점에서 행동 키로 출발해 다리를 따라 문까지 간다. 벗어나면 떨어져 출발점부터
//  3) 간수 야바위: 2P가 간수를 비추면 금빛 간수가 드러나고, 1P가 붙잡는다. 간수들이 박자에 맞춰 자리를 바꾼 뒤
//     2P가 진짜 간수를 찾는다.
// 변이 기믹: 밧줄로 유령 묶기, 랜턴 빛으로 룬·유령 밝히기, 양동이로 달군 룬 식히기(짝 자동 연결)
// 판정 좌표는 웹 픽셀(960 × 540)이며 월드에서는 가운데 기준으로 Scale을 곱하고 y를 뒤집는다. 깊이(z)는 DepthStretch배
public sealed class PrisonRule : IMinigameRule, IRuleSounds, IRuleBrief, IRuleVisuals, IRuleCues, IRuleForms
{
    private const float Scale = 0.0125f;
    private const float DepthStretch = 1.5f;
    private const float CenterX = 480f;
    private const float CenterY = 305f;
    private const float WallZ = 2.45f;
    private const float CurbX = 4.45f;
    private const float CurbZ = 1.95f;

    private static readonly string[] StepNames = { "룬 사다리", "쇠사슬 다리", "간수 야바위" };

    private struct Fx
    {
        public string Model;
        public float X;
        public float Z;
        public float Age;
    }

    private readonly PrisonRoom _room;
    private readonly List<Fx> _effects = new List<Fx>();
    private readonly List<RuleCue> _cues = new List<RuleCue>();
    private float _clock;
    private float _opened = -1f;
    private int _lastKeys;
    private int _lastPairs;
    private readonly double[] _fell = new double[2];

    public PrisonRoom Room => _room;

    public PrisonRule(PrisonRoom room)
    {
        _room = room;
    }

    public string Name => "지하 감옥 · " + (_room.Task == PrisonRoom.Objective.Open ? "철문" : StepNames[(int)_room.Task]);
    public float Duration => (float)_room.Duration;
    public int Complete => _room.Complete;
    public int Needed => _room.Needed;
    public int ActorCount => 2;

    public string Verb => "이어진 룬을 누르고, 출발점에서 문까지 다리를 건넌 뒤, 섞이는 간수를 따라가요.\n룬: 같은 선 양쪽 끝을 1P·2P가 하나씩 눌러요.\n다리: 아래 내 색 출발점에서 행동 키, 다리만 밟고 문까지.\n간수: 2P가 비추면 1P가 금빛 간수를 붙잡고, 섞인 뒤 2P가 찾아요.";
    public string Sword => "1P   WASD 이동  ·  " + FormTools.Key(0, _room.Forms[0]) + " 룬 누르기 · 출발 · 간수 붙잡기";
    public string Wand => "2P   방향키 이동  ·  " + FormTools.Key(1, _room.Forms[1]) + " 룬 누르기 · 출발 · 간수 비추기와 찾기";

    public void SetForms(string[] formIds)
    {
    }

    // 간수를 찾는 중이나 둘이 다리를 건너는 중에는 결계가 돌지 않는다(BossRoom이 판정).
    public bool HoldsTurn => false;

    private bool Done => _room.Task == PrisonRoom.Objective.Open || _room.Complete >= _room.Needed;

    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        return MinigameResult.None;
    }

    // 매 프레임(판정을 진행한 뒤) 연출을 갱신한다.
    public void Sync(float deltaTime)
    {
        _clock += deltaTime;
        if (_room.Task == PrisonRoom.Objective.Open && _opened < 0f) _opened = _clock;

        if (_room.KeysFound > _lastKeys)
        {
            _lastKeys = _room.KeysFound;
            WorldPosition at = ToWorld(480f, 300f);
            _effects.Add(new Fx { Model = "prison_key", X = at.X, Z = at.Z });
            _cues.Add(RuleCue.Flash(1f, 0.86f, 0.45f, 0.35f, 0.3f));
        }

        if (_room.Pairs > _lastPairs)
        {
            _lastPairs = _room.Pairs;
            _cues.Add(RuleCue.Act(0));
            _cues.Add(RuleCue.Act(1));
        }

        for (int i = 0; i < 2; i++)
        {
            double fell = _room.Trails[i].FellAt;
            if (fell > 0 && fell != _fell[i]) _cues.Add(RuleCue.Hurt(i));
            _fell[i] = fell;
        }

        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            Fx fx = _effects[i];
            fx.Age += deltaTime;
            if (fx.Age > 0.9f) _effects.RemoveAt(i);
            else _effects[i] = fx;
        }
    }

    public string Hint
    {
        get
        {
            if (Done) return null;
            switch (_room.Task)
            {
                case PrisonRoom.Objective.Runes:
                    if (_room.Elapsed < _room.RetryAt) return "다른 줄이에요 · 잠깐 기다려요";
                    if (_room.Hot >= 0) return "2P 달군 룬 식히기! · 짝 룬이 저절로 이어져요";
                    return "같은 선 양쪽 끝에서 1P·2P가 하나씩 행동 키 · " + _room.Pairs + " / " + _room.Goal;
                case PrisonRoom.Objective.Bridge:
                    string a = TrailText(0);
                    string b = TrailText(1);
                    return a + " · " + b;
                case PrisonRoom.Objective.Warden:
                    switch (_room.Phase)
                    {
                        case PrisonRoom.WardenStep.Reveal: return "2P 유령 하나를 비춰요(ENTER)";
                        case PrisonRoom.WardenStep.Catch: return "1P 금빛 간수를 붙잡아요(SPACE)";
                        case PrisonRoom.WardenStep.Guess: return "2P 간수를 찾아요!(ENTER)";
                        default: return "간수가 어디로 가는지 봐요";
                    }
            }

            return null;
        }
    }

    private string TrailText(int i)
    {
        PrisonRoom.Trail trail = _room.Trails[i];
        string who = (i + 1) + "P ";
        if (trail.Done) return who + "문 도착 · 짝을 기다리기";
        if (trail.Active) return who + "다리를 따라 문까지";
        return who + "아래 내 색 출발점에서 " + (i == 0 ? "SPACE" : "ENTER");
    }

    private static WorldPosition ToWorld(double x, double y)
    {
        return new WorldPosition(((float)x - CenterX) * Scale, 0f, (CenterY - (float)y) * Scale * DepthStretch);
    }

    public WorldPosition GetActor(int index)
    {
        FloorPoint p = _room.Players[index];
        return ToWorld(p.X, p.Y);
    }

    public void GetMarkers(List<RuleMarker> markers)
    {
        if (Done) return;

        for (int i = 0; i < 2; i++)
        {
            if (_room.Task == PrisonRoom.Objective.Bridge)
            {
                PrisonRoom.Trail trail = _room.Trails[i];
                if (trail.Done) continue;
                FloorPoint p = trail.Active ? trail.Points[Math.Min(trail.Next, trail.Points.Length - 1)] : trail.Points[0];
                markers.Add(new RuleMarker { Position = ToWorld(p.X, p.Y), Radius = 30f * Scale, Player = i, Active = !trail.Active });
                continue;
            }

            PrisonRoom.Target target = _room.Select(i);
            if (target.Kind == PrisonRoom.TargetType.None) continue;
            markers.Add(new RuleMarker { Position = ToWorld(target.Point.X, target.Point.Y), Radius = 26f * Scale, Player = i, Active = true });
        }
    }

    public void DrainSounds(List<string> sounds)
    {
    }

    public float Wheels => 0f;

    public void DrainCues(List<RuleCue> cues)
    {
        cues.AddRange(_cues);
        _cues.Clear();
    }

    private static void Add(List<RuleVisual> visuals, string model, float x, float y, float z, float scale = 1f, float yaw = 0f, float pitch = 0f)
    {
        visuals.Add(new RuleVisual { Model = model, Position = new WorldPosition(x, y, z), Scale = scale, Yaw = yaw, Pitch = pitch });
    }

    public void GetVisuals(List<RuleVisual> visuals)
    {
        RoomVisuals(visuals);
        if (_room.Task == PrisonRoom.Objective.Runes) LadderVisuals(visuals);
        if (_room.Task == PrisonRoom.Objective.Bridge) BridgeVisuals(visuals);
        if (_room.Task == PrisonRoom.Objective.Warden) GhostVisuals(visuals);

        for (int i = 0; i < _effects.Count; i++)
        {
            Fx fx = _effects[i];
            float t = fx.Age / 0.9f;
            Add(visuals, fx.Model, fx.X, 0.6f + t * 1.2f, fx.Z, 0.5f, fx.Age * 400f % 360f);
        }
    }

    // 쇠창살 벽(열쇠를 다 모으면 가운데가 열린다), 횃불, 바닥 경계석, 열쇠 칸
    private void RoomVisuals(List<RuleVisual> visuals)
    {
        float open = _opened >= 0f ? Math.Min(1f, (_clock - _opened) / 0.8f) : 0f;
        for (int i = 0; i < 4; i++)
        {
            float x = -3f + i * 2f;
            bool door = i == 1 || i == 2;
            float shift = door ? (i == 1 ? -1f : 1f) * open * 1.6f : 0f;
            Add(visuals, "prison_bars", x + shift, 0f, WallZ);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            Add(visuals, "prison_torch", side * 4.75f, 0f, WallZ, 0.9f);
            float flicker = 1f + 0.12f * (float)Math.Sin(_clock * 13f + side);
            Add(visuals, "forge_flame", side * 4.75f, 0.88f, WallZ, 0.32f * flicker, _clock * 50f % 360f);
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

        int steps = Math.Max(1, _room.Steps);
        for (int i = 0; i < steps; i++)
        {
            float x = (i - (steps - 1) * 0.5f) * 0.55f;
            bool owned = i < _room.KeysFound;
            Add(visuals, owned ? "prison_key" : "prison_key_slot", x, 1.55f, WallZ - 0.2f, 0.45f, owned ? _clock * 120f % 360f : 0f);
        }

        // 2P 랜턴 빛줄기(변이): 2P에서 1P까지
        if (_room.Forms[1] == "lantern" && _room.Task != PrisonRoom.Objective.Open)
        {
            WorldPosition a = GetActor(1);
            WorldPosition b = GetActor(0);
            for (int k = 1; k <= 6; k++)
            {
                float t = k / 7f;
                Add(visuals, "ov_orb", a.X + (b.X - a.X) * t, 0.6f, a.Z + (b.Z - a.Z) * t, 0.9f);
            }
        }
    }

    // 사다리: 줄(가로)과 가로대(세로)를 짧은 조각으로 깐다. 맞춘 짝의 길은 금빛. 양 끝에 룬 돌(점 개수 = 번호)
    private void LadderVisuals(List<RuleVisual> visuals)
    {
        const float Seg = 16f;
        int[] rows = _room.Rows;
        int[] columns = _room.Columns;
        int[] rungs = _room.Rungs;
        bool[,] lit = new bool[rows.Length, columns.Length + 1];
        bool[] litRung = new bool[columns.Length];
        for (int start = 0; start < rows.Length; start++)
        {
            if (!_room.Matched[0][start]) continue;
            int row = start;
            for (int c = 0; c < columns.Length; c++)
            {
                lit[row, c] = true;
                if (row == rungs[c] || row == rungs[c] + 1)
                {
                    litRung[c] = true;
                    row = 2 * rungs[c] + 1 - row;
                }
            }

            lit[row, columns.Length] = true;
        }

        float left = (float)_room.Rune(0, 0).X;
        float right = (float)_room.Rune(1, 0).X;
        for (int r = 0; r < rows.Length; r++)
        {
            float from = left + 24f;
            for (int c = 0; c <= columns.Length; c++)
            {
                float to = c < columns.Length ? columns[c] : right - 24f;
                for (float x = from; x < to; x += Seg)
                {
                    WorldPosition at = ToWorld(x + Seg * 0.5f, rows[r]);
                    Add(visuals, lit[r, c] ? "prison_rail_gold" : "prison_rail", at.X, 0.01f, at.Z);
                }

                from = to;
            }
        }

        for (int c = 0; c < columns.Length; c++)
        {
            float y0 = rows[rungs[c]];
            float y1 = rows[rungs[c] + 1];
            for (float y = y0; y < y1; y += Seg / DepthStretch)
            {
                WorldPosition at = ToWorld(columns[c], y + Seg / DepthStretch * 0.5f);
                Add(visuals, litRung[c] ? "prison_rail_gold" : "prison_rail", at.X, 0.012f, at.Z, 1f, 90f);
            }
        }

        bool locked = _room.Elapsed < _room.RetryAt;
        for (int p = 0; p < 2; p++)
        {
            for (int r = 0; r < rows.Length; r++)
            {
                FloorPoint rune = _room.Rune(p, r);
                WorldPosition at = ToWorld(rune.X, rune.Y);
                bool matched = _room.Matched[p][r];
                bool armed = _room.Armed[p] == r;
                bool hot = p == 1 && _room.Hot == r;
                string stone = matched ? "prison_rune_gold" : armed ? (p == 0 ? "prison_rune_sword" : "prison_rune_wand") : locked ? "prison_rune_locked" : "prison_rune";
                Add(visuals, stone, at.X, 0f, at.Z);
                if (hot) Add(visuals, "forge_flame", at.X, 0.3f, at.Z, 0.4f, _clock * 90f % 360f);
                if (p == 0 && _room.IsLit(rune)) Add(visuals, "ov_orb", at.X, 0.5f, at.Z, 0.8f);

                // 점 개수 = 번호(왼쪽은 줄 번호, 오른쪽은 이어진 왼쪽 번호가 아닌 자기 번호)
                for (int k = 0; k <= r; k++)
                {
                    float off = (k - r * 0.5f) * 0.11f;
                    Add(visuals, "prison_rune_pip", at.X + off, 0.32f, at.Z - 0.12f);
                }
            }
        }
    }

    // 쇠사슬 다리: 각자 색 다리. 지나온 마디는 금빛, 남은 마디는 색. 출발점과 문 받침
    private void BridgeVisuals(List<RuleVisual> visuals)
    {
        for (int p = 0; p < 2; p++)
        {
            PrisonRoom.Trail trail = _room.Trails[p];
            FloorPoint[] points = trail.Points;
            for (int k = 1; k < points.Length; k++)
            {
                bool done = trail.Done || trail.Active && k < trail.Next;
                FloorPoint a = points[k - 1];
                FloorPoint b = points[k];
                double length = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                int count = Math.Max(1, (int)(length / 14.0));
                bool vertical = Math.Abs(a.X - b.X) < 0.5;
                for (int s = 0; s < count; s++)
                {
                    double t = (s + 0.5) / count;
                    WorldPosition at = ToWorld(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                    string model = done ? "prison_trail_done" : p == 0 ? "prison_trail_sword" : "prison_trail_wand";
                    Add(visuals, model, at.X, 0.01f, at.Z, 1f, vertical ? 90f : 0f);
                }
            }

            FloorPoint start = points[0];
            WorldPosition s0 = ToWorld(start.X, start.Y);
            if (!trail.Active && !trail.Done) Add(visuals, p == 0 ? "prison_rune_sword" : "prison_rune_wand", s0.X, 0f, s0.Z, 1f, _clock * 60f % 360f);
            FloorPoint end = points[points.Length - 1];
            WorldPosition e = ToWorld(end.X, end.Y);
            Add(visuals, "prison_pedestal", e.X, 0f, e.Z, 0.35f);
        }
    }

    // 간수(유령). 금빛 간수는 열쇠를 든다. 밧줄에 묶인 간수는 표식
    private void GhostVisuals(List<RuleVisual> visuals)
    {
        PrisonRoom.Ghost[] ghosts = _room.Ghosts;
        for (int i = 0; i < ghosts.Length; i++)
        {
            PrisonRoom.Ghost g = ghosts[i];
            WorldPosition at = ToWorld(g.Position.X, g.Position.Y);
            float bob = 0.1f + (float)Math.Sin(_clock * 3f + g.Id * 1.3f) * 0.06f;
            float sway = (float)Math.Sin(_clock * 2f + g.Id) * 12f;
            bool lit = g.Lit || _room.IsLit(g.Position);
            Add(visuals, g.Lit ? "prison_ghost_gold" : "prison_ghost", at.X, bob, at.Z, 1f, sway);
            if (g.Lit) Add(visuals, "prison_key", at.X, 0.85f + bob, at.Z, 0.4f, _clock * 180f % 360f);
            else if (lit) Add(visuals, "ov_orb", at.X, 0.6f + bob, at.Z, 0.7f);
            if (g.SnaredUntil > _room.Elapsed) Add(visuals, "forge_plate_mark_sword", at.X, 0.4f, at.Z, 1.4f, _clock * 200f % 360f);
        }
    }

    // 다가갈 대상까지 화살표
    public void GetArrows(List<RuleArrow> arrows)
    {
        if (Done) return;

        for (int i = 0; i < 2; i++)
        {
            FloorPoint to;
            if (_room.Task == PrisonRoom.Objective.Bridge)
            {
                PrisonRoom.Trail trail = _room.Trails[i];
                if (trail.Done) continue;
                to = trail.Active ? trail.Points[Math.Min(trail.Next, trail.Points.Length - 1)] : trail.Points[0];
            }
            else
            {
                PrisonRoom.Target target = _room.Select(i);
                if (target.Kind == PrisonRoom.TargetType.None) continue;
                to = target.Point;
            }

            WorldPosition from = GetActor(i);
            WorldPosition end = ToWorld(to.X, to.Y);
            arrows.Add(new RuleArrow { From = new WorldPosition(from.X, 0.9f, from.Z), To = new WorldPosition(end.X, 0.5f, end.Z), Player = i, Ready = true });
        }
    }

    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
    }
}
