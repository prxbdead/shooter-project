using System;
using OpenTK.Mathematics;

public class Capsule
{
    public Vector3 Start { get; set; }  // Bottom of capsule
    public Vector3 End { get; set; }    // Top of capsule
    public float Radius { get; set; }

    public Capsule(Vector3 start, Vector3 end, float radius)
    {
        Start = start;
        End = end;
        Radius = radius;
    }

    public void UpdatePosition(Vector3 playerPosition)
    {
        // Capsule centered on player, height of 1.8 units
        float capsuleHeight = 1.8f;
        Start = playerPosition + Vector3.UnitY * Radius;
        End = playerPosition + Vector3.UnitY * (capsuleHeight - Radius);
    }

    public bool CheckCollision(Vector3 triangleV0, Vector3 triangleV1, Vector3 triangleV2)
    {
        // Find closest point on capsule to triangle
        Vector3 closestPointOnCapsule = ClosestPointOnCapsule(
            ClosestPointOnTriangle(Start, triangleV0, triangleV1, triangleV2)
        );

        Vector3 closestPointOnTriangle = ClosestPointOnTriangle(closestPointOnCapsule, triangleV0, triangleV1, triangleV2);
        
        float distance = Vector3.Distance(closestPointOnCapsule, closestPointOnTriangle);
        return distance < Radius;
    }

    private Vector3 ClosestPointOnCapsule(Vector3 point)
    {
        Vector3 capsuleAxis = End - Start;
        float capsuleLength = capsuleAxis.Length;
        
        if (capsuleLength < 0.0001f)
            return Start;

        Vector3 normalizedAxis = capsuleAxis / capsuleLength;
        Vector3 toPoint = point - Start;
        float t = Vector3.Dot(toPoint, normalizedAxis);
        t = Math.Max(0, Math.Min(capsuleLength, t));

        return Start + normalizedAxis * t;
    }

    private Vector3 ClosestPointOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 ap = p - a;

        float d1 = Vector3.Dot(ab, ap);
        float d2 = Vector3.Dot(ac, ap);

        if (d1 <= 0 && d2 <= 0) return a;

        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp);
        float d4 = Vector3.Dot(ac, bp);

        if (d3 >= 0 && d4 <= d3) return b;

        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp);
        float d6 = Vector3.Dot(ac, cp);

        if (d6 >= 0 && d5 <= d6) return c;

        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0)
        {
            float v = d1 / (d1 - d3);
            return a + ab * v;
        }

        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0)
        {
            float v = d2 / (d2 - d6);
            return a + ac * v;
        }

        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0)
        {
            float v = (d4 - d3) / ((d4 - d3) + (d5 - d6));
            return b + (c - b) * v;
        }

        float denom = 1 / (va + vb + vc);
        float v0 = vb * denom;
        float v1 = vc * denom;
        return a + ab * v0 + ac * v1;
    }
}
