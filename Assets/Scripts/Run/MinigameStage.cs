using UnityEngine;

// 방 맵 프리팹의 루트 컴포넌트. 바닥, 프랍 자리(PropSpot), 카메라 환경을 담는다.
// 규칙과 플레이어 위치는 미니게임 규칙(IMinigameRule)이 정한다.
public sealed class MinigameStage : MonoBehaviour
{
    public string DisplayName;
    public CameraViewType View = CameraViewType.TiltedTop3D;
    // 하늘(Resources/Sky/<이름>, 스카이박스). 비면 하늘 없이 단색 배경
    public string Sky;
}
