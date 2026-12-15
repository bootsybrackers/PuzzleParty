using System.Collections.Generic;
using PuzzleParty.Levels;
using PuzzleParty.Maps;
using PuzzleParty.Progressions;

namespace PuzzleParty.Postcards
{
    /// <summary>
    /// Postcards are derived, not stored: a level's postcard is collected once the level is
    /// beaten (progression.lastBeatenLevel), and its content comes from the level config.
    /// </summary>
    public class PostcardService : IPostcardService
    {
        private readonly ILevelService levelService;
        private readonly IProgressionService progressionService;

        public PostcardService(ILevelService levelService, IProgressionService progressionService)
        {
            this.levelService = levelService;
            this.progressionService = progressionService;
        }

        private const string NewCountKey = "NewPostcards";

        public int NewCount => UnityEngine.PlayerPrefs.GetInt(NewCountKey, 0);

        public void AddNew(int count = 1)
        {
            UnityEngine.PlayerPrefs.SetInt(NewCountKey, NewCount + count);
            UnityEngine.PlayerPrefs.Save();
        }

        public void ClearNew()
        {
            UnityEngine.PlayerPrefs.DeleteKey(NewCountKey);
            UnityEngine.PlayerPrefs.Save();
        }

        public IReadOnlyList<Postcard> GetPostcards(Map map)
        {
            var postcards = new List<Postcard>();
            if (map == null) return postcards;

            int lastBeaten = progressionService.GetProgression().lastBeatenLevel;
            for (int levelId = map.startLevel; levelId <= map.endLevel; levelId++)
            {
                Postcard postcard = Build(levelId, lastBeaten);
                if (postcard != null) postcards.Add(postcard);
            }
            return postcards;
        }

        public int GetCollectedCount(Map map)
        {
            if (map == null) return 0;
            return map.GetLevelProgress(progressionService.GetProgression().lastBeatenLevel);
        }

        public Postcard GetPostcard(int levelId) =>
            Build(levelId, progressionService.GetProgression().lastBeatenLevel);

        private Postcard Build(int levelId, int lastBeaten)
        {
            LevelConf conf = levelService.GetLevelConf(levelId);
            if (conf == null) return null;

            return new Postcard
            {
                LevelId = levelId,
                City = conf.name,
                Country = conf.country,
                Fact = conf.fact,
                State = levelId <= lastBeaten ? PostcardState.Collected
                      : levelId == lastBeaten + 1 ? PostcardState.NextStop
                      : PostcardState.Locked,
            };
        }
    }
}
