using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PuzzleParty.UI.Kit
{
    /// <summary>
    /// Squash-on-press feedback for kit buttons. Ignores presses while the Button is not
    /// interactable.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class KitButtonPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float pressedScale = 0.94f;
        [SerializeField] private float pressDuration = 0.06f;
        [SerializeField] private float releaseDuration = 0.18f;

        private Button button;
        private Vector3 baseScale = Vector3.one;
        private bool pressed;

        void Awake()
        {
            button = GetComponent<Button>();
            baseScale = transform.localScale;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!button.IsInteractable()) return;
            pressed = true;
            transform.DOKill();
            transform.DOScale(baseScale * pressedScale, pressDuration).SetEase(Ease.OutQuad);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!pressed) return;
            pressed = false;
            transform.DOKill();
            transform.DOScale(baseScale, releaseDuration).SetEase(Ease.OutBack);
        }

        void OnDisable()
        {
            pressed = false;
            transform.DOKill();
            transform.localScale = baseScale;
        }
    }
}
