using System;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

public class Player
{
    public Vector3 Position { get; set; }
    public float Yaw { get; set; } = -90.0f;
    public float Speed { get; set; } = 75.0f;
    public float Scale { get; set; } = 1.0f;
    public float CollisionRadius { get; set; } = 1.0f;
    
    private Model playerModel;
    private Model mapModel;

    public Player(Vector3 spawnPosition, string modelPath, Model mapCollisionModel)
    {
        Position = spawnPosition;
        playerModel = new Model(modelPath);
        mapModel = mapCollisionModel;
    }

    public void ProcessInput(KeyboardState input, float cameraYaw, float deltaTime)
    {
        Vector3 front = new Vector3(
            (float)Math.Cos(MathHelper.DegreesToRadians(cameraYaw)),
            0,
            (float)Math.Sin(MathHelper.DegreesToRadians(cameraYaw))
        ).Normalized();

        Vector3 right = Vector3.Normalize(Vector3.Cross(front, Vector3.UnitY));
        Vector3 moveDirection = Vector3.Zero;

        if (input.IsKeyDown(Keys.W)) moveDirection += front;
        if (input.IsKeyDown(Keys.S)) moveDirection -= front;
        if (input.IsKeyDown(Keys.A)) moveDirection -= right;
        if (input.IsKeyDown(Keys.D)) moveDirection += right;

        if (moveDirection != Vector3.Zero)
        {
            moveDirection.Normalize();
            Vector3 newPosition = Position + moveDirection * Speed * deltaTime;
            
            // Check collision before moving
            if (mapModel != null && !mapModel.IsColliding(newPosition, CollisionRadius))
            {
                Position = newPosition;
            }
            
            Yaw = MathHelper.RadiansToDegrees((float)Math.Atan2(-moveDirection.Z, moveDirection.X));
        }
    }

    public void Draw(Shader shader)
    {
        Matrix4 modelMatrix = Matrix4.CreateScale(Scale) * 
                              Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw + 90.0f)) * 
                              Matrix4.CreateTranslation(Position);
        shader.SetMatrix4("model", modelMatrix);
        playerModel.Draw(shader);
    }
}