using System;
using System.Collections;
using System.Collections.Generic;
using PuzzleParty.Levels;
using PuzzleParty.Maps;
using PuzzleParty.Postcards;
using PuzzleParty.UI;
using PuzzleParty.UI.Collection;
using PuzzleParty.UI.Departures;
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
    /// Builds the main menu (mockups G1/G4, the departures board) into MainMenuScene's
    /// MainMenuCanvas, replacing the atlas, plus the restyled map completion and out-of-content
    /// overlays. Everything on the canvas is rebuilt. Safe to rerun.
    ///
    /// Batch mode (Unity closed):
    ///   Unity -batchmode -projectPath Client -executeMethod PuzzleParty.EditorTools.UIKit.MainMenuBuilder.BuildBatch
    ///         [-previewOut /abs/path/menu.png [-previewOverlay map|eoc]] -logFile - -quit
    /// </summary>
    public static class MainMenuBuilder
    {
        public const string ScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string CanvasName = "MainMenuCanvas";

        private static readonly Color BoardLine = UIColors.Hex("2A2D33");
        private static readonly Color BoardText = UIColors.Hex("E6E8EC");
        private static readonly Color Dim = new Color(14 / 255f, 28 / 255f, 52 / 255f, 0.7f);

        // Departures board geometry (design px). Frame at left/right 12, top 146; 6px metal
        // frame, then the face with 8px padding (10 at the bottom).
        private const float BoardTop = 146, FramePad = 6, FacePad = 8;
        private const float HeaderH = 30, LabelsTop = 45, RowsTop = 62, RowH = 26, RowGap = 3;
        private const float FooterRule = 212, FooterTop = 221, FaceHeight = 268;
        private const int Rows = 5, LevelTiles = 2, CityTiles = 14, StatusTiles = 8, Lights = 12;

        [MenuItem("PuzzleParty/UI Kit/Build Main Menu")]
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
                if (previewOut != null) RenderPreview(previewOut, UIKitBuilder.GetArg("-previewOverlay"));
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
            Canvas canvas = null;
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == CanvasName) canvas = go.GetComponent<Canvas>();
            if (canvas == null) throw new InvalidOperationException($"No {CanvasName} in {ScenePath}");

            Transform root = canvas.transform;
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(UIKitBuilder.DesignWidth, UIKitBuilder.DesignHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100;

            var menu = KitFactory.Rect("MainMenu", root);
            KitFactory.Stretch(menu);
            var view = menu.gameObject.AddComponent<DeparturesView>();
            var viewSo = new SerializedObject(view);
            void Set(string field, Object value) => viewSo.FindProperty(field).objectReferenceValue = value;

            BuildBackground(menu, Set);
            RectTransform content = KitFactory.Rect("Content", menu);
            KitFactory.Stretch(content);
            content.gameObject.AddComponent<SafeArea>();

            BuildTopBar(content, Set);
            BuildBoard(content, Set, viewSo);

            // Reserved for event buttons (none yet): G1's row at top 590.
            KitFactory.TopStretch(KitFactory.Rect("EventSlots", content), 16, 90, 16, 590);

            BuildBottomButtons(content, Set);
            viewSo.ApplyModifiedPropertiesWithoutUndo();

            PostcardsView postcards = BuildPostcardsScreen(root);
            MapCompletionOverlayController mapOverlay = BuildMapCompletionOverlay(root, menu.gameObject);
            BuildEocOverlay(root);

            var controller = menu.gameObject.AddComponent<MainMenuController>();
            var so = new SerializedObject(controller);
            so.FindProperty("view").objectReferenceValue = view;
            so.FindProperty("mapCompletionOverlay").objectReferenceValue = mapOverlay;
            so.FindProperty("postcardsView").objectReferenceValue = postcards;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[UIKit] Main menu built");
        }

        // ─── Background and top ──────────────────────────────────────────────

        private static void BuildBackground(Transform menu, Action<string, Object> set)
        {
            RectTransform bg = KitFactory.Rect("Background", menu);
            KitFactory.Stretch(bg);
            bg.gameObject.AddComponent<Image>().color = UIColors.Sky;
            RectTransform art = KitFactory.Rect("MapArt", bg);
            KitFactory.Stretch(art);
            art.gameObject.AddComponent<Image>().raycastTarget = false;
            art.gameObject.AddComponent<AspectRatioFitter>();
            var cover = art.gameObject.AddComponent<KitCoverImage>();
            cover.SetSprite(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Images/Maps/map_3.png"));
            set("background", cover);
            RectTransform tint = KitFactory.Rect("Tint", bg);
            KitFactory.Stretch(tint);
            Image tintImage = tint.gameObject.AddComponent<Image>();
            tintImage.sprite = KitFactory.Sprite("overlay_menu");
            tintImage.raycastTarget = false;
        }

        private static void BuildTopBar(Transform content, Action<string, Object> set)
        {
            // Coins pill (left) and map pill (right), 40 high at top 16.
            RectTransform coins = KitFactory.Pill(content, "pill_white", 40, null, KitFont.FredokaBold, 18, UIColors.Navy, 6, 14, 8);
            coins.name = "CoinsPill";
            coins.anchorMin = coins.anchorMax = coins.pivot = new Vector2(0, 1);
            coins.anchoredPosition = new Vector2(16, -16);
            KitFactory.Icon(coins, "coin", 30);
            set("coinsText", KitFactory.Text(coins, "2,940", KitFont.FredokaBold, 18, UIColors.Navy, name: "Coins"));

            RectTransform mapPill = KitFactory.Pill(content, "pill_white", 40, null, KitFont.FredokaBold, 16, UIColors.Navy, 8, 14, 6);
            mapPill.name = "MapPill";
            mapPill.anchorMin = mapPill.anchorMax = mapPill.pivot = new Vector2(1, 1);
            mapPill.anchoredPosition = new Vector2(-16, -16);
            KitFactory.Icon(mapPill, "icon_map", 24);
            set("mapPillText", KitFactory.Text(mapPill, "Map 3", KitFont.FredokaBold, 16, UIColors.Navy, name: "Map"));

            TextMeshProUGUI title = KitFactory.Text(content, "South America", KitFont.LuckiestGuy, 40, Color.white, KitStroke.StrokeShadow, name: "MapTitle");
            KitFactory.TopStretch(title.rectTransform, 8, 46, 8, 72);
            title.enableAutoSizing = true;
            title.fontSizeMin = 26;
            title.fontSizeMax = 40;
            set("titleText", title);
        }

        // ─── Departures board ────────────────────────────────────────────────

        private static void BuildBoard(Transform content, Action<string, Object> set, SerializedObject so)
        {
            foreach (bool left in new[] { true, false })
            {
                RectTransform rod = KitFactory.Rect(left ? "HangerLeft" : "HangerRight", content, 6, 30);
                rod.anchorMin = rod.anchorMax = rod.pivot = new Vector2(left ? 0 : 1, 1);
                rod.anchoredPosition = new Vector2(left ? 74 : -74, -120);
                rod.gameObject.AddComponent<Image>().sprite = KitFactory.Sprite("board_hanger");
            }

            RectTransform frame = KitFactory.Rect("DeparturesBoard", content);
            KitFactory.TopStretch(frame, 12, FaceHeight + 2 * FramePad, 12, BoardTop);
            KitFactory.KitImage(frame, "board_frame");
            RectTransform face = KitFactory.Rect("Face", frame);
            KitFactory.Stretch(face, FramePad, FramePad, FramePad, FramePad);
            KitFactory.KitImage(face, "board_face");
            RectTransform inner = KitFactory.Rect("Inner", face);
            KitFactory.Stretch(inner, FacePad, 0, FacePad, 0);

            // Header: plane + DEPARTURES, TERMINAL n; rule under it.
            Image plane = KitFactory.Icon(inner, "icon_plane", 20, DeparturesView.Amber);
            KitFactory.TopLeft(plane.rectTransform, 4, FacePad + 5, 20, 20);
            TextMeshProUGUI departures = BoardLabel(inner, "DEPARTURES", 15, DeparturesView.Amber, 12, TextAlignmentOptions.MidlineLeft);
            KitFactory.TopLeft(departures.rectTransform, 30, FacePad, 200, HeaderH);
            TextMeshProUGUI terminal = BoardLabel(inner, "TERMINAL 3", 11, DeparturesView.Grey, 10, TextAlignmentOptions.MidlineRight);
            KitFactory.TopStretch(terminal.rectTransform, 0, HeaderH, 4, FacePad);
            set("terminalText", terminal);
            Rule(inner, FacePad + HeaderH);

            // Column labels.
            float levelX = 6, cityX = levelX + 23 + 8, dotX = cityX + 167 + 8, statusX = dotX + 8 + 8;
            foreach (var (text, x) in new[] { ("LVL", levelX), ("DESTINATION", cityX), ("STATUS", statusX) })
            {
                TextMeshProUGUI label = BoardLabel(inner, text, 9, DeparturesView.Grey, 8, TextAlignmentOptions.TopLeft);
                KitFactory.TopLeft(label.rectTransform, x, LabelsTop, 120, 13);
            }

            // Rows of flap tiles.
            SerializedProperty rows = so.FindProperty("rows");
            rows.arraySize = Rows;
            for (int r = 0; r < Rows; r++)
            {
                RectTransform row = KitFactory.Rect($"Row_{r + 1}", inner);
                KitFactory.TopStretch(row, 0, RowH, 0, RowsTop + r * (RowH + RowGap));
                Image rowBg = row.gameObject.AddComponent<Image>();
                rowBg.sprite = KitFactory.Sprite("board_row");
                rowBg.type = Image.Type.Sliced;
                rowBg.raycastTarget = false;

                SerializedProperty p = rows.GetArrayElementAtIndex(r);
                p.FindPropertyRelative("level").objectReferenceValue = Flaps(row, "Level", levelX, LevelTiles);
                p.FindPropertyRelative("destination").objectReferenceValue = Flaps(row, "Destination", cityX, CityTiles);
                p.FindPropertyRelative("status").objectReferenceValue = Flaps(row, "Status", statusX, StatusTiles);
                RectTransform dot = KitFactory.Rect("Dot", row, 8, 8);
                dot.anchorMin = dot.anchorMax = new Vector2(0, 0.5f);
                dot.anchoredPosition = new Vector2(dotX + 4, 0);
                KitFactory.KitImage(dot, "dot_grey");
                Image dotImage = dot.GetChild(0).GetComponent<Image>();
                dotImage.enabled = false;
                p.FindPropertyRelative("dot").objectReferenceValue = dotImage;
            }
            set("dotLanded", KitFactory.Sprite("dot_green"));
            set("dotBoarding", KitFactory.Sprite("dot_yellow"));
            set("dotOnHold", KitFactory.Sprite("dot_grey"));

            // Footer: lock, next map and when it departs, one landing light per level.
            Rule(inner, FooterRule);
            Image lockIcon = KitFactory.Icon(inner, "icon_lock_outline", 18, DeparturesView.Amber);
            KitFactory.TopLeft(lockIcon.rectTransform, 8, FooterTop + 9, 18, 18);
            const float columnX = 8 + 18 + 10;
            TextMeshProUGUI next = BoardLabel(inner, "NEXT: MAP 4", 11, BoardText, 6, TextAlignmentOptions.TopLeft);
            KitFactory.TopLeft(next.rectTransform, columnX, FooterTop, 120, 16);
            set("nextMapText", next);
            TextMeshProUGUI departs = BoardLabel(inner, "DEPARTS AFTER 12 LANDINGS", 11, DeparturesView.Grey, 6, TextAlignmentOptions.TopRight);
            KitFactory.TopStretch(departs.rectTransform, columnX, 16, 8, FooterTop);
            set("departsText", departs);

            SerializedProperty lights = so.FindProperty("lights");
            lights.arraySize = Lights;
            for (int i = 0; i < Lights; i++)
            {
                RectTransform light = KitFactory.Rect($"Light_{i + 1}", inner, 14, 14);
                light.anchorMin = light.anchorMax = new Vector2(0, 1);
                light.pivot = new Vector2(0.5f, 0.5f);
                light.anchoredPosition = new Vector2(columnX + 7 + i * 20, -(FooterTop + 21 + 7));
                KitFactory.KitImage(light, "light_off");
                lights.GetArrayElementAtIndex(i).objectReferenceValue = light.GetChild(0).GetComponent<Image>();
            }
            set("lightOn", KitFactory.Sprite("light_on"));
            set("lightOff", KitFactory.Sprite("light_off"));
            TextMeshProUGUI landed = BoardLabel(inner, "2/12", 13, DeparturesView.Green, 0, TextAlignmentOptions.MidlineRight);
            KitFactory.TopStretch(landed.rectTransform, columnX, 20, 8, FooterTop + 18);
            set("landedText", landed);
        }

        private static TextMeshProUGUI BoardLabel(Transform parent, string text, float size, Color color, float spacing, TextAlignmentOptions align)
        {
            TextMeshProUGUI label = KitFactory.Text(parent, text, KitFont.SpaceMonoBold, size, color, KitStroke.None, align, text);
            label.characterSpacing = spacing;
            return label;
        }

        private static void Rule(Transform inner, float y)
        {
            RectTransform rule = KitFactory.Rect("Rule", inner);
            KitFactory.TopStretch(rule, 0, 1, 0, y);
            rule.gameObject.AddComponent<Image>().color = BoardLine;
        }

        private static SplitFlapText Flaps(Transform row, string name, float x, int count)
        {
            RectTransform group = KitFactory.Rect(name, row, count * 12 - 1, 20);
            group.anchorMin = group.anchorMax = new Vector2(0, 0.5f);
            group.pivot = new Vector2(0, 0.5f);
            group.anchoredPosition = new Vector2(x, 0);
            var letters = new TextMeshProUGUI[count];
            for (int i = 0; i < count; i++)
            {
                RectTransform tile = KitFactory.FlapTile(group, ' ', DeparturesView.Amber);
                tile.anchorMin = tile.anchorMax = new Vector2(0, 0.5f);
                tile.anchoredPosition = new Vector2(i * 12 + 5.5f, 0);
                letters[i] = tile.GetComponentInChildren<TextMeshProUGUI>();
            }
            var flaps = group.gameObject.AddComponent<SplitFlapText>();
            var so = new SerializedObject(flaps);
            SerializedProperty list = so.FindProperty("letters");
            list.arraySize = count;
            for (int i = 0; i < count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = letters[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return flaps;
        }

        // ─── Bottom buttons ──────────────────────────────────────────────────

        private static void BuildBottomButtons(Transform content, Action<string, Object> set)
        {
            RectTransform bar = KitFactory.Rect("BottomButtons", content);
            bar.anchorMin = new Vector2(0, 0);
            bar.anchorMax = new Vector2(1, 0);
            bar.pivot = new Vector2(0.5f, 0);
            bar.offsetMin = new Vector2(18, 30);
            bar.offsetMax = new Vector2(-18, 30 + 78);

            // Postcards: icon over a small label, with the red new-postcards count.
            Button postcards = KitFactory.Button(bar, "yellow", KitButtonSize.Big, null, 80);
            postcards.name = "PostcardsButton";
            var postcardsRect = (RectTransform)postcards.transform;
            postcardsRect.anchorMin = postcardsRect.anchorMax = postcardsRect.pivot = new Vector2(0, 0.5f);
            postcardsRect.anchoredPosition = Vector2.zero;
            Image icon = KitFactory.Icon(postcards.transform, "icon_postcards", 38);
            icon.rectTransform.anchoredPosition = new Vector2(0, 8);
            TextMeshProUGUI label = KitFactory.Text(postcards.transform, "Postcards", KitFont.FredokaBold, 12, Color.white, KitStroke.Stroke);
            label.rectTransform.sizeDelta = new Vector2(76, 14);
            label.rectTransform.anchoredPosition = new Vector2(0, -19);
            RectTransform badge = KitFactory.Rect("NewBadge", postcards.transform, 26, 26);
            badge.anchorMin = badge.anchorMax = badge.pivot = Vector2.one;
            badge.anchoredPosition = new Vector2(10, 10);
            badge.gameObject.AddComponent<Image>().sprite = KitFactory.Sprite("badge_red");
            TextMeshProUGUI count = KitFactory.Text(badge, "1", KitFont.LuckiestGuy, 14, Color.white, name: "Count");
            count.rectTransform.sizeDelta = new Vector2(26, 20);
            badge.gameObject.SetActive(false);
            set("postcardsButton", postcards);
            set("newPostcardsBadge", badge.gameObject);
            set("newPostcardsText", count);

            Button play = KitFactory.Button(bar, "green", KitButtonSize.Big, "Level 27", 100);
            play.name = "PlayButton";
            var playRect = (RectTransform)play.transform;
            playRect.anchorMin = new Vector2(0, 0);
            playRect.anchorMax = new Vector2(1, 1);
            playRect.offsetMin = new Vector2(80 + 12, 0);
            playRect.offsetMax = Vector2.zero;
            set("playButton", play);
            set("playLabel", play.GetComponentInChildren<TextMeshProUGUI>());

            // "Caracas postcard added!" sitting on the buttons' top-left corner (G4).
            RectTransform added = KitFactory.Pill(bar, "pill_outlined_white_drop", 26, "Caracas postcard added!",
                KitFont.FredokaBold, 13, UIColors.Navy, 15, 15);
            added.name = "PostcardAdded";
            added.anchorMin = added.anchorMax = new Vector2(0, 1);
            added.pivot = new Vector2(0, 0);
            added.anchoredPosition = new Vector2(-2, 12);
            added.gameObject.SetActive(false);
            set("addedBadge", added);
            set("addedBadgeText", added.GetComponentInChildren<TextMeshProUGUI>());
        }

        // ─── Postcards collection (G5) ───────────────────────────────────────

        private const int GridSlots = 12;
        private static readonly Color MutedText = UIColors.Hex("5F7088");
        private static readonly Color LockGrey = UIColors.Hex("9AACC0");
        private static readonly Color LockedTab = UIColors.Hex("4A5A70");

        private static PostcardsView BuildPostcardsScreen(Transform root)
        {
            RectTransform screen = KitFactory.Rect("PostcardsScreen", root);
            KitFactory.Stretch(screen);
            var view = screen.gameObject.AddComponent<PostcardsView>();
            var so = new SerializedObject(view);
            void Set(string field, Object value) => so.FindProperty(field).objectReferenceValue = value;
            Set("group", screen.gameObject.AddComponent<CanvasGroup>());

            screen.gameObject.AddComponent<Image>().color = UIColors.Sky; // blocks the menu below
            RectTransform art = KitFactory.Rect("MapArt", screen);
            KitFactory.Stretch(art);
            art.gameObject.AddComponent<Image>().raycastTarget = false;
            art.gameObject.AddComponent<AspectRatioFitter>();
            var cover = art.gameObject.AddComponent<KitCoverImage>();
            cover.SetSprite(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Images/Maps/map_3.png"));
            Set("background", cover);
            RectTransform tint = KitFactory.Rect("Tint", screen);
            KitFactory.Stretch(tint);
            Image tintImage = tint.gameObject.AddComponent<Image>();
            tintImage.sprite = KitFactory.Sprite("overlay_play");
            tintImage.raycastTarget = false;

            RectTransform content = KitFactory.Rect("Content", screen);
            KitFactory.Stretch(content);
            content.gameObject.AddComponent<SafeArea>();

            // Header: back, title, count.
            Button back = KitFactory.Button(content, "red", KitButtonSize.Medium, null, 56);
            back.name = "BackButton";
            var backRect = (RectTransform)back.transform;
            backRect.anchorMin = backRect.anchorMax = backRect.pivot = new Vector2(0, 1);
            backRect.anchoredPosition = new Vector2(16, -16);
            Image chevron = KitFactory.Icon(back.transform, "icon_chevron_left", 24);
            chevron.rectTransform.anchoredPosition = new Vector2(0, 2);
            Set("backButton", back);
            TextMeshProUGUI title = KitFactory.Text(content, "Postcards", KitFont.LuckiestGuy, 36, Color.white, KitStroke.StrokeShadow, name: "Title");
            KitFactory.TopStretch(title.rectTransform, 80, 56, 80, 16);
            RectTransform count = KitFactory.Pill(content, "pill_white", 40, "2 / 12", KitFont.FredokaBold, 16, UIColors.Navy, 12, 12);
            count.name = "CountPill";
            count.anchorMin = count.anchorMax = count.pivot = new Vector2(1, 1);
            count.anchoredPosition = new Vector2(-16, -24);
            Set("countText", count.GetComponentInChildren<TextMeshProUGUI>());

            BuildTabs(content, so);
            BuildGrid(content, so);
            BuildNextMapPanel(content, Set);
            BuildDetail(screen, Set);

            so.ApplyModifiedPropertiesWithoutUndo();
            screen.gameObject.SetActive(false);
            return view;
        }

        private static void BuildTabs(Transform content, SerializedObject so)
        {
            RectTransform row = KitFactory.Rect("MapTabs", content);
            KitFactory.TopStretch(row, 16, 44, 16, 90);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            string[] unlockedSprites = { "pill_outlined_blue_drop", "pill_outlined_purple_drop" };
            int count = new MapService().GetAllMaps().Length;
            SerializedProperty tabs = so.FindProperty("tabs");
            tabs.arraySize = count;
            for (int i = 0; i < count; i++)
            {
                RectTransform tab = KitFactory.Rect($"Tab_{i + 1}", row, 80, 38);
                var hit = tab.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var button = tab.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                var size = tab.gameObject.AddComponent<LayoutElement>();
                size.preferredHeight = 38;
                var tabLayout = tab.gameObject.AddComponent<HorizontalLayoutGroup>();
                tabLayout.padding = new RectOffset(13, 13, 0, 0);
                tabLayout.spacing = 4;
                tabLayout.childAlignment = TextAnchor.MiddleCenter;
                tabLayout.childControlWidth = tabLayout.childControlHeight = true;
                tabLayout.childForceExpandWidth = tabLayout.childForceExpandHeight = false;
                tab.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

                GameObject selected = KitFactory.KitImage(tab, "tab_yellow", "SelectedBody").gameObject;
                GameObject unlocked = KitFactory.KitImage(tab, unlockedSprites[i % unlockedSprites.Length], "UnlockedBody").gameObject;
                GameObject locked = KitFactory.KitImage(tab, "pill_outlined_grey", "LockedBody").gameObject;
                Image lockIcon = KitFactory.Icon(tab, "icon_lock", 14, LockedTab);
                TextMeshProUGUI label = KitFactory.Text(tab, $"Map {i + 1}", KitFont.FredokaBold, 13, UIColors.Navy, name: "Label");
                TextMeshProUGUI selectedLabel = KitFactory.Text(tab, "South America", KitFont.LuckiestGuy, 13, Color.white, KitStroke.Stroke, name: "SelectedLabel");

                SerializedProperty p = tabs.GetArrayElementAtIndex(i);
                p.FindPropertyRelative("button").objectReferenceValue = button;
                p.FindPropertyRelative("selectedBody").objectReferenceValue = selected;
                p.FindPropertyRelative("unlockedBody").objectReferenceValue = unlocked;
                p.FindPropertyRelative("lockedBody").objectReferenceValue = locked;
                p.FindPropertyRelative("size").objectReferenceValue = size;
                p.FindPropertyRelative("label").objectReferenceValue = label;
                p.FindPropertyRelative("selectedLabel").objectReferenceValue = selectedLabel;
                p.FindPropertyRelative("lockIcon").objectReferenceValue = lockIcon.gameObject;
            }
        }

        private static void BuildGrid(Transform content, SerializedObject so)
        {
            const float top = 152, cellH = 96, gapX = 10, gapY = 12;
            float cellW = (UIKitBuilder.DesignWidth - 28 - 8 - 24 - 2 * gapX) / 3f;
            RectTransform card = KitFactory.Rect("Collection", content);
            KitFactory.TopStretch(card, 14, 8 + 14 + 16 + 4 * cellH + 3 * gapY, 14, top);
            KitFactory.KitImage(card, "card_white");

            RectTransform grid = KitFactory.Rect("Grid", card);
            KitFactory.Stretch(grid, 4 + 12, 4 + 16, 4 + 12, 4 + 14);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(cellW, cellH);
            layout.spacing = new Vector2(gapX, gapY);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
            layout.childAlignment = TextAnchor.UpperCenter;

            SerializedProperty slots = so.FindProperty("slots");
            slots.arraySize = GridSlots;
            for (int i = 0; i < GridSlots; i++)
                BuildSlot(grid, i, slots.GetArrayElementAtIndex(i));

            SerializedProperty stamps = so.FindProperty("stamps");
            stamps.arraySize = 2;
            stamps.GetArrayElementAtIndex(0).objectReferenceValue = KitFactory.Sprite("stamp_mini_red");
            stamps.GetArrayElementAtIndex(1).objectReferenceValue = KitFactory.Sprite("stamp_mini_blue");
        }

        private static void BuildSlot(Transform grid, int index, SerializedProperty p)
        {
            RectTransform slot = KitFactory.Rect($"Slot_{index + 1}", grid);
            var hit = slot.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = slot.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            slot.gameObject.AddComponent<KitButtonPress>();

            // Collected: a little postcard, alternately tilted (CSS -2deg / +2deg).
            RectTransform collected = KitFactory.Rect("Collected", slot);
            KitFactory.Stretch(collected);
            collected.localRotation = Quaternion.Euler(0, 0, index % 2 == 0 ? 2 : -2);
            KitFactory.KitImage(collected, "card_mini");
            RectTransform mask = KitFactory.Rect("PhotoMask", collected);
            KitFactory.TopStretch(mask, 7, 64, 7, 7);
            Image maskImage = mask.gameObject.AddComponent<Image>();
            maskImage.sprite = KitFactory.Sprite("mask_round12");
            maskImage.type = Image.Type.Sliced;
            maskImage.pixelsPerUnitMultiplier = 2f; // 6px corners
            maskImage.raycastTarget = false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            RectTransform photo = KitFactory.Rect("Photo", mask);
            KitFactory.Stretch(photo);
            photo.gameObject.AddComponent<Image>().raycastTarget = false;
            photo.gameObject.AddComponent<AspectRatioFitter>();
            var cover = photo.gameObject.AddComponent<KitCoverImage>();
            RectTransform stamp = KitFactory.Rect("Stamp", collected, 16, 18);
            stamp.anchorMin = stamp.anchorMax = stamp.pivot = Vector2.one;
            stamp.anchoredPosition = new Vector2(-9, -9);
            Image stampImage = KitFactory.KitImage(stamp, "stamp_mini_red");
            TextMeshProUGUI city = KitFactory.Text(collected, "Bogotá", KitFont.CaveatBold, 17, UIColors.Navy,
                KitStroke.None, TextAlignmentOptions.MidlineLeft, "City");
            KitFactory.TopStretch(city.rectTransform, 9, 18, 9, 74);
            city.enableAutoSizing = true;
            city.fontSizeMin = 11;
            city.fontSizeMax = 17;

            // Next stop: red dashed slot with a plane, the city and NEXT STOP.
            RectTransform next = KitFactory.Rect("NextStop", slot);
            KitFactory.Stretch(next);
            KitFactory.KitImage(next, "card_dashed_red");
            Image plane = KitFactory.Icon(next, "icon_plane_red", 28);
            plane.rectTransform.anchorMin = plane.rectTransform.anchorMax = new Vector2(0.5f, 1);
            plane.rectTransform.pivot = new Vector2(0.5f, 1);
            plane.rectTransform.anchoredPosition = new Vector2(0, -17);
            TextMeshProUGUI nextCity = KitFactory.Text(next, "Caracas", KitFont.FredokaBold, 13, UIColors.Navy, name: "City");
            KitFactory.TopStretch(nextCity.rectTransform, 4, 16, 4, 47);
            nextCity.enableAutoSizing = true;
            nextCity.fontSizeMin = 9;
            nextCity.fontSizeMax = 13;
            RectTransform tag = KitFactory.Rect("NextStopTag", next, 70, 16);
            tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 1);
            tag.pivot = new Vector2(0.5f, 1);
            tag.anchoredPosition = new Vector2(0, -65);
            Image tagImage = tag.gameObject.AddComponent<Image>();
            tagImage.sprite = KitFactory.Sprite("mask_round12");
            tagImage.type = Image.Type.Sliced;
            tagImage.pixelsPerUnitMultiplier = 1.5f; // 8px corners: a pill at 16 high
            tagImage.color = UIColors.Red;
            tagImage.raycastTarget = false;
            TextMeshProUGUI tagText = KitFactory.Text(tag, "NEXT STOP", KitFont.FredokaBold, 10, Color.white, name: "Label");
            KitFactory.Stretch(tagText.rectTransform);

            // Locked: grey dashed slot with a lock and the city.
            RectTransform locked = KitFactory.Rect("Locked", slot);
            KitFactory.Stretch(locked);
            KitFactory.KitImage(locked, "card_dashed_grey");
            Image lockIcon = KitFactory.Icon(locked, "icon_lock", 16, LockGrey);
            lockIcon.rectTransform.anchorMin = lockIcon.rectTransform.anchorMax = new Vector2(0.5f, 1);
            lockIcon.rectTransform.anchoredPosition = new Vector2(0, -36);
            TextMeshProUGUI lockedCity = KitFactory.Text(locked, "Cartagena", KitFont.FredokaSemiBold, 12, MutedText, name: "City");
            KitFactory.TopStretch(lockedCity.rectTransform, 6, 30, 6, 48);
            lockedCity.textWrappingMode = TextWrappingModes.Normal;
            lockedCity.alignment = TextAlignmentOptions.Top;
            lockedCity.lineSpacing = -14;

            next.gameObject.SetActive(false);
            locked.gameObject.SetActive(false);
            p.FindPropertyRelative("button").objectReferenceValue = button;
            p.FindPropertyRelative("collected").objectReferenceValue = collected.gameObject;
            p.FindPropertyRelative("photo").objectReferenceValue = cover;
            p.FindPropertyRelative("collectedCity").objectReferenceValue = city;
            p.FindPropertyRelative("stamp").objectReferenceValue = stampImage;
            p.FindPropertyRelative("nextStop").objectReferenceValue = next.gameObject;
            p.FindPropertyRelative("nextCity").objectReferenceValue = nextCity;
            p.FindPropertyRelative("locked").objectReferenceValue = locked.gameObject;
            p.FindPropertyRelative("lockedCity").objectReferenceValue = lockedCity;
        }

        private static void BuildNextMapPanel(Transform content, Action<string, Object> set)
        {
            RectTransform panel = KitFactory.Rect("NextMapPanel", content);
            panel.anchorMin = new Vector2(0, 0);
            panel.anchorMax = new Vector2(1, 0);
            panel.pivot = new Vector2(0.5f, 0);
            panel.offsetMin = new Vector2(18, 28);
            panel.offsetMax = new Vector2(-18, 28 + 82);
            KitFactory.KitImage(panel, "panel_navy");

            RectTransform tile = KitFactory.Rect("Tile", panel, 48, 48);
            tile.anchorMin = tile.anchorMax = new Vector2(0, 0.5f);
            tile.pivot = new Vector2(0, 0.5f);
            tile.anchoredPosition = new Vector2(18, 0);
            KitFactory.KitImage(tile, "tile_yellow");
            set("panelIcon", KitFactory.Icon(tile, "icon_lock", 22, UIColors.Navy));
            set("iconLocked", KitFactory.Sprite("icon_lock"));
            set("iconDone", KitFactory.Sprite("icon_check"));

            const float columnLeft = 18 + 48 + 12;
            TextMeshProUGUI title = KitFactory.Text(panel, "Unlock Map 4", KitFont.LuckiestGuy, 17, Color.white,
                KitStroke.None, TextAlignmentOptions.MidlineLeft, "Title");
            KitFactory.TopStretch(title.rectTransform, columnLeft, 20, 18, 20);
            set("panelTitle", title);
            TextMeshProUGUI count = KitFactory.Text(panel, "2 / 12", KitFont.FredokaBold, 14, UIColors.Yellow,
                KitStroke.None, TextAlignmentOptions.MidlineRight, "Count");
            KitFactory.TopStretch(count.rectTransform, columnLeft, 20, 18, 20);
            set("panelCount", count);

            RectTransform track = KitFactory.Rect("Progress", panel);
            KitFactory.TopStretch(track, columnLeft, 16, 18, 46);
            KitFactory.KitImage(track, "progress_track");
            RectTransform fill = KitFactory.Rect("Fill", track);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0.25f, 1);
            fill.offsetMin = new Vector2(3, 3);
            fill.offsetMax = new Vector2(-3, -3);
            Image fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = KitFactory.Sprite("progress_fill");
            fillImage.type = Image.Type.Sliced;
            fillImage.raycastTarget = false;
            set("progressFill", fill);
        }

        private static void BuildDetail(Transform screen, Action<string, Object> set)
        {
            RectTransform detail = KitFactory.Rect("PostcardDetail", screen);
            KitFactory.Stretch(detail);
            detail.gameObject.AddComponent<Image>().color = Dim;
            Button close = detail.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            RectTransform content = KitFactory.Rect("Content", detail);
            KitFactory.Stretch(content);
            content.gameObject.AddComponent<SafeArea>();
            PostcardCardView card = GameEndOverlayBuilder.BuildPostcard(content, top: 250);
            TextMeshProUGUI hint = KitFactory.Text(content, "Tap anywhere to close", KitFont.FredokaBold, 14, Color.white, KitStroke.Stroke, name: "Hint");
            KitFactory.TopStretch(hint.rectTransform, 0, 20, 0, 560);
            detail.gameObject.SetActive(false);
            set("detail", detail.gameObject);
            set("detailClose", close);
            set("detailCard", card);
        }

        // ─── Overlays ────────────────────────────────────────────────────────

        /// <summary>A dimmed full-screen overlay with a white card that sizes to its content.</summary>
        private static RectTransform OverlayCard(Transform root, string name, out RectTransform overlay)
        {
            overlay = KitFactory.Rect(name, root);
            KitFactory.Stretch(overlay);
            overlay.gameObject.AddComponent<Image>().color = Dim;

            RectTransform card = KitFactory.Rect("Card", overlay, 330, 300);
            KitFactory.KitImage(card, "card_white");
            var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 26, 30);
            layout.spacing = 16;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return card;
        }

        private static TextMeshProUGUI CardTitle(Transform card, string text)
        {
            TextMeshProUGUI title = KitFactory.Text(card, text, KitFont.LuckiestGuy, 34, Color.white, KitStroke.StrokeShadow, name: "TitleText");
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
            title.enableAutoSizing = true;
            title.fontSizeMin = 22;
            title.fontSizeMax = 34;
            return title;
        }

        private static TextMeshProUGUI CardText(Transform card, string text, string name)
        {
            TextMeshProUGUI body = KitFactory.Text(card, text, KitFont.FredokaBold, 17, UIColors.Navy, name: name);
            body.textWrappingMode = TextWrappingModes.Normal;
            return body;
        }

        private static Button CardButton(Transform card, string color, string label, string name)
        {
            Button button = KitFactory.Button(card, color, KitButtonSize.Big, label, 282);
            button.name = name;
            button.gameObject.AddComponent<LayoutElement>().preferredHeight = 78;
            return button;
        }

        private static MapCompletionOverlayController BuildMapCompletionOverlay(Transform root, GameObject host)
        {
            RectTransform card = OverlayCard(root, "MapCompletionOverlay", out RectTransform overlay);
            TextMeshProUGUI title = CardTitle(card, "Map complete!");
            TextMeshProUGUI message = CardText(card, "You've landed in every city of South America. Here are some coins for the next trip!", "MapNameText");

            // Coins chip: yellow face, coin and "+1000 coins", centred at a fixed width (in a
            // full-width holder, as the card's layout stretches its children).
            RectTransform holder = KitFactory.Rect("CoinsChipHolder", card);
            holder.gameObject.AddComponent<LayoutElement>().preferredHeight = 54;
            RectTransform chip = KitFactory.Rect("CoinsChip", holder, 210, 54);
            KitFactory.KitImage(chip, "btn_medium_yellow");
            var row = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 8;
            row.padding = new RectOffset(0, 0, 0, 4);
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            KitFactory.Icon(chip, "coin_outlined", 28);
            TextMeshProUGUI coins = KitFactory.Text(chip, "+0 coins", KitFont.LuckiestGuy, 24, Color.white, KitStroke.Stroke, name: "CoinCounterText");

            Button next = CardButton(card, "green", "Next map", "NextMapButton");
            overlay.gameObject.SetActive(false);

            var controller = host.AddComponent<MapCompletionOverlayController>();
            var so = new SerializedObject(controller);
            so.FindProperty("overlayRoot").objectReferenceValue = overlay.gameObject;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("mapNameText").objectReferenceValue = message;
            so.FindProperty("coinCounterText").objectReferenceValue = coins;
            so.FindProperty("nextMapButton").objectReferenceValue = next;
            so.FindProperty("buttonLabel").objectReferenceValue = next.GetComponentInChildren<TextMeshProUGUI>();
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        /// <summary>Out of content. EOCOverlayController finds it (and OkButton) by name at runtime.</summary>
        private static void BuildEocOverlay(Transform root)
        {
            RectTransform card = OverlayCard(root, "EOCOverlay", out RectTransform overlay);
            CardTitle(card, "That's all, for now!");
            CardText(card, "Congratulations! You've cleared the last map. Come back soon: more destinations are in the works.", "EOCText");
            CardButton(card, "blue", "Okidoki!", "OkButton");
            overlay.gameObject.AddComponent<CanvasGroup>();
            overlay.gameObject.SetActive(false);
        }

        // ─── Preview ─────────────────────────────────────────────────────────

        /// <summary>
        /// Renders the menu as G4 (back after landing level 27, map 3), or with an overlay open
        /// (overlay "map" or "eoc"). Not saved.
        /// </summary>
        public static void RenderPreview(string outPath, string overlay)
        {
            EditorSceneManager.OpenScene(ScenePath);
            var view = Object.FindFirstObjectByType<DeparturesView>();
            Canvas canvas = view.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = UIKitBuilder.PreparePreview(canvas);

            var mapService = new MapService();
            var levelService = new LevelService();
            Map map = mapService.GetMapById(3);
            const int landed = 3;
            var postcards = new List<Postcard>();
            for (int id = map.startLevel; id <= map.endLevel; id++)
            {
                LevelConf conf = levelService.GetLevelConf(id);
                int index = id - map.startLevel;
                postcards.Add(new Postcard
                {
                    LevelId = id, City = conf.name, Country = conf.country,
                    State = index < landed ? PostcardState.Collected : index == landed ? PostcardState.NextStop : PostcardState.Locked,
                });
            }
            Run(view.ShowMap(map, postcards, landed, mapService.GetMapById(4), flip: false));
            view.SetCoins(3060);
            view.SetPlay($"Level {map.startLevel + landed}", true);
            view.SetNewPostcards(1);
            view.ShowPostcardAdded(postcards[landed - 1].City);

            // "postcards" / "detail": the collection on South America with Bogotá and Buenos
            // Aires collected (as G5), optionally with Bogotá's postcard open.
            if (overlay == "postcards" || overlay == "detail")
            {
                var progression = new PreviewProgression(map.startLevel + 1);
                var postcardService = new PostcardService(levelService, progression);
                var collection = Object.FindFirstObjectByType<PostcardsView>(FindObjectsInactive.Include);
                collection.Open(mapService, postcardService, levelService, progression.GetProgression().lastBeatenLevel, null);
                if (overlay == "detail")
                {
                    var slots = new SerializedObject(collection).FindProperty("slots");
                    var first = (Button)slots.GetArrayElementAtIndex(0).FindPropertyRelative("button").objectReferenceValue;
                    first.onClick.Invoke();
                }
                overlay = null;
            }

            if (overlay != null)
            {
                Transform target = null;
                foreach (Transform t in canvas.transform)
                    if (t.name == (overlay == "eoc" ? "EOCOverlay" : "MapCompletionOverlay")) target = t;
                target.gameObject.SetActive(true);
            }

            DG.Tweening.DOTween.CompleteAll();
            UIKitBuilder.CapturePreview(cam, outPath);
        }

        private class PreviewProgression : PuzzleParty.Progressions.IProgressionService
        {
            private readonly PuzzleParty.Progressions.Progression progression;
            public PreviewProgression(int lastBeaten) =>
                progression = new PuzzleParty.Progressions.Progression { lastBeatenLevel = lastBeaten, coins = 3060, streak = 2 };
            public PuzzleParty.Progressions.Progression GetProgression() => progression;
            public void SaveProgression(PuzzleParty.Progressions.Progression p) { }
            public void IncrementStreak() { }
            public void ResetStreak() { }
            public void WipeProgression() { }
        }

        private static void Run(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator nested) Run(nested);
        }
    }
}
