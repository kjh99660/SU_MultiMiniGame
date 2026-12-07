using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// uGUI 의존 코드. 씬과 무관하게 유지되는 UI 루트와 View를 만든다.
// 루트, EventSystem, View(HUD, 결계 전경, 대사·안내 문구, 컷씬, 일시정지)를 만든다. 컷씬 가림막(GameTransitionHelper, 정렬 1000)보다 아래에 그린다.
public sealed class GameUIHelper
{
    private const int SortingOrder = 100;

    public IUIView<HudModel> Hud;
    public IUIView<OverviewModel> Overview;
    public IUIView<DialogueModel> Dialogue;
    public IUIView<CutsceneModel> Cutscene;
    public IUIView<PauseModel> Pause;

    private GameObject _root;

    public void Initialize()
    {
        _root = new GameObject("GameUI");
        Object.DontDestroyOnLoad(_root);

        Canvas canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _root.AddComponent<GraphicRaycaster>();

        // 씬에 EventSystem이 없을 때만 만든다.
        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            _root.AddComponent<EventSystem>();
            _root.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        Hud = new HudView(_root.transform);
        Overview = new OverviewView(_root.transform);
        Dialogue = new DialogueView(_root.transform);
        // 컷씬은 HUD·문구 위, 일시정지 화면 아래
        Cutscene = new CutsceneView(_root.transform);
        Pause = new PauseView(_root.transform);
    }

    public void Shutdown()
    {
        Hud = null;
        Overview = null;
        Dialogue = null;
        Cutscene = null;
        Pause = null;

        if (_root != null) Object.Destroy(_root);
        _root = null;
    }
}
