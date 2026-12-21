using System;
using System.Numerics;

namespace TopCorner.Core
{
    /// <summary>A line segment with a radius: posts, the bar, wall players and the keeper's body and arms.</summary>
    public struct Capsule
    {
        public Vector3 A;
        public Vector3 B;
        public float Radius;

        public Capsule(Vector3 a, Vector3 b, float radius)
        {
            A = a;
            B = b;
            Radius = radius;
        }
    }

    public static class Collide
    {
        public static Vector3 ClosestPointOnSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float len2 = ab.LengthSquared();
            if (len2 < 1e-8f) return a;
            float t = Vector3.Dot(p - a, ab) / len2;
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return a + ab * t;
        }

        /// <summary>Overlap test of a sphere against a capsule. The normal points from the capsule toward the sphere.</summary>
        public static bool SphereCapsule(Vector3 c, float r, Capsule cap, out Vector3 normal, out float depth)
        {
            Vector3 q = ClosestPointOnSegment(c, cap.A, cap.B);
            Vector3 d = c - q;
            float dist = d.Length();
            float reach = r + cap.Radius;
            if (dist >= reach)
            {
                normal = Vector3.Zero;
                depth = 0f;
                return false;
            }
            normal = dist > 1e-5f ? d / dist : Vector3.UnitY;
            depth = reach - dist;
            return true;
        }

        /// <summary>
        /// Pushes the ball out along the normal and reflects the approaching part of its velocity.
        /// Restitution scales the bounce; friction scales the sliding part (1 = frictionless).
        /// </summary>
        public static void Bounce(ref BallState s, Vector3 normal, float depth, float restitution, float friction)
        {
            s.Position += normal * depth;
            float vn = Vector3.Dot(s.Velocity, normal);
            if (vn >= 0f) return;
            Vector3 normalPart = normal * vn;
            Vector3 tangent = s.Velocity - normalPart;
            s.Velocity = tangent * friction - normalPart * restitution;
        }

        public static bool IsFinite(Vector3 v)
        {
            return !(float.IsNaN(v.X) || float.IsNaN(v.Y) || float.IsNaN(v.Z) ||
                     float.IsInfinity(v.X) || float.IsInfinity(v.Y) || float.IsInfinity(v.Z));
        }

        internal static float Clamp(float v, float min, float max)
        {
            return Math.Max(min, Math.Min(max, v));
        }
    }
}
