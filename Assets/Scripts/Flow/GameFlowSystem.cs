public enum GamePhase
{
    Initializing,
    Ready,
    ChangingScene,
    Playing,
    Stopped
}

public sealed class GameFlowSystem
{
    public bool IsInitialized;
    public GamePhase Phase = GamePhase.Stopped;

    public bool IsPlaying => IsInitialized && Phase == GamePhase.Playing;

    public void Initialize()
    {
        if (IsInitialized) return;

        Phase = GamePhase.Initializing;
        IsInitialized = true;
    }

    public void CompleteInitialization()
    {
        if (!IsInitialized) return;

        Phase = GamePhase.Ready;
    }

    public void BeginSceneChange()
    {
        if (!IsInitialized) return;

        Phase = GamePhase.ChangingScene;
    }

    public void CompleteSceneChange()
    {
        if (!IsInitialized || Phase != GamePhase.ChangingScene) return;

        Phase = GamePhase.Ready;
    }

    public void BeginGameplay()
    {
        if (!IsInitialized || Phase != GamePhase.Ready) return;

        Phase = GamePhase.Playing;
    }

    public void EndGameplay()
    {
        if (!IsInitialized || Phase != GamePhase.Playing) return;

        Phase = GamePhase.Ready;
    }

    public void Tick(float deltaTime)
    {
        if (!IsPlaying) return;

        // 로컬 진행 처리 자리
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Phase = GamePhase.Stopped;
        IsInitialized = false;
    }
}
