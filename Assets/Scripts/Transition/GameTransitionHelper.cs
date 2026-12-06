using UnityEngine;
using UnityEngine.UI;

// 컷씬 화면. 모든 UI 위에 그려지는 검은 화면을 페이드한다.
// 실제 컷씬(애니메이션, Timeline 등)으로 바꿀 때는 SetCover(0 = 열림, 1 = 완전히 가림)만 맞추면 된다.
// - 안개: 결계가 돌 때 게임 화면을 덮는 안개. HUD와 대사(정렬 100)보다 아래(정렬 50)에 그려 마녀 대사와 카운트다운은 보인다.
public sealed class GameTransitionHelper
{
    private const int SortingOrder = 1000;
    private const int FogOrder = 50;
    private GameObject _root;
    private GameObject _fogRoot;
    private Image _cover;

    private Image _veil;
    private RawImage _fogTile;
    private RawImage _fogLeft;
    private RawImage _fogRight;
    private bool _fogVisible = true;

    public void Initialize()
    {
        _root = new GameObject("Transition");
        Object.DontDestroyOnLoad(_root);

        Canvas canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        GameObject coverObject = new GameObject("Cover", typeof(RectTransform));
        coverObject.transform.SetParent(_root.transform, false);
        RectTransform rect = (RectTransform)coverObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        _cover = coverObject.AddComponent<Image>();
        _cover.color = Color.black;
        _cover.raycastTarget = false;

        BuildFog();
        SetFog(0f, 0f);
    }

    private static void Scale(GameObject root)
    {
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    private void BuildFog()
    {
        _fogRoot = new GameObject("WitchFog");
        Object.DontDestroyOnLoad(_fogRoot);
        Canvas canvas = _fogRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = FogOrder;
        Scale(_fogRoot);

        _veil = UIBuild.Panel(UIBuild.Fill("Veil", _fogRoot.transform), new Color(0.1f, 0.05f, 0.16f, 0f));

        Texture2D tile = Resources.Load<Texture2D>("BossIntro/fog");
        Texture2D side = Resources.Load<Texture2D>("BossIntro/fog_side");
        _fogTile = FogLayer("Tile", tile);
        _fogLeft = FogLayer("Left", side);
        _fogRight = FogLayer("Right", side);
        // 같은 그림을 좌우로 뒤집어 오른쪽에서 들어오는 안개로 쓴다.
        _fogRight.uvRect = new Rect(1f, 0f, -1f, 1f);
    }

    private RawImage FogLayer(string name, Texture2D texture)
    {
        RectTransform rect = UIBuild.Fill(name, _fogRoot.transform);
        RawImage image = rect.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        if (texture == null) image.enabled = false;
        return image;
    }

    public void SetCover(float amount)
    {
        if (_cover == null) return;

        _cover.color = new Color(0f, 0f, 0f, amount);
        _cover.enabled = amount > 0f;
    }

    // 결계 안개. amount 0 = 없음, 1 = 화면을 완전히 덮음. time은 안개가 흐르는 시계.
    public void SetFog(float amount, float time)
    {
        if (_fogRoot == null) return;

        bool visible = amount > 0.001f;
        if (!visible && !_fogVisible) return;
        _fogVisible = visible;
        if (_fogRoot.activeSelf != visible) _fogRoot.SetActive(visible);
        if (!visible) return;

        float eased = amount * amount * (3f - 2f * amount);
        // 끝 무렵에는 바탕 막이 화면을 완전히 가려 구역이 바뀌는 순간이 보이지 않는다.
        float veil = Mathf.Clamp01((amount - 0.45f) / 0.5f);
        _veil.color = new Color(0.1f, 0.05f, 0.16f, veil);

        _fogTile.color = new Color(1f, 1f, 1f, eased * 0.9f);
        _fogTile.uvRect = new Rect(time * 0.035f, time * 0.012f, 1.6f, 0.9f);

        // 양옆에서 밀려 들어와 가운데서 만난다(살짝 넘실거림).
        float sway = Mathf.Sin(time * 1.7f) * 0.015f;
        float roll = Mathf.Clamp01(amount * 1.2f);
        float reach = -1.25f + 1.25f * (1f - (1f - roll) * (1f - roll)) + sway;
        Slide(_fogLeft, reach, reach + 1.45f, eased);
        Slide(_fogRight, -0.45f - reach, 1f - reach, eased);
    }

    private static void Slide(RawImage image, float min, float max, float alpha)
    {
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(min, -0.05f);
        rect.anchorMax = new Vector2(max, 1.05f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha * 1.2f));
    }

    public void Shutdown()
    {
        if (_root != null) Object.Destroy(_root);
        if (_fogRoot != null) Object.Destroy(_fogRoot);
        _root = null;
        _fogRoot = null;
        _cover = null;
    }
}
