using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// uGUI 의존 코드. 씬과 무관하게 유지되는 UI 루트와 View를 만든다.
public sealed class GameUIHelper
{
    private const string SidePanelPrefabPath = "UI/SidePanel";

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

        // 팝업이 위에 그려지도록 사이드 패널을 먼저 만든다.
        SidePanelView sidePanelPrefab = Resources.Load<SidePanelView>(SidePanelPrefabPath);
        if (sidePanelPrefab == null)
        {
            Debug.LogError("Resources/" + SidePanelPrefabPath + " 프리팹을 찾을 수 없습니다.");
        }
        else
        {
            SidePanelView sidePanel = Object.Instantiate(sidePanelPrefab, _root.transform, false);
            sidePanel.name = sidePanelPrefab.name;
            sidePanel.Initialize(Main.Instance.Input);
            SidePanel = sidePanel;
        }

        GameObject popUpObject = new GameObject("PopUp", typeof(RectTransform));
        popUpObject.transform.SetParent(_root.transform, false);

        PopUpView popUp = popUpObject.AddComponent<PopUpView>();
        popUp.Initialize(Main.Instance.Input);
        PopUp = popUp;
    }

    public void Shutdown()
    {
        SidePanel = null;
        PopUp = null;

        if (_root != null) Object.Destroy(_root);
        _root = null;
    }
}
