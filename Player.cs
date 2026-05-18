using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Mathematics;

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
    public bool IsCrouching => isCrouching;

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

    public Vector3 GunRotation = new Vector3(-42.1f, 308.9f, -14.7f); 
    public Vector3 GunCrouchRotation = new Vector3(-68.2f, 307.5f, -25.7f); 
    public float GunScale = 1.10f;
    public Vector3 GunOffset = new Vector3(0.031f, 0.134f, -0.020f); 

    public int Team { get; set; } 
    public float Health { get; set; } = 100.0f;
    public bool IsDead => Health <= 0.0f;
    private float shootCooldown = 0.0f;
    private bool deathAnimationTriggered = false;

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
    }

    public void TakeDamage(float damage)
    {
        if (IsDead) return;
        Health = Math.Max(0.0f, Health - damage);
    }

    public bool CanShoot()
    {
        if (IsDead || CurrentWeapon == null || shootCooldown > 0.0f) return false;
        return true;
    }

    public void ResetShootCooldown()
    {
        if (CurrentWeapon != null) shootCooldown = CurrentWeapon.FireRate;
    }

    public bool IntersectsRay(Vector3 rayOrigin, Vector3 rayDir, out float distance)
    {
        distance = 0f;
        if (IsDead) return false;

        Vector3 capsuleStart = Position;
        Vector3 capsuleEnd = Position + Vector3.UnitY * (isCrouching ? CrouchHeight : StandingHeight);
        float radius = PlayerRadius;

        Vector3 u = rayDir;
        Vector3 v = capsuleEnd - capsuleStart;
        Vector3 w = rayOrigin - capsuleStart;

        float a = Vector3.Dot(u, u);
        float b = Vector3.Dot(u, v);
        float c = Vector3.Dot(v, v);
        float d = Vector3.Dot(u, w);
        float e = Vector3.Dot(v, w);
        float D = a * c - b * b;
        float sc, sN, sD = D;
        float tc, tN, tD = D;

        if (D < 0.000001f)
        {
            sN = 0.0f;
            sD = 1.0f;
            tN = e;
            tD = c;
        }
        else
        {
            sN = (b * e - c * d);
            tN = (a * e - b * d);
            if (sN < 0.0f)
            {
                sN = 0.0f;
                tN = e;
                tD = c;
            }
        }

        if (tN < 0.0f)
        {
            tN = 0.0f;
            if (-d < 0.0f) sN = 0.0f;
            else if (-d > a) sN = sD;
            else
            {
                sN = -d;
                sD = a;
            }
        }
        else if (tN > tD)
        {
            tN = tD;
            if ((-d + b) < 0.0f) sN = 0.0f;
            else if ((-d + b) > a) sN = sD;
            else
            {
                sN = (-d + b);
                sD = a;
            }
        }

        sc = (Math.Abs(sN) < 0.000001f ? 0.0f : sN / sD);
        tc = (Math.Abs(tN) < 0.000001f ? 0.0f : tN / tD);

        Vector3 dP = w + (sc * u) - (tc * v);
        if (dP.LengthSquared <= radius * radius && sc > 0.0f)
        {
            distance = sc;
            return true;
        }

        return false;
    }

    public void EquipWeapon(string weaponPath, string rightHandBone, string triggerJoint, Vector3 rotation, Vector3 crouchRotation, float scale, Vector3 offset)
    {
        string resolvedPath = weaponPath;
        
        if (!File.Exists(resolvedPath))
        {
            if (resolvedPath.Contains("ak47.glb")) 
                resolvedPath = resolvedPath.Replace("ak47.glb", "ak-47.glb");
            else if (resolvedPath.Contains("ak-47.glb"))
                resolvedPath = resolvedPath.Replace("ak-47.glb", "ak47.glb");
        }

        if (File.Exists(resolvedPath))
        {
            CurrentWeapon = new Weapon(resolvedPath, rightHandBone, triggerJoint);
            GunRotation = rotation;
            GunCrouchRotation = crouchRotation; 
            GunScale = scale;
            GunOffset = offset;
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
            "run_fwd_left", "run_fwd_right", "run_left", "run_right",
            "death", "crouch_death"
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

    public void Update(PlayerInput input, float deltaTime, List<(Vector3 v0, Vector3 v1, Vector3 v2)> collisionTriangles)
    {
        if (IsDead)
        {
            Velocity = Vector3.Zero;
            Hitbox = new Capsule(Vector3.Zero, Vector3.Zero, 0f, 0f);

            if (animator != null)
            {
                animator.Update(deltaTime);
                if (!deathAnimationTriggered)
                {
                    deathAnimationTriggered = true;
                    string deathAnim = isCrouching ? "crouch_death" : "death";
                    if (animator.HasAnimation(deathAnim))
                        animator.PlayAnimation(deathAnim, "base");
                    else
                        animator.PlayAnimation("fall", "base");
                    StopLegAnimation();
                }
            }

            Matrix4 deadModelMatrix = Matrix4.CreateScale(Scale) *
                                      Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw + 90.0f)) *
                                      Matrix4.CreateTranslation(Position);

            if (animator != null && animator.TryGetBoneTransform("mixamorig:Head", out Matrix4 headTransform))
            {
                Vector3 headModelPos = headTransform.ExtractTranslation();
                CameraTarget = Vector3.TransformPosition(headModelPos, deadModelMatrix);
            }
            else
            {
                CameraTarget = Position;
            }
            return;
        }

        if (shootCooldown > 0.0f) shootCooldown -= deltaTime;

        if (animator != null) animator.Update(deltaTime);

        if (input.CrouchPressed)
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

            if (mapModel == null || !IsCapsuleCollidingWithMap(standCheck, collisionTriangles))
            {
                isCrouching = false;
                Hitbox.Height = StandingHeight;
            }
        }

        float targetSpeed = MaxRunSpeed;
        if (isCrouching) targetSpeed = MaxCrouchSpeed;
        else if (input.WalkPressed) targetSpeed = MaxWalkSpeed;

        Yaw = input.DesiredYaw;
        Vector3 wishDir = input.WishDir;

        if (isGrounded)
        {
            ApplyFriction(deltaTime);
            PM_Accelerate(wishDir, targetSpeed, GroundAccel, deltaTime);

            if (input.JumpPressed)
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

        bool isMovingOrAirborne = !isGrounded || Velocity.LengthSquared > 0.0001f || wishDir != Vector3.Zero;
        if (isMovingOrAirborne)
        {
            ProcessCollision(Velocity * deltaTime, collisionTriangles);
        }
        else
        {
            Velocity.X = 0f;
            Velocity.Z = 0f;
            Hitbox.UpdatePosition(Position);
        }

        HandleAnimations(input.LookDir, MaxRunSpeed);

        Matrix4 modelMatrix = Matrix4.CreateScale(Scale) *
                              Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw + 90.0f)) *
                              Matrix4.CreateTranslation(Position);

        if (animator != null && animator.TryGetBoneTransform("mixamorig:Head", out Matrix4 transform))
        {
            Vector3 headModelPos = transform.ExtractTranslation();
            CameraTarget = Vector3.TransformPosition(headModelPos, modelMatrix);
        }
        else
        {
            CameraTarget = Position + Vector3.UnitY * 1.5f;
        }
    }

    private void ProcessCollision(Vector3 finalMove, List<(Vector3 v0, Vector3 v1, Vector3 v2)> collisionTriangles)
    {
        bool wasGrounded = isGrounded;
        Vector3 originalPos = Position;
        
        Vector3 slidePos = CalculateSlideMove(Position, finalMove, collisionTriangles);
        
        bool hitHorizontally = Math.Abs(slidePos.X - (originalPos.X + finalMove.X)) > 0.001f || 
                            Math.Abs(slidePos.Z - (originalPos.Z + finalMove.Z)) > 0.001f;

        Vector3 newPos = slidePos;
        bool snappedDown = false; 

        if (wasGrounded && hitHorizontally && (finalMove.X != 0 || finalMove.Z != 0))
        {
            Vector3 stepUpPos = CalculateSlideMove(originalPos, Vector3.UnitY * StepHeight, collisionTriangles);
            Vector3 stepForwardPos = CalculateSlideMove(stepUpPos, new Vector3(finalMove.X, 0, finalMove.Z), collisionTriangles);
            Vector3 stepDownPos = CalculateSlideMove(stepForwardPos, -Vector3.UnitY * StepHeight, collisionTriangles);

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
            Vector3 snapDownPos = CalculateSlideMove(newPos, -Vector3.UnitY * downDistance, collisionTriangles);
            
            if (snapDownPos.Y > newPos.Y - downDistance && snapDownPos.Y < newPos.Y)
            {
                newPos = snapDownPos;
                snappedDown = true; 
            }
        }

        Position = newPos;

        if (Position.Y > Game.MaxMapHeight)
        {
            Position = new Vector3(Position.X, Game.MaxMapHeight, Position.Z);
            if (Velocity.Y > 0) Velocity.Y = 0f;
        }

        Hitbox.UpdatePosition(Position);

        Capsule groundCheck = new Capsule(
            Position + Vector3.UnitY * (Hitbox.Radius - 0.25f),
            Position + Vector3.UnitY * (Hitbox.Radius + 0.05f),
            Hitbox.Radius, Hitbox.Height
        );

        bool onMapGround = IsCapsuleCollidingWithMap(groundCheck, collisionTriangles);
        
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

    private Vector3 CalculateSlideMove(Vector3 start, Vector3 move, List<(Vector3 v0, Vector3 v1, Vector3 v2)> collisionTriangles)
    {
        Vector3 pos = start;
        
        if (move.Y != 0)
        {
            Vector3 targetY = pos + new Vector3(0, move.Y, 0);
            if (!IsCollidingAt(targetY, collisionTriangles))
            {
                pos.Y = targetY.Y;
            }
            else
            {
                if (move.Y > 0)
                {
                    float low = pos.Y;
                    float high = targetY.Y;
                    for (int i = 0; i < 6; i++)
                    {
                        float mid = (low + high) * 0.5f;
                        if (IsCollidingAt(new Vector3(pos.X, mid, pos.Z), collisionTriangles))
                            high = mid;
                        else
                            low = mid;
                    }
                    pos.Y = low;
                    Velocity.Y = 0;
                }
                else
                {
                    float low = targetY.Y;
                    float high = pos.Y;
                    for (int i = 0; i < 6; i++)
                    {
                        float mid = (low + high) * 0.5f;
                        if (IsCollidingAt(new Vector3(pos.X, mid, pos.Z), collisionTriangles))
                            low = mid;
                        else
                            high = mid;
                    }
                    pos.Y = high;
                }
            }
        }
        
        if (move.X != 0)
        {
            Vector3 targetX = pos + new Vector3(move.X, 0, 0);
            if (!IsCollidingAt(targetX, collisionTriangles)) pos.X = targetX.X;
        }
        
        if (move.Z != 0)
        {
            Vector3 targetZ = pos + new Vector3(0, 0, move.Z);
            if (!IsCollidingAt(targetZ, collisionTriangles)) pos.Z = targetZ.Z;
        }
        
        return pos;
    }

    private bool IsCollidingAt(Vector3 testPos, List<(Vector3 v0, Vector3 v1, Vector3 v2)> collisionTriangles)
    {
        Capsule testHitbox = new Capsule(
            testPos + Vector3.UnitY * Hitbox.Radius,
            testPos + Vector3.UnitY * (Hitbox.Height - Hitbox.Radius),
            Hitbox.Radius, Hitbox.Height
        );
        return IsCapsuleCollidingWithMap(testHitbox, collisionTriangles);
    }

    private bool IsCapsuleCollidingWithMap(Capsule capsule, List<(Vector3 v0, Vector3 v1, Vector3 v2)> triangles)
    {
        float capMinX = Math.Min(capsule.Start.X, capsule.End.X) - capsule.Radius;
        float capMaxX = Math.Max(capsule.Start.X, capsule.End.X) + capsule.Radius;
        float capMinY = Math.Min(capsule.Start.Y, capsule.End.Y) - capsule.Radius;
        float capMaxY = Math.Max(capsule.Start.Y, capsule.End.Y) + capsule.Radius;
        float capMinZ = Math.Min(capsule.Start.Z, capsule.End.Z) - capsule.Radius;
        float capMaxZ = Math.Max(capsule.Start.Z, capsule.End.Z) + capsule.Radius;

        for (int i = 0; i < triangles.Count; i++)
        {
            var tri = triangles[i];
            
            if (capMinX > Math.Max(tri.v0.X, Math.Max(tri.v1.X, tri.v2.X)) || capMaxX < Math.Min(tri.v0.X, Math.Min(tri.v1.X, tri.v2.X))) continue;
            if (capMinY > Math.Max(tri.v0.Y, Math.Max(tri.v1.Y, tri.v2.Y)) || capMaxY < Math.Min(tri.v0.Y, Math.Min(tri.v1.Y, tri.v2.Y))) continue;
            if (capMinZ > Math.Max(tri.v0.Z, Math.Max(tri.v1.Z, tri.v2.Z)) || capMaxZ < Math.Min(tri.v0.Z, Math.Min(tri.v1.Z, tri.v2.Z))) continue;

            if (capsule.CheckCollision(tri.v0, tri.v1, tri.v2))
                return true;
        }
        return false;
    }

    public void DrawFPSViewModel(Shader shader, float cameraPitch)
    {
        if (CurrentWeapon == null || IsDead) return;

        float radYaw = MathHelper.DegreesToRadians(Yaw + 90.0f);
        Vector3 playerForward = new Vector3(-MathF.Sin(radYaw), 0, -MathF.Cos(radYaw)).Normalized();
        Vector3 renderOffset = playerForward * -0.25f;

        Matrix4 playerModelMatrix = Matrix4.CreateScale(Scale) *
                                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw + 90.0f)) *
                                    Matrix4.CreateTranslation(Position + renderOffset);

        Vector3 headPos = CameraTarget;
        playerModelMatrix = playerModelMatrix * Matrix4.CreateTranslation(-headPos)
                                              * Matrix4.CreateRotationX(MathHelper.DegreesToRadians(cameraPitch))
                                              * Matrix4.CreateTranslation(headPos);

        shader.SetInt("useBoneAlpha", 1);

        if (animator != null)
        {
            foreach (var kvp in playerModel.BoneBindings)
            {
                string name = kvp.Key.ToLower();
                bool shouldRender = name.Contains("forearm") || 
                                 name.Contains("hand") ||  
                                 name.Contains("finger") || 
                                 name.Contains("thumb") || 
                                 name.Contains("index") || 
                                 name.Contains("middle") || 
                                 name.Contains("ring") || 
                                 name.Contains("pinky") ||
                                 name.Contains("leg") ||
                                 name.Contains("foot") ||
                                 name.Contains("toe");


                float alpha = shouldRender ? 1.0f : 0.0f;
                shader.SetFloat($"boneAlpha[{kvp.Value.Id}]", alpha);
            }
        }

        shader.SetMatrix4("model", playerModelMatrix);
        playerModel.Draw(shader, animator?.BoneTransforms);

        shader.SetInt("useBoneAlpha", 0);

        if (animator != null)
        {
            CurrentWeapon.Draw(shader, playerModelMatrix, animator, isCrouching ? GunCrouchRotation : GunRotation, GunScale, GunOffset);
        }
    }

    public void Draw(Shader shader)
    {
        Matrix4 modelMatrix = Matrix4.CreateScale(Scale) *
                              Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw + 90.0f)) *
                              Matrix4.CreateTranslation(Position);
        
        shader.SetMatrix4("model", modelMatrix);
        playerModel.Draw(shader, animator?.BoneTransforms);

        if (CurrentWeapon != null && animator != null)
        {
            CurrentWeapon.Draw(shader, modelMatrix, animator, isCrouching ? GunCrouchRotation : GunRotation, GunScale, GunOffset);
        }
    }
}