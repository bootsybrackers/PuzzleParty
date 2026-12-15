using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleParty.Levels
{
    [System.Serializable]
    public class LevelUIElements
    {
        public TextMeshProUGUI movesText;

        [Header("Top Bar")]
        public TextMeshProUGUI levelTitleText;   // city name
        public TextMeshProUGUI levelNumberText;  // "Level 27" pill
        public PuzzleParty.UI.Kit.KitCoverImage backgroundArt; // current map's art

        [Header("Level Banner")]
        public GameObject levelBanner;
        public TextMeshProUGUI levelBannerText;
        public Transform levelBannerItemsContainer;

        public ParticleSystem correctTileParticlesPrefab;

        [Header("Power-Ups")]
        public Button completePuzzleButton;
        public Button slotButton;

        [Header("Streak Icons")]
        public GameObject[] streakIcons; // Array of 3 icon GameObjects on banner

    }
}
