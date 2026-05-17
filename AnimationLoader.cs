using System;
using System.Collections.Generic;
using Assimp;

public static class AnimationLoader
{
    public static void DebugPrintAnimationBones(string filePath)
    {
        try
        {
            using var context = new AssimpContext();
            var scene = context.ImportFile(filePath, PostProcessSteps.None);

            if (scene == null || scene.AnimationCount == 0)
            {
                Console.WriteLine($"[Debug] No animations found in {filePath}");
                return;
            }

            var anim = scene.Animations[0];
            Console.WriteLine($"\n[Debug] === BONES IN ANIMATION: {System.IO.Path.GetFileName(filePath)} ===");
            
            foreach (var channel in anim.NodeAnimationChannels)
            {
                Console.WriteLine($"  - {channel.NodeName}");
            }
            Console.WriteLine("========================================================\n");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Debug] Error reading {filePath}: {ex.Message}");
        }
    }

    public static List<Animation> LoadAnimationsFromFile(string filePath)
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
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AnimationLoader] ✗ ERROR loading {filePath}: {ex.Message}");
        }

        return animations;
    }

    public static Dictionary<string, Animation> LoadAnimationSet(
        string forwardPath,
        string leftPath,
        string rightPath,
        string? idlePath = null,
        string? backwardPath = null)
    {
        var result = new Dictionary<string, Animation>();

        Console.WriteLine("\n[AnimationLoader] === Starting Animation Load Sequence ===\n");

        var fwdAnims = LoadAnimationsFromFile(forwardPath);
        if (fwdAnims.Count > 0)
        {
            result["run_f"] = fwdAnims[0];
            Console.WriteLine();
        }

        var leftAnims = LoadAnimationsFromFile(leftPath);
        if (leftAnims.Count > 0)
        {
            result["run_l"] = leftAnims[0];
            Console.WriteLine();
        }

        var rightAnims = LoadAnimationsFromFile(rightPath);
        if (rightAnims.Count > 0)
        {
            result["run_r"] = rightAnims[0];
            Console.WriteLine();
        }

        if (!string.IsNullOrWhiteSpace(idlePath))
        {
            var idleAnims = LoadAnimationsFromFile(idlePath);
            if (idleAnims.Count > 0)
            {
                result["idle"] = idleAnims[0];
                Console.WriteLine();
            }
        }

        if (!string.IsNullOrWhiteSpace(backwardPath))
        {
            var backAnims = LoadAnimationsFromFile(backwardPath);
            if (backAnims.Count > 0)
            {
                result["run_b"] = backAnims[0];
                Console.WriteLine();
            }
        }

        int expected = 3 + (!string.IsNullOrWhiteSpace(idlePath) ? 1 : 0) + (!string.IsNullOrWhiteSpace(backwardPath) ? 1 : 0);
        Console.WriteLine($"[AnimationLoader] ✓ Successfully loaded {result.Count}/{expected} animation sets\n");
        return result;
    }
}