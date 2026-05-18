using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

public class Ball
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Radius = 0.2f;
    private Model model;
    private Quaternion orientation = Quaternion.Identity;

    private const float Gravity = -13.33f;
    private const float RollingFriction = 5.5f; 
    private const float AirResistance = 0.15f;
    private const float Bounciness = 0.55f;
    private const float StopSpeedThreshold = 0.06f; 

    public Ball(string modelPath, Vector3 startPosition)
    {
        Position = startPosition;
        model = new Model(modelPath);
    }

    public void Update(List<Player> allPlayers, List<(Vector3 v0, Vector3 v1, Vector3 v2)> collisionTriangles, float deltaTime)
    {
        int substeps = 4;
        float stepDt = deltaTime / substeps;

        for (int step = 0; step < substeps; step++)
        {
            Vector3 oldPosition = Position;

            Velocity.Y += Gravity * stepDt;
            Velocity.X *= MathF.Exp(-AirResistance * stepDt);
            Velocity.Z *= MathF.Exp(-AirResistance * stepDt);

            Position += Velocity * stepDt;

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

            Vector3 lastSurfaceNormal = Vector3.UnitY;
            bool isTouchingSurface = false;

            if (collisionTriangles != null)
            {
                for (int iteration = 0; iteration < 3; iteration++)
                {
                    foreach (var tri in collisionTriangles)
                    {
                        float minX = Math.Min(tri.v0.X, Math.Min(tri.v1.X, tri.v2.X)) - Radius;
                        float maxX = Math.Max(tri.v0.X, Math.Max(tri.v1.X, tri.v2.X)) + Radius;
                        float minY = Math.Min(tri.v0.Y, Math.Min(tri.v1.Y, tri.v2.Y)) - Radius;
                        float maxY = Math.Max(tri.v0.Y, Math.Max(tri.v1.Y, tri.v2.Y)) + Radius;
                        float minZ = Math.Min(tri.v0.Z, Math.Min(tri.v1.Z, tri.v2.Z)) - Radius;
                        float maxZ = Math.Max(tri.v0.Z, Math.Max(tri.v1.Z, tri.v2.Z)) + Radius;

                        if (Position.X < minX || Position.X > maxX ||
                            Position.Y < minY || Position.Y > maxY ||
                            Position.Z < minZ || Position.Z > maxZ)
                        {
                            continue;
                        }

                        Vector3 closestPt = ClosestPointOnTriangle(Position, tri.v0, tri.v1, tri.v2);
                        Vector3 toBall = Position - closestPt;
                        float distSq = toBall.LengthSquared;
                        Vector3 normal;

                        if (distSq < 0.00001f)
                        {
                            normal = Vector3.Cross(tri.v1 - tri.v0, tri.v2 - tri.v0).Normalized();
                            if (Vector3.Dot(Velocity, normal) > 0) normal = -normal;
                            Position = closestPt + normal * (Radius + 0.012f);
                            distSq = Radius * Radius;
                        }

                        if (distSq < Radius * Radius)
                        {
                            float dist = MathF.Sqrt(distSq);
                            normal = (dist > 0.0001f) ? toBall / dist : Vector3.Cross(tri.v1 - tri.v0, tri.v2 - tri.v0).Normalized();

                            Position = closestPt + normal * (Radius + 0.012f);
                            lastSurfaceNormal = normal;
                            isTouchingSurface = true;

                            float normalVel = Vector3.Dot(Velocity, normal);
                            if (normalVel < 0)
                            {
                                float bounceFactor = (-normalVel > 1.0f) ? (1.0f + Bounciness) : 1.0f;
                                Velocity -= normal * bounceFactor * normalVel;
                            }

                            Vector3 gravityVec = new Vector3(0, Gravity, 0);
                            Vector3 slopeAcceleration = gravityVec - Vector3.Dot(gravityVec, normal) * normal;
                            Velocity += slopeAcceleration * stepDt;

                            Vector3 tangentVel = Velocity - Vector3.Dot(Velocity, normal) * normal;
                            if (tangentVel.LengthSquared > 0.0001f)
                            {
                                Velocity -= tangentVel * (1.0f - MathF.Exp(-RollingFriction * stepDt));
                                
                                float linearDrop = 0.35f * stepDt;
                                if (tangentVel.Length <= linearDrop)
                                    Velocity -= tangentVel;
                                else
                                    Velocity -= tangentVel.Normalized() * linearDrop;
                            }
                        }
                    }
                }
            }

            if (Position.Y > Game.MaxMapHeight - Radius)
            {
                Position.Y = Game.MaxMapHeight - Radius;
                if (Velocity.Y > 0) Velocity.Y = -Velocity.Y * Bounciness;
            }

            if (isTouchingSurface && Velocity.LengthSquared < (StopSpeedThreshold * StopSpeedThreshold))
            {
                Velocity = Vector3.Zero;
            }

            Vector3 deltaPos = Position - oldPosition;
            float distanceMoved = deltaPos.Length;
            if (distanceMoved > 0f)
            {
                Vector3 currentNormal = isTouchingSurface ? lastSurfaceNormal : Vector3.UnitY;
                Vector3 rotationAxis = Vector3.Cross(currentNormal, deltaPos);
                
                if (rotationAxis.LengthSquared < 0.00001f)
                {
                    rotationAxis = Vector3.Cross(Vector3.UnitY, deltaPos);
                }

                if (rotationAxis.LengthSquared > 0f)
                {
                    rotationAxis.Normalize();
                    float angle = distanceMoved / Radius;
                    Quaternion deltaRotation = Quaternion.FromAxisAngle(rotationAxis, angle);
                    orientation = deltaRotation * orientation;
                    orientation.Normalize();
                }
            }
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
        Matrix4 scaleMat = Matrix4.CreateScale(Radius);
        Matrix4 rotMat = Matrix4.CreateFromQuaternion(orientation);
        Matrix4 transMat = Matrix4.CreateTranslation(Position);

        Matrix4 modelMatrix = scaleMat * rotMat * transMat;
        shader.SetMatrix4("model", modelMatrix);
        shader.SetInt("hasSkinning", 0);
        model.Draw(shader);
    }
}