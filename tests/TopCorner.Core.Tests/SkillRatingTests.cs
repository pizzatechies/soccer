using NUnit.Framework;
using TopCorner.Core.Online;

namespace TopCorner.Core.Tests
{
    public class SkillRatingTests
    {
        [Test]
        public void EvenPlayers_WinGainsWhatLossLoses()
        {
            Assert.That(SkillRating.Expected(1000, 1000), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(SkillRating.Change(1000, 1000, 1f, 50), Is.EqualTo(12));
            Assert.That(SkillRating.Change(1000, 1000, 0f, 50), Is.EqualTo(-12));
            Assert.That(SkillRating.Change(1000, 1000, 0.5f, 50), Is.EqualTo(0));
        }

        [Test]
        public void BeatingAStrongerPlayer_EarnsMore()
        {
            int upset = SkillRating.Change(1000, 1400, 1f, 50);
            int expected = SkillRating.Change(1400, 1000, 1f, 50);
            Assert.That(upset, Is.GreaterThan(20));
            Assert.That(expected, Is.LessThan(4));
            Assert.That(SkillRating.Change(1000, 1400, 1f, 50) + SkillRating.Change(1400, 1000, 0f, 50), Is.EqualTo(0).Within(1), "the points move from one player to the other");
        }

        [Test]
        public void NewPlayers_MoveFaster()
        {
            Assert.That(SkillRating.Change(1000, 1000, 1f, 0), Is.EqualTo(20));
            Assert.That(SkillRating.Change(1000, 1000, 1f, SkillRating.Placement), Is.EqualTo(12));
        }

        [Test]
        public void Rating_StaysInRange()
        {
            Assert.That(SkillRating.Change(SkillRating.Max, 100, 1f, 0), Is.EqualTo(0));
            Assert.That(SkillRating.Change(SkillRating.Min, 3000, 0f, 0), Is.EqualTo(0));
        }

        [Test]
        public void Window_WidensWithTime()
        {
            Assert.That(SkillRating.Window(0f), Is.EqualTo(100));
            Assert.That(SkillRating.Window(20f), Is.EqualTo(200));
            Assert.That(SkillRating.Window(45f), Is.EqualTo(400));
            Assert.That(SkillRating.Window(90f), Is.EqualTo(int.MaxValue));
            Assert.That(SkillRating.InWindow(1000, 1150, 100), Is.False);
            Assert.That(SkillRating.InWindow(1000, 1150, 200), Is.True);
            Assert.That(SkillRating.InWindow(1000, 2900, int.MaxValue), Is.True);
        }

        [Test]
        public void UnfinishedMatch_CountsAsALoss()
        {
            var save = new SaveData();
            SkillRating.Begin(save, 1000);
            Assert.That(save.pendingRatingOpponent, Is.EqualTo(1000));
            // The app was closed mid-match; next time it opens:
            save.Sanitize();
            int delta = SkillRating.SettlePending(save);
            Assert.That(delta, Is.EqualTo(-20));
            Assert.That(save.onlineRating, Is.EqualTo(980));
            Assert.That(save.onlineGames, Is.EqualTo(1));
            Assert.That(SkillRating.SettlePending(save), Is.EqualTo(0), "only once");
        }

        [Test]
        public void FinishedMatch_SettlesWithTheResult()
        {
            var save = new SaveData();
            SkillRating.Begin(save, 1000);
            Assert.That(SkillRating.Settle(save, SkillRating.Score(3, 1)), Is.EqualTo(20));
            Assert.That(save.onlineRating, Is.EqualTo(1020));
            Assert.That(save.pendingRatingOpponent, Is.EqualTo(0));
        }

        [Test]
        public void Sanitize_RepairsRatings()
        {
            var save = new SaveData { onlineRating = 0, onlineGames = -3, pendingRatingOpponent = 99999 };
            save.Sanitize();
            Assert.That(save.onlineRating, Is.EqualTo(SkillRating.Start));
            Assert.That(save.onlineGames, Is.EqualTo(0));
            Assert.That(save.pendingRatingOpponent, Is.EqualTo(SkillRating.Max));
            var huge = new SaveData { onlineRating = 50000 };
            huge.Sanitize();
            Assert.That(huge.onlineRating, Is.EqualTo(SkillRating.Max));
        }
    }
}
