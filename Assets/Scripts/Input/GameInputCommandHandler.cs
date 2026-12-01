public sealed class GameInputCommandHandler
{
    private GameFlowSystem _flow;
    private GameUISystem _ui;
    private GameUnitSystem _units;
    private GameCameraSystem _camera;

    public void Initialize()
    {
        _flow = Main.Instance.Flow;
        _ui = Main.Instance.UI;
        _units = Main.Instance.Units;
        _camera = Main.Instance.Camera;
    }

    public bool CanUseGameplay()
    {
        return _flow.IsPlaying && !_ui.IsMenuOpen;
    }

    public void Execute(GameInputCommand command)
    {
        switch (command.Type)
        {
            case GameInputCommandType.Interact:
                if (CanUseGameplay()) _units.Interact(command.PlayerIndex);
                break;

            case GameInputCommandType.Menu:
                _ui.ToggleMenu();
                break;

            case GameInputCommandType.DismissPopUp:
                _ui.ShowPopUp(null);
                break;

            case GameInputCommandType.DebugToggleCameraView:
                _camera.ToggleView();
                break;
        }
    }
}
