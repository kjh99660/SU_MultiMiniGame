using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// 유일한 진입점. 시스템 생성, 초기화 순서, 프레임 호출 순서, 씬 연결, 정리 순서를 이 파일에서 관리한다.
public sealed class Main : MonoBehaviour
{
    public static Main Instance;

    [Tooltip("플레이를 시작할 때 진행할 모드. 캠페인 또는 아케이드")]
    public GameMode Mode = GameMode.Campaign;

    public GameDataSystem Data;
    public GameAudioSystem Audio;
    public GameFlowSystem Flow;
    private GameSceneSystem _scene;
    public GameCameraSystem Camera;
    public GameUnitSystem Units;
    public GameInputSystem Input;
    public GameUISystem UI;
    public bool IsInitialized;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            Destroy(this);
            return;
        }

        if (transform.parent != null)
        {
            Debug.LogError("Main은 루트 GameObject에 있어야 합니다.", this);
            enabled = false;
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeSystems();
    }

    private void InitializeSystems()
    {
        Data = new GameDataSystem();
        Audio = new GameAudioSystem();
        Flow = new GameFlowSystem();
        _scene = new GameSceneSystem();
        Camera = new GameCameraSystem();
        Units = new GameUnitSystem();
        Input = new GameInputSystem();
        UI = new GameUISystem();

        try
        {
            // UI Helper가 Input을 Command 큐로 잡고, Input의 Handler가 Flow와 UI를 잡으므로 이 순서를 지킨다.
            Data.Initialize();
            Audio.Initialize();
            Flow.Initialize();
            _scene.Initialize();
            Camera.Initialize();
            Units.Initialize();
            UI.Initialize();
            Input.Initialize();

            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            SceneManager.sceneUnloaded += OnSceneUnloaded;

            BindActiveScene(SceneManager.GetActiveScene());
            Flow.CompleteInitialization();
            IsInitialized = true;

            StartPrototypeGameplay();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
            ShutdownSystems();
            enabled = false;
        }
    }

    private void Update()
    {
        if (!IsInitialized) return;

        Input.Tick();
        // 런, 마녀의 집, 컷씬, 흐름 이벤트 처리, 유닛 이동, 규칙의 효과음은 Flow.Tick 안에서 이 순서로 진행된다.
        // 음악 전환과 광차 바퀴 소리는 Audio.Tick에서 부드럽게 바꾼다.
        Flow.Tick(Time.deltaTime);
        // 플레이어 얼굴(빌보드 눈)이 카메라를 보게 하고 표정 시간을 줄인다.
        Units.Tick(Time.deltaTime);
        // 카메라 흔들림
        Camera.Tick(Time.deltaTime);
        Audio.Tick(Time.deltaTime);
        UI.Tick(Time.deltaTime);
    }

    private void OnActiveSceneChanged(Scene previous, Scene next)
    {
        BindActiveScene(next);
        StartPrototypeGameplay();
    }

    private void BindActiveScene(Scene next)
    {
        Input.Clear();
        Flow.StopRun();
        UI.UnbindScene();
        Flow.BeginSceneChange();

        if (next.IsValid() && next.isLoaded)
        {
            _scene.Bind(next.handle);
            Camera.BindScene();
            Audio.BindScene();
        }
        else
        {
            Camera.UnbindScene();
            _scene.Unbind();
        }

        Flow.CompleteSceneChange();
    }

    // 씬이 준비되면 런을 처음부터 시작한다.
    private void StartPrototypeGameplay()
    {
        if (!IsInitialized || _scene.Handle == 0) return;

        Flow.StartRun();
    }

    private void OnSceneUnloaded(Scene scene)
    {
        if (_scene.Handle == 0 || scene.handle != _scene.Handle) return;

        Input.Clear();
        Flow.StopRun();
        Camera.UnbindScene();
        _scene.Unbind();
        Flow.BeginSceneChange();
    }

    // 비동기 씬 로드 직전에 호출한다.
    public void PrepareSceneChange()
    {
        if (!IsInitialized) return;

        Input.Clear();
        UI.UnbindScene();
        Flow.StopRun();
        Camera.UnbindScene();
        _scene.Unbind();
        Flow.BeginSceneChange();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && IsInitialized) Input.Clear();
    }

    private void ShutdownSystems()
    {
        IsInitialized = false;

        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;

        // 초기화의 역순
        Input?.Shutdown();
        UI?.Shutdown();
        Units?.Shutdown();
        Camera?.Shutdown();
        _scene?.Shutdown();
        Flow?.Shutdown();
        Audio?.Shutdown();
        Data?.Shutdown();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        ShutdownSystems();
        Instance = null;
    }
}
