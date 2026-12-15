using System;
using System.Collections.Generic;
using PuzzleParty.Board;
using PuzzleParty.Levels;
using PuzzleParty.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PuzzleParty.EditorTools.UIKit
{
    /// <summary>
    /// Builds the redesigned in-game HUD (mockup G2) into GameScene's MainCanvas: map art
    /// background, top bar (city, level pill, moves card), the white board frame holding the
    /// Board object, and the booster bar. The Board object and its components are kept; the old
    /// HUD around it is deleted, and BoardController's uiElements are rewired to the new HUD.
    /// Safe to rerun.
    ///
    /// Batch mode (Unity closed):
    ///   Unity -batchmode -projectPath Client -executeMethod PuzzleParty.EditorTools.UIKit.GameHudBuilder.BuildBatch
    ///         [-previewOut /abs/path/game.png] -logFile - -quit
    /// </summary>
    public static class GameHudBuilder
    {
        public const string ScenePath = "Assets/Scenes/GameScene.unity";
        private const string PreviewLevelArt = "Assets/Resources/Images/Maps/map_3.png";
        private const int PreviewLevel = 27;

        // Board frame (mockup: left/right 14, top 112; the booster bar starts at 696).
        private const float FrameTop = 112;
        private const float FrameBottom = 176;     // leaves room for the frame's drop shadow above the boosters
        private const float FrameSide = 14;
        private const float FrameInset = 14;       // 4px border + 10px padding
        private const float BoardAspect = 2f / 3f; // puzzle images are 2:3

        [MenuItem("PuzzleParty/UI Kit/Build Game HUD")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void BuildBatch()
        {
            try
            {
                Build();
                string previewOut = UIKitBuilder.GetArg("-previewOut");
                if (previewOut != null) RenderPreview(previewOut);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);

            var controller = Object.FindFirstObjectByType<BoardController>();
            if (controller == null) throw new InvalidOperationException("No BoardController in GameScene");
            GameObject board = controller.gameObject;
            Canvas canvas = board.GetComponentInParent<Canvas>().rootCanvas;
            Transform root = canvas.transform;

            // Keep the Board, clear everything else off the canvas (old HUD, or a previous build).
            board.transform.SetParent(root, false);
            var old = new List<GameObject>();
            foreach (Transform child in root)
                if (child != board.transform) old.Add(child.gameObject);
            foreach (GameObject go in old) Object.DestroyImmediate(go);

            var layout = root.GetComponent<VerticalLayoutGroup>();
            if (layout != null) Object.DestroyImmediate(layout);

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(UIKitBuilder.DesignWidth, UIKitBuilder.DesignHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100;

            KitCoverImage art = BuildBackground(root);

            RectTransform hud = KitFactory.Rect("Hud", root);
            KitFactory.Stretch(hud);
            hud.gameObject.AddComponent<SafeArea>();

            BuildTopBar(hud, out TextMeshProUGUI title, out TextMeshProUGUI levelNumber, out TextMeshProUGUI moves);
            RectTransform boardArea = BuildBoardFrame(hud);
            BuildBoosterBar(hud, out Button peek, out Button freeMove);

            // The Board fills the frame's inner area; its own old frame sprite is replaced by the card.
            var boardRect = (RectTransform)board.transform;
            boardRect.SetParent(boardArea, false);
            KitFactory.Stretch(boardRect);
            var boardImage = board.GetComponent<Image>();
            if (boardImage != null) boardImage.enabled = false;

            var so = new SerializedObject(controller);
            so.FindProperty("uiElements.movesText").objectReferenceValue = moves;
            so.FindProperty("uiElements.levelTitleText").objectReferenceValue = title;
            so.FindProperty("uiElements.levelNumberText").objectReferenceValue = levelNumber;
            so.FindProperty("uiElements.backgroundArt").objectReferenceValue = art;
            so.FindProperty("uiElements.completePuzzleButton").objectReferenceValue = peek;
            so.FindProperty("uiElements.slotButton").objectReferenceValue = freeMove;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[UIKit] Game HUD built");
        }

        private static KitCoverImage BuildBackground(Transform root)
        {
            RectTransform bg = KitFactory.Rect("Background", root);
            KitFactory.Stretch(bg);
            bg.SetAsFirstSibling();
            var sky = bg.gameObject.AddComponent<Image>();
            sky.color = UIColors.Sky;
            sky.raycastTarget = false;

            RectTransform artRect = KitFactory.Rect("MapArt", bg);
            KitFactory.Stretch(artRect);
            var artImage = artRect.gameObject.AddComponent<Image>();
            artImage.raycastTarget = false;
            artRect.gameObject.AddComponent<AspectRatioFitter>();
            var art = artRect.gameObject.AddComponent<KitCoverImage>();
            art.SetSprite(AssetDatabase.LoadAssetAtPath<Sprite>(PreviewLevelArt)); // placeholder; set per level

            RectTransform tint = KitFactory.Rect("Tint", bg);
            KitFactory.Stretch(tint);
            var tintImage = tint.gameObject.AddComponent<Image>();
            tintImage.sprite = KitFactory.Sprite("overlay_play");
            tintImage.raycastTarget = false;
            return art;
        }

        private static void BuildTopBar(Transform hud, out TextMeshProUGUI title, out TextMeshProUGUI levelNumber, out TextMeshProUGUI moves)
        {
            RectTransform bar = KitFactory.Rect("TopBar", hud);
            bar.anchorMin = new Vector2(0, 1);
            bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(0.5f, 1);
            bar.offsetMin = new Vector2(16, -16 - 58);
            bar.offsetMax = new Vector2(-16, -16);

            // Left slot left empty on purpose (pause button removed for now; keeps the title centred).

            // City name with the level pill under it.
            title = KitFactory.Text(bar, "Caracas", KitFont.LuckiestGuy, 32, Color.white, KitStroke.StrokeShadow, name: "CityName");
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 1);
            titleRect.pivot = new Vector2(0.5f, 1);
            titleRect.sizeDelta = new Vector2(230, 38);
            titleRect.anchoredPosition = Vector2.zero;
            title.enableAutoSizing = true;   // long names ("Rio de Janeiro") shrink to fit
            title.fontSizeMin = 20;
            title.fontSizeMax = 32;

            var pillGo = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>($"{KitFactory.PrefabFolder}/Pill_White_Small.prefab"), bar);
            var pill = (RectTransform)pillGo.transform;
            pill.name = "LevelPill";
            pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 1);
            pill.pivot = new Vector2(0.5f, 1);
            pill.anchoredPosition = new Vector2(0, -38);
            levelNumber = pill.GetComponentInChildren<TextMeshProUGUI>();
            levelNumber.text = "Level 27";

            // Moves card: yellow face, count over a small MOVES label.
            RectTransform card = KitFactory.Rect("MovesCard", bar, 64, 58);
            card.anchorMin = card.anchorMax = new Vector2(1, 1);
            card.pivot = new Vector2(1, 1);
            card.anchoredPosition = Vector2.zero;
            KitFactory.KitImage(card, "btn_medium_yellow");

            moves = KitFactory.Text(card, "42", KitFont.LuckiestGuy, 24, Color.white, KitStroke.Stroke, name: "MovesValue");
            moves.rectTransform.sizeDelta = new Vector2(60, 28);
            moves.rectTransform.anchoredPosition = new Vector2(0, 6);

            TextMeshProUGUI label = KitFactory.Text(card, "MOVES", KitFont.FredokaBold, 10, UIColors.Navy, name: "MovesLabel");
            label.characterSpacing = 6; // 0.06em
            label.rectTransform.sizeDelta = new Vector2(60, 12);
            label.rectTransform.anchoredPosition = new Vector2(0, -12);
        }

        /// <summary>White card around the board; returns the inner area the Board fills.</summary>
        private static RectTransform BuildBoardFrame(Transform hud)
        {
            RectTransform slot = KitFactory.Rect("BoardSlot", hud);
            KitFactory.Stretch(slot, FrameSide, FrameBottom, FrameSide, FrameTop);

            RectTransform frame = KitFactory.Rect("BoardFrame", slot);
            var fitter = frame.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            // Outer aspect of a 2:3 board plus the frame inset on each side, at the mockup's size.
            float innerWidth = UIKitBuilder.DesignWidth - 2 * FrameSide - 2 * FrameInset;
            float innerHeight = innerWidth / BoardAspect;
            fitter.aspectRatio = (innerWidth + 2 * FrameInset) / (innerHeight + 2 * FrameInset);
            KitFactory.KitImage(frame, "card_white");

            RectTransform area = KitFactory.Rect("BoardArea", frame);
            KitFactory.Stretch(area, FrameInset, FrameInset, FrameInset, FrameInset);
            return area;
        }

        private static void BuildBoosterBar(Transform hud, out Button peek, out Button freeMove)
        {
            RectTransform bar = KitFactory.Rect("BoosterBar", hud);
            bar.anchorMin = new Vector2(0, 0);
            bar.anchorMax = new Vector2(1, 0);
            bar.pivot = new Vector2(0.5f, 0);
            bar.offsetMin = new Vector2(18, 70);
            bar.offsetMax = new Vector2(-18, 70 + 78);

            var layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            peek = Booster(bar, "Peek", "icon_eye");
            freeMove = Booster(bar, "Free move", "icon_free_move");
        }

        private static Button Booster(Transform parent, string label, string icon)
        {
            Button button = KitFactory.Button(parent, "yellow", KitButtonSize.Big, null, 100);
            button.name = "Booster_" + label.Replace(" ", "");

            // Icon in a cream circle + label, centred above the bevel.
            RectTransform content = KitFactory.Rect("Content", button.transform);
            KitFactory.Stretch(content, 6, 6, 6, 0);
            var group = content.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 8;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;

            Image circle = KitFactory.Icon(content, "circle_icon_cream", 40);
            circle.name = "IconCircle";
            KitFactory.Icon(circle.transform, icon, 26);
            KitFactory.Text(content, label, KitFont.LuckiestGuy, 17, Color.white, KitStroke.Stroke);

            // Lock badge where the mockup puts the count badge.
            RectTransform badge = KitFactory.Rect("LockBadge", button.transform, 28, 28);
            badge.anchorMin = badge.anchorMax = new Vector2(1, 1);
            badge.anchoredPosition = new Vector2(-6, -4);
            KitFactory.KitImage(badge, "pill_outlined_grey");
            KitFactory.Icon(badge, "icon_lock", 14, UIColors.Hex("4A5A70"));
            badge.gameObject.SetActive(false);

            var view = button.gameObject.AddComponent<BoosterButtonView>();
            var so = new SerializedObject(view);
            so.FindProperty("lockBadge").objectReferenceValue = badge.gameObject;
            so.FindProperty("content").objectReferenceValue = group;
            so.ApplyModifiedPropertiesWithoutUndo();
            return button;
        }

        // ─── Preview ─────────────────────────────────────────────────────────

        /// <summary>
        /// Renders GameScene with a real level laid out by BoardView (tiles measured into the
        /// frame), with Free move locked to show that state. Not saved. Pass -previewSelect to
        /// also show a selected tile.
        /// </summary>
        public static void RenderPreview(string outPath)
        {
            EditorSceneManager.OpenScene(ScenePath);
            var controller = Object.FindFirstObjectByType<BoardController>();
            Canvas canvas = controller.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = UIKitBuilder.PreparePreview(canvas);

            Level level = new LevelService().GetLevel(PreviewLevel);
            var manager = new BoardManager(level);
            manager.Init();
            controller.GetComponent<BoardView>().Setup(level, manager.GetInitialBoard(), null, 0);

            var so = new SerializedObject(controller);
            ((TextMeshProUGUI)so.FindProperty("uiElements.levelTitleText").objectReferenceValue).text = level.Name;
            ((TextMeshProUGUI)so.FindProperty("uiElements.movesText").objectReferenceValue).text = level.Moves.ToString();
            var freeMove = (Button)so.FindProperty("uiElements.slotButton").objectReferenceValue;
            freeMove.GetComponent<BoosterButtonView>().SetLocked(true);

            // -previewSelect: also show the Free move selection on a tile, animations finished.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-previewSelect") >= 0)
            {
                controller.GetComponent<BoardView>().ShowTileSelectedForSwap(3, 0);
                DG.Tweening.DOTween.CompleteAll();
            }

            UIKitBuilder.CapturePreview(cam, outPath);
        }
    }
}
