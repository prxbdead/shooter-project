using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

public class Player
{
    public Vector3 Position { get; set; }
    public float Yaw { get; set; } = -90.0f;
    public float Speed { get; set; } = 5.0f;
    public float Scale { get; set; } = 1f;

    public Capsule Hitbox { get; private set; }

    private static readonly HashSet<string> BothLegBones = new()
    {
        "leg_upper_l_74", "leg_lower_l_71", "ankle_l_70", "ball_l_69",
        "leg_upper_l_twist_72", "leg_upper_l_twist1_73",
        "leg_upper_r_81", "leg_lower_r_77", "ankle_r_76", "ball_r_75",
        "leg_upper_r_twist_78", "leg_upper_r_twist1_79"
    };

    private Vector3 velocity = Vector3.Zero;
    private const float Gravity = -20.0f;
    private const float StepHeight = 0.2f;
    public const float PlayerHeight = 1.2f;
    public const float PlayerRadius = 0.25f;

    private bool isGrounded = false;
    private Model playerModel;
    private Model mapModel;
    private Animator? animator;
    private string currentAnimationState = string.Empty;
    
    private string currentLegAnimation = "idle";
    private enum MovementDirection { None, Forward, Left, Right, Backward }
    private MovementDirection lastMovementDirection = MovementDirection.None;

    public Player(Vector3 spawnPosition, string modelPath, Model mapCollisionModel)
    {
        Position = spawnPosition;
        playerModel = new Model(modelPath);
        mapModel = mapCollisionModel;
        Hitbox = new Capsule(Position, Position + Vector3.UnitY * PlayerHeight, PlayerRadius, PlayerHeight);

        if (playerModel.BoneCount > 0 && playerModel.RootNode != null)
        {
            animator = new Animator(playerModel.RootNode, playerModel.GlobalInverseTransform, playerModel.BoneBindings);

            for (int i = 0; i < playerModel.Animations.Count; i++)
            {
                animator.AddAnimation(playerModel.Animations[i], playerModel.Animations[i].Name);
            }

            Console.WriteLine("\n[Player] === CHARACTER SKELETON ===");
            foreach (var boneName in playerModel.BoneBindings.Keys)
            {
                Console.WriteLine($"  - {boneName}");
            }
            Console.WriteLine();

            LoadLegAnimations();

            // Explicitly set initial idle state
            currentAnimationState = "ext_idle";
            animator.PlayAnimation("ext_idle", "base");
        }


        if (playerModel.Height > 0)
        {
            Scale = PlayerHeight / playerModel.Height;
        }
    }

    private void LoadLegAnimations()
    {
        if (animator == null) return;

        Console.WriteLine("[Player] Attempting to load leg animations from FBX files...\n");

        var characterBones = new Dictionary<string, string>();
        foreach (var boneName in playerModel.BoneBindings.Keys)
        {
            characterBones[boneName] = boneName;
        }

        var animationSet = AnimationLoader.LoadAnimationSet(
            "assets/animations/run_f.fbx",
            "assets/animations/run_l.fbx",
            "assets/animations/run_r.fbx",
            "assets/animations/idle.fbx",
            "assets/animations/run_b.fbx",
            characterBones
        );

        foreach (var kvp in animationSet)
        {
            animator.AddAnimation(kvp.Value, kvp.Key);
            Console.WriteLine($"[Player] ✓ Added animation: {kvp.Key}");
        }

        Console.WriteLine($"[Player] Leg animation load complete. Total animations: {animationSet.Count}/5\n");
    }

    private string? ResolveAnimationName(string requestedName)
    {
        if (animator == null) return null;

        // Direct match first
        if (animator.HasAnimation(requestedName)) return requestedName;

        // Force idle mapping
        if (requestedName.Equals("idle", StringComparison.OrdinalIgnoreCase))
        {
            return animator.HasAnimation("ext_idle") ? "ext_idle" : null;
        }

        string capitalized = char.ToUpper(requestedName[0]) + requestedName.Substring(1);
        if (animator.HasAnimation(capitalized)) return capitalized;

        string lower = requestedName.ToLowerInvariant();
        foreach (var animation in playerModel.Animations)
        {
            string candidateLower = animation.Name.ToLowerInvariant();
            if (candidateLower == lower || candidateLower.Contains(lower) || lower.Contains(candidateLower))
                return animation.Name;
        }

        return null;
    }


    private MovementDirection GetMovementDirection(Vector3 moveDirection, Vector3 cameraForward)
    {
        if (moveDirection == Vector3.Zero)
            return MovementDirection.None;

        Vector3 cameraRight = Vector3.Normalize(Vector3.Cross(cameraForward, Vector3.UnitY));
        float forwardAmount = Vector3.Dot(moveDirection, cameraForward);
        float rightAmount = Vector3.Dot(moveDirection, cameraRight);

        if (Math.Abs(forwardAmount) >= Math.Abs(rightAmount))
        {
            if (forwardAmount >= 0f)
                return MovementDirection.Forward;
            return MovementDirection.Backward;
        }

        if (rightAmount >= 0f)
            return MovementDirection.Right;
        return MovementDirection.Left;
    }

    private MovementDirection GetMovementDirectionFromInput(KeyboardState input)
    {
        bool w = input.IsKeyDown(Keys.W);
        bool a = input.IsKeyDown(Keys.A);
        bool s = input.IsKeyDown(Keys.S);
        bool d = input.IsKeyDown(Keys.D);

        if (w && !a && !s && !d) return MovementDirection.Forward;
        if (s && !a && !w && !d) return MovementDirection.Backward;
        if (a && !w && !s && !d) return MovementDirection.Left;
        if (d && !a && !w && !s) return MovementDirection.Right;

        if (w && !s) return MovementDirection.Forward;
        if (s && !w) return MovementDirection.Backward;
        if (a && !d) return MovementDirection.Left;
        if (d && !a) return MovementDirection.Right;

        return MovementDirection.None;
    }

    private void PlayLegAnimation(MovementDirection direction)
    {
        if (animator == null)
            return;

        string? animationName = direction switch
        {
            MovementDirection.Forward => "run_fwd",
            MovementDirection.Left => "run_left",
            MovementDirection.Right => "run_right",
            MovementDirection.Backward => "run_back",
            _ => null
        };

        if (animationName == "run_back" && !animator.HasAnimation("run_back"))
        {
            animationName = "run_fwd";
        }

        if (animationName != null && currentLegAnimation != animationName)
        {
            if (animator.HasAnimation(animationName))
            {
                currentLegAnimation = animationName;
                animator.PlayAnimation(animationName, "legs", BothLegBones, 1.0f);
            }
            else
            {
                Console.WriteLine($"[Player] WARNING: Animation not found: {animationName}");
            }
        }
    }

    private void StopLegAnimation()
    {
        if (animator != null && currentLegAnimation != "idle")
        {
            currentLegAnimation = "idle";
            animator.StopAnimation("legs");
        }
    }

    public void Update(KeyboardState input, float cameraYaw, float deltaTime)
    {
        if (animator != null) animator.Update(deltaTime);

        if (!isGrounded)
        {
            velocity.Y += Gravity * deltaTime;
            velocity.Y = Math.Max(velocity.Y, -50f);
        }

        if (input.IsKeyDown(Keys.Space) && isGrounded)
        {
            velocity.Y = 6.0f;
            isGrounded = false;
            PlayAnimation("jump");
        }

        Vector3 front = new Vector3(
            (float)Math.Cos(MathHelper.DegreesToRadians(cameraYaw)),
            0,
            (float)Math.Sin(MathHelper.DegreesToRadians(cameraYaw))
        ).Normalized();

        Yaw = MathHelper.RadiansToDegrees((float)Math.Atan2(-front.Z, front.X));

        Vector3 right = Vector3.Normalize(Vector3.Cross(front, Vector3.UnitY));
        Vector3 moveDirection = Vector3.Zero;

        if (input.IsKeyDown(Keys.W)) moveDirection += front;
        if (input.IsKeyDown(Keys.S)) moveDirection -= front;
        if (input.IsKeyDown(Keys.A)) moveDirection -= right;
        if (input.IsKeyDown(Keys.D)) moveDirection += right;

        if (moveDirection != Vector3.Zero)
        {
            moveDirection.Normalize();
            
            MovementDirection direction = GetMovementDirectionFromInput(input);
            if (direction != lastMovementDirection)
            {
                PlayLegAnimation(direction);
                lastMovementDirection = direction;
            }

            if (animator != null)
            {
                float normalizedSpeed = Math.Clamp(Speed / 6.5f, 0.6f, 0.85f);
                animator.SetLayerPlaybackSpeed("legs", normalizedSpeed);
            }
            
            PlayAnimation("idle");
        }
        else
        {
            PlayAnimation("idle");
            StopLegAnimation();
            lastMovementDirection = MovementDirection.None;

            if (animator != null)
            {
                animator.SetLayerPlaybackSpeed("legs", 0.65f);
            }
        }

        Vector3 horizontalMove = moveDirection * Speed * deltaTime;
        Vector3 verticalMove = Vector3.UnitY * velocity.Y * deltaTime;
        Vector3 finalMove = horizontalMove + verticalMove;
        Vector3 newPosition = Position + finalMove;

        Capsule testHitbox = new Capsule(
            newPosition + Vector3.UnitY * Hitbox.Radius,
            newPosition + Vector3.UnitY * (PlayerHeight - Hitbox.Radius),
            Hitbox.Radius,
            Hitbox.Height
        );

        if (mapModel == null || !mapModel.IsCapsuleColliding(testHitbox))
        {
            Position = newPosition;
        }
        else
        {
            Vector3 verticalPosition = Position + verticalMove;
            Capsule verticalHitbox = new Capsule(
                verticalPosition + Vector3.UnitY * Hitbox.Radius,
                verticalPosition + Vector3.UnitY * (PlayerHeight - Hitbox.Radius),
                Hitbox.Radius,
                Hitbox.Height
            );

            if (mapModel == null || !mapModel.IsCapsuleColliding(verticalHitbox))
            {
                Position = verticalPosition;
            }
            else if (velocity.Y > 0f)
            {
                velocity.Y = 0f;
            }

            Vector3 horizTargetPosition = Position + horizontalMove;
            Capsule horizHitbox = new Capsule(
                horizTargetPosition + Vector3.UnitY * Hitbox.Radius,
                horizTargetPosition + Vector3.UnitY * (PlayerHeight - Hitbox.Radius),
                Hitbox.Radius,
                Hitbox.Height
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
                    Vector3 raisedPosition = Position + Vector3.UnitY * StepHeight;
                    Capsule raisedHitbox = new Capsule(raisedPosition + Vector3.UnitY * Hitbox.Radius, raisedPosition + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);
                    if (mapModel == null || !mapModel.IsCapsuleColliding(raisedHitbox))
                    {
                        Vector3 raisedForwardPosition = raisedPosition + horizontalMove;
                        Capsule raisedForwardHitbox = new Capsule(raisedForwardPosition + Vector3.UnitY * Hitbox.Radius, raisedForwardPosition + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);
                        if (mapModel == null || !mapModel.IsCapsuleColliding(raisedForwardHitbox))
                        {
                            Vector3 finalStepPosition = raisedForwardPosition;
                            for (float h = 0.05f; h <= StepHeight; h += 0.05f)
                            {
                                Vector3 testDownPos = raisedForwardPosition - Vector3.UnitY * h;
                                Capsule testDownHitbox = new Capsule(testDownPos + Vector3.UnitY * Hitbox.Radius, testDownPos + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);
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
                    Vector3 deltaX = new Vector3(horizontalMove.X, 0f, 0f);
                    Vector3 slideX = Position + deltaX;
                    Capsule slideXHitbox = new Capsule(slideX + Vector3.UnitY * Hitbox.Radius, slideX + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);

                    if (mapModel == null || !mapModel.IsCapsuleColliding(slideXHitbox))
                    {
                        Position = slideX;
                        resolved = true;
                    }
                    else if (isGrounded)
                    {
                        Vector3 raisedPosition = Position + Vector3.UnitY * StepHeight;
                        Capsule raisedHitbox = new Capsule(raisedPosition + Vector3.UnitY * Hitbox.Radius, raisedPosition + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);
                        if (mapModel == null || !mapModel.IsCapsuleColliding(raisedHitbox))
                        {
                            Vector3 raisedForwardPosition = raisedPosition + deltaX;
                            Capsule raisedForwardHitbox = new Capsule(raisedForwardPosition + Vector3.UnitY * Hitbox.Radius, raisedForwardPosition + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);
                            if (mapModel == null || !mapModel.IsCapsuleColliding(raisedForwardHitbox))
                            {
                                Vector3 finalStepPosition = raisedForwardPosition;
                                for (float h = 0.05f; h <= StepHeight; h += 0.05f)
                                {
                                    Vector3 testDownPos = raisedForwardPosition - Vector3.UnitY * h;
                                    Capsule testDownHitbox = new Capsule(testDownPos + Vector3.UnitY * Hitbox.Radius, testDownPos + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);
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
                    Vector3 deltaZ = new Vector3(0f, 0f, horizontalMove.Z);
                    Vector3 slideZ = Position + deltaZ;
                    Capsule slideZHitbox = new Capsule(slideZ + Vector3.UnitY * Hitbox.Radius, slideZ + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);

                    if (mapModel == null || !mapModel.IsCapsuleColliding(slideZHitbox))
                    {
                        Position = slideZ;
                    }
                    else if (isGrounded)
                    {
                        Vector3 raisedPosition = Position + Vector3.UnitY * StepHeight;
                        Capsule raisedHitbox = new Capsule(raisedPosition + Vector3.UnitY * Hitbox.Radius, raisedPosition + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);
                        if (mapModel == null || !mapModel.IsCapsuleColliding(raisedHitbox))
                        {
                            Vector3 raisedForwardPosition = raisedPosition + deltaZ;
                            Capsule raisedForwardHitbox = new Capsule(raisedForwardPosition + Vector3.UnitY * Hitbox.Radius, raisedForwardPosition + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);
                            if (mapModel == null || !mapModel.IsCapsuleColliding(raisedForwardHitbox))
                            {
                                Vector3 finalStepPosition = raisedForwardPosition;
                                for (float h = 0.05f; h <= StepHeight; h += 0.05f)
                                {
                                    Vector3 testDownPos = raisedForwardPosition - Vector3.UnitY * h;
                                    Capsule testDownHitbox = new Capsule(testDownPos + Vector3.UnitY * Hitbox.Radius, testDownPos + Vector3.UnitY * (PlayerHeight - Hitbox.Radius), Hitbox.Radius, Hitbox.Height);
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

        Capsule groundCheck = new Capsule(
            Position + Vector3.UnitY * (Hitbox.Radius - 0.15f),
            Position + Vector3.UnitY * (Hitbox.Radius + 0.05f),
            Hitbox.Radius,
            Hitbox.Height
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
    }

    private void PlayAnimation(string stateName)
    {
        if (animator == null) return;

        string? resolvedName = ResolveAnimationName(stateName);
        if (resolvedName == null || currentAnimationState == resolvedName) return;

        currentAnimationState = resolvedName;
        animator.PlayAnimation(resolvedName, "base");
    }

    public void Draw(Shader shader)
    {
        Matrix4 modelMatrix = Matrix4.CreateScale(Scale) *
                              Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw + 90.0f)) *
                              Matrix4.CreateTranslation(Position);
        shader.SetMatrix4("model", modelMatrix);
        playerModel.Draw(shader, animator?.BoneTransforms);
    }
}