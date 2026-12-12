using System;
using System.Collections.Generic;
using CoopHell;

// 대장간 「펄펄 대장간」 화면. 판정은 기획 패키지의 CoopHell.ForgeRoom(demo-b.js buildForge)이 하고,
// 이 클래스는 그 상태를 읽어 모루판, 손잡이, 진행 점, 불티와 안내 문구를 만든다(2026-12-12 기획 패키지 채택).
// 한 번의 단조:
//  1) 둘이 각자 색 손잡이로 간다(손잡이 자리는 매번 바뀐다).
//  2) 1P A/D, 2P ←/→를 같은 방향으로 눌러 가운데 모루판을 돌린다.
//  3) 판의 표식이 타격 자리에 오면 둘이 함께 키를 놓는다.
//  4) 각자 색 타격 원에서 단조한다. 절반을 채우면 원이 옮겨져 따라가야 한다.
//  5) 둘 다 다 채우면 1회. 목표 횟수(방 3, 결계 2)
// 변이 기믹: 나무통 돌진 박치기(불똥이 튐, 2P가 끔), 밧줄 포박(짝 타격 2배), 양동이 과열 냉각
// 좌표: 판정 좌표 (x, y)를 규칙 좌표 (x, -y)로 쓴다(모루판이 원점, 반지름 1.46).
public sealed class ForgeRule : IMinigameRule, IRuleBrief, IRuleSounds, IRuleVisuals, IRuleCues, IRuleForms
{
    private const float CrankOffset = 0.72f;
    private const float HearthX = -4.55f;
    private const float HearthY = 3.30f;
    private const int ProgressDots = 10;

    private static readonly string Mission = "매번 새 손잡이로 가서 둘이 같은 방향으로 모루판을 돌려요.\n판의 표식이 타격 자리에 오면 함께 키를 놓아요.\n각자 색 원에서 단조하고, 원이 옮겨지면 따라가요.\n둘 다 다 두드리면 한 자루 완성이에요.";

    private struct Spark
    {
        public float X;
        public float Z;
        public float Age;
        public int Count;
        public bool Strong;
    }

    private readonly ForgeRoom _room;
    private readonly float[] _marks = new float[2];
    private readonly float[] _lastProgress = new float[2];
    private readonly List<Spark> _sparks = new List<Spark>();
    private readonly List<RuleCue> _cues = new List<RuleCue>();
    private float _clock;
    private float _crank;
    private int _lastComplete;
    private bool _wasTurning;

    public ForgeRoom Room => _room;

    public ForgeRule(ForgeRoom room)
    {
        _room = room;
        _wasTurning = !room.Turning;
        Sync(0f);
    }

    public string Name => "펄펄 대장간";
    public float Duration => (float)_room.Duration;
    public int Complete => _room.Complete;
    public int Needed => _room.Needed;
    public int ActorCount => 2;

    public string Verb => Mission;

    public void SetForms(string[] formIds)
    {
    }

    public bool HoldsTurn => false;

    public string Sword => "1P   WASD 이동  ·  손잡이에서 A·D(2P와 같은 방향)  ·  " + FormTools.Key(0, _room.Forms[0]) + " " + FormTools.ForgeAction(_room.Forms[0]);
    public string Wand => "2P   방향키 이동  ·  손잡이에서 ←→(1P와 같은 방향)  ·  " + FormTools.Key(1, _room.Forms[1]) + " " + FormTools.ForgeAction(_room.Forms[1]);

    private static float Wrap(float angle)
    {
        return (float)Math.Atan2(Math.Sin(angle), Math.Cos(angle));
    }

    private float Angle => (float)_room.Angle;
    private float Gap => Wrap((float)_room.Goal - Angle);
    private bool Playing => _room.Complete < _room.Needed && _room.Flash <= 0;
    private bool Turning => _room.Turning;

    private bool AtHandle(int i)
    {
        return _room.Turning && _room.Near(i);
    }

    private bool OnRing(int i)
    {
        return !_room.Turning && _room.Near(i);
    }

    // 판정은 StoryFlow가 원정으로 진행한다.
    public MinigameResult Tick(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        return MinigameResult.None;
    }

    // 매 프레임(판정을 진행한 뒤) 연출을 갱신한다.
    public void Sync(float deltaTime)
    {
        _clock += deltaTime;
        if (Turning) _crank += (float)_room.Spin * deltaTime;

        // 돌리기를 시작할 때 타격 자리 각도(판의 표식)를 기억한다.
        if (Turning && !_wasTurning)
        {
            for (int i = 0; i < 2; i++)
            {
                FloorPoint spot = _room.Station(i);
                _marks[i] = (float)Math.Atan2(spot.Y, spot.X);
                _lastProgress[i] = 0f;
            }
        }

        _wasTurning = Turning;

        // 진행이 오르면 그 사람 타격 원에서 불티
        for (int i = 0; i < 2; i++)
        {
            float progress = (float)_room.Progress[i];
            if (progress > _lastProgress[i] + 0.02f)
            {
                FloorPoint spot = _room.Station(i);
                _sparks.Add(new Spark { X = (float)spot.X, Z = -(float)spot.Y, Count = progress >= 1f ? 10 : 5, Strong = progress >= 1f });
                _cues.Add(RuleCue.Act(i));
                _lastProgress[i] = progress;
            }
            else if (progress < _lastProgress[i]) _lastProgress[i] = progress;
        }

        if (_room.Complete > _lastComplete)
        {
            _lastComplete = _room.Complete;
            _cues.Add(RuleCue.Shudder(0.35f));
            _cues.Add(RuleCue.Flash(1f, 0.86f, 0.45f, 0.35f, 0.3f));
        }

        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            Spark spark = _sparks[i];
            spark.Age += deltaTime;
            if (spark.Age > 0.45f) _sparks.RemoveAt(i);
            else _sparks[i] = spark;
        }
    }

    public string Hint
    {
        get
        {
            if (!Playing) return null;
            if (_room.Overheat > 0) return "모루 과열! 양동이로 식히기 · " + Prompt(0);
            return Prompt(0) + " · " + Prompt(1);
        }
    }

    private string Prompt(int i)
    {
        string who = (i + 1) + "P ";
        if (Turning)
        {
            if (!AtHandle(i)) return who + "내 색 손잡이로";
            if (_room.Brake) return who + (i == 0 ? "A/D" : "←/→") + " 놓기(표식 도착 · 함께)";
            string key = _room.Direction < 0 ? (i == 0 ? "A" : "←") : (i == 0 ? "D" : "→");
            return who + key + (_room.Recovering ? " 천천히 되돌리기" : " 둘이 같은 방향으로 돌리기");
        }

        if (i == 1 && _room.Cinders.Count > 0) return who + "불똥 가까이서 ENTER로 끄기";
        bool helping = _room.Progress[i] >= 1;
        if (helping) return who + "짝 단조 돕기";
        if (!OnRing(i)) return who + (_room.Shifted[i] ? "옮겨진 내 색 원으로" : "내 색 타격 원으로");
        return who + FormTools.Key(i, _room.Forms[i]) + " 단조하기";
    }

    public WorldPosition GetActor(int index)
    {
        FloorPoint p = _room.Players[index];
        return new WorldPosition((float)p.X, 0f, -(float)p.Y);
    }

    public void GetMarkers(List<RuleMarker> markers)
    {
        if (!Playing) return;

        for (int i = 0; i < 2; i++)
        {
            FloorPoint target = _room.Target(i);
            markers.Add(new RuleMarker
            {
                Position = new WorldPosition((float)target.X, 0f, -(float)target.Y),
                Radius = (float)_room.Reach(i) * 0.8f,
                Player = i,
                Active = _room.Near(i)
            });
        }

        for (int k = 0; k < _room.Cinders.Count; k++)
        {
            FloorPoint c = _room.Cinders[k];
            markers.Add(new RuleMarker { Position = new WorldPosition((float)c.X, 0f, -(float)c.Y), Radius = 0.45f, Player = 1, Active = false });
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

    private const float Rad = 57.29578f;

    public void GetVisuals(List<RuleVisual> visuals)
    {
        // 가운데 돌아가는 모루판과 그 위 모루, 칼날(과열이면 붉게)
        float yaw = Angle * Rad;
        Add(visuals, "forge_plate", 0f, 0f, 0f, 1f, yaw);
        Add(visuals, "ov_anvil", 0f, 0.12f, 0f, 0.82f, yaw + 90f);
        float total = (float)(_room.Progress[0] + _room.Progress[1]) * 0.5f;
        string blade = _room.Flash > 0 ? "forge_blade_done" : _room.Overheat > 0 ? "forge_blade_hot" : total < 0.25f ? "forge_blade_cold" : total < 0.55f ? "forge_blade_warm" : total < 0.85f ? "forge_blade_hot" : "forge_blade_gold";
        Add(visuals, blade, 0f, 0.98f, 0f, 0.9f, yaw);
        if (_room.Overheat > 0) Add(visuals, "forge_flame", 0f, 1.1f, 0f, 0.6f, _clock * 90f % 360f);

        // 모루판 표식: 목표 호와 판과 함께 도는 바늘, 손잡이 위 돌릴 방향
        if (Turning && Playing)
        {
            float gap = Gap;
            bool brake = _room.Brake;
            for (int i = 0; i < 2; i++)
            {
                Add(visuals, brake ? "forge_gate_ready" : i == 0 ? "forge_gate_sword" : "forge_gate_wand", 0f, 0f, 0f, 1f, _marks[i] * Rad);
                Add(visuals, i == 0 ? "forge_pointer_sword" : "forge_pointer_wand", 0f, 0f, 0f, 1f, (_marks[i] - gap) * Rad);
                if (!AtHandle(i) || brake) continue;

                FloorPoint handle = _room.Handle(i);
                float side = i == 0 ? -1f : 1f;
                float dir = _room.Direction < 0 ? -1f : 1f;
                float bob = 0.08f * (float)Math.Sin(_clock * 6f);
                Add(visuals, i == 0 ? "cart_jump_mark" : "cart_stop_arrow", (float)handle.X + side * CrankOffset, 1.6f + bob, -(float)handle.Y, 1.3f, dir * 90f);
            }
        }

        // 손잡이(돌리는 동안 회전). 돌리는 동안에만 보인다.
        if (Turning)
        {
            for (int i = 0; i < 2; i++)
            {
                FloorPoint handle = _room.Handle(i);
                float side = i == 0 ? -1f : 1f;
                Add(visuals, "forge_crank", (float)handle.X + side * CrankOffset, 0f, -(float)handle.Y, 1f, _crank * Rad * 3f);
            }
        }

        // 타격 자리 둘레 진행 점(채운 만큼 켜짐)
        if (!Turning && Playing)
        {
            for (int i = 0; i < 2; i++)
            {
                FloorPoint spot = _room.Station(i);
                float cx = (float)spot.X;
                float cz = -(float)spot.Y;
                int lit = (int)Math.Floor(_room.Progress[i] * ProgressDots + 1e-4);
                for (int k = 0; k < ProgressDots; k++)
                {
                    double a = Math.PI * 2 * k / ProgressDots;
                    Add(visuals, k < lit ? "forge_dot_on" : "forge_dot_off", cx + (float)Math.Sin(a) * 0.78f, 0.03f, cz + (float)Math.Cos(a) * 0.78f);
                }
            }
        }

        // 불똥(나무통 박치기): 2P가 가까이서 끈다
        for (int k = 0; k < _room.Cinders.Count; k++)
        {
            FloorPoint c = _room.Cinders[k];
            Add(visuals, "forge_flame", (float)c.X, 0.1f, -(float)c.Y, 0.45f, (_clock * 120f + k * 90f) % 360f);
        }

        // 모루판 불빛과 앞 왼쪽 화로
        float flicker = 0.85f + 0.15f * (float)Math.Sin(_clock * 13f);
        Add(visuals, "@light_fire", 0f, 2.2f, 0f, (_room.Pulse > 0 ? 3.4f : 2.2f) * flicker);
        float hz = -HearthY;
        Add(visuals, "forge_hearth", HearthX, 0f, hz, 0.8f);
        Add(visuals, "forge_flame", HearthX, 0.53f, hz - 0.05f, flicker, _clock * 40f % 360f);
        Add(visuals, "@light_fire", HearthX, 1.4f, hz, 1.6f * flicker);
        // 화로 옆 석탄 더미(2026-12-12 아트 Coal.01). 플레이 구역(x ±4.55) 밖 왼쪽 앞
        Add(visuals, "forge_coal", -5.5f, 0f, -2.75f, 0.9f, 20f);

        // 타격 불티
        for (int s = 0; s < _sparks.Count; s++)
        {
            Spark spark = _sparks[s];
            float t = spark.Age / 0.45f;
            for (int k = 0; k < spark.Count; k++)
            {
                double a = Math.PI * 2 * k / spark.Count + s;
                float r = 0.2f + t * (spark.Strong ? 1.1f : 0.8f);
                Add(visuals, "forge_spark", spark.X + (float)Math.Sin(a) * r, 0.4f + t * 0.6f - t * t * 0.7f, spark.Z + (float)Math.Cos(a) * r, 1f - t * 0.6f);
            }
        }
    }

    // 가야 할 자리(손잡이 또는 타격 원)까지 화살표
    public void GetArrows(List<RuleArrow> arrows)
    {
        if (!Playing) return;

        for (int i = 0; i < 2; i++)
        {
            if (_room.Near(i) || !Turning && _room.Progress[i] >= 1) continue;
            FloorPoint target = _room.Target(i);
            FloorPoint at = _room.Players[i];
            arrows.Add(new RuleArrow
            {
                From = new WorldPosition((float)at.X, 0.9f, -(float)at.Y),
                To = new WorldPosition((float)target.X, 0.3f, -(float)target.Y),
                Player = i,
                Ready = false
            });
        }
    }

    public void GetHitboxes(List<RuleHitbox> hitboxes)
    {
    }
}
