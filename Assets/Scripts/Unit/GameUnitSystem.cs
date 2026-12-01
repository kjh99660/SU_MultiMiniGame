// 플레이어 유닛의 배치, 이동, 상호작용을 관리한다. Unity 의존 코드는 GameUnitHelper에 있다.
public sealed class GameUnitSystem
{
    public bool IsInitialized;
    public GameUnitHelper Units;

    public void Initialize()
    {
        if (IsInitialized) return;

        Units = new GameUnitHelper();
        IsInitialized = true;
    }

    // 활성 씬에 플레이어 프리팹을 배치한다. 하나도 배치하지 못하면 false
    public bool SpawnPlayers()
    {
        if (!IsInitialized) return false;

        Units.Despawn();
        return Units.Spawn(GameInputBindings.PlayerCount) > 0;
    }

    public void DespawnPlayers()
    {
        if (!IsInitialized) return;

        Units.Despawn();
    }

    public void Tick(float deltaTime)
    {
        if (!IsInitialized || !Main.Instance.Flow.IsPlaying) return;

        GameInputSystem input = Main.Instance.Input;
        // 이동 평면은 현재 카메라 환경을 따른다.
        bool onGround = Main.Instance.Camera.MovesOnGround;

        for (int i = 0; i < Units.PlayerCount; i++)
        {
            MovementInput move = input.GetMove(i);
            if (move.X == 0f && move.Y == 0f) continue;

            Units.Move(i, move.X, move.Y, onGround, deltaTime);
        }
    }

    public void Interact(int playerIndex)
    {
        if (!IsInitialized) return;

        Units.Interact(playerIndex);
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Units.Despawn();
        Units = null;
        IsInitialized = false;
    }
}
