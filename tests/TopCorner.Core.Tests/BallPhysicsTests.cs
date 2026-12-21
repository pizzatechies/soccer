using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class BallPhysicsTests
    {
        static BallState Fly(BallState s, float seconds, Vector3 wind)
        {
            const float dt = 1f / 480f;
            int n = (int)(seconds / dt);
            for (int i = 0; i < n; i++) s = BallPhysics.Step(s, dt, wind);
            return s;
        }

        [Test]
        public void NoSpin_FallsUnderGravity()
        {
            var s = new BallState { Position = new Vector3(0, 10, 0) };
            s = Fly(s, 1f, Vector3.Zero);
            // Air drag makes the drop a little shorter than in a vacuum (4.905 m).
            Assert.That(10f - s.Position.Y, Is.InRange(4.5f, 4.905f));
            Assert.That(s.Velocity.Y, Is.InRange(-9.81f, -8.8f));
        }

        [Test]
        public void Drag_SlowsTheBall()
        {
            var s = new BallState { Position = new Vector3(0, 50, 0), Velocity = new Vector3(0, 0, 30) };
            s = Fly(s, 1f, Vector3.Zero);
            Assert.That(s.Velocity.Z, Is.LessThan(25f));
            Assert.That(s.Velocity.Z, Is.GreaterThan(15f));
        }

        [Test]
        public void NegativeYSpin_CurlsTowardMinusX_WhenMovingPlusZ()
        {
            var s = new BallState
            {
                Position = new Vector3(0, 50, 0),
                Velocity = new Vector3(0, 0, 25),
                Spin = new Vector3(0, -BallPhysics.MaxSpin, 0),
            };
            s = Fly(s, 0.8f, Vector3.Zero);
            Assert.That(s.Position.X, Is.LessThan(-2f), "a full-spin curler should bend a couple of metres in under a second");
            Assert.That(s.Position.X, Is.GreaterThan(-8f));
        }

        [Test]
        public void Wind_DriftsBallDownwind()
        {
            var s = new BallState { Position = new Vector3(0, 50, 0), Velocity = new Vector3(0, 0, 25) };
            s = Fly(s, 1f, new Vector3(5, 0, 0));
            Assert.That(s.Position.X, Is.GreaterThan(0.3f));
        }

        [Test]
        public void Spin_Decays()
        {
            var s = new BallState { Position = new Vector3(0, 50, 0), Spin = new Vector3(0, 40, 0) };
            s = Fly(s, 2f, Vector3.Zero);
            Assert.That(s.Spin.Y, Is.LessThan(40f * 0.7f));
            Assert.That(s.Spin.Y, Is.GreaterThan(0f));
        }
    }
}
