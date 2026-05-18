using OpenTK.Mathematics;

public class BulletTracer
{
    public Vector3 Start;
    public Vector3 End;
    public float Lifetime;

    public BulletTracer(Vector3 start, Vector3 end)
    {
        Start = start;
        End = end;
        Lifetime = 0.15f;
    }
}