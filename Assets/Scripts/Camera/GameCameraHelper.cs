using UnityEngine;

// 카메라 의존 코드. 활성 씬의 메인 카메라를 잡아 설정 에셋의 값을 적용한다.
public sealed class GameCameraHelper
{
    private const string SettingsPath = "Camera/GameCameraSettings";

    private GameCameraSettings _settings;
    private bool _ownsSettings;
    private Camera _camera;

    public CameraViewType DefaultView => _settings.DefaultView;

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
        _camera = Camera.main;
        if (_camera != null) return;

        // 씬에 MainCamera 태그 카메라가 없으면 활성 씬에 새로 만든다.
        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        _camera = cameraObject.AddComponent<Camera>();
    }

    public void Apply(CameraViewType view)
    {
        if (_camera == null) return;

        CameraViewSettings settings = _settings.Get(view);
        if (settings == null) return;

        // Target을 Pitch, Yaw 방향에서 Distance만큼 떨어져 바라본다.
        Quaternion rotation = Quaternion.Euler(settings.Pitch, settings.Yaw, 0f);
        Vector3 position = settings.Target - rotation * Vector3.forward * settings.Distance;
        _camera.transform.SetPositionAndRotation(position, rotation);

        _camera.orthographic = settings.Orthographic;
        if (settings.Orthographic)
        {
            _camera.orthographicSize = settings.OrthographicSize;
        }
        else
        {
            _camera.fieldOfView = settings.FieldOfView;
        }

        _camera.rect = _settings.MainViewport;
    }

    public void Unbind()
    {
        _camera = null;
    }

    public void Shutdown()
    {
        Unbind();

        if (_ownsSettings && _settings != null) Object.Destroy(_settings);
        _settings = null;
        _ownsSettings = false;
    }
}
