using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using PuzzleParty.Maps;
using PuzzleParty.Postcards;
using PuzzleParty.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleParty.UI.Departures
{
    /// <summary>
    /// The main menu (mockups G1/G4): the current map's art and name, coins and map pills, and a
    /// split-flap departures board listing five of the map's levels around the next stop
    /// (LANDED / BOARDING / ON HOLD), with one landing light per level. Postcards and Play
    /// buttons at the bottom. Built by MainMenuBuilder; MainMenuController drives it.
    /// </summary>
    public class DeparturesView : MonoBehaviour
    {
        [Serializable]
        public class Row
        {
            public SplitFlapText level;
            public SplitFlapText destination;
            public SplitFlapText status;
            public Image dot;
        }

        private enum Status { Landed, Boarding, OnHold }

        public static readonly Color Amber = UIColors.Hex("FFC83D");
        public static readonly Color Green = UIColors.Hex("4BE36A");
        public static readonly Color Grey = UIColors.Hex("8A909C");

        [Header("Top")]
        [SerializeField] private KitCoverImage background;
        [SerializeField] private TextMeshProUGUI coinsText;
        [SerializeField] private TextMeshProUGUI mapPillText;
        [SerializeField] private TextMeshProUGUI titleText;

        [Header("Board")]
        [SerializeField] private TextMeshProUGUI terminalText;
        [SerializeField] private Row[] rows;
        [SerializeField] private Sprite dotLanded;
        [SerializeField] private Sprite dotBoarding;
        [SerializeField] private Sprite dotOnHold;
        [SerializeField] private TextMeshProUGUI nextMapText;
        [SerializeField] private TextMeshProUGUI departsText;
        [SerializeField] private TextMeshProUGUI landedText;
        [SerializeField] private Image[] lights;
        [SerializeField] private Sprite lightOn;
        [SerializeField] private Sprite lightOff;

        [Header("Buttons")]
        [SerializeField] private Button playButton;
        [SerializeField] private TextMeshProUGUI playLabel;
        [SerializeField] private Button postcardsButton;
        [SerializeField] private GameObject newPostcardsBadge;
        [SerializeField] private TextMeshProUGUI newPostcardsText;
        [SerializeField] private RectTransform addedBadge;
        [SerializeField] private TextMeshProUGUI addedBadgeText;

        public Button PlayButton => playButton;
        public Button PostcardsButton => postcardsButton;

        private Map map;
        private IReadOnlyList<Postcard> postcards;
        private int landed;

        // ─── Top ─────────────────────────────────────────────────────────────

        public void SetCoins(int coins) => coinsText.text = coins.ToString("N0");

        public IEnumerator CountCoins(int from, int to)
        {
            float duration = Mathf.Clamp((to - from) * 0.03f, 0.3f, 1.2f);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                SetCoins(Mathf.RoundToInt(Mathf.Lerp(from, to, t / duration)));
                yield return null;
            }
            SetCoins(to);
            coinsText.transform.DOPunchScale(Vector3.one * 0.2f, 0.3f, 5, 0.8f).SetLink(coinsText.gameObject);
        }

        public void SetPlay(string label, bool interactable)
        {
            playLabel.text = label;
            playButton.interactable = interactable;
        }

        // ─── Board ───────────────────────────────────────────────────────────

        /// <summary>
        /// Shows the map with `landedCount` of its levels beaten. With flip, the board's tiles
        /// flip to it (from blank or from what they showed) and this finishes when they settle.
        /// </summary>
        public IEnumerator ShowMap(Map currentMap, IReadOnlyList<Postcard> mapPostcards, int landedCount, Map nextMap, bool flip)
        {
            map = currentMap;
            postcards = mapPostcards;
            landed = landedCount;

            titleText.text = map.DisplayName;
            mapPillText.text = $"Map {map.id}";
            terminalText.text = $"TERMINAL {map.id}";
            Sprite art = Resources.Load<Sprite>($"Images/Maps/map_{map.id}");
            if (art != null) background.SetSprite(art);

            int total = postcards.Count;
            nextMapText.text = nextMap != null ? $"NEXT: MAP {nextMap.id}" : "FINAL DESTINATION";
            departsText.text = nextMap != null ? $"DEPARTS AFTER {total} LANDINGS" : "";
            landedText.text = $"{Mathf.Min(landed, total)}/{total}";
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i].gameObject.SetActive(i < total);
                lights[i].sprite = i < landed ? lightOn : lightOff;
            }

            // Five rows: two landed, the one boarding, then what's on hold (clamped at the ends).
            int first = Mathf.Clamp(landed - 2, 0, Mathf.Max(0, total - rows.Length));
            var flips = new List<IEnumerator>();
            for (int r = 0; r < rows.Length; r++)
            {
                int i = first + r;
                Row row = rows[r];
                bool used = i < total;
                Postcard card = used ? postcards[i] : null;
                Status status = !used ? Status.OnHold : i < landed ? Status.Landed : i == landed ? Status.Boarding : Status.OnHold;
                string level = used ? card.LevelId.ToString().PadLeft(row.level.Length) : "";
                string city = used ? card.City : "";
                string word = !used ? "" : status == Status.Landed ? "LANDED" : status == Status.Boarding ? "BOARDING" : "ON HOLD";
                Color color = status == Status.Landed ? Green : status == Status.Boarding ? Amber : Grey;

                row.dot.enabled = used;
                row.dot.sprite = status == Status.Landed ? dotLanded : status == Status.Boarding ? dotBoarding : dotOnHold;
                if (flip)
                {
                    float delay = r * 0.12f;
                    flips.Add(row.level.Flip(level, Amber, delay));
                    flips.Add(row.destination.Flip(city, Amber, delay + 0.05f));
                    flips.Add(row.status.Flip(word, color, delay + 0.25f));
                }
                else
                {
                    row.level.Set(level, Amber);
                    row.destination.Set(city, Amber);
                    row.status.Set(word, color);
                }
            }

            // Run the flips side by side and finish with the slowest.
            foreach (IEnumerator f in flips) StartCoroutine(Track(f));
            while (runningFlips > 0) yield return null;
        }

        private int runningFlips;

        private IEnumerator Track(IEnumerator routine)
        {
            runningFlips++;
            try { yield return routine; }
            finally { runningFlips--; }
        }

        /// <summary>Blank board, ready to flip in.</summary>
        public void ClearBoard()
        {
            foreach (Row row in rows)
            {
                row.level.Set("", Amber);
                row.destination.Set("", Amber);
                row.status.Set("", Grey);
                row.dot.enabled = false;
            }
        }

        /// <summary>Lights the landing light for a level just beaten.</summary>
        public void PunchLight(int index)
        {
            if (index < 0 || index >= lights.Length) return;
            Transform light = lights[index].transform;
            light.DOKill();
            light.localScale = Vector3.one;
            light.DOPunchScale(Vector3.one * 0.8f, 0.45f, 6, 0.7f).SetLink(light.gameObject);
        }

        // ─── Postcards ───────────────────────────────────────────────────────

        public void SetNewPostcards(int count)
        {
            newPostcardsBadge.SetActive(count > 0);
            newPostcardsText.text = count > 9 ? "9+" : count.ToString();
        }

        /// <summary>"Caracas postcard added!" above the buttons (G4).</summary>
        public void ShowPostcardAdded(string city)
        {
            addedBadgeText.text = $"{city} postcard added!";
            addedBadge.gameObject.SetActive(true);
            addedBadge.DOKill();
            addedBadge.localScale = Vector3.zero;
            addedBadge.DOScale(1f, 0.4f).SetEase(Ease.OutBack).SetLink(addedBadge.gameObject);
            newPostcardsBadge.transform.DOPunchScale(Vector3.one * 0.4f, 0.4f, 6, 0.7f).SetLink(newPostcardsBadge);
        }

        public void HidePostcardAdded() => addedBadge.gameObject.SetActive(false);
    }
}
