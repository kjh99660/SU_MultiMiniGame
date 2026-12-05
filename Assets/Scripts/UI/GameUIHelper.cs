using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// uGUI 의존 코드. 씬과 무관하게 유지되는 UI 루트와 View를 만든다.
// 현재는 루트와 EventSystem만 만든다. 화면 UI(HUD 등)가 생기면 View를 여기서 만들어 필드로 둔다.
public sealed class GameUIHelper
{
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
    }

    public void Shutdown()
    {
        if (_root != null) Object.Destroy(_root);
        _root = null;
    }
}
