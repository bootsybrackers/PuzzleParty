using UnityEngine;
using UnityEngine.UI;

namespace PuzzleParty.Board
{
    /// <summary>
    /// A booster button in the in-game booster bar. Boosters are unlocked by the win streak and
    /// can be used once per level; the button stays in place in every state:
    /// locked (lock badge, greyed), available, or used (greyed).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class BoosterButtonView : MonoBehaviour
    {
        [SerializeField] private GameObject lockBadge;
        [SerializeField] private CanvasGroup content;

        private const float DimmedAlpha = 0.55f;

        public Button Button => GetComponent<Button>();

        public void SetLocked(bool locked)
        {
            if (lockBadge != null) lockBadge.SetActive(locked);
            SetInteractable(!locked);
        }

        /// <summary>Available or used; the lock badge is left as it is.</summary>
        public void SetInteractable(bool interactable)
        {
            Button.interactable = interactable;
            if (content != null) content.alpha = interactable ? 1f : DimmedAlpha;
        }
    }
}
