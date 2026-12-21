using System.Text;

namespace TopCorner.Core.Online
{
    /// <summary>
    /// Where online matches are played. The player picks a Relay region, or AUTO (empty) for the closest one
    /// as measured when searching. PLAY ONLINE matches players in the same region. With AUTO, the search drops the
    /// region after a minute so a quiet region still finds a game. A region the player picked is never dropped.
    /// </summary>
    public static class Regions
    {
        public const string Auto = "";
        /// <summary>How long an AUTO search stays in the closest region before looking everywhere.</summary>
        public const float AutoWidenAfter = 60f;
        public const int MaxIdLength = 40;

        /// <summary>A region id made safe to store and send: lower case letters, digits and dashes, or Auto.</summary>
        public static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return Auto;
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw.Trim().ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-') sb.Append(c);
                else return Auto;
            }
            return sb.Length > MaxIdLength ? Auto : sb.ToString();
        }

        /// <summary>The region to open a room in: the chosen one, else the closest, else null to let the service decide.</summary>
        public static string RoomRegion(string chosen, string closest)
        {
            if (!string.IsNullOrEmpty(chosen)) return chosen;
            return string.IsNullOrEmpty(closest) ? null : closest;
        }

        /// <summary>The region to look for opponents in after this long, or null for anywhere.</summary>
        public static string SearchRegion(string chosen, string closest, float secondsSearching)
        {
            if (!string.IsNullOrEmpty(chosen)) return chosen;
            if (string.IsNullOrEmpty(closest) || secondsSearching >= AutoWidenAfter) return null;
            return closest;
        }

        /// <summary>The next choice when the player taps REGION: AUTO, then each region in turn, then AUTO again.</summary>
        public static string Next(string current, string[] ids)
        {
            if (ids == null || ids.Length == 0) return Auto;
            if (string.IsNullOrEmpty(current)) return ids[0];
            int i = System.Array.IndexOf(ids, current);
            return i < 0 || i == ids.Length - 1 ? Auto : ids[i + 1];
        }
    }
}
