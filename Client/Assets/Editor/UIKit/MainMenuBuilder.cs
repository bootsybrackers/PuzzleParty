using System;
using System.Collections;
using System.Collections.Generic;
using PuzzleParty.Levels;
using PuzzleParty.Maps;
using PuzzleParty.Postcards;
using PuzzleParty.UI;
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

            MapCompletionOverlayController mapOverlay = BuildMapCompletionOverlay(root, menu.gameObject);
            BuildEocOverlay(root);

            var controller = menu.gameObject.AddComponent<MainMenuController>();
            var so = new SerializedObject(controller);
            so.FindProperty("view").objectReferenceValue = view;
            so.FindProperty("mapCompletionOverlay").objectReferenceValue = mapOverlay;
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

        private static void Run(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator nested) Run(nested);
        }
    }
}
