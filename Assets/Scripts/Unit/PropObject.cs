using UnityEngine;

// 맵에 놓이는 프랍. 프리팹은 Resources/Props에 있다.
// CanTransformInto가 true인 프랍만 패배한 플레이어가 바뀔 수 있다.
public sealed class PropObject : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public bool CanTransformInto;
    public Color Tint = Color.white;

    // Resources/Props 안의 프리팹 이름. 생성할 때 채운다.
    [HideInInspector] public string Key;

    public void ApplyTint()
    {
        Renderer body = GetComponentInChildren<Renderer>();
        if (body == null) return;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        body.GetPropertyBlock(block);
        block.SetColor(BaseColorId, Tint);
        body.SetPropertyBlock(block);
    }
}
