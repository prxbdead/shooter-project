using System;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

public class Weapon
{
    public Model GunModel { get; private set; }
    public string RightHandBone { get; set; }
    public string TriggerJoint { get; set; }
    public float Damage { get; private set; }
    public float FireRate { get; private set; } = 0.1f;

    private Matrix4 triggerInverseTransform = Matrix4.Identity;

    public Weapon(string modelPath, string rightHandBone, string triggerJoint)
    {
        GunModel = new Model(modelPath);
        RightHandBone = rightHandBone;
        TriggerJoint = triggerJoint;

        if (modelPath.Contains("ak47") || modelPath.Contains("ak-47"))
        {
            Damage = 34.0f; 
            FireRate = 0.1f;
        }
        else
        {
            Damage = 22.0f; 
            FireRate = 0.09f;
        }

        if (GunModel.TryGetNodeTransform(TriggerJoint, out Matrix4 triggerTransform))
        {
            Vector3 triggerPos = triggerTransform.ExtractTranslation();
            triggerInverseTransform = Matrix4.CreateTranslation(-triggerPos);
        }
    }

    public void Draw(Shader shader, Matrix4 playerModelMatrix, Animator animator, Vector3 customRotation, float customScale, Vector3 customOffset)
    {
        if (animator.TryGetBoneTransform(RightHandBone, out Matrix4 handTransform))
        {
            Matrix4 scaleMat = Matrix4.CreateScale(customScale);
            Matrix4 rotX = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(customRotation.X));
            Matrix4 rotY = Matrix4.CreateRotationY(MathHelper.DegreesToRadians(customRotation.Y));
            Matrix4 rotZ = Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(customRotation.Z));
            Matrix4 offsetMat = Matrix4.CreateTranslation(customOffset);
            
            Matrix4 gunMatrix = triggerInverseTransform * scaleMat * (rotX * rotY * rotZ) * offsetMat * handTransform * playerModelMatrix;
            
            shader.SetMatrix4("model", gunMatrix);
            shader.SetInt("hasSkinning", 0);
            
            GunModel.Draw(shader);
        }
    }
}