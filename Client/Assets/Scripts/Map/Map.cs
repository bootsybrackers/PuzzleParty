using System;

namespace PuzzleParty.Maps
{
    [Serializable]
    public class Map
    {
        public int id;
        public string name;
        public int startLevel;
        public int endLevel;
        public string theme;
        public string displayName; // short name for titles ("South America"); falls back to name

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

        public int TotalLevels => endLevel - startLevel + 1;

        public bool ContainsLevel(int levelId)
        {
            return levelId >= startLevel && levelId <= endLevel;
        }

        public int GetLevelProgress(int lastBeatenLevel)
        {
            if (lastBeatenLevel < startLevel)
                return 0;

            if (lastBeatenLevel >= endLevel)
                return TotalLevels;

            return (lastBeatenLevel - startLevel) + 1;
        }
    }
}
