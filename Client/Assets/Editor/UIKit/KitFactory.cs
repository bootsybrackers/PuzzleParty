using System.IO;
using PuzzleParty.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace PuzzleParty.EditorTools.UIKit
{
    public enum KitFont { LuckiestGuy, FredokaBold, FredokaSemiBold, SpaceMonoBold, CaveatBold }

    /// <summary>
    /// Text treatments from the mockups. CSS "-webkit-text-stroke: Npx navy; paint-order: stroke fill"
    /// gives a navy outline about 0.1em wide outside the letters (Stroke); titles add a solid navy
    /// drop below it (StrokeShadow).
    /// </summary>
    public enum KitStroke { None, Stroke, StrokeShadow }

    public enum KitButtonSize { Big, Medium }

    /// <summary>
    /// Editor-side building blocks for the redesigned UI: font assets and their material presets,
    /// and factory methods that assemble kit elements from the baked sprites. Sizes are design px.
    /// </summary>
    public static class KitFactory
    {
        public const string FontFolder = "Assets/UI/Fonts";
        public const string FontAssetFolder = FontFolder + "/SDF";
        public const string PrefabFolder = "Assets/UI/Prefabs/Kit";

        // SDF generation. Padding is a quarter of the sampling size so the 0.1em stroke plus the
        // 0.1em drop of StrokeShadow stay inside each glyph's padding.
        private const int SamplingPointSize = 72;
        private const int AtlasPadding = 18;
        private const int AtlasWidth = 2048;
        private const int AtlasHeight = 1024;

        // First-pass stroke values (TMP material units); tune them against the UIKitTest scene.
        private const float StrokeWidth = 0.2f;
        private const float StrokeFaceDilate = 0.2f;   // pushes the outline outside the letters
        private const float ShadowOffset = 0.38f;
        private const float ShadowDilate = 0.4f;

        private static readonly int UILayer = LayerMask.NameToLayer("UI");

        // ─── Fonts ────────────────────────────────────────────────────────────

        private static string FontFileName(KitFont font) => font switch
        {
            KitFont.LuckiestGuy => "LuckiestGuy-Regular",
            KitFont.FredokaBold => "Fredoka-Bold",
            KitFont.FredokaSemiBold => "Fredoka-SemiBold",
            KitFont.SpaceMonoBold => "SpaceMono-Bold",
            KitFont.CaveatBold => "Caveat-Bold",
            _ => throw new System.ArgumentOutOfRangeException(nameof(font)),
        };

        private static string FontAssetPath(KitFont font) => $"{FontAssetFolder}/{FontFileName(font)} SDF.asset";
        private static string PresetPath(KitFont font, KitStroke stroke) => $"{FontAssetFolder}/{FontFileName(font)} SDF {stroke}.mat";

        public static TMP_FontAsset Font(KitFont font)
        {
            TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath(font));
            if (asset == null) throw new System.InvalidOperationException($"Missing {FontAssetPath(font)}: run PuzzleParty > UI Kit > Build All.");
            return asset;
        }

        public static Material Material(KitFont font, KitStroke stroke)
        {
            if (stroke == KitStroke.None) return Font(font).material;
            return AssetDatabase.LoadAssetAtPath<Material>(PresetPath(font, stroke));
        }

        /// <summary>
        /// Creates the TMP font assets (once; existing ones are kept so references stay valid) and
        /// (re)writes the Stroke / StrokeShadow material presets for every kit font.
        /// </summary>
        public static void BuildFonts()
        {
            Directory.CreateDirectory(FontAssetFolder);
            foreach (KitFont font in System.Enum.GetValues(typeof(KitFont)))
            {
                TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath(font));
                if (asset == null) asset = CreateFontAsset(font);

                WritePreset(asset, PresetPath(font, KitStroke.Stroke), m => ApplyStroke(m));
                WritePreset(asset, PresetPath(font, KitStroke.StrokeShadow), m =>
                {
                    ApplyStroke(m);
                    m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                    m.SetColor(ShaderUtilities.ID_UnderlayColor, UIColors.Navy);
                    m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                    m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -ShadowOffset);
                    m.SetFloat(ShaderUtilities.ID_UnderlayDilate, ShadowDilate);
                    m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
                });
            }
            AssetDatabase.SaveAssets();
        }

        private static TMP_FontAsset CreateFontAsset(KitFont font)
        {
            string ttfPath = $"{FontFolder}/{FontFileName(font)}.ttf";
            Font source = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (source == null) throw new System.InvalidOperationException($"Missing font file {ttfPath}");

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(source, SamplingPointSize, AtlasPadding,
                GlyphRenderMode.SDFAA, AtlasWidth, AtlasHeight, AtlasPopulationMode.Dynamic, true);
            asset.name = Path.GetFileNameWithoutExtension(FontAssetPath(font));

            AssetDatabase.CreateAsset(asset, FontAssetPath(font));
            asset.atlasTextures[0].name = asset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);

            // Glyphs are rasterised from the TTF at runtime as text needs them. TMP's default
            // "Clear Dynamic Data on Build" keeps the atlas out of the saved asset, which keeps
            // multi-MB atlases out of git and diffs quiet.

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[UIKit] Created {FontAssetPath(font)}");
            return asset;
        }

        private static void ApplyStroke(Material m)
        {
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            m.SetColor(ShaderUtilities.ID_OutlineColor, UIColors.Navy);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, StrokeWidth);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, StrokeFaceDilate);
        }

        private static void WritePreset(TMP_FontAsset asset, string path, System.Action<Material> setup)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(asset.material);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                // Start from the font's own material each time so the atlas stays in sync and
                // values removed from setup don't linger.
                mat.shader = asset.material.shader;
                mat.CopyPropertiesFromMaterial(asset.material);
                mat.shaderKeywords = asset.material.shaderKeywords;
            }
            setup(mat);
            ShaderUtilities.GetShaderPropertyIDs();
            TMPro.ShaderUtilities.UpdateShaderRatios(mat);
            EditorUtility.SetDirty(mat);
        }

        // ─── Element building ────────────────────────────────────────────────

        public static Sprite Sprite(string spriteName)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>($"{KitManifest.SpriteFolder}/{spriteName}.png");
            if (s == null) Debug.LogError($"[UIKit] Missing kit sprite '{spriteName}': run design/kit/bake.mjs");
            return s;
        }

        private static KitManifest manifest;
        private static KitSpriteInfo Info(string spriteName)
        {
            manifest ??= KitManifest.Load();
            return manifest?.Find(spriteName);
        }

        /// <summary>Forget the cached manifest (after a re-bake).</summary>
        public static void ReloadManifest() => manifest = null;

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UILayer;
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Rect(string name, Transform parent, float width, float height)
        {
            RectTransform rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(width, height);
            return rt;
        }

        // Layout in design px measured from the parent's top-left, like the mockups' CSS.

        public static void TopStretch(RectTransform rt, float left, float height, float right, float top)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void TopLeft(RectTransform rt, float left, float top, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(left, -top);
        }

        public static void BottomLeft(RectTransform rt, float left, float bottom, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(left, bottom);
        }

        public static void Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>
        /// A kit sprite filling its parent. The image extends past the parent by the sprite's
        /// shadow margins, so the parent's rect is the element's box as drawn in the mockup.
        /// It is excluded from layout and does not take raycasts.
        /// </summary>
        public static Image KitImage(Transform parent, string spriteName, string name = "Body")
        {
            RectTransform rt = Rect(name, parent);
            KitSpriteInfo info = Info(spriteName);
            KitEdges m = info?.margins ?? new KitEdges();
            Stretch(rt, -m.l, -m.b, -m.r, -m.t);

            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Sprite(spriteName);
            image.type = info != null && info.IsSliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return image;
        }

        /// <summary>A kit sprite at a fixed size (icons, coins), centred in its rect.</summary>
        public static Image Icon(Transform parent, string spriteName, float size, Color? tint = null)
        {
            RectTransform rt = Rect(spriteName, parent, size, size);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Sprite(spriteName);
            image.preserveAspect = true;
            image.raycastTarget = false;
            if (tint.HasValue) image.color = tint.Value;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;
            return image;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, KitFont font, float size, Color color,
            KitStroke stroke = KitStroke.None, TextAlignmentOptions align = TextAlignmentOptions.Center, string name = "Label")
        {
            RectTransform rt = Rect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = Font(font);
            tmp.fontSharedMaterial = Material(font, stroke);
            tmp.fontSize = size;
            tmp.color = color;
            tmp.text = text;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            // Luckiest Guy is all caps and sits high in its line box: centre on the glyphs instead.
            if (font == KitFont.LuckiestGuy && align == TextAlignmentOptions.Center)
                tmp.alignment = TextAlignmentOptions.CenterGeoAligned;
            return tmp;
        }

        /// <summary>
        /// Each button colour's 3D edge (the `edge` colours in design/kit/kit.mjs), also used for
        /// the shadow under the labels on that button.
        /// </summary>
        public static Color ButtonEdge(string color) => color switch
        {
            "green" => UIColors.Hex("1C9A44"),
            "yellow" => UIColors.Hex("C07800"),
            "red" => UIColors.Hex("B02E42"),
            "purple" => UIColors.Hex("4E28A0"),
            "blue" => UIColors.Hex("13659C"),
            _ => throw new System.ArgumentOutOfRangeException(nameof(color), color, "No kit button colour"),
        };

        /// <summary>
        /// Text that sits on a button of the given colour: white with a drop shadow in the button's
        /// edge colour and no outline, matching the outline-free buttons.
        /// </summary>
        public static TextMeshProUGUI ButtonText(Transform parent, string text, KitFont font, float size,
            string buttonColor, string name = "Label")
        {
            TextMeshProUGUI tmp = Text(parent, text, font, size, Color.white, KitStroke.None, name: name);
            tmp.fontSharedMaterial = ButtonLabelMaterial(font, buttonColor);
            return tmp;
        }

        /// <summary>The label preset for one font on one button colour, (re)written on each call.</summary>
        private static Material ButtonLabelMaterial(KitFont font, string buttonColor)
        {
            string path = $"{FontAssetFolder}/{FontFileName(font)} SDF Button_{buttonColor}.mat";
            Color edge = ButtonEdge(buttonColor);
            WritePreset(Font(font), path, m =>
            {
                m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                m.SetColor(ShaderUtilities.ID_UnderlayColor, edge);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -ShadowOffset);
                m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0f);
                m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            });
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        /// <summary>
        /// A glossy button. The root rect is the button face as drawn in the mockup (3D edge and
        /// soft shadow outside it) and takes the clicks.
        /// </summary>
        public static Button Button(Transform parent, string color, KitButtonSize size, string label, float width)
        {
            bool big = size == KitButtonSize.Big;
            float height = big ? 78 : 56;
            RectTransform root = Rect($"Button_{size}_{color}", parent, width, height);

            // Invisible hit area matching the face, so the shadow margins don't catch taps.
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            root.GetComponent<CanvasRenderer>().cullTransparentMesh = true;

            Image body = KitImage(root, $"btn_{size.ToString().ToLowerInvariant()}_{color}");

            var button = root.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = body;
            ColorBlock colors = button.colors;
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            button.colors = colors;
            root.gameObject.AddComponent<KitButtonPress>();

            if (label != null)
            {
                // Glyph-centred, a little below the face's middle like the mockups (which push
                // Luckiest Guy down with padding-top).
                TextMeshProUGUI tmp = ButtonText(root, label, KitFont.LuckiestGuy, big ? 36 : 24, color);
                Stretch(tmp.rectTransform, 6, 0, 6, big ? 5 : 4);
            }
            return button;
        }

        /// <summary>
        /// A pill that sizes itself to its content (text, optionally icons). Children are laid out
        /// horizontally; the body sprite stretches behind them.
        /// </summary>
        public static RectTransform Pill(Transform parent, string spriteName, float height, string text,
            KitFont font, float fontSize, Color textColor, float padLeft, float padRight, float spacing = 6,
            KitStroke stroke = KitStroke.None, float minWidth = 0)
        {
            RectTransform root = Rect("Pill", parent, 60, height);
            KitImage(root, spriteName);

            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(Mathf.RoundToInt(padLeft), Mathf.RoundToInt(padRight), 0, 0);
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var fitter = root.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            if (minWidth > 0) root.gameObject.AddComponent<LayoutElement>().minWidth = minWidth;

            if (text != null)
                Text(root, text, font, fontSize, textColor, stroke);
            return root;
        }

        /// <summary>One split-flap letter tile of the departures board.</summary>
        /// <summary>A split-flap letter tile: 11x20 with a 13px letter, or big: 19x30 with 22px.</summary>
        public static RectTransform FlapTile(Transform parent, char letter, Color color, bool big = false)
        {
            RectTransform root = big ? Rect("FlapTile", parent, 19, 30) : Rect("FlapTile", parent, 11, 20);
            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = Sprite(big ? "flap_tile_big" : "flap_tile");
            bg.raycastTarget = false;
            TextMeshProUGUI tmp = Text(root, letter.ToString(), KitFont.SpaceMonoBold, big ? 22 : 13, color);
            Stretch(tmp.rectTransform);
            return root;
        }

        public static GameObject SavePrefab(GameObject go, string prefabName)
        {
            Directory.CreateDirectory(PrefabFolder);
            string path = $"{PrefabFolder}/{prefabName}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
