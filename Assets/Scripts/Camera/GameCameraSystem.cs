// 카메라 환경 종류. 미니게임이 시작할 때 자기에게 맞는 환경을 고른다.
public enum CameraViewType
{
    // 정면 직교 카메라. 유닛이 2D처럼 보이고 화면 평면(XY)에서 움직인다.
    Side2D,
    // 기울어진 원근 탑뷰. 유닛이 바닥 평면(XZ)에서 움직인다.
    TiltedTop3D
}

// 현재 카메라 환경을 관리한다. 환경별 값은 Resources/Camera/GameCameraSettings 에셋에 있다.
public sealed class GameCameraSystem
{
    public bool IsInitialized;
    public CameraViewType View;
    public GameCameraHelper Rig;

    // 유닛 이동 평면. 3D 탑뷰에서는 바닥(XZ), 2D에서는 화면 평면(XY)
    public bool MovesOnGround => View == CameraViewType.TiltedTop3D;

    public void Initialize()
    {
        if (IsInitialized) return;

        Rig = new GameCameraHelper();
        Rig.Initialize();
        View = Rig.DefaultView;
        IsInitialized = true;
    }

    // 미니게임이 시작할 때 호출해 카메라 환경을 바꾼다.
    public void SetView(CameraViewType view)
    {
        if (!IsInitialized) return;

        View = view;
        Rig.Apply(view);
    }

    // 개발용. 두 환경을 번갈아 적용한다.
    public void ToggleView()
    {
        SetView(View == CameraViewType.Side2D ? CameraViewType.TiltedTop3D : CameraViewType.Side2D);
    }

    // 씬이 바뀌어도 현재 환경을 유지한다.
    public void BindScene()
    {
        if (!IsInitialized) return;

        Rig.Bind();
        Rig.Apply(View);
    }

    public void UnbindScene()
    {
        if (!IsInitialized) return;

        Rig.Unbind();
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Rig.Shutdown();
        Rig = null;
        IsInitialized = false;
    }
}
