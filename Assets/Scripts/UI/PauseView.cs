using UnityEngine;
using UnityEngine.UI;

// ESC 일시정지 화면. 화면 전체를 어둡게 하고 가운데 판에 규칙을 보여 준다. 기준 해상도 1920×1080
public sealed class PauseView : IUIView<PauseModel>
{
    private readonly RectTransform _root;
    private readonly Text _room;
    private readonly Text _verb;
    private readonly Text _sword;
    private readonly Text _wand;
    private readonly Text _hint;
    private readonly Text _rules;
    private readonly Text _footer;
    private readonly Image _icon;
    private string _iconName;

    public PauseView(Transform canvas)
    {
        _root = UIBuild.Fill("Pause", canvas);
        // 컷씬 가림막(정렬 1000) 중에 멈춰도 보이도록 더 위에 그린다.
        Canvas layer = _root.gameObject.AddComponent<Canvas>();
        layer.overrideSorting = true;
        layer.sortingOrder = 1100;
        UIBuild.Panel(_root, new Color(0f, 0f, 0f, 0.6f));

        RectTransform board = UIBuild.Rect("Board", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1440f, 900f));
        UIBuild.Panel(board, new Color(0.08f, 0.06f, 0.11f, 0.96f));

        UIBuild.Set(UIBuild.Label(Top("Title", board, 26f, 70f), 56, UIBuild.Gold, TextAnchor.MiddleCenter, true), "일시정지");
        // 오른쪽 위 방 그림(폭 150, 오른쪽 50)과 겹치지 않게 양쪽을 똑같이 220씩 비운다.
        RectTransform room = Top("Room", board, 108f, 52f);
        room.sizeDelta = new Vector2(-440f, room.sizeDelta.y);
        _room = UIBuild.Label(room, 38, UIBuild.Paper, TextAnchor.MiddleCenter, true);
        // 방 규칙은 문장마다 번호를 붙인 단계(PausePresenter.Steps). 길면 글자를 줄인다. 오른쪽 위에 방 그림
        RectTransform verb = UIBuild.Rect("Verb", board, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(-440f, 232f));
        _verb = UIBuild.Label(verb, 26, UIBuild.Paper, TextAnchor.UpperCenter);
        _verb.resizeTextForBestFit = true;
        _verb.resizeTextMinSize = 18;
        _verb.resizeTextMaxSize = 26;
        _verb.verticalOverflow = VerticalWrapMode.Truncate;
        _icon = UIBuild.Panel(UIBuild.Rect("Icon", board, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-50f, -110f), new Vector2(150f, 150f)), Color.white);
        _icon.preserveAspect = true;
        _icon.gameObject.SetActive(false);
        _sword = UIBuild.Label(Top("Sword", board, 408f, 44f), 30, UIBuild.Sword, TextAnchor.MiddleCenter, true);
        _wand = UIBuild.Label(Top("Wand", board, 452f, 44f), 30, UIBuild.Wand, TextAnchor.MiddleCenter, true);
        _hint = UIBuild.Label(Top("Hint", board, 500f, 44f), 26, UIBuild.Gold, TextAnchor.MiddleCenter);

        RectTransform line = Top("Line", board, 554f, 3f);
        UIBuild.Panel(line, new Color(1f, 1f, 1f, 0.25f));

        _rules = UIBuild.Label(Top("Rules", board, 572f, 262f), 26, UIBuild.Paper, TextAnchor.UpperLeft, false, false);
        _rules.resizeTextForBestFit = true;
        _rules.resizeTextMinSize = 18;
        _rules.resizeTextMaxSize = 26;
        _rules.verticalOverflow = VerticalWrapMode.Truncate;
        _footer = UIBuild.Label(UIBuild.Rect("Footer", board, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(-80f, 44f)), 26, UIBuild.Gold, TextAnchor.MiddleCenter);

        _root.gameObject.SetActive(false);
    }

    // 판 위쪽에서 top만큼 내려온 가로 한 줄
    private static RectTransform Top(string name, RectTransform board, float top, float height)
    {
        return UIBuild.Rect(name, board, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -top), new Vector2(-100f, height));
    }

    public void Show(PauseModel model)
    {
        UIBuild.Show(_root, model.Visible);
        if (!model.Visible) return;

        UIBuild.Set(_room, model.Room ?? "진행 중인 방이 없어요");
        UIBuild.Set(_verb, model.Verb);
        DialogueView.ShowIcon(_icon, model.Icon, ref _iconName);
        UIBuild.Set(_sword, model.Sword);
        UIBuild.Set(_wand, model.Wand);
        UIBuild.Set(_hint, string.IsNullOrEmpty(model.Hint) ? "" : "지금: " + model.Hint);
        UIBuild.Set(_rules, model.Rules);
        UIBuild.Set(_footer, model.Footer);
    }
}
