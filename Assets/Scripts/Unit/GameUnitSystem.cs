// 플레이어 유닛의 배치와 외형을 관리한다. Unity 의존 코드는 GameUnitHelper에 있다.
// 유닛은 미니게임 칸(slot)마다 두 명씩 생성된다. 위치는 미니게임 규칙이 정하고 GameFlowSystem이 매 프레임 Place로 옮긴다.
// 외형은 GameDataSystem.Players의 형태(검, 지팡이, 프랍)를 따른다.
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

    public bool SpawnPlayers(int slot)
    {
        if (!IsInitialized) return false;

        return Units.Spawn(slot, Main.Instance.Data.GetFormIds()) > 0;
    }

    public void DespawnAll()
    {
        if (!IsInitialized) return;

        Units.DespawnAll();
    }

    public void Place(int slot, int playerIndex, WorldPosition position)
    {
        if (!IsInitialized) return;

        Units.Place(slot, playerIndex, position.X, position.Y, position.Z);
    }

    // 플레이어 형태가 바뀐 뒤 호출한다. 생성된 모든 칸의 유닛에 적용된다.
    public void RefreshAppearance()
    {
        if (!IsInitialized) return;

        string[] forms = Main.Instance.Data.GetFormIds();
        for (int i = 0; i < forms.Length; i++)
        {
            Units.ApplyForm(i, forms[i]);
        }
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Units.DespawnAll();
        Units = null;
        IsInitialized = false;
    }
}
