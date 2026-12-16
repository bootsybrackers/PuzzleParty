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
    /// Board object, the booster bar, and the streak intro shown before each level (G2a). The
    /// Board object and its components are kept; the old HUD around it and the old level banner
    /// are deleted, and BoardController's uiElements are rewired to the new HUD. Safe to rerun.
    ///
    /// Draw order: board tiles are world-space sprites (sorting order 10) above the canvas. The
    /// streak intro's dim covers them (order 30); the top bar and booster bar stay above it (40),
    /// and the intro's flying rewards above those (50).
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

        private const int IntroSortingOrder = 30;
        private const int HudBarSortingOrder = 40;
        private const int IntroFxSortingOrder = 50;
        private const string OldBannerCanvas = "BannerCanvas";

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

            DeleteOldBanner();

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

            RectTransform boardArea = BuildBoardFrame(hud);
            RectTransform topBar = BuildTopBar(hud, out TextMeshProUGUI title, out TextMeshProUGUI levelNumber,
                out TextMeshProUGUI moves, out GameObject movesBonus);
            RectTransform boosterBar = BuildBoosterBar(hud, out Button peek, out Button freeMove);
            DrawAbove(topBar, HudBarSortingOrder);
            DrawAbove(boosterBar, HudBarSortingOrder);
            StreakIntroView intro = BuildStreakIntro(root, movesBonus, boosterBar.gameObject.AddComponent<CanvasGroup>());

            // The Board fills the frame's inner area; its own old frame sprite is replaced by the card.
            var boardRect = (RectTransform)board.transform;
            boardRect.SetParent(boardArea, false);
            KitFactory.Stretch(boardRect);
            var boardImage = board.GetComponent<Image>();
            if (boardImage != null)
            {
                // Drop the old asset pack's frame sprite. Through SerializedObject: once the asset
                // is deleted, Image.sprite already reads null and assigning null is a no-op.
                var imageSo = new SerializedObject(boardImage);
                imageSo.FindProperty("m_Sprite").objectReferenceValue = null;
                imageSo.ApplyModifiedPropertiesWithoutUndo();
                boardImage.enabled = false;
            }

            var so = new SerializedObject(controller);
            so.FindProperty("uiElements.movesText").objectReferenceValue = moves;
            so.FindProperty("uiElements.levelTitleText").objectReferenceValue = title;
            so.FindProperty("uiElements.levelNumberText").objectReferenceValue = levelNumber;
            so.FindProperty("uiElements.backgroundArt").objectReferenceValue = art;
            so.FindProperty("uiElements.completePuzzleButton").objectReferenceValue = peek;
            so.FindProperty("uiElements.slotButton").objectReferenceValue = freeMove;
            so.FindProperty("uiElements.streakIntro").objectReferenceValue = intro;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameEndOverlayBuilder.Build();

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

        private static RectTransform BuildTopBar(Transform hud, out TextMeshProUGUI title, out TextMeshProUGUI levelNumber,
            out TextMeshProUGUI moves, out GameObject movesBonus)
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

            // "+20" badge hanging off the card's bottom-left, shown by the streak intro (G2a).
            RectTransform bonus = KitFactory.Pill(card, "pill_outlined_green", 24, $"+{BoardController.StreakBonusMoves}",
                KitFont.LuckiestGuy, 15, Color.white, 11, 11, stroke: KitStroke.Stroke);
            bonus.name = "MovesBonus";
            bonus.anchorMin = bonus.anchorMax = Vector2.zero;
            bonus.pivot = Vector2.zero;
            bonus.anchoredPosition = new Vector2(-26, -22);
            bonus.gameObject.SetActive(false);
            movesBonus = bonus.gameObject;
            return bar;
        }

        /// <summary>
        /// White card around the board with a navy well inside it (holes in the puzzle show the
        /// well, not white); returns the inner area the Board fills.
        /// </summary>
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

            RectTransform well = KitFactory.Rect("Well", frame);
            KitFactory.Stretch(well, FrameInset, FrameInset, FrameInset, FrameInset);
            Image wellImage = well.gameObject.AddComponent<Image>();
            wellImage.sprite = KitFactory.Sprite("mask_round12");
            wellImage.type = Image.Type.Sliced;
            wellImage.pixelsPerUnitMultiplier = 2f; // 6px corners
            wellImage.color = UIColors.Navy;
            wellImage.raycastTarget = false;

            RectTransform area = KitFactory.Rect("BoardArea", frame);
            KitFactory.Stretch(area, FrameInset, FrameInset, FrameInset, FrameInset);
            return area;
        }

        private static RectTransform BuildBoosterBar(Transform hud, out Button peek, out Button freeMove)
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
            return bar;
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

        // ─── Streak intro (G2a) ──────────────────────────────────────────────

        private static readonly (string label, string icon, string lockedHint)[] IntroRewards =
        {
            ("Peek", "icon_eye", "Win 1 first try"),
            ("Extra moves", null, "Win 2 in a row"),
            ("Free move", "icon_free_move", "Win 3 in a row"),
        };

        private static StreakIntroView BuildStreakIntro(Transform root, GameObject movesBonus, CanvasGroup boosterBarGroup)
        {
            // Full-bleed dim that takes the "tap anywhere" tap.
            RectTransform intro = KitFactory.Rect("StreakIntro", root);
            KitFactory.Stretch(intro);
            DrawAbove(intro, IntroSortingOrder);
            var group = intro.gameObject.AddComponent<CanvasGroup>();
            var dim = intro.gameObject.AddComponent<Image>();
            dim.color = new Color(14 / 255f, 28 / 255f, 52 / 255f, 0.55f);

            RectTransform content = KitFactory.Rect("Content", intro);
            KitFactory.Stretch(content);
            content.gameObject.AddComponent<SafeArea>();

            // Ribbon: 12px past both screen edges, top 292, tilted about its centre (CSS rotate(-3deg):
            // counter-clockwise, which is positive in Unity).
            const float ribbonHeight = 160;
            RectTransform ribbon = KitFactory.Rect("Ribbon", content);
            ribbon.anchorMin = new Vector2(0, 1);
            ribbon.anchorMax = new Vector2(1, 1);
            ribbon.pivot = new Vector2(0.5f, 0.5f);
            ribbon.sizeDelta = new Vector2(24, ribbonHeight);
            ribbon.anchoredPosition = new Vector2(0, -292 - ribbonHeight / 2);
            ribbon.localRotation = Quaternion.Euler(0, 0, 3);
            KitFactory.KitImage(ribbon, "ribbon_red");

            // Row 1: flame, "Win streak!", "2 / 3" pill (border 4 + padding 12 from the top).
            RectTransform titleRow = KitFactory.Rect("TitleRow", ribbon, 300, 34);
            titleRow.anchorMin = titleRow.anchorMax = new Vector2(0.5f, 1);
            titleRow.pivot = new Vector2(0.5f, 1);
            titleRow.anchoredPosition = new Vector2(0, -16);
            HorizontalRow(titleRow, 8, fitWidth: true);
            KitFactory.Icon(titleRow, "icon_flame", 34);
            TextMeshProUGUI title = KitFactory.Text(titleRow, "Win streak!", KitFont.LuckiestGuy, 30, Color.white, KitStroke.Stroke, name: "Title");
            title.rectTransform.sizeDelta = new Vector2(0, 34);
            RectTransform pill = KitFactory.Pill(titleRow, "pill_outlined_white", 24, "2 / 3", KitFont.FredokaBold, 14, UIColors.Navy, 13, 13);
            pill.name = "StreakPill";
            TextMeshProUGUI streakText = pill.GetComponentInChildren<TextMeshProUGUI>();

            // Row 2: three reward columns, 74 wide with 14 between, 10 below row 1.
            RectTransform rewardRow = KitFactory.Rect("Rewards", ribbon, 3 * 74 + 2 * 14, 92);
            rewardRow.anchorMin = rewardRow.anchorMax = new Vector2(0.5f, 1);
            rewardRow.pivot = new Vector2(0.5f, 1);
            rewardRow.anchoredPosition = new Vector2(0, -60);

            // Effects canvas above the HUD bars: flying tokens and their sparkle trails.
            RectTransform fx = KitFactory.Rect("Fx", intro);
            KitFactory.Stretch(fx);
            DrawAbove(fx, IntroFxSortingOrder, raycasts: false);
            RectTransform sparkles = KitFactory.Rect("Sparkles", fx);
            KitFactory.Stretch(sparkles);
            sparkles.localScale = Vector3.one * 0.4f; // SparkleTrailEffect's sizes were tuned for a 1080-wide canvas

            var rewards = new StreakIntroView.Reward[IntroRewards.Length];
            for (int i = 0; i < IntroRewards.Length; i++)
                rewards[i] = BuildReward(rewardRow, fx, i);

            // "Tap anywhere to start" (top 520).
            RectTransform hint = KitFactory.Pill(content, "pill_outlined_white_drop", 31, "Tap anywhere to start",
                KitFont.FredokaBold, 14, UIColors.Navy, 19, 19);
            hint.name = "TapHint";
            hint.anchorMin = hint.anchorMax = new Vector2(0.5f, 1);
            hint.pivot = new Vector2(0.5f, 1);
            hint.anchoredPosition = new Vector2(0, -520);
            var hintGroup = hint.gameObject.AddComponent<CanvasGroup>();

            var view = intro.gameObject.AddComponent<StreakIntroView>();
            var so = new SerializedObject(view);
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("ribbon").objectReferenceValue = ribbon;
            so.FindProperty("streakText").objectReferenceValue = streakText;
            so.FindProperty("tapHint").objectReferenceValue = hintGroup;
            so.FindProperty("sparkleParent").objectReferenceValue = sparkles;
            so.FindProperty("movesBonusBadge").objectReferenceValue = movesBonus;
            SerializedProperty hudGroups = so.FindProperty("hudGroups");
            hudGroups.arraySize = 1;
            hudGroups.GetArrayElementAtIndex(0).objectReferenceValue = boosterBarGroup;
            SerializedProperty list = so.FindProperty("rewards");
            list.arraySize = rewards.Length;
            for (int i = 0; i < rewards.Length; i++)
            {
                SerializedProperty r = list.GetArrayElementAtIndex(i);
                r.FindPropertyRelative("earned").objectReferenceValue = rewards[i].earned;
                r.FindPropertyRelative("locked").objectReferenceValue = rewards[i].locked;
                r.FindPropertyRelative("disc").objectReferenceValue = rewards[i].disc;
                r.FindPropertyRelative("token").objectReferenceValue = rewards[i].token;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            intro.gameObject.SetActive(false); // BoardView shows it at level start
            return view;
        }

        private static StreakIntroView.Reward BuildReward(Transform row, Transform fx, int index)
        {
            var (label, icon, lockedHint) = IntroRewards[index];
            RectTransform column = KitFactory.Rect($"Reward_{index + 1}", row, 74, 92);
            column.anchorMin = column.anchorMax = new Vector2(0, 1);
            column.pivot = new Vector2(0, 1);
            column.anchoredPosition = new Vector2(index * (74 + 14), 0);

            // Earned: glowing gold disc with the reward and a check badge, label in outlined white.
            RectTransform earned = KitFactory.Rect("Earned", column);
            KitFactory.Stretch(earned);
            RectTransform disc = RewardDisc(earned, "reward_gold");
            RewardContent(disc, icon, 30, 20, Color.white, KitStroke.Stroke);
            RectTransform check = KitFactory.Rect("Check", disc, 24, 24);
            check.anchorMin = check.anchorMax = check.pivot = Vector2.one;
            check.anchoredPosition = new Vector2(8, 6);
            check.gameObject.AddComponent<Image>().sprite = KitFactory.Sprite("badge_check");
            check.GetComponent<Image>().raycastTarget = false;
            RewardLabel(earned, label, 12, KitStroke.Stroke);

            // Locked: dashed disc with a lock, and what it takes to earn it.
            RectTransform locked = KitFactory.Rect("Locked", column);
            KitFactory.Stretch(locked);
            RectTransform lockedDisc = RewardDisc(locked, "reward_locked");
            KitFactory.Icon(lockedDisc, "icon_lock", 22);
            RewardLabel(locked, lockedHint, 11, KitStroke.None);
            locked.gameObject.SetActive(false);

            // Token that flies to the target: small gold disc with the same reward.
            RectTransform token = KitFactory.Rect($"Token_{index + 1}", fx, 34, 34);
            KitFactory.KitImage(token, "token_gold");
            RewardContent(token, icon, 18, 11, UIColors.Navy, KitStroke.None);
            token.gameObject.SetActive(false);

            return new StreakIntroView.Reward { earned = earned.gameObject, locked = locked.gameObject, disc = disc, token = token };
        }

        private static RectTransform RewardDisc(Transform parent, string sprite)
        {
            RectTransform disc = KitFactory.Rect("Disc", parent, 62, 62);
            disc.anchorMin = disc.anchorMax = new Vector2(0.5f, 1);
            disc.pivot = new Vector2(0.5f, 1);
            disc.anchoredPosition = Vector2.zero;
            KitFactory.KitImage(disc, sprite);
            return disc;
        }

        /// <summary>The reward's icon, or "+20" for the extra moves.</summary>
        private static void RewardContent(Transform disc, string icon, float iconSize, float textSize, Color textColor, KitStroke stroke)
        {
            if (icon != null)
            {
                KitFactory.Icon(disc, icon, iconSize);
                return;
            }
            TextMeshProUGUI text = KitFactory.Text(disc, $"+{BoardController.StreakBonusMoves}", KitFont.LuckiestGuy, textSize, textColor, stroke, name: "Bonus");
            text.rectTransform.sizeDelta = new Vector2(60, textSize + 4);
        }

        private static void RewardLabel(Transform parent, string text, float size, KitStroke stroke)
        {
            TextMeshProUGUI label = KitFactory.Text(parent, text, KitFont.FredokaBold, size, Color.white, stroke);
            RectTransform rt = label.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(84, 28);
            rt.anchoredPosition = new Vector2(0, -66);
            label.alignment = TextAlignmentOptions.Top;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.lineSpacing = -12;
        }

        private static void HorizontalRow(RectTransform row, float spacing, bool fitWidth)
        {
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            if (fitWidth)
                row.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        /// <summary>
        /// Gives the object its own canvas sorted above the board's tile sprites; with raycasts
        /// it gets its own GraphicRaycaster, as a nested sorted canvas needs one for taps.
        /// </summary>
        private static void DrawAbove(RectTransform rt, int sortingOrder, bool raycasts = true)
        {
            var canvas = rt.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            if (raycasts) rt.gameObject.AddComponent<GraphicRaycaster>();
        }

        /// <summary>
        /// Deletes the old level banner canvas (replaced by the streak intro), after logging any
        /// component outside it that still references something inside it.
        /// </summary>
        private static void DeleteOldBanner()
        {
            GameObject banner = null;
            foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == OldBannerCanvas) banner = go;
            if (banner == null) return;

            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.transform.IsChildOf(banner.transform)) continue;
                var so = new SerializedObject(mb);
                SerializedProperty p = so.GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || p.objectReferenceValue == null) continue;
                    Transform t = p.objectReferenceValue switch
                    {
                        Component c => c.transform,
                        GameObject g => g.transform,
                        _ => null,
                    };
                    if (t != null && t.IsChildOf(banner.transform))
                        Debug.LogWarning($"[UIKit] {mb.GetType().Name} on {mb.name} referenced {p.propertyPath} in {OldBannerCanvas}; it is being deleted");
                }
            }
            Object.DestroyImmediate(banner);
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

            // -previewIntro: the streak intro at streak 2, waiting for the tap (mockup G2a).
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-previewIntro") >= 0)
            {
                var intro = (StreakIntroView)so.FindProperty("uiElements.streakIntro").objectReferenceValue;
                intro.ShowWaitingForTap(2);
                ((TextMeshProUGUI)so.FindProperty("uiElements.movesText").objectReferenceValue).text =
                    (level.Moves + BoardController.StreakBonusMoves).ToString();
            }

            // -previewWin / -previewFail: the end-of-level overlay (mocks G3, and the out-of-moves card).
            bool win = Array.IndexOf(Environment.GetCommandLineArgs(), "-previewWin") >= 0;
            bool fail = Array.IndexOf(Environment.GetCommandLineArgs(), "-previewFail") >= 0;
            if (win || fail)
            {
                var overlay = Object.FindFirstObjectByType<GameEndOverlayController>(FindObjectsInactive.Include);
                Canvas overlayCanvas = overlay.GetComponentInParent<Canvas>(true);
                overlayCanvas.renderMode = RenderMode.ScreenSpaceCamera; // overlay canvases aren't in camera renders
                overlayCanvas.worldCamera = cam;
                overlayCanvas.planeDistance = 50;
                var overlayScaler = overlayCanvas.GetComponent<CanvasScaler>();
                overlayScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                overlayScaler.scaleFactor = UIKitBuilder.PreviewScale;
                overlay.gameObject.SetActive(true);
                var overlaySo = new SerializedObject(overlay);
                ((GameObject)overlaySo.FindProperty("successPanel").objectReferenceValue).SetActive(win);
                ((GameObject)overlaySo.FindProperty("failPanel").objectReferenceValue).SetActive(fail);
                if (win)
                    overlay.ShowPostcard(level, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Images/Maps/map_3.png"),
                        new PuzzleParty.Progressions.LevelResult { levelId = level.Id, coinsEarned = 18, movesLeft = 18, streak = 2 });
                else
                    overlay.ShowEGP(new PuzzleParty.EGP.EGPRound { price = 300, contents = new PuzzleParty.EGP.EGPContents { extraMoves = 5 } },
                        canAfford: true, null, null);
                DG.Tweening.DOTween.CompleteAll();
                Canvas.ForceUpdateCanvases();
            }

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
