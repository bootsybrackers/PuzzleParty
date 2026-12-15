using UnityEngine;
using DG.Tweening;

namespace PuzzleParty.Board.Effects
{
    /// <summary>
    /// Shown on the first tile picked for the swap power-up (mockup G2's selected piece): a soft
    /// yellow glow behind the tile, a yellow border just inside its edge and a thin navy ring
    /// outside it, with a punch-in on selection. BoardView lifts the tile itself.
    /// </summary>
    public class TileSelectEffect : MonoBehaviour
    {
        [Header("Ambient glow (existing blob behind the tile)")]
        [SerializeField] private SpriteRenderer ringRenderer;
        [SerializeField] private float pulseScale = 1.12f;
        [SerializeField] private float pulseDuration = 0.5f;

        [Header("Edge outline")]
        [SerializeField] private Sprite borderSprite;
        [SerializeField] private Color highlightColor = new Color(1f, 0.784f, 0.239f, 1f);  // #FFC83D
        [SerializeField] private Color outlineColor = new Color(0.09f, 0.196f, 0.361f, 1f); // #17325C
        // Relative to the smaller tile side (mockup: 3px / 2px on a ~110px piece).
        [SerializeField] private float highlightThicknessFraction = 0.028f;
        [SerializeField] private float outlineThicknessFraction = 0.02f;

        [Header("Selection punch")]
        [SerializeField] private float punchScale = 0.35f;
        [SerializeField] private float punchDuration = 0.35f;

        private Tween scaleTween;
        private SpriteRenderer[] borders;
        private Vector3 baseScale;
        private Transform borderRoot;

        public void Play(Vector3 worldPosition, float tileWidth, float tileHeight)
        {
            transform.position = worldPosition;

            // Ambient glow blob sizing (existing behavior)
            if (ringRenderer != null && ringRenderer.sprite != null)
            {
                Vector2 spriteSize = ringRenderer.sprite.bounds.size;
                float sx = spriteSize.x > 0 ? tileWidth  / spriteSize.x : 1f;
                float sy = spriteSize.y > 0 ? tileHeight / spriteSize.y : 1f;
                baseScale = new Vector3(sx, sy, 1f);
            }
            else
            {
                baseScale = new Vector3(tileWidth, tileHeight, 1f);
            }

            transform.localScale = baseScale;
            gameObject.SetActive(true);

            if (ringRenderer != null)
            {
                Color c = ringRenderer.color;
                c.a = 0f;
                ringRenderer.color = c;
                ringRenderer.DOFade(0.6f, 0.15f).SetLink(gameObject);
            }

            scaleTween = transform.DOScale(baseScale * pulseScale, pulseDuration)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetLink(gameObject);

            BuildBorder(tileWidth, tileHeight);
            PlayBorder();

            // Punch the whole selection effect on entry to really announce it, then settle
            // into the steady pulse started above.
            transform.DOPunchScale(baseScale * punchScale, punchDuration, 6, 0.9f)
                .SetLink(gameObject);
        }

        private void BuildBorder(float tileWidth, float tileHeight)
        {
            Sprite sprite = borderSprite != null ? borderSprite : CreateFallbackBorderSprite();
            float side = Mathf.Min(tileWidth, tileHeight);
            float highlight = side * highlightThicknessFraction;
            float outline = side * outlineThicknessFraction;

            // Built as a sibling (not a child of this transform) since this GameObject's own
            // transform gets scaled to cover the tile for the ambient glow blob - a child here
            // would inherit that scale and distort the outline's thickness/size.
            var rootGO = new GameObject("SelectBorder");
            rootGO.transform.SetParent(transform.parent, false);
            rootGO.transform.position = transform.position;
            borderRoot = rootGO.transform;

            var renderers = new System.Collections.Generic.List<SpriteRenderer>();
            // Navy ring just outside the tile, yellow border just inside it.
            AddRing(renderers, sprite, tileWidth + outline, tileHeight + outline, outline, outlineColor, 20);
            AddRing(renderers, sprite, tileWidth - highlight, tileHeight - highlight, highlight, highlightColor, 21);
            borders = renderers.ToArray();
        }

        /// <summary>
        /// Four bars forming a rectangle outline whose bars are centred on a rectangle of
        /// width x height.
        /// </summary>
        private void AddRing(System.Collections.Generic.List<SpriteRenderer> into, Sprite sprite,
            float width, float height, float thickness, Color color, int sortingOrder)
        {
            float hw = width * 0.5f, hh = height * 0.5f;
            (Vector3 pos, Vector3 scale)[] layout = {
                (new Vector3(0f,  hh, 0f), new Vector3(width + thickness, thickness, 1f)),
                (new Vector3(0f, -hh, 0f), new Vector3(width + thickness, thickness, 1f)),
                (new Vector3(-hw, 0f, 0f), new Vector3(thickness, height - thickness, 1f)),
                (new Vector3( hw, 0f, 0f), new Vector3(thickness, height - thickness, 1f)),
            };
            for (int i = 0; i < layout.Length; i++)
            {
                var go = new GameObject($"Side_{sortingOrder}_{i}");
                go.transform.SetParent(borderRoot, false);
                go.transform.localPosition = layout[i].pos;
                go.transform.localScale = layout[i].scale;

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = new Color(color.r, color.g, color.b, 0f);
                sr.sortingOrder = sortingOrder;
                into.Add(sr);
            }
        }

        private void PlayBorder()
        {
            foreach (SpriteRenderer sr in borders)
                sr.DOFade(1f, 0.12f).SetLink(borderRoot.gameObject);
        }

        public void Stop()
        {
            scaleTween?.Kill();
            if (borderRoot != null) Destroy(borderRoot.gameObject);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            scaleTween?.Kill();
        }

        private static Sprite CreateFallbackBorderSprite()
        {
            const int size = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();
            // pixelsPerUnit = size: a 1x1 world-unit sprite, since the bars are scaled in world units.
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
