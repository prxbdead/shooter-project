using System;
using OpenTK.Mathematics;

public class Camera
{
    public float Pitch { get; set; } = 20.0f;
    public float Yaw { get; set; } = -90.0f;
    public float Sensitivity { get; set; } = 0.1f;
    public float Distance { get; set; } = 1.0f;

    public Camera() { }

    public Matrix4 GetViewMatrix(Vector3 targetPosition)
    {
        float horizontalDistance = Distance * (float)Math.Cos(MathHelper.DegreesToRadians(Pitch));
        float verticalDistance = Distance * (float)Math.Sin(MathHelper.DegreesToRadians(Pitch));

        float theta = MathHelper.DegreesToRadians(Yaw);
        float offsetX = horizontalDistance * (float)Math.Cos(theta);
        float offsetZ = horizontalDistance * (float)Math.Sin(theta);

        Vector3 position = new Vector3(targetPosition.X - offsetX, targetPosition.Y + verticalDistance + 2.0f, targetPosition.Z - offsetZ);
        return Matrix4.LookAt(position, targetPosition + Vector3.UnitY * 1.5f, Vector3.UnitY);
    }

    public Matrix4 GetProjectionMatrix(float aspectRatio) => 
        Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(60.0f), aspectRatio, 0.1f, 90000.0f);

    public void ProcessMouseMovement(float xOffset, float yOffset)
    {
        Yaw += xOffset * Sensitivity;
        Pitch -= yOffset * Sensitivity;

        if (Pitch > 85.0f) Pitch = 85.0f;
        if (Pitch < -5.0f) Pitch = -5.0f;
    }
}