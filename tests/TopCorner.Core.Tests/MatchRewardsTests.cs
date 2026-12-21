using NUnit.Framework;
using TopCorner.Core.Match;

namespace TopCorner.Core.Tests
{
    public class MatchRewardsTests
    {
        [TestCase(2, 1, 80)]
        [TestCase(1, 1, 40)]
        [TestCase(0, 0, 30)]
        [TestCase(0, 3, 10)]
        [TestCase(1, 2, 20)]
        public void CoinsForResult(int goalsFor, int goalsAgainst, int expected)
        {
            Assert.That(MatchRewards.Coins(goalsFor, goalsAgainst), Is.EqualTo(expected));
        }

        [Test]
        public void WinningAlwaysPaysMoreThanDrawingWithTheSameGoals()
        {
            for (int g = 1; g < 6; g++)
                Assert.That(MatchRewards.Coins(g, g - 1), Is.GreaterThan(MatchRewards.Coins(g, g)));
        }
    }
}
