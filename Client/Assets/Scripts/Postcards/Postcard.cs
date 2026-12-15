namespace PuzzleParty.Postcards
{
    public enum PostcardState
    {
        Collected, // level beaten
        NextStop,  // the next level to play
        Locked,
    }

    /// <summary>
    /// The postcard for one level: you collect it by beating the level. Its picture is the
    /// level's image (load it through ILevelService.GetLevel when it's needed).
    /// </summary>
    public class Postcard
    {
        public int LevelId;
        public string City;
        public string Country; // stamp code, ISO 3166 alpha-2 (e.g. "VE")
        public string Fact;
        public PostcardState State;

        public bool IsCollected => State == PostcardState.Collected;
    }
}
