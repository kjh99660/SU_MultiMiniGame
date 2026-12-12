using UnityEngine;
using UnityEngine.UI;

// HUD 화면. 기준 해상도 1920×1080. 그림은 Resources/HudArt(아트 2026-12-07)
// 1줄(위): 왼쪽 방 이름판(title_small), 가운데 광차 코스 진행 막대(course_*), 오른쪽 모래시계 시간판(timer)
// 2줄: 점수판(score, "완료 / 목표")과 광차 공용 체력판(hp_1p 판에 하트 다섯 칸)
// 3줄(결계): 구역 상태판(plate_a)과 다음 회전 막대(bar_*)
// 아래: 상태 글자, 지금 할 행동판(plate_b)과 그 양 끝 위 SPACE·ENTER 키 그림(깜빡임)
// (아래 양쪽 1P·2P 칸은 2026-12-12에 없앰. 그 판 그림 hp_1p를 위 체력판으로 씀)
// 튜토리얼(기획 웹 빌드 cart-lesson을 뜯어 옴, 2026-12-12): 플레이어 모습 옆 "그림 + 키" 배지(web_cue_*, web_kbd_*, web_glyph_*)
// 첫 관문(광차)은 기존 그림 HUD를 숨기고 기획 웹 빌드 화면(WebHud)을 그린다(2026-12-12 웹 우선).
public sealed class HudView : IUIView<HudModel>
{
    private const int HeartSlots = 5;
    // 하트 칸 가운데(원본 366×108 그림 기준 x)
    private static readonly float[] SlotX = { 143f, 185f, 227f, 270f, 313f };
    private const float PanelWidth = 366f;
    private const float PanelHeight = 108f;
    private const float PanelScale = 0.95f;
    private const int CourseMarks = 8;

    private readonly RectTransform _root;
    private readonly RectTransform _classic;
    private readonly WebHud _web;
    private readonly Text _title;
    private readonly Text _score;
    private readonly RectTransform _scorePlate;
    private readonly RectTransform _healthPanel;
    private readonly Image[] _health = new Image[HeartSlots];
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
    private readonly Image _spaceKey;
    private readonly Image _enterKey;
    private readonly GuideBadge[] _badges = new GuideBadge[2];

    public HudView(Transform canvas)
    {
        _root = UIBuild.Fill("Hud", canvas);
        // 기존 그림 HUD. 웹 화면(첫 관문)에서는 통째로 숨긴다.
        _classic = UIBuild.Fill("Classic", _root);
        // 기획 웹 빌드 화면(첫 관문). 배지보다 아래에 그린다.
        _web = new WebHud(_root);

        // 1줄: 방 이름판
        RectTransform head = UIBuild.Rect("Head", _classic, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(387f * 1.45f, 102f * 1.45f));
        UIBuild.Picture(head, "title_small");
        RectTransform titleRect = UIBuild.Fill("Title", head);
        titleRect.offsetMin = new Vector2(70f, 30f);
        titleRect.offsetMax = new Vector2(-70f, -30f);
        _title = UIBuild.Label(titleRect, 36, UIBuild.Gold, TextAnchor.MiddleCenter, true);
        _title.resizeTextForBestFit = true;
        _title.resizeTextMinSize = 18;
        _title.resizeTextMaxSize = 36;

        // 1줄: 광차 코스 진행 막대(가운데에서 조금 오른쪽, 방 이름판과 시간판 사이)
        _course = UIBuild.Rect("Course", _classic, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(110f, -40f), new Vector2(1116f * 0.74f, 97f * 0.74f));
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
        RectTransform clock = UIBuild.Rect("Clock", _classic, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -16f), new Vector2(246f * 1.25f, 90f * 1.25f));
        UIBuild.Picture(clock, "timer");
        RectTransform timeRect = UIBuild.Fill("Time", clock);
        timeRect.offsetMin = new Vector2(96f, 10f);
        timeRect.offsetMax = new Vector2(-18f, -10f);
        _time = UIBuild.Label(timeRect, 60, UIBuild.Paper, TextAnchor.MiddleCenter, true);

        // 2줄: 점수판, 체력 하트
        _scorePlate = UIBuild.Rect("Score", _classic, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -164f), new Vector2(198f * 0.95f, 90f * 0.95f));
        UIBuild.Picture(_scorePlate, "score");
        _score = UIBuild.Label(UIBuild.Fill("Text", _scorePlate, 12f), 44, UIBuild.Paper, TextAnchor.MiddleCenter, true);
        // 체력판: 왼쪽 큰 하트 + 하트 다섯 칸(hp_1p). 점수판 오른쪽에 둔다.
        _healthPanel = UIBuild.Rect("Health", _classic, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(236f, -207f), new Vector2(PanelWidth * PanelScale, PanelHeight * PanelScale));
        UIBuild.Picture(_healthPanel, "hp_1p");
        for (int i = 0; i < HeartSlots; i++)
        {
            RectTransform slot = UIBuild.Rect("Heart" + i, _healthPanel, new Vector2(SlotX[i] / PanelWidth, 0.5f), new Vector2(SlotX[i] / PanelWidth, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f * PanelScale, 44f * PanelScale));
            _health[i] = UIBuild.Picture(slot, "heart_full");
            _health[i].preserveAspect = true;
            slot.gameObject.SetActive(false);
        }

        _healthPanel.gameObject.SetActive(false);

        // 3줄(결계): 구역 상태판과 다음 회전 막대
        _sectorPlate = UIBuild.Rect("Sectors", _classic, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -258f), new Vector2(980f, 62f));
        UIBuild.Picture(_sectorPlate, "plate_a", true);
        RectTransform sectorText = UIBuild.Fill("Text", _sectorPlate);
        sectorText.offsetMin = new Vector2(40f, 4f);
        sectorText.offsetMax = new Vector2(-40f, -4f);
        _sectors = UIBuild.Label(sectorText, 26, UIBuild.Paper, TextAnchor.MiddleCenter);
        _sectors.resizeTextForBestFit = true;
        _sectors.resizeTextMinSize = 16;
        _sectors.resizeTextMaxSize = 26;

        _turnRow = UIBuild.Rect("Turn", _classic, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -328f), new Vector2(700f, 34f));
        UIBuild.Label(UIBuild.Rect("Label", _turnRow, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 0f)), 24, UIBuild.Witch, TextAnchor.MiddleCenter, true).text = "다음 회전";
        RectTransform bar = UIBuild.Rect("Bar", _turnRow, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        bar.offsetMin = new Vector2(150f, 0f);
        UIBuild.Picture(bar, "bar_back", true);
        // 채움은 막대 안쪽(원본 541×38에서 x 20~521, y 10~28)
        RectTransform fill = UIBuild.Rect("Fill", bar, new Vector2(20f / 541f, 10f / 38f), new Vector2(521f / 541f, 28f / 38f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        _turnFill = UIBuild.FillPicture(fill, "bar_fill");

        _status = UIBuild.Label(UIBuild.Rect("Status", _classic, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 198f), new Vector2(1000f, 44f)), 28, UIBuild.Gold, TextAnchor.MiddleCenter);

        // 아래: 지금 할 행동판
        // 양쪽 1P·2P 칸(폭 약 440) 사이에 들어가도록 폭 940
        RectTransform hint = UIBuild.Rect("Hint", _classic, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(940f, 78f));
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

        // 튜토리얼 배지(HUD 맨 위에 그린다)
        for (int i = 0; i < _badges.Length; i++) _badges[i] = new GuideBadge(_root, i);

        _root.gameObject.SetActive(false);
    }

    private Image KeyPicture(string name, float x, string art)
    {
        RectTransform rect = UIBuild.Rect(name, _classic, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 114f), new Vector2(142f * 1.2f, 60f * 1.2f));
        Image image = UIBuild.Picture(rect, art);
        image.preserveAspect = true;
        rect.gameObject.SetActive(false);
        return image;
    }

    public void Show(HudModel model)
    {
        UIBuild.Show(_root, model.Visible);
        if (!model.Visible) return;

        UIBuild.Show(_classic, !model.Web);

        UIBuild.Set(_title, model.Title);
        UIBuild.Show(_scorePlate, model.Needed > 0);
        UIBuild.Set(_score, model.Done + " / " + model.Needed);
        UIBuild.Show(_healthPanel, model.HealthMax > 0);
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


        float blink = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f));
        ShowKey(_spaceKey, model.SpaceKey, blink);
        ShowKey(_enterKey, model.EnterKey, blink);
        _web.Show(model);
        ShowGuide(model);
    }

    // 배지는 화면의 플레이어 모습에 붙인다. 머리 위(탑승) 또는 몸 바깥쪽 옆(1P 왼쪽, 2P 오른쪽)
    private void ShowGuide(HudModel model)
    {
        Camera view = Camera.main;
        GameUnitHelper units = Main.Instance != null ? Main.Instance.Units?.Units : null;
        for (int i = 0; i < _badges.Length; i++)
        {
            string key = i == 0 ? model.GuideKey1 : model.GuideKey2;
            bool shown = !string.IsNullOrEmpty(key) && model.GuideSlot >= 0 && view != null && units != null;
            Vector2 at = default;
            if (shown) shown = Anchor(view, units, model.GuideSlot, i, model.GuideAbove, out at);
            _badges[i].Show(shown, at, key, model.GuideIcon, i == 0 ? model.GuideBreak : null, model.GuideLesson, model.GuideAbove);
        }
    }

    private static bool Anchor(Camera view, GameUnitHelper units, int slot, int player, bool above, out Vector2 at)
    {
        at = default;
        if (!units.TryGetBounds(slot, player, out Bounds bounds)) return false;

        Vector3 right = view.transform.right;
        Vector3 point;
        if (above) point = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        else
        {
            float side = Mathf.Abs(bounds.extents.x * right.x) + Mathf.Abs(bounds.extents.z * right.z);
            point = bounds.center + right * (player == 0 ? -side : side);
        }

        Vector3 viewport = view.WorldToViewportPoint(point);
        if (viewport.z <= 0f) return false;

        at = new Vector2(Mathf.Clamp(viewport.x, 0.03f, 0.97f), Mathf.Clamp(viewport.y, 0.08f, 0.86f));
        return true;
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

    private static void ShowKey(Image image, bool visible, float blink)
    {
        if (image.gameObject.activeSelf != visible) image.gameObject.SetActive(visible);
        if (!visible) return;

        image.color = new Color(1f, 1f, 1f, blink);
    }
}

// 튜토리얼 배지 하나(웹 .cart-lesson): 테두리 판 안에 [그림][키캡], 1P 바위 분쇄 키는 아래 작은 글자.
// 웹 1920 폭 기준 글자 크기: 수업 30, 평소 23. 키캡은 베이지(#d7c8a8)에 Galmuri11 굵게(0.84em), 글자 #26383a.
// 탑승 배지(웹 캔버스 그림): 키캡 없이 큰 글자(52)만 테두리 판 안에, 아래에 꺾쇠 꼬리
public sealed class GuideBadge
{
    private const float LessonSize = 30f;
    private const float CueSize = 23f;
    private const float BoardSize = 52f;
    private static readonly Color[] Tints = { new Color(1f, 0.79f, 0.39f, 1f), new Color(0.47f, 0.94f, 1f, 1f) };
    private static readonly Color KeyInk = new Color(0.149f, 0.22f, 0.227f, 1f);

    private readonly RectTransform _rect;
    private readonly RectTransform _icon;
    private readonly Image _iconImage;
    private readonly RectTransform _cap;
    private readonly Text _key;
    private readonly Text _big;
    private readonly Text _small;
    private readonly RectTransform _tail;
    private readonly int _player;
    private string _signature;

    public GuideBadge(Transform parent, int player)
    {
        _player = player;
        string suffix = player == 0 ? "p1" : "p2";
        _rect = UIBuild.Rect("Guide" + (player + 1), parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 60f));
        UIBuild.Picture(_rect, "web_cue_" + suffix, true).pixelsPerUnitMultiplier = 2f;

        _icon = UIBuild.Rect("Icon", _rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.one * 40f);
        _iconImage = UIBuild.Panel(_icon, Tints[player]);
        _iconImage.preserveAspect = true;

        _cap = UIBuild.Rect("Key", _rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(60f, 40f));
        UIBuild.Picture(_cap, "web_kbd_" + suffix, true).pixelsPerUnitMultiplier = 2f;
        RectTransform keyRect = UIBuild.Fill("Text", _cap);
        keyRect.offsetMin = new Vector2(0f, 2f);
        _key = UIBuild.Label(keyRect, 24, KeyInk, TextAnchor.MiddleCenter, true, false);
        _key.font = UIBuild.Pixel;
        _key.resizeTextForBestFit = false;
        _key.horizontalOverflow = HorizontalWrapMode.Overflow;

        _big = UIBuild.Label(UIBuild.Fill("Big", _rect), 52, Tints[player], TextAnchor.MiddleCenter, true, false);
        _big.resizeTextForBestFit = false;
        _big.horizontalOverflow = HorizontalWrapMode.Overflow;

        _small = UIBuild.Label(UIBuild.Rect("Or", _rect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 30f)), 18, Tints[player], TextAnchor.MiddleCenter, true, false);
        _small.resizeTextForBestFit = false;
        _small.horizontalOverflow = HorizontalWrapMode.Overflow;

        _tail = UIBuild.Rect("Tail", _rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(30f, 20f));
        UIBuild.Picture(_tail, "web_tail_" + suffix);

        _rect.gameObject.SetActive(false);
    }

    public void Show(bool visible, Vector2 viewport, string key, string icon, string small, bool lesson, bool above)
    {
        UIBuild.Show(_rect, visible);
        if (!visible) return;

        string signature = key + "|" + icon + "|" + small + "|" + lesson + "|" + above;
        if (signature != _signature)
        {
            _signature = signature;
            if (above) LayoutBoard(key);
            else Layout(key, icon, small, lesson);
            UIBuild.Show(_tail, above);
        }

        // 1P는 몸 왼쪽에 오른쪽 끝을, 2P는 몸 오른쪽에 왼쪽 끝을 붙인다. 머리 위면 아래 가운데(꼬리)를 붙인다.
        _rect.anchorMin = viewport;
        _rect.anchorMax = viewport;
        if (above)
        {
            _rect.pivot = new Vector2(0.5f, 0f);
            _rect.anchoredPosition = new Vector2(0f, 34f);
        }
        else
        {
            _rect.pivot = new Vector2(_player == 0 ? 1f : 0f, 0.5f);
            _rect.anchoredPosition = new Vector2(_player == 0 ? -10f : 10f, 0f);
        }
    }

    private void LayoutBoard(string key)
    {
        UIBuild.Show(_icon, false);
        UIBuild.Show(_cap, false);
        UIBuild.Show(_small, false);
        UIBuild.Show(_big, true);
        _big.fontSize = Mathf.RoundToInt(BoardSize);
        _big.text = key ?? "";
        _rect.sizeDelta = new Vector2(Mathf.Max(90f, _big.preferredWidth + 36f), 86f);
    }

    // 웹 CSS: padding .28em .4em, 칸 사이 .35em, 그림 1.36em, 키캡 글자 .84em, padding 1px 5px 2px(아래 테두리 2px)
    private void Layout(string key, string icon, string small, bool lesson)
    {
        UIBuild.Show(_big, false);
        UIBuild.Show(_cap, true);
        float size = lesson ? LessonSize : CueSize;
        _key.fontSize = Mathf.RoundToInt(size * 0.84f);
        _key.text = key ?? "";
        _small.fontSize = Mathf.RoundToInt(size * 0.75f);
        _small.text = string.IsNullOrEmpty(small) ? "" : "또는 " + small;
        UIBuild.Show(_small, !string.IsNullOrEmpty(small));

        float padX = size * (lesson ? 0.4f : 0.3f) + 2f;
        float padY = size * (lesson ? 0.28f : 0.18f) + 2f;
        float gap = size * 0.35f;
        float iconSize = size * 1.36f;
        float capWidth = Mathf.Max(size * 1.0f, _key.preferredWidth + 10f);
        float capHeight = size * 0.84f * 1.3f + 3f;
        Sprite sprite = string.IsNullOrEmpty(icon) ? null : UIBuild.Art("web_glyph_" + icon);
        bool hasIcon = sprite != null;
        UIBuild.Show(_icon, hasIcon);
        if (hasIcon) _iconImage.sprite = sprite;

        float row = Mathf.Max(hasIcon ? iconSize : 0f, capHeight);
        float smallHeight = string.IsNullOrEmpty(small) ? 0f : size * 0.75f * 1.3f;
        float width = padX * 2f + (hasIcon ? iconSize + gap : 0f) + capWidth;
        width = Mathf.Max(width, string.IsNullOrEmpty(small) ? 0f : _small.preferredWidth + padX * 2f);
        float height = padY * 2f + row + smallHeight;
        _rect.sizeDelta = new Vector2(width, height);

        float content = (hasIcon ? iconSize + gap : 0f) + capWidth;
        float left = (width - content) * 0.5f;
        float y = -(padY + row * 0.5f);
        _icon.sizeDelta = new Vector2(iconSize, iconSize);
        _icon.anchoredPosition = new Vector2(left, y);
        _cap.sizeDelta = new Vector2(capWidth, capHeight);
        _cap.anchoredPosition = new Vector2(left + (hasIcon ? iconSize + gap : 0f), y);
        RectTransform smallRect = _small.rectTransform;
        smallRect.sizeDelta = new Vector2(0f, smallHeight);
        smallRect.anchoredPosition = new Vector2(0f, padY);
    }
}
