using System;
using System.Collections.Generic;
using CoopHell;

// 광차 튜토리얼 안내(기획 웹 빌드 HellCartHUD.guide/cart-lesson을 옮김, 2026-12-12).
// - 앞쪽 위험물마다 플레이어 옆에 "그림 + 키" 배지를 띄운다(바위: 피할 방향 키, 틈: SPACE·ENTER, 고블린: 1P, 유령: 2P, 해골: 순서대로).
// - 코스 앞 절반에서 종류별로 처음 만나는 위험물은 "수업"이다: 배지를 크게 띄우고 잠깐(1.85초, 틈 2.5초) 시간을 최대 34% 늦춘다.
// - 탑승 중에는 각자 광차 자리 쪽 방향 키(1P D·A, 2P ←·→)를 머리 위 배지로 보인다.
// 순수 C#. CartRule이 갖고, StoryFlow가 판정 전에 Advance로 시간 배율을 받는다.
public sealed class CartGuide
{
    private const float GapRadius = 2.07f;
    private const float RockRange = 21f;
    private const float PitRange = 12f;
    private const float LessonSlow = 0.34f;

    private sealed class Profile
    {
        public string Icon;
        public string Label;
        public int Player;
    }

    private static readonly Dictionary<Obstacle, Profile> Profiles = new Dictionary<Obstacle, Profile>
    {
        { Obstacle.Rock, new Profile { Icon = "lane", Label = "함께 피하기", Player = -1 } },
        { Obstacle.Pit, new Profile { Icon = "gap", Label = "함께 도약", Player = -1 } },
        { Obstacle.Monster, new Profile { Icon = "sword", Label = "1P 검 공격", Player = 0 } },
        { Obstacle.Ward, new Profile { Icon = "wand", Label = "2P 지팡이 공격", Player = 1 } },
        { Obstacle.Skeleton, new Profile { Icon = "skeleton", Label = "왼쪽 표식부터 순서대로 공격", Player = -1 } },
        { Obstacle.Bolt, new Profile { Icon = "bolt", Label = "마법탄 요격", Player = 1 } },
    };

    private static readonly string[][] RideKeys =
    {
        new[] { "WASD", "A", "D", "W", "S", "SPACE" },
        new[] { "방향키", "←", "→", "↑", "↓", "ENTER" }
    };

    private readonly HashSet<Obstacle> _seen = new HashSet<Obstacle>();
    private readonly string[] _keys = new string[2];
    private bool _active;
    private int _hazardId;
    private Obstacle _kind;
    private float _elapsed;
    private bool _lesson;

    // ---- 화면이 읽는 값 ----
    // 배지 그림(HudArt/web_glyph_<이름>). 탑승 배지는 null
    public string Icon { get; private set; }
    public string Label { get; private set; }
    // 처음 만난 위험물(크게)
    public bool Lesson { get; private set; }
    // 탑승 배지(머리 위, 꼬리 달림)
    public bool Boarding { get; private set; }
    // 1P 바위 분쇄 키(곡괭이·망치). 없으면 null
    public string BreakKey { get; private set; }

    // 플레이어별 키. null이면 그 플레이어 배지는 숨긴다.
    public string Key(int player) => _keys[player];

    public void Clear()
    {
        _active = false;
        Hide();
    }

    private void Hide()
    {
        _keys[0] = _keys[1] = null;
        Icon = Label = BreakKey = null;
        Lesson = Boarding = false;
    }

    // 판정 전에 한 번. wall은 실제 경과 시간. 돌려주는 값을 판정 시간에 곱한다(수업 중 0.66까지 느려짐).
    public float Advance(CartRoom room, float wall)
    {
        Hide();
        if (room == null) return 1f;
        if (room.Phase == RailPhase.Boarding)
        {
            ShowBoarding(room);
            return 1f;
        }

        if (room.Result != Outcome.Playing || room.Pending != Outcome.Playing || room.Phase != RailPhase.Rails && room.Phase != RailPhase.Ambush)
        {
            _active = false;
            return 1f;
        }

        RailHazard hazard = _active ? Find(room, _hazardId) : null;
        if (hazard == null || !Eligible(room, hazard)) _active = false;
        if (!_active)
        {
            bool teaching = room.Distance < room.Length / 2;
            RailHazard first = null;
            RailHazard fresh = null;
            List<RailHazard> hazards = room.Hazards;
            for (int i = 0; i < hazards.Count; i++)
            {
                RailHazard h = hazards[i];
                if (!Profiles.ContainsKey(h.Type) || !Eligible(room, h)) continue;
                if (first == null) first = h;
                if (fresh == null && !_seen.Contains(h.Type)) fresh = h;
            }

            hazard = teaching && fresh != null ? fresh : first;
            if (hazard == null) return 1f;

            _active = true;
            _hazardId = hazard.Id;
            _kind = hazard.Type;
            _elapsed = 0f;
            Lesson = teaching && !_seen.Contains(_kind);
            if (Lesson) _seen.Add(_kind);
            _lesson = Lesson;
        }

        Profile profile = Profiles[_kind];
        Icon = profile.Icon;
        Label = profile.Label;
        Lesson = _lesson;
        switch (_kind)
        {
            case Obstacle.Rock:
            {
                int direction = LaneAroundRock(hazard, room.TargetLane) - room.TargetLane;
                for (int i = 0; i < 2; i++) _keys[i] = RideKeys[i][direction < 0 ? 1 : 2];
                if (Smashes(room.Forms[0])) BreakKey = ActionKey(room, 0);
                break;
            }
            case Obstacle.Pit:
                _keys[0] = RideKeys[0][5];
                _keys[1] = RideKeys[1][5];
                break;
            default:
            {
                int player = hazard.Dual ? hazard.Owner : profile.Player;
                if (player < 0) player = 1;
                _keys[player] = ActionKey(room, player);
                if (hazard.Dual)
                {
                    Icon = player == 1 ? "wand" : "sword";
                    Label = (hazard.Index + 1) + "/" + hazard.Steps + " · " + (player + 1) + "P 차례";
                }

                break;
            }
        }

        _elapsed += wall;
        if (room.Distance >= room.Length / 2) _lesson = Lesson = false;
        if (!Lesson) return 1f;

        float duration = _kind == Obstacle.Pit ? 2.5f : 1.85f;
        float ramp = Ease(_elapsed / 0.20f) * Ease((duration - _elapsed) / 0.36f);
        return 1f - ramp * LessonSlow;
    }

    private void ShowBoarding(CartRoom room)
    {
        Boarding = true;
        Label = "광차에 타기";
        for (int i = 0; i < 2; i++)
        {
            CartRoom.Actor actor = room.Actors[i];
            if (actor.Boarded || actor.Board > 0) continue;

            double seat = i == 0 ? -0.55 : 0.55;
            double dx = seat - actor.X;
            _keys[i] = Math.Abs(dx) > 0.15 ? RideKeys[i][dx < 0 ? 1 : 2] : RideKeys[i][actor.Z > 0.13 ? 4 : 3];
        }
    }

    private static RailHazard Find(CartRoom room, int id)
    {
        List<RailHazard> hazards = room.Hazards;
        for (int i = 0; i < hazards.Count; i++)
        {
            if (hazards[i].Id == id) return hazards[i];
        }

        return null;
    }

    // 웹 guide.advance의 eligible
    private static bool Eligible(CartRoom room, RailHazard h)
    {
        if (!h.Warning || h.Resolved) return false;
        switch (h.Type)
        {
            case Obstacle.Rock:
                return h.Ahead <= RockRange && h.Covers(room.TargetLane);
            case Obstacle.Pit:
                return room.Pit == null && room.FindPit() == h && h.Ahead - GapRadius <= PitRange;
        }

        if (h.Dual) return h.Armed && !room.Reserved;
        int player = Profiles.TryGetValue(h.Type, out Profile profile) && profile.Player >= 0 ? profile.Player : 1;
        return h.Armed && room.Target(player) != null;
    }

    // 바위 옆 빈 선로(웹 laneAroundRock): 바로 옆 칸 먼저, 없으면 아무 빈 칸
    private static int LaneAroundRock(RailHazard rock, int lane)
    {
        for (int other = 0; other < 3; other++)
        {
            if (Math.Abs(other - lane) == 1 && !rock.Covers(other)) return other;
        }

        for (int other = 0; other < 3; other++)
        {
            if (!rock.Covers(other)) return other;
        }

        return lane;
    }

    private static bool Smashes(string form) => form == "pickaxe" || form == "hammer";

    private static string ActionKey(CartRoom room, int player)
    {
        string key = player == 0 ? "SPACE" : "ENTER";
        switch (CoopHell.FormTools.Use(room.Forms[player]))
        {
            case Gesture.Hold: return key + " 꾹";
            case Gesture.Charge: return key + " 모았다 떼기";
            default: return key;
        }
    }

    private static float Ease(float t)
    {
        t = Math.Max(0f, Math.Min(1f, t));
        return t * t * (3f - 2f * t);
    }
}
