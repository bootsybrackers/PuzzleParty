using System;
using PuzzleParty.UI;
using PuzzleParty.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PuzzleParty.EditorTools.UIKit
{
    /// <summary>
    /// Rebuilds the splash (studio logo) and loading (game logo and progress) scenes' canvases
    /// in the kit's style. No mockups for these: they follow the kit's colours, fonts and
    /// sprites. Safe to rerun.
    ///
    /// Batch mode (Unity closed):
    ///   Unity -batchmode -projectPath Client -executeMethod PuzzleParty.EditorTools.UIKit.BootScreensBuilder.BuildBatch
    ///         [-previewOut /abs/path/dir] -logFile - -quit     (writes splash.png and loading.png there)
    /// </summary>
    public static class BootScreensBuilder
    {
        private const string SplashScene = "Assets/Scenes/SplashScene.unity";
        private const string LoadingScene = "Assets/Scenes/LoadingScene.unity";
        private static readonly Color Cream = UIColors.Hex("FFFDF6");

        [MenuItem("PuzzleParty/UI Kit/Build Splash and Loading")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildSplash();
            BuildLoading();
        }

        public static void BuildBatch()
        {
            try
            {
                string previewDir = UIKitBuilder.GetArg("-previewOut");
                BuildSplash();
                if (previewDir != null) Preview(SplashScene, $"{previewDir}/splash.png");
                BuildLoading();
                if (previewDir != null) Preview(LoadingScene, $"{previewDir}/loading.png");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Opens the scene and empties the named canvas, set to the kit's reference size.</summary>
        private static Transform ClearCanvas(string scenePath, string canvasName, out Scene scene)
        {
            scene = EditorSceneManager.OpenScene(scenePath);
            Canvas canvas = null;
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == canvasName) canvas = go.GetComponent<Canvas>();
            if (canvas == null) throw new InvalidOperationException($"No {canvasName} in {scenePath}");

            Transform root = canvas.transform;
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(UIKitBuilder.DesignWidth, UIKitBuilder.DesignHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100;
            return root;
        }

        private static void Save(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ─── Splash: the studio logo on cream ────────────────────────────────

        public static void BuildSplash()
        {
            Transform root = ClearCanvas(SplashScene, "MainCanvas", out Scene scene);

            RectTransform bg = KitFactory.Rect("Background", root);
            KitFactory.Stretch(bg);
            bg.gameObject.AddComponent<Image>().color = Cream;

            RectTransform logo = KitFactory.Rect("Logo", root, 260, 260);
            Image logoImage = logo.gameObject.AddComponent<Image>();
            logoImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Images/slamdunk_logo.png");
            logoImage.preserveAspect = true;
            logoImage.raycastTarget = false;

            var controller = KitFactory.Rect("SplashController", root).gameObject.AddComponent<SplashController>();
            var so = new SerializedObject(controller);
            so.FindProperty("logoImage").objectReferenceValue = logoImage;
            so.ApplyModifiedPropertiesWithoutUndo();

            Save(scene);
            Debug.Log("[UIKit] Splash built");
        }

        // ─── Loading: map art, the game logo, a progress bar with a plane ────

        public static void BuildLoading()
        {
            Transform root = ClearCanvas(LoadingScene, "LoadingCanvas", out Scene scene);

            RectTransform bg = KitFactory.Rect("Background", root);
            KitFactory.Stretch(bg);
            bg.gameObject.AddComponent<Image>().color = UIColors.Sky;
            RectTransform art = KitFactory.Rect("MapArt", bg);
            KitFactory.Stretch(art);
            art.gameObject.AddComponent<Image>().raycastTarget = false;
            art.gameObject.AddComponent<AspectRatioFitter>();
            art.gameObject.AddComponent<KitCoverImage>().SetSprite(
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Images/Maps/map_1.png"));
            RectTransform tint = KitFactory.Rect("Tint", bg);
            KitFactory.Stretch(tint);
            Image tintImage = tint.gameObject.AddComponent<Image>();
            tintImage.sprite = KitFactory.Sprite("overlay_play");
            tintImage.raycastTarget = false;

            RectTransform content = KitFactory.Rect("Content", root);
            KitFactory.Stretch(content);
            content.gameObject.AddComponent<SafeArea>();

            // The game's stamp logo, tilted like a stuck-on stamp.
            RectTransform logo = KitFactory.Rect("Logo", content, 290, 290);
            logo.anchorMin = logo.anchorMax = new Vector2(0.5f, 1);
            logo.anchoredPosition = new Vector2(0, -330);
            logo.localRotation = Quaternion.Euler(0, 0, 3);
            Image logoImage = logo.gameObject.AddComponent<Image>();
            logoImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Images/puzzle_planet_logo.png");
            logoImage.preserveAspect = true;
            logoImage.raycastTarget = false;
            logo.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -8);

            // Progress bar with a plane riding the end of the fill.
            RectTransform bar = KitFactory.Rect("ProgressBar", content);
            bar.anchorMin = new Vector2(0, 0);
            bar.anchorMax = new Vector2(1, 0);
            bar.pivot = new Vector2(0.5f, 0);
            bar.offsetMin = new Vector2(56, 150);
            bar.offsetMax = new Vector2(-56, 150 + 22);
            KitFactory.KitImage(bar, "progress_track");
            RectTransform fill = KitFactory.Rect("Fill", bar);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0.55f, 1);
            fill.offsetMin = new Vector2(3, 3);
            fill.offsetMax = new Vector2(-3, -3);
            Image fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = KitFactory.Sprite("progress_fill");
            fillImage.type = Image.Type.Sliced;
            fillImage.raycastTarget = false;

            RectTransform plane = KitFactory.Rect("Plane", bar, 34, 34);
            plane.anchorMin = plane.anchorMax = new Vector2(0.55f, 0.5f);
            plane.anchoredPosition = new Vector2(0, 2);
            Image planeImage = plane.gameObject.AddComponent<Image>();
            planeImage.sprite = KitFactory.Sprite("icon_plane_red");
            planeImage.preserveAspect = true;
            planeImage.raycastTarget = false;

            TextMeshProUGUI status = KitFactory.Text(content, "Boarding...", KitFont.LuckiestGuy, 24, Color.white, KitStroke.StrokeShadow, name: "Status");
            status.rectTransform.anchorMin = new Vector2(0, 0);
            status.rectTransform.anchorMax = new Vector2(1, 0);
            status.rectTransform.pivot = new Vector2(0.5f, 0);
            status.rectTransform.offsetMin = new Vector2(20, 186);
            status.rectTransform.offsetMax = new Vector2(-20, 186 + 30);

            var controller = KitFactory.Rect("LoadingController", root).gameObject.AddComponent<LoadingSceneController>();
            var so = new SerializedObject(controller);
            so.FindProperty("loadingText").objectReferenceValue = status;
            so.FindProperty("progressFill").objectReferenceValue = fill;
            so.FindProperty("plane").objectReferenceValue = plane;
            so.FindProperty("logo").objectReferenceValue = logo;
            so.ApplyModifiedPropertiesWithoutUndo();

            Save(scene);
            Debug.Log("[UIKit] Loading built");
        }

        private static void Preview(string scenePath, string outPath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath);
            Canvas canvas = null;
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.GetComponent<Canvas>() != null && go.name != "EventSystem") canvas = go.GetComponent<Canvas>();
            Camera cam = UIKitBuilder.PreparePreview(canvas);
            UIKitBuilder.CapturePreview(cam, outPath);
        }
    }
}
