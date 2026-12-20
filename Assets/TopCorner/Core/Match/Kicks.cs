using System;
using System.Numerics;

namespace TopCorner.Core.Match
{
    /// <summary>Launch velocities for passes, lofted balls and shots.</summary>
    public static class Kicks
    {
        public const float MaxPassSpeed = 30f;
        const float TableTop = 40f;

        // Rolling from TableTop m/s: _speed[i] is the speed after rolling _dist[i] metres.
        static float[] _speed;
        static float[] _dist;

        static void BuildTable()
        {
            if (_speed != null) return;
            var ball = new MatchBall { State = new BallState { Position = new Vector3(0f, Pitch.BallRadius, MatchField.HalfwayZ), Velocity = new Vector3(TableTop, 0f, 0f) } };
            var speeds = new System.Collections.Generic.List<float>();
            var dists = new System.Collections.Generic.List<float>();
            float x0 = ball.State.Position.X;
            for (int i = 0; i < 240 * 60; i++)
            {
                float v = ball.State.Velocity.Length();
                speeds.Add(v);
                dists.Add(ball.State.Position.X - x0);
                if (v < 0.02f) break;
                ball.Step(MatchBall.Substep, null);
            }
            _speed = speeds.ToArray();
            _dist = dists.ToArray();
        }

        /// <summary>Distance a ball rolls while slowing from speed `from` to speed `to`.</summary>
        public static float RollDistance(float from, float to)
        {
            BuildTable();
            return DistAt(to) - DistAt(from);
        }

        static float DistAt(float speed)
        {
            // _speed falls monotonically; find where it crosses `speed`.
            if (speed >= _speed[0]) return 0f;
            int lo = 0, hi = _speed.Length - 1;
            if (speed <= _speed[hi]) return _dist[hi];
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (_speed[mid] > speed) lo = mid; else hi = mid;
            }
            float t = (_speed[lo] - speed) / Math.Max(1e-6f, _speed[lo] - _speed[hi]);
            return _dist[lo] + (_dist[hi] - _dist[lo]) * t;
        }

        /// <summary>The speed to roll a ball so it is still moving at arriveSpeed after `distance` metres.</summary>
        public static float GroundSpeed(float distance, float arriveSpeed)
        {
            BuildTable();
            if (!(distance > 0f)) return Math.Max(0f, arriveSpeed);
            float need = DistAt(Math.Max(0f, arriveSpeed)) - distance;
            if (need <= 0f) return MaxPassSpeed;
            // Find the speed whose distance mark is `need`.
            int lo = 0, hi = _dist.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (_dist[mid] < need) lo = mid; else hi = mid;
            }
            float t = (need - _dist[lo]) / Math.Max(1e-6f, _dist[hi] - _dist[lo]);
            float v = _speed[lo] + (_speed[hi] - _speed[lo]) * t;
            return Math.Min(MaxPassSpeed, v);
        }

        /// <summary>Velocity that carries the ball from `from` to `to` in about flightTime seconds, allowing for drag.</summary>
        public static Vector3 Lofted(Vector3 from, Vector3 to, float flightTime)
        {
            float T = Math.Max(0.3f, flightTime);
            Vector3 v = (to - from) / T + new Vector3(0f, 0.5f * BallPhysics.Gravity * T, 0f);
            for (int iter = 0; iter < 5; iter++)
            {
                var s = new BallState { Position = from, Velocity = v };
                int steps = (int)Math.Round(T / MatchBall.Substep);
                for (int i = 0; i < steps; i++) s = BallPhysics.Step(s, MatchBall.Substep, Vector3.Zero);
                Vector3 err = to - s.Position;
                v += err / T;
            }
            float speed = v.Length();
            if (speed > 34f) v *= 34f / speed;
            return v;
        }

        /// <summary>A shot at the goal at `end`, aimed at (aimX, aimY) on its goal line, with ShotSolver's power and curl.</summary>
        public static BallState Shot(Vector3 from, int end, float aimX, float aimY, float power01, float curl)
        {
            Vector3 local = MatchField.ToEnd(from, end);
            float speed = ShotSolver.SpeedFor(power01);
            BallState s = ShotSolver.Solve(local, new Vector3(aimX, aimY, 0f), speed, curl);
            return MatchField.ToEnd(s, end);
        }
    }
}
