using UnityEngine;
using UnityEngine.UI;

// 코드로 uGUI 요소를 만드는 도우미. View들이 같이 쓴다.
// 글꼴은 OS의 한글 글꼴(맑은 고딕 등)을 동적 글꼴로 쓴다. 없으면 Unity 기본 글꼴(LegacyRuntime)을 쓴다.
public static class UIBuild
{
    public static readonly Color Sword = new Color(1f, 0.67f, 0.42f, 1f);
    public static readonly Color Wand = new Color(0.52f, 0.95f, 0.85f, 1f);
    public static readonly Color Gold = new Color(1f, 0.86f, 0.47f, 1f);
    public static readonly Color Ink = new Color(0.07f, 0.05f, 0.09f, 0.78f);
    public static readonly Color Paper = new Color(1f, 0.95f, 0.85f, 1f);
    public static readonly Color Danger = new Color(1f, 0.45f, 0.5f, 1f);
    public static readonly Color Witch = new Color(0.8f, 0.55f, 1f, 1f);

    private static readonly string[] FontNames =
    {
        "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "AppleSDGothicNeo-Regular", "Noto Sans CJK KR", "Noto Sans KR", "NanumGothic", "Arial"
    };

    private static Font _font;

    public static Font Font
    {
        get
        {
            if (_font != null) return _font;

            _font = Font.CreateDynamicFontFromOSFont(FontNames, 32);
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _font;
        }
    }

    // 기획 웹 빌드의 키캡 글꼴(Galmuri11 Bold, SIL OFL). 없으면 기본 글꼴
    private static Font _pixel;

    public static Font Pixel
    {
        get
        {
            if (_pixel != null) return _pixel;

            _pixel = Resources.Load<Font>("Fonts/Galmuri11-Bold");
            if (_pixel == null) _pixel = Font;
            return _pixel;
        }
    }

    public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    // 부모를 꽉 채우는 영역. inset만큼 안쪽으로 줄인다.
    public static RectTransform Fill(string name, Transform parent, float inset = 0f)
    {
        RectTransform rect = Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
        return rect;
    }

    public static Image Panel(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Text Label(RectTransform rect, int size, Color color, TextAnchor anchor, bool bold = false, bool outline = true)
    {
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = Font;
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        // 글자가 칸 밖으로 나가지 않게 한다: 줄을 바꾸고, 그래도 넘치면 칸에 맞게 글자를 줄인다(최소 크기의 55%, 14 이상).
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMaxSize = size;
        text.resizeTextMinSize = Mathf.Max(14, Mathf.RoundToInt(size * 0.55f));
        text.supportRichText = false;
        text.raycastTarget = false;
        text.text = "";

        if (outline)
        {
            Outline line = rect.gameObject.AddComponent<Outline>();
            line.effectColor = new Color(0f, 0f, 0f, 0.85f);
            line.effectDistance = new Vector2(2f, -2f);
        }

        return text;
    }

    // 바뀔 때만 글자를 넣는다(매 프레임 다시 그리지 않도록).
    public static void Set(Text text, string value)
    {
        string next = value ?? "";
        if (text.text != next) text.text = next;
    }

    public static void Show(Component component, bool visible)
    {
        GameObject go = component.gameObject;
        if (go.activeSelf != visible) go.SetActive(visible);
    }

    // ---- 아트 그림(Resources/HudArt) ----
    private static readonly System.Collections.Generic.Dictionary<string, Sprite> Arts = new System.Collections.Generic.Dictionary<string, Sprite>();

    // 스프라이트로 임포트되지 않았으면 텍스처로 만든다(9-slice 테두리는 임포트 설정에서만 생긴다).
    public static Sprite Art(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (Arts.TryGetValue(name, out Sprite cached)) return cached;

        string path = "HudArt/" + name;
        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite == null)
        {
            Texture2D texture = Resources.Load<Texture2D>(path);
            if (texture != null) sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }

        if (sprite == null) Debug.LogWarning("Resources/" + path + " 그림을 찾을 수 없습니다.");
        Arts[name] = sprite;
        return sprite;
    }

    // 그림 한 장. sliced면 9-slice(테두리가 있는 그림만), 아니면 그대로 늘린다.
    public static Image Picture(RectTransform rect, string name, bool sliced = false)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = Art(name);
        image.raycastTarget = false;
        image.color = image.sprite != null ? Color.white : Ink;
        if (sliced && image.sprite != null && image.sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        return image;
    }

    // 왼쪽에서 오른쪽으로 차는 그림(fillAmount 0~1)
    public static Image FillPicture(RectTransform rect, string name)
    {
        Image image = Picture(rect, name);
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = 0;
        image.fillAmount = 0f;
        return image;
    }
}
