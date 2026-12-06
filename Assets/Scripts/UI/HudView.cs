using UnityEngine;
using UnityEngine.UI;

// HUD 화면. 기준 해상도 1920×1080
// 왼쪽 위 단계·미션·완료 횟수(결계면 구역 상태), 오른쪽 위 남은 시간, 아래(행동 안내 위) 아케이드 상태,
// 아래 가운데 지금 할 행동, 아래 양쪽 1P·2P 형태와 강화
public sealed class HudView : IUIView<HudModel>
{
    private readonly RectTransform _root;
    private readonly Text _title;
    private readonly Text _progress;
    private readonly Text _sectors;
    private readonly Text _time;
    private readonly Text _status;
    private readonly Image _hintPanel;
    private readonly Text _hint;
    private readonly Text _player1;
    private readonly Text _player2;
    private readonly Image _spaceKey;
    private readonly Text _spaceText;
    private readonly Image _enterKey;
    private readonly Text _enterText;

    public HudView(Transform canvas)
    {
        _root = UIBuild.Fill("Hud", canvas);

        RectTransform head = UIBuild.Rect("Head", _root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(1100f, 150f));
        UIBuild.Panel(head, UIBuild.Ink);
        _title = UIBuild.Label(UIBuild.Rect("Title", head, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -10f), new Vector2(-44f, 52f)), 38, UIBuild.Paper, TextAnchor.MiddleLeft, true);
        _progress = UIBuild.Label(UIBuild.Rect("Progress", head, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -62f), new Vector2(-44f, 38f)), 28, UIBuild.Gold, TextAnchor.MiddleLeft);
        _sectors = UIBuild.Label(UIBuild.Rect("Sectors", head, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -102f), new Vector2(-44f, 38f)), 26, UIBuild.Paper, TextAnchor.MiddleLeft);

        RectTransform clock = UIBuild.Rect("Clock", _root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(240f, 100f));
        UIBuild.Panel(clock, UIBuild.Ink);
        _time = UIBuild.Label(UIBuild.Fill("Time", clock), 64, UIBuild.Paper, TextAnchor.MiddleCenter, true);

        _status = UIBuild.Label(UIBuild.Rect("Status", _root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 176f), new Vector2(1240f, 44f)), 28, UIBuild.Gold, TextAnchor.MiddleCenter);

        RectTransform hint = UIBuild.Rect("Hint", _root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(1240f, 70f));
        _hintPanel = UIBuild.Panel(hint, UIBuild.Ink);
        _hint = UIBuild.Label(UIBuild.Fill("Text", hint, 10f), 30, UIBuild.Paper, TextAnchor.MiddleCenter);

        // 힌트 양옆 키 표시: 누를 차례면 깜빡인다(1P 주황 SPACE, 2P 민트 ENTER).
        _spaceKey = KeyBadge("SpaceKey", _root, -705f, "SPACE", UIBuild.Sword, out _spaceText);
        _enterKey = KeyBadge("EnterKey", _root, 705f, "ENTER", UIBuild.Wand, out _enterText);

        _player1 = UIBuild.Label(UIBuild.Rect("Player1", _root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 24f), new Vector2(640f, 56f)), 32, UIBuild.Sword, TextAnchor.MiddleLeft, true);
        _player2 = UIBuild.Label(UIBuild.Rect("Player2", _root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 24f), new Vector2(640f, 56f)), 32, UIBuild.Wand, TextAnchor.MiddleRight, true);

        _root.gameObject.SetActive(false);
    }

    public void Show(HudModel model)
    {
        UIBuild.Show(_root, model.Visible);
        if (!model.Visible) return;

        UIBuild.Set(_title, model.Title);
        UIBuild.Set(_progress, model.Progress);
        UIBuild.Show(_sectors, model.Sectors != null);
        UIBuild.Set(_sectors, model.Sectors);
        UIBuild.Set(_time, model.Time);
        _time.color = model.TimeLow ? UIBuild.Danger : UIBuild.Paper;
        UIBuild.Show(_status, model.Status != null);
        UIBuild.Set(_status, model.Status);
        UIBuild.Show(_hintPanel, !string.IsNullOrEmpty(model.Hint));
        UIBuild.Set(_hint, model.Hint);
        UIBuild.Set(_player1, model.Player1);
        UIBuild.Set(_player2, model.Player2);

        float blink = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f));
        ShowKey(_spaceKey, _spaceText, model.SpaceKey, UIBuild.Sword, blink);
        ShowKey(_enterKey, _enterText, model.EnterKey, UIBuild.Wand, blink);
    }

    private static Image KeyBadge(string name, RectTransform root, float x, string label, Color color, out Text text)
    {
        RectTransform rect = UIBuild.Rect(name, root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 106f), new Vector2(150f, 50f));
        Image panel = UIBuild.Panel(rect, new Color(color.r * 0.25f, color.g * 0.25f, color.b * 0.25f, 0.9f));
        text = UIBuild.Label(UIBuild.Fill("Text", rect), 28, color, TextAnchor.MiddleCenter, true);
        UIBuild.Set(text, label);
        panel.gameObject.SetActive(false);
        return panel;
    }

    private static void ShowKey(Image panel, Text text, bool visible, Color color, float blink)
    {
        if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
        if (!visible) return;

        Color c = color;
        c.a = blink;
        text.color = c;
    }
}
