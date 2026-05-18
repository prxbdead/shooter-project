using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

public class Ball
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Radius = 0.1f;
    private Model model;

    private const float Gravity = -13.33f;
    private const float Friction = 0.4f;
    private const float Bounciness = 0.65f;

    public Ball(string modelPath, Vector3 startPosition)
    {
        Position = startPosition;
        model = new Model(modelPath);
    }

    public void Update(List<Player> allPlayers, List<(Vector3 v0, Vector3 v1, Vector3 v2)> collisionTriangles, float deltaTime)
    {
        Velocity.Y += Gravity * deltaTime;

        Velocity.X *= (1.0f - 0.15f * deltaTime);
        Velocity.Z *= (1.0f - 0.15f * deltaTime);

        Position += Velocity * deltaTime;

        foreach (var player in allPlayers)
        {
            Vector3 toBall = Position - player.Position;
            float horizontalDist = new Vector2(toBall.X, toBall.Z).Length;
            
            if (Position.Y >= player.Position.Y - Radius && Position.Y <= player.Position.Y + Player.StandingHeight + Radius)
            {
                float minDist = Player.PlayerRadius + Radius;
                if (horizontalDist < minDist)
                {
                    Vector3 pushDir = new Vector3(toBall.X, 0, toBall.Z);
                    if (pushDir.LengthSquared < 0.001f) pushDir = Vector3.UnitX;
                    pushDir.Normalize();

                    Position.X = player.Position.X + pushDir.X * minDist;
                    Position.Z = player.Position.Z + pushDir.Z * minDist;

                    Vector3 kickVel = pushDir * 3.5f;
                    if (player.Velocity.LengthSquared > 0.1f)
                    {
                        kickVel += player.Velocity * 1.3f;
                    }
                    kickVel.Y = Math.Max(kickVel.Y, 2.5f);
                    Velocity = kickVel;
                }
            }
        }

        if (collisionTriangles != null)
        {
            foreach (var (v0, v1, v2) in collisionTriangles)
            {
                float minX = Math.Min(v0.X, Math.Min(v1.X, v2.X)) - Radius;
                float maxX = Math.Max(v0.X, Math.Max(v1.X, v2.X)) + Radius;
                float minY = Math.Min(v0.Y, Math.Min(v1.Y, v2.Y)) - Radius;
                float maxY = Math.Max(v0.Y, Math.Max(v1.Y, v2.Y)) + Radius;
                float minZ = Math.Min(v0.Z, Math.Min(v1.Z, v2.Z)) - Radius;
                float maxZ = Math.Max(v0.Z, Math.Max(v1.Z, v2.Z)) + Radius;

                if (Position.X < minX || Position.X > maxX ||
                    Position.Y < minY || Position.Y > maxY ||
                    Position.Z < minZ || Position.Z > maxZ)
                {
                    continue;
                }

                Vector3 closestPt = ClosestPointOnTriangle(Position, v0, v1, v2);
                Vector3 toBall = Position - closestPt;
                float distSq = toBall.LengthSquared;

                if (distSq < Radius * Radius && distSq > 0.00001f)
                {
                    float dist = MathF.Sqrt(distSq);
                    Vector3 normal = toBall / dist;

                    Position = closestPt + normal * Radius;

                    float dot = Vector3.Dot(Velocity, normal);
                    if (dot < 0)
                    {
                        Velocity = Velocity - (1.0f + Bounciness) * dot * normal;
                        Vector3 tangent = Velocity - Vector3.Dot(Velocity, normal) * normal;
                        Velocity -= tangent * Friction;
                    }
                }
            }
        }

        if (Position.Y > Game.MaxMapHeight - Radius)
        {
            Position.Y = Game.MaxMapHeight - Radius;
            if (Velocity.Y > 0) Velocity.Y = -Velocity.Y * Bounciness;
        }
    }

    private Vector3 ClosestPointOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 ap = p - a;

        float d1 = Vector3.Dot(ab, ap);
        float d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return a;

        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp);
        float d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return b;

        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp);
        float d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return c;

        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));

        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));

        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));

        float denom = 1.0f / (va + vb + vc);
        return a + ab * (vb * denom) + ac * (vc * denom);
    }

    public void Draw(Shader shader)
    {
        Matrix4 modelMatrix = Matrix4.CreateScale(Radius * 2.5f) * Matrix4.CreateTranslation(Position);
        shader.SetMatrix4("model", modelMatrix);
        shader.SetInt("hasSkinning", 0);
        model.Draw(shader);
    }
}