using UnityEngine;

// 미니게임 프리팹의 루트 컴포넌트. 맵, 프랍 자리, 시작 위치, 카메라 환경을 담는다.
public sealed class MinigameStage : MonoBehaviour
{
    public string DisplayName;
    public CameraViewType View = CameraViewType.Side2D;
    // 자리 표시용 규칙의 성공 시간(초). 임시값
    public float Duration = 8f;
    // 플레이어 번호 순서의 시작 위치
    public Transform[] PlayerSpawns;
}
