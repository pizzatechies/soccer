using System;
using TopCorner.Core;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>Keeps the save as one JSON string in PlayerPrefs. A missing or broken save starts fresh.</summary>
    public static class SaveStore
    {
        public const string Key = "topcorner.save";

        public static SaveData Load()
        {
            SaveData d = null;
            try
            {
                string json = PlayerPrefs.GetString(Key, string.Empty);
                if (!string.IsNullOrEmpty(json)) d = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Top Corner: the save could not be read and was reset. " + e.Message);
                d = null;
            }
            if (d == null) d = new SaveData();
            d.Sanitize();
            return d;
        }

        /// <summary>Raised after every successful save, so cloud sync can upload it.</summary>
        public static event Action<SaveData> Saved;

        public static void Save(SaveData d)
        {
            if (d == null) return;
            try
            {
                d.Sanitize();
                d.updatedAt = DateTime.UtcNow.Ticks;
                PlayerPrefs.SetString(Key, JsonUtility.ToJson(d));
                PlayerPrefs.Save();
                Saved?.Invoke(d);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Top Corner: the save could not be written. " + e.Message);
            }
        }

        /// <summary>Today's key for the daily challenge, from the device's local date.</summary>
        public static int TodayKey()
        {
            DateTime now = DateTime.Now;
            return DailyChallenge.DayKey(now.Year, now.Month, now.Day);
        }
    }
}
