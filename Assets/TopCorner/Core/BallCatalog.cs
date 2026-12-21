using System.Collections.Generic;

namespace TopCorner.Core
{
    public enum BallPattern
    {
        Panels,
        Stripes,
        Spots,
        Swirl,
    }

    /// <summary>A ball design in the locker. Looks only: every ball plays the same.</summary>
    public sealed class BallSkin
    {
        public string Id;
        public string Name;
        public int Price;
        /// <summary>Colours as #RRGGBB.</summary>
        public string Primary;
        public string Secondary;
        public BallPattern Pattern;
        public bool Glow;
    }

    public static class BallCatalog
    {
        public const string DefaultId = "classic";

        static readonly List<BallSkin> _all = new List<BallSkin>
        {
            new BallSkin { Id = "classic", Name = "Classic", Price = 0, Primary = "#F4F6F0", Secondary = "#1B1F3B", Pattern = BallPattern.Panels },
            new BallSkin { Id = "midnight", Name = "Midnight", Price = 150, Primary = "#1B1F3B", Secondary = "#4C7DFF", Pattern = BallPattern.Panels },
            new BallSkin { Id = "sunset", Name = "Sunset", Price = 300, Primary = "#FF8A3D", Secondary = "#FFD23F", Pattern = BallPattern.Stripes },
            new BallSkin { Id = "watermelon", Name = "Watermelon", Price = 500, Primary = "#2F8A3E", Secondary = "#9BE07A", Pattern = BallPattern.Stripes },
            new BallSkin { Id = "ice", Name = "Ice", Price = 800, Primary = "#E3F5FF", Secondary = "#6FC8FF", Pattern = BallPattern.Spots },
            new BallSkin { Id = "lava", Name = "Lava", Price = 1200, Primary = "#2A0E08", Secondary = "#FF6B2C", Pattern = BallPattern.Swirl, Glow = true },
            new BallSkin { Id = "gold", Name = "Gold", Price = 2000, Primary = "#FFD23F", Secondary = "#FFF2B0", Pattern = BallPattern.Panels, Glow = true },
            new BallSkin { Id = "galaxy", Name = "Galaxy", Price = 3000, Primary = "#1A1240", Secondary = "#B57BFF", Pattern = BallPattern.Spots, Glow = true },
        };

        public static IReadOnlyList<BallSkin> All => _all;

        public static bool Exists(string id)
        {
            foreach (BallSkin s in _all) if (s.Id == id) return true;
            return false;
        }

        /// <summary>The skin with this id, or the classic ball.</summary>
        public static BallSkin Get(string id)
        {
            foreach (BallSkin s in _all) if (s.Id == id) return s;
            return _all[0];
        }
    }

    public static class Shop
    {
        public static bool TryBuy(SaveData d, string id)
        {
            if (d == null || !BallCatalog.Exists(id) || d.Owns(id)) return false;
            BallSkin skin = BallCatalog.Get(id);
            if (d.coins < skin.Price) return false;
            d.coins -= skin.Price;
            d.owned.Add(id);
            return true;
        }

        public static bool Equip(SaveData d, string id)
        {
            if (d == null || !d.Owns(id)) return false;
            d.equipped = id;
            return true;
        }
    }
}
