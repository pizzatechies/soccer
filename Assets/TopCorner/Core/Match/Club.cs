namespace TopCorner.Core.Match
{
    /// <summary>A fictional club: names, kit colours (#RRGGBB) and an overall rating from about 0.6 to 1.</summary>
    public sealed class Club
    {
        public string Name;
        public string Short;
        public string Level;
        public string Kit;
        public string Trim;
        public string Shorts;
        public string KeeperKit;
        public float Rating;
    }

    public static class Clubs
    {
        /// <summary>Your club.</summary>
        public static readonly Club Home = new Club
        {
            Name = "Harbour City", Short = "HBC", Level = "", Kit = "#2F6BFF", Trim = "#FFD23F", Shorts = "#1B1F3B", KeeperKit = "#3BD16F", Rating = 0.85f,
        };

        /// <summary>Who you can play, weakest first. Their rating is the difficulty.</summary>
        public static readonly Club[] Opponents =
        {
            new Club { Name = "Redcliffe Rovers", Short = "RED", Level = "EASY", Kit = "#E8483B", Trim = "#FFFFFF", Shorts = "#FFFFFF", KeeperKit = "#FF9A3D", Rating = 0.62f },
            new Club { Name = "Northgate Athletic", Short = "NTH", Level = "NORMAL", Kit = "#F4F6F0", Trim = "#2F8A3E", Shorts = "#2F8A3E", KeeperKit = "#B57BFF", Rating = 0.82f },
            new Club { Name = "Atlas FC", Short = "ATL", Level = "HARD", Kit = "#20202A", Trim = "#B57BFF", Shorts = "#20202A", KeeperKit = "#FFD23F", Rating = 1.0f },
        };
    }
}
