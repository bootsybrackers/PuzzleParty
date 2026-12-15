using System;
using PuzzleParty.Board;
using PuzzleParty.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PuzzleParty.EditorTools.UIKit
{
    /// <summary>
    /// Rebuilds GameScene's end-of-level overlay (GameEndOverlayController on OverlayCanvas):
    /// the "New postcard!" success screen (mockup G3) and the "Out of moves!" card with the
    /// coin offer. The controller component is kept (BoardView references it, and its effect
    /// prefabs stay assigned); everything under it is replaced. Called by GameHudBuilder.
    /// </summary>
    public static class GameEndOverlayBuilder
    {
        private const string PreviewMapArt = "Assets/Resources/Images/Maps/map_3.png";

        private static readonly Color CardInk = UIColors.Hex("2A3A8C");  // fact handwriting
        private static readonly Color Rule = UIColors.Hex("DCE4EE");     // postcard lines
        private static readonly Color Caption = UIColors.Hex("3A5478");
        private static readonly Color LockGrey = UIColors.Hex("9AACC0");
        private static readonly Color Cream = UIColors.Hex("FFFDF6");

        private static readonly (string label, string icon)[] StreakRewards =
        {
            ("Peek", "icon_eye"), ("Extra moves", null), ("Free move", "icon_free_move"),
        };

        public static GameEndOverlayController Build()
        {
            var controller = Object.FindFirstObjectByType<GameEndOverlayController>(FindObjectsInactive.Include);
            if (controller == null) throw new InvalidOperationException("No GameEndOverlayController in GameScene");

            // Overlay canvas at the kit's reference size, above everything.
            Canvas canvas = controller.GetComponentInParent<Canvas>(true).rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(UIKitBuilder.DesignWidth, UIKitBuilder.DesignHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100;

            // Keep the controller object, replace what's on and under it.
            GameObject root = controller.gameObject;
            var rootRect = (RectTransform)root.transform;
            KitFactory.Stretch(rootRect);
            rootRect.localScale = Vector3.one;
            for (int i = rootRect.childCount - 1; i >= 0; i--) Object.DestroyImmediate(rootRect.GetChild(i).gameObject);
            foreach (var c in root.GetComponents<Component>())
                if (c is Graphic || c is Mask) Object.DestroyImmediate(c);
            var group = root.GetComponent<CanvasGroup>();
            if (group == null) group = root.AddComponent<CanvasGroup>();

            var so = new SerializedObject(controller);
            void Set(string field, Object value) => so.FindProperty(field).objectReferenceValue = value;
            Set("group", group);

            Set("successPanel", BuildSuccess(rootRect, Set, so).gameObject);
            Set("failPanel", BuildFail(rootRect, Set).gameObject);
            so.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false);
            return controller;
        }

        // ─── New postcard (G3) ───────────────────────────────────────────────

        private static RectTransform BuildSuccess(RectTransform parent, Action<string, Object> set, SerializedObject so)
        {
            RectTransform panel = KitFactory.Rect("PostcardScreen", parent);
            KitFactory.Stretch(panel);

            // Map art with the tint, and slowly turning rays (900 across, centred at 195,330).
            var sky = panel.gameObject.AddComponent<Image>();
            sky.color = UIColors.Sky; // also takes taps so nothing below reacts
            RectTransform artRect = KitFactory.Rect("MapArt", panel);
            KitFactory.Stretch(artRect);
            artRect.gameObject.AddComponent<Image>().raycastTarget = false;
            artRect.gameObject.AddComponent<AspectRatioFitter>();
            var art = artRect.gameObject.AddComponent<KitCoverImage>();
            art.SetSprite(AssetDatabase.LoadAssetAtPath<Sprite>(PreviewMapArt));
            set("background", art);
            RectTransform tint = KitFactory.Rect("Tint", panel);
            KitFactory.Stretch(tint);
            Image tintImage = tint.gameObject.AddComponent<Image>();
            tintImage.sprite = KitFactory.Sprite("overlay_play");
            tintImage.raycastTarget = false;
            RectTransform rays = TopCentre(KitFactory.Rect("Sunburst", panel, 900, 900), 330, pivotY: 0.5f);
            Image raysImage = rays.gameObject.AddComponent<Image>();
            raysImage.sprite = KitFactory.Sprite("sunburst");
            raysImage.raycastTarget = false;
            set("sunburst", rays);

            RectTransform content = KitFactory.Rect("Content", panel);
            KitFactory.Stretch(content);
            content.gameObject.AddComponent<SafeArea>();

            // Title (the mockup's stars are left out, so it sits a little lower).
            TextMeshProUGUI title = KitFactory.Text(content, "New postcard!", KitFont.LuckiestGuy, 36, Color.white, KitStroke.StrokeShadow, name: "Title");
            TopStretch(title.rectTransform, 0, 44, 0, 48);
            set("titleText", title);

            BuildPostcard(content, set);
            BuildStreakCard(content, set, so);
            BuildChips(content, set);

            Button next = KitFactory.Button(content, "green", KitButtonSize.Big, "Continue", 100);
            next.name = "ContinueButton";
            var nextRect = (RectTransform)next.transform;
            nextRect.anchorMin = new Vector2(0, 0);
            nextRect.anchorMax = new Vector2(1, 0);
            nextRect.pivot = new Vector2(0.5f, 0);
            nextRect.offsetMin = new Vector2(40, 30);
            nextRect.offsetMax = new Vector2(-40, 30 + 78);
            set("continueButton", next);
            return panel;
        }

        private static void BuildPostcard(Transform content, Action<string, Object> set)
        {
            const float top = 134, height = 272, photoHeight = 158, border = 4;
            RectTransform card = KitFactory.Rect("Postcard", content);
            card.anchorMin = new Vector2(0, 1);
            card.anchorMax = new Vector2(1, 1);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(-36, height);
            card.anchoredPosition = new Vector2(0, -top - height / 2);
            card.localRotation = Quaternion.Euler(0, 0, 2); // CSS rotate(-2deg) is clockwise-negative in Unity's terms
            KitFactory.KitImage(card, "card_postcard");
            set("postcard", card);

            // Cream writing area, rounded at the bottom; the photo covers its top.
            RectTransform paper = KitFactory.Rect("Paper", card);
            KitFactory.Stretch(paper, border, border, border, border + photoHeight - 12);
            Image paperImage = paper.gameObject.AddComponent<Image>();
            paperImage.sprite = KitFactory.Sprite("mask_round12");
            paperImage.type = Image.Type.Sliced;
            paperImage.color = Cream;
            paperImage.raycastTarget = false;

            // Photo clipped to the card's rounded top corners: a rounded stencil that runs past the
            // photo's bottom edge (so only the top corners round), and inside it a plain one at the
            // photo's size. Stencil masks, not RectMask2D, as the card is rotated.
            RectTransform mask = KitFactory.Rect("PhotoMask", card);
            TopStretch(mask, border, photoHeight + 12, border, border);
            Image maskImage = mask.gameObject.AddComponent<Image>();
            maskImage.sprite = KitFactory.Sprite("mask_round12");
            maskImage.type = Image.Type.Sliced;
            maskImage.raycastTarget = false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            RectTransform photoArea = KitFactory.Rect("PhotoArea", mask);
            TopStretch(photoArea, 0, photoHeight, 0, 0);
            photoArea.gameObject.AddComponent<Image>().raycastTarget = false;
            photoArea.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            RectTransform photoRect = KitFactory.Rect("Photo", photoArea);
            KitFactory.Stretch(photoRect);
            photoRect.gameObject.AddComponent<Image>().raycastTarget = false;
            photoRect.gameObject.AddComponent<AspectRatioFitter>();
            set("photo", photoRect.gameObject.AddComponent<KitCoverImage>());

            TextMeshProUGUI greeting = KitFactory.Text(photoArea, "Greetings from", KitFont.CaveatBold, 22, Color.white,
                KitStroke.StrokeShadow, TextAlignmentOptions.BottomLeft, "Greeting");
            BottomLeft(greeting.rectTransform, 12, 48, 220, 24);
            TextMeshProUGUI city = KitFactory.Text(photoArea, "Caracas", KitFont.LuckiestGuy, 36, UIColors.Yellow,
                KitStroke.Stroke, TextAlignmentOptions.BottomLeft, "City");
            BottomLeft(city.rectTransform, 12, 8, 300, 40);
            city.enableAutoSizing = true;
            city.fontSizeMin = 22;
            city.fontSizeMax = 36;
            set("cityText", city);

            RectTransform divider = KitFactory.Rect("Divider", card);
            TopStretch(divider, border, border, border, border + photoHeight);
            divider.gameObject.AddComponent<Image>().color = UIColors.Navy;

            // Writing area: the fact on the left, a rule, then stamp and address lines.
            const float areaTop = border + photoHeight + border + 10, right = border + 14 + 96 + 12;
            TextMeshProUGUI fact = KitFactory.Text(card, "That big green mountain behind the city is El Ávila, between Caracas and the sea!",
                KitFont.CaveatBold, 17, CardInk, KitStroke.None, TextAlignmentOptions.TopLeft, "Fact");
            KitFactory.Stretch(fact.rectTransform, border + 14, border + 10, right + 2 + 10, areaTop);
            fact.textWrappingMode = TextWrappingModes.Normal;
            fact.enableAutoSizing = true;
            fact.fontSizeMin = 12;
            fact.fontSizeMax = 17;
            set("factText", fact);

            RectTransform rule = KitFactory.Rect("Rule", card);
            rule.anchorMin = new Vector2(1, 0);
            rule.anchorMax = new Vector2(1, 1);
            rule.pivot = new Vector2(1, 0.5f);
            rule.offsetMin = new Vector2(-right - 2, border + 10);
            rule.offsetMax = new Vector2(-right, -areaTop);
            rule.gameObject.AddComponent<Image>().color = Rule;

            RectTransform column = KitFactory.Rect("StampColumn", card, 96, 92);
            column.anchorMin = column.anchorMax = column.pivot = new Vector2(1, 1);
            column.anchoredPosition = new Vector2(-(border + 14), -areaTop);

            RectTransform stamp = KitFactory.Rect("Stamp", column, 52, 60);
            stamp.anchorMin = stamp.anchorMax = stamp.pivot = new Vector2(1, 1);
            stamp.anchoredPosition = Vector2.zero;
            stamp.localRotation = Quaternion.Euler(0, 0, -4);
            KitFactory.KitImage(stamp, "stamp_red");
            Image mountain = KitFactory.Icon(stamp, "icon_mountain", 30);
            mountain.rectTransform.anchoredPosition = new Vector2(0, 7);
            TextMeshProUGUI country = KitFactory.Text(stamp, "VE", KitFont.LuckiestGuy, 12, Color.white, name: "Country");
            country.rectTransform.sizeDelta = new Vector2(46, 14);
            country.rectTransform.anchoredPosition = new Vector2(0, -13);
            set("countryText", country);

            RectTransform postmark = KitFactory.Rect("Postmark", stamp, 50, 50);
            postmark.anchorMin = postmark.anchorMax = new Vector2(0, 1);
            postmark.pivot = new Vector2(0.5f, 0.5f);
            postmark.anchoredPosition = new Vector2(-30 + 25, -16 - 25);
            postmark.localRotation = Quaternion.Euler(0, 0, 14); // CSS -14deg, relative to the stamp
            KitFactory.KitImage(postmark, "postmark");
            TextMeshProUGUI level = KitFactory.Text(postmark, "LEVEL\n27", KitFont.FredokaBold, 9, new Color(UIColors.Navy.r, UIColors.Navy.g, UIColors.Navy.b, 0.75f), name: "Level");
            level.rectTransform.sizeDelta = new Vector2(44, 26);
            level.lineSpacing = -20;
            set("postmarkText", level);

            for (int i = 0; i < 2; i++)
            {
                RectTransform line = KitFactory.Rect($"AddressLine_{i + 1}", column, 96, 2);
                line.anchorMin = line.anchorMax = line.pivot = new Vector2(1, 1);
                line.anchoredPosition = new Vector2(0, -70 - i * 10);
                line.gameObject.AddComponent<Image>().color = Rule;
            }
        }

        private static void BuildStreakCard(Transform content, Action<string, Object> set, SerializedObject so)
        {
            const float pad = 4 + 14;
            RectTransform card = KitFactory.Rect("StreakCard", content);
            TopStretch(card, 16, 166, 16, 466);
            KitFactory.KitImage(card, "card_white");
            set("streakCard", card);

            // Header: flame, "Win streak", red count pill.
            Image flame = KitFactory.Icon(card, "icon_flame", 24);
            TopLeft(flame.rectTransform, pad, 14, 24, 24);
            TextMeshProUGUI heading = KitFactory.Text(card, "Win streak", KitFont.LuckiestGuy, 19, UIColors.Red, KitStroke.Stroke,
                TextAlignmentOptions.MidlineLeft, "Heading");
            TopLeft(heading.rectTransform, pad + 30, 14, 200, 24);
            RectTransform pill = KitFactory.Pill(card, "pill_outlined_red", 24, "3 / 3", KitFont.FredokaBold, 13, Color.white, 13, 13);
            pill.name = "CountPill";
            pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(1, 1);
            pill.anchoredPosition = new Vector2(-pad, -14);
            set("streakCountText", pill.GetComponentInChildren<TextMeshProUGUI>());

            // Nodes 84 wide at both ends and the middle, connectors between them.
            RectTransform row = KitFactory.Rect("Progress", card);
            TopStretch(row, pad, 76, pad, 58);
            SerializedProperty nodes = so.FindProperty("streakNodes");
            nodes.arraySize = StreakRewards.Length;
            SerializedProperty connectors = so.FindProperty("streakConnectors");
            connectors.arraySize = StreakRewards.Length - 1;
            for (int i = 0; i < StreakRewards.Length; i++)
            {
                float x = i / (float)(StreakRewards.Length - 1);
                RectTransform node = KitFactory.Rect($"Node_{i + 1}", row, 84, 76);
                node.anchorMin = node.anchorMax = new Vector2(x, 1);
                node.pivot = new Vector2(x, 1);
                node.anchoredPosition = Vector2.zero;
                BuildStreakNode(node, i, nodes.GetArrayElementAtIndex(i));

                if (i == 0) continue;
                RectTransform bar = KitFactory.Rect($"Connector_{i}", row);
                bar.anchorMin = new Vector2((i - 1) / 2f, 1);
                bar.anchorMax = new Vector2(i / 2f, 1);
                bar.pivot = new Vector2(0.5f, 1);
                bar.offsetMin = new Vector2(i == 1 ? 84 : 42, -23 - 8);
                bar.offsetMax = new Vector2(i == 1 ? -42 : -84, -23);
                Image barImage = bar.gameObject.AddComponent<Image>();
                barImage.sprite = KitFactory.Sprite("bar_grey");
                barImage.type = Image.Type.Sliced;
                barImage.raycastTarget = false;
                bar.SetAsFirstSibling();
                connectors.GetArrayElementAtIndex(i - 1).objectReferenceValue = barImage;
            }
            set("connectorReached", KitFactory.Sprite("bar_green"));
            set("connectorPending", KitFactory.Sprite("bar_grey"));

            TextMeshProUGUI caption = KitFactory.Text(card, "Win the next level first try to unlock Free move.", KitFont.FredokaSemiBold, 12, Caption, name: "Caption");
            TopStretch(caption.rectTransform, pad, 16, pad, 135);
            set("streakCaption", caption);
        }

        private static void BuildStreakNode(RectTransform node, int index, SerializedProperty prop)
        {
            var (label, icon) = StreakRewards[index];

            RectTransform earned = NodeState(node, "Earned");
            RectTransform disc = NodeDisc(earned, "reward_gold_small");
            NodeContent(disc, icon);
            RectTransform check = KitFactory.Rect("Check", disc, 22, 22);
            check.anchorMin = check.anchorMax = check.pivot = Vector2.one;
            check.anchoredPosition = new Vector2(8, 6);
            Image checkImage = check.gameObject.AddComponent<Image>();
            checkImage.sprite = KitFactory.Sprite("badge_check");
            checkImage.raycastTarget = false;

            RectTransform unlocked = NodeState(node, "Unlocked");
            RectTransform rays = KitFactory.Rect("Rays", unlocked, 98, 98);
            rays.anchorMin = rays.anchorMax = new Vector2(0.5f, 1);
            rays.anchoredPosition = new Vector2(0, -27);
            Image raysImage = rays.gameObject.AddComponent<Image>();
            raysImage.sprite = KitFactory.Sprite("rays_gold");
            raysImage.raycastTarget = false;
            RectTransform glowDisc = NodeDisc(unlocked, "reward_gold_glow");
            glowDisc.localScale = Vector3.one * 1.12f;
            NodeContent(glowDisc, icon);
            RectTransform tag = KitFactory.Pill(unlocked, "pill_outlined_green", 20, "UNLOCKED!", KitFont.LuckiestGuy, 11, Color.white, 10, 10, stroke: KitStroke.Stroke);
            tag.name = "UnlockedTag";
            tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 1);
            tag.pivot = new Vector2(0.5f, 0.5f);
            tag.anchoredPosition = new Vector2(0, 14);
            tag.localRotation = Quaternion.Euler(0, 0, 6);

            RectTransform locked = NodeState(node, "Locked");
            RectTransform lockedDisc = NodeDisc(locked, "reward_locked_light");
            KitFactory.Icon(lockedDisc, "icon_lock", 20, LockGrey);

            TextMeshProUGUI text = KitFactory.Text(node, label, KitFont.FredokaBold, 12, UIColors.Navy, name: "Label");
            TopStretch(text.rectTransform, -6, 14, -6, 58);

            unlocked.gameObject.SetActive(false);
            locked.gameObject.SetActive(false);
            prop.FindPropertyRelative("earned").objectReferenceValue = earned.gameObject;
            prop.FindPropertyRelative("unlocked").objectReferenceValue = unlocked.gameObject;
            prop.FindPropertyRelative("locked").objectReferenceValue = locked.gameObject;
            prop.FindPropertyRelative("rays").objectReferenceValue = rays;
        }

        private static RectTransform NodeState(Transform node, string name)
        {
            RectTransform state = KitFactory.Rect(name, node);
            KitFactory.Stretch(state);
            return state;
        }

        private static RectTransform NodeDisc(Transform parent, string sprite)
        {
            RectTransform disc = KitFactory.Rect("Disc", parent, 54, 54);
            disc.anchorMin = disc.anchorMax = new Vector2(0.5f, 1);
            disc.pivot = new Vector2(0.5f, 0.5f);
            disc.anchoredPosition = new Vector2(0, -27);
            KitFactory.KitImage(disc, sprite);
            return disc;
        }

        private static void NodeContent(Transform disc, string icon)
        {
            if (icon != null) { KitFactory.Icon(disc, icon, 26); return; }
            TextMeshProUGUI bonus = KitFactory.Text(disc, $"+{BoardController.StreakBonusMoves}", KitFont.LuckiestGuy, 18, Color.white, KitStroke.Stroke, name: "Bonus");
            bonus.rectTransform.sizeDelta = new Vector2(50, 22);
        }

        private static void BuildChips(Transform content, Action<string, Object> set)
        {
            RectTransform chips = KitFactory.Rect("Chips", content);
            TopStretch(chips, 22, 54, 22, 646);
            set("chips", chips);

            RectTransform coins = Chip(chips, "CoinsChip", "btn_medium_yellow", 0f, 0.5f, -6);
            var coinsRow = coins.gameObject.AddComponent<HorizontalLayoutGroup>();
            coinsRow.spacing = 8;
            coinsRow.childAlignment = TextAnchor.MiddleCenter;
            coinsRow.padding = new RectOffset(0, 0, 0, 4);
            coinsRow.childControlWidth = coinsRow.childControlHeight = true;
            coinsRow.childForceExpandWidth = coinsRow.childForceExpandHeight = false;
            KitFactory.Icon(coins, "coin_outlined", 28);
            set("coinsText", KitFactory.Text(coins, "+120", KitFont.LuckiestGuy, 24, Color.white, KitStroke.Stroke, name: "Coins"));

            RectTransform moves = Chip(chips, "MovesChip", "btn_medium_blue", 0.5f, 1f, 6);
            TextMeshProUGUI value = KitFactory.Text(moves, "18", KitFont.LuckiestGuy, 22, Color.white, KitStroke.Stroke, name: "MovesLeft");
            value.rectTransform.sizeDelta = new Vector2(120, 24);
            value.rectTransform.anchoredPosition = new Vector2(0, 8);
            set("movesLeftText", value);
            TextMeshProUGUI label = KitFactory.Text(moves, "moves to spare", KitFont.FredokaBold, 11, Color.white, KitStroke.Stroke, name: "Label");
            label.rectTransform.sizeDelta = new Vector2(140, 14);
            label.rectTransform.anchoredPosition = new Vector2(0, -11);
        }

        private static RectTransform Chip(Transform parent, string name, string sprite, float from, float to, float inset)
        {
            RectTransform chip = KitFactory.Rect(name, parent);
            chip.anchorMin = new Vector2(from, 0);
            chip.anchorMax = new Vector2(to, 1);
            chip.offsetMin = new Vector2(inset > 0 ? inset : 0, 0);
            chip.offsetMax = new Vector2(inset < 0 ? inset : 0, 0);
            KitFactory.KitImage(chip, sprite);
            return chip;
        }

        // ─── Out of moves ────────────────────────────────────────────────────

        private static RectTransform BuildFail(RectTransform parent, Action<string, Object> set)
        {
            RectTransform panel = KitFactory.Rect("OutOfMovesScreen", parent);
            KitFactory.Stretch(panel);
            panel.gameObject.AddComponent<Image>().color = new Color(14 / 255f, 28 / 255f, 52 / 255f, 0.7f);

            RectTransform content = KitFactory.Rect("Content", panel);
            KitFactory.Stretch(content);
            content.gameObject.AddComponent<SafeArea>();

            RectTransform card = KitFactory.Rect("Card", content, 342, 300);
            KitFactory.KitImage(card, "card_white");
            var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 26, 30);
            layout.spacing = 14;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            set("failCard", card);

            TextMeshProUGUI title = KitFactory.Text(card, "Out of moves!", KitFont.LuckiestGuy, 34, UIColors.Red, KitStroke.Stroke, name: "Title");
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;

            TextMeshProUGUI message = KitFactory.Text(card, "So close! Keep going with 5 extra moves?", KitFont.FredokaBold, 18, UIColors.Navy, name: "Message");
            message.textWrappingMode = TextWrappingModes.Normal;
            set("failMessage", message);

            // Offer: "+5 moves" with the coin price.
            Button egp = KitFactory.Button(card, "green", KitButtonSize.Big, null, 294);
            egp.name = "EgpButton";
            egp.gameObject.AddComponent<LayoutElement>().preferredHeight = 78;
            RectTransform offer = KitFactory.Rect("Offer", egp.transform);
            KitFactory.Stretch(offer, 6, 6, 6, 0);
            var row = offer.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 10;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            set("egpButtonLabel", KitFactory.Text(offer, "+5 moves", KitFont.LuckiestGuy, 28, Color.white, KitStroke.Stroke, name: "Label"));
            KitFactory.Icon(offer, "coin_outlined", 26);
            set("egpPriceText", KitFactory.Text(offer, "300", KitFont.LuckiestGuy, 26, Color.white, KitStroke.Stroke, name: "Price"));
            set("egpButton", egp);

            TextMeshProUGUI notEnough = KitFactory.Text(card, "Not enough coins", KitFont.FredokaBold, 14, UIColors.Hex("E9505E"), name: "NotEnoughCoins");
            set("notEnoughCoins", notEnough.gameObject);

            TextMeshProUGUI warning = KitFactory.Text(card, "Giving up ends your win streak.", KitFont.FredokaSemiBold, 15, Caption, name: "GiveUpWarning");
            warning.textWrappingMode = TextWrappingModes.Normal;
            warning.gameObject.SetActive(false);
            set("giveUpWarning", warning.gameObject);

            Button giveUp = KitFactory.Button(card, "red", KitButtonSize.Medium, "Give up", 294);
            giveUp.name = "GiveUpButton";
            giveUp.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
            set("giveUpButton", giveUp);
            set("giveUpButtonLabel", giveUp.GetComponentInChildren<TextMeshProUGUI>());

            panel.gameObject.SetActive(false);
            return panel;
        }

        // ─── Layout helpers (design px from the artboard's top-left) ─────────

        private static void TopStretch(RectTransform rt, float left, float height, float right, float top)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void TopLeft(RectTransform rt, float left, float top, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(left, -top);
        }

        private static void BottomLeft(RectTransform rt, float left, float bottom, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(left, bottom);
        }

        private static RectTransform TopCentre(RectTransform rt, float y, float pivotY)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
            rt.pivot = new Vector2(0.5f, pivotY);
            rt.anchoredPosition = new Vector2(0, -y);
            return rt;
        }
    }
}
