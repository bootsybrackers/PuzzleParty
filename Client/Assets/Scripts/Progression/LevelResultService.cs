using UnityEngine;

namespace PuzzleParty.Progressions
{
    public interface ILevelResultService
    {
        /// <summary>Stores the result, replacing any result not yet taken.</summary>
        void Record(LevelResult result);

        /// <summary>Returns the pending result and clears it, or null if there is none.</summary>
        LevelResult Take();
    }

    /// <summary>
    /// Holds the last won level's result until the main menu has shown it. Saved in PlayerPrefs
    /// so it survives the app being closed in between: map completion awards its coins on the
    /// menu, so losing the result would lose the coins.
    /// </summary>
    public class LevelResultService : ILevelResultService
    {
        private const string Key = "PendingLevelResult";

        // Flags used before LevelResult existed.
        private static readonly string[] LegacyKeys = { "JustCompletedLevel", "JustCompletedMap", "CompletedMapId" };

        public LevelResultService()
        {
            // Carry over a result left pending by an older build, so a map completion (and its
            // coins) isn't lost across the update.
            if (PlayerPrefs.GetInt("JustCompletedLevel", 0) == 1 && !PlayerPrefs.HasKey(Key))
            {
                bool completedMap = PlayerPrefs.GetInt("JustCompletedMap", 0) == 1;
                Record(new LevelResult { completedMapId = completedMap ? PlayerPrefs.GetInt("CompletedMapId", 0) : 0 });
            }
            foreach (string key in LegacyKeys)
                PlayerPrefs.DeleteKey(key);
        }

        public void Record(LevelResult result)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(result));
            PlayerPrefs.Save();
        }

        public LevelResult Take()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return null;

            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
            return JsonUtility.FromJson<LevelResult>(json);
        }
    }
}
