using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class SwipeReaderTests
    {
        const float H = 1000f; // screen height in pixels

        static List<SwipeSample> Line(Vector2 from, Vector2 to, float seconds, int n = 12, float bulge = 0f)
        {
            var list = new List<SwipeSample>();
            Vector2 dir = Vector2.Normalize(to - from);
            Vector2 right = new Vector2(dir.Y, -dir.X);
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                Vector2 p = Vector2.Lerp(from, to, u) + right * (bulge * 4f * u * (1f - u));
                list.Add(new SwipeSample { Position = p, Time = u * seconds });
            }
            return list;
        }

        [Test]
        public void Read_RejectsTapsAndDownwardDrags()
        {
            SwipeShot shot;
            Assert.IsFalse(SwipeReader.Read(Line(new Vector2(500, 200), new Vector2(505, 220), 0.1f), H, out shot), "tap");
            Assert.IsFalse(SwipeReader.Read(Line(new Vector2(500, 600), new Vector2(500, 200), 0.2f), H, out shot), "downward");
            Assert.IsFalse(SwipeReader.Read(Line(new Vector2(200, 300), new Vector2(800, 320), 0.2f), H, out shot), "sideways");
            Assert.IsFalse(SwipeReader.Read(new List<SwipeSample>(), H, out shot), "empty");
            Assert.IsFalse(SwipeReader.Read(new List<SwipeSample> { new SwipeSample { Position = new Vector2(1, 1) } }, H, out shot), "single");
        }

        [Test]
        public void Read_FastFlickIsFullPower_SlowDragIsWeak()
        {
            SwipeShot fast, slow;
            Assert.IsTrue(SwipeReader.Read(Line(new Vector2(500, 150), new Vector2(520, 750), 0.15f), H, out fast));
            Assert.That(fast.Power01, Is.EqualTo(1f).Within(0.001f));
            Assert.IsTrue(SwipeReader.Read(Line(new Vector2(500, 150), new Vector2(520, 450), 0.9f), H, out slow));
            Assert.That(slow.Power01, Is.LessThan(0.15f));
            Assert.That(fast.End, Is.EqualTo(new Vector2(520, 750)));
        }

        [Test]
        public void Read_RightBulge_IsPositiveCurl_StraightIsZero()
        {
            SwipeShot right, left, straight;
            Assert.IsTrue(SwipeReader.Read(Line(new Vector2(500, 150), new Vector2(500, 750), 0.25f, 16, 150f), H, out right));
            Assert.IsTrue(SwipeReader.Read(Line(new Vector2(500, 150), new Vector2(500, 750), 0.25f, 16, -150f), H, out left));
            Assert.IsTrue(SwipeReader.Read(Line(new Vector2(500, 150), new Vector2(560, 750), 0.25f, 16, 5f), H, out straight));
            Assert.That(right.Curl, Is.GreaterThan(0.5f));
            Assert.That(left.Curl, Is.LessThan(-0.5f));
            Assert.That(straight.Curl, Is.EqualTo(0f));
            Assert.That(right.Curl, Is.LessThanOrEqualTo(1f));
        }

        [Test]
        public void Read_PauseThenFlick_UsesTheFlickSpeed()
        {
            var s = new List<SwipeSample>();
            for (int i = 0; i < 10; i++) s.Add(new SwipeSample { Position = new Vector2(500, 150), Time = i * 0.05f });
            s.AddRange(Line(new Vector2(500, 150), new Vector2(510, 700), 0.15f));
            for (int i = 10; i < s.Count; i++) s[i] = new SwipeSample { Position = s[i].Position, Time = s[i].Time + 0.5f };
            SwipeShot shot;
            Assert.IsTrue(SwipeReader.Read(s, H, out shot));
            Assert.That(shot.Power01, Is.GreaterThan(0.8f));
        }
    }
}
