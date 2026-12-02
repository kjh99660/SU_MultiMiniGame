// 플레이어 입력 바인딩을 모아 둔 곳. 키를 바꿀 때는 이 파일만 고친다.
// 값은 Input System 바인딩 경로다. 예: "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/buttonSouth"
// 한 동작에 키를 여러 개 걸려면 배열에 경로를 추가한다. 예: Interact = new[] { "<Keyboard>/enter", "<Keyboard>/numpadEnter" }
public sealed class PlayerInputBinding
{
    public string[] Up;
    public string[] Down;
    public string[] Left;
    public string[] Right;
    public string[] Interact;
}

public static class GameInputBindings
{
    // 배열 순서가 플레이어 번호다. 0 = 1P, 1 = 2P
    public static readonly PlayerInputBinding[] Players =
    {
        // 1P
        new PlayerInputBinding
        {
            Up = new[] { "<Keyboard>/w" },
            Down = new[] { "<Keyboard>/s" },
            Left = new[] { "<Keyboard>/a" },
            Right = new[] { "<Keyboard>/d" },
            Interact = new[] { "<Keyboard>/q" }
        },

        // 2P
        new PlayerInputBinding
        {
            Up = new[] { "<Keyboard>/upArrow" },
            Down = new[] { "<Keyboard>/downArrow" },
            Left = new[] { "<Keyboard>/leftArrow" },
            Right = new[] { "<Keyboard>/rightArrow" },
            Interact = new[] { "<Keyboard>/enter" }
        }
    };

    // 개발용. 입력을 받는 미니게임을 강제로 성공 또는 패배시킨다. 필요 없으면 빈 배열로 둔다.
    public static readonly string[] DebugMinigameSuccess = { "<Keyboard>/f2" };
    public static readonly string[] DebugMinigameFailure = { "<Keyboard>/f3" };

    public static int PlayerCount => Players.Length;
}
