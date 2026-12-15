using PuzzleParty.UI.Kit;
using TMPro;
using UnityEngine;

namespace PuzzleParty.Postcards
{
    /// <summary>
    /// The big postcard (mockup G3): photo with "Greetings from" and the city, the city's fact,
    /// a country stamp and a level postmark. Used by the win screen and the collection's detail
    /// view. Built by GameEndOverlayBuilder.BuildPostcard.
    /// </summary>
    public class PostcardCardView : MonoBehaviour
    {
        [SerializeField] private KitCoverImage photo;
        [SerializeField] private TMP_Text cityText;
        [SerializeField] private TMP_Text factText;
        [SerializeField] private TMP_Text countryText;
        [SerializeField] private TMP_Text postmarkText;

        public void Show(Sprite picture, string city, string fact, string country, int levelId)
        {
            photo.SetSprite(picture);
            cityText.text = city;
            factText.text = fact ?? "";
            countryText.text = country ?? "";
            postmarkText.text = $"LEVEL\n{levelId}";
        }
    }
}
