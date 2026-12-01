public sealed class GameSceneSystem
{
    public bool IsInitialized;

    // 바인딩된 씬이 없으면 0
    public int Handle;

    public void Initialize()
    {
        if (IsInitialized) return;

        Unbind();
        IsInitialized = true;
    }

    public void Bind(int sceneHandle)
    {
        if (!IsInitialized) return;

        Handle = sceneHandle;
    }

    public void Unbind()
    {
        Handle = 0;
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Unbind();
        IsInitialized = false;
    }
}
