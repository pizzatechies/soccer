using System.Collections.Generic;

namespace TopCorner.Core.Online
{
    /// <summary>
    /// Players you've blocked in PLAY ONLINE: you're never matched with them again. The list is kept in the save,
    /// so it follows your account when cloud save is on. Ids are the sign-in service's player ids.
    /// </summary>
    public static class PlayerBlocks
    {
        public const int MaxBlocked = 200;
        public const int MaxIdLength = 64;

        /// <summary>A player id made safe to store and send: letters, digits, dash and underscore. Null when it isn't one.</summary>
        public static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length > MaxIdLength) return null;
            foreach (char c in raw)
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_')) return null;
            return raw;
        }

        public static bool IsBlocked(SaveData save, string id) =>
            save?.blockedPlayers != null && id != null && save.blockedPlayers.Contains(id);

        /// <summary>Blocks a player. The oldest block goes when the list is full. False for a bad id.</summary>
        public static bool Block(SaveData save, string id)
        {
            id = Clean(id);
            if (id == null) return false;
            save.blockedPlayers ??= new List<string>();
            if (save.blockedPlayers.Contains(id)) return true;
            save.blockedPlayers.Add(id);
            while (save.blockedPlayers.Count > MaxBlocked) save.blockedPlayers.RemoveAt(0);
            return true;
        }

        public static void UnblockAll(SaveData save) => save.blockedPlayers = new List<string>();

        public static int Count(SaveData save) => save?.blockedPlayers?.Count ?? 0;

        /// <summary>Clean ids, no repeats, newest kept when over the limit.</summary>
        public static List<string> Repair(List<string> ids)
        {
            var clean = new List<string>();
            if (ids != null)
            {
                foreach (string raw in ids)
                {
                    string id = Clean(raw);
                    if (id != null && !clean.Contains(id)) clean.Add(id);
                }
            }
            if (clean.Count > MaxBlocked) clean.RemoveRange(0, clean.Count - MaxBlocked);
            return clean;
        }

        /// <summary>Both lists together, for when the cloud save replaces this phone's: a block made on either stays.</summary>
        public static List<string> Merge(List<string> a, List<string> b)
        {
            var all = new List<string>();
            if (a != null) all.AddRange(a);
            if (b != null) all.AddRange(b);
            return Repair(all);
        }
    }

    /// <summary>What a player can report a rival for, and the reason the moderation service files it under.</summary>
    public static class ReportReasons
    {
        public static readonly string[] Labels = { "CHEATING", "LEFT ON PURPOSE", "NOT PLAYING", "USING A BUG" };
        public static readonly string[] ServiceReasons = { "hacking", "left the match", "inactive", "exploiting" };

        public static string ServiceReason(int index) =>
            index >= 0 && index < ServiceReasons.Length ? ServiceReasons[index] : null;
    }
}
