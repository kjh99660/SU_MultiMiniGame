using System.Collections.Generic;

public enum BannerTone
{
    Normal,
    Good,
    Bad,
    Witch
}

// 화면에 잠깐 띄우는 문구를 모아 두는 곳. GameUISystem이 소유하고, Flow가 표시를 요청한다.
// 시간이 지나면 저절로 사라진다. 실제로 그리는 것은 DialoguePresenter → DialogueView다.
// - Intro: 방(관문) 시작 소개. 방 이름, 미션, 1P·2P가 할 일
// - Banner: 화면 가운데 큰 글자(시작!, 성공!, 강화, 변신 등)
// - Speech: 말풍선(마녀 대사)
// - Board: 아케이드 진행 기록(상점, 이벤트, 결과). 최근 몇 줄만 남긴다.
public sealed class UIFeed
{
    public const int BoardLines = 6;

    public string IntroHeading;
    public string IntroTitle;
    public string IntroVerb;
    public string IntroSword;
    public string IntroWand;
    public float IntroLeft;

    public string Banner;
    public BannerTone Tone;
    public float BannerLeft;
    public float BannerTime;

    // 화면 번쩍임(성공·실패, 큰 충돌)
    public float FlashR;
    public float FlashG;
    public float FlashB;
    public float FlashAlpha;
    public float FlashLeft;
    public float FlashTime;

    // 소개 카드 그림(Resources/UIIcons/<이름>). 없으면 null
    public string IntroIcon;

    public string Speaker;
    public string Speech;
    public float SpeechLeft;

    public readonly List<string> Board = new List<string>();
    public bool BoardVisible;

    public bool IntroVisible => IntroLeft > 0f;
    public bool BannerVisible => BannerLeft > 0f;
    public bool SpeechVisible => SpeechLeft > 0f;

    public void ShowIntro(string heading, string title, string verb, string sword, string wand, float seconds, string icon = null)
    {
        IntroIcon = icon;
        IntroHeading = heading;
        IntroTitle = title;
        IntroVerb = verb;
        IntroSword = sword;
        IntroWand = wand;
        IntroLeft = seconds;
    }

    public void HideIntro()
    {
        IntroLeft = 0f;
    }

    public void ShowBanner(string text, BannerTone tone, float seconds)
    {
        Banner = text;
        Tone = tone;
        BannerLeft = seconds;
        BannerTime = seconds;
    }

    public void Flash(float r, float g, float b, float alpha, float seconds)
    {
        if (FlashLeft > 0f && alpha < FlashAlpha * (FlashLeft / FlashTime)) return;

        FlashR = r;
        FlashG = g;
        FlashB = b;
        FlashAlpha = alpha;
        FlashLeft = seconds;
        FlashTime = seconds;
    }

    public void Say(string speaker, string text, float seconds)
    {
        Speaker = speaker;
        Speech = text;
        SpeechLeft = seconds;
    }

    public void Post(string line)
    {
        Board.Add(line);
        while (Board.Count > BoardLines) Board.RemoveAt(0);
    }

    public void ClearBoard()
    {
        Board.Clear();
    }

    public void Tick(float deltaTime)
    {
        if (IntroLeft > 0f) IntroLeft -= deltaTime;
        if (BannerLeft > 0f) BannerLeft -= deltaTime;
        if (SpeechLeft > 0f) SpeechLeft -= deltaTime;
        if (FlashLeft > 0f) FlashLeft -= deltaTime;
    }

    public void Clear()
    {
        IntroLeft = 0f;
        BannerLeft = 0f;
        SpeechLeft = 0f;
        FlashLeft = 0f;
        Board.Clear();
        BoardVisible = false;
    }
}
