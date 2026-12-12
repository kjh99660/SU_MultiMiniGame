using System;
using System.Collections.Generic;

public enum GameInputCommandType
{
    Move,
    Menu,
    Mute,
    // 개발용
    DebugMinigameSuccess,
    DebugMinigameFailure
}

public struct MovementInput
{
    public float X;
    public float Y;
}

// 한 플레이어의 이번 프레임 입력. 미니게임 규칙은 이 값만 읽는다.
public struct PlayerInput
{
    public float X;
    public float Y;
    // 행동 키(1P SPACE, 2P ENTER)를 이번 프레임에 눌렀다.
    public bool Action;
    // 행동 키를 누르고 있다.
    public bool Held;
    // 행동 키를 이번 프레임에 뗐다.
    public bool Release;
    // 보조 축(-1 ~ 1). 1P 광차 1인칭 속도, 2P 선로 전환
    public float Aux;
    // 보조 축 키를 이번 프레임에 눌렀다.
    public bool AuxPlus;
    public bool AuxMinus;
    // 공동 소모품 키를 이번 프레임에 눌렀다.
    public bool Item1;
    public bool Item2;
    // 시간 정지 키를 이번 프레임에 눌렀다(스토리 원정).
    public bool Freeze;

    public bool HasAny => X != 0f || Y != 0f || Action || Held || Release || Aux != 0f || AuxPlus || AuxMinus || Item1 || Item2 || Freeze;
}

public struct GameInputCommand
{
    public GameInputCommandType Type;
    // Move에서만 쓴다. 0 = 1P, 1 = 2P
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
    // 플레이어 번호별 이번 프레임 입력. 게임플레이 중이 아니면 비어 있다.
    public PlayerInput[] Players;
    public bool MenuRequested;

    private readonly Queue<GameInputCommand> _commands = new Queue<GameInputCommand>();
    private GameInputCommandHandler _handler;
    private MovementInput[] _latestMoves;
    private bool[] _moveQueued;
    private PlayerInput[] _buttons;

    public int PlayerCount => Moves == null ? 0 : Moves.Length;

    public void Initialize()
    {
        if (IsInitialized) return;

        int count = GameInputBindings.PlayerCount;
        Moves = new MovementInput[count];
        _latestMoves = new MovementInput[count];
        _moveQueued = new bool[count];
        Players = new PlayerInput[count];
        _buttons = new PlayerInput[count];

        _handler = new GameInputCommandHandler();
        _handler.Initialize();

        Source = new GameInputHelper();
        Source.Initialize(this);

        IsInitialized = true;
    }

    public PlayerInput GetPlayer(int playerIndex)
    {
        if (!IsValidPlayer(playerIndex)) return default;

        return Players[playerIndex];
    }

    // GameInputHelper가 매 프레임 행동 키 상태를 넣는다.
    public void SetButtons(int playerIndex, bool pressed, bool held, bool released)
    {
        if (!IsValidPlayer(playerIndex)) return;

        _buttons[playerIndex].Action = pressed;
        _buttons[playerIndex].Held = held;
        _buttons[playerIndex].Release = released;
    }

    // GameInputHelper가 매 프레임 보조 축과 소모품 키 상태를 넣는다.
    public void SetExtras(int playerIndex, float aux, bool auxPlus, bool auxMinus, bool item1, bool item2)
    {
        if (!IsValidPlayer(playerIndex)) return;

        _buttons[playerIndex].Aux = aux;
        _buttons[playerIndex].AuxPlus = auxPlus;
        _buttons[playerIndex].AuxMinus = auxMinus;
        _buttons[playerIndex].Item1 = item1;
        _buttons[playerIndex].Item2 = item2;
    }

    // GameInputHelper가 매 프레임 시간 정지 키 상태를 넣는다.
    public void SetFreeze(int playerIndex, bool pressed)
    {
        if (!IsValidPlayer(playerIndex)) return;

        _buttons[playerIndex].Freeze = pressed;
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

        if (command.Type == GameInputCommandType.Move && !IsValidPlayer(command.PlayerIndex)) return;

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
                    Moves[player] = _handler.CanUseInput() ? _latestMoves[player] : default;
                    continue;

                case GameInputCommandType.Menu:
                    MenuRequested = true;
                    ResetMoves();
                    break;
            }

            _handler.Execute(command);
        }

        bool gameplay = _handler.CanUseInput();
        for (int i = 0; i < Players.Length; i++)
        {
            if (!gameplay)
            {
                Players[i] = default;
                continue;
            }

            Players[i] = _buttons[i];
            Players[i].X = Moves[i].X;
            Players[i].Y = Moves[i].Y;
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
            Players[i] = default;
            _buttons[i] = default;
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
