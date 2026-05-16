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
        float squaredRadius = Radius * Radius;
        float distanceSquared = DistanceSegmentTriangleSquared(Start, End, triangleV0, triangleV1, triangleV2);
        return distanceSquared < squaredRadius;
    }

    private float DistanceSegmentTriangleSquared(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
    {
        ClosestPtSegmentTriangle(p, q, a, b, c, out Vector3 closestOnSegment, out Vector3 closestOnTriangle);
        return (closestOnSegment - closestOnTriangle).LengthSquared;
    }

    private void ClosestPtSegmentTriangle(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c, out Vector3 closestPointOnSegment, out Vector3 closestPointOnTriangle)
    {
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 normal = Vector3.Cross(ab, ac);
        float normalLengthSquared = normal.LengthSquared;

        if (normalLengthSquared > 1e-8f)
        {
            Vector3 n = normal / (float)Math.Sqrt(normalLengthSquared);
            float dp = Vector3.Dot(p - a, n);
            float dq = Vector3.Dot(q - a, n);

            if (dp * dq <= 0f)
            {
                float t = dp / (dp - dq);
                Vector3 segmentPoint = p + (q - p) * t;
                Vector3 trianglePoint = ClosestPointOnTriangle(segmentPoint, a, b, c);

                if ((trianglePoint - segmentPoint).LengthSquared <= 1e-6f)
                {
                    closestPointOnSegment = segmentPoint;
                    closestPointOnTriangle = trianglePoint;
                    return;
                }
            }
        }

        closestPointOnTriangle = ClosestPointOnTriangle(p, a, b, c);
        closestPointOnSegment = p;
        float bestDistanceSquared = (p - closestPointOnTriangle).LengthSquared;

        Vector3 trianglePointQ = ClosestPointOnTriangle(q, a, b, c);
        float distanceSquaredQ = (q - trianglePointQ).LengthSquared;
        if (distanceSquaredQ < bestDistanceSquared)
        {
            bestDistanceSquared = distanceSquaredQ;
            closestPointOnSegment = q;
            closestPointOnTriangle = trianglePointQ;
        }

        Vector3 edgeSeg, edgeTri;
        float dist2 = ClosestPtSegmentSegment(p, q, a, b, out edgeSeg, out edgeTri);
        if (dist2 < bestDistanceSquared)
        {
            bestDistanceSquared = dist2;
            closestPointOnSegment = edgeSeg;
            closestPointOnTriangle = edgeTri;
        }

        dist2 = ClosestPtSegmentSegment(p, q, b, c, out edgeSeg, out edgeTri);
        if (dist2 < bestDistanceSquared)
        {
            bestDistanceSquared = dist2;
            closestPointOnSegment = edgeSeg;
            closestPointOnTriangle = edgeTri;
        }

        dist2 = ClosestPtSegmentSegment(p, q, c, a, out edgeSeg, out edgeTri);
        if (dist2 < bestDistanceSquared)
        {
            bestDistanceSquared = dist2;
            closestPointOnSegment = edgeSeg;
            closestPointOnTriangle = edgeTri;
        }
    }

    private float ClosestPtSegmentSegment(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
    {
        Vector3 d1 = q1 - p1;
        Vector3 d2 = q2 - p2;
        Vector3 r = p1 - p2;
        float a = Vector3.Dot(d1, d1);
        float e = Vector3.Dot(d2, d2);
        float f = Vector3.Dot(d2, r);
        float s, t;

        if (a <= 1e-8f && e <= 1e-8f)
        {
            c1 = p1;
            c2 = p2;
            return (c1 - c2).LengthSquared;
        }

        if (a <= 1e-8f)
        {
            s = 0f;
            t = Math.Clamp(f / e, 0f, 1f);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-8f)
            {
                t = 0f;
                s = Math.Clamp(-c / a, 0f, 1f);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float denom = a * e - b * b;
                if (denom != 0f)
                    s = Math.Clamp((b * f - c * e) / denom, 0f, 1f);
                else
                    s = 0f;

                t = (b * s + f) / e;

                if (t < 0f)
                {
                    t = 0f;
                    s = Math.Clamp(-c / a, 0f, 1f);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Math.Clamp((b - c) / a, 0f, 1f);
                }
            }
        }

        c1 = p1 + d1 * s;
        c2 = p2 + d2 * t;
        return (c1 - c2).LengthSquared;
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
