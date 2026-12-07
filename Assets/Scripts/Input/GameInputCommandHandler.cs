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

    // 1P·2P 입력을 넘길 때: 게임플레이, 컷씬 넘기기, 결계 패배 뒤 선택
    public bool CanUseInput()
    {
        return (_flow.IsPlaying || _flow.WantsInput) && !_ui.IsMenuOpen;
    }

    public void Execute(GameInputCommand command)
    {
        switch (command.Type)
        {
            case GameInputCommandType.Menu:
                // 컷씬 중 ESC는 건너뛰기(프로토타입과 같음)
                if (!_ui.IsMenuOpen && _flow.SkipCutscene()) break;
                _ui.ToggleMenu();
                break;

            case GameInputCommandType.Mute:
                Main.Instance.Audio.ToggleMute();
                break;

            case GameInputCommandType.DebugMinigameSuccess:
                if (CanUseGameplay()) _flow.Enqueue(new DebugMinigameResultEvent { Result = MinigameResult.Success });
                break;

            case GameInputCommandType.DebugMinigameFailure:
                if (CanUseGameplay()) _flow.Enqueue(new DebugMinigameResultEvent { Result = MinigameResult.Failure });
                break;
        }
    }
}
