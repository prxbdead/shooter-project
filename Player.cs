using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

public class Player
{
    public Vector3 Position { get; set; }
    public float Yaw { get; set; } = -90.0f;
    public float Scale { get; set; } = 1f;

    public Capsule Hitbox { get; private set; }

    private static readonly HashSet<string> BothLegBones = new()
    {
        "mixamorig:Hips",
        "mixamorig:LeftUpLeg",  "mixamorig:LeftLeg",  "mixamorig:LeftFoot",  "mixamorig:LeftToeBase",
        "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase"
    };

    public Vector3 Velocity;
    private bool isGrounded = false;
    private bool isCrouching = false;
    private Model playerModel;
    private Model mapModel;
    private Animator? animator;
    
    public const float PlayerRadius = 0.25f;
    public const float StandingHeight = 1.2f;   
    public const float CrouchHeight = 0.9f;     
    private const float StepHeight = 0.2f;

    private const float MaxRunSpeed = 4.16f;    
    private const float MaxWalkSpeed = 2.16f;   
    private const float MaxCrouchSpeed = 1.41f; 
    private const float AirSpeedCap = 0.5f;     
    private const float GroundAccel = 10.0f;
    private const float AirAccel = 100.0f; 
    private const float Friction = 4.0f;
    private const float StopSpeed = 1.66f;      
    private const float Gravity = -13.33f;      
    private const float JumpVelocity = 5.0f;    

    public Weapon? CurrentWeapon { get; private set; }

    private string currentBaseAnimation = string.Empty;
    private string currentLegAnimation = "idle";

    public Vector3 CameraTarget { get; private set; }

    // Applied your new values and moved it slightly higher on the Y axis (0.050 -> 0.070)
    public Vector3 GunRotation = new Vector3(-42.1f, 308.9f, -14.7f); 
    public float GunScale = 1.10f;
    public Vector3 GunOffset = new Vector3(0.000f, 0.070f, 0.000f); 

    public Player(Vector3 spawnPosition, string modelPath, Model mapCollisionModel)
    {
        Position = spawnPosition;
        playerModel = new Model(modelPath);
        mapModel = mapCollisionModel;
        Hitbox = new Capsule(Position, Position + Vector3.UnitY * StandingHeight, PlayerRadius, StandingHeight);

        if (playerModel.BoneCount > 0 && playerModel.RootNode != null)
        {
            animator = new Animator(playerModel.RootNode, playerModel.GlobalInverseTransform, playerModel.BoneBindings);
            LoadAllAnimations();
            PlayBaseAnimation("idle");
        }

        if (playerModel.Height > 0) Scale = StandingHeight / playerModel.Height;

        const string gunPath = "assets/weapons/m4a4.glb";
        if (System.IO.File.Exists(gunPath))
        {
            CurrentWeapon = new Weapon(gunPath, "mixamorig:RightHand", "v_weapon_m4a1_trigger_1");
        }
    }

    private void LoadAllAnimations()
    {
        if (animator == null) return;

        string[] animFiles = {
            "crouch_back", "crouch_back_left", "crouch_back_right", "crouch_fwd",
            "crouch_fwd_left", "crouch_fwd_right", "crouch_idle", "crouch_left",
            "crouch_right", "fall", "float", "idle", "jump",
            "run_back", "run_back_left", "run_back_right", "run_fwd",
            "run_fwd_left", "run_fwd_right", "run_left", "run_right"
        };

        foreach (var file in animFiles)
        {
            var anims = AnimationLoader.LoadAnimationsFromFile($"assets/animations/{file}.fbx");
            if (anims.Count > 0) animator.AddAnimation(anims[0], file);
        }
    }

    private string GetDirectionalAnimationSuffix(Vector3 horizontalVelocity, Vector3 cameraForward)
    {
        if (horizontalVelocity.LengthSquared < 0.01f) return "idle";

        Vector3 moveDir = horizontalVelocity.Normalized();
        Vector3 cameraRight = Vector3.Normalize(Vector3.Cross(cameraForward, Vector3.UnitY));

        float forwardDot = Vector3.Dot(moveDir, cameraForward);
        float rightDot = Vector3.Dot(moveDir, cameraRight);

        float angle = MathHelper.RadiansToDegrees((float)Math.Atan2(rightDot, forwardDot));

        if (angle > -22.5f && angle <= 22.5f) return "fwd";
        if (angle > 22.5f && angle <= 67.5f) return "fwd_right";
        if (angle > 67.5f && angle <= 112.5f) return "right";
        if (angle > 112.5f && angle <= 157.5f) return "back_right";
        if (angle > 157.5f || angle <= -157.5f) return "back";
        if (angle > -157.5f && angle <= -112.5f) return "back_left";
        if (angle > -112.5f && angle <= -67.5f) return "left";
        if (angle > -67.5f && angle <= -22.5f) return "fwd_left";

        return "fwd";
    }

    private void HandleAnimations(Vector3 cameraForward, float currentTargetSpeed)
    {
        if (animator == null) return;

        Vector3 horizontalVel = new Vector3(Velocity.X, 0, Velocity.Z);
        float speed = horizontalVel.Length;

        if (!isGrounded)
        {
            string airAnim = "jump";
            if (Velocity.Y < -4.0f) airAnim = "fall";
            else if (Velocity.Y >= -4.0f && Velocity.Y < 2.0f) airAnim = "float";

            PlayBaseAnimation(airAnim);
            StopLegAnimation();
        }
        else
        {
            string suffix = GetDirectionalAnimationSuffix(horizontalVel, cameraForward);
            string baseIdle = isCrouching ? "crouch_idle" : "idle";

            if (suffix == "idle")
            {
                StopLegAnimation();
                PlayBaseAnimation(baseIdle);
            }
            else
            {
                PlayBaseAnimation(baseIdle);
                string legAnim = isCrouching ? ("crouch_" + suffix) : ("run_" + suffix);

                if (currentLegAnimation != legAnim && animator.HasAnimation(legAnim))
                {
                    currentLegAnimation = legAnim;
                    animator.PlayAnimation(legAnim, "legs", BothLegBones, 1.0f);
                }

                float normalizedSpeed = Math.Clamp(speed / MaxRunSpeed, 0.45f, 1.0f);
                if (isCrouching) normalizedSpeed = Math.Clamp(speed / MaxCrouchSpeed, 0.6f, 1.0f);
                
                animator.SetLayerPlaybackSpeed("legs", normalizedSpeed);
            }
        }
    }

    private void PlayBaseAnimation(string stateName)
    {
        if (animator == null) return;
        if (currentBaseAnimation == stateName) return;

        currentBaseAnimation = stateName;
        animator.PlayAnimation(stateName, "base");
    }

    private void StopLegAnimation()
    {
        if (animator != null && currentLegAnimation != "idle")
        {
            currentLegAnimation = "idle";
            animator.StopAnimation("legs");
        }
    }

    private void ApplyFriction(float deltaTime)
    {
        Vector3 vec = Velocity;
        vec.Y = 0;
        float speed = vec.Length;
        if (speed < 0.1f)
        {
            Velocity.X = 0;
            Velocity.Z = 0;
            return;
        }

        float drop = 0;
        if (isGrounded)
        {
            float control = speed < StopSpeed ? StopSpeed : speed;
            drop = control * Friction * deltaTime;
        }

        float newSpeed = speed - drop;
        if (newSpeed < 0) newSpeed = 0;
        newSpeed /= speed;

        Velocity.X *= newSpeed;
        Velocity.Z *= newSpeed;
    }

    private void PM_Accelerate(Vector3 wishDir, float wishSpeed, float accel, float deltaTime)
    {
        float currentSpeed = Vector3.Dot(Velocity, wishDir);
        float addSpeed = wishSpeed - currentSpeed;
        if (addSpeed <= 0) return;

        float accelSpeed = accel * deltaTime * wishSpeed;
        if (accelSpeed > addSpeed) accelSpeed = addSpeed;

        Velocity += wishDir * accelSpeed;
    }

    public void Update(KeyboardState input, float cameraYaw, float deltaTime)
    {
        if (animator != null) animator.Update(deltaTime);

        if (input.IsKeyDown(Keys.LeftControl))
        {
            isCrouching = true;
            Hitbox.Height = CrouchHeight;
        }
        else if (isCrouching)
        {
            Capsule standCheck = new Capsule(
                Position + Vector3.UnitY * Hitbox.Radius,
                Position + Vector3.UnitY * (StandingHeight - Hitbox.Radius),
                Hitbox.Radius,
                StandingHeight
            );

            if (mapModel == null || !mapModel.IsCapsuleColliding(standCheck))
            {
                isCrouching = false;
                Hitbox.Height = StandingHeight;
            }
        }

        float targetSpeed = MaxRunSpeed;
        if (isCrouching) targetSpeed = MaxCrouchSpeed;
        else if (input.IsKeyDown(Keys.LeftShift)) targetSpeed = MaxWalkSpeed;

        Vector3 forward = new Vector3((float)Math.Cos(MathHelper.DegreesToRadians(cameraYaw)), 0, (float)Math.Sin(MathHelper.DegreesToRadians(cameraYaw))).Normalized();
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        Yaw = MathHelper.RadiansToDegrees((float)Math.Atan2(-forward.Z, forward.X));

        Vector3 wishDir = Vector3.Zero;
        if (input.IsKeyDown(Keys.W)) wishDir += forward;
        if (input.IsKeyDown(Keys.S)) wishDir -= forward;
        if (input.IsKeyDown(Keys.A)) wishDir -= right;
        if (input.IsKeyDown(Keys.D)) wishDir += right;
        if (wishDir != Vector3.Zero) wishDir.Normalize();

        if (isGrounded)
        {
            ApplyFriction(deltaTime);
            PM_Accelerate(wishDir, targetSpeed, GroundAccel, deltaTime);

            if (input.IsKeyDown(Keys.Space))
            {
                Velocity.Y = JumpVelocity;
                isGrounded = false;
            }
        }
        else
        {
            Velocity.Y += Gravity * deltaTime;
            Velocity.Y = Math.Max(Velocity.Y, -50f);
            PM_Accelerate(wishDir, Math.Min(targetSpeed, AirSpeedCap), AirAccel, deltaTime);
        }

        ProcessCollision(Velocity * deltaTime);

        HandleAnimations(forward, targetSpeed);

        CameraTarget = Vector3.Lerp(CameraTarget, Position, 15.0f * deltaTime);

        // Keep debug controls active for fine tuning
        if (input.IsKeyDown(Keys.I)) GunRotation.X += 50f * deltaTime;
        if (input.IsKeyDown(Keys.K)) GunRotation.X -= 50f * deltaTime;
        if (input.IsKeyDown(Keys.J)) GunRotation.Y += 50f * deltaTime;
        if (input.IsKeyDown(Keys.L)) GunRotation.Y -= 50f * deltaTime;
        if (input.IsKeyDown(Keys.U)) GunRotation.Z += 50f * deltaTime;
        if (input.IsKeyDown(Keys.O)) GunRotation.Z -= 50f * deltaTime;
        
        if (input.IsKeyDown(Keys.Up)) GunScale += 0.5f * deltaTime;
        if (input.IsKeyDown(Keys.Down)) GunScale -= 0.5f * deltaTime;
        if (GunScale < 0.01f) GunScale = 0.01f;

        if (input.IsKeyDown(Keys.F)) GunOffset.X -= 0.5f * deltaTime;
        if (input.IsKeyDown(Keys.H)) GunOffset.X += 0.5f * deltaTime;
        if (input.IsKeyDown(Keys.T)) GunOffset.Y += 0.5f * deltaTime;
        if (input.IsKeyDown(Keys.G)) GunOffset.Y -= 0.5f * deltaTime;
        if (input.IsKeyDown(Keys.Y)) GunOffset.Z += 0.5f * deltaTime;
        if (input.IsKeyDown(Keys.R)) GunOffset.Z -= 0.5f * deltaTime;

        if (input.IsKeyPressed(Keys.Enter)) 
        {
            Console.WriteLine($"Rotation: new Vector3({GunRotation.X:F1}f, {GunRotation.Y:F1}f, {GunRotation.Z:F1}f); Scale: {GunScale:F2}f; Offset: new Vector3({GunOffset.X:F3}f, {GunOffset.Y:F3}f, {GunOffset.Z:F3}f);");
        }
    }

    private void ProcessCollision(Vector3 finalMove)
    {
        bool wasGrounded = isGrounded;
        Vector3 originalPos = Position;
        
        Vector3 slidePos = CalculateSlideMove(Position, finalMove);
        
        bool hitHorizontally = Math.Abs(slidePos.X - (originalPos.X + finalMove.X)) > 0.001f || 
                            Math.Abs(slidePos.Z - (originalPos.Z + finalMove.Z)) > 0.001f;

        Vector3 newPos = slidePos;
        bool snappedDown = false; 

        if (wasGrounded && hitHorizontally && (finalMove.X != 0 || finalMove.Z != 0))
        {
            Vector3 stepUpPos = CalculateSlideMove(originalPos, Vector3.UnitY * StepHeight);
            Vector3 stepForwardPos = CalculateSlideMove(stepUpPos, new Vector3(finalMove.X, 0, finalMove.Z));
            Vector3 stepDownPos = CalculateSlideMove(stepForwardPos, -Vector3.UnitY * StepHeight);

            float slideDistSq = new Vector2(slidePos.X - originalPos.X, slidePos.Z - originalPos.Z).LengthSquared;
            float stepDistSq = new Vector2(stepDownPos.X - originalPos.X, stepDownPos.Z - originalPos.Z).LengthSquared;

            if (stepDistSq > slideDistSq)
            {
                newPos = stepDownPos;
            }
        }

        if (wasGrounded && Velocity.Y <= 0)
        {
            float downDistance = StepHeight + 0.1f;
            Vector3 snapDownPos = CalculateSlideMove(newPos, -Vector3.UnitY * downDistance);
            
            if (snapDownPos.Y > newPos.Y - downDistance && snapDownPos.Y < newPos.Y)
            {
                newPos = snapDownPos;
                snappedDown = true; 
            }
        }

        Position = newPos;
        Hitbox.UpdatePosition(Position);

        Capsule groundCheck = new Capsule(
            Position + Vector3.UnitY * (Hitbox.Radius - 0.25f),
            Position + Vector3.UnitY * (Hitbox.Radius + 0.05f),
            Hitbox.Radius, Hitbox.Height
        );

        bool onMapGround = mapModel != null && mapModel.IsCapsuleColliding(groundCheck);
        
        if (snappedDown || (onMapGround && Velocity.Y <= 0.1f))
        {
            Velocity.Y = 0f;
            isGrounded = true;
        }
        else
        {
            isGrounded = false;
        }
    }

    private Vector3 CalculateSlideMove(Vector3 start, Vector3 move)
    {
        Vector3 pos = start;
        
        if (move.Y != 0)
        {
            Vector3 targetY = pos + new Vector3(0, move.Y, 0);
            if (!IsCollidingAt(targetY)) pos.Y = targetY.Y;
            else if (move.Y > 0) Velocity.Y = 0; 
        }
        
        if (move.X != 0)
        {
            Vector3 targetX = pos + new Vector3(move.X, 0, 0);
            if (!IsCollidingAt(targetX)) pos.X = targetX.X;
        }
        
        if (move.Z != 0)
        {
            Vector3 targetZ = pos + new Vector3(0, 0, move.Z);
            if (!IsCollidingAt(targetZ)) pos.Z = targetZ.Z;
        }
        
        return pos;
    }

    private bool IsCollidingAt(Vector3 testPos)
    {
        Capsule testHitbox = new Capsule(
            testPos + Vector3.UnitY * Hitbox.Radius,
            testPos + Vector3.UnitY * (Hitbox.Height - Hitbox.Radius),
            Hitbox.Radius, Hitbox.Height
        );
        return mapModel != null && mapModel.IsCapsuleColliding(testHitbox);
    }

    public void Draw(Shader shader)
    {
        Matrix4 modelMatrix = Matrix4.CreateScale(Scale) *
                              Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw + 90.0f)) *
                              Matrix4.CreateTranslation(Position);
        
        shader.SetMatrix4("model", modelMatrix);
        playerModel.Draw(shader, animator?.BoneTransforms);

        if (CurrentWeapon != null && animator != null)
            CurrentWeapon.Draw(shader, modelMatrix, animator, GunRotation, GunScale, GunOffset);
    }
}