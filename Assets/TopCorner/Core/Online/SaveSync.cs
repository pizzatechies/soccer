namespace TopCorner.Core.Online
{
    /// <summary>
    /// Decides between this device's save and the one in the cloud. The newer save wins, except that a
    /// fresh install (nothing played yet) never overwrites progress, and an empty cloud save never
    /// replaces progress on the device. Settings that belong to the device (sound, the team file's web
    /// address) always stay as they are on this device.
    /// </summary>
    public static class SaveSync
    {
        public enum Choice { KeepLocal, TakeCloud }

        /// <summary>True for a save with nothing played in it.</summary>
        public static bool IsFresh(SaveData s)
        {
            return s == null || (s.runs == 0 && s.totalGoals == 0 && s.best == 0 && s.coins == 0 && s.level <= 1 && s.xp == 0 && s.career == null);
        }

        public static Choice Pick(SaveData local, SaveData cloud)
        {
            if (IsFresh(cloud)) return Choice.KeepLocal;
            if (IsFresh(local)) return Choice.TakeCloud;
            return cloud.updatedAt > local.updatedAt ? Choice.TakeCloud : Choice.KeepLocal;
        }

        /// <summary>The cloud save, with this device's own settings kept. The result is sanitized.</summary>
        public static SaveData Adopt(SaveData local, SaveData cloud)
        {
            if (local != null)
            {
                cloud.muted = local.muted;
                cloud.teamDataUrl = local.teamDataUrl;
                cloud.teamDataChecked = local.teamDataChecked;
                cloud.onlineRegion = local.onlineRegion; // where this phone plays from
                cloud.blockedPlayers = PlayerBlocks.Merge(cloud.blockedPlayers, local.blockedPlayers);
            }
            cloud.Sanitize();
            return cloud;
        }
    }
}
