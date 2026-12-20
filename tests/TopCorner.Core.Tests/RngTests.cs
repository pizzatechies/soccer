using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class RngTests
    {
        [Test]
        public void SameSeed_SameSequence()
        {
            var a = new Rng(1234);
            var b = new Rng(1234);
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.NextUInt(), b.NextUInt());
        }

        [Test]
        public void ZeroSeed_StillProducesValues()
        {
            var r = new Rng(0);
            Assert.AreNotEqual(0u, r.NextUInt());
        }

        [Test]
        public void Range_StaysInBounds()
        {
            var r = new Rng(7);
            for (int i = 0; i < 10000; i++)
            {
                float f = r.Range(-2f, 3f);
                Assert.That(f, Is.GreaterThanOrEqualTo(-2f).And.LessThan(3f));
                int n = r.Range(2, 5);
                Assert.That(n, Is.GreaterThanOrEqualTo(2).And.LessThan(5));
            }
        }

        [Test]
        public void Gaussian_HasRoughlyUnitSpread()
        {
            var r = new Rng(99);
            double sum = 0, sq = 0;
            const int n = 10000;
            for (int i = 0; i < n; i++) { double g = r.Gaussian(); sum += g; sq += g * g; }
            double mean = sum / n;
            double std = System.Math.Sqrt(sq / n - mean * mean);
            Assert.That(mean, Is.InRange(-0.05, 0.05));
            Assert.That(std, Is.InRange(0.9, 1.1));
        }
    }
}
