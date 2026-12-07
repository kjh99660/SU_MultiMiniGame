using UnityEngine;
using UnityEngine.UI;

// 잠깐 띄우는 문구 화면. 기준 해상도 1920×1080
// 가운데: 방 소개 카드, 큰 글자(시작!, 성공!, 강화 등)
// 아래 가운데: 마녀 말풍선
// 오른쪽: 아케이드 진행 기록
public sealed class DialogueView : IUIView<DialogueModel>
{
    private readonly Image _flash;
    private readonly CanvasGroup _intro;
    private readonly Image _introIcon;
    private string _iconName;
    private readonly Text _introHeading;
    private readonly Text _introTitle;
    private readonly Text _introVerb;
    private readonly Text _introSword;
    private readonly Text _introWand;

    private readonly RectTransform _bannerRect;
    private readonly Text _banner;

    private readonly RectTransform _speech;
    private readonly Text _speaker;
    private readonly Text _speechText;

    private readonly RectTransform _board;
    private readonly Text _boardText;

    public DialogueView(Transform canvas)
    {
        RectTransform root = UIBuild.Fill("Dialogue", canvas);

        // 화면 번쩍임(글자들보다 뒤)
        _flash = UIBuild.Panel(UIBuild.Fill("Flash", root), new Color(1f, 1f, 1f, 0f));
        _flash.gameObject.SetActive(false);

        // 방 소개 카드. 위쪽 큰 글자(배너, y 170 위)와 아래쪽 HUD 안내(y -320 아래)를 피해 그 사이에 둔다.
        // 설명(Verb)은 한 문장마다 줄을 바꾼 여러 줄(최대 6~7줄)이라 칸을 넉넉히 두고, 넘치면 글자 크기를 줄인다(18~28). 조작법 두 줄은 카드 아래에 따로 둔다.
        RectTransform intro = UIBuild.Rect("Intro", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -75f), new Vector2(1400f, 490f));
        UIBuild.Panel(intro, new Color(0.07f, 0.05f, 0.09f, 0.9f));
        _intro = intro.gameObject.AddComponent<CanvasGroup>();
        _intro.blocksRaycasts = false;
        _introHeading = UIBuild.Label(UIBuild.Rect("Heading", intro, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(-300f, 34f)), 28, UIBuild.Gold, TextAnchor.MiddleCenter);
        _introTitle = UIBuild.Label(UIBuild.Rect("Title", intro, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(-300f, 62f)), 52, UIBuild.Paper, TextAnchor.MiddleCenter, true);
        _introVerb = UIBuild.Label(UIBuild.Rect("Verb", intro, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(-90f, 250f)), 28, UIBuild.Paper, TextAnchor.UpperCenter);
        _introVerb.resizeTextForBestFit = true;
        _introVerb.resizeTextMinSize = 18;
        _introVerb.resizeTextMaxSize = 28;
        _introVerb.verticalOverflow = VerticalWrapMode.Truncate;
        _introSword = UIBuild.Label(UIBuild.Rect("Sword", intro, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(-90f, 42f)), 30, UIBuild.Sword, TextAnchor.MiddleCenter, true);
        _introWand = UIBuild.Label(UIBuild.Rect("Wand", intro, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(-90f, 42f)), 30, UIBuild.Wand, TextAnchor.MiddleCenter, true);
        // 조작법은 한 줄. 길면 글자를 줄인다(20~30). 왼쪽에 1P WASD, 2P 방향키 그림(HudArt)을 둔다.
        Text[] controls = { _introSword, _introWand };
        string[] keyArts = { "key_wasd", "key_arrows" };
        for (int i = 0; i < controls.Length; i++)
        {
            RectTransform line = controls[i].rectTransform;
            // 왼쪽 키 그림 자리만큼 양쪽을 똑같이 비워 글자가 카드 가운데에 오게 한다.
            line.offsetMin = new Vector2(132f, line.offsetMin.y);
            line.offsetMax = new Vector2(-132f, line.offsetMax.y);
            RectTransform keys = UIBuild.Rect("Keys", intro, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(45f, line.anchoredPosition.y + 21f), new Vector2(72f, 46f));
            UIBuild.Picture(keys, keyArts[i]).preserveAspect = true;
            controls[i].resizeTextForBestFit = true;
            controls[i].resizeTextMinSize = 20;
            controls[i].resizeTextMaxSize = 30;
            controls[i].verticalOverflow = VerticalWrapMode.Truncate;
        }
        // 방 그림(왼쪽 위 모서리)
        _introIcon = UIBuild.Panel(UIBuild.Rect("Icon", intro, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -18f), new Vector2(112f, 112f)), Color.white);
        _introIcon.preserveAspect = true;
        _introIcon.gameObject.SetActive(false);
        intro.gameObject.SetActive(false);

        // 큰 글자
        _bannerRect = UIBuild.Rect("Banner", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(1600f, 160f));
        _banner = UIBuild.Label(_bannerRect, 92, UIBuild.Paper, TextAnchor.MiddleCenter, true);
        Outline thick = _bannerRect.GetComponent<Outline>();
        if (thick != null) thick.effectDistance = new Vector2(4f, -4f);
        _bannerRect.gameObject.SetActive(false);

        // 마녀 말풍선
        _speech = UIBuild.Rect("Speech", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 175f), new Vector2(1000f, 130f));
        UIBuild.Panel(_speech, new Color(0.16f, 0.07f, 0.22f, 0.92f));
        _speaker = UIBuild.Label(UIBuild.Rect("Speaker", _speech, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-48f, 36f)), 26, UIBuild.Witch, TextAnchor.MiddleCenter, true);
        _speechText = UIBuild.Label(UIBuild.Rect("Text", _speech, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(-48f, -44f)), 44, UIBuild.Paper, TextAnchor.MiddleCenter, true);
        _speech.gameObject.SetActive(false);

        // 아케이드 진행 기록
        _board = UIBuild.Rect("Board", root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 20f), new Vector2(760f, 420f));
        UIBuild.Panel(_board, UIBuild.Ink);
        _boardText = UIBuild.Label(UIBuild.Fill("Text", _board, 18f), 24, UIBuild.Paper, TextAnchor.LowerLeft, false, false);
        _board.gameObject.SetActive(false);
    }

    public void Show(DialogueModel model)
    {
        UIBuild.Show(_intro, model.Intro);
        if (model.Intro)
        {
            _intro.alpha = model.IntroAlpha;
            UIBuild.Set(_introHeading, model.IntroHeading);
            UIBuild.Set(_introTitle, model.IntroTitle);
            UIBuild.Set(_introVerb, model.IntroVerb);
            UIBuild.Set(_introSword, model.IntroSword);
            UIBuild.Set(_introWand, model.IntroWand);
            ShowIcon(_introIcon, model.IntroIcon, ref _iconName);
        }

        bool flash = model.FlashAlpha > 0.001f;
        if (_flash.gameObject.activeSelf != flash) _flash.gameObject.SetActive(flash);
        if (flash) _flash.color = new Color(model.FlashR, model.FlashG, model.FlashB, model.FlashAlpha);

        UIBuild.Show(_bannerRect, model.Banner);
        if (model.Banner)
        {
            UIBuild.Set(_banner, model.BannerText);
            Color color = model.Tone == BannerTone.Good ? UIBuild.Gold : model.Tone == BannerTone.Bad ? UIBuild.Danger : model.Tone == BannerTone.Witch ? UIBuild.Witch : UIBuild.Paper;
            color.a = model.BannerAlpha;
            _banner.color = color;
            _bannerRect.localScale = new Vector3(model.BannerScale, model.BannerScale, 1f);
        }

        UIBuild.Show(_speech, model.Speech);
        if (model.Speech)
        {
            UIBuild.Set(_speaker, model.Speaker);
            UIBuild.Set(_speechText, model.SpeechText);
        }

        UIBuild.Show(_board, model.Board);
        if (model.Board) UIBuild.Set(_boardText, model.BoardText);
    }

    // Resources/UIIcons/<이름> 그림. 스프라이트로 임포트되지 않았으면 텍스처로 만든다. 이름이 없거나 못 찾으면 숨긴다.
    private static readonly System.Collections.Generic.Dictionary<string, Sprite> Icons = new System.Collections.Generic.Dictionary<string, Sprite>();

    public static void ShowIcon(Image image, string name, ref string shown)
    {
        if (image == null || name == shown) return;

        shown = name;
        Sprite sprite = LoadIcon(name);
        image.sprite = sprite;
        image.gameObject.SetActive(sprite != null);
    }

    public static Sprite LoadIcon(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (Icons.TryGetValue(name, out Sprite cached)) return cached;

        string path = "UIIcons/" + name;
        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite == null)
        {
            Texture2D texture = Resources.Load<Texture2D>(path);
            if (texture != null) sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }

        Icons[name] = sprite;
        return sprite;
    }
}
