using System;
using System.Collections.Generic;
using DG.Tweening;
using PuzzleParty.Levels;
using PuzzleParty.Maps;
using PuzzleParty.Postcards;
using PuzzleParty.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleParty.UI.Collection
{
    /// <summary>
    /// The postcards collection (mockup G5), a full-screen panel over the main menu: one tab per
    /// map (locked ones greyed), a grid with a card per level (collected postcard, the next stop
    /// you can tap to play, or locked), and the progress towards the next map. Tapping a
    /// collected card shows the big postcard. Built by MainMenuBuilder.
    /// </summary>
    public class PostcardsView : MonoBehaviour
    {
        [Serializable]
        public class Tab
        {
            public Button button;
            public GameObject selectedBody;  // each body is its own Image: the sprites' shadow
            public GameObject unlockedBody;  // margins differ, so they can't share one
            public GameObject lockedBody;
            public LayoutElement size;
            public TMP_Text label;          // Fredoka, unselected
            public TMP_Text selectedLabel;  // Luckiest Guy, selected
            public GameObject lockIcon;
        }

        [Serializable]
        public class Slot
        {
            public Button button;
            public GameObject collected;
            public KitCoverImage photo;
            public TMP_Text collectedCity;
            public Image stamp;
            public GameObject nextStop;
            public TMP_Text nextCity;
            public GameObject locked;
            public TMP_Text lockedCity;
        }

        [SerializeField] private CanvasGroup group;
        [SerializeField] private KitCoverImage background;
        [SerializeField] private Button backButton;
        [SerializeField] private TMP_Text countText;

        [Header("Tabs")]
        [SerializeField] private Tab[] tabs;

        [Header("Grid")]
        [SerializeField] private Slot[] slots;
        [SerializeField] private Sprite[] stamps; // cycled through

        [Header("Next map")]
        [SerializeField] private Image panelIcon;
        [SerializeField] private Sprite iconLocked;
        [SerializeField] private Sprite iconDone;
        [SerializeField] private TMP_Text panelTitle;
        [SerializeField] private TMP_Text panelCount;
        [SerializeField] private RectTransform progressFill;

        [Header("Detail")]
        [SerializeField] private GameObject detail;
        [SerializeField] private Button detailClose;
        [SerializeField] private PostcardCardView detailCard;

        private IMapService mapService;
        private IPostcardService postcardService;
        private ILevelService levelService;
        private int lastBeaten;
        private Action onPlay;
        private readonly Dictionary<int, Level> loaded = new Dictionary<int, Level>();

        private static readonly Color LockedText = UIColors.Hex("4A5A70");

        public void Open(IMapService maps, IPostcardService postcards, ILevelService levels, int lastBeatenLevel, Action play)
        {
            mapService = maps;
            postcardService = postcards;
            levelService = levels;
            lastBeaten = lastBeatenLevel;
            onPlay = play;

            backButton.onClick.RemoveAllListeners();
            backButton.onClick.AddListener(Close);
            detailClose.onClick.RemoveAllListeners();
            detailClose.onClick.AddListener(() => detail.SetActive(false));
            detail.SetActive(false);

            gameObject.SetActive(true);
            group.DOKill();
            group.alpha = 0f;
            group.DOFade(1f, 0.25f).SetLink(gameObject);

            ShowMap(mapService.GetCurrentMap(lastBeaten));
        }

        public void Close()
        {
            group.DOKill();
            group.DOFade(0f, 0.2f).SetLink(gameObject).OnComplete(() =>
            {
                gameObject.SetActive(false);
                ReleasePhotos();
            });
        }

        public void ShowMap(Map map)
        {
            if (map == null) return;
            Sprite art = Resources.Load<Sprite>($"Images/Maps/map_{map.id}");
            if (art != null) background.SetSprite(art);

            ShowTabs(map);

            IReadOnlyList<Postcard> postcards = postcardService.GetPostcards(map);
            int collected = postcardService.GetCollectedCount(map);
            countText.text = $"{collected} / {postcards.Count}";

            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                bool used = i < postcards.Count;
                slot.button.gameObject.SetActive(used);
                if (!used) continue;

                Postcard card = postcards[i];
                slot.collected.SetActive(card.State == PostcardState.Collected);
                slot.nextStop.SetActive(card.State == PostcardState.NextStop);
                slot.locked.SetActive(card.State == PostcardState.Locked);
                slot.collectedCity.text = slot.nextCity.text = slot.lockedCity.text = card.City;
                slot.stamp.sprite = stamps[i % stamps.Length];

                slot.button.onClick.RemoveAllListeners();
                slot.button.interactable = card.State != PostcardState.Locked;
                if (card.State == PostcardState.Collected)
                {
                    Level level = LoadLevel(card.LevelId);
                    if (level != null) slot.photo.SetSprite(level.LevelSprite);
                    slot.button.onClick.AddListener(() => ShowDetail(card));
                }
                else if (card.State == PostcardState.NextStop)
                {
                    slot.button.onClick.AddListener(() => onPlay?.Invoke());
                }
            }

            ShowNextMapPanel(map, collected, postcards.Count);
        }

        private void ShowTabs(Map selected)
        {
            Map[] maps = mapService.GetAllMaps();
            for (int i = 0; i < tabs.Length; i++)
            {
                Tab tab = tabs[i];
                bool used = i < maps.Length;
                tab.button.gameObject.SetActive(used);
                if (!used) continue;

                Map map = maps[i];
                bool isSelected = map.id == selected.id;
                bool unlocked = mapService.IsMapUnlocked(map.id, lastBeaten);
                tab.selectedBody.SetActive(isSelected);
                tab.unlockedBody.SetActive(!isSelected && unlocked);
                tab.lockedBody.SetActive(!unlocked);
                tab.size.preferredHeight = isSelected ? 44 : 38;
                tab.selectedLabel.gameObject.SetActive(isSelected);
                tab.label.gameObject.SetActive(!isSelected);
                tab.selectedLabel.text = map.DisplayName;
                tab.label.text = $"Map {map.id}";
                tab.label.color = unlocked ? UIColors.Navy : LockedText;
                tab.lockIcon.SetActive(!unlocked);
                tab.button.interactable = unlocked && !isSelected;
                tab.button.onClick.RemoveAllListeners();
                tab.button.onClick.AddListener(() => ShowMap(map));
            }
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)tabs[0].button.transform.parent);
        }

        private void ShowNextMapPanel(Map map, int collected, int total)
        {
            Map next = null;
            Map[] maps = mapService.GetAllMaps();
            for (int i = 0; i < maps.Length - 1; i++)
                if (maps[i].id == map.id) next = maps[i + 1];

            bool done = collected >= total;
            panelIcon.sprite = done ? iconDone : iconLocked;
            panelTitle.text = next == null ? "Final destination" : done ? $"Map {next.id} unlocked!" : $"Unlock Map {next.id}";
            panelCount.text = $"{collected} / {total}";
            progressFill.anchorMax = new Vector2(total > 0 ? Mathf.Clamp01(collected / (float)total) : 0f, 1f);
            progressFill.gameObject.SetActive(collected > 0);
        }

        private void ShowDetail(Postcard card)
        {
            Level level = LoadLevel(card.LevelId);
            if (level == null) return;
            detailCard.Show(level.LevelSprite, card.City, card.Fact, card.Country, card.LevelId);
            detail.SetActive(true);
            Transform cardTransform = detailCard.transform;
            cardTransform.DOKill();
            cardTransform.localScale = Vector3.one * 0.7f;
            cardTransform.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetLink(detail);
        }

        private Level LoadLevel(int levelId)
        {
            if (!loaded.TryGetValue(levelId, out Level level))
            {
                level = levelService.GetLevel(levelId);
                loaded[levelId] = level;
            }
            return level;
        }

        /// <summary>Level pictures are full-size textures: let them go once the panel is closed.</summary>
        private void ReleasePhotos()
        {
            foreach (Level level in loaded.Values)
                if (level?.LevelSprite != null) Destroy(level.LevelSprite);
            loaded.Clear();
            Resources.UnloadUnusedAssets();
        }
    }
}
