using UnityEngine;
using UnityEngine.UI;

// 잠깐 띄우는 문구 화면. 기준 해상도 1920×1080
// 가운데: 방 소개 카드, 큰 글자(시작!, 성공!, 강화 등)
// 아래 가운데: 마녀 말풍선
// 오른쪽: 아케이드 진행 기록
public sealed class DialogueView : IUIView<DialogueModel>
{
    private readonly CanvasGroup _intro;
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

        // 방 소개 카드
        RectTransform intro = UIBuild.Rect("Intro", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1180f, 380f));
        UIBuild.Panel(intro, new Color(0.07f, 0.05f, 0.09f, 0.9f));
        _intro = intro.gameObject.AddComponent<CanvasGroup>();
        _intro.blocksRaycasts = false;
        _introHeading = UIBuild.Label(UIBuild.Rect("Heading", intro, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(-60f, 40f)), 30, UIBuild.Gold, TextAnchor.MiddleCenter);
        _introTitle = UIBuild.Label(UIBuild.Rect("Title", intro, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(-60f, 76f)), 60, UIBuild.Paper, TextAnchor.MiddleCenter, true);
        _introVerb = UIBuild.Label(UIBuild.Rect("Verb", intro, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -154f), new Vector2(-90f, 90f)), 28, UIBuild.Paper, TextAnchor.UpperCenter);
        _introSword = UIBuild.Label(UIBuild.Rect("Sword", intro, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(-90f, 46f)), 32, UIBuild.Sword, TextAnchor.MiddleLeft, true);
        _introWand = UIBuild.Label(UIBuild.Rect("Wand", intro, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(-90f, 46f)), 32, UIBuild.Wand, TextAnchor.MiddleLeft, true);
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
        _speaker = UIBuild.Label(UIBuild.Rect("Speaker", _speech, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-48f, 36f)), 26, UIBuild.Witch, TextAnchor.MiddleLeft, true);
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
        }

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
}
