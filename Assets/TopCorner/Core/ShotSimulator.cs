using System;
using System.Collections.Generic;
using System.Numerics;

namespace TopCorner.Core
{
    /// <summary>
    /// Plays out one kick in fixed 1/480 s steps: flight, grass, posts and bar, net, wall, keeper,
    /// and decides the outcome. It keeps simulating after the outcome so the ball can settle in the net.
    /// </summary>
    public sealed class ShotSimulator
    {
        public const float Substep = 1f / 480f;
        /// <summary>Every shot is decided within this many seconds of the kick.</summary>
        public const float TimeLimit = 4f;
        /// <summary>The whole ball must pass the back of the line (the posts' depth) to count.</summary>
        public const float GoalLineDepth = 2f * Pitch.PostRadius;
        public const float WallRadius = 0.24f;
        public const float WallLow = 0.3f;
        public const float WallHigh = 1.55f;
        public const float JumpStart = 0.12f;
        public const float JumpTime = 0.55f;
        public const float JumpHeight = 0.4f;
        public const float StopSpeed = 1.2f;
        const float GroundRestitution = 0.55f;
        const float PostRestitution = 0.6f;
        const float WallRestitution = 0.3f;

        readonly ShotSetup _setup;
        readonly ShotReport _report = new ShotReport();
        readonly List<ShotEvent> _events = new List<ShotEvent>();
        readonly List<Vector2> _trail = new List<Vector2>();
        readonly bool[] _frameContact = new bool[3];
        BallState _ball;
        Vector3 _start;
        float _time;
        float _acc;
        int _step;
        bool _kicked;
        bool _resolved;
        float _resolvedAt;
        bool _crossedFront;
        int _frontTarget = -1;
        bool _caught;
        bool _wallContact;
        bool _keeperContact;
        bool _netHit;

        public ShotSimulator(ShotSetup setup)
        {
            _setup = setup ?? new ShotSetup();
            _ball.Position = _setup.BallStart;
        }

        public ShotSetup Setup => _setup;
        public KeeperBrain Keeper => _setup.Keeper;
        public BallState Ball => _ball;
        public float Time => _time;
        public bool Kicked => _kicked;
        public bool IsResolved => _resolved;
        public float ResolvedAt => _resolvedAt;
        public bool BallHeld => _caught;
        public ShotReport Report => _report;
        public IReadOnlyList<ShotEvent> Events => _events;

        /// <summary>Height a wall player's jump adds, t seconds after the kick.</summary>
        public static float WallJump(float t)
        {
            if (t < JumpStart || t > JumpStart + JumpTime) return 0f;
            return JumpHeight * (float)Math.Sin(Math.PI * (t - JumpStart) / JumpTime);
        }

        public Capsule WallCapsule(int i)
        {
            WallPlayer p = _setup.Wall[i];
            float j = _kicked ? WallJump(_time) : 0f;
            return new Capsule(new Vector3(p.X, WallLow + j, p.Z), new Vector3(p.X, WallHigh + j, p.Z), WallRadius);
        }

        public void Kick(BallState launch)
        {
            if (_kicked) return;
            if (!Collide.IsFinite(launch.Position) || !Collide.IsFinite(launch.Velocity) || !Collide.IsFinite(launch.Spin))
                launch = new BallState { Position = _setup.BallStart };
            _kicked = true;
            _ball = launch;
            _start = launch.Position;
            _trail.Add(new Vector2(_start.X, _start.Z));
            AddEvent(ShotEventKind.Kick, launch.Velocity.Length());
        }

        public void Advance(float dt)
        {
            if (!_kicked || dt <= 0f) return;
            _acc += Math.Min(dt, 0.1f);
            while (_acc >= Substep)
            {
                _acc -= Substep;
                StepOnce(Substep);
            }
        }

        void StepOnce(float h)
        {
            _time += h;
            _step++;
            KeeperBrain keeper = _setup.Keeper;
            keeper?.Update(_time, h, _ball, _setup.Wind);

            if (_caught)
            {
                _ball = new BallState { Position = keeper.HandsCenter };
                Settle();
                return;
            }

            BallState prev = _ball;
            _ball = BallPhysics.Step(_ball, h, _setup.Wind);
            Ground(h);
            Frame();
            Net(prev);
            Wall();
            KeeperContact(keeper);
            if (!_crossedFront && _step % 4 == 0) _trail.Add(new Vector2(_ball.Position.X, _ball.Position.Z));
            Lines(prev);
            Settle();
        }

        void Ground(float h)
        {
            float r = Pitch.BallRadius;
            if (_ball.Position.Y > r) return;

            Vector3 p = _ball.Position;
            Vector3 v = _ball.Velocity;
            p.Y = r;
            if (v.Y < 0f)
            {
                float impact = -v.Y;
                if (impact > 2.5f) AddEvent(ShotEventKind.Bounce, impact);
                if (impact > 0.9f)
                {
                    v.Y = impact * GroundRestitution;
                    v.X *= 0.9f;
                    v.Z *= 0.9f;
                }
                else
                {
                    v.Y = 0f;
                }
            }
            if (Math.Abs(v.Y) < 0.5f)
            {
                float roll = (float)Math.Exp(-0.8f * h);
                v.X *= roll;
                v.Z *= roll;
                _ball.Spin *= (float)Math.Exp(-4f * h);
            }
            _ball.Position = p;
            _ball.Velocity = v;
        }

        void Frame()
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

                if (Collide.SphereCapsule(_ball.Position, Pitch.BallRadius, cap, out Vector3 n, out float depth))
                {
                    if (!_frameContact[i]) AddEvent(i == 2 ? ShotEventKind.Crossbar : ShotEventKind.Post, _ball.Velocity.Length());
                    _frameContact[i] = true;
                    _report.TouchedPost = true;
                    Collide.Bounce(ref _ball, n, depth, PostRestitution, 0.9f);
                    _ball.Spin *= 0.5f;
                }
                else
                {
                    _frameContact[i] = false;
                }
            }
        }

        void Net(BallState prev)
        {
            float px = Pitch.GoalHalfWidth + Pitch.PostRadius;
            float barY = Pitch.GoalHeight + Pitch.PostRadius;
            float front = Pitch.PostRadius;
            float back = Pitch.NetDepth;
            // Back, left, right and roof netting, each a two-sided rectangle.
            NetPlane(prev, 2, back, 0, -px, px, 1, 0f, barY);
            NetPlane(prev, 0, -px, 2, front, back, 1, 0f, barY);
            NetPlane(prev, 0, px, 2, front, back, 1, 0f, barY);
            NetPlane(prev, 1, barY, 0, -px, px, 2, front, back);
        }

        void NetPlane(BallState prev, int axis, float value, int axisU, float minU, float maxU, int axisV, float minV, float maxV)
        {
            float r = Pitch.BallRadius;
            Vector3 p = _ball.Position;
            float dist = Get(p, axis) - value;
            if (Math.Abs(dist) >= r) return;
            float u = Get(p, axisU);
            float w = Get(p, axisV);
            if (u < minU - r * 0.5f || u > maxU + r * 0.5f || w < minV - r * 0.5f || w > maxV + r * 0.5f) return;

            float before = Get(prev.Position, axis) - value;
            float side = before != 0f ? Math.Sign(before) : (dist != 0f ? Math.Sign(dist) : -1f);
            Vector3 normal = Set(Vector3.Zero, axis, side);
            _ball.Position = Set(p, axis, value + side * r);

            Vector3 v = _ball.Velocity;
            float vn = Vector3.Dot(v, normal);
            if (vn < 0f)
            {
                float speed = v.Length();
                Vector3 tangent = v - normal * vn;
                _ball.Velocity = tangent * 0.35f - normal * vn * 0.08f;
                _ball.Spin *= 0.3f;
                if (!_netHit && speed > 2f)
                {
                    _netHit = true;
                    AddEvent(ShotEventKind.NetHit, speed);
                }
            }
        }

        void Wall()
        {
            bool touching = false;
            for (int i = 0; i < _setup.Wall.Count; i++)
            {
                if (!Collide.SphereCapsule(_ball.Position, Pitch.BallRadius, WallCapsule(i), out Vector3 n, out float depth)) continue;
                touching = true;
                if (!_wallContact) AddEvent(ShotEventKind.WallBlock, _ball.Velocity.Length());
                _report.HitWall = true;
                Collide.Bounce(ref _ball, n, depth, WallRestitution, 0.6f);
                _ball.Spin *= 0.3f;
            }
            _wallContact = touching;
        }

        void KeeperContact(KeeperBrain keeper)
        {
            if (keeper == null) return;
            keeper.GetColliders(out Capsule body, out Capsule arms);
            Vector3 n;
            float depth;
            bool hitBody = Collide.SphereCapsule(_ball.Position, Pitch.BallRadius, body, out n, out depth);
            bool hitArms = !hitBody && Collide.SphereCapsule(_ball.Position, Pitch.BallRadius, arms, out n, out depth);
            if (!hitBody && !hitArms)
            {
                _keeperContact = false;
                return;
            }

            _report.TouchedKeeper = true;
            float speed = _ball.Velocity.Length();
            float catchLimit = hitBody ? KeeperBrain.CatchSpeed : KeeperBrain.ArmCatchSpeed;
            if (!_resolved && !_keeperContact && speed < catchLimit)
            {
                _caught = true;
                keeper.NotifyCatch();
                AddEvent(ShotEventKind.KeeperCatch, speed);
                _ball = new BallState { Position = keeper.HandsCenter };
                ResolveMiss(MissKind.Saved);
                return;
            }

            if (!_keeperContact) AddEvent(ShotEventKind.KeeperParry, speed);
            _keeperContact = true;
            if (hitArms && speed > 28f)
            {
                // Fingertips: takes the edge off a rocket but may not stop it.
                _ball.Position += n * depth;
                _ball.Velocity = _ball.Velocity * 0.75f + n * 2.5f;
            }
            else
            {
                Collide.Bounce(ref _ball, n, depth, 0.3f, 0.5f);
                _ball.Velocity += n * 3f;
            }
            _ball.Spin *= 0.3f;
        }

        void Lines(BallState prev)
        {
            Vector3 a = prev.Position;
            Vector3 b = _ball.Position;

            if (!_crossedFront && a.Z < 0f && b.Z >= 0f)
            {
                _crossedFront = true;
                float u = (0f - a.Z) / Math.Max(b.Z - a.Z, 1e-6f);
                var cross = new Vector2(a.X + (b.X - a.X) * u, a.Y + (b.Y - a.Y) * u);
                _report.Crossing = cross;
                _report.SpeedAtLine = _ball.Velocity.Length();
                _report.CurlBend = Bend(cross.X);
                for (int i = 0; i < _setup.Targets.Count; i++)
                {
                    Target t = _setup.Targets[i];
                    if (Vector2.Distance(cross, new Vector2(t.X, t.Y)) <= t.Radius + Pitch.BallRadius * 0.5f)
                    {
                        _frontTarget = i;
                        break;
                    }
                }
            }

            float gz = GoalLineDepth + Pitch.BallRadius;
            if (_resolved || !(a.Z < gz && b.Z >= gz)) return;

            bool inside = Math.Abs(b.X) <= Pitch.GoalHalfWidth && b.Y <= Pitch.GoalHeight;
            if (inside)
            {
                _report.IsGoal = true;
                _report.Miss = MissKind.None;
                _report.TargetHit = _frontTarget;
                AddEvent(ShotEventKind.Goal, _ball.Velocity.Length());
                Resolve();
            }
            else
            {
                bool wide = Math.Abs(b.X) > Pitch.GoalHalfWidth;
                AddEvent(wide ? ShotEventKind.Wide : ShotEventKind.Over, _ball.Velocity.Length());
                ResolveMiss(wide ? MissKind.Wide : MissKind.Over);
            }
        }

        void Settle()
        {
            if (_resolved) return;
            Vector3 p = _ball.Position;
            bool onGround = p.Y <= Pitch.BallRadius + 0.02f;
            if (onGround && _ball.Velocity.Length() < StopSpeed) ResolveMiss(MissKind.Short);
            else if (p.Z < _start.Z - 6f) ResolveMiss(MissKind.Short);
            else if (Math.Abs(p.X) > 30f || p.Z > 8f) ResolveMiss(MissKind.Wide);
            else if (_time >= TimeLimit) ResolveMiss(MissKind.Short);
        }

        /// <summary>A miss is named by the first thing that stopped it: keeper, then wall, then the woodwork.</summary>
        void ResolveMiss(MissKind fallback)
        {
            MissKind kind = fallback;
            if (_report.TouchedKeeper) kind = MissKind.Saved;
            else if (_report.HitWall) kind = MissKind.Blocked;
            else if (_report.TouchedPost) kind = MissKind.Post;
            _report.IsGoal = false;
            _report.Miss = kind;
            _report.TargetHit = -1;
            Resolve();
        }

        void Resolve()
        {
            _resolved = true;
            _resolvedAt = _time;
        }

        float Bend(float crossX)
        {
            Vector2 s = new Vector2(_start.X, _start.Z);
            Vector2 d = new Vector2(crossX, 0f) - s;
            float len = d.Length();
            if (len < 1e-3f) return 0f;
            float best = 0f;
            foreach (Vector2 p in _trail)
            {
                Vector2 q = p - s;
                float perp = Math.Abs(d.X * q.Y - d.Y * q.X) / len;
                if (perp > best) best = perp;
            }
            return best;
        }

        void AddEvent(ShotEventKind kind, float speed)
        {
            _events.Add(new ShotEvent { Kind = kind, Position = _ball.Position, Speed = speed, Time = _time });
        }

        static float Get(Vector3 v, int axis)
        {
            return axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;
        }

        static Vector3 Set(Vector3 v, int axis, float value)
        {
            if (axis == 0) v.X = value;
            else if (axis == 1) v.Y = value;
            else v.Z = value;
            return v;
        }
    }
}
