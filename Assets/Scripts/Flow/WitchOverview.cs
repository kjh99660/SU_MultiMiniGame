using System;
using System.Collections.Generic;

// 마녀의 회전 결계 전경(개발 담당 지시 2026-12-07). GameFlowSystem이 소유한다.
// 가운데 단 위의 마녀를 세 구역(아래 광산, 오른쪽 위 대장간, 왼쪽 위 지하 감옥)이 원형으로 둘러싼 작은 모형이다.
// - 결계에 들어갈 때(TransitionFlow 가려진 동안): 마녀가 한 바퀴 둘러보다 광산을 가리키고, 카메라가 광산으로 다가가며 어두워진다.
// - 결계가 돌 때(WitchHouse 회전 중, 안개 속): 마녀가 지금 구역에서 다음 구역으로 몸을 돌려 가리킨다.
// 모형은 실제 맵들과 떨어진 Origin에 RuleVisual로 그리고(칸 번호 Slot), 이름표 자리는 Project로 화면 비율 좌표를 구한다.
public sealed class WitchOverview
{
    // 실제 맵 칸(0~2)과 겹치지 않는 그리기 칸 번호와 위치
    public const int Slot = RunFlow.RoomCount;
    public static readonly WorldPosition Origin = new WorldPosition(-150f, 0f, 0f);

    // 구역 방향(위에서 본 각도, 0 = 카메라 반대쪽(+Z), 시계 방향). 칸 순서: 광산, 대장간, 지하 감옥
    private static readonly float[] Bearings = { 180f, 60f, 300f };
    // 이름표가 놓일 자리(방향, 반지름). 소품을 가리지 않게 구역 아래쪽에 둔다.
    private static readonly float[] LabelBearings = { 180f, 100f, 260f };
    private static readonly float[] LabelRadii = { 5.0f, 3.9f, 3.9f };

    private const float Floor = 0.4f;
    private const float PedestalTop = 0.9f;
    private const float SectorRadius = 3.4f;

    // 카메라(임시값)
    public const float CameraPitch = 52f;
    public const float CameraFov = 40f;
    private const float CameraDistance = 16.5f;
    // 전경일 때 바라보는 곳을 카메라 쪽으로 당겨 아래쪽 광산까지 화면에 들어오게 한다.
    private const float CameraPull = -0.9f;
    private const float NearDistance = 5.5f;
    private const float Aspect = 16f / 9f;

    // 결계 진입 연출 시간(TransitionFlow가 가린 동안 재생)
    public const float IntroIn = 0.6f;
    public const float IntroLook = 2.6f;
    public const float IntroZoom = 1.0f;
    public const float IntroDuration = IntroIn + IntroLook + IntroZoom;

    public bool Visible;
    public bool Intro;
    // 마녀가 가리키는 방향
    public float Angle;
    // 가리킴이 막 끝났을 때 1에서 줄어드는 강조
    public float Pulse;
    // 0 = 전경, 1 = ZoomSector에 다가감
    public float Zoom;
    public int ZoomSector;
    // 이름표·제목 투명도
    public float UIAlpha;
    public int TurnTo = -1;

    private readonly List<RuleVisual> _visuals = new List<RuleVisual>();

    public static float Bearing(int sector)
    {
        return sector >= 0 && sector < Bearings.Length ? Bearings[sector] : 180f;
    }

    // 가리키는 방향에 가장 가까운 구역
    public int Pointed
    {
        get
        {
            int best = 0;
            float bestDiff = 999f;
            for (int i = 0; i < Bearings.Length; i++)
            {
                float diff = Math.Abs(Wrap(Angle - Bearings[i]));
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = i;
                }
            }

            return best;
        }
    }

    public void Hide()
    {
        Visible = false;
        Intro = false;
        TurnTo = -1;
    }

    // 결계 진입. t는 TransitionFlow가 가린 뒤 흐른 시간
    public void ForIntro(float t)
    {
        Visible = true;
        Intro = true;
        TurnTo = -1;
        ZoomSector = 0;
        // 지하 감옥에서 시작해 대장간을 지나 광산까지 한 바퀴 3분의 2를 둘러본다.
        float look = Clamp01((t - IntroIn - 0.3f) / (IntroLook - 0.7f));
        Angle = Bearing(2) + 240f * Ease(look);
        Pulse = look >= 1f ? Math.Max(0f, 1f - (t - IntroIn - IntroLook + 0.4f) / 0.8f) : 0f;
        float zoom = Clamp01((t - IntroIn - IntroLook) / IntroZoom);
        Zoom = zoom * zoom;
        UIAlpha = Clamp01(t / IntroIn) * (1f - Clamp01(zoom * 2.5f));
    }

    // 결계 회전. t는 회전 시작부터 흐른 시간(WitchHouse.OverviewTime)
    public void ForTurn(float t, int from, int to)
    {
        Visible = true;
        Intro = false;
        TurnTo = to;
        Zoom = 0f;
        ZoomSector = to;
        float a = Bearing(from);
        float b = Bearing(to);
        float k = Clamp01((t - WitchHouse.TurnRotateStart) / (WitchHouse.TurnRotateEnd - WitchHouse.TurnRotateStart));
        // 살짝 지나쳤다 돌아오는 가리킴
        float eased = Ease(k);
        float overshoot = (float)Math.Sin(k * Math.PI) * 0.08f;
        Angle = a + Wrap(b - a) * (eased + overshoot * (k > 0.5f ? 1f : 0f));
        Pulse = k >= 1f ? Math.Max(0f, 1f - (t - WitchHouse.TurnRotateEnd) / 0.6f) : 0f;
        UIAlpha = Clamp01((t - WitchHouse.TurnOverviewStart) / 0.3f) * (1f - Clamp01((t - WitchHouse.TurnFogBack) / 0.3f));
    }

    // 카메라가 바라볼 곳과 거리
    public void GetCamera(out WorldPosition target, out float distance)
    {
        float r = SectorRadius * Zoom;
        float bearing = Bearing(ZoomSector) * Deg;
        target = new WorldPosition(
            Origin.X + (float)Math.Sin(bearing) * r,
            Origin.Y + Floor,
            Origin.Z + CameraPull * (1f - Zoom) + (float)Math.Cos(bearing) * r);
        distance = CameraDistance + (NearDistance - CameraDistance) * Zoom;
    }

    // 모형 기준 위치를 화면 비율 좌표(왼쪽 아래 0, 오른쪽 위 1)로. 카메라 뒤면 false
    public bool Project(WorldPosition local, out float x, out float y)
    {
        GetCamera(out WorldPosition target, out float distance);
        float pitch = CameraPitch * Deg;
        // 카메라 앞(+Z 쪽으로 pitch만큼 내려다봄), 위, 오른쪽
        float fy = -(float)Math.Sin(pitch);
        float fz = (float)Math.Cos(pitch);
        float uy = (float)Math.Cos(pitch);
        float uz = (float)Math.Sin(pitch);
        float cx = target.X;
        float cy = target.Y - fy * distance;
        float cz = target.Z - fz * distance;

        float vx = Origin.X + local.X - cx;
        float vy = Origin.Y + local.Y - cy;
        float vz = Origin.Z + local.Z - cz;
        float depth = vy * fy + vz * fz;
        if (depth <= 0.01f)
        {
            x = y = -1f;
            return false;
        }

        float half = (float)Math.Tan(CameraFov * 0.5f * Deg);
        x = 0.5f + 0.5f * vx / (depth * half * Aspect);
        y = 0.5f + 0.5f * (vy * uy + vz * uz) / (depth * half);
        return true;
    }

    public WorldPosition LabelPoint(int sector)
    {
        float bearing = LabelBearings[sector] * Deg;
        float r = LabelRadii[sector];
        return new WorldPosition((float)Math.Sin(bearing) * r, Floor + 0.05f, (float)Math.Cos(bearing) * r);
    }

    // 모형 전체. clock은 흔들림·숨쉬기용 시계
    public List<RuleVisual> GetVisuals(RunFlow run, float clock)
    {
        _visuals.Clear();
        if (!Visible) return _visuals;

        Add("ov_base", 0f, 0f, 0f, 1f, 0f);
        Mine();
        Forge(clock);
        Prison(clock);

        // 다 깬 구역은 봉인 문양
        for (int i = 0; i < RunFlow.RoomCount && run != null; i++)
        {
            IMinigameRule rule = run.GetRule(i);
            if (rule == null || rule.Complete < rule.Needed) continue;
            Polar(i, SectorRadius, Floor + 0.02f, out float x, out float z);
            Add("boss_seal", x, Floor + 0.02f, z, 0.62f, clock * 25f % 360f);
        }

        Witch(clock);
        return _visuals;
    }

    private void Witch(float clock)
    {
        float bob = (float)Math.Sin(clock * 2.1f) * 0.06f;
        // 가리키는 쪽으로 몸을 기울인다.
        _visuals.Add(new RuleVisual { Model = "boss_witch", Position = new WorldPosition(0f, PedestalTop + bob, 0f), Scale = 2.6f * (1f + 0.05f * Pulse), Yaw = Angle, Pitch = 8f + 6f * Pulse });
        _visuals.Add(new RuleVisual { Model = "@light_witch", Position = new WorldPosition(0f, 3.4f, 0f), Scale = 2.4f + 1.5f * Pulse });

        // 단 위 금색 화살표(빛줄기는 개발 담당 지시 2026-12-07로 뺌)
        _visuals.Add(new RuleVisual { Model = "ov_pointer", Position = new WorldPosition(0f, PedestalTop + 0.01f, 0f), Scale = 1f + 0.15f * Pulse, Yaw = Angle });
        // 가리키는 구역을 감싸는 금테(화살표와 함께 돈다)
        _visuals.Add(new RuleVisual { Model = "ov_wedge_glow", Position = new WorldPosition(0f, Floor + 0.03f, 0f), Scale = 1f + 0.02f * Pulse, Yaw = Angle });
    }

    private void Mine()
    {
        Add("runaway_rail", 0f, Floor, -2.55f, 0.6f, 0f);
        Add("runaway_rail", 0f, Floor, -4.5f, 0.6f, 0f);
        Add("ov_cart", 0f, Floor + 0.22f, -3.55f, 0.95f, 0f);
        // 자수정 4종(아트 2026-12-09). 높이는 이전 배치와 비슷하게 맞춤
        Add("amethyst_01", -2.0f, Floor, -3.3f, 0.5f, 20f);
        Add("amethyst_02", 1.9f, Floor, -3.9f, 0.56f, -30f);
        Add("amethyst_03", 2.35f, Floor, -2.7f, 0.52f, 60f);
        Add("amethyst_04", -2.55f, Floor, -4.1f, 0.6f, 75f);
        Add("stone_06", 1.45f, Floor, -2.35f, 0.7f, 40f);
        Add("woodbox", -1.55f, Floor, -4.55f, 0.32f, 15f);
        _visuals.Add(new RuleVisual { Model = "ov_pickaxe", Position = new WorldPosition(-1.25f, Floor, -2.5f), Scale = 0.75f, Yaw = 30f, Pitch = 18f });
        Add("ov_lantern", -0.95f, Floor, -5.3f, 0.5f, 0f);
        Add("ov_lantern", 0.95f, Floor, -5.3f, 0.5f, 0f);
    }

    private void Forge(float clock)
    {
        Local(1, 1.15f, 0.1f, out float x, out float z);
        Add("forge_hearth", x, Floor, z, 0.9f, 20f);
        float flicker = 0.55f + 0.06f * (float)Math.Sin(clock * 13f);
        Add("forge_flame", x, Floor + 0.56f, z - 0.05f, flicker, clock * 40f % 360f);
        _visuals.Add(new RuleVisual { Model = "@light_fire", Position = new WorldPosition(x, Floor + 1.2f, z - 0.3f), Scale = 2.2f + 0.4f * (float)Math.Sin(clock * 11f) });
        Local(1, -0.55f, 0.35f, out x, out z);
        Add("ov_anvil", x, Floor, z, 0.62f, 60f);
        Local(1, 0.45f, -1.45f, out x, out z);
        Add("forge_rack", x, Floor, z, 0.7f, 60f);
        Local(1, 0.95f, 1.35f, out x, out z);
        Add("forge_bath", x, Floor, z, 0.7f, 60f);
        Local(1, 1.75f, -0.9f, out x, out z);
        Add("ov_barrel", x, Floor, z, 0.55f, 0f);
    }

    private void Prison(float clock)
    {
        for (int i = -1; i <= 1; i++)
        {
            Local(2, 1.45f, i * 1.5f, out float bx, out float bz);
            Add("prison_bars", bx, Floor, bz, 0.75f, 300f);
        }

        Local(2, -0.15f, -0.2f, out float x, out float z);
        Add("prison_belfry", x, Floor, z, 0.6f, 300f);
        for (int i = 0; i < 2; i++)
        {
            Local(2, -0.15f, -0.6f + i * 0.8f, out float lx, out float lz);
            float swing = (float)Math.Sin(clock * 2.4f + i) * 8f;
            _visuals.Add(new RuleVisual { Model = "prison_bell", Position = new WorldPosition(lx, Floor + 0.95f, lz), Scale = 0.6f, Yaw = 300f, Pitch = swing });
        }

        Local(2, 1.3f, 2.35f, out x, out z);
        Add("prison_torch", x, Floor, z, 0.6f, 0f);
        Local(2, 1.3f, -2.35f, out x, out z);
        Add("prison_torch", x, Floor, z, 0.6f, 0f);
        Local(2, -1.0f, -1.5f, out x, out z);
        Add("prison_pedestal", x, Floor, z, 0.5f, 0f);
        Local(2, 0.35f, 1.25f, out x, out z);
        float bob = (float)Math.Sin(clock * 1.6f) * 0.12f;
        Add("prison_ghost", x, Floor + 0.5f + bob, z, 0.8f, 300f + (float)Math.Sin(clock) * 20f);
    }

    private void Add(string model, float x, float y, float z, float scale, float yaw)
    {
        _visuals.Add(new RuleVisual { Model = model, Position = new WorldPosition(x, y, z), Scale = scale, Yaw = yaw });
    }

    private static void Polar(int sector, float radius, float y, out float x, out float z)
    {
        float bearing = Bearing(sector) * Deg;
        x = (float)Math.Sin(bearing) * radius;
        z = (float)Math.Cos(bearing) * radius;
    }

    // 구역 중심에서 바깥쪽(radial)과 옆쪽(side)으로 떨어진 자리
    private static void Local(int sector, float radial, float side, out float x, out float z)
    {
        float bearing = Bearing(sector) * Deg;
        float ux = (float)Math.Sin(bearing);
        float uz = (float)Math.Cos(bearing);
        float tx = (float)Math.Cos(bearing);
        float tz = -(float)Math.Sin(bearing);
        x = ux * (SectorRadius + radial) + tx * side;
        z = uz * (SectorRadius + radial) + tz * side;
    }

    private const float Deg = (float)(Math.PI / 180.0);

    private static float Wrap(float degrees)
    {
        degrees %= 360f;
        if (degrees > 180f) degrees -= 360f;
        if (degrees < -180f) degrees += 360f;
        return degrees;
    }

    private static float Clamp01(float v)
    {
        return v < 0f ? 0f : v > 1f ? 1f : v;
    }

    private static float Ease(float t)
    {
        t = Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
