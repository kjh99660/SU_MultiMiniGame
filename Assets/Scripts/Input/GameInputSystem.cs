using System;
using System.Collections.Generic;

public enum GameInputCommandType
{
    Move,
    Interact,
    Menu,
    DismissPopUp,
    // 개발용
    DebugMinigameSuccess,
    DebugMinigameFailure
}

public struct MovementInput
{
    public float X;
    public float Y;
}

public struct GameInputCommand
{
    public GameInputCommandType Type;
    // Move와 Interact에서만 쓴다. 0 = 1P, 1 = 2P
    public int PlayerIndex;
    public MovementInput Movement;
}

public interface ICommandQueue
{
    void Enqueue(GameInputCommand command);
}

public sealed class GameInputSystem : ICommandQueue
{
    public bool IsInitialized;
    public GameInputHelper Source;
    // 플레이어 번호별 이동 값. 게임플레이 중이 아니면 0
    public MovementInput[] Moves;
    public bool MenuRequested;

    private readonly Queue<GameInputCommand> _commands = new Queue<GameInputCommand>();
    private GameInputCommandHandler _handler;
    private MovementInput[] _latestMoves;
    private bool[] _moveQueued;

    public int PlayerCount => Moves == null ? 0 : Moves.Length;

    public void Initialize()
    {
        if (IsInitialized) return;

        int count = GameInputBindings.PlayerCount;
        Moves = new MovementInput[count];
        _latestMoves = new MovementInput[count];
        _moveQueued = new bool[count];

        _handler = new GameInputCommandHandler();
        _handler.Initialize();

        Source = new GameInputHelper();
        Source.Initialize(this);

        IsInitialized = true;
    }

    public MovementInput GetMove(int playerIndex)
    {
        if (!IsValidPlayer(playerIndex)) return default;

        return Moves[playerIndex];
    }

    private bool IsValidPlayer(int playerIndex)
    {
        return Moves != null && playerIndex >= 0 && playerIndex < Moves.Length;
    }

    public void Tick()
    {
        if (!IsInitialized) return;

        Source.Read(this);
        ProcessCommands();
    }

    public void Enqueue(GameInputCommand command)
    {
        if (_handler == null) return;

        bool isGameplay = command.Type == GameInputCommandType.Move || command.Type == GameInputCommandType.Interact;
        if (isGameplay && !IsValidPlayer(command.PlayerIndex)) return;

        if (command.Type == GameInputCommandType.Move)
        {
            float x = command.Movement.X;
            float y = command.Movement.Y;
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y)) return;

            float length = (float)Math.Sqrt(x * x + y * y);
            if (length > 1f)
            {
                x /= length;
                y /= length;
            }

            int player = command.PlayerIndex;
            _latestMoves[player].X = x;
            _latestMoves[player].Y = y;

            // Move는 플레이어마다 큐에 한 개만 유지한다.
            if (_moveQueued[player]) return;
            _moveQueued[player] = true;
        }

        _commands.Enqueue(command);
    }

    private void ProcessCommands()
    {
        MenuRequested = false;

        while (_commands.Count > 0)
        {
            GameInputCommand command = _commands.Dequeue();

            switch (command.Type)
            {
                case GameInputCommandType.Move:
                    int player = command.PlayerIndex;
                    _moveQueued[player] = false;
                    Moves[player] = _handler.CanUseGameplay() ? _latestMoves[player] : default;
                    continue;

                case GameInputCommandType.Menu:
                    MenuRequested = true;
                    ResetMoves();
                    break;
            }

            _handler.Execute(command);
        }
    }

    private void ResetMoves()
    {
        if (Moves == null) return;

        for (int i = 0; i < Moves.Length; i++)
        {
            _moveQueued[i] = false;
            _latestMoves[i] = default;
            Moves[i] = default;
        }
    }

    // 게임플레이 명령만 지우고 UI 명령은 남긴다.
    public void ClearGameplay()
    {
        int count = _commands.Count;
        for (int i = 0; i < count; i++)
        {
            GameInputCommand command = _commands.Dequeue();
            if (command.Type == GameInputCommandType.Move) continue;
            if (command.Type == GameInputCommandType.Interact) continue;

            _commands.Enqueue(command);
        }

        ResetMoves();
    }

    public void Clear()
    {
        _commands.Clear();
        ResetMoves();
        MenuRequested = false;
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Clear();
        Source.Shutdown();
        Source = null;
        _handler = null;
        IsInitialized = false;
    }
}
