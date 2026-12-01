using UnityEngine;
using UnityEngine.InputSystem;

// Input System 의존 코드. 프로젝트 전역 액션(InputSystem_Actions)의 Player 맵을 읽어 Command로 바꾼다.
public sealed class GameInputHelper
{
    private const string ActionMapName = "Player";
    private const string MoveActionName = "Move";
    private const string MenuActionName = "Menu";

    private ICommandQueue _queue;
    private InputActionAsset _asset;
    private InputAction _move;
    private InputAction _menu;

    public void Initialize(ICommandQueue queue)
    {
        _queue = queue;

        if (InputSystem.actions == null)
        {
            Debug.LogError("프로젝트 전역 Input Actions 에셋이 설정되어 있지 않습니다.");
            return;
        }

        // 전역 에셋의 활성 상태에 영향을 주지 않도록 사본을 쓴다.
        _asset = Object.Instantiate(InputSystem.actions);

        InputActionMap map = _asset.FindActionMap(ActionMapName);
        if (map == null)
        {
            Debug.LogError("Input Actions 에셋에 " + ActionMapName + " 맵이 없습니다.");
            return;
        }

        _move = map.FindAction(MoveActionName);
        _menu = map.FindAction(MenuActionName);

        if (_menu != null) _menu.performed += OnMenu;

        _move?.Enable();
        _menu?.Enable();
    }

    public void Read(GameInputSystem input)
    {
        if (!Application.isFocused)
        {
            input.ClearGameplay();
            return;
        }

        if (_move == null) return;

        Vector2 value = _move.ReadValue<Vector2>();
        input.Enqueue(new GameInputCommand
        {
            Type = GameInputCommandType.Move,
            Movement = new MovementInput { X = value.x, Y = value.y }
        });
    }

    private void OnMenu(InputAction.CallbackContext context)
    {
        _queue.Enqueue(new GameInputCommand { Type = GameInputCommandType.Menu });
    }

    public void Shutdown()
    {
        if (_menu != null) _menu.performed -= OnMenu;

        _move?.Disable();
        _menu?.Disable();

        _move = null;
        _menu = null;
        _queue = null;

        if (_asset != null) Object.Destroy(_asset);
        _asset = null;
    }
}
