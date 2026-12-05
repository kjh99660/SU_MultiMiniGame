using UnityEngine;

// 플레이어 유닛 프리팹의 루트 컴포넌트. 위치는 미니게임 규칙이 정하고 GameUnitHelper가 Place로 옮긴다.
// 프랍으로 바뀌면 자기 메시를 숨기고 Resources/Forms의 모델을 자식으로 붙인다.
public sealed class PlayerUnit : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public Color BodyColor = Color.white;
    // 바닥에서 프리팹 기준점까지의 높이. 캡슐은 1, 큐브는 0.5
    public float HeightOffset = 1f;
    // 프랍 모델(높이 1로 정규화됨)의 크기 배율. 임시값
    public float FormScale = 1.4f;

    public int PlayerIndex;

    private MeshRenderer _renderer;
    private GameObject _form;

    public void Initialize(int playerIndex)
    {
        PlayerIndex = playerIndex;
        _renderer = GetComponent<MeshRenderer>();
        SetColor(BodyColor);
    }

    // position은 바닥 위의 발 위치다.
    public void Place(Vector3 position)
    {
        transform.position = position + Vector3.up * HeightOffset;
    }

    // model이 null이면 원래 외형으로 되돌린다.
    public void ApplyForm(GameObject model)
    {
        if (_form != null) Destroy(_form);
        _form = null;

        if (_renderer != null) _renderer.enabled = model == null;
        if (model == null) return;

        _form = Instantiate(model, transform);
        _form.name = model.name;
        _form.transform.localPosition = Vector3.down * HeightOffset / Mathf.Max(0.0001f, transform.localScale.y);
        _form.transform.localRotation = Quaternion.identity;
        _form.transform.localScale = Vector3.one * FormScale / Mathf.Max(0.0001f, transform.localScale.y);
    }

    // 공유 머티리얼을 건드리지 않도록 프로퍼티 블록으로 색을 바꾼다.
    private void SetColor(Color color)
    {
        if (_renderer == null) return;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        _renderer.GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        _renderer.SetPropertyBlock(block);
    }
}
