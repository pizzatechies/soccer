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
            [TestCase(0.45f)]
        [TestCase(0.75f)]
        [TestCase(1.78f)]
        [TestCase(2.4f)]
        public void CameraFit_AimFovShowsGoalAndBall(float aspect)
        {
            const float halfWidth = 6.26f;
            foreach (float distance in new[] { 16f, 22f, 32f })
            {
                foreach (float span in new[] { 15f, 23f })
                {
                    float fov = CameraFit.AimFov(aspect, halfWidth, distance, span);
                    Assert.That(fov, Is.InRange(CameraFit.AimMinFov, CameraFit.MaxFov));
                    if (fov >= CameraFit.MaxFov) continue;
                    double shownHalfWidth = Math.Tan(fov * Math.PI / 360.0) * aspect * distance;
                    Assert.That(shownHalfWidth, Is.GreaterThanOrEqualTo(halfWidth - 0.01));
                    Assert.That(fov, Is.GreaterThanOrEqualTo(span * CameraFit.SpanToFov - 0.01f));
                }
            }
        }

        [Test]
        public void CameraFit_AimFovIsTighterThanGeneralFloorInLandscape()
        {
            Assert.That(CameraFit.AimFov(1.78f, 6.26f, 28.3f, 15.4f), Is.LessThan(CameraFit.MinFov));
        }

        [Test]
        public void CameraFit_AimFovLeavesPortraitAlone()
        {
            Assert.That(CameraFit.AimFov(0.5625f, 6.26f, 18.7f, 23.1f), Is.EqualTo(CameraFit.VerticalFov(0.5625f, 6.26f, 18.7f)).Within(0.01f));
        }

        [Test]
        public void CameraFit_AimFovBadInputStaysInRange()
        {
            Assert.That(CameraFit.AimFov(0f, 6.26f, 20f, 15f), Is.InRange(CameraFit.AimMinFov, CameraFit.MaxFov));
            Assert.That(CameraFit.AimFov(1.78f, 6.26f, 20f, float.NaN), Is.InRange(CameraFit.AimMinFov, CameraFit.MaxFov));
            Assert.That(CameraFit.AimFov(1.78f, 6.26f, 20f, float.PositiveInfinity), Is.InRange(CameraFit.AimMinFov, CameraFit.MaxFov));
        }
    }
}
