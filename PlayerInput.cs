using OpenTK.Mathematics;

public struct PlayerInput
{
    public Vector3 WishDir;
    public bool JumpPressed;
    public bool CrouchPressed;
    public bool WalkPressed;
    public float DesiredYaw;
    public Vector3 LookDir;
    public bool ShootPressed;
}