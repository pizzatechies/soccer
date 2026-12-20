using NUnit.Framework;
using TopCorner.Core.Online;

namespace TopCorner.Core.Tests
{
    public class RegionTests
    {
        static readonly string[] Ids = { "europe-west4", "us-east1", "asia-northeast1" };

        [Test]
        public void Clean_KeepsRegionIdsAndDropsJunk()
        {
            Assert.That(Regions.Clean(" Europe-West4 "), Is.EqualTo("europe-west4"));
            Assert.That(Regions.Clean(null), Is.EqualTo(Regions.Auto));
            Assert.That(Regions.Clean("eu west"), Is.EqualTo(Regions.Auto));
            Assert.That(Regions.Clean("x\"; drop"), Is.EqualTo(Regions.Auto));
            Assert.That(Regions.Clean(new string('a', 41)), Is.EqualTo(Regions.Auto));
        }

        [Test]
        public void Room_UsesTheChoiceThenTheClosest()
        {
            Assert.That(Regions.RoomRegion("us-east1", "europe-west4"), Is.EqualTo("us-east1"));
            Assert.That(Regions.RoomRegion(Regions.Auto, "europe-west4"), Is.EqualTo("europe-west4"));
            Assert.That(Regions.RoomRegion(Regions.Auto, null), Is.Null, "the service decides");
        }

        [Test]
        public void Search_AutoWidensAfterAMinute_AChoiceNeverDoes()
        {
            Assert.That(Regions.SearchRegion(Regions.Auto, "europe-west4", 10f), Is.EqualTo("europe-west4"));
            Assert.That(Regions.SearchRegion(Regions.Auto, "europe-west4", 61f), Is.Null);
            Assert.That(Regions.SearchRegion(Regions.Auto, null, 0f), Is.Null);
            Assert.That(Regions.SearchRegion("us-east1", "europe-west4", 500f), Is.EqualTo("us-east1"));
        }

        [Test]
        public void Next_CyclesThroughAutoAndEveryRegion()
        {
            string r = Regions.Auto;
            var seen = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 4; i++)
            {
                r = Regions.Next(r, Ids);
                seen.Add(r);
            }
            Assert.That(seen, Is.EqualTo(new[] { "europe-west4", "us-east1", "asia-northeast1", Regions.Auto }));
            Assert.That(Regions.Next("gone-region", Ids), Is.EqualTo(Regions.Auto));
            Assert.That(Regions.Next(Regions.Auto, new string[0]), Is.EqualTo(Regions.Auto));
        }

        [Test]
        public void Save_CleansTheRegion_AndSyncKeepsThisPhones()
        {
            var save = new SaveData { onlineRegion = "Not A Region!" };
            save.Sanitize();
            Assert.That(save.onlineRegion, Is.EqualTo(Regions.Auto));
            var local = new SaveData { onlineRegion = "us-east1" };
            var cloud = new SaveData { onlineRegion = "europe-west4", runs = 5 };
            Assert.That(SaveSync.Adopt(local, cloud).onlineRegion, Is.EqualTo("us-east1"));
        }
    }
}
