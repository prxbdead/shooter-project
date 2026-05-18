using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

public class Chicken
{
    public Vector3 Position { get; set; }
    public Vector3 Velocity;
    public float Yaw { get; set; }
    public float Scale { get; set; } = 1f;

    public Capsule Hitbox { get; private set; }

    private Model model;
    private Model mapModel;
    private Animator? animator;

    public const float ChickenRadius = 0.25f;
    public const float ChickenHeight = 0.4f;
    private const float StepHeight = 0.15f;

    private float changeDirTimer = 0f;
    private Random random = new Random();
    private const float Gravity = -13.33f;

    private string currentAnimation = string.Empty;
    private string currentMovementState = "idle"; 
    private bool isGrounded = false;
    private bool isScared = false;

    private float transientTimer = 0f;
    private string queuedAnimation = string.Empty;

    public Chicken(string modelPath, Vector3 startPosition, Model mapCollisionModel)
    {
        Position = startPosition;
        model = new Model(modelPath);
        mapModel = mapCollisionModel;
        
        Hitbox = new Capsule(Position, Position + Vector3.UnitY * ChickenHeight, ChickenRadius, ChickenHeight);

        if (model.BoneCount > 0 && model.RootNode != null)
        {
            animator = new Animator(model.RootNode, model.GlobalInverseTransform, model.BoneBindings);
            LoadAllAnimations(modelPath);
            PlayAnimation("idle01");
        }
    }

    private void LoadAllAnimations(string modelPath)
    {
        if (animator == null) return;

        var anims = AnimationLoader.LoadAnimationsFromFile($"assets/animations/chicken.fbx");
        
        string[] targetNames = {
            "bounce", "bunnyhop", "chicken_scared01", "chicken_scared02",
            "chicken_squat_cycle01", "chicken_squat_cycle02", "chicken_squat_start",
            "chicken_start_walk02", "flap_falling", "flap", "idle01",
            "peck_idle2", "run01", "run01flap", "walk01"
        };

        foreach (var anim in anims)
        {
            animator.AddAnimation(anim, anim.Name);
            
            foreach (var target in targetNames)
            {
                if (anim.Name.Contains(target, StringComparison.OrdinalIgnoreCase))
                {
                    animator.AddAnimation(anim, target);
                }
            }
        }
    }

    public void Update(List<Player> allPlayers, List<(Vector3 v0, Vector3 v1, Vector3 v2)> collisionTriangles, float deltaTime)
    {
        if (animator != null) animator.Update(deltaTime);

        if (transientTimer > 0f)
        {
            transientTimer -= deltaTime;
            if (transientTimer <= 0f && !string.IsNullOrEmpty(queuedAnimation))
            {
                PlayAnimation(queuedAnimation);
                queuedAnimation = string.Empty;
            }
        }

        if (!isGrounded)
        {
            Velocity.Y += Gravity * deltaTime;
            Velocity.Y = Math.Max(Velocity.Y, -50f);
        }

        changeDirTimer -= deltaTime;
        if (changeDirTimer <= 0f)
        {
            changeDirTimer = (float)random.NextDouble() * 4.0f + 2.0f;
            if (random.NextDouble() < 0.6)
            {
                float angle = (float)random.NextDouble() * MathF.PI * 2.0f;
                float speed = isScared ? 2.5f : 0.8f;
                Velocity.X = MathF.Cos(angle) * speed;
                Velocity.Z = MathF.Sin(angle) * speed;
                Yaw = MathHelper.RadiansToDegrees(-angle);
                isScared = false;
            }
            else
            {
                Velocity.X = 0f;
                Velocity.Z = 0f;
                isScared = false;
            }
        }

        foreach (var player in allPlayers)
        {
            if (player.IsCrouching || player.Velocity.Length <= 2.2f)
                continue;

            Vector3 toChicken = Position - player.Position;
            toChicken.Y = 0f;
            float dist = toChicken.Length;
            if (dist < 2.5f && dist > 0.001f)
            {
                toChicken.Normalize();
                Velocity.X = toChicken.X * 2.5f;
                Velocity.Z = toChicken.Z * 2.5f;
                Yaw = MathHelper.RadiansToDegrees((float)Math.Atan2(-Velocity.Z, Velocity.X));
                changeDirTimer = 2.0f;
                isScared = true;
            }
        }

        Vector3 horizontalVel = new Vector3(Velocity.X, 0, Velocity.Z);
        bool isMoving = horizontalVel.LengthSquared > 0.001f;

        if (isMoving || !isGrounded)
        {
            ProcessCollision(Velocity * deltaTime, collisionTriangles);
        }
        else
        {
            Velocity.X = 0f;
            Velocity.Z = 0f;
            Hitbox.UpdatePosition(Position);
        }

        string nextState = "idle";
        if (!isGrounded)
        {
            nextState = Velocity.Y < -3.0f ? "air_fall" : "air_flap";
        }
        else if (horizontalVel.Length > 1.5f)
        {
            nextState = "run";
        }
        else if (horizontalVel.Length > 0.1f)
        {
            nextState = "walk";
        }

        if (nextState != currentMovementState && transientTimer <= 0f)
        {
            currentMovementState = nextState;
            EvaluateStateTransitions();
        }

        if (transientTimer <= 0f)
        {
            HandleLoopingAnimations();
        }
    }

    private void EvaluateStateTransitions()
    {
        if (currentMovementState == "walk")
        {
            if (random.NextDouble() < 0.4f)
            {
                PlayAnimation("chicken_start_walk02");
                transientTimer = 30f / 60f;
                queuedAnimation = "walk01";
            }
        }
        else if (currentMovementState == "idle" && !isScared)
        {
            double roll = random.NextDouble();
            if (roll < 0.15f)
            {
                PlayAnimation("chicken_squat_start");
                transientTimer = 38f / 60f;
                queuedAnimation = random.NextDouble() < 0.5f ? "chicken_squat_cycle01" : "chicken_squat_cycle02";
            }
            else if (roll < 0.30f)
            {
                PlayAnimation("bounce");
                transientTimer = 43f / 60f;
                queuedAnimation = "idle01";
            }
        }
        else if (currentMovementState == "run" && isScared)
        {
            if (random.NextDouble() < 0.5f)
            {
                PlayAnimation("bunnyhop");
                transientTimer = 33f / 60f;
                queuedAnimation = random.NextDouble() < 0.5f ? "run01flap" : "run01";
            }
        }
    }

    private void HandleLoopingAnimations()
    {
        if (currentMovementState == "air_fall")
        {
            PlayAnimation("flap_falling");
        }
        else if (currentMovementState == "air_flap")
        {
            PlayAnimation("flap");
        }
        else if (currentMovementState == "run")
        {
            if (currentAnimation != "run01flap" && currentAnimation != "run01" && currentAnimation != "bunnyhop")
            {
                PlayAnimation(isScared ? "run01flap" : "run01");
            }
        }
        else if (currentMovementState == "walk")
        {
            if (currentAnimation != "walk01" && currentAnimation != "chicken_start_walk02")
            {
                PlayAnimation("walk01");
            }
        }
        else
        {
            if (isScared)
            {
                if (currentAnimation != "chicken_scared01" && currentAnimation != "chicken_scared02")
                {
                    PlayAnimation(random.NextDouble() < 0.5 ? "chicken_scared01" : "chicken_scared02");
                }
            }
            else
            {
                if (currentAnimation != "idle01" && currentAnimation != "peck_idle2" &&
                    currentAnimation != "chicken_squat_cycle01" && currentAnimation != "chicken_squat_cycle02")
                {
                    PlayAnimation(random.NextDouble() < 0.6 ? "idle01" : "peck_idle2");
                }
            }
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
            float downDistance = StepHeight + 0.05f;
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
            Position + Vector3.UnitY * (Hitbox.Radius - 0.15f),
            Position + Vector3.UnitY * (Hitbox.Radius + 0.03f),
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

    private void PlayAnimation(string stateName)
    {
        if (animator == null || currentAnimation == stateName) return;
        if (!animator.HasAnimation(stateName)) return;
        currentAnimation = stateName;
        animator.PlayAnimation(stateName, "base");
    }

    public void Draw(Shader shader)
    {
        Matrix4 modelMatrix = Matrix4.CreateScale(Scale) *
                              Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw + 90.0f)) *
                              Matrix4.CreateTranslation(Position);

        shader.SetMatrix4("model", modelMatrix);
        shader.SetInt("hasSkinning", animator != null ? 1 : 0);
        model.Draw(shader, animator?.BoneTransforms);
    }
}