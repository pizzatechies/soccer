using NUnit.Framework;
using TopCorner.Core.Career;
using TopCorner.Core.Online;

namespace TopCorner.Core.Tests
{
    public class SaveSyncTests
    {
        static SaveData Played(long at, int coins = 100) => new SaveData { runs = 3, best = 12, coins = coins, updatedAt = at };

        [Test]
        public void TheNewerSaveWins()
        {
            Assert.That(SaveSync.Pick(Played(10), Played(20)), Is.EqualTo(SaveSync.Choice.TakeCloud));
            Assert.That(SaveSync.Pick(Played(20), Played(10)), Is.EqualTo(SaveSync.Choice.KeepLocal));
            Assert.That(SaveSync.Pick(Played(10), Played(10)), Is.EqualTo(SaveSync.Choice.KeepLocal));
        }

        [Test]
        public void AFreshInstallTakesTheCloudEvenIfNewer()
        {
            var fresh = new SaveData { updatedAt = 999 };
            Assert.That(SaveSync.IsFresh(fresh), Is.True);
            Assert.That(SaveSync.Pick(fresh, Played(1)), Is.EqualTo(SaveSync.Choice.TakeCloud));
        }

        [Test]
        public void AnEmptyCloudSaveNeverReplacesProgress()
        {
            Assert.That(SaveSync.Pick(Played(1), new SaveData { updatedAt = 999 }), Is.EqualTo(SaveSync.Choice.KeepLocal));
            Assert.That(SaveSync.Pick(Played(1), null), Is.EqualTo(SaveSync.Choice.KeepLocal));
        }

        [Test]
        public void ACareerCountsAsProgress()
        {
            var s = new SaveData { career = CareerRules.New(4) };
            Assert.That(SaveSync.IsFresh(s), Is.False);
        }

        [Test]
        public void AdoptingKeepsThisDevicesSettings()
        {
            var local = new SaveData { muted = true, teamDataUrl = "https://example.com/t.json", teamDataChecked = 5 };
            var cloud = Played(20, coins: 700);
            cloud.coins = -5;
            SaveData result = SaveSync.Adopt(local, cloud);
            Assert.That(result.muted, Is.True);
            Assert.That(result.teamDataUrl, Is.EqualTo("https://example.com/t.json"));
            Assert.That(result.coins, Is.EqualTo(0), "the cloud save is sanitized too");
            Assert.That(result.best, Is.EqualTo(12));
        }
    }
}
