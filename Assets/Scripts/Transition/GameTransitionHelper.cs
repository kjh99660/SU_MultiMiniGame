using UnityEngine;
using UnityEngine.UI;

// 컷씬 화면. 지금은 모든 UI 위에 그려지는 검은 화면을 페이드한다.
// 실제 컷씬(애니메이션, Timeline 등)으로 바꿀 때는 SetCover(0 = 열림, 1 = 완전히 가림)만 맞추면 된다.
public sealed class GameTransitionHelper
{
    private const int SortingOrder = 1000;

    private GameObject _root;
    private Image _cover;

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
    }

    public void SetCover(float amount)
    {
        if (_cover == null) return;

        _cover.color = new Color(0f, 0f, 0f, amount);
        _cover.enabled = amount > 0f;
    }

    public void Shutdown()
    {
        if (_root != null) Object.Destroy(_root);
        _root = null;
        _cover = null;
    }
}
