using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using OpenTK.Mathematics;
using Assimp;
using QuatKey = Assimp.QuaternionKey;

public class AnimationLayer
{
    public string Name { get; set; } = string.Empty;
    public string ClipKey { get; set; } = string.Empty;
    public Animation Animation { get; set; } = null!;
    public float CurrentTime { get; set; } = 0f;
    public float PlaybackSpeed { get; set; } = 1.0f;
    public bool IsPlaying { get; set; } = true;
    public float Weight { get; set; } = 1.0f;
    public HashSet<string> AffectedBones { get; set; } = new HashSet<string>();
}

public class BoneChannels
{
    public NodeAnimationChannel? PositionChannel { get; set; }
    public NodeAnimationChannel? RotationChannel { get; set; }
    public NodeAnimationChannel? ScalingChannel { get; set; }
}

public class Animator
{
    private List<Animation> animations = new List<Animation>();
    private Dictionary<string, int> animationIndex = new Dictionary<string, int>();
    private List<AnimationLayer> animationLayers = new List<AnimationLayer>();
    private readonly Dictionary<string, BoneBinding> boneBindings;
    private readonly HashSet<string> skeletonBoneNames;
    private readonly Node rootNode;
    private readonly Matrix4 globalInverseTransform;

    public List<Matrix4> BoneTransforms { get; private set; } = new List<Matrix4>();

    public Animator(Node rootNode, Matrix4x4 globalInverseTransform, Dictionary<string, BoneBinding> boneBindings)
    {
        this.rootNode = rootNode;
        this.globalInverseTransform = ToOpenTk(globalInverseTransform);
        this.boneBindings = boneBindings;
        this.skeletonBoneNames = new HashSet<string>(boneBindings.Keys);

        for (int i = 0; i < boneBindings.Count; i++)
        {
            BoneTransforms.Add(Matrix4.Identity);
        }
    }

    public void AddAnimation(Animation animation, string name)
    {
        animationIndex[name] = animations.Count;
        animations.Add(animation);
    }

    public bool HasAnimation(string name) => animationIndex.ContainsKey(name);

    public void PlayAnimation(string name, string layerName = "base", HashSet<string>? affectedBones = null, float weight = 1.0f)
    {
        if (!animationIndex.TryGetValue(name, out int index))
            return;

        var existingLayer = animationLayers.FirstOrDefault(l => l.Name == layerName);
        if (existingLayer != null)
            animationLayers.Remove(existingLayer);

        var layer = new AnimationLayer
        {
            Name = layerName,
            ClipKey = name,
            Animation = animations[index],
            CurrentTime = 0f,
            IsPlaying = true,
            Weight = weight,
            AffectedBones = affectedBones ?? new HashSet<string>()
        };

        animationLayers.Add(layer);
    }

    public void StopAnimation(string layerName)
    {
        var layer = animationLayers.FirstOrDefault(l => l.Name == layerName);
        if (layer != null)
            animationLayers.Remove(layer);
    }

    public void StopAll()
    {
        animationLayers.Clear();
    }

    public void SetLayerPlaybackSpeed(string layerName, float speed)
    {
        var layer = animationLayers.FirstOrDefault(l => l.Name == layerName);
        if (layer != null)
        {
            layer.PlaybackSpeed = Math.Max(0.05f, speed);
        }
    }

    public void Update(float deltaTime)
    {
        for (int i = 0; i < BoneTransforms.Count; i++)
        {
            BoneTransforms[i] = Matrix4.Identity;
        }

        var activeLayers = animationLayers.Where(l => l.IsPlaying).ToList();
        if (activeLayers.Count == 0)
            return;

        var layerChannelMaps = new List<Dictionary<string, BoneChannels>>();
        foreach (var layer in activeLayers)
        {
            double ticksPerSecond = layer.Animation.TicksPerSecond > 0 ? layer.Animation.TicksPerSecond : 25.0;
            layer.CurrentTime += deltaTime * layer.PlaybackSpeed;

            float duration = (float)(layer.Animation.DurationInTicks / ticksPerSecond);
            if (duration > 0f && layer.CurrentTime > duration)
            {
                layer.CurrentTime %= duration;
            }

            layerChannelMaps.Add(BuildChannelMap(layer.Animation));
        }

        TraverseHierarchy(rootNode, Matrix4.Identity, activeLayers, layerChannelMaps);
    }

    private Dictionary<string, BoneChannels> BuildChannelMap(Animation animation)
    {
        var channelMap = new Dictionary<string, BoneChannels>();
        foreach (var channel in animation.NodeAnimationChannels)
        {
            string? targetBone = null;
            if (skeletonBoneNames.Contains(channel.NodeName))
            {
                targetBone = channel.NodeName;
            }
            else
            {
                targetBone = BoneMapper.GetTargetBone(channel.NodeName);
                if (string.IsNullOrEmpty(targetBone) || !skeletonBoneNames.Contains(targetBone))
                {
                    if (BoneMapper.TryFuzzyMapBone(channel.NodeName, skeletonBoneNames, out string fuzzyBone))
                    {
                        targetBone = fuzzyBone;
                    }
                }
            }

            if (!string.IsNullOrEmpty(targetBone))
            {
                if (!channelMap.TryGetValue(targetBone, out var bc))
                {
                    bc = new BoneChannels();
                    channelMap[targetBone] = bc;
                }

                if (channel.NodeName.Contains("_Translation") || (channel.PositionKeys.Count > 0 && channel.RotationKeys.Count == 0))
                {
                    bc.PositionChannel = channel;
                }
                else if (channel.NodeName.Contains("_Rotation") || (channel.RotationKeys.Count > 0 && channel.PositionKeys.Count == 0))
                {
                    bc.RotationChannel = channel;
                }
                else
                {
                    if (channel.PositionKeys.Count > 0 && bc.PositionChannel == null) bc.PositionChannel = channel;
                    if (channel.RotationKeys.Count > 0 && bc.RotationChannel == null) bc.RotationChannel = channel;
                    if (channel.ScalingKeys.Count > 0 && bc.ScalingChannel == null) bc.ScalingChannel = channel;
                }
            }
        }
        return channelMap;
    }

    private void TraverseHierarchy(
        Node node, 
        Matrix4 parentTransform, 
        List<AnimationLayer> layers, 
        List<Dictionary<string, BoneChannels>> layerChannelMaps)
    {
        Matrix4 localTransform = ToOpenTk(node.Transform);

        AnimationLayer? targetLayer = null;
        BoneChannels? targetBoneChannels = null;

        for (int i = layers.Count - 1; i >= 0; i--)
        {
            var layer = layers[i];
            bool layerAffectsBone = layer.AffectedBones.Count == 0 || layer.AffectedBones.Contains(node.Name);
            
            if (layerAffectsBone)
            {
                var channelMap = layerChannelMaps[i];
                if (channelMap.TryGetValue(node.Name, out var bc))
                {
                    targetLayer = layer;
                    targetBoneChannels = bc;
                    break; 
                }
            }
        }

        if (targetLayer != null && targetBoneChannels != null)
        {
            double ticksPerSecond = targetLayer.Animation.TicksPerSecond > 0 ? targetLayer.Animation.TicksPerSecond : 25.0;
            localTransform = ComposeNodeTransform(
                node,
                targetBoneChannels,
                targetLayer.CurrentTime,
                (float)ticksPerSecond,
                useRotationDelta: true);
        }
        // If no animation channel found, localTransform stays as bind pose (correct for idle/static bones)

        Matrix4 globalTransform = localTransform * parentTransform;

        if (boneBindings.TryGetValue(node.Name, out BoneBinding? binding))
        {
            Matrix4 finalTransform = ToOpenTk(binding.OffsetMatrix) * globalTransform;

            if (binding.Id >= 0 && binding.Id < BoneTransforms.Count)
            {
                BoneTransforms[binding.Id] = finalTransform;
            }
        }

        foreach (var child in node.Children)
        {
            TraverseHierarchy(child, globalTransform, layers, layerChannelMaps);
        }
    }


    private Matrix4 ComposeNodeTransform(
        Node node,
        BoneChannels bc,
        float currentTime,
        float ticksPerSecond,
        bool useRotationDelta)
    {
        node.Transform.Decompose(out Vector3D baseScale, out Assimp.Quaternion baseRot, out Vector3D basePos);

        Vector3D pos = basePos;
        if (bc.PositionChannel != null && bc.PositionChannel.PositionKeys.Count > 0)
        {
            Vector3D animatedPos = GetInterpolatedVector(bc.PositionChannel.PositionKeys, currentTime, ticksPerSecond);
            Vector3D firstKeyPos = bc.PositionChannel.PositionKeys[0].Value;
            pos = basePos + (animatedPos - firstKeyPos);
        }

        OpenTK.Mathematics.Quaternion baseRotation = new OpenTK.Mathematics.Quaternion(baseRot.X, baseRot.Y, baseRot.Z, baseRot.W);
        OpenTK.Mathematics.Quaternion rot = baseRotation;

        if (bc.RotationChannel != null && bc.RotationChannel.RotationKeys.Count > 0)
        {
            OpenTK.Mathematics.Quaternion animatedRotation = GetInterpolatedQuaternion(bc.RotationChannel.RotationKeys, currentTime, ticksPerSecond);
            if (useRotationDelta)
            {
                OpenTK.Mathematics.Quaternion firstKeyRotation = new OpenTK.Mathematics.Quaternion(
                    bc.RotationChannel.RotationKeys[0].Value.X,
                    bc.RotationChannel.RotationKeys[0].Value.Y,
                    bc.RotationChannel.RotationKeys[0].Value.Z,
                    bc.RotationChannel.RotationKeys[0].Value.W);
                
                OpenTK.Mathematics.Quaternion deltaRotation = OpenTK.Mathematics.Quaternion.Invert(firstKeyRotation) * animatedRotation;
                rot = baseRotation * deltaRotation;
            }
            else
            {
                rot = animatedRotation;
            }
        }

        rot.Normalize();

        Vector3D scale = baseScale;
        if (bc.ScalingChannel != null && bc.ScalingChannel.ScalingKeys.Count > 0)
        {
            scale = GetInterpolatedVector(bc.ScalingChannel.ScalingKeys, currentTime, ticksPerSecond);
        }

        Matrix4 scaleMatrix = Matrix4.CreateScale(scale.X, scale.Y, scale.Z);
        Matrix4 rotMatrix = Matrix4.CreateFromQuaternion(rot);
        Matrix4 posMatrix = Matrix4.CreateTranslation(pos.X, pos.Y, pos.Z);

        return scaleMatrix * rotMatrix * posMatrix;
    }

    private Vector3D GetInterpolatedVector(List<VectorKey> keys, float currentTime, float ticksPerSecond)
    {
        if (keys.Count == 0) return new Vector3D(0, 0, 0);
        if (keys.Count == 1) return keys[0].Value;

        float time = currentTime * ticksPerSecond;
        int index = 0;
        for (int i = 0; i < keys.Count - 1; i++)
        {
            if (time < keys[i + 1].Time)
            {
                index = i;
                break;
            }
        }

        VectorKey key1 = keys[index];
        VectorKey key2 = keys[Math.Min(index + 1, keys.Count - 1)];

        if (key1.Time == key2.Time) return key1.Value;

        float t = (time - (float)key1.Time) / ((float)key2.Time - (float)key1.Time);
        t = Math.Max(0, Math.Min(1, t));

        return key1.Value * (1 - t) + key2.Value * t;
    }

    private OpenTK.Mathematics.Quaternion GetInterpolatedQuaternion(List<QuatKey> keys, float currentTime, float ticksPerSecond)
    {
        if (keys.Count == 0) return OpenTK.Mathematics.Quaternion.Identity;
        if (keys.Count == 1) return new OpenTK.Mathematics.Quaternion(keys[0].Value.X, keys[0].Value.Y, keys[0].Value.Z, keys[0].Value.W);

        float time = currentTime * ticksPerSecond;
        int index = 0;
        for (int i = 0; i < keys.Count - 1; i++)
        {
            if (time < keys[i + 1].Time)
            {
                index = i;
                break;
            }
        }

        QuatKey key1 = keys[index];
        QuatKey key2 = keys[Math.Min(index + 1, keys.Count - 1)];

        if (key1.Time == key2.Time) return new OpenTK.Mathematics.Quaternion(key1.Value.X, key1.Value.Y, key1.Value.Z, key1.Value.W);

        float t = (time - (float)key1.Time) / ((float)key2.Time - (float)key1.Time);
        t = Math.Max(0, Math.Min(1, t));

        var qa = key1.Value;
        var qb = key2.Value;

        OpenTK.Mathematics.Quaternion q1 = new OpenTK.Mathematics.Quaternion(qa.X, qa.Y, qa.Z, qa.W);
        OpenTK.Mathematics.Quaternion q2 = new OpenTK.Mathematics.Quaternion(qb.X, qb.Y, qb.Z, qb.W);

        return OpenTK.Mathematics.Quaternion.Slerp(q1, q2, t);
    }

    public static Matrix4 ToOpenTk(Matrix4x4 matrix)
    {
        return new Matrix4(
            matrix.A1, matrix.B1, matrix.C1, matrix.D1,
            matrix.A2, matrix.B2, matrix.C2, matrix.D2,
            matrix.A3, matrix.B3, matrix.C3, matrix.D3,
            matrix.A4, matrix.B4, matrix.C4, matrix.D4);
    }
}