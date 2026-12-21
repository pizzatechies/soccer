using System;
using System.Numerics;

namespace TopCorner.Core
{
    /// <summary>
    /// The keeper's body in the goal plane: hip X, hip lift above standing height, roll (0 = upright,
    /// + = leaning toward +x) and how far into a dive his arms are (0 = ready, 1 = stretched overhead).
    /// </summary>
    public struct KeeperPose
    {
        public float X;
        public float Lift;
        public float Roll;
        public float Dive01;
    }

    /// <summary>
    /// A goalkeeper who reacts after a delay, reads the ball's path (curl and wind only as well as his
    /// skill allows, plus a misread that fades as the ball arrives) and moves his body within limits.
    /// </summary>
    public sealed class KeeperBrain
    {
        public const float HipHeight = 1.0f;
        public const float BodyRadius = 0.24f;
        public const float ArmRadius = 0.1f;
        /// <summary>Shots slower than this into his body are caught.</summary>
        public const float CatchSpeed = 22f;
        /// <summary>Shots slower than this into his hands are caught.</summary>
        public const float ArmCatchSpeed = 14f;
        public const float MaxRoll = 1.45f;
        public const float RollRate = 7f;
        public const float LiftRate = 3.5f;
        public const float DiveRate = 5f;
        const float PredictEvery = 1f / 30f;
        const float PredictStep = 1f / 240f;

        readonly KeeperSkill _skill;
        readonly Rng _rng;
        KeeperPose _pose;
        Vector2 _aim;
        bool _reacting;
        float _errX;
        float _errY;
        float _sincePredict;

        public KeeperBrain(KeeperSkill skill, float homeX, Rng rng)
        {
            _skill = skill;
            _rng = rng ?? new Rng(1);
            HomeX = homeX;
            _pose.X = homeX;
            _aim = new Vector2(homeX, HipHeight);
        }

        public float HomeX { get; }
        public KeeperSkill Skill => _skill;
        public KeeperPose Pose => _pose;
        /// <summary>Where he currently thinks the ball will cross his line (x, y).</summary>
        public Vector2 Aim => _aim;
        public bool Reacting => _reacting;
        public bool Caught { get; private set; }

        public Vector3 Hip => new Vector3(_pose.X, HipHeight + _pose.Lift, Pitch.KeeperLineZ);

        /// <summary>Where a caught ball sits: in front of his chest.</summary>
        public Vector3 HandsCenter => ToWorld(0f, 0.4f) + new Vector3(0f, 0f, -0.3f);

        public void NotifyCatch()
        {
            Caught = true;
        }

        public void Update(float timeSinceKick, float dt, BallState ball, Vector3 wind)
        {
            if (Caught || timeSinceKick < _skill.Reaction) return;

            if (!_reacting)
            {
                _reacting = true;
                _errX = _rng.Gaussian() * _skill.ErrorStd;
                _errY = _rng.Gaussian() * _skill.ErrorStd * 0.5f;
                _sincePredict = PredictEvery;
            }

            _sincePredict += dt;
            if (_sincePredict >= PredictEvery)
            {
                _sincePredict = 0f;
                Predict(ball, wind);
            }

            Move(dt);
        }

        public void GetColliders(out Capsule body, out Capsule arms)
        {
            body = new Capsule(ToWorld(0f, -0.9f), ToWorld(0f, 0.65f), BodyRadius);
            float d = _pose.Dive01;
            Vector2 a = Vector2.Lerp(new Vector2(-0.75f, 0.35f), new Vector2(0f, 0.5f), d);
            Vector2 b = Vector2.Lerp(new Vector2(0.75f, 0.35f), new Vector2(0f, 1.25f), d);
            arms = new Capsule(ToWorld(a.X, a.Y), ToWorld(b.X, b.Y), ArmRadius);
        }

        /// <summary>Hip-local (x right, y up) to world, rotated by the roll.</summary>
        public Vector3 ToWorld(float lx, float ly)
        {
            float c = (float)Math.Cos(_pose.Roll);
            float s = (float)Math.Sin(_pose.Roll);
            return Hip + new Vector3(lx * c + ly * s, -lx * s + ly * c, 0f);
        }

        void Predict(BallState ball, Vector3 wind)
        {
            if (ball.Position.Z >= Pitch.KeeperLineZ || ball.Velocity.Z <= 0.5f) return;

            BallState s = ball;
            s.Spin *= _skill.CurlRead;
            Vector3 w = wind * _skill.CurlRead;
            float r = Pitch.BallRadius;
            float t = 0f;
            Vector2 hit = new Vector2(s.Position.X, s.Position.Y);
            for (int i = 0; i < 240 * 3; i++)
            {
                BallState n = BallPhysics.Step(s, PredictStep, w);
                if (n.Position.Y < r && n.Velocity.Y < 0f)
                {
                    n.Position = new Vector3(n.Position.X, r, n.Position.Z);
                    n.Velocity = new Vector3(n.Velocity.X, -n.Velocity.Y * 0.55f, n.Velocity.Z);
                }
                t += PredictStep;
                if (n.Position.Z >= Pitch.KeeperLineZ)
                {
                    float u = (Pitch.KeeperLineZ - s.Position.Z) / Math.Max(n.Position.Z - s.Position.Z, 1e-6f);
                    hit = new Vector2(s.Position.X + (n.Position.X - s.Position.X) * u, s.Position.Y + (n.Position.Y - s.Position.Y) * u);
                    break;
                }
                if (n.Velocity.Z <= 0.1f) break;
                s = n;
                hit = new Vector2(s.Position.X, s.Position.Y);
            }

            float fade = Collide.Clamp(t / 0.6f, 0f, 1f);
            _aim = new Vector2(hit.X + _errX * fade, Collide.Clamp(hit.Y + _errY * fade, 0.15f, 2.9f));
        }

        void Move(float dt)
        {
            Vector2 aim = _aim;
            bool dive = Math.Abs(aim.X - _pose.X) > 0.45f || aim.Y > 2.0f || aim.Y < 0.35f;

            float lo = HomeX - _skill.SlideMax;
            float hi = HomeX + _skill.SlideMax;
            float hipTargetX = Collide.Clamp(aim.X, lo, hi);

            float liftTarget = 0f;
            if (aim.Y > 1.7f) liftTarget = Collide.Clamp(aim.Y - 1.75f, 0f, _skill.JumpReach);
            else if (dive && aim.Y < 0.6f) liftTarget = -0.55f;
            else if (dive) liftTarget = -0.2f;

            _pose.X = Collide.Clamp(MoveTowards(_pose.X, hipTargetX, _skill.DiveSpeed * dt), lo, hi);
            float liftRate = liftTarget < _pose.Lift ? LiftRate * 1.3f : LiftRate;
            _pose.Lift = MoveTowards(_pose.Lift, liftTarget, liftRate * dt);

            float rollTarget = 0f;
            if (dive)
            {
                Vector3 hip = Hip;
                rollTarget = Collide.Clamp((float)Math.Atan2(aim.X - hip.X, aim.Y - hip.Y), -MaxRoll, MaxRoll);
            }
            _pose.Roll = Collide.Clamp(MoveTowards(_pose.Roll, rollTarget, RollRate * dt), -MaxRoll, MaxRoll);
            _pose.Dive01 = MoveTowards(_pose.Dive01, dive ? 1f : 0f, DiveRate * dt);
        }

        static float MoveTowards(float from, float to, float step)
        {
            if (Math.Abs(to - from) <= step) return to;
            return from + Math.Sign(to - from) * step;
        }
    }
}
