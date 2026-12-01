using UnityEngine;
using UnityEngine.UI;

public struct PopUpModel
{
    public string Message;
}

// 사용자 조작은 Command로만 내보낸다. Presenter나 시스템을 직접 호출하지 않는다.
public sealed class PopUpView : MonoBehaviour, IUIView<PopUpModel>
{
    private ICommandQueue _commands;
    private Text _message;
    private Button _confirm;

    public void Initialize(ICommandQueue commands)
    {
        _commands = commands;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        RectTransform panel = (RectTransform)transform;
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(480f, 220f);
        gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);

        GameObject messageObject = new GameObject("Message", typeof(RectTransform));
        messageObject.transform.SetParent(transform, false);
        RectTransform messageRect = (RectTransform)messageObject.transform;
        messageRect.anchorMin = new Vector2(0f, 0.35f);
        messageRect.anchorMax = new Vector2(1f, 1f);
        messageRect.offsetMin = new Vector2(20f, 0f);
        messageRect.offsetMax = new Vector2(-20f, -20f);
        _message = messageObject.AddComponent<Text>();
        _message.font = font;
        _message.fontSize = 24;
        _message.alignment = TextAnchor.MiddleCenter;
        _message.color = Color.white;

        GameObject confirmObject = new GameObject("Confirm", typeof(RectTransform));
        confirmObject.transform.SetParent(transform, false);
        RectTransform confirmRect = (RectTransform)confirmObject.transform;
        confirmRect.anchorMin = new Vector2(0.5f, 0f);
        confirmRect.anchorMax = new Vector2(0.5f, 0f);
        confirmRect.pivot = new Vector2(0.5f, 0f);
        confirmRect.anchoredPosition = new Vector2(0f, 20f);
        confirmRect.sizeDelta = new Vector2(160f, 48f);
        confirmObject.AddComponent<Image>().color = Color.white;
        _confirm = confirmObject.AddComponent<Button>();
        _confirm.onClick.AddListener(OnConfirmClicked);

        GameObject labelObject = new GameObject("Label", typeof(RectTransform));
        labelObject.transform.SetParent(confirmObject.transform, false);
        RectTransform labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        Text label = labelObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = 22;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.black;
        label.text = "확인";

        gameObject.SetActive(false);
    }

    public void Show(PopUpModel model)
    {
        bool visible = !string.IsNullOrEmpty(model.Message);
        _message.text = visible ? model.Message : string.Empty;
        gameObject.SetActive(visible);
    }

    private void OnConfirmClicked()
    {
        _commands?.Enqueue(new GameInputCommand { Type = GameInputCommandType.DismissPopUp });
    }

    private void OnDestroy()
    {
        if (_confirm != null) _confirm.onClick.RemoveListener(OnConfirmClicked);
    }
}
