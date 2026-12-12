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
    // 보조 축. 1P는 광차 1인칭 구간의 속도(E 가속, Q는 시간 정지로 옮김), 2P는 선로 전환(K 다음 선로 / I 이전 선로)
    public string[] AuxPlus;
    public string[] AuxMinus;
    // 스토리 원정의 시간 정지(기획 패키지 FreezeClock). 1P Q·왼쪽 SHIFT, 2P /·오른쪽 SHIFT
    public string[] Freeze;
    // 아케이드 공동 소모품. 1 = 도깨비 돋보기, 2 = 서리 모래시계
    public string[] Item1;
    public string[] Item2;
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
            Interact = new[] { "<Keyboard>/space" },
            AuxPlus = new[] { "<Keyboard>/e" },
            AuxMinus = new string[0],
            Freeze = new[] { "<Keyboard>/q", "<Keyboard>/leftShift" },
            Item1 = new[] { "<Keyboard>/1", "<Keyboard>/numpad1" },
            Item2 = new[] { "<Keyboard>/2", "<Keyboard>/numpad2" }
        },

        // 2P
        new PlayerInputBinding
        {
            Up = new[] { "<Keyboard>/upArrow" },
            Down = new[] { "<Keyboard>/downArrow" },
            Left = new[] { "<Keyboard>/leftArrow" },
            Right = new[] { "<Keyboard>/rightArrow" },
            Interact = new[] { "<Keyboard>/enter", "<Keyboard>/numpadEnter" },
            AuxPlus = new[] { "<Keyboard>/k", "<Keyboard>/pageDown" },
            AuxMinus = new[] { "<Keyboard>/i", "<Keyboard>/pageUp" },
            Freeze = new[] { "<Keyboard>/slash", "<Keyboard>/rightShift" },
            Item1 = new string[0],
            Item2 = new string[0]
        }
    };

    // 소리 켜기/끄기
    public static readonly string[] Mute = { "<Keyboard>/m" };

    // 개발용. 입력을 받는 미니게임을 강제로 성공 또는 패배시킨다. 필요 없으면 빈 배열로 둔다.
    public static readonly string[] DebugMinigameSuccess = { "<Keyboard>/f2" };
    public static readonly string[] DebugMinigameFailure = { "<Keyboard>/f3" };

    public static int PlayerCount => Players.Length;
}
