using OpenTK.Mathematics;

public class BulletHole
{
    public Vector3 Position;
    public Vector3 Normal;

    public BulletHole(Vector3 pos, Vector3 normal)
    {
        Position = pos;
        Normal = normal;
    }
}