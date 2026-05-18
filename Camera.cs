using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

public class Camera
{
    public float Pitch { get; set; } = 20.0f;
    public float Yaw { get; set; } = -90.0f;
    public float Sensitivity { get; set; } = 0.1f;
    public float Distance { get; set; } = 1.0f;

    public Camera() { }

    public Vector3 GetFrontDirection()
    {
        float pitchRad = MathHelper.DegreesToRadians(Pitch);
        float yawRad = MathHelper.DegreesToRadians(Yaw);
        return new Vector3(
            MathF.Cos(pitchRad) * MathF.Cos(yawRad),
            MathF.Sin(pitchRad),
            MathF.Cos(pitchRad) * MathF.Sin(yawRad)
        ).Normalized();
    }

    public Matrix4 GetViewMatrix(Vector3 targetPosition, List<(Vector3, Vector3, Vector3)>? collisionTriangles = null, bool firstPerson = false)
    {
        Vector3 focusPoint = targetPosition;

        if (firstPerson)
        {
            Vector3 front = GetFrontDirection();
            return Matrix4.LookAt(focusPoint, focusPoint + front, Vector3.UnitY);
        }

        float horizontalDistance = Distance * (float)Math.Cos(MathHelper.DegreesToRadians(Pitch));
        float verticalDistance = Distance * (float)Math.Sin(MathHelper.DegreesToRadians(Pitch));

        float theta = MathHelper.DegreesToRadians(Yaw);
        float offsetX = horizontalDistance * (float)Math.Cos(theta);
        float offsetZ = horizontalDistance * (float)Math.Sin(theta);

        Vector3 desiredPosition = new Vector3(focusPoint.X - offsetX, focusPoint.Y + verticalDistance, focusPoint.Z - offsetZ);

        Vector3 rayDir = desiredPosition - focusPoint;
        float maxDist = rayDir.Length;
        rayDir.Normalize();

        float actualDist = maxDist;

        if (collisionTriangles != null)
        {
            foreach (var (v0, v1, v2) in collisionTriangles)
            {
                if (RayIntersectsTriangle(focusPoint, rayDir, v0, v1, v2, out float t))
                {
                    if (t > 0 && t < actualDist)
                    {
                        actualDist = t;
                    }
                }
            }
        }

        if (rayDir.Y > 0)
        {
            float tCeiling = (Game.MaxMapHeight - focusPoint.Y) / rayDir.Y;
            if (tCeiling > 0 && tCeiling < actualDist)
            {
                actualDist = tCeiling;
            }
        }

        if (actualDist < maxDist) actualDist = Math.Max(0.1f, actualDist - 0.2f);

        Vector3 finalPosition = focusPoint + rayDir * actualDist;

        if (finalPosition.Y > Game.MaxMapHeight) finalPosition.Y = Game.MaxMapHeight;

        return Matrix4.LookAt(finalPosition, focusPoint, Vector3.UnitY);
    }

    private bool RayIntersectsTriangle(Vector3 rayOrigin, Vector3 rayDirection, Vector3 v0, Vector3 v1, Vector3 v2, out float t)
    {
        t = 0;
        const float EPSILON = 0.0000001f;
        Vector3 edge1 = v1 - v0;
        Vector3 edge2 = v2 - v0;
        Vector3 h = Vector3.Cross(rayDirection, edge2);
        float a = Vector3.Dot(edge1, h);

        if (a > -EPSILON && a < EPSILON) return false;

        float f = 1.0f / a;
        Vector3 s = rayOrigin - v0;
        float u = f * Vector3.Dot(s, h);

        if (u < 0.0f || u > 1.0f) return false;

        Vector3 q = Vector3.Cross(s, edge1);
        float v = f * Vector3.Dot(rayDirection, q);

        if (v < 0.0f || u + v > 1.0f) return false;

        t = f * Vector3.Dot(edge2, q);
        return t > EPSILON;
    }

    public Matrix4 GetProjectionMatrix(float aspectRatio) =>
        Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(60.0f), aspectRatio, 0.1f, 90000.0f);

    public void ProcessMouseMovement(float deltaX, float deltaY)
    {
        Yaw += deltaX * Sensitivity;
        Pitch -= deltaY * Sensitivity;
        Pitch = Math.Clamp(Pitch, -89.0f, 89.0f);
    }
}