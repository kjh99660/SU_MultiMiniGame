using UnityEngine;
using UnityEngine.UI;

// HUD 화면. 기준 해상도 1920×1080. 그림은 Resources/HudArt(아트 2026-12-07)
// 1줄(위): 왼쪽 방 이름판(title_small), 가운데 광차 코스 진행 막대(course_*), 오른쪽 모래시계 시간판(timer)
// 2줄: 점수판(score, "완료 / 목표")과 광차 공용 체력 하트(heart_*)
// 3줄(결계): 구역 상태판(plate_a)과 다음 회전 막대(bar_*)
// 아래: 아케이드 상태 글자, 지금 할 행동판(plate_b)과 그 양 끝 위 SPACE·ENTER 키 그림(깜빡임),
//       양쪽 1P·2P 칸(hp_1p·hp_2p): 이름, 강화 단계 하트, 프랍으로 바뀌면 마크(mark_*)
public sealed class HudView : IUIView<HudModel>
{
    private const int HeartSlots = 5;
    // 하트 칸 가운데(원본 366×108 그림 기준 x)
    private static readonly float[] SlotX = { 143f, 185f, 227f, 270f, 313f };
    private const float PanelWidth = 366f;
    private const float PanelHeight = 108f;
    private const float PanelScale = 1.2f;
    private const int CourseMarks = 8;

    private readonly RectTransform _root;
    private readonly Text _title;
    private readonly Text _score;
    private readonly RectTransform _scorePlate;
    private readonly Image[] _health = new Image[8];
    private readonly RectTransform _sectorPlate;
    private readonly Text _sectors;
    private readonly RectTransform _turnRow;
    private readonly Image _turnFill;
    private readonly RectTransform _course;
    private readonly RectTransform _courseTrack;
    private readonly Image _courseFill;
    private readonly RectTransform _courseCart;
    private readonly RectTransform[] _courseMarks = new RectTransform[CourseMarks];
    private readonly Image[] _courseMarkImages = new Image[CourseMarks];
    private readonly Text _time;
    private readonly Text _status;
    private readonly Image _hintPanel;
    private readonly Text _hint;
    private readonly Text _player1;
    private readonly Text _player2;
    private readonly Image[] _levels1 = new Image[HeartSlots];
    private readonly Image[] _levels2 = new Image[HeartSlots];
    private readonly Image _mark1;
    private readonly Image _mark2;
    private string _markName1;
    private string _markName2;
    private readonly Image _spaceKey;
    private readonly Image _enterKey;

    public HudView(Transform canvas)
    {
        _root = UIBuild.Fill("Hud", canvas);

        // 1줄: 방 이름판
        RectTransform head = UIBuild.Rect("Head", _root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(387f * 1.45f, 102f * 1.45f));
        UIBuild.Picture(head, "title_small");
        RectTransform titleRect = UIBuild.Fill("Title", head);
        titleRect.offsetMin = new Vector2(70f, 30f);
        titleRect.offsetMax = new Vector2(-70f, -30f);
        _title = UIBuild.Label(titleRect, 36, UIBuild.Gold, TextAnchor.MiddleCenter, true);
        _title.resizeTextForBestFit = true;
        _title.resizeTextMinSize = 18;
        _title.resizeTextMaxSize = 36;

        // 1줄: 광차 코스 진행 막대(가운데에서 조금 오른쪽, 방 이름판과 시간판 사이)
        _course = UIBuild.Rect("Course", _root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(110f, -40f), new Vector2(1116f * 0.74f, 97f * 0.74f));
        UIBuild.Picture(_course, "course_back", true);
        // 채움과 표시가 놓이는 안쪽 길(원본 기준 x 53 ~ 1030, y 42 ~ 70)
        _courseTrack = UIBuild.Rect("Track", _course, new Vector2(53f / 1116f, 27f / 97f), new Vector2(1030f / 1116f, 55f / 97f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        _courseFill = UIBuild.FillPicture(UIBuild.Fill("Fill", _courseTrack), "course_fill");
        for (int i = 0; i < CourseMarks; i++)
        {
            _courseMarks[i] = UIBuild.Rect("Mark" + i, _courseTrack, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
            _courseMarkImages[i] = UIBuild.Picture(_courseMarks[i], "course_gem_off");
            _courseMarkImages[i].preserveAspect = true;
            _courseMarks[i].gameObject.SetActive(false);
        }

        _courseCart = UIBuild.Rect("Cart", _courseTrack, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.42f), Vector2.zero, new Vector2(72f, 70f));
        UIBuild.Picture(_courseCart, "course_cart").preserveAspect = true;
        _course.gameObject.SetActive(false);

        // 1줄: 모래시계 시간판
        RectTransform clock = UIBuild.Rect("Clock", _root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -16f), new Vector2(246f * 1.25f, 90f * 1.25f));
        UIBuild.Picture(clock, "timer");
        RectTransform timeRect = UIBuild.Fill("Time", clock);
        timeRect.offsetMin = new Vector2(96f, 10f);
        timeRect.offsetMax = new Vector2(-18f, -10f);
        _time = UIBuild.Label(timeRect, 60, UIBuild.Paper, TextAnchor.MiddleCenter, true);

        // 2줄: 점수판, 체력 하트
        _scorePlate = UIBuild.Rect("Score", _root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -164f), new Vector2(198f * 0.95f, 90f * 0.95f));
        UIBuild.Picture(_scorePlate, "score");
        _score = UIBuild.Label(UIBuild.Fill("Text", _scorePlate, 12f), 44, UIBuild.Paper, TextAnchor.MiddleCenter, true);
        for (int i = 0; i < _health.Length; i++)
        {
            RectTransform heart = UIBuild.Rect("Heart" + i, _root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(240f + i * 52f, -207f), new Vector2(48f, 46f));
            _health[i] = UIBuild.Picture(heart, "heart_full");
            _health[i].preserveAspect = true;
            heart.gameObject.SetActive(false);
        }

        // 3줄(결계): 구역 상태판과 다음 회전 막대
        _sectorPlate = UIBuild.Rect("Sectors", _root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -258f), new Vector2(980f, 62f));
        UIBuild.Picture(_sectorPlate, "plate_a", true);
        RectTransform sectorText = UIBuild.Fill("Text", _sectorPlate);
        sectorText.offsetMin = new Vector2(40f, 4f);
        sectorText.offsetMax = new Vector2(-40f, -4f);
        _sectors = UIBuild.Label(sectorText, 26, UIBuild.Paper, TextAnchor.MiddleCenter);
        _sectors.resizeTextForBestFit = true;
        _sectors.resizeTextMinSize = 16;
        _sectors.resizeTextMaxSize = 26;

        _turnRow = UIBuild.Rect("Turn", _root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -328f), new Vector2(700f, 34f));
        UIBuild.Label(UIBuild.Rect("Label", _turnRow, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 0f)), 24, UIBuild.Witch, TextAnchor.MiddleCenter, true).text = "다음 회전";
        RectTransform bar = UIBuild.Rect("Bar", _turnRow, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        bar.offsetMin = new Vector2(150f, 0f);
        UIBuild.Picture(bar, "bar_back", true);
        // 채움은 막대 안쪽(원본 541×38에서 x 20~521, y 10~28)
        RectTransform fill = UIBuild.Rect("Fill", bar, new Vector2(20f / 541f, 10f / 38f), new Vector2(521f / 541f, 28f / 38f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        _turnFill = UIBuild.FillPicture(fill, "bar_fill");

        _status = UIBuild.Label(UIBuild.Rect("Status", _root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 198f), new Vector2(1000f, 44f)), 28, UIBuild.Gold, TextAnchor.MiddleCenter);

        // 아래: 지금 할 행동판
        // 양쪽 1P·2P 칸(폭 약 440) 사이에 들어가도록 폭 940
        RectTransform hint = UIBuild.Rect("Hint", _root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(940f, 78f));
        _hintPanel = UIBuild.Picture(hint, "plate_b", true);
        RectTransform hintText = UIBuild.Fill("Text", hint);
        hintText.offsetMin = new Vector2(46f, 6f);
        hintText.offsetMax = new Vector2(-46f, -6f);
        _hint = UIBuild.Label(hintText, 30, UIBuild.Paper, TextAnchor.MiddleCenter);
        _hint.resizeTextForBestFit = true;
        _hint.resizeTextMinSize = 18;
        _hint.resizeTextMaxSize = 30;

        // 행동판 양 끝 위 키 그림: 누를 차례면 깜빡인다(1P SPACE, 2P ENTER).
        _spaceKey = KeyPicture("SpaceKey", -380f, "key_space");
        _enterKey = KeyPicture("EnterKey", 380f, "key_enter");

        // 아래 양쪽 1P·2P 칸
        _player1 = PlayerPanel("Player1", false, "hp_1p", UIBuild.Sword, _levels1, out _mark1);
        _player2 = PlayerPanel("Player2", true, "hp_2p", UIBuild.Wand, _levels2, out _mark2);

        _root.gameObject.SetActive(false);
    }

    private Image KeyPicture(string name, float x, string art)
    {
        RectTransform rect = UIBuild.Rect(name, _root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 114f), new Vector2(142f * 1.2f, 60f * 1.2f));
        Image image = UIBuild.Picture(rect, art);
        image.preserveAspect = true;
        rect.gameObject.SetActive(false);
        return image;
    }

    // 하트 그림판(왼쪽 큰 하트 + 하트 다섯 칸)과 그 위 이름. right면 오른쪽 아래에 둔다.
    private Text PlayerPanel(string name, bool right, string art, Color color, Image[] levels, out Image mark)
    {
        float anchorX = right ? 1f : 0f;
        float width = PanelWidth * PanelScale;
        float height = PanelHeight * PanelScale;
        RectTransform panel = UIBuild.Rect(name, _root, new Vector2(anchorX, 0f), new Vector2(anchorX, 0f), new Vector2(anchorX, 0f), new Vector2(right ? -18f : 18f, 12f), new Vector2(width, height));
        UIBuild.Picture(panel, art);
        for (int i = 0; i < HeartSlots; i++)
        {
            RectTransform slot = UIBuild.Rect("Level" + i, panel, new Vector2(SlotX[i] / PanelWidth, 0.5f), new Vector2(SlotX[i] / PanelWidth, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f * PanelScale, 44f * PanelScale));
            levels[i] = UIBuild.Picture(slot, "heart_empty");
            levels[i].preserveAspect = true;
            slot.gameObject.SetActive(false);
        }

        // 프랍 변신 마크: 왼쪽 큰 하트 자리를 덮는다.
        RectTransform markRect = UIBuild.Rect("Mark", panel, new Vector2(55f / PanelWidth, 0.5f), new Vector2(55f / PanelWidth, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118f, 124f));
        mark = UIBuild.Picture(markRect, null);
        mark.preserveAspect = true;
        markRect.gameObject.SetActive(false);

        RectTransform label = UIBuild.Rect("Name", panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(-24f, 44f));
        return UIBuild.Label(label, 30, color, TextAnchor.MiddleCenter, true);
    }

    public void Show(HudModel model)
    {
        UIBuild.Show(_root, model.Visible);
        if (!model.Visible) return;

        UIBuild.Set(_title, model.Title);
        UIBuild.Show(_scorePlate, model.Needed > 0);
        UIBuild.Set(_score, model.Done + " / " + model.Needed);
        for (int i = 0; i < _health.Length; i++)
        {
            bool shown = i < model.HealthMax;
            UIBuild.Show(_health[i], shown);
            if (shown) _health[i].sprite = UIBuild.Art(i < model.Health ? "heart_full" : "heart_empty");
        }

        UIBuild.Show(_sectorPlate, model.Sectors != null);
        UIBuild.Set(_sectors, model.Sectors);
        UIBuild.Show(_turnRow, model.TurnFill >= 0f);
        if (model.TurnFill >= 0f) _turnFill.fillAmount = model.TurnFill;
        ShowCourse(model);

        UIBuild.Set(_time, model.Time);
        _time.color = model.TimeLow ? UIBuild.Danger : UIBuild.Paper;
        UIBuild.Show(_status, model.Status != null);
        UIBuild.Set(_status, model.Status);
        UIBuild.Show(_hintPanel, !string.IsNullOrEmpty(model.Hint));
        UIBuild.Set(_hint, model.Hint);

        UIBuild.Show(_player1.transform.parent, model.PlayerPanels);
        UIBuild.Show(_player2.transform.parent, model.PlayerPanels);
        UIBuild.Set(_player1, model.Player1);
        UIBuild.Set(_player2, model.Player2);
        ShowLevels(_levels1, model.Level1, model.LevelMax);
        ShowLevels(_levels2, model.Level2, model.LevelMax);
        ShowMark(_mark1, model.Mark1, ref _markName1);
        ShowMark(_mark2, model.Mark2, ref _markName2);

        float blink = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f));
        ShowKey(_spaceKey, model.SpaceKey, blink);
        ShowKey(_enterKey, model.EnterKey, blink);
    }

    // 광차 코스: 지나온 만큼 금빛으로 차고 광차 그림이 그 끝에 선다. 구간 표시는 지나면 금빛, 아직이면 보라(마지막 결전은 짙은 보라)
    private void ShowCourse(HudModel model)
    {
        bool visible = model.Course >= 0f;
        UIBuild.Show(_course, visible);
        if (!visible) return;

        float progress = Mathf.Clamp01(model.Course);
        _courseFill.fillAmount = progress;
        SetAlong(_courseCart, progress);
        for (int i = 0; i < CourseMarks; i++)
        {
            bool shown = model.CourseMarks != null && i < model.CourseMarkCount;
            UIBuild.Show(_courseMarks[i], shown);
            if (!shown) continue;

            float at = model.CourseMarks[i];
            SetAlong(_courseMarks[i], at);
            bool last = i == model.CourseMarkCount - 1;
            _courseMarkImages[i].sprite = UIBuild.Art(progress >= at ? "course_gem_on" : last ? "course_gem_violet" : "course_gem_off");
        }
    }

    private static void SetAlong(RectTransform rect, float at)
    {
        Vector2 anchor = new Vector2(Mathf.Clamp01(at), 0.5f);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
    }

    private static void ShowLevels(Image[] slots, int level, int max)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            bool shown = i < max;
            UIBuild.Show(slots[i], shown);
            if (shown) slots[i].sprite = UIBuild.Art(i < level ? "heart_full" : "heart_empty");
        }
    }

    private static void ShowMark(Image image, string name, ref string shown)
    {
        if (shown == name) return;

        shown = name;
        image.sprite = UIBuild.Art(name);
        image.color = Color.white;
        image.gameObject.SetActive(image.sprite != null);
    }

    private static void ShowKey(Image image, bool visible, float blink)
    {
        if (image.gameObject.activeSelf != visible) image.gameObject.SetActive(visible);
        if (!visible) return;

        image.color = new Color(1f, 1f, 1f, blink);
    }
}
