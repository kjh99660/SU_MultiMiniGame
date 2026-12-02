using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// uGUI 의존 코드. 씬과 무관하게 유지되는 UI 루트와 View를 만든다.
// 현재는 루트와 EventSystem만 만들고 View는 만들지 않는다.
public sealed class GameUIHelper
{
    public IUIView<SidePanelModel> SidePanel;
    public IUIView<PopUpModel> PopUp;

    private GameObject _root;

    public void Initialize()
    {
        _root = new GameObject("GameUI");
        Object.DontDestroyOnLoad(_root);

        Canvas canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _root.AddComponent<CanvasScaler>();
        _root.AddComponent<GraphicRaycaster>();

        // 씬에 EventSystem이 없을 때만 만든다.
        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            _root.AddComponent<EventSystem>();
            _root.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        // 사이드 패널과 팝업은 일단 화면에 띄우지 않는다 (2026-12-02 결정).
        // 다시 쓰려면 SidePanel, PopUp View를 여기서 생성해 필드에 넣는다. Presenter는 View가 null이면 아무것도 하지 않는다.
    }

    public void Shutdown()
    {
        SidePanel = null;
        PopUp = null;

        if (_root != null) Object.Destroy(_root);
        _root = null;
    }
}
