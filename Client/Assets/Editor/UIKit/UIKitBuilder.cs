using System;
using System.IO;
using PuzzleParty.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PuzzleParty.EditorTools.UIKit
{
    /// <summary>
    /// Builds the UI kit: TMP font assets + material presets, kit prefabs (Assets/UI/Prefabs/Kit),
    /// and the Assets/Scenes/UIKitTest.unity showcase scene. Everything is generated, so rerun it
    /// after changing KitFactory or re-baking the sprites (design/kit/bake.mjs).
    ///
    /// Batch mode (Unity closed):
    ///   Unity -batchmode -projectPath Client -executeMethod PuzzleParty.EditorTools.UIKit.UIKitBuilder.BuildAllBatch
    ///         [-previewOut /abs/path/preview.png] -logFile - -quit
    /// </summary>
    public static class UIKitBuilder
    {
        public const string TestScenePath = "Assets/Scenes/UIKitTest.unity";
        public const float DesignWidth = 390f;
        public const float DesignHeight = 844f;

        private static readonly string[] ButtonColors = { "green", "yellow", "red", "purple", "blue" };
        private static readonly string[] OutlinedPills =
            { "white_drop", "blue_drop", "purple_drop", "white", "red", "green", "yellow", "grey" };

        [MenuItem("PuzzleParty/UI Kit/Build All")]
        public static void BuildAllMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAll();
            EditorSceneManager.OpenScene(TestScenePath);
        }

        [MenuItem("PuzzleParty/UI Kit/Render Test Scene Preview")]
        public static void RenderPreviewMenu()
        {
            string path = EditorUtility.SaveFilePanel("Save preview", "", "uikit-preview.png", "png");
            if (string.IsNullOrEmpty(path)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(TestScenePath);
            RenderPreview(path);
            EditorSceneManager.OpenScene(TestScenePath); // drop the preview-only changes
        }

        public static void BuildAllBatch()
        {
            try
            {
                BuildAll();
                string previewOut = GetArg("-previewOut");
                if (previewOut != null)
                {
                    EditorSceneManager.OpenScene(TestScenePath);
                    RenderPreview(previewOut);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void BuildAll()
        {
            // Work in a throwaway scene so temporary objects never touch a real one.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            KitFactory.ReloadManifest();
            KitFactory.BuildFonts();
            BuildPrefabs();
            BuildTestScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[UIKit] Build complete");
        }

        // ─── Prefabs ─────────────────────────────────────────────────────────

        private static void BuildPrefabs()
        {
            KitFactory.SavePrefab(BuildCanvas(), "KitCanvas");

            foreach (string color in ButtonColors)
            {
                KitFactory.SavePrefab(KitFactory.Button(null, color, KitButtonSize.Big, "Button", 200).gameObject, $"Button_Big_{Cap(color)}");
                KitFactory.SavePrefab(KitFactory.Button(null, color, KitButtonSize.Medium, "OK", 120).gameObject, $"Button_Medium_{Cap(color)}");
            }

            // Coins / map pill (G1). Insert icons after the Body child to lead the text.
            KitFactory.SavePrefab(KitFactory.Pill(null, "pill_white", 40, "Pill", KitFont.FredokaBold, 16,
                UIColors.Navy, 14, 14, 8).gameObject, "Pill_White");
            // Level pill under the city name (G2).
            KitFactory.SavePrefab(KitFactory.Pill(null, "pill_white", 18, "Level 1", KitFont.FredokaBold, 12,
                UIColors.Navy, 10, 10).gameObject, "Pill_White_Small");

            foreach (string variant in OutlinedPills)
            {
                Color textColor = variant == "red" || variant == "green" ? Color.white : UIColors.Navy;
                KitFactory.SavePrefab(KitFactory.Pill(null, $"pill_outlined_{variant}", 28, "Pill", KitFont.FredokaBold, 13,
                    textColor, 12, 12).gameObject, $"Pill_Outlined_{PascalCase(variant)}");
            }

            // Red count badge (G1 postcard badge, booster counts later on).
            KitFactory.SavePrefab(KitFactory.Pill(null, "pill_outlined_red", 28, "1", KitFont.FredokaBold, 13,
                Color.white, 6, 6, minWidth: 28).gameObject, "Badge_Count");

            RectTransform card = KitFactory.Rect("Card_White", null, 300, 200);
            KitFactory.KitImage(card, "card_white");
            KitFactory.SavePrefab(card.gameObject, "Card_White");

            RectTransform panel = KitFactory.Rect("Panel_Navy", null, 300, 82);
            KitFactory.KitImage(panel, "panel_navy");
            KitFactory.SavePrefab(panel.gameObject, "Panel_Navy");

            KitFactory.SavePrefab(KitFactory.FlapTile(null, 'A', UIColors.Yellow).gameObject, "FlapTile");
        }

        /// <summary>
        /// The canvas every redesigned screen uses: 390x844 reference (the mockup artboard), scaled
        /// with "Expand" so the whole artboard always fits; taller or wider screens get extra room.
        /// Full-bleed art goes under Background, everything else under SafeArea.
        /// </summary>
        private static GameObject BuildCanvas()
        {
            var go = new GameObject("KitCanvas", typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DesignWidth, DesignHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100;
            go.AddComponent<GraphicRaycaster>();

            KitFactory.Stretch(KitFactory.Rect("Background", go.transform));
            RectTransform safe = KitFactory.Rect("SafeArea", go.transform);
            KitFactory.Stretch(safe);
            safe.gameObject.AddComponent<SafeArea>();
            return go;
        }

        // ─── Test scene ──────────────────────────────────────────────────────

        private static void BuildTestScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var canvasGo = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab("KitCanvas"), scene);
            Transform background = canvasGo.transform.Find("Background");
            Transform safe = canvasGo.transform.Find("SafeArea");

            // Background: sky colour + map art, like the mockups.
            var sky = background.gameObject.AddComponent<Image>();
            sky.color = UIColors.Sky;
            sky.raycastTarget = false;
            Sprite mapArt = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Images/Maps/map_3.png");
            if (mapArt != null)
            {
                RectTransform art = KitFactory.Rect("MapArt", background);
                KitFactory.Stretch(art);
                var artImage = art.gameObject.AddComponent<Image>();
                artImage.sprite = mapArt;
                artImage.raycastTarget = false;
                var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = mapArt.rect.width / mapArt.rect.height;
            }

            var column = safe.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(16, 16, 16, 16);
            column.spacing = 18;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            // 1. Top pills (G1).
            Transform row = Row(safe, 40);
            RectTransform coins = Instance("Pill_White", row);
            SetLabel(coins, "2,940");
            coins.GetComponent<HorizontalLayoutGroup>().padding.left = 6;
            KitFactory.Icon(coins, "coin", 30).transform.SetSiblingIndex(1);
            RectTransform mapPill = Instance("Pill_White", row);
            SetLabel(mapPill, "Map 3");
            KitFactory.Icon(mapPill, "icon_map", 24).transform.SetSiblingIndex(1);
            SetLabel(Instance("Badge_Count", row), "1");

            // 2. Title.
            TextMeshProUGUI title = KitFactory.Text(safe, "South America", KitFont.LuckiestGuy, 40, Color.white, KitStroke.StrokeShadow, name: "Title");
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;

            // 3. Big buttons: Postcards (icon) + Play.
            row = Row(safe, 78);
            RectTransform postcards = Instance("Button_Big_Yellow", row, 80);
            Object.DestroyImmediate(postcards.GetComponentInChildren<TextMeshProUGUI>().gameObject);
            KitFactory.Icon(postcards, "icon_postcards", 38).rectTransform.anchoredPosition = new Vector2(0, 4);
            SetLabel(Instance("Button_Big_Green", row, 268), "Level 27");

            // 4. Medium buttons.
            row = Row(safe, 56);
            SetLabel(Instance("Button_Medium_Yellow", row, 64), "+120");
            SetLabel(Instance("Button_Medium_Blue", row, 64), "18");
            RectTransform back = Instance("Button_Medium_Red", row, 56);
            Object.DestroyImmediate(back.GetComponentInChildren<TextMeshProUGUI>().gameObject);
            KitFactory.Icon(back, "icon_chevron_left", 24).rectTransform.anchoredPosition = new Vector2(0, 3);
            SetLabel(Instance("Button_Medium_Purple", row, 64), "Go");
            SetLabel(Instance("Button_Medium_Green", row, 64), "OK");

            // 5. More big buttons.
            row = Row(safe, 78);
            SetLabel(Instance("Button_Big_Red", row, 169), "Retry");
            SetLabel(Instance("Button_Big_Blue", row, 169), "Shop");

            // 6-7. Outlined pills and badges.
            row = Row(safe, 28);
            SetLabel(Instance("Pill_Outlined_WhiteDrop", row), "Tap anywhere to start");
            SetLabel(Instance("Pill_Outlined_BlueDrop", row), "Map 1");
            SetLabel(Instance("Pill_Outlined_PurpleDrop", row), "Map 2");
            row = Row(safe, 28);
            SetLabel(Instance("Pill_Outlined_Red", row), "2 / 3");
            SetLabel(Instance("Pill_Outlined_Green", row), "+20");
            SetLabel(Instance("Pill_Outlined_Yellow", row), "18h");
            SetLabel(Instance("Pill_Outlined_Grey", row), "Map 4");
            SetLabel(Instance("Pill_White_Small", row), "Level 27");
            SetLabel(Instance("Badge_Count", row), "3");

            // 8. Card with text samples and a strip of flap tiles.
            RectTransform card = Instance("Card_White", safe);
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 150;
            var cardLayout = card.gameObject.AddComponent<VerticalLayoutGroup>();
            cardLayout.padding = new RectOffset(14, 14, 12, 14);
            cardLayout.spacing = 4;
            cardLayout.childControlWidth = true;
            cardLayout.childControlHeight = true;
            cardLayout.childForceExpandWidth = true;
            cardLayout.childForceExpandHeight = false;
            KitFactory.Text(card, "Greetings from", KitFont.CaveatBold, 22, UIColors.PostcardInk, align: TextAlignmentOptions.Left);
            KitFactory.Text(card, "São Paulo", KitFont.LuckiestGuy, 36, UIColors.Yellow, KitStroke.Stroke, TextAlignmentOptions.Left);
            KitFactory.Text(card, "Win the next level first try to unlock Peek.", KitFont.FredokaSemiBold, 12, UIColors.TextMuted, align: TextAlignmentOptions.Left);
            RectTransform strip = KitFactory.Rect("FlapStrip", card);
            strip.gameObject.AddComponent<Image>().color = UIColors.BoardRow;
            strip.gameObject.AddComponent<LayoutElement>().preferredHeight = 26;
            var stripLayout = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            stripLayout.padding = new RectOffset(6, 6, 3, 3);
            stripLayout.spacing = 1;
            stripLayout.childControlWidth = false;
            stripLayout.childControlHeight = false;
            stripLayout.childForceExpandWidth = false;
            stripLayout.childAlignment = TextAnchor.MiddleLeft;
            foreach (char c in "27 CARACAS")
                SetLabel(Instance("FlapTile", strip), c.ToString());

            // 9. Navy panel.
            RectTransform panel = Instance("Panel_Navy", safe);
            panel.gameObject.AddComponent<LayoutElement>().preferredHeight = 82;
            var panelLayout = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
            panelLayout.padding = new RectOffset(14, 14, 10, 10);
            panelLayout.childControlWidth = true;
            panelLayout.childControlHeight = true;
            panelLayout.childForceExpandWidth = true;
            KitFactory.Text(panel, "Unlock Map 4", KitFont.LuckiestGuy, 17, Color.white, align: TextAlignmentOptions.Left);
            KitFactory.Text(panel, "2 / 12", KitFont.FredokaBold, 14, UIColors.Yellow, align: TextAlignmentOptions.Right);

            // 10. Icons.
            row = Row(safe, 26, spacing: 7);
            foreach (string icon in new[] { "icon_eye", "icon_free_move", "icon_flame", "icon_map", "icon_postcards", "coin", "circle_icon_cream" })
                KitFactory.Icon(row, icon, 26);
            KitFactory.Icon(row, "icon_lock", 26, UIColors.LockedGrey);
            KitFactory.Icon(row, "icon_lock_outline", 26, UIColors.Yellow);
            KitFactory.Icon(row, "icon_plane", 26, UIColors.Yellow);
            KitFactory.Icon(row, "icon_check", 26, UIColors.Green);

            EditorSceneManager.SaveScene(scene, TestScenePath);
        }

        private static Transform Row(Transform parent, float height, float spacing = 10)
        {
            RectTransform row = KitFactory.Rect("Row", parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return row;
        }

        private static GameObject LoadPrefab(string prefabName) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{KitFactory.PrefabFolder}/{prefabName}.prefab");

        private static RectTransform Instance(string prefabName, Transform parent, float width = -1)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab(prefabName), parent);
            var rt = (RectTransform)go.transform;
            if (width > 0) rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
            return rt;
        }

        private static void SetLabel(Component root, string text) =>
            root.GetComponentInChildren<TextMeshProUGUI>().text = text;

        private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);
        private static string PascalCase(string s) => string.Concat(Array.ConvertAll(s.Split('_'), Cap));

        // ─── Preview ─────────────────────────────────────────────────────────

        /// <summary>
        /// Renders the open scene's first canvas to a PNG at 3x the design size (1170x2532).
        /// Changes the canvas and camera to do so: don't save the scene afterwards.
        /// </summary>
        public static void RenderPreview(string outPath)
        {
            Camera cam = PreparePreview(Object.FindFirstObjectByType<Canvas>());
            CapturePreview(cam, outPath);
        }

        /// <summary>Preview pixels per design px; -previewScale N overrides it (1 shows how a low-density screen samples).</summary>
        public static int PreviewScale => int.TryParse(GetArg("-previewScale"), out int s) && s > 0 ? s : 3;

        /// <summary>
        /// Points the canvas at a 3x render texture sized to the design artboard. Keeps the
        /// canvas's own camera if it is in camera mode (world-space content such as board tiles
        /// is placed relative to it). Lay out anything size-dependent after this.
        /// </summary>
        public static Camera PreparePreview(Canvas canvas)
        {
            int width = (int)DesignWidth * PreviewScale, height = (int)DesignHeight * PreviewScale;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceCamera ? canvas.worldCamera : null;
            if (cam == null)
            {
                cam = new GameObject("PreviewCamera").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.orthographic = true;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10;
            }
            cam.targetTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);

            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = PreviewScale;
            RefreshLayout(canvas);
            return cam;
        }

        public static void CapturePreview(Camera cam, string outPath)
        {
            RefreshLayout(Object.FindFirstObjectByType<Canvas>());
            RenderTexture rt = cam.targetTexture;
            int width = rt.width, height = rt.height;

            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Debug.Log($"[UIKit] Preview written to {outPath}");
        }

        private static void RefreshLayout(Canvas canvas)
        {
            for (int i = 0; i < 3; i++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
                    t.ForceMeshUpdate(true, true);
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
            }
            Canvas.ForceUpdateCanvases();
        }

        public static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
