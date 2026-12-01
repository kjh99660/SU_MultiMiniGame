public sealed class GameInputCommandHandler
{
    private GameFlowSystem _flow;
    private GameUISystem _ui;

    public void Initialize()
    {
        _flow = Main.Instance.Flow;
        _ui = Main.Instance.UI;
    }

    public bool CanUseGameplay()
    {
        return _flow.IsPlaying && !_ui.IsMenuOpen;
    }

    public void Execute(GameInputCommand command)
    {
        switch (command.Type)
        {
            case GameInputCommandType.Menu:
                _ui.ToggleMenu();
                break;

            case GameInputCommandType.DismissPopUp:
                _ui.ShowPopUp(null);
                break;
        }
    }
}
