using System;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

public class Player
{
    public Vector3 Position { get; set; }
    public float Yaw { get; set; } = -90.0f;
    public float Speed { get; set; } = 5.0f;
    public float Scale { get; set; } = 1.0f;

    public Capsule Hitbox { get; private set; }

    private Vector3 velocity = Vector3.Zero;
    private const float Gravity    = -20.0f;
    private const float SafetyNet  = -10000f; // FIX: was 0f — blocked player from any area below Y=0
    private const float StepHeight = 0.5f;
    private bool isGrounded = false;

    private Model playerModel;
    private Model mapModel;

    public Player(Vector3 spawnPosition, string modelPath, Model mapCollisionModel)
    {
        Position    = spawnPosition;
        playerModel = new Model(modelPath);
        mapModel    = mapCollisionModel;
        Hitbox      = new Capsule(Position, Position + Vector3.UnitY * 1.8f, 0.4f);
    }

    public void Update(KeyboardState input, float cameraYaw, float deltaTime)
    {
// --- VERTICAL MOVEMENT (GRAVITY) ---
        if (!isGrounded)
        {
            velocity.Y += Gravity * deltaTime;
            velocity.Y = Math.Max(velocity.Y, -50f); // terminal velocity cap
        }

        // --- HORIZONTAL MOVEMENT DIRECTION ---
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
            Yaw = MathHelper.RadiansToDegrees((float)Math.Atan2(-moveDirection.Z, moveDirection.X));
        }

        // Combine movements into distinct components for safe resolution
        Vector3 horizontalMove = moveDirection * Speed * deltaTime;
        Vector3 verticalMove = Vector3.UnitY * velocity.Y * deltaTime;
        Vector3 finalMove = horizontalMove + verticalMove;

        Vector3 newPosition = Position + finalMove;

        // Test full movement collision
        Capsule testHitbox = new Capsule(
            newPosition + Vector3.UnitY * Hitbox.Radius,
            newPosition + Vector3.UnitY * (1.8f - Hitbox.Radius),
            Hitbox.Radius
        );

        if (mapModel == null || !mapModel.IsCapsuleColliding(testHitbox))
        {
            Position = newPosition;
        }
        else
        {
            // Resolve vertical movement first
            Vector3 verticalPosition = Position + verticalMove;
            Capsule verticalHitbox = new Capsule(
                verticalPosition + Vector3.UnitY * Hitbox.Radius,
                verticalPosition + Vector3.UnitY * (1.8f - Hitbox.Radius),
                Hitbox.Radius
            );

            if (mapModel == null || !mapModel.IsCapsuleColliding(verticalHitbox))
            {
                Position = verticalPosition;
            }
            else if (velocity.Y > 0f)
            {
                velocity.Y = 0f; // Bonk ceiling
            }

            // Resolve horizontal movement with step-up and wall-sliding
            Vector3 horizTargetPosition = Position + horizontalMove;
            Capsule horizHitbox = new Capsule(
                horizTargetPosition + Vector3.UnitY * Hitbox.Radius,
                horizTargetPosition + Vector3.UnitY * (1.8f - Hitbox.Radius),
                Hitbox.Radius
            );

            if (mapModel == null || !mapModel.IsCapsuleColliding(horizHitbox))
            {
                Position = horizTargetPosition;
            }
            else
            {
                bool resolved = false;

                if (isGrounded)
                {
                    // Try step-up on full horizontal move
                    Vector3 raisedPosition = Position + Vector3.UnitY * StepHeight;
                    Capsule raisedHitbox = new Capsule(raisedPosition + Vector3.UnitY * Hitbox.Radius, raisedPosition + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);
                    if (mapModel == null || !mapModel.IsCapsuleColliding(raisedHitbox))
                    {
                        Vector3 raisedForwardPosition = raisedPosition + horizontalMove;
                        Capsule raisedForwardHitbox = new Capsule(raisedForwardPosition + Vector3.UnitY * Hitbox.Radius, raisedForwardPosition + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);
                        if (mapModel == null || !mapModel.IsCapsuleColliding(raisedForwardHitbox))
                        {
                            Vector3 finalStepPosition = raisedForwardPosition;
                            for (float h = 0.05f; h <= StepHeight; h += 0.05f)
                            {
                                Vector3 testDownPos = raisedForwardPosition - Vector3.UnitY * h;
                                Capsule testDownHitbox = new Capsule(testDownPos + Vector3.UnitY * Hitbox.Radius, testDownPos + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);
                                if (mapModel != null && mapModel.IsCapsuleColliding(testDownHitbox)) break;
                                finalStepPosition = testDownPos;
                            }
                            Position = finalStepPosition;
                            resolved = true;
                        }
                    }
                }

                if (!resolved)
                {
                    // Wall slide — try X axis
                    Vector3 deltaX = new Vector3(horizontalMove.X, 0f, 0f);
                    Vector3 slideX = Position + deltaX;
                    Capsule slideXHitbox = new Capsule(slideX + Vector3.UnitY * Hitbox.Radius, slideX + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);

                    if (mapModel == null || !mapModel.IsCapsuleColliding(slideXHitbox))
                    {
                        Position = slideX;
                        resolved = true;
                    }
                    else if (isGrounded)
                    {
                        // Try step-up on X slide deflection
                        Vector3 raisedPosition = Position + Vector3.UnitY * StepHeight;
                        Capsule raisedHitbox = new Capsule(raisedPosition + Vector3.UnitY * Hitbox.Radius, raisedPosition + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);
                        if (mapModel == null || !mapModel.IsCapsuleColliding(raisedHitbox))
                        {
                            Vector3 raisedForwardPosition = raisedPosition + deltaX;
                            Capsule raisedForwardHitbox = new Capsule(raisedForwardPosition + Vector3.UnitY * Hitbox.Radius, raisedForwardPosition + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);
                            if (mapModel == null || !mapModel.IsCapsuleColliding(raisedForwardHitbox))
                            {
                                Vector3 finalStepPosition = raisedForwardPosition;
                                for (float h = 0.05f; h <= StepHeight; h += 0.05f)
                                {
                                    Vector3 testDownPos = raisedForwardPosition - Vector3.UnitY * h;
                                    Capsule testDownHitbox = new Capsule(testDownPos + Vector3.UnitY * Hitbox.Radius, testDownPos + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);
                                    if (mapModel != null && mapModel.IsCapsuleColliding(testDownHitbox)) break;
                                    finalStepPosition = testDownPos;
                                }
                                Position = finalStepPosition;
                                resolved = true;
                            }
                        }
                    }
                }

                if (!resolved)
                {
                    // Wall slide — try Z axis
                    Vector3 deltaZ = new Vector3(0f, 0f, horizontalMove.Z);
                    Vector3 slideZ = Position + deltaZ;
                    Capsule slideZHitbox = new Capsule(slideZ + Vector3.UnitY * Hitbox.Radius, slideZ + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);

                    if (mapModel == null || !mapModel.IsCapsuleColliding(slideZHitbox))
                    {
                        Position = slideZ;
                    }
                    else if (isGrounded)
                    {
                        // Try step-up on Z slide deflection
                        Vector3 raisedPosition = Position + Vector3.UnitY * StepHeight;
                        Capsule raisedHitbox = new Capsule(raisedPosition + Vector3.UnitY * Hitbox.Radius, raisedPosition + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);
                        if (mapModel == null || !mapModel.IsCapsuleColliding(raisedHitbox))
                        {
                            Vector3 raisedForwardPosition = raisedPosition + deltaZ;
                            Capsule raisedForwardHitbox = new Capsule(raisedForwardPosition + Vector3.UnitY * Hitbox.Radius, raisedForwardPosition + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);
                            if (mapModel == null || !mapModel.IsCapsuleColliding(raisedForwardHitbox))
                            {
                                Vector3 finalStepPosition = raisedForwardPosition;
                                for (float h = 0.05f; h <= StepHeight; h += 0.05f)
                                {
                                    Vector3 testDownPos = raisedForwardPosition - Vector3.UnitY * h;
                                    Capsule testDownHitbox = new Capsule(testDownPos + Vector3.UnitY * Hitbox.Radius, testDownPos + Vector3.UnitY * (1.8f - Hitbox.Radius), Hitbox.Radius);
                                    if (mapModel != null && mapModel.IsCapsuleColliding(testDownHitbox)) break;
                                    finalStepPosition = testDownPos;
                                }
                                Position = finalStepPosition;
                            }
                        }
                    }
                }
            }
        }

        Hitbox.UpdatePosition(Position);

        // --- GROUND CHECK ---
        Capsule groundCheck = new Capsule(
            Position + Vector3.UnitY * (Hitbox.Radius - 0.15f),
            Position + Vector3.UnitY * (Hitbox.Radius + 0.05f),
            Hitbox.Radius
        );

        bool onMapGround = mapModel != null && mapModel.IsCapsuleColliding(groundCheck);

        if (onMapGround && velocity.Y <= 0f)
        {
            velocity.Y = 0f;
            isGrounded = true;
        }
        else
        {
            isGrounded = false;
        }

        // --- JUMPING ---
        if (input.IsKeyDown(Keys.Space) && isGrounded)
        {
            velocity.Y = 8.0f;
            isGrounded = false;
        }
    }

    // Narrow-radius probe directly below the player's feet.
    // Using a small radius (0.15f vs the capsule's 0.4f) prevents the capsule's
    // shoulder from reporting "grounded" while the player's feet are over void.
    private bool ProbeGround()
    {
        var probe = new Capsule(
            Position + Vector3.UnitY * 0.05f,
            Position + Vector3.UnitY * 0.25f,
            0.15f
        );
        return mapModel != null && mapModel.IsCapsuleColliding(probe);
    }

    // Builds the full collision capsule at an arbitrary position.
    private Capsule BuildHitbox(Vector3 pos) =>
        new Capsule(
            pos + Vector3.UnitY * Hitbox.Radius,
            pos + Vector3.UnitY * (1.8f - Hitbox.Radius),
            Hitbox.Radius
        );

    public void Draw(Shader shader)
    {
        Matrix4 modelMatrix = Matrix4.CreateScale(Scale) *
                              Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw + 90.0f)) *
                              Matrix4.CreateTranslation(Position);
        shader.SetMatrix4("model", modelMatrix);
        playerModel.Draw(shader);
    }
}