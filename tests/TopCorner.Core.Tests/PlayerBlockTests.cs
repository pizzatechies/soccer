using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TopCorner.Core.Match;
using TopCorner.Core.Online;

namespace TopCorner.Core.Tests
{
    public class PlayerBlockTests
    {
        [Test]
        public void Block_AddsOnce_AndIsChecked()
        {
            var save = new SaveData();
            Assert.That(PlayerBlocks.Block(save, "AbC_123-x"), Is.True);
            Assert.That(PlayerBlocks.Block(save, "AbC_123-x"), Is.True);
            Assert.That(PlayerBlocks.Count(save), Is.EqualTo(1));
            Assert.That(PlayerBlocks.IsBlocked(save, "AbC_123-x"), Is.True);
            Assert.That(PlayerBlocks.IsBlocked(save, "someone-else"), Is.False);
            Assert.That(PlayerBlocks.IsBlocked(save, null), Is.False);
        }

        [Test]
        public void Block_RefusesBadIds()
        {
            var save = new SaveData();
            Assert.That(PlayerBlocks.Block(save, ""), Is.False);
            Assert.That(PlayerBlocks.Block(save, "has space"), Is.False);
            Assert.That(PlayerBlocks.Block(save, new string('a', 65)), Is.False);
            Assert.That(PlayerBlocks.Count(save), Is.EqualTo(0));
        }

        [Test]
        public void Block_DropsTheOldestWhenFull()
        {
            var save = new SaveData();
            for (int i = 0; i < PlayerBlocks.MaxBlocked + 5; i++) PlayerBlocks.Block(save, "p" + i);
            Assert.That(PlayerBlocks.Count(save), Is.EqualTo(PlayerBlocks.MaxBlocked));
            Assert.That(PlayerBlocks.IsBlocked(save, "p0"), Is.False);
            Assert.That(PlayerBlocks.IsBlocked(save, "p" + (PlayerBlocks.MaxBlocked + 4)), Is.True);
        }

        [Test]
        public void UnblockAll_Clears()
        {
            var save = new SaveData();
            PlayerBlocks.Block(save, "p1");
            PlayerBlocks.UnblockAll(save);
            Assert.That(PlayerBlocks.Count(save), Is.EqualTo(0));
        }

        [Test]
        public void Sanitize_RepairsTheList()
        {
            var save = new SaveData { blockedPlayers = new List<string> { "ok1", "ok1", "bad id", null, "ok2" } };
            save.Sanitize();
            Assert.That(save.blockedPlayers, Is.EqualTo(new[] { "ok1", "ok2" }));
            var none = new SaveData { blockedPlayers = null };
            none.Sanitize();
            Assert.That(none.blockedPlayers, Is.Empty);
        }

        [Test]
        public void CloudSync_KeepsBlocksFromBothPhones()
        {
            var local = new SaveData { blockedPlayers = new List<string> { "a", "b" } };
            var cloud = new SaveData { blockedPlayers = new List<string> { "b", "c" }, runs = 3 };
            Assert.That(SaveSync.Adopt(local, cloud).blockedPlayers, Is.EquivalentTo(new[] { "a", "b", "c" }));
        }

        [Test]
        public void Hello_CarriesACleanPlayerId()
        {
            byte[] b = HelloMessage.For(Clubs.Home, 1000, "Player_42").ToBytes();
            Assert.That(HelloMessage.FromBytes(b, b.Length).PlayerId, Is.EqualTo("Player_42"));
            byte[] junk = HelloMessage.For(Clubs.Home, 1000, "not an id!").ToBytes();
            Assert.That(HelloMessage.FromBytes(junk, junk.Length).PlayerId, Is.EqualTo(""));
        }

        [Test]
        public void ReportReasons_AreAllKnownToTheService()
        {
            // The moderation service refuses any reason outside its own list.
            string[] service = { "aim snapping", "boosting", "exploiting", "hacking", "smurfing", "unrealistic movement", "collusion with opponent",
                "left the match", "inactive", "sabotage", "spamming", "hate speech", "predatory behavior", "noise disruption", "scamming", "ads",
                "threat", "verbal abuse", "player name" };
            Assert.That(ReportReasons.Labels.Length, Is.EqualTo(ReportReasons.ServiceReasons.Length));
            foreach (string r in ReportReasons.ServiceReasons) Assert.That(service, Does.Contain(r));
            Assert.That(ReportReasons.ServiceReason(-1), Is.Null);
            Assert.That(ReportReasons.ServiceReason(99), Is.Null);
        }
    }
}
