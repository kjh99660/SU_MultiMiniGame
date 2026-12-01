public sealed class GameInputCommandHandler
{
    private GameFlowSystem _flow;
    private GameUISystem _ui;
    private GameUnitSystem _units;

    public void Initialize()
    {
        _flow = Main.Instance.Flow;
        _ui = Main.Instance.UI;
        _units = Main.Instance.Units;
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
        }
    }
}
