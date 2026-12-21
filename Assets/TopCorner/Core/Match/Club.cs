using System.Collections.Generic;

namespace TopCorner.Core.Match
{
    /// <summary>A club: names, kit colours (#RRGGBB) and an overall rating from about 0.55 to 1. A team file can change all but the id.</summary>
    public sealed class Club
    {
        /// <summary>The fixed id saves and fixtures use. It never changes, even when the club is renamed.</summary>
        public string Id;
        public string Name;
        /// <summary>The code shown on the scoreboard. A team file or the TEAMS screen can change it.</summary>
        public string Short;
        public string Level;
        public string Kit;
        public string Trim;
        public string Shorts;
        public string KeeperKit;
        public float Rating;
    }

    /// <summary>Every club in the game. The built-in ones are made up. You are Harbour City, the only blue side.</summary>
    public static class Clubs
    {
        public const int DivisionSize = 8;

        public static readonly Club Home = new Club
        {
            Name = "Harbour City", Short = "HBC", Level = "", Kit = "#2F6BFF", Trim = "#FFD23F", Shorts = "#1B1F3B", KeeperKit = "#3BD16F", Rating = 0.85f,
        };

        static readonly Club Redcliffe = new Club { Name = "Redcliffe Rovers", Short = "RED", Level = "EASY", Kit = "#E8483B", Trim = "#FFFFFF", Shorts = "#FFFFFF", KeeperKit = "#FF9A3D", Rating = 0.62f };
        static readonly Club Northgate = new Club { Name = "Northgate Athletic", Short = "NTH", Level = "NORMAL", Kit = "#F4F6F0", Trim = "#2F8A3E", Shorts = "#2F8A3E", KeeperKit = "#B57BFF", Rating = 0.82f };
        static readonly Club Obsidian = new Club { Name = "Obsidian FC", Short = "OBS", Level = "HARD", Kit = "#20202A", Trim = "#B57BFF", Shorts = "#20202A", KeeperKit = "#FFD23F", Rating = 1.0f };

        /// <summary>Quick Match's three opponents, easy to hard.</summary>
        public static readonly Club[] Opponents = { Redcliffe, Northgate, Obsidian };

        /// <summary>All sixteen league clubs, Harbour City included: Division One's starting eight, then Division Two's.</summary>
        public static readonly Club[] League =
        {
            Obsidian,
            new Club { Name = "Kingsmere United", Short = "KGM", Level = "HARD", Kit = "#8C1C3A", Trim = "#9FD8FF", Shorts = "#F4F6F0", KeeperKit = "#3BD16F", Rating = 0.95f },
            new Club { Name = "Ironvale City", Short = "IRV", Level = "HARD", Kit = "#8A8F98", Trim = "#E8483B", Shorts = "#2B2B33", KeeperKit = "#FFD23F", Rating = 0.92f },
            new Club { Name = "Highmoor Rangers", Short = "HMR", Level = "HARD", Kit = "#2F8A3E", Trim = "#F4F6F0", Shorts = "#F4F6F0", KeeperKit = "#FF9A3D", Rating = 0.9f },
            new Club { Name = "Saltmarsh Albion", Short = "SAL", Level = "NORMAL", Kit = "#FF8A1F", Trim = "#1B1B22", Shorts = "#1B1B22", KeeperKit = "#3BD16F", Rating = 0.88f },
            new Club { Name = "Westholme Wanderers", Short = "WHW", Level = "NORMAL", Kit = "#FFD23F", Trim = "#1B1B22", Shorts = "#1B1B22", KeeperKit = "#B57BFF", Rating = 0.86f },
            new Club { Name = "Copperfield Town", Short = "CPT", Level = "NORMAL", Kit = "#C0602A", Trim = "#F4F6F0", Shorts = "#F4F6F0", KeeperKit = "#3BD16F", Rating = 0.84f },
            Northgate,

            Home,
            new Club { Name = "Ashcombe Rangers", Short = "ASH", Level = "NORMAL", Kit = "#2A2A2E", Trim = "#F4F6F0", Shorts = "#F4F6F0", KeeperKit = "#FFD23F", Rating = 0.74f },
            new Club { Name = "Thornwick Town", Short = "THW", Level = "NORMAL", Kit = "#6B1E2E", Trim = "#FFD23F", Shorts = "#6B1E2E", KeeperKit = "#3BD16F", Rating = 0.7f },
            new Club { Name = "Greywater FC", Short = "GRW", Level = "EASY", Kit = "#C9CFD6", Trim = "#1B1F3B", Shorts = "#1B1F3B", KeeperKit = "#FF9A3D", Rating = 0.68f },
            new Club { Name = "Port Ellery", Short = "PTE", Level = "EASY", Kit = "#1FA6A0", Trim = "#F4F6F0", Shorts = "#F4F6F0", KeeperKit = "#FFD23F", Rating = 0.66f },
            Redcliffe,
            new Club { Name = "Lanternhill", Short = "LNH", Level = "EASY", Kit = "#FF6FA8", Trim = "#1B1B22", Shorts = "#1B1B22", KeeperKit = "#3BD16F", Rating = 0.6f },
            new Club { Name = "Fernhollow FC", Short = "FRN", Level = "EASY", Kit = "#9BE15D", Trim = "#1B1F3B", Shorts = "#1B1F3B", KeeperKit = "#B57BFF", Rating = 0.58f },
        };

        static readonly Dictionary<string, Club> ByIdMap = BuildMap();

        static Dictionary<string, Club> BuildMap()
        {
            var map = new Dictionary<string, Club>();
            foreach (Club c in League)
            {
                if (c.Id == null) c.Id = c.Short;
                map[c.Id] = c;
            }
            return map;
        }

        /// <summary>The league club with this id, or null.</summary>
        public static Club ById(string id) => id != null && ByIdMap.TryGetValue(id, out Club c) ? c : null;

        /// <summary>The club ids in a division at the start of a career (0 = Division One, 1 = Division Two).</summary>
        public static List<string> StartingDivision(int division)
        {
            var ids = new List<string>();
            for (int i = 0; i < DivisionSize; i++) ids.Add(League[division * DivisionSize + i].Id);
            return ids;
        }
    }
}
