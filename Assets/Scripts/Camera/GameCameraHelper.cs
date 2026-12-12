using UnityEngine;

// 카메라 의존 코드. 0번 칸은 활성 씬의 메인 카메라를 쓰고, 분할용 카메라는 필요할 때 활성 씬에 만든다.
public sealed class GameCameraHelper
{
    public const int MaxSlots = 3;

    private const string SettingsPath = "Camera/GameCameraSettings";

    private GameCameraSettings _settings;
    private bool _ownsSettings;
    private readonly Camera[] _cameras = new Camera[MaxSlots];
    // 흔들림 없는 카메라 위치(Apply가 정한 자리)
    private readonly Vector3[] _bases = new Vector3[MaxSlots];
    private readonly Quaternion[] _baseRotations = new Quaternion[MaxSlots];
    private readonly float[] _baseFov = new float[MaxSlots];
    private Color _tint;
    private float _tintStrength;
    // 스카이박스(Resources/Sky/<이름>_mat, 위도·경도 파노라마). 없으면 단색 배경
    private const string SkyPath = "Sky/";
    private const string SkyShader = "Skybox/Panoramic";
    private Material _sky;
    private string _skyName;
    // 방별 화면 후처리(Volume). 하늘이 바뀌면 분위기도 바뀐다.
    private readonly GameLookHelper _look = new GameLookHelper();

    public void Initialize()
    {
        _look.Initialize();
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
        GameLookHelper.Prepare(main);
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
        GameLookHelper.Prepare(_cameras[slot]);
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
        _bases[slot] = camera.transform.position;
        _baseRotations[slot] = rotation;

        camera.orthographic = settings.Orthographic;
        if (settings.Orthographic)
        {
            camera.orthographicSize = settings.OrthographicSize;
        }
        else
        {
            camera.fieldOfView = settings.FieldOfView;
        }

        _baseFov[slot] = settings.FieldOfView;

        camera.rect = new Rect(viewportX, 0f, viewportWidth, 1f);
    }

    public void ApplyFree(WorldPosition target, float pitch, float distance, float fieldOfView)
    {
        Camera camera = _cameras[0];
        if (camera == null) return;

        Vector3 look = new Vector3(target.X, target.Y, target.Z);
        Quaternion rotation = Quaternion.Euler(pitch, 0f, 0f);
        camera.transform.SetPositionAndRotation(look - rotation * Vector3.forward * distance, rotation);
        _bases[0] = camera.transform.position;
        _baseRotations[0] = rotation;
        _baseFov[0] = fieldOfView;
        camera.orthographic = false;
        camera.fieldOfView = fieldOfView;
        camera.rect = new Rect(0f, 0f, 1f, 1f);
    }

    public void SetBackground(int slot, CameraBackground background)
    {
        if (slot < 0 || slot >= MaxSlots || _cameras[slot] == null) return;

        Color color = _settings.NormalBackground;
        if (background == CameraBackground.Dim) color = _settings.DimBackground;
        else if (background == CameraBackground.Highlight) color = _settings.HighlightBackground;

        if (_tintStrength > 0f) color = Color.Lerp(color, _tint, _tintStrength);
        _cameras[slot].backgroundColor = color;
        if (_sky == null)
        {
            _cameras[slot].clearFlags = CameraClearFlags.SolidColor;
            return;
        }

        // 스카이박스는 칸이 모두 같이 쓴다. 어둡게(Dim)는 노출을 낮추고, 방 분위기 물들임은 색조로
        _cameras[slot].clearFlags = CameraClearFlags.Skybox;
        if (slot != 0) return;

        // 씬이 바뀌면 RenderSettings가 그 씬 값으로 돌아가므로 다시 건다.
        if (RenderSettings.skybox != _sky) RenderSettings.skybox = _sky;
        float exposure = background == CameraBackground.Dim ? 0.55f : background == CameraBackground.Highlight ? 1.15f : 1f;
        _sky.SetFloat("_Exposure", exposure);
        Color neutral = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        _sky.SetColor("_Tint", _tintStrength > 0f ? Color.Lerp(neutral, _tint * 0.7f, _tintStrength) : neutral);
    }

    // 하늘(스카이박스)을 바꾼다. 이름이 비었거나 머티리얼·셰이더를 못 찾으면 단색 배경으로 돌아간다.
    public void SetSky(string name)
    {
        if (name == _skyName) return;

        _skyName = name;
        _look.SetSky(name);
        if (_sky != null) Object.Destroy(_sky);
        _sky = null;
        Material source = string.IsNullOrEmpty(name) ? null : Resources.Load<Material>(SkyPath + name + "_mat");
        if (source != null && source.shader != null && source.shader.name == SkyShader)
        {
            _sky = new Material(source);
        }
        else if (!string.IsNullOrEmpty(name))
        {
            // 머티리얼의 셰이더가 깨졌으면 코드로 만든다(빌드에서는 셰이더가 빠져 있을 수 있다).
            Texture2D texture = Resources.Load<Texture2D>(SkyPath + name);
            Shader shader = Shader.Find(SkyShader);
            if (texture != null && shader != null)
            {
                _sky = new Material(shader);
                _sky.SetTexture("_MainTex", texture);
                _sky.SetFloat("_Mapping", 1f);
                _sky.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
                _sky.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            }
            else
            {
                Debug.LogWarning("하늘 " + name + "을(를) 만들 수 없어 단색 배경을 씁니다.");
            }
        }

        RenderSettings.skybox = _sky;
    }

    // 결계 중인지, 위험 정도(0~1). 화면 비네트 색과 맥박
    public void SetMood(bool boss, float danger)
    {
        _look.SetMood(boss, danger);
    }

    public void TickLook(float deltaTime)
    {
        _look.Tick(deltaTime);
    }

    public void SetTint(float r, float g, float b, float strength)
    {
        _tint = new Color(r, g, b, 1f);
        _tintStrength = Mathf.Clamp01(strength);
    }

    // 카메라 움직임을 Apply가 정한 자리 위에 더한다(GameCameraSystem.Tick이 매 프레임).
    // x(오른쪽)·y(위)·back(뒤로): 흔들림과 뒤로 밀림, pitch: 아래로 더 숙임(도)
    // rulePose: 0번 칸 카메라를 규칙이 정한 자리(eye에서 target을 보고 시야각 fov)로 옮긴다(광차 뒤따라가기).
    // push(0~1): 0번 칸 카메라를 pushTarget을 내려다보는 자리(pushPitch, pushDistance, pushFov)로 옮긴다(결계 돌파 연출).
    public void SetMotion(float x, float y, float back, float pitch, bool rulePose, WorldPosition eye, WorldPosition target, float ruleFov,
        float push, WorldPosition pushTarget, float pushPitch, float pushDistance, float pushFov)
    {
        for (int i = 0; i < MaxSlots; i++)
        {
            Camera camera = _cameras[i];
            if (camera == null) continue;

            Vector3 position = _bases[i];
            Quaternion rotation = _baseRotations[i];
            float fov = _baseFov[i];
            if (i == 0 && rulePose)
            {
                position = new Vector3(eye.X, eye.Y, eye.Z);
                Vector3 look = new Vector3(target.X, target.Y, target.Z) - position;
                if (look.sqrMagnitude > 0.0001f) rotation = Quaternion.LookRotation(look, Vector3.up);
                fov = ruleFov;
                camera.orthographic = false;
            }

            if (i == 0 && push > 0f)
            {
                Quaternion near = Quaternion.Euler(pushPitch, 0f, 0f);
                Vector3 focus = new Vector3(pushTarget.X, pushTarget.Y, pushTarget.Z);
                position = Vector3.Lerp(position, focus - near * Vector3.forward * pushDistance, push);
                rotation = Quaternion.Slerp(rotation, near, push);
                fov = Mathf.Lerp(fov, pushFov, push);
            }

            rotation = rotation * Quaternion.Euler(pitch, 0f, 0f);
            position += rotation * new Vector3(x, y, -back);
            camera.transform.SetPositionAndRotation(position, rotation);
            if (!camera.orthographic && fov > 0f) camera.fieldOfView = fov;
        }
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

        _look.Shutdown();
        if (_ownsSettings && _settings != null) Object.Destroy(_settings);
        _settings = null;
        _ownsSettings = false;
    }
}
