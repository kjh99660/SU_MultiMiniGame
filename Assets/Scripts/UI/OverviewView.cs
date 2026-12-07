using UnityEngine;
using UnityEngine.UI;

// 결계 전경 화면. 기준 해상도 1920×1080. 그림은 Resources/HudArt(아트 2026-12-07)
// 위 가운데 제목 띠와 한 줄 설명, 오른쪽 위 남은 시간과 깬 구역 수, 모형 위 구역 이름표(아이콘, 이름, 진행도)
// 마녀가 가리키는 구역 이름표는 금테가 밝아지고 조금 커진다.
public sealed class OverviewView : IUIView<OverviewModel>
{
    private static readonly Color Frame = new Color(0.78f, 0.58f, 0.3f, 1f);
    private static readonly Color FrameLit = new Color(1f, 0.88f, 0.5f, 1f);
    private static readonly Color Done = new Color(0.72f, 1f, 0.72f, 1f);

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
            _plateBacks[i] = UIBuild.Picture(plate, "plate_a", true);
            _plateFrames[i] = new Image[0];
            _plateIcons[i] = UIBuild.Panel(UIBuild.Rect("Icon", plate, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(58f, 58f)), Color.white);
            _plateIcons[i].preserveAspect = true;
            _plateIcons[i].gameObject.SetActive(false);
            RectTransform text = UIBuild.Rect("Text", plate, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            text.offsetMin = new Vector2(82f, 4f);
            text.offsetMax = new Vector2(-14f, -4f);
            _plateTexts[i] = UIBuild.Label(text, 34, UIBuild.Paper, TextAnchor.MiddleCenter, true);
            _plateTexts[i].horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // 제목 띠(title_large, 아트 2026-12-07)
        RectTransform head = UIBuild.Rect("Head", _root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(690f, 149f));
        UIBuild.Picture(head, "title_large");
        RectTransform titleRect = UIBuild.Fill("Title", head);
        titleRect.offsetMin = new Vector2(110f, 34f);
        titleRect.offsetMax = new Vector2(-110f, -44f);
        _title = UIBuild.Label(titleRect, 58, UIBuild.Gold, TextAnchor.MiddleCenter, true);

        RectTransform sub = UIBuild.Rect("Subtitle", _root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(1000f, 64f));
        UIBuild.Picture(sub, "plate_b", true);
        RectTransform subText = UIBuild.Fill("Text", sub);
        subText.offsetMin = new Vector2(44f, 4f);
        subText.offsetMax = new Vector2(-44f, -4f);
        _subtitle = UIBuild.Label(subText, 30, UIBuild.Paper, TextAnchor.MiddleCenter);

        RectTransform time = UIBuild.Rect("Time", _root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-236f, -20f), new Vector2(330f, 121f));
        UIBuild.Picture(time, "timer");
        RectTransform timeText = UIBuild.Fill("Text", time);
        timeText.offsetMin = new Vector2(100f, 12f);
        timeText.offsetMax = new Vector2(-16f, -12f);
        _time = UIBuild.Label(timeText, 32, UIBuild.Paper, TextAnchor.MiddleCenter);
        _time.resizeTextForBestFit = true;
        _time.resizeTextMinSize = 16;
        _time.resizeTextMaxSize = 32;
        _time.supportRichText = true;

        RectTransform gems = UIBuild.Rect("Gems", _root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -26f), new Vector2(206f, 86f));
        UIBuild.Picture(gems, "gem_count");
        RectTransform gemText = UIBuild.Fill("Text", gems);
        gemText.offsetMin = new Vector2(88f, 8f);
        gemText.offsetMax = new Vector2(-30f, -8f);
        _gems = UIBuild.Label(gemText, 32, UIBuild.Paper, TextAnchor.MiddleCenter, true);

        _root.gameObject.SetActive(false);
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
            _plateBacks[i].color = lit ? new Color(1f, 0.92f, 0.7f, 1f) : Color.white;
            Image[] frame = _plateFrames[i];
            for (int k = 0; k < frame.Length; k++) frame[k].color = lit ? FrameLit : Frame;
            _plateTexts[i].color = done ? Done : lit ? UIBuild.Gold : UIBuild.Paper;
            UIBuild.Set(_plateTexts[i], model.PlateText != null ? model.PlateText[i] : "");
            string icon = model.PlateIcon != null ? model.PlateIcon[i] : null;
            DialogueView.ShowIcon(_plateIcons[i], icon, ref _iconNames[i]);
        }
    }
}
