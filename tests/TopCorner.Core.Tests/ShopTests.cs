using NUnit.Framework;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    public class ShopTests
    {
        [Test]
        public void Catalog_HasFreeDefaultAndRisingPrices()
        {
            Assert.AreEqual(8, BallCatalog.All.Count);
            Assert.AreEqual(BallCatalog.DefaultId, BallCatalog.All[0].Id);
            Assert.AreEqual(0, BallCatalog.All[0].Price);
            for (int i = 1; i < BallCatalog.All.Count; i++)
                Assert.That(BallCatalog.All[i].Price, Is.GreaterThan(BallCatalog.All[i - 1].Price));
            Assert.AreEqual("classic", BallCatalog.Get("nope").Id);
            Assert.AreEqual("gold", BallCatalog.Get("gold").Id);
        }

        [Test]
        public void TryBuy_NeedsCoins_AndOwnsOnce()
        {
            var d = new SaveData { coins = 200 };
            Assert.IsFalse(Shop.TryBuy(d, "sunset"), "300 coins needed");
            Assert.AreEqual(200, d.coins);
            Assert.IsTrue(Shop.TryBuy(d, "midnight"));
            Assert.AreEqual(50, d.coins);
            CollectionAssert.Contains(d.owned, "midnight");
            d.coins = 1000;
            Assert.IsFalse(Shop.TryBuy(d, "midnight"), "already owned");
            Assert.AreEqual(1000, d.coins);
            Assert.IsFalse(Shop.TryBuy(d, "bogus"));
        }

        [Test]
        public void Equip_RequiresOwnership()
        {
            var d = new SaveData { coins = 5000 };
            Assert.IsFalse(Shop.Equip(d, "gold"));
            Assert.AreEqual(BallCatalog.DefaultId, d.equipped);
            Shop.TryBuy(d, "gold");
            Assert.IsTrue(Shop.Equip(d, "gold"));
            Assert.AreEqual("gold", d.equipped);
        }
    }
}
