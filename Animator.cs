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

public class Animator
{
    private List<Animation> animations = new List<Animation>();
    private Dictionary<string, int> animationIndex = new Dictionary<string, int>();
    private List<AnimationLayer> animationLayers = new List<AnimationLayer>();
    private readonly Dictionary<string, BoneBinding> boneBindings;
    private readonly HashSet<string> skeletonBoneNames;
    private readonly HashSet<int> loggedChannelMaps = new HashSet<int>();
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
    // Filter out only active, playing layers
    var activeLayers = animationLayers.Where(l => l.IsPlaying).ToList();

    if (activeLayers.Count == 0)
    {
        for (int i = 0; i < BoneTransforms.Count; i++)
        {
            BoneTransforms[i] = Matrix4.Identity;
        }
        return;
    }

    // Advance time and build channel maps for all active layers upfront
    var layerChannelMaps = new List<Dictionary<string, NodeAnimationChannel>>();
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

    // Perform a single unified traversal of the skeletal hierarchy
    TraverseHierarchy(rootNode, Matrix4.Identity, activeLayers, layerChannelMaps);
    }

    private Dictionary<string, NodeAnimationChannel> BuildChannelMap(Animation animation)
    {
        var channelMap = new Dictionary<string, NodeAnimationChannel>();
        int directCount = 0;
        int explicitCount = 0;
        int fuzzyCount = 0;

        foreach (var channel in animation.NodeAnimationChannels)
        {
            if (skeletonBoneNames.Contains(channel.NodeName))
            {
                channelMap[channel.NodeName] = channel;
                directCount++;
                continue;
            }

            string? mappedBone = BoneMapper.GetTargetBone(channel.NodeName);
            if (!string.IsNullOrEmpty(mappedBone) && skeletonBoneNames.Contains(mappedBone))
            {
                channelMap[mappedBone] = channel;
                explicitCount++;
                continue;
            }

            if (BoneMapper.TryFuzzyMapBone(channel.NodeName, skeletonBoneNames, out string fuzzyBone))
            {
                if (!channelMap.ContainsKey(fuzzyBone))
                {
                    channelMap[fuzzyBone] = channel;
                    fuzzyCount++;
                }
            }
        }

        int animationId = RuntimeHelpers.GetHashCode(animation);
        if (!loggedChannelMaps.Contains(animationId))
        {
            loggedChannelMaps.Add(animationId);

            int legTargetCount = channelMap.Keys.Count(IsLegChainBone);
            Console.WriteLine($"[Animator] Mapping for '{animation.Name}': direct={directCount}, explicit={explicitCount}, fuzzy={fuzzyCount}, totalTargets={channelMap.Count}, legTargets={legTargetCount}");

            string[] importantLegTargets =
            {
                "pelvis_82",
                "leg_upper_l_74", "leg_lower_l_71", "ankle_l_70", "ball_l_69",
                "leg_upper_r_81", "leg_lower_r_77", "ankle_r_76", "ball_r_75"
            };

            foreach (string bone in importantLegTargets)
            {
                Console.WriteLine($"[Animator]   {(channelMap.ContainsKey(bone) ? "OK" : "MISSING")} {bone}");
            }

            string[] importantArmTargets =
            {
                "clavicle_l_31", "arm_upper_l_30", "arm_lower_l_27", "hand_l_24",
                "clavicle_r_59", "arm_upper_r_58", "arm_lower_r_55", "hand_r_52"
            };

            foreach (string bone in importantArmTargets)
            {
                if (channelMap.ContainsKey(bone))
                {
                    var ch = channelMap[bone];
                    int rotCount = ch.RotationKeys.Count;
                    string rotInfo = rotCount > 0
                        ? string.Format("rotKeys={0} first={1:F3},{2:F3},{3:F3},{4:F3}", rotCount, ch.RotationKeys[0].Value.X, ch.RotationKeys[0].Value.Y, ch.RotationKeys[0].Value.Z, ch.RotationKeys[0].Value.W)
                        : "no-rot-keys";
                    Console.WriteLine($"[Animator]   OK {bone} <- {ch.NodeName} ({rotInfo})");
                }
                else
                {
                    Console.WriteLine($"[Animator]   MISSING {bone}");
                }
            }
        }

        return channelMap;
    }

    private static bool IsLegChainBone(string boneName)
    {
        return boneName.Contains("leg_") || boneName.Contains("ankle_") || boneName.Contains("ball_") || boneName == "pelvis_82";
    }

    private void TraverseHierarchy(Node node, Matrix4 parentTransform, AnimationLayer layer, float ticksPerSecond, Dictionary<string, NodeAnimationChannel> channelMap)
    {
        Matrix4 localTransform = ToOpenTk(node.Transform);
        bool layerAffectsBone = layer.AffectedBones.Count == 0 || layer.AffectedBones.Contains(node.Name);

        if (channelMap.TryGetValue(node.Name, out NodeAnimationChannel? channel))
        {
            if (layerAffectsBone)
            {
                bool overlayLayer = layer.AffectedBones.Count > 0;
                bool extIdleBaseClip = layer.Name == "base" && layer.ClipKey == "ext_idle";
                localTransform = ComposeNodeTransform(
                    node,
                    channel,
                    layer.CurrentTime,
                    ticksPerSecond,
                    allowAnimatedTranslation: !overlayLayer && !extIdleBaseClip,
                    allowAnimatedScale: !overlayLayer && !extIdleBaseClip,
                    useRotationDeltaFromBind: overlayLayer || extIdleBaseClip);
            }
        }

        Matrix4 globalTransform = localTransform * parentTransform;

        if (boneBindings.TryGetValue(node.Name, out BoneBinding? binding))
        {
            if (layerAffectsBone)
            {
                Matrix4 finalTransform = ToOpenTk(binding.OffsetMatrix) * globalTransform;

                if (binding.Id >= 0 && binding.Id < BoneTransforms.Count)
                {
                    BoneTransforms[binding.Id] = finalTransform;
                }
            }
        }

        foreach (var child in node.Children)
        {
            TraverseHierarchy(child, globalTransform, layer, ticksPerSecond, channelMap);
        }
    }

    private Matrix4 ComposeNodeTransform(
        Node node,
        NodeAnimationChannel channel,
        float currentTime,
        float ticksPerSecond,
        bool allowAnimatedTranslation,
        bool allowAnimatedScale,
        bool useRotationDeltaFromBind)
    {
        node.Transform.Decompose(out Vector3D baseScale, out Assimp.Quaternion baseRot, out Vector3D basePos);

        Vector3D pos = allowAnimatedTranslation && channel.PositionKeys.Count > 0
            ? GetInterpolatedVector(channel.PositionKeys, currentTime, ticksPerSecond)
            : basePos;
        OpenTK.Mathematics.Quaternion baseRotation = new OpenTK.Mathematics.Quaternion(baseRot.X, baseRot.Y, baseRot.Z, baseRot.W);
        OpenTK.Mathematics.Quaternion rot;
        if (channel.RotationKeys.Count > 0)
        {
            OpenTK.Mathematics.Quaternion animatedRotation = GetInterpolatedQuaternion(channel.RotationKeys, currentTime, ticksPerSecond);
            if (useRotationDeltaFromBind)
            {
                OpenTK.Mathematics.Quaternion firstKeyRotation = new OpenTK.Mathematics.Quaternion(
                    channel.RotationKeys[0].Value.X,
                    channel.RotationKeys[0].Value.Y,
                    channel.RotationKeys[0].Value.Z,
                    channel.RotationKeys[0].Value.W);
                OpenTK.Mathematics.Quaternion deltaRotation = animatedRotation * OpenTK.Mathematics.Quaternion.Invert(firstKeyRotation);
                rot = deltaRotation * baseRotation;
            }
            else
            {
                rot = animatedRotation;
            }
        }
        else
        {
            rot = baseRotation;
        }

        rot.Normalize();
        Vector3D scale = allowAnimatedScale && channel.ScalingKeys.Count > 0
            ? GetInterpolatedVector(channel.ScalingKeys, currentTime, ticksPerSecond)
            : baseScale;

        Matrix4 posMatrix = Matrix4.CreateTranslation(pos.X, pos.Y, pos.Z);
        Matrix4 rotMatrix = Matrix4.CreateFromQuaternion(rot);
        Matrix4 scaleMatrix = Matrix4.CreateScale(scale.X, scale.Y, scale.Z);

        return scaleMatrix * rotMatrix * posMatrix;
    }

    private Vector3D GetInterpolatedVector(List<VectorKey> keys, float currentTime, float ticksPerSecond)
    {
        if (keys.Count == 0)
            return new Vector3D(0, 0, 0);

        if (keys.Count == 1)
            return keys[0].Value;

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

        if (key1.Time == key2.Time)
            return key1.Value;

        float t = (time - (float)key1.Time) / ((float)key2.Time - (float)key1.Time);
        t = Math.Max(0, Math.Min(1, t));

        return key1.Value * (1 - t) + key2.Value * t;
    }

    private OpenTK.Mathematics.Quaternion GetInterpolatedQuaternion(List<QuatKey> keys, float currentTime, float ticksPerSecond)
    {
        if (keys.Count == 0)
            return OpenTK.Mathematics.Quaternion.Identity;

        if (keys.Count == 1)
            return new OpenTK.Mathematics.Quaternion(keys[0].Value.X, keys[0].Value.Y, keys[0].Value.Z, keys[0].Value.W);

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

        if (key1.Time == key2.Time)
            return new OpenTK.Mathematics.Quaternion(key1.Value.X, key1.Value.Y, key1.Value.Z, key1.Value.W);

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