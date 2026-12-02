// 플레이어 유닛의 배치, 이동, 상호작용, 프랍 변신을 관리한다. Unity 의존 코드는 GameUnitHelper에 있다.
// 유닛은 미니게임 칸(slot)마다 두 명씩 생성된다. 마녀의 집에서는 세 칸에 각각 생성된다.
public sealed class GameUnitSystem
{
    public bool IsInitialized;
    public GameUnitHelper Units;
    // 플레이어 번호별로 변신한 프랍 키. null이면 원래 유닛. 런이 끝날 때까지 유지된다.
    public string[] PropKeys;

    public int PlayerCount => PropKeys == null ? 0 : PropKeys.Length;

    public void Initialize()
    {
        if (IsInitialized) return;

        PropKeys = new string[GameInputBindings.PlayerCount];
        Units = new GameUnitHelper();
        IsInitialized = true;
    }

    // 한 칸에 플레이어를 배치한다. positions는 플레이어 번호 순서다.
    public bool SpawnPlayers(int slot, WorldPosition[] positions)
    {
        if (!IsInitialized) return false;

        return Units.Spawn(slot, positions, PropKeys) > 0;
    }

    public void DespawnAll()
    {
        if (!IsInitialized) return;

        Units.DespawnAll();
    }

    // GameFlowSystem이 입력을 받는 칸과 이동 평면을 정해 호출한다.
    public void Tick(int slot, bool onGround, float deltaTime)
    {
        if (!IsInitialized || slot < 0) return;

        GameInputSystem input = Main.Instance.Input;
        for (int i = 0; i < PlayerCount; i++)
        {
            MovementInput move = input.GetMove(i);
            if (move.X == 0f && move.Y == 0f) continue;

            Units.Move(slot, i, move.X, move.Y, onGround, deltaTime);
        }
    }

    public void Interact(int slot, int playerIndex)
    {
        if (!IsInitialized) return;

        Units.Interact(slot, playerIndex);
    }

    // 생성된 모든 칸의 해당 플레이어 외형을 프랍으로 바꾼다.
    public void TransformInto(int playerIndex, string propKey)
    {
        if (!IsInitialized || playerIndex < 0 || playerIndex >= PlayerCount) return;

        PropKeys[playerIndex] = propKey;
        Units.ApplyAppearance(playerIndex, propKey);
    }

    public void ResetAppearance()
    {
        if (!IsInitialized) return;

        for (int i = 0; i < PlayerCount; i++)
        {
            PropKeys[i] = null;
            Units.ApplyAppearance(i, null);
        }
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Units.DespawnAll();
        Units = null;
        PropKeys = null;
        IsInitialized = false;
    }
}
