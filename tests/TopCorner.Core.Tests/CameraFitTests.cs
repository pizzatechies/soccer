using System;
using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class CameraFitTests
    {
        [TestCase(0.45f)]
        [TestCase(0.75f)]
        [TestCase(1.78f)]
        [TestCase(2.4f)]
        public void CameraFit_GoalFitsAcrossAspects(float aspect)
        {
            const float halfWidth = 5f;
            foreach (float distance in new[] { 16f, 22f, 32f })
            {
                float fov = CameraFit.VerticalFov(aspect, halfWidth, distance);
                Assert.That(fov, Is.InRange(CameraFit.MinFov, CameraFit.MaxFov));
                double vHalf = fov * Math.PI / 360.0;
                double shownHalfWidth = Math.Tan(vHalf) * aspect * distance;
                if (fov < CameraFit.MaxFov) Assert.That(shownHalfWidth, Is.GreaterThanOrEqualTo(halfWidth - 0.01));
            }
        }

        [Test]
        public void CameraFit_PortraitNeedsWiderFovThanLandscape()
        {
            Assert.That(CameraFit.VerticalFov(0.5f, 5f, 18f), Is.GreaterThan(CameraFit.VerticalFov(1.78f, 5f, 18f)));
        }

        [Test]
        public void CameraFit_BadInputGivesDefault()
        {
            Assert.That(CameraFit.VerticalFov(0f, 5f, 18f), Is.InRange(CameraFit.MinFov, CameraFit.MaxFov));
            Assert.That(CameraFit.VerticalFov(float.NaN, 5f, 18f), Is.InRange(CameraFit.MinFov, CameraFit.MaxFov));
        }
    }
}
