using System;
using System.Collections.Generic;
using Assimp;

public static class AnimationLoader
{
    public static List<Animation> LoadAnimationsFromFile(string filePath, Dictionary<string, string>? characterBones = null)
    {
        var animations = new List<Animation>();

        try
        {
            if (!System.IO.File.Exists(filePath))
            {
                Console.WriteLine($"[AnimationLoader] ✗ ERROR: File not found: {filePath}");
                return animations;
            }

            using var context = new AssimpContext();
            var scene = context.ImportFile(filePath, PostProcessSteps.Triangulate);

            if (scene == null || scene.AnimationCount == 0)
            {
                Console.WriteLine($"[AnimationLoader] ✗ No animations found in {filePath}");
                return animations;
            }

            Console.WriteLine($"[AnimationLoader] Loading animations from: {filePath}");
            for (int i = 0; i < scene.AnimationCount; i++)
            {
                var anim = scene.Animations[i];
                animations.Add(anim);
                Console.WriteLine($"  ✓ Loaded: {anim.Name}");
                Console.WriteLine($"    Duration: {anim.DurationInTicks} ticks @ {anim.TicksPerSecond} tps");
                Console.WriteLine($"    Channels: {anim.NodeAnimationChannels.Count}");
                
                if (characterBones != null)
                {
                    Console.WriteLine($"    Analyzing bone mapping:");
                    AnalyzeBoneMapping(anim, characterBones);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AnimationLoader] ✗ ERROR loading {filePath}: {ex.Message}");
        }

        return animations;
    }

    private static void AnalyzeBoneMapping(Animation animation, Dictionary<string, string> characterBones)
    {
        var characterBoneSet = new HashSet<string>(characterBones.Keys);
        int mappedCount = 0;
        int partialCount = 0;
        
        Console.WriteLine($"      Animation bones → Character bones:");
        
        for (int i = 0; i < Math.Min(animation.NodeAnimationChannels.Count, 10); i++)
        {
            string animBoneName = animation.NodeAnimationChannels[i].NodeName;
            
            if (characterBoneSet.Contains(animBoneName))
            {
                Console.WriteLine($"        ✓ {animBoneName}");
                mappedCount++;
            }
            else if (BoneMapper.TryFuzzyMapBone(animBoneName, characterBoneSet, out string targetBone))
            {
                Console.WriteLine($"        ~ {animBoneName} → {targetBone}");
                partialCount++;
            }
            else
            {
                Console.WriteLine($"        ✗ {animBoneName} (NO MATCH)");
            }
        }
        
        if (animation.NodeAnimationChannels.Count > 10)
        {
            Console.WriteLine($"      ... and {animation.NodeAnimationChannels.Count - 10} more bones");
        }
        
        Console.WriteLine($"      Summary: {mappedCount} direct + {partialCount} fuzzy = {mappedCount + partialCount}/{animation.NodeAnimationChannels.Count}");
    }

    public static Dictionary<string, Animation> LoadAnimationSet(
        string forwardPath,
        string leftPath,
        string rightPath,
        string? idlePath = null,
        string? backwardPath = null,
        Dictionary<string, string>? characterBones = null)
    {
        var result = new Dictionary<string, Animation>();

        Console.WriteLine("\n[AnimationLoader] === Starting Animation Load Sequence ===\n");

        var fwdAnims = LoadAnimationsFromFile(forwardPath, characterBones);
        if (fwdAnims.Count > 0)
        {
            result["run_fwd"] = fwdAnims[0];
            Console.WriteLine();
        }

        var leftAnims = LoadAnimationsFromFile(leftPath, characterBones);
        if (leftAnims.Count > 0)
        {
            result["run_left"] = leftAnims[0];
            Console.WriteLine();
        }

        var rightAnims = LoadAnimationsFromFile(rightPath, characterBones);
        if (rightAnims.Count > 0)
        {
            result["run_right"] = rightAnims[0];
            Console.WriteLine();
        }

        if (!string.IsNullOrWhiteSpace(idlePath))
        {
            var idleAnims = LoadAnimationsFromFile(idlePath, characterBones);
            if (idleAnims.Count > 0)
            {
                result["ext_idle"] = idleAnims[0];
                Console.WriteLine();
            }
        }

        if (!string.IsNullOrWhiteSpace(backwardPath))
        {
            var backAnims = LoadAnimationsFromFile(backwardPath, characterBones);
            if (backAnims.Count > 0)
            {
                result["run_back"] = backAnims[0];
                Console.WriteLine();
            }
        }

        int expected = 3 + (!string.IsNullOrWhiteSpace(idlePath) ? 1 : 0) + (!string.IsNullOrWhiteSpace(backwardPath) ? 1 : 0);
        Console.WriteLine($"[AnimationLoader] ✓ Successfully loaded {result.Count}/{expected} animation sets\n");
        return result;
    }

    public static void RunDiagnostics(string forwardPath, string leftPath, string rightPath, Dictionary<string, string> characterBones)
    {
        Console.WriteLine("\n[AnimationLoader] === Running Diagnostics ===\n");
        
        BoneMapper.DiagnoseBonesFromFile(forwardPath, characterBones);
        BoneMapper.DiagnoseBonesFromFile(leftPath, characterBones);
        BoneMapper.DiagnoseBonesFromFile(rightPath, characterBones);
        
        Console.WriteLine("\n[AnimationLoader] === Diagnostics Complete ===\n");
    }
}