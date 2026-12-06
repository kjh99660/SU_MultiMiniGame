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

    // 매 프레임 Flow.Tick(유닛 배치) 다음에 호출한다. 얼굴 빌보드와 표정 시간
    public void Tick(float deltaTime)
    {
        if (!IsInitialized) return;

        Units.Tick(deltaTime);
    }

    // 행동(통통 튐)·실수(움찔) 반응. playerIndex가 -1이면 두 사람 모두
    public void Pulse(int playerIndex, bool hurt)
    {
        if (!IsInitialized) return;

        Units.Pulse(playerIndex, hurt);
    }

    // 얼굴 표정. playerIndex가 -1이면 두 사람 모두, duration이 0이면 다음 표정 변경이나 재생성까지 유지
    public void SetMood(int playerIndex, FaceMood mood, float duration)
    {
        if (!IsInitialized) return;

        Units.SetMood(playerIndex, mood, duration);
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Units.DespawnAll();
        Units = null;
        IsInitialized = false;
    }
}
