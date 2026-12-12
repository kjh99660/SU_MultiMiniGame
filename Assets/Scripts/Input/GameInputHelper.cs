using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Input System 의존 코드.
// 플레이어 이동과 상호작용은 GameInputBindings의 경로로 코드에서 액션을 만든다.
// 메뉴는 프로젝트 전역 액션(InputSystem_Actions)의 Player 맵에서 읽는다.
public sealed class GameInputHelper
{
    private const string ActionMapName = "Player";
    private const string MenuActionName = "Menu";

    private ICommandQueue _queue;
    private InputActionAsset _asset;
    private InputAction _menu;
    private InputAction _debugSuccess;
    private InputAction _debugFailure;
    private InputAction _mute;
    private InputAction[] _moves;
    private InputAction[] _interacts;
    private InputAction[] _auxPlus;
    private InputAction[] _auxMinus;
    private InputAction[] _item1;
    private InputAction[] _item2;
    private InputAction[] _freeze;

    public void Initialize(ICommandQueue queue)
    {
        _queue = queue;

        CreatePlayerActions();
        CreateDebugActions();
        CreateMenuAction();
    }

    private void CreateDebugActions()
    {
        _debugSuccess = CreateButton("DebugMinigameSuccess", GameInputBindings.DebugMinigameSuccess, OnDebugSuccess);
        _debugFailure = CreateButton("DebugMinigameFailure", GameInputBindings.DebugMinigameFailure, OnDebugFailure);
        _mute = CreateButton("Mute", GameInputBindings.Mute, OnMute);
    }

    private void OnMute(InputAction.CallbackContext context)
    {
        _queue?.Enqueue(new GameInputCommand { Type = GameInputCommandType.Mute });
    }

    // 바인딩이 하나도 없으면 null
    private static InputAction CreateButton(string name, string[] paths, Action<InputAction.CallbackContext> onPerformed)
    {
        InputAction action = new InputAction(name, InputActionType.Button);
        AddBindings(action, paths);
        if (action.bindings.Count == 0)
        {
            action.Dispose();
            return null;
        }

        action.performed += onPerformed;
        action.Enable();
        return action;
    }

    private static void DisposeButton(InputAction action, Action<InputAction.CallbackContext> onPerformed)
    {
        if (action == null) return;

        action.performed -= onPerformed;
        action.Disable();
        action.Dispose();
    }

    private void OnDebugSuccess(InputAction.CallbackContext context)
    {
        _queue?.Enqueue(new GameInputCommand { Type = GameInputCommandType.DebugMinigameSuccess });
    }

    private void OnDebugFailure(InputAction.CallbackContext context)
    {
        _queue?.Enqueue(new GameInputCommand { Type = GameInputCommandType.DebugMinigameFailure });
    }

    private void CreatePlayerActions()
    {
        int count = GameInputBindings.PlayerCount;
        _moves = new InputAction[count];
        _interacts = new InputAction[count];
        _auxPlus = new InputAction[count];
        _auxMinus = new InputAction[count];
        _item1 = new InputAction[count];
        _item2 = new InputAction[count];
        _freeze = new InputAction[count];

        for (int i = 0; i < count; i++)
        {
            PlayerInputBinding binding = GameInputBindings.Players[i];
            if (binding == null) continue;

            string prefix = "P" + (i + 1);

            InputAction move = new InputAction(prefix + "Move", InputActionType.Value, expectedControlType: "Vector2");
            InputActionSetupExtensions.CompositeSyntax composite = move.AddCompositeBinding("2DVector");
            AddCompositeParts(composite, "Up", binding.Up);
            AddCompositeParts(composite, "Down", binding.Down);
            AddCompositeParts(composite, "Left", binding.Left);
            AddCompositeParts(composite, "Right", binding.Right);

            InputAction interact = new InputAction(prefix + "Interact", InputActionType.Button);
            AddBindings(interact, binding.Interact);

            move.Enable();
            interact.Enable();

            _moves[i] = move;
            _interacts[i] = interact;
            _auxPlus[i] = CreatePlayerButton(prefix + "AuxPlus", binding.AuxPlus);
            _auxMinus[i] = CreatePlayerButton(prefix + "AuxMinus", binding.AuxMinus);
            _item1[i] = CreatePlayerButton(prefix + "Item1", binding.Item1);
            _item2[i] = CreatePlayerButton(prefix + "Item2", binding.Item2);
            _freeze[i] = CreatePlayerButton(prefix + "Freeze", binding.Freeze);
        }
    }

    // 바인딩이 하나도 없으면 null
    private static InputAction CreatePlayerButton(string name, string[] paths)
    {
        InputAction action = new InputAction(name, InputActionType.Button);
        AddBindings(action, paths);
        if (action.bindings.Count == 0)
        {
            action.Dispose();
            return null;
        }

        action.Enable();
        return action;
    }

    private static bool Pressed(InputAction action)
    {
        return action != null && action.WasPressedThisFrame();
    }

    private static bool Down(InputAction action)
    {
        return action != null && action.IsPressed();
    }

    private static void DisposePlayerButton(InputAction action)
    {
        if (action == null) return;

        action.Disable();
        action.Dispose();
    }

    private static void AddCompositeParts(InputActionSetupExtensions.CompositeSyntax composite, string part, string[] paths)
    {
        if (paths == null) return;

        for (int i = 0; i < paths.Length; i++)
        {
            if (string.IsNullOrEmpty(paths[i])) continue;
            composite.With(part, paths[i]);
        }
    }

    private static void AddBindings(InputAction action, string[] paths)
    {
        if (paths == null) return;

        for (int i = 0; i < paths.Length; i++)
        {
            if (string.IsNullOrEmpty(paths[i])) continue;
            action.AddBinding(paths[i]);
        }
    }

    private void CreateMenuAction()
    {
        if (InputSystem.actions == null)
        {
            Debug.LogError("프로젝트 전역 Input Actions 에셋이 설정되어 있지 않습니다.");
            return;
        }

        // 전역 에셋의 활성 상태에 영향을 주지 않도록 사본을 쓴다.
        _asset = UnityEngine.Object.Instantiate(InputSystem.actions);

        InputActionMap map = _asset.FindActionMap(ActionMapName);
        if (map == null)
        {
            Debug.LogError("Input Actions 에셋에 " + ActionMapName + " 맵이 없습니다.");
            return;
        }

        _menu = map.FindAction(MenuActionName);
        if (_menu == null) return;

        _menu.performed += OnMenu;
        _menu.Enable();
    }

    public void Read(GameInputSystem input)
    {
        if (!Application.isFocused)
        {
            input.ClearGameplay();
            return;
        }

        if (_moves == null) return;

        for (int i = 0; i < _moves.Length; i++)
        {
            InputAction interact = _interacts[i];
            if (interact != null)
            {
                input.SetButtons(i, interact.WasPressedThisFrame(), interact.IsPressed(), interact.WasReleasedThisFrame());
            }

            float aux = (Down(_auxPlus[i]) ? 1f : 0f) - (Down(_auxMinus[i]) ? 1f : 0f);
            input.SetExtras(i, aux, Pressed(_auxPlus[i]), Pressed(_auxMinus[i]), Pressed(_item1[i]), Pressed(_item2[i]));
            input.SetFreeze(i, Pressed(_freeze[i]));

            if (_moves[i] == null) continue;

            Vector2 value = _moves[i].ReadValue<Vector2>();
            input.Enqueue(new GameInputCommand
            {
                Type = GameInputCommandType.Move,
                PlayerIndex = i,
                Movement = new MovementInput { X = value.x, Y = value.y }
            });
        }
    }

    private void OnMenu(InputAction.CallbackContext context)
    {
        _queue?.Enqueue(new GameInputCommand { Type = GameInputCommandType.Menu });
    }

    public void Shutdown()
    {
        if (_moves != null)
        {
            for (int i = 0; i < _moves.Length; i++)
            {
                if (_interacts[i] != null)
                {
                    _interacts[i].Disable();
                    _interacts[i].Dispose();
                }

                if (_moves[i] != null)
                {
                    _moves[i].Disable();
                    _moves[i].Dispose();
                }

                DisposePlayerButton(_auxPlus[i]);
                DisposePlayerButton(_auxMinus[i]);
                DisposePlayerButton(_item1[i]);
                DisposePlayerButton(_item2[i]);
                DisposePlayerButton(_freeze[i]);
            }
        }

        DisposeButton(_debugSuccess, OnDebugSuccess);
        DisposeButton(_debugFailure, OnDebugFailure);
        DisposeButton(_mute, OnMute);
        _debugSuccess = null;
        _debugFailure = null;
        _mute = null;
        _moves = null;
        _interacts = null;
        _auxPlus = null;
        _auxMinus = null;
        _item1 = null;
        _item2 = null;
        _freeze = null;

        if (_menu != null)
        {
            _menu.performed -= OnMenu;
            _menu.Disable();
        }

        _menu = null;
        _queue = null;

        if (_asset != null) UnityEngine.Object.Destroy(_asset);
        _asset = null;
    }
}
