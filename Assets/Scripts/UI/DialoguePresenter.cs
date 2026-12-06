// 소개, 큰 글자, 말풍선, 아케이드 기록. 매 프레임 UIFeed를 읽어 DialogueModel을 만든다.
public sealed class DialoguePresenter : IPresenter
{
    private const float FadeTime = 0.35f;
    private const float PopTime = 0.18f;

    private IUIView<DialogueModel> _view;

    public void Initialize()
    {
        _view = Main.Instance.UI.Views?.Dialogue;
        UpdateRequest(UpdateType.All);
    }

    public void UpdateRequest(UpdateType type)
    {
        if (_view == null) return;
        if (type != UpdateType.All && type != UpdateType.Frame) return;

        _view.Show(Build(Main.Instance.UI.Feed));
    }

    public void Shutdown()
    {
        _view = null;
    }

    public static DialogueModel Build(UIFeed feed)
    {
        DialogueModel model = default;
        if (feed == null) return model;

        model.Intro = feed.IntroVisible;
        model.IntroHeading = feed.IntroHeading;
        model.IntroTitle = feed.IntroTitle;
        model.IntroVerb = feed.IntroVerb;
        model.IntroSword = feed.IntroSword;
        model.IntroWand = feed.IntroWand;
        model.IntroAlpha = Fade(feed.IntroLeft);
        model.IntroIcon = feed.IntroIcon;

        if (feed.FlashLeft > 0f && feed.FlashTime > 0f)
        {
            model.FlashR = feed.FlashR;
            model.FlashG = feed.FlashG;
            model.FlashB = feed.FlashB;
            model.FlashAlpha = feed.FlashAlpha * (feed.FlashLeft / feed.FlashTime);
        }

        model.Banner = feed.BannerVisible;
        model.BannerText = feed.Banner;
        model.Tone = feed.Tone;
        model.BannerAlpha = Fade(feed.BannerLeft);
        float age = feed.BannerTime - feed.BannerLeft;
        model.BannerScale = age < PopTime ? 1.25f - 0.25f * (age / PopTime) : 1f;

        model.Speech = feed.SpeechVisible;
        model.Speaker = feed.Speaker;
        model.SpeechText = feed.Speech;

        model.Board = feed.BoardVisible && feed.Board.Count > 0;
        model.BoardText = model.Board ? string.Join("\n", feed.Board) : null;
        return model;
    }

    private static float Fade(float left)
    {
        if (left <= 0f) return 0f;
        return left >= FadeTime ? 1f : left / FadeTime;
    }
}
