using System;
using System.Collections.Generic;
using System.Numerics;

namespace TopCorner.Core.Match
{
    /// <summary>
    /// The ball over the whole pitch: free flight, bouncing and rolling on the grass, and the posts, bars
    /// and nets of both goals. Each goal is handled in its own end frame (see MatchField.ToEnd).
    /// </summary>
    public sealed class MatchBall
    {
        public const float Substep = 1f / 240f;
        /// <summary>Rolling friction: an exponential part per second plus a constant deceleration in m/s².</summary>
        public const float RollDecay = 0.35f;
        public const float RollFriction = 0.9f;
        const float GroundRestitution = 0.55f;
        const float PostRestitution = 0.6f;

        public BallState State;
        readonly bool[] _frameContact = new bool[6];

        public Vector3 Position => State.Position;
        public Vector3 Velocity => State.Velocity;
        public bool OnGround => State.Position.Y <= Pitch.BallRadius + 0.03f && Math.Abs(State.Velocity.Y) < 0.6f;

        public void Step(float dt, List<MatchEvent> events)
        {
            int n = Math.Max(1, (int)Math.Round(dt / Substep));
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                BallState prev = State;
                State = BallPhysics.Step(State, h, Vector3.Zero);
                Ground(h, events);
                for (int end = 0; end < 2; end++)
                {
                    // Only near a goal is it worth checking the frame and net.
                    Vector3 local = MatchField.ToEnd(State.Position, end);
                    if (local.Z < -4f || local.Z > Pitch.NetDepth + 1f || Math.Abs(local.X) > Pitch.GoalHalfWidth + 2f) continue;
                    BallState s = MatchField.ToEnd(State, end);
                    BallState p = MatchField.ToEnd(prev, end);
                    Frame(ref s, end, events);
                    Net(ref s, p, end, events);
                    State = MatchField.ToEnd(s, end);
                }
            }
            if (!Collide.IsFinite(State.Position) || !Collide.IsFinite(State.Velocity))
                State = new BallState { Position = new Vector3(0f, Pitch.BallRadius, MatchField.HalfwayZ) };
        }

        void Ground(float h, List<MatchEvent> events)
        {
            float r = Pitch.BallRadius;
            if (State.Position.Y > r) return;
            Vector3 p = State.Position;
            Vector3 v = State.Velocity;
            p.Y = r;
            if (v.Y < 0f)
            {
                float impact = -v.Y;
                if (impact > 2.5f) events?.Add(new MatchEvent(MatchEventKind.Bounce, -1, -1, p, impact));
                if (impact > 0.9f)
                {
                    v.Y = impact * GroundRestitution;
                    v.X *= 0.88f;
                    v.Z *= 0.88f;
                }
                else
                {
                    v.Y = 0f;
                }
            }
            if (Math.Abs(v.Y) < 0.5f)
            {
                float speed = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z);
                if (speed > 0f)
                {
                    float next = speed * (float)Math.Exp(-RollDecay * h) - RollFriction * h;
                    float k = next > 0f ? next / speed : 0f;
                    v.X *= k;
                    v.Z *= k;
                }
                State.Spin *= (float)Math.Exp(-4f * h);
            }
            State.Position = p;
            State.Velocity = v;
        }

        void Frame(ref BallState s, int end, List<MatchEvent> events)
        {
            float px = Pitch.GoalHalfWidth + Pitch.PostRadius;
            float barY = Pitch.GoalHeight + Pitch.PostRadius;
            float pz = Pitch.PostRadius;
            for (int i = 0; i < 3; i++)
            {
                Capsule cap;
                if (i == 0) cap = new Capsule(new Vector3(-px, 0f, pz), new Vector3(-px, barY, pz), Pitch.PostRadius);
                else if (i == 1) cap = new Capsule(new Vector3(px, 0f, pz), new Vector3(px, barY, pz), Pitch.PostRadius);
                else cap = new Capsule(new Vector3(-px, barY, pz), new Vector3(px, barY, pz), Pitch.PostRadius);

                int slot = end * 3 + i;
                if (Collide.SphereCapsule(s.Position, Pitch.BallRadius, cap, out Vector3 n, out float depth))
                {
                    if (!_frameContact[slot])
                        events?.Add(new MatchEvent(MatchEventKind.Post, end, -1, MatchField.ToEnd(s.Position, end), s.Velocity.Length()));
                    _frameContact[slot] = true;
                    Collide.Bounce(ref s, n, depth, PostRestitution, 0.9f);
                    s.Spin *= 0.5f;
                }
                else
                {
                    _frameContact[slot] = false;
                }
            }
        }

        void Net(ref BallState s, BallState prev, int end, List<MatchEvent> events)
        {
            float px = Pitch.GoalHalfWidth + Pitch.PostRadius;
            float barY = Pitch.GoalHeight + Pitch.PostRadius;
            float front = Pitch.PostRadius;
            float back = Pitch.NetDepth;
            NetPlane(ref s, prev, end, events, 2, back, 0, -px, px, 1, 0f, barY);
            NetPlane(ref s, prev, end, events, 0, -px, 2, front, back, 1, 0f, barY);
            NetPlane(ref s, prev, end, events, 0, px, 2, front, back, 1, 0f, barY);
            NetPlane(ref s, prev, end, events, 1, barY, 0, -px, px, 2, front, back);
        }

        static void NetPlane(ref BallState s, BallState prev, int end, List<MatchEvent> events,
                             int axis, float value, int axisU, float minU, float maxU, int axisV, float minV, float maxV)
        {
            float r = Pitch.BallRadius;
            Vector3 p = s.Position;
            float dist = Get(p, axis) - value;
            if (Math.Abs(dist) >= r) return;
            float u = Get(p, axisU);
            float w = Get(p, axisV);
            if (u < minU - r * 0.5f || u > maxU + r * 0.5f || w < minV - r * 0.5f || w > maxV + r * 0.5f) return;

            float before = Get(prev.Position, axis) - value;
            float side = before != 0f ? Math.Sign(before) : (dist != 0f ? Math.Sign(dist) : -1f);
            Vector3 normal = Set(Vector3.Zero, axis, side);
            s.Position = Set(p, axis, value + side * r);

            Vector3 v = s.Velocity;
            float vn = Vector3.Dot(v, normal);
            if (vn < 0f)
            {
                float speed = v.Length();
                Vector3 tangent = v - normal * vn;
                s.Velocity = tangent * 0.35f - normal * vn * 0.03f;
                s.Spin *= 0.3f;
                if (speed > 2f) events?.Add(new MatchEvent(MatchEventKind.Net, end, -1, MatchField.ToEnd(s.Position, end), speed));
            }
        }

        static float Get(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

        static Vector3 Set(Vector3 v, int axis, float value)
        {
            if (axis == 0) v.X = value;
            else if (axis == 1) v.Y = value;
            else v.Z = value;
            return v;
        }
    }
}
