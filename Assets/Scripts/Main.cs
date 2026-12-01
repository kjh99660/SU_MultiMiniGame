using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// 유일한 진입점. 시스템 생성, 초기화 순서, 프레임 호출 순서, 씬 연결, 정리 순서를 이 파일에서 관리한다.
public sealed class Main : MonoBehaviour
{
    public static Main Instance;

    public GameDataSystem Data;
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
        Flow = new GameFlowSystem();
        _scene = new GameSceneSystem();
        Camera = new GameCameraSystem();
        Units = new GameUnitSystem();
        Input = new GameInputSystem();
        UI = new GameUISystem();

        try
        {
            // UI Helper가 Input을 Command 큐로 잡고, Input의 Handler가 Flow, UI, Units, Camera를 잡으므로 이 순서를 지킨다.
            Data.Initialize();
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
        Flow.Tick(Time.deltaTime);
        Units.Tick(Time.deltaTime);
        UI.Tick();
    }

    private void OnActiveSceneChanged(Scene previous, Scene next)
    {
        BindActiveScene(next);
        StartPrototypeGameplay();
    }

    private void BindActiveScene(Scene next)
    {
        Input.Clear();
        Units.DespawnPlayers();
        UI.UnbindScene();
        Flow.BeginSceneChange();

        if (next.IsValid() && next.isLoaded)
        {
            _scene.Bind(next.handle);
            Camera.BindScene();
        }
        else
        {
            Camera.UnbindScene();
            _scene.Unbind();
        }

        Flow.CompleteSceneChange();
    }

    // 프로토타입용: 씬이 준비되면 플레이어 두 명을 배치하고 바로 게임플레이를 시작한다.
    private void StartPrototypeGameplay()
    {
        if (!IsInitialized || _scene.Handle == 0) return;
        if (!Units.SpawnPlayers()) return;

        Flow.BeginGameplay();
    }

    private void OnSceneUnloaded(Scene scene)
    {
        if (_scene.Handle == 0 || scene.handle != _scene.Handle) return;

        Input.Clear();
        Units.DespawnPlayers();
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
        Units.DespawnPlayers();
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
        Data?.Shutdown();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        ShutdownSystems();
        Instance = null;
    }
}
