using UnityEngine;

// 플레이어 유닛 프리팹의 루트 컴포넌트. 프레임 처리는 GameUnitSystem.Tick에서 호출한다.
public sealed class PlayerUnit : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    // 임시값. DECISIONS.md 「임시값」 참고
    public float MoveSpeed = 5f;
    public Color BodyColor = Color.white;

    public int PlayerIndex;

    public void Initialize(int playerIndex)
    {
        PlayerIndex = playerIndex;
        ApplyColor();
    }

    // onGround면 바닥 평면(XZ), 아니면 화면 평면(XY)에서 움직인다. 입력의 위쪽이 +Y 또는 +Z다.
    public void Move(float x, float y, bool onGround, float deltaTime)
    {
        Vector3 direction = onGround ? new Vector3(x, 0f, y) : new Vector3(x, y, 0f);
        transform.position += direction * (MoveSpeed * deltaTime);
    }

    // 상호작용 동작은 미니게임이 정해지면 채운다. 로그는 입력 확인용이다.
    public void Interact()
    {
        Debug.Log(name + " 상호작용", this);
    }

    // 공유 머티리얼을 건드리지 않도록 프로퍼티 블록으로 색을 바꾼다.
    private void ApplyColor()
    {
        Renderer body = GetComponentInChildren<Renderer>();
        if (body == null) return;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        body.GetPropertyBlock(block);
        block.SetColor(BaseColorId, BodyColor);
        body.SetPropertyBlock(block);
    }
}
