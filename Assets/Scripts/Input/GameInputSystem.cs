using System;
using System.Collections.Generic;

public enum GameInputCommandType
{
    Move,
    Menu,
    DismissPopUp
}

public struct MovementInput
{
    public float X;
    public float Y;
}

public struct GameInputCommand
{
    public GameInputCommandType Type;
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
    public MovementInput Move;
    public bool MenuRequested;

    private readonly Queue<GameInputCommand> _commands = new Queue<GameInputCommand>();
    private GameInputCommandHandler _handler;
    private MovementInput _latestMove;
    private bool _moveQueued;

    public void Initialize()
    {
        if (IsInitialized) return;

        _handler = new GameInputCommandHandler();
        _handler.Initialize();

        Source = new GameInputHelper();
        Source.Initialize(this);

        IsInitialized = true;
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

            _latestMove.X = x;
            _latestMove.Y = y;

            // Move는 큐에 한 개만 유지한다.
            if (_moveQueued) return;
            _moveQueued = true;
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
                    _moveQueued = false;
                    Move = _handler.CanUseGameplay() ? _latestMove : default;
                    continue;

                case GameInputCommandType.Menu:
                    MenuRequested = true;
                    Move = default;
                    break;
            }

            _handler.Execute(command);
        }
    }

    // 게임플레이 명령만 지우고 UI 명령은 남긴다.
    public void ClearGameplay()
    {
        int count = _commands.Count;
        for (int i = 0; i < count; i++)
        {
            GameInputCommand command = _commands.Dequeue();
            if (command.Type != GameInputCommandType.Move) _commands.Enqueue(command);
        }

        _moveQueued = false;
        _latestMove = default;
        Move = default;
    }

    public void Clear()
    {
        _commands.Clear();
        _moveQueued = false;
        _latestMove = default;
        Move = default;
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
