using System;
using System.Collections.Generic;
using Assimp;

public static class BoneMapper
{
    public static Dictionary<string, string> CreateMixamoMapping()
    {
        return new Dictionary<string, string>
        {
            // Pelvis/Root
            { "mixamorig:Hips", "pelvis_82" },
            { "Hips", "pelvis_82" },
            { "GLTF_created_0_rootJoint", "pelvis_82" },
            
            // Spine
            { "mixamorig:Spine", "spine_0_68" },
            { "Spine", "spine_0_68" },
            { "mixamorig:Spine1", "spine_1_67" },
            { "Spine1", "spine_1_67" },
            { "mixamorig:Spine2", "spine_2_66" },
            { "Spine2", "spine_2_66" },
            { "mixamorig:Spine3", "spine_3_61" },
            { "Spine3", "spine_3_61" },
            
            // Neck & Head
            { "mixamorig:Neck", "neck_0_3" },
            { "Neck", "neck_0_3" },
            { "mixamorig:Head", "head_0_0" },
            { "Head", "head_0_0" },
            
            // LEFT LEG
            { "mixamorig:LeftUpLeg", "leg_upper_l_74" },
            { "LeftUpLeg", "leg_upper_l_74" },
            { "mixamorig:LeftLeg", "leg_lower_l_71" },
            { "LeftLeg", "leg_lower_l_71" },
            { "mixamorig:LeftFoot", "ankle_l_70" },
            { "LeftFoot", "ankle_l_70" },
            { "mixamorig:LeftToeBase", "ball_l_69" },
            { "LeftToeBase", "ball_l_69" },
            
            // RIGHT LEG
            { "mixamorig:RightUpLeg", "leg_upper_r_81" },
            { "RightUpLeg", "leg_upper_r_81" },
            { "mixamorig:RightLeg", "leg_lower_r_77" },
            { "RightLeg", "leg_lower_r_77" },
            { "mixamorig:RightFoot", "ankle_r_76" },
            { "RightFoot", "ankle_r_76" },
            { "mixamorig:RightToeBase", "ball_r_75" },
            { "RightToeBase", "ball_r_75" },
            
            // LEFT ARM
            { "mixamorig:LeftShoulder", "clavicle_l_31" },
            { "LeftShoulder", "clavicle_l_31" },
            { "mixamorig:LeftArm", "arm_upper_l_30" },
            { "LeftArm", "arm_upper_l_30" },
            { "mixamorig:LeftForeArm", "arm_lower_l_27" },
            { "LeftForeArm", "arm_lower_l_27" },
            { "mixamorig:LeftHand", "hand_l_24" },
            { "LeftHand", "hand_l_24" },
            
            // RIGHT ARM
            { "mixamorig:RightShoulder", "clavicle_r_59" },
            { "RightShoulder", "clavicle_r_59" },
            { "mixamorig:RightArm", "arm_upper_r_58" },
            { "RightArm", "arm_upper_r_58" },
            { "mixamorig:RightForeArm", "arm_lower_r_55" },
            { "RightForeArm", "arm_lower_r_55" },
            { "mixamorig:RightHand", "hand_r_52" },
            { "RightHand", "hand_r_52" },
        };
    }

    public static void DiagnoseBonesFromFile(string filePath, Dictionary<string, string> characterBones)
    {
        try
        {
            if (!System.IO.File.Exists(filePath))
            {
                Console.WriteLine($"[BoneMapper] File not found: {filePath}");
                return;
            }

            using var context = new AssimpContext();
            var scene = context.ImportFile(filePath, PostProcessSteps.Triangulate);

            if (scene?.AnimationCount == 0)
            {
                Console.WriteLine($"[BoneMapper] No animations in: {filePath}");
                return;
            }

            Console.WriteLine($"\n[BoneMapper] === Analyzing: {System.IO.Path.GetFileName(filePath)} ===");
            var anim = scene.Animations[0];
            
            Console.WriteLine($"Animation: {anim.Name}");
            Console.WriteLine($"Channels (bones used): {anim.NodeAnimationChannels.Count}");
            
            var mapping = CreateMixamoMapping();
            var characterBoneNames = new HashSet<string>(characterBones.Keys);
            
            Console.WriteLine("\nBone Channel Mapping:");
            for (int i = 0; i < Math.Min(anim.NodeAnimationChannels.Count, 30); i++)
            {
                string boneName = anim.NodeAnimationChannels[i].NodeName;
                bool hasMappingRule = mapping.ContainsKey(boneName);
                string targetBone = hasMappingRule ? mapping[boneName] : "NO MAPPING";
                bool targetExists = characterBoneNames.Contains(targetBone) || targetBone == "NO MAPPING";
                
                string status = hasMappingRule && targetExists ? "✓" : "✗";
                Console.WriteLine($"  {status} {boneName,-35} → {targetBone}");
            }
            
            if (anim.NodeAnimationChannels.Count > 30)
            {
                Console.WriteLine($"  ... and {anim.NodeAnimationChannels.Count - 30} more channels");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[BoneMapper] ERROR: {ex.Message}");
        }
    }

    public static bool CanApplyAnimation(string filePath, Dictionary<string, string> characterBones)
    {
        try
        {
            using var context = new AssimpContext();
            var scene = context.ImportFile(filePath, PostProcessSteps.Triangulate);

            if (scene?.AnimationCount == 0) return false;

            var anim = scene.Animations[0];
            var mapping = CreateMixamoMapping();
            var characterBoneNames = new HashSet<string>(characterBones.Keys);

            int mappedCount = 0;
            foreach (var channel in anim.NodeAnimationChannels)
            {
                if (mapping.TryGetValue(channel.NodeName, out string targetBone))
                {
                    if (characterBoneNames.Contains(targetBone))
                    {
                        mappedCount++;
                    }
                }
            }

            float ratio = mappedCount / (float)anim.NodeAnimationChannels.Count;
            Console.WriteLine($"[BoneMapper] {System.IO.Path.GetFileName(filePath)}: {mappedCount}/{anim.NodeAnimationChannels.Count} bones mapped ({ratio:P0})");
            
            return ratio > 0.5f;
        }
        catch
        {
            return false;
        }
    }

    public static string? GetTargetBone(string sourceBoneName)
    {
        var mapping = CreateMixamoMapping();
        if (mapping.TryGetValue(sourceBoneName, out string targetBone))
        {
            return targetBone;
        }

        string normalized = NormalizeBoneName(sourceBoneName);
        if (mapping.TryGetValue(normalized, out targetBone))
        {
            return targetBone;
        }

        return null;
    }


    public static bool TryFuzzyMapBone(string sourceBoneName, HashSet<string> availableBones, out string targetBone)
    {
        targetBone = null;

        var mapping = CreateMixamoMapping();
        if (mapping.TryGetValue(sourceBoneName, out string exactMatch) && availableBones.Contains(exactMatch))
        {
            targetBone = exactMatch;
            return true;
        }

        string lower = NormalizeBoneName(sourceBoneName).ToLowerInvariant();
        
        if (lower.Contains("hips") || lower == "hip")
        {
            if (availableBones.Contains("pelvis_82")) { targetBone = "pelvis_82"; return true; }
        }
        
        if (lower.Contains("left") && lower.Contains("upleg"))
        {
            if (availableBones.Contains("leg_upper_l_74")) { targetBone = "leg_upper_l_74"; return true; }
        }
        
        if (lower.Contains("left") && lower.Contains("leg") && !lower.Contains("upleg"))
        {
            if (availableBones.Contains("leg_lower_l_71")) { targetBone = "leg_lower_l_71"; return true; }
        }
        
        if (lower.Contains("left") && (lower.Contains("foot") || lower.Contains("ankle")))
        {
            if (availableBones.Contains("ankle_l_70")) { targetBone = "ankle_l_70"; return true; }
        }
        
        if (lower.Contains("left") && (lower.Contains("toe") || lower.Contains("ball")))
        {
            if (availableBones.Contains("ball_l_69")) { targetBone = "ball_l_69"; return true; }
        }

        if (lower.Contains("right") && lower.Contains("upleg"))
        {
            if (availableBones.Contains("leg_upper_r_81")) { targetBone = "leg_upper_r_81"; return true; }
        }
        
        if (lower.Contains("right") && lower.Contains("leg") && !lower.Contains("upleg"))
        {
            if (availableBones.Contains("leg_lower_r_77")) { targetBone = "leg_lower_r_77"; return true; }
        }
        
        if (lower.Contains("right") && (lower.Contains("foot") || lower.Contains("ankle")))
        {
            if (availableBones.Contains("ankle_r_76")) { targetBone = "ankle_r_76"; return true; }
        }
        
        if (lower.Contains("right") && (lower.Contains("toe") || lower.Contains("ball")))
        {
            if (availableBones.Contains("ball_r_75")) { targetBone = "ball_r_75"; return true; }
        }

        // Arm fuzzy matching
        if (lower.Contains("left") && lower.Contains("shoulder"))
        {
            if (availableBones.Contains("clavicle_l_31")) { targetBone = "clavicle_l_31"; return true; }
        }
        if (lower.Contains("left") && lower.Contains("arm") && !lower.Contains("forearm"))
        {
            if (availableBones.Contains("arm_upper_l_30")) { targetBone = "arm_upper_l_30"; return true; }
        }
        if (lower.Contains("left") && lower.Contains("forearm"))
        {
            if (availableBones.Contains("arm_lower_l_27")) { targetBone = "arm_lower_l_27"; return true; }
        }
        if (lower.Contains("left") && lower.Contains("hand") && !lower.Contains("index") && !lower.Contains("thumb") && !lower.Contains("middle") && !lower.Contains("ring") && !lower.Contains("pinky"))
        {
            if (availableBones.Contains("hand_l_24")) { targetBone = "hand_l_24"; return true; }
        }

        if (lower.Contains("right") && lower.Contains("shoulder"))
        {
            if (availableBones.Contains("clavicle_r_59")) { targetBone = "clavicle_r_59"; return true; }
        }
        if (lower.Contains("right") && lower.Contains("arm") && !lower.Contains("forearm"))
        {
            if (availableBones.Contains("arm_upper_r_58")) { targetBone = "arm_upper_r_58"; return true; }
        }
        if (lower.Contains("right") && lower.Contains("forearm"))
        {
            if (availableBones.Contains("arm_lower_r_55")) { targetBone = "arm_lower_r_55"; return true; }
        }
        if (lower.Contains("right") && lower.Contains("hand") && !lower.Contains("index") && !lower.Contains("thumb") && !lower.Contains("middle") && !lower.Contains("ring") && !lower.Contains("pinky"))
        {
            if (availableBones.Contains("hand_r_52")) { targetBone = "hand_r_52"; return true; }
        }

        // Spine/torso fuzzy matching
        if ((lower.Contains("spine") || lower.Contains("chest")) && !lower.Contains("spine3") && !lower.Contains("spine2") && !lower.Contains("spine1") && !lower.Contains("spine0"))
        {
            if (availableBones.Contains("spine_0_68")) { targetBone = "spine_0_68"; return true; }
        }
        if (lower.Contains("neck"))
        {
            if (availableBones.Contains("neck_0_3")) { targetBone = "neck_0_3"; return true; }
        }
        if (lower.Contains("head") && !lower.Contains("headtop"))
        {
            if (availableBones.Contains("head_0_0")) { targetBone = "head_0_0"; return true; }
        }

        return false;
    }

    private static string NormalizeBoneName(string name)
    {
        string result = name;

        int pipeIndex = result.LastIndexOf('|');
        if (pipeIndex >= 0 && pipeIndex < result.Length - 1)
        {
            result = result.Substring(pipeIndex + 1);
        }

        int colonIndex = result.LastIndexOf(':');
        if (colonIndex >= 0 && colonIndex < result.Length - 1)
        {
            result = result.Substring(colonIndex + 1);
        }

        const string assimpSuffix = "_$AssimpFbx$_Rotation";
        if (result.EndsWith(assimpSuffix, StringComparison.Ordinal))
        {
            result = result.Substring(0, result.Length - assimpSuffix.Length);
        }

        int assimpMarker = result.IndexOf("_$AssimpFbx$", StringComparison.Ordinal);
        if (assimpMarker >= 0)
        {
            result = result.Substring(0, assimpMarker);
        }

        return result.Trim();
    }
}