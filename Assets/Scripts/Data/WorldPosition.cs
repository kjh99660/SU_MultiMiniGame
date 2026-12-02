// 시스템 계층에서 쓰는 월드 좌표. UnityEngine.Vector3를 대신한다.
public struct WorldPosition
{
    public float X;
    public float Y;
    public float Z;

    public WorldPosition(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
    }
}
