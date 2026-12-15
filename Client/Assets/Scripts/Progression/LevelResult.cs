namespace PuzzleParty.Progressions
{
    /// <summary>
    /// What happened in the level the player just won. The game scene records it the moment
    /// the puzzle is solved, and the main menu takes it on its next load to play the matching
    /// celebration (new postcard, map completed).
    /// </summary>
    [System.Serializable]
    public class LevelResult
    {
        public int levelId;
        public int coinsEarned;
        public int movesLeft;
        public int streak;          // win streak after this level (0-3)
        public int completedMapId;  // the map this level finished, or 0 if it didn't finish one

        public bool CompletedMap => completedMapId > 0;
    }
}
