using System;
using UnityEngine;

// 카메라 환경 하나의 값
[Serializable]
public sealed class CameraViewSettings
{
    public bool Orthographic;
    // 카메라가 바라보는 지점
    public Vector3 Target;
    // 아래로 기울인 각도. 0이면 정면, 90이면 수직 탑뷰
    public float Pitch;
    public float Yaw;
    // Target에서 카메라까지의 거리
    public float Distance = 10f;
    // 원근 카메라일 때만 쓴다.
    public float FieldOfView = 60f;
    // 직교 카메라일 때만 쓴다. 화면 세로의 절반 크기
    public float OrthographicSize = 5f;
}

// 카메라 환경별 값을 모은 에셋. Resources/Camera/GameCameraSettings에 둔다. 값은 임시값이다.
[CreateAssetMenu(fileName = "GameCameraSettings", menuName = "Game/Camera Settings")]
public sealed class GameCameraSettings : ScriptableObject
{
    public CameraViewType DefaultView = CameraViewType.Side2D;

    // 사이드 패널을 뺀 메인 영역의 화면 비율. 사이드 패널 폭과 맞춘다.
    public Rect MainViewport = new Rect(0.25f, 0f, 0.75f, 1f);

    public CameraViewSettings Side2D = new CameraViewSettings
    {
        Orthographic = true,
        Distance = 10f,
        OrthographicSize = 5f
    };

    public CameraViewSettings TiltedTop3D = new CameraViewSettings
    {
        Orthographic = false,
        Pitch = 55f,
        Distance = 14f,
        FieldOfView = 40f
    };

    public CameraViewSettings Get(CameraViewType view)
    {
        switch (view)
        {
            case CameraViewType.Side2D:
                return Side2D;

            case CameraViewType.TiltedTop3D:
                return TiltedTop3D;
        }

        return null;
    }
}
