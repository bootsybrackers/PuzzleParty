using UnityEngine;
using UnityEngine.UI;

namespace PuzzleParty.UI.Kit
{
    /// <summary>
    /// Full-bleed art that covers its parent without stretching (CSS background-size: cover):
    /// an Image plus an AspectRatioFitter in EnvelopeParent mode, kept in step with the sprite.
    /// </summary>
    [RequireComponent(typeof(Image), typeof(AspectRatioFitter))]
    public class KitCoverImage : MonoBehaviour
    {
        public Sprite Sprite => GetComponent<Image>().sprite;

        public void SetSprite(Sprite sprite)
        {
            if (sprite == null) return;
            GetComponent<Image>().sprite = sprite;
            var fitter = GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
        }
    }
}
