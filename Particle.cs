using System;
using OpenTK.Mathematics;

public class Particle
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Lifetime;

    public Particle(Vector3 pos, Vector3 vel)
    {
        Position = pos;
        Velocity = vel;
        Lifetime = 0.4f + (float)Random.Shared.NextDouble() * 0.3f;
    }
}