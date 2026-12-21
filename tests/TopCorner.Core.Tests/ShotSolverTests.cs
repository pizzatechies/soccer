using System;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class ShotSolverTests
    {
        /// <summary>Flies the launch (no ground, no wind) and returns where it crosses z = 0, and its x at z = zProbe.</summary>
        static Vector2 Cross(BallState s, float zProbe, out float xAtProbe)
        {
            xAtProbe = float.NaN;
            const float dt = 1f / 480f;
            for (int i = 0; i < 480 * 4; i++)
            {
                BallState n = BallPhysics.Step(s, dt, Vector3.Zero);
                if (float.IsNaN(xAtProbe) && n.Position.Z >= zProbe) xAtProbe = n.Position.X;
                if (n.Position.Z >= 0f)
                {
                    float u = (0f - s.Position.Z) / (n.Position.Z - s.Position.Z);
                    return new Vector2(s.Position.X + (n.Position.X - s.Position.X) * u, s.Position.Y + (n.Position.Y - s.Position.Y) * u);
                }
                s = n;
            }
            return new Vector2(float.NaN, float.NaN);
        }

        static readonly Vector3 Spot = new Vector3(0f, Pitch.BallRadius, -20f);

        [Test]
        public void SpeedFor_MapsPowerToFifteenToThirtyTwo()
        {
            Assert.That(ShotSolver.SpeedFor(0f), Is.EqualTo(15f));
            Assert.That(ShotSolver.SpeedFor(1f), Is.EqualTo(32f));
            Assert.That(ShotSolver.SpeedFor(2f), Is.EqualTo(32f));
            Assert.That(ShotSolver.SpeedFor(-1f), Is.EqualTo(15f));
        }

        [TestCase(0f, 1.2f, 25f)]
        [TestCase(3.2f, 2.1f, 30f)]
        [TestCase(-3.3f, 0.3f, 18f)]
        public void Solve_StraightShot_LandsOnTarget(float x, float y, float speed)
        {
            var launch = ShotSolver.Solve(Spot, new Vector3(x, y, 0f), speed, 0f);
            Assert.That(launch.Velocity.Length(), Is.EqualTo(speed).Within(0.01f));
            float probe;
            Vector2 c = Cross(launch, -10f, out probe);
            Assert.That(c.X, Is.EqualTo(x).Within(0.15f));
            Assert.That(c.Y, Is.EqualTo(y).Within(0.15f));
        }

        [Test]
        public void Solve_CurledShot_LandsOnTarget_AndBulgesRight()
        {
            var target = new Vector3(2f, 1.5f, 0f);
            var launch = ShotSolver.Solve(Spot, target, 25f, 1f);
            float xMid;
            Vector2 c = Cross(launch, -10f, out xMid);
            Assert.That(c.X, Is.EqualTo(target.X).Within(0.15f));
            Assert.That(c.Y, Is.EqualTo(target.Y).Within(0.15f));
            float chordXMid = (Spot.X + target.X) * 0.5f;
            Assert.That(xMid - chordXMid, Is.GreaterThan(0.5f), "a right-curl shot should travel right of the straight line");
            Assert.That(launch.Spin.Y, Is.LessThan(0f));
        }

        [Test]
        public void Solve_UnreachableTarget_ReturnsFiniteLaunch()
        {
            var launch = ShotSolver.Solve(new Vector3(0, Pitch.BallRadius, -35f), new Vector3(10f, 6f, 0f), 15f, -1f);
            Assert.IsTrue(IsFinite(launch.Velocity) && IsFinite(launch.Spin) && IsFinite(launch.Position));
            Assert.That(launch.Velocity.Length(), Is.EqualTo(15f).Within(0.01f));
        }

        [Test]
        public void ClampTarget_KeepsAimInRange()
        {
            Assert.That(ShotSolver.ClampTarget(new Vector3(100f, -5f, 3f)), Is.EqualTo(new Vector3(10f, Pitch.BallRadius, 0f)));
            Assert.That(ShotSolver.ClampTarget(new Vector3(-100f, 50f, 0f)), Is.EqualTo(new Vector3(-10f, 6f, 0f)));
            Assert.That(ShotSolver.ClampTarget(new Vector3(float.NaN, 1f, 0f)), Is.EqualTo(new Vector3(0f, 1.2f, 0f)));
            Assert.That(ShotSolver.ClampTarget(new Vector3(float.PositiveInfinity, 1f, 0f)), Is.EqualTo(new Vector3(0f, 1.2f, 0f)));
        }

        static bool IsFinite(Vector3 v)
        {
            return !(float.IsNaN(v.X) || float.IsNaN(v.Y) || float.IsNaN(v.Z) || float.IsInfinity(v.X) || float.IsInfinity(v.Y) || float.IsInfinity(v.Z));
        }
    }
}
