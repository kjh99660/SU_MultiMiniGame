using UnityEngine;
using UnityEngine.UI;

// 기획 웹 빌드(「협동 게임 지옥」 HTML) 화면을 그대로 옮긴 HUD. 첫 관문(미친 폭주 광차)에서 기존 그림 HUD 대신 쓴다(2026-12-12 웹 우선).
// 자리와 크기는 웹을 1920×1080 창으로 띄웠을 때의 픽셀 값 그대로다(캔버스 기준 해상도가 같다). 좌표는 왼쪽 위 기준.
// 그림은 웹 화면에서 요소를 그대로 찍어 뜯은 Resources/HudArt/web_* 이고, 바뀌는 글자와 칸만 코드로 그린다.
// - 위 왼쪽: 관문 탭(web_track_1~4, 01 광차 · 02 · 03 · 04)
// - 위 가운데: 계기판(web_dash: 운행 단계, 시계 + 남은 시간, 하트 다섯, 주행 거리 선)과 그 아래 알림 띠
// - 위 오른쪽: 설정·소리·전체 화면 버튼 그림(web_header_tools. 누를 수는 없다)
// - 아래: 어두운 띠, 왼쪽 1P 카드·오른쪽 2P 카드(web_player_p1·p2, 초상 포함, 이름만 글자), 가운데 부위 띠(web_parts, 칸 web_pip_*)
// - 소개 카드(web_gate_card): 문장, 제목·부제, 미리보기 그림, 1P·2P 역할과 키, 가운데 자물쇠 고리(양쪽 반원이 꾹 누르는 만큼 참)
// - 3·2·1 숫자판(web_count)
public sealed class WebHud
{
    private static readonly Color P1 = Rgb(255, 207, 112);
    private static readonly Color P2 = Rgb(118, 242, 216);
    private static readonly Color Cream = Rgb(248, 233, 201);

    private readonly RectTransform _root;
    private readonly Image _track;
    private int _stage = -1;
    private readonly Text _name1;
    private readonly Text _name2;
    private readonly Text _partsLabel;
    private readonly Image[] _pips1 = new Image[5];
    private readonly Image[] _pips2 = new Image[5];

    private readonly RectTransform _dash;
    private readonly Text _ride;
    private readonly Image _clockIcon;
    private readonly Text _clock;
    private readonly Image[] _hearts = new Image[5];
    private readonly RectTransform _route;
    private readonly RectTransform _feedback;
    private readonly Image _feedbackBack;
    private readonly Image _feedbackBar;
    private readonly Text _feedbackText;

    private readonly RectTransform _count;
    private readonly Text _countNumber;
    private readonly Text _countTitle;

    private readonly RectTransform _card;
    private readonly Image _crest;
    private string _crestName;
    private readonly Text _title;
    private readonly Text _sub;
    private readonly Image _preview;
    private string _previewName;
    private readonly Text _verb;
    private readonly Seat[] _seats = new Seat[2];
    private readonly Image _fill1;
    private readonly Image _fill2;
    private readonly Image _seal;

    private sealed class Seat
    {
        public Text Player;
        public Text Form;
        public RectTransform Role;
        public Text RoleText;
        public RectTransform Key;
        public Text KeyText;
    }

    public WebHud(Transform parent)
    {
        _root = UIBuild.Fill("Web", parent);

        // 아래 어두운 띠(웹 화면은 3D가 위 1044까지)
        UIBuild.Panel(At(_root, "Band", 0f, 1044f, 1920f, 36f), Rgb(21, 20, 26));

        _track = Art(_root, "Track", "web_track_1", 10f, 7f, 380f, 60f);
        Art(_root, "Tools", "web_header_tools", 1778f, 0f, 142f, 46f);

        // 1P·2P 카드
        Art(_root, "Player1", "web_player_p1", 21f, 949f, 163f, 110f);
        Art(_root, "Player2", "web_player_p2", 1705f, 949f, 194f, 110f);
        Label(_root, "Seat1", 136f, 979f, 60f, 21f, 15, Rgb(235, 187, 146), TextAnchor.MiddleLeft).text = "• 1P";
        Label(_root, "Seat2", 1683f, 979f, 100f, 21f, 15, Rgb(139, 212, 196), TextAnchor.MiddleRight).text = "• 2P";
        _name1 = Label(_root, "Name1", 136f, 1002f, 160f, 27f, 23, Rgb(255, 242, 223), TextAnchor.MiddleLeft);
        _name2 = Label(_root, "Name2", 1583f, 1002f, 200f, 27f, 23, Rgb(255, 242, 223), TextAnchor.MiddleRight);

        // 부위 띠
        Art(_root, "Parts", "web_parts", 854f, 1046f, 212f, 27f);
        _partsLabel = Label(_root, "PartsLabel", 863f, 1051f, 62f, 16f, 13, Cream, TextAnchor.MiddleLeft);
        Label(_root, "Parts1", 927f, 1051f, 18f, 16f, 13, P1, TextAnchor.MiddleLeft).text = "1P";
        Label(_root, "Parts2", 994f, 1051f, 18f, 16f, 13, P2, TextAnchor.MiddleLeft).text = "2P";
        for (int i = 0; i < 5; i++)
        {
            _pips1[i] = Tinted(_root, "Pip1", "web_pip_off", 944f + 9f * i, 1055f, 7f, 9f, P1);
            _pips2[i] = Tinted(_root, "Pip2", "web_pip_off", 1014f + 9f * i, 1055f, 7f, 9f, P2);
        }

        // 계기판
        _dash = Art(_root, "Dash", "web_dash", 807f, 9f, 306f, 43f).rectTransform;
        _ride = Label(_root, "Ride", 820f, 18f, 76f, 16f, 13, Rgb(245, 197, 138), TextAnchor.MiddleLeft, _dash);
        _clockIcon = Tinted(_root, "ClockIcon", "web_glyph_timer", 899f, 18f, 15f, 15f, Rgb(183, 191, 186), _dash);
        _clock = Label(_root, "Clock", 918f, 16f, 70f, 19f, 15, Rgb(248, 234, 210), TextAnchor.MiddleLeft, _dash);
        for (int i = 0; i < _hearts.Length; i++) _hearts[i] = Tinted(_root, "Heart", "web_heart", 1007f + 19f * i, 18f, 16f, 16f, Rgb(255, 136, 136), _dash);
        UIBuild.Panel(At(_root, "Journey", 820f, 41f, 279f, 3f, _dash), Rgb(72, 87, 87));
        _route = At(_root, "Route", 820f, 41f, 0f, 3f, _dash);
        UIBuild.Panel(_route, Rgb(246, 199, 128));

        // 알림 띠(계기판 아래 8)
        _feedback = UIBuild.Rect("Feedback", _root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(200f, 25f));
        _feedbackBack = UIBuild.Panel(_feedback, Rgb(16, 35, 43, 0.93f));
        _feedbackBar = UIBuild.Panel(UIBuild.Rect("Bar", _feedback, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(2f, 0f)), Color.white);
        _feedbackText = UIBuild.Label(UIBuild.Fill("Text", _feedback), 13, Color.white, TextAnchor.MiddleCenter, true, false);
        _feedbackText.resizeTextForBestFit = false;
        _feedbackText.horizontalOverflow = HorizontalWrapMode.Overflow;

        // 3·2·1
        _count = Art(_root, "Count", "web_count", 830f, 165f, 260f, 97f).rectTransform;
        _countTitle = Label(_root, "CountTitle", 830f, 172f, 260f, 16f, 11, Rgb(232, 201, 154), TextAnchor.MiddleCenter, _count);
        _countNumber = Label(_root, "CountNumber", 830f, 186f, 260f, 70f, 56, Rgb(246, 199, 138), TextAnchor.MiddleCenter, _count);

        // 소개 카드
        _card = Art(_root, "Card", "web_gate_card", 662f, 76f, 596f, 373f).rectTransform;
        _crest = Art(_card, "Crest", "web_crest_rail", 17f, 20f, 48f, 49f);
        _title = Label(_card, "Title", 77f, 18f, 500f, 31f, 26, Rgb(255, 241, 218), TextAnchor.MiddleLeft);
        _sub = Label(_card, "Sub", 77f, 50f, 500f, 21f, 15, Rgb(221, 204, 220), TextAnchor.MiddleLeft);
        _sub.fontStyle = FontStyle.Normal;
        _preview = Art(_card, "Preview", "web_gate_preview_cart", 17f, 79f, 562f, 177f);
        _verb = Label(_card, "Verb", 37f, 89f, 522f, 157f, 17, Rgb(221, 204, 220), TextAnchor.MiddleCenter);
        _verb.fontStyle = FontStyle.Normal;
        _verb.resizeTextForBestFit = true;
        _verb.resizeTextMinSize = 12;
        for (int i = 0; i < 2; i++) _seats[i] = MakeSeat(i);

        // 자물쇠 고리: 가운데 (298, 309), 지름 92(그림은 테두리 포함 104)
        Art(_card, "Ring", "web_ring_track", 246f, 257f, 104f, 104f);
        _fill1 = Art(_card, "Fill1", "web_ring_p1", 246f, 257f, 104f, 104f);
        _fill2 = Art(_card, "Fill2", "web_ring_p2", 246f, 257f, 104f, 104f);
        Radial(_fill1, true);
        Radial(_fill2, false);
        _seal = Art(_card, "Seal", "web_seal", 246f, 257f, 104f, 104f);

        _root.gameObject.SetActive(false);
    }

    private Seat MakeSeat(int i)
    {
        Color color = i == 0 ? P1 : P2;
        Seat seat = new Seat();
        seat.Player = Label(_card, "Player", 0f, 272f, 40f, 19f, 16, color, TextAnchor.MiddleLeft);
        seat.Form = Label(_card, "Form", 0f, 273f, 120f, 18f, 13, Rgb(233, 220, 207), TextAnchor.MiddleLeft);
        seat.Role = Art(_card, "Role", i == 0 ? "web_gate_role_p1" : "web_gate_role_p2", 0f, 295f, 150f, 24f, true).rectTransform;
        seat.RoleText = UIBuild.Label(UIBuild.Fill("Text", seat.Role), 14, color, TextAnchor.MiddleCenter, true, false);
        seat.RoleText.resizeTextForBestFit = false;
        seat.RoleText.horizontalOverflow = HorizontalWrapMode.Overflow;
        seat.Key = Art(_card, "Key", i == 0 ? "web_gate_key_p1" : "web_gate_key_p2", 0f, 322f, 74f, 25f, true).rectTransform;
        seat.KeyText = UIBuild.Label(UIBuild.Fill("Text", seat.Key), 14, color, TextAnchor.MiddleCenter, true, false);
        seat.KeyText.resizeTextForBestFit = false;
        seat.KeyText.horizontalOverflow = HorizontalWrapMode.Overflow;
        return seat;
    }

    public void Show(HudModel model)
    {
        UIBuild.Show(_root, model.Web);
        if (!model.Web) return;

        if (_stage != model.WebStage)
        {
            _stage = model.WebStage;
            _track.sprite = UIBuild.Art("web_track_" + (_stage + 1));
            _track.SetNativeSize();
        }

        UIBuild.Set(_name1, model.Name1);
        UIBuild.Set(_name2, model.Name2);
        int done = 0;
        for (int i = 0; i < 5; i++)
        {
            bool shown = i < model.PartCount;
            UIBuild.Show(_pips1[i], shown);
            UIBuild.Show(_pips2[i], shown);
            bool on1 = (model.Parts1 & (1 << i)) != 0;
            bool on2 = (model.Parts2 & (1 << i)) != 0;
            if (on1) done++;
            if (on2) done++;
            _pips1[i].sprite = UIBuild.Art(on1 ? "web_pip_on" : "web_pip_off");
            _pips2[i].sprite = UIBuild.Art(on2 ? "web_pip_on" : "web_pip_off");
        }

        UIBuild.Set(_partsLabel, "부위 " + done + "/" + model.PartCount * 2);
        ShowDash(model);
        ShowCount(model);
        ShowCard(model);
    }

    private void ShowDash(HudModel model)
    {
        bool dash = !model.Gate && !string.IsNullOrEmpty(model.RideLabel);
        UIBuild.Show(_dash, dash);
        if (dash)
        {
            UIBuild.Set(_ride, model.RideLabel);
            UIBuild.Set(_clock, model.Time);
            Color time = model.TimeLow ? Rgb(255, 157, 150) : Rgb(248, 234, 210);
            _clock.color = time;
            _clockIcon.color = model.TimeLow ? time : Rgb(183, 191, 186);
            for (int i = 0; i < _hearts.Length; i++)
            {
                bool shown = i < model.HealthMax;
                UIBuild.Show(_hearts[i], shown);
                if (shown) _hearts[i].color = i < model.Health ? Rgb(255, 136, 136) : Rgb(88, 99, 105);
            }

            _route.sizeDelta = new Vector2(279f * Mathf.Clamp01(model.Course), 3f);
        }

        bool feedback = dash && !string.IsNullOrEmpty(model.Feedback);
        UIBuild.Show(_feedback, feedback);
        if (!feedback) return;

        UIBuild.Set(_feedbackText, model.Feedback);
        Color text = model.FeedbackDanger ? Rgb(255, 213, 204) : Rgb(182, 246, 224);
        _feedbackText.color = text;
        _feedbackBar.color = text;
        _feedbackBack.color = model.FeedbackDanger ? Rgb(57, 28, 32, 0.96f) : Rgb(16, 35, 43, 0.93f);
        _feedback.sizeDelta = new Vector2(_feedbackText.preferredWidth + 20f, 25f);
    }

    private void ShowCount(HudModel model)
    {
        bool count = model.Count > 0;
        UIBuild.Show(_count, count);
        if (!count) return;

        UIBuild.Set(_countTitle, Spaced(model.GateTitle ?? model.Title));
        UIBuild.Set(_countNumber, model.Count.ToString());
    }

    private void ShowCard(HudModel model)
    {
        UIBuild.Show(_card, model.Gate);
        if (!model.Gate) return;

        if (_crestName != model.GateCrest)
        {
            _crestName = model.GateCrest;
            _crest.sprite = UIBuild.Art("web_crest_" + model.GateCrest);
        }

        UIBuild.Set(_title, model.GateTitle);
        UIBuild.Set(_sub, model.GateSub);
        bool preview = !string.IsNullOrEmpty(model.GatePreview);
        UIBuild.Show(_preview, preview);
        if (preview && _previewName != model.GatePreview)
        {
            _previewName = model.GatePreview;
            _preview.sprite = UIBuild.Art(model.GatePreview);
        }

        UIBuild.Show(_verb, !preview);
        if (!preview) UIBuild.Set(_verb, model.GateVerb);

        PlaceSeat(_seats[0], 0, model.Name1, model.GateRole1, model.GateKey1);
        PlaceSeat(_seats[1], 1, model.Name2, model.GateRole2, model.GateKey2);

        _fill1.fillAmount = 0.5f * Mathf.Clamp01(model.GateFill1);
        _fill2.fillAmount = 0.5f * Mathf.Clamp01(model.GateFill2);
        _seal.sprite = UIBuild.Art(model.GateUnlocked ? "web_seal_open" : "web_seal");
        float ready = Mathf.Min(model.GateFill1, model.GateFill2);
        _seal.color = new Color(1f, 1f, 1f, model.GateUnlocked ? 1f : 0.55f + 0.45f * ready);
    }

    // 1P 칸은 오른쪽 끝(카드 안 x 233)에, 2P 칸은 왼쪽 끝(x 362)에 맞춘다.
    private static void PlaceSeat(Seat seat, int player, string form, string role, string key)
    {
        UIBuild.Set(seat.Player, player == 0 ? "1P" : "2P");
        UIBuild.Set(seat.Form, form);
        UIBuild.Set(seat.RoleText, role);
        UIBuild.Set(seat.KeyText, key);
        float playerWidth = seat.Player.preferredWidth;
        float formWidth = seat.Form.preferredWidth;
        float roleWidth = seat.RoleText.preferredWidth + 14f;
        float keyWidth = seat.KeyText.preferredWidth + 10f;
        if (player == 0)
        {
            const float right = 233f;
            Place(seat.Form.rectTransform, right - formWidth, 273f, formWidth + 4f, 18f);
            Place(seat.Player.rectTransform, right - formWidth - 5f - playerWidth, 272f, playerWidth + 4f, 19f);
            Place(seat.Role, right - roleWidth, 295f, roleWidth, 24f);
            Place(seat.Key, right - keyWidth, 322f, keyWidth, 25f);
        }
        else
        {
            const float left = 362f;
            Place(seat.Player.rectTransform, left, 272f, playerWidth + 4f, 19f);
            Place(seat.Form.rectTransform, left + playerWidth + 5f, 273f, formWidth + 4f, 18f);
            Place(seat.Role, left, 295f, roleWidth, 24f);
            Place(seat.Key, left, 322f, keyWidth, 25f);
        }
    }

    // ---- 만들기 도우미(웹 픽셀 좌표, 왼쪽 위 기준) ----

    private static RectTransform At(Transform parent, string name, float x, float y, float width, float height, RectTransform relative = null)
    {
        Vector2 offset = relative != null ? Origin(relative) : Vector2.zero;
        RectTransform rect = UIBuild.Rect(name, relative != null ? relative : parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(width, height));
        rect.anchoredPosition = new Vector2(x - offset.x, -(y - offset.y));
        return rect;
    }

    // relative 요소의 웹 좌표(만들 때 기록해 둔 위치)
    private static Vector2 Origin(RectTransform rect)
    {
        Vector2 at = rect.anchoredPosition;
        return new Vector2(at.x, -at.y);
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static Image Art(Transform parent, string name, string art, float x, float y, float width, float height, bool sliced = false)
    {
        Image image = UIBuild.Picture(At(parent, name, x, y, width, height), art, sliced);
        if (sliced) image.pixelsPerUnitMultiplier = 1f;
        return image;
    }

    private static Image Tinted(Transform parent, string name, string art, float x, float y, float width, float height, Color color, RectTransform relative = null)
    {
        Image image = UIBuild.Picture(At(parent, name, x, y, width, height, relative), art);
        image.color = color;
        image.preserveAspect = true;
        return image;
    }

    private static Text Label(Transform parent, string name, float x, float y, float width, float height, int size, Color color, TextAnchor anchor, RectTransform relative = null)
    {
        Text text = UIBuild.Label(At(parent, name, x, y, width, height, relative), size, color, anchor, true, false);
        text.resizeTextForBestFit = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        return text;
    }

    private static void Radial(Image image, bool clockwise)
    {
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Radial360;
        image.fillOrigin = (int)Image.Origin360.Bottom;
        image.fillClockwise = clockwise;
        image.fillAmount = 0f;
    }

    // 웹 숫자판 제목처럼 글자 사이를 띄운다.
    private static string Spaced(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        System.Text.StringBuilder builder = new System.Text.StringBuilder(text.Length * 2);
        for (int i = 0; i < text.Length; i++)
        {
            if (i > 0) builder.Append(text[i] == ' ' ? "  " : " ");
            if (text[i] != ' ') builder.Append(text[i]);
        }

        return builder.ToString();
    }

    private static Color Rgb(int r, int g, int b, float a = 1f)
    {
        return new Color(r / 255f, g / 255f, b / 255f, a);
    }
}
