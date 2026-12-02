using UnityEngine;

// 카메라 의존 코드. 0번 칸은 활성 씬의 메인 카메라를 쓰고, 분할용 카메라는 필요할 때 활성 씬에 만든다.
public sealed class GameCameraHelper
{
    public const int MaxSlots = 3;

    private const string SettingsPath = "Camera/GameCameraSettings";

    private GameCameraSettings _settings;
    private bool _ownsSettings;
    private readonly Camera[] _cameras = new Camera[MaxSlots];

    public void Initialize()
    {
        _settings = Resources.Load<GameCameraSettings>(SettingsPath);
        if (_settings != null) return;

        Debug.LogWarning("Resources/" + SettingsPath + " 에셋을 찾을 수 없어 코드 기본값을 씁니다.");
        _settings = ScriptableObject.CreateInstance<GameCameraSettings>();
        _ownsSettings = true;
    }

    public void Bind()
    {
        Camera main = Camera.main;
        if (main == null)
        {
            // 씬에 MainCamera 태그 카메라가 없으면 활성 씬에 새로 만든다.
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            main = cameraObject.AddComponent<Camera>();
        }

        main.rect = new Rect(0f, 0f, 1f, 1f);
        _cameras[0] = main;
    }

    // 앞에서부터 count개 칸의 카메라를 켜고 나머지 분할용 카메라는 끈다.
    public void SetActiveCount(int count)
    {
        for (int i = 1; i < MaxSlots; i++)
        {
            if (i < count)
            {
                GetOrCreate(i).gameObject.SetActive(true);
            }
            else if (_cameras[i] != null)
            {
                _cameras[i].gameObject.SetActive(false);
            }
        }
    }

    private Camera GetOrCreate(int slot)
    {
        if (_cameras[slot] != null) return _cameras[slot];

        GameObject cameraObject = new GameObject("SplitCamera" + slot);
        _cameras[slot] = cameraObject.AddComponent<Camera>();
        return _cameras[slot];
    }

    // origin은 그 칸 미니게임의 기준점. 설정의 Target은 이 기준점에서의 상대 위치다.
    public void Apply(int slot, CameraViewType view, WorldPosition origin, float viewportX, float viewportWidth)
    {
        if (slot < 0 || slot >= MaxSlots) return;

        Camera camera = slot == 0 ? _cameras[0] : GetOrCreate(slot);
        if (camera == null) return;

        CameraViewSettings settings = _settings.Get(view);
        if (settings == null) return;

        // Target을 Pitch, Yaw 방향에서 Distance만큼 떨어져 바라본다.
        Vector3 target = new Vector3(origin.X, origin.Y, origin.Z) + settings.Target;
        Quaternion rotation = Quaternion.Euler(settings.Pitch, settings.Yaw, 0f);
        camera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * settings.Distance, rotation);

        camera.orthographic = settings.Orthographic;
        if (settings.Orthographic)
        {
            camera.orthographicSize = settings.OrthographicSize;
        }
        else
        {
            camera.fieldOfView = settings.FieldOfView;
        }

        camera.rect = new Rect(viewportX, 0f, viewportWidth, 1f);
    }

    public void SetBackground(int slot, CameraBackground background)
    {
        if (slot < 0 || slot >= MaxSlots || _cameras[slot] == null) return;

        Color color = _settings.NormalBackground;
        if (background == CameraBackground.Dim) color = _settings.DimBackground;
        else if (background == CameraBackground.Highlight) color = _settings.HighlightBackground;

        _cameras[slot].clearFlags = CameraClearFlags.SolidColor;
        _cameras[slot].backgroundColor = color;
    }

    // 분할용 카메라는 지우고 메인 카메라 참조만 놓는다.
    public void Unbind()
    {
        for (int i = 1; i < MaxSlots; i++)
        {
            if (_cameras[i] != null) Object.Destroy(_cameras[i].gameObject);
            _cameras[i] = null;
        }

        _cameras[0] = null;
    }

    public void Shutdown()
    {
        Unbind();

        if (_ownsSettings && _settings != null) Object.Destroy(_settings);
        _settings = null;
        _ownsSettings = false;
    }
}
