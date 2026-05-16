using System;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

public class Player
{
    public Vector3 Position { get; set; }
    public float Yaw { get; set; } = -90.0f;
    public float Speed { get; set; } = 75.0f;
    public float Scale { get; set; } = 1.0f;
    
    public Capsule Hitbox { get; private set; }
    
    private Vector3 velocity = Vector3.Zero;
    private const float Gravity = -15.0f;
    private const float GroundLevel = 0f;
    private const float StepHeight = 0.5f;
    private bool isGrounded = false;
    
    private Model playerModel;
    private Model mapModel;

    public Player(Vector3 spawnPosition, string modelPath, Model mapCollisionModel)
    {
        Position = spawnPosition;
        playerModel = new Model(modelPath);
        mapModel = mapCollisionModel;
        Hitbox = new Capsule(Position, Position + Vector3.UnitY * 1.8f, 0.4f);
    }

    public void Update(KeyboardState input, float cameraYaw, float deltaTime)
    {
        if (input.IsKeyDown(Keys.Space) && isGrounded)
        {
            velocity.Y = 8.0f;
            isGrounded = false;
        }

        velocity.Y += Gravity * deltaTime;
        
        Capsule groundCheckCapsule = new Capsule(
            Position + Vector3.UnitY * (Hitbox.Radius - 0.1f),
            Position + Vector3.UnitY * (Hitbox.Radius + 0.1f),
            Hitbox.Radius
        );
        
        isGrounded = Position.Y <= GroundLevel || (mapModel != null && mapModel.IsCapsuleColliding(groundCheckCapsule));
        
        float newY = Position.Y + velocity.Y * deltaTime;
        if (newY < GroundLevel)
        {
            Position = new Vector3(Position.X, GroundLevel, Position.Z);
            velocity.Y = 0;
            isGrounded = true;
        }
        else
        {
            Position = new Vector3(Position.X, newY, Position.Z);
        }

        Hitbox.UpdatePosition(Position);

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
            Vector3 horizontalMove = moveDirection * Speed * deltaTime;
            Vector3 newPosition = Position + horizontalMove;
            
            Capsule testHitbox = new Capsule(
                newPosition + Vector3.UnitY * Hitbox.Radius,
                newPosition + Vector3.UnitY * (1.8f - Hitbox.Radius),
                Hitbox.Radius
            );
            
            if (mapModel == null || !mapModel.IsCapsuleColliding(testHitbox))
            {
                Position = newPosition;
                Hitbox.UpdatePosition(Position);
            }
            else if (isGrounded)
            {
                Vector3 stepUpPosition = newPosition + Vector3.UnitY * StepHeight;
                Capsule stepUpHitbox = new Capsule(
                    stepUpPosition + Vector3.UnitY * Hitbox.Radius,
                    stepUpPosition + Vector3.UnitY * (1.8f - Hitbox.Radius),
                    Hitbox.Radius
                );
                
                if (mapModel == null || !mapModel.IsCapsuleColliding(stepUpHitbox))
                {
                    // Check if there's ground below the step-up position
                    Capsule stepDownCheck = new Capsule(
                        stepUpPosition + Vector3.UnitY * (Hitbox.Radius - 0.1f),
                        stepUpPosition + Vector3.UnitY * (Hitbox.Radius + 0.1f),
                        Hitbox.Radius
                    );
                    
                    if (mapModel != null && mapModel.IsCapsuleColliding(stepDownCheck))
                    {
                        Position = stepUpPosition;
                        Hitbox.UpdatePosition(Position);
                    }
                }
                else
                {
                    Vector3 slideX = new Vector3(newPosition.X, Position.Y, Position.Z);
                    Capsule slideXHitbox = new Capsule(
                        slideX + Vector3.UnitY * Hitbox.Radius,
                        slideX + Vector3.UnitY * (1.8f - Hitbox.Radius),
                        Hitbox.Radius
                    );
                    
                    if (mapModel == null || !mapModel.IsCapsuleColliding(slideXHitbox))
                    {
                        Position = slideX;
                        Hitbox.UpdatePosition(Position);
                    }
                    else
                    {
                        Vector3 slideZ = new Vector3(Position.X, Position.Y, newPosition.Z);
                        Capsule slideZHitbox = new Capsule(
                            slideZ + Vector3.UnitY * Hitbox.Radius,
                            slideZ + Vector3.UnitY * (1.8f - Hitbox.Radius),
                            Hitbox.Radius
                        );
                        
                        if (mapModel == null || !mapModel.IsCapsuleColliding(slideZHitbox))
                        {
                            Position = slideZ;
                            Hitbox.UpdatePosition(Position);
                        }
                    }
                }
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