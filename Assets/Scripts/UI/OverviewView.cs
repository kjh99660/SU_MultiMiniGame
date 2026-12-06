using UnityEngine;
using UnityEngine.UI;

// 결계 전경 화면. 기준 해상도 1920×1080
// 위 가운데 제목 띠와 한 줄 설명, 오른쪽 위 남은 시간과 깬 구역 수, 모형 위 구역 이름표(아이콘, 이름, 진행도)
// 마녀가 가리키는 구역 이름표는 금테가 밝아지고 조금 커진다.
public sealed class OverviewView : IUIView<OverviewModel>
{
    private static readonly Color Plate = new Color(0.14f, 0.07f, 0.2f, 0.94f);
    private static readonly Color PlateLit = new Color(0.34f, 0.16f, 0.46f, 0.97f);
    private static readonly Color Frame = new Color(0.78f, 0.58f, 0.3f, 1f);
    private static readonly Color FrameLit = new Color(1f, 0.88f, 0.5f, 1f);
    private static readonly Color Done = new Color(0.72f, 1f, 0.72f, 1f);
    private static readonly Color Gem = new Color(0.72f, 0.42f, 1f, 1f);

    private readonly RectTransform _root;
    private readonly CanvasGroup _group;
    private readonly Text _title;
    private readonly Text _subtitle;
    private readonly Text _time;
    private readonly Text _gems;
    private readonly RectTransform[] _plates = new RectTransform[RunFlow.RoomCount];
    private readonly Image[] _plateBacks = new Image[RunFlow.RoomCount];
    private readonly Image[][] _plateFrames = new Image[RunFlow.RoomCount][];
    private readonly Image[] _plateIcons = new Image[RunFlow.RoomCount];
    private readonly string[] _iconNames = new string[RunFlow.RoomCount];
    private readonly Text[] _plateTexts = new Text[RunFlow.RoomCount];

    public OverviewView(Transform canvas)
    {
        _root = UIBuild.Fill("Overview", canvas);
        _group = _root.gameObject.AddComponent<CanvasGroup>();
        _group.blocksRaycasts = false;
        _group.interactable = false;

        // 구역 이름표(제목보다 아래에 그린다)
        for (int i = 0; i < _plates.Length; i++)
        {
            RectTransform plate = UIBuild.Rect("Plate" + i, _root, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(350f, 78f));
            _plates[i] = plate;
            _plateBacks[i] = UIBuild.Panel(plate, Plate);
            _plateFrames[i] = Border(plate, 3f, Frame);
            _plateIcons[i] = UIBuild.Panel(UIBuild.Rect("Icon", plate, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(58f, 58f)), Color.white);
            _plateIcons[i].preserveAspect = true;
            _plateIcons[i].gameObject.SetActive(false);
            RectTransform text = UIBuild.Rect("Text", plate, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            text.offsetMin = new Vector2(82f, 4f);
            text.offsetMax = new Vector2(-14f, -4f);
            _plateTexts[i] = UIBuild.Label(text, 34, UIBuild.Paper, TextAnchor.MiddleCenter, true);
            _plateTexts[i].horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // 제목 띠: 가운데 판 + 양옆 금빛 날개 + 위 보석
        RectTransform head = UIBuild.Rect("Head", _root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(560f, 100f));
        for (int side = -1; side <= 1; side += 2)
        {
            RectTransform wing = UIBuild.Rect("Wing", head, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(side * 400f, 4f), new Vector2(250f, 8f));
            UIBuild.Panel(wing, Frame);
            Diamond(head, new Vector2(side * 530f, 4f), 24f, FrameLit);
            Diamond(head, new Vector2(side * 300f, 4f), 18f, Gem);
        }

        UIBuild.Panel(UIBuild.Fill("Back", head), Plate);
        Border(head, 4f, FrameLit);
        Diamond(head, new Vector2(0f, 50f), 34f, Gem);
        _title = UIBuild.Label(UIBuild.Fill("Title", head, 6f), 62, UIBuild.Gold, TextAnchor.MiddleCenter, true);

        RectTransform sub = UIBuild.Rect("Subtitle", _root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(980f, 56f));
        UIBuild.Panel(sub, new Color(0.1f, 0.05f, 0.14f, 0.9f));
        Border(sub, 2f, Frame);
        _subtitle = UIBuild.Label(UIBuild.Fill("Text", sub, 4f), 30, UIBuild.Paper, TextAnchor.MiddleCenter);

        RectTransform time = UIBuild.Rect("Time", _root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-206f, -26f), new Vector2(360f, 66f));
        UIBuild.Panel(time, Plate);
        Border(time, 2f, Frame);
        _time = UIBuild.Label(UIBuild.Fill("Text", time, 4f), 32, UIBuild.Paper, TextAnchor.MiddleCenter);
        _time.supportRichText = true;

        RectTransform gems = UIBuild.Rect("Gems", _root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -26f), new Vector2(166f, 66f));
        UIBuild.Panel(gems, Plate);
        Border(gems, 2f, Frame);
        Diamond(gems, new Vector2(-48f, 0f), 30f, Gem);
        RectTransform gemText = UIBuild.Fill("Text", gems);
        gemText.offsetMin = new Vector2(64f, 0f);
        _gems = UIBuild.Label(gemText, 32, UIBuild.Paper, TextAnchor.MiddleCenter, true);

        _root.gameObject.SetActive(false);
    }

    // 사각형 둘레 금테(위, 아래, 왼쪽, 오른쪽 띠)
    private static Image[] Border(RectTransform parent, float width, Color color)
    {
        Image[] lines = new Image[4];
        lines[0] = UIBuild.Panel(UIBuild.Rect("Top", parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, width)), color);
        lines[1] = UIBuild.Panel(UIBuild.Rect("Bottom", parent, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, width)), color);
        lines[2] = UIBuild.Panel(UIBuild.Rect("Left", parent, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, 0f)), color);
        lines[3] = UIBuild.Panel(UIBuild.Rect("Right", parent, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(width, 0f)), color);
        return lines;
    }

    // 45도 돌린 정사각형 보석
    private static void Diamond(RectTransform parent, Vector2 position, float size, Color color)
    {
        RectTransform rect = UIBuild.Rect("Diamond", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(size, size));
        rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        UIBuild.Panel(rect, color);
    }

    public void Show(OverviewModel model)
    {
        UIBuild.Show(_root, model.Visible);
        if (!model.Visible) return;

        _group.alpha = model.Alpha;
        UIBuild.Set(_title, model.Title);
        UIBuild.Set(_subtitle, model.Subtitle);
        UIBuild.Set(_time, model.Time);
        UIBuild.Set(_gems, model.Gems);

        for (int i = 0; i < _plates.Length; i++)
        {
            bool visible = model.PlateX != null && i < model.PlateX.Length && model.PlateX[i] >= 0f;
            UIBuild.Show(_plates[i], visible);
            if (!visible) continue;

            Vector2 anchor = new Vector2(model.PlateX[i], model.PlateY[i]);
            _plates[i].anchorMin = anchor;
            _plates[i].anchorMax = anchor;
            bool lit = model.PlateLit != null && model.PlateLit[i];
            bool done = model.PlateDone != null && model.PlateDone[i];
            float scale = lit ? 1.12f : 1f;
            _plates[i].localScale = new Vector3(scale, scale, 1f);
            _plateBacks[i].color = lit ? PlateLit : Plate;
            Image[] frame = _plateFrames[i];
            for (int k = 0; k < frame.Length; k++) frame[k].color = lit ? FrameLit : Frame;
            _plateTexts[i].color = done ? Done : lit ? UIBuild.Gold : UIBuild.Paper;
            UIBuild.Set(_plateTexts[i], model.PlateText != null ? model.PlateText[i] : "");
            string icon = model.PlateIcon != null ? model.PlateIcon[i] : null;
            DialogueView.ShowIcon(_plateIcons[i], icon, ref _iconNames[i]);
        }
    }
}
