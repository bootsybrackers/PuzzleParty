using System.Collections.Generic;
using PuzzleParty.Maps;

namespace PuzzleParty.Postcards
{
    public interface IPostcardService
    {
        /// <summary>One postcard per level of the map, in level order.</summary>
        IReadOnlyList<Postcard> GetPostcards(Map map);

        int GetCollectedCount(Map map);

        /// <summary>The postcard for a single level, or null if the level doesn't exist.</summary>
        Postcard GetPostcard(int levelId);

        /// <summary>Postcards collected since the collection was last opened (badge on its button).</summary>
        int NewCount { get; }
        void AddNew(int count = 1);
        void ClearNew();
    }
}
