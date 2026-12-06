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
    public void ShowSingle(CameraViewType view, WorldPosition origin)
    {
        if (!IsInitialized) return;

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
    public void ShowFree(WorldPosition target, float pitch, float distance, float fieldOfView)
    {
        if (!IsInitialized) return;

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
            x = (float)Math.Sin(_clock * 61f) * power;
            y = (float)Math.Cos(_clock * 47f) * power * 0.7f;
        }

        Rig.SetShake(x, y);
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
