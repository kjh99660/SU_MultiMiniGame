using System;
// 카메라 환경 종류. 미니게임 프리팹(MinigameStage.View)이 자기 환경을 정한다.
public enum CameraViewType
{
    // 정면 직교 카메라. 유닛이 2D처럼 보이고 화면 평면(XY)에서 움직인다.
    Side2D,
    // 기울어진 원근 탑뷰. 유닛이 바닥 평면(XZ)에서 움직인다.
    TiltedTop3D
}

public enum CameraBackground
{
    Normal,
    // 마녀가 가리키지 않는 칸
    Dim,
    // 마녀가 가리키는 칸
    Highlight
}

// 화면 배치를 관리한다. 일반 진행은 전체 화면 한 칸, 마녀의 집은 가로 3분할.
// 칸마다 그 미니게임의 카메라 환경과 위치를 쓴다. 환경별 값은 Resources/Camera/GameCameraSettings 에셋에 있다.
public sealed class GameCameraSystem
{
    public bool IsInitialized;
    public GameCameraHelper Rig;
    public int SlotCount;

    private readonly CameraViewType[] _views = new CameraViewType[GameCameraHelper.MaxSlots];
    private readonly WorldPosition[] _origins = new WorldPosition[GameCameraHelper.MaxSlots];
    private int _highlight = -1;
    private float _shake;
    private float _shakeTime;
    private float _shakeLeft;
    // 프로토타입 카메라 움직임(2026-12-07 확인)
    // 덜컹(jolt): 아케이드 관문 hit()마다 0.11, 1초에 1씩 줄고, 진폭 = jolt × scale. 좌우 sin(73t)·위아래 cos(61t), vertical이면 위아래 sin(63t)만
    private float _jolt;
    private float _joltScale;
    private bool _joltVertical;
    // 떨림(shudder): 대장간 단조 완성 번쩍임(0.46초). 위아래 남은 시간 × 0.12 × sin(55t)
    private float _shudder;
    // 밀림(kick): 광차 피해. 1에서 1초에 2.05씩 줄고, r = 값³만큼 카메라가 위로 0.15, 뒤로 0.19, 시선이 0.2 아래로
    private float _kick;
    // 규칙이 정하는 카메라 자리(광차 뒤따라가기)
    private bool _rulePose;
    private WorldPosition _ruleEye;
    private WorldPosition _ruleTarget;
    private float _ruleFov;
    private float _kickScale = 1f;
    // 결계 돌파 연출: 마녀 쪽으로 다가가기(0~1)
    private float _push;
    private WorldPosition _pushTarget;
    private float _clock;
    private float _tintR;
    private float _tintG;
    private float _tintB;
    private float _tintStrength;

    public void Initialize()
    {
        if (IsInitialized) return;

        Rig = new GameCameraHelper();
        Rig.Initialize();
        IsInitialized = true;
    }

    // 미니게임 하나를 전체 화면으로 비춘다.
    // sky: 하늘 이름(Resources/Sky). null이면 지금 하늘을 그대로 둔다.
    public void ShowSingle(CameraViewType view, WorldPosition origin, string sky = null)
    {
        if (!IsInitialized) return;

        if (sky != null) Rig.SetSky(sky);

        SlotCount = 1;
        _views[0] = view;
        _origins[0] = origin;
        _highlight = -1;
        ApplyAll();
    }

    // 여러 미니게임을 가로로 나눠 비춘다.
    public void ShowSplit(CameraViewType[] views, WorldPosition[] origins)
    {
        if (!IsInitialized || views == null || origins == null) return;

        int count = views.Length < origins.Length ? views.Length : origins.Length;
        SlotCount = count < GameCameraHelper.MaxSlots ? count : GameCameraHelper.MaxSlots;
        for (int i = 0; i < SlotCount; i++)
        {
            _views[i] = views[i];
            _origins[i] = origins[i];
        }

        _highlight = -1;
        ApplyAll();
    }

    // 분할 화면에서 마녀가 가리키는 칸을 강조한다. -1이면 강조하지 않는다.
    public void Highlight(int slot)
    {
        if (!IsInitialized) return;

        _highlight = slot;
        ApplyBackgrounds();
    }

    public CameraViewType GetView(int slot)
    {
        return slot >= 0 && slot < SlotCount ? _views[slot] : CameraViewType.Side2D;
    }

    public void BindScene()
    {
        if (!IsInitialized) return;

        Rig.Bind();
        ApplyAll();
    }

    // 자유 시점 원근 카메라(결계 전경). target을 pitch만큼 내려다보며 distance만큼 떨어진다. 매 프레임 불러도 된다.
    public void ShowFree(WorldPosition target, float pitch, float distance, float fieldOfView, string sky = null)
    {
        if (!IsInitialized) return;

        if (sky != null) Rig.SetSky(sky);

        SlotCount = 1;
        _highlight = -1;
        Rig.SetActiveCount(1);
        Rig.ApplyFree(target, pitch, distance, fieldOfView);
        Rig.SetBackground(0, CameraBackground.Dim);
    }

    public void UnbindScene()
    {
        if (!IsInitialized) return;

        Rig.Unbind();
    }

    private void ApplyAll()
    {
        if (SlotCount <= 0) return;

        Rig.SetActiveCount(SlotCount);
        float width = 1f / SlotCount;
        for (int i = 0; i < SlotCount; i++)
        {
            Rig.Apply(i, _views[i], _origins[i], i * width, width);
        }

        ApplyBackgrounds();
    }

    private void ApplyBackgrounds()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            CameraBackground background = CameraBackground.Normal;
            if (_highlight >= 0) background = i == _highlight ? CameraBackground.Highlight : CameraBackground.Dim;

            Rig.SetBackground(i, background);
        }
    }

    // 카메라 흔들림. 더 센 흔들림이 오면 바꾼다.
    public void Shake(float amount, float time)
    {
        if (!IsInitialized || time <= 0f) return;
        if (_shakeLeft > 0f && amount < _shake * (_shakeLeft / _shakeTime)) return;

        _shake = amount;
        _shakeTime = time;
        _shakeLeft = time;
    }

    // 화면 후처리 분위기: 결계 중인지, 위험 정도(0~1, 광차 체력 1·남은 시간 10초 이하)
    public void SetMood(bool boss, float danger)
    {
        if (!IsInitialized) return;

        Rig.SetMood(boss, danger);
    }

    // 배경색을 tint 쪽으로 strength(0~1)만큼 물들인다. 방 안 구간 분위기(습격, 결전 등)
    public void SetTint(float r, float g, float b, float strength)
    {
        if (!IsInitialized) return;
        if (_tintR == r && _tintG == g && _tintB == b && _tintStrength == strength) return;

        _tintR = r;
        _tintG = g;
        _tintB = b;
        _tintStrength = strength;
        Rig.SetTint(r, g, b, strength);
        ApplyBackgrounds();
    }

    // Main이 매 프레임 Flow 다음에 호출한다. 흔들림을 줄여 가며 카메라를 옮긴다.
    public void Tick(float deltaTime)
    {
        if (!IsInitialized) return;

        _clock += deltaTime;
        float x = 0f;
        float y = 0f;
        if (_shakeLeft > 0f)
        {
            _shakeLeft = Math.Max(0f, _shakeLeft - deltaTime);
            float power = _shake * (_shakeLeft / _shakeTime);
            x += (float)Math.Sin(_clock * 61f) * power;
            y += (float)Math.Cos(_clock * 47f) * power * 0.7f;
        }

        if (_jolt > 0f)
        {
            float amplitude = _jolt * _joltScale;
            if (_joltVertical)
            {
                y += (float)Math.Sin(_clock * 63f) * amplitude;
            }
            else
            {
                x += (float)Math.Sin(_clock * 73f) * amplitude;
                y += (float)Math.Cos(_clock * 61f) * amplitude;
            }

            _jolt = Math.Max(0f, _jolt - deltaTime);
        }

        if (_shudder > 0f)
        {
            // 시안 진폭 0.12는 카메라 거리 약 23 기준. 우리 카메라(14)에 맞춰 0.07로
            y += _shudder * (float)Math.Sin(_clock * 55f) * 0.07f;
            _shudder = Math.Max(0f, _shudder - deltaTime);
        }

        float back = 0f;
        float pitch = 0f;
        if (_kick > 0f)
        {
            float recoil = _kick * _kick * _kick;
            y += 0.15f * recoil * _kickScale;
            back += 0.19f * recoil * _kickScale;
            // 시선 0.2 아래(카메라 거리 약 5에서 2도 남짓)
            pitch += 2.3f * recoil * _kickScale;
            _kick = Math.Max(0f, _kick - deltaTime * 2.05f);
        }

        Rig.TickLook(deltaTime);

        // 결계 돌파: 구역 기준점에서 마녀(뒤쪽 z 4.1) 가슴께를 낮게 내려다본다. 프로토타입 시야각 38
        Rig.SetMotion(x, y, back, pitch, _rulePose, _ruleEye, _ruleTarget, _ruleFov, _push, _pushTarget, 22f, 8f, 38f);
    }

    // 아케이드 관문 덜컹(프로토타입 HellMinis hit()). vertical이면 위아래만(광산 특급)
    public void Jolt(float amount, float scale, bool vertical)
    {
        if (!IsInitialized) return;

        _jolt = Math.Max(_jolt, amount);
        _joltScale = scale;
        _joltVertical = vertical;
    }

    // 대장간 단조 완성 떨림(프로토타입 forge 카메라 impact)
    public void Shudder(float time)
    {
        if (!IsInitialized) return;

        _shudder = Math.Max(_shudder, time);
    }

    // 광차 피해 밀림(프로토타입 recoil = hit³). scale은 시안 카메라 대비 배율
    public void Kick(float scale)
    {
        if (!IsInitialized) return;

        _kick = 1f;
        _kickScale = scale;
    }

    // 규칙이 매 프레임 정하는 카메라 자리. use가 false면 맵 기본 카메라
    public void SetRulePose(bool use, WorldPosition eye, WorldPosition target, float fov)
    {
        _rulePose = use;
        _ruleEye = eye;
        _ruleTarget = target;
        _ruleFov = fov;
    }

    // 결계 돌파 연출에서 마녀 쪽으로 다가가기. amount 0이면 원래 자리
    public void SetPush(float amount, WorldPosition target)
    {
        _push = amount;
        _pushTarget = target;
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Rig.Shutdown();
        Rig = null;
        SlotCount = 0;
        IsInitialized = false;
    }
}
