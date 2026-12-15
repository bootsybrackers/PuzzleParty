using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using TMPro;
using PuzzleParty.EGP;
using PuzzleParty.Board.Effects;
using PuzzleParty.Levels;
using PuzzleParty.Progressions;
using PuzzleParty.UI.Kit;

namespace PuzzleParty.Board
{
    /// <summary>
    /// End-of-level screens. Success is the "New postcard!" screen (mockup G3): the solved image
    /// as a postcard with the city's fact and stamp, the win streak's progress, coins and moves
    /// left, and Continue. Failure is the "Out of moves!" card, with the coin offer for extra
    /// moves (EGP) when there is one and a confirm step before giving up. Built by
    /// GameHudBuilder.
    /// </summary>
    public class GameEndOverlayController : MonoBehaviour
    {
        [Serializable]
        public class StreakNode
        {
            public GameObject earned;   // won before this level
            public GameObject unlocked; // won by this level: glow, rays, "UNLOCKED!"
            public GameObject locked;
            public RectTransform rays;
        }

        private static readonly string[] RewardNames = { "Peek", "Extra moves", "Free move" };

        [Header("Panels")]
        [SerializeField] private CanvasGroup group;
        [SerializeField] private GameObject successPanel;
        [SerializeField] private GameObject failPanel;

        [Header("Postcard")]
        [SerializeField] private KitCoverImage background;
        [SerializeField] private RectTransform sunburst;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private RectTransform postcard;
        [SerializeField] private KitCoverImage photo;
        [SerializeField] private TMP_Text cityText;
        [SerializeField] private TMP_Text factText;
        [SerializeField] private TMP_Text countryText;
        [SerializeField] private TMP_Text postmarkText;

        [Header("Win streak")]
        [SerializeField] private RectTransform streakCard;
        [SerializeField] private TMP_Text streakCountText;
        [SerializeField] private StreakNode[] streakNodes = new StreakNode[3];
        [SerializeField] private Image[] streakConnectors = new Image[2];
        [SerializeField] private Sprite connectorReached;
        [SerializeField] private Sprite connectorPending;
        [SerializeField] private TMP_Text streakCaption;

        [Header("Rewards")]
        [SerializeField] private RectTransform chips;
        [SerializeField] private TMP_Text coinsText;
        [SerializeField] private TMP_Text movesLeftText;
        [SerializeField] private Button continueButton;

        [Header("Out of moves")]
        [SerializeField] private RectTransform failCard;
        [SerializeField] private TMP_Text failMessage;
        [SerializeField] private Button egpButton;
        [SerializeField] private TMP_Text egpButtonLabel;
        [SerializeField] private TMP_Text egpPriceText;
        [SerializeField] private GameObject notEnoughCoins;
        [SerializeField] private GameObject giveUpWarning;
        [SerializeField] private Button giveUpButton;
        [SerializeField] private TMP_Text giveUpButtonLabel;

        [Header("Effects")]
        [SerializeField] private ConfettiEffect confettiEffectPrefab;
        [SerializeField] private VictorySparkleEffect victorySparkleEffectPrefab;

        private ConfettiEffect activeConfettiInstance;

        // ─── Success: new postcard ───────────────────────────────────────────

        public void ShowSuccess(Level level, Sprite mapArt, LevelResult result, Action onContinue)
        {
            Open(success: true);
            ShowPostcard(level, mapArt, result);

            continueButton.onClick.RemoveAllListeners();
            continueButton.onClick.AddListener(() => onContinue?.Invoke());

            StartCoroutine(AnimateSuccess(result));
            StartConfetti();
        }

        /// <summary>Fills in the postcard screen, without animating (also used for previews).</summary>
        public void ShowPostcard(Level level, Sprite mapArt, LevelResult result)
        {
            if (mapArt != null) background.SetSprite(mapArt);
            photo.SetSprite(level.LevelSprite);
            cityText.text = level.Name;
            factText.text = level.Fact ?? "";
            countryText.text = level.Country ?? "";
            postmarkText.text = $"LEVEL\n{level.Id}";

            int streak = Mathf.Clamp(result.streak, 0, StreakIntroView.MaxStreak);
            streakCountText.text = $"{streak} / {StreakIntroView.MaxStreak}";
            for (int i = 0; i < streakNodes.Length; i++)
            {
                int k = i + 1;
                bool justUnlocked = result.streak == k;
                streakNodes[i].earned.SetActive(k <= streak && !justUnlocked);
                streakNodes[i].unlocked.SetActive(justUnlocked);
                streakNodes[i].locked.SetActive(k > streak);
            }
            for (int i = 0; i < streakConnectors.Length; i++)
                streakConnectors[i].sprite = streak >= i + 2 ? connectorReached : connectorPending;
            streakCaption.text = streak >= StreakIntroView.MaxStreak
                ? "Full streak! Next level starts with all 3 boosters."
                : $"Win the next level first try to unlock {RewardNames[streak]}.";

            coinsText.text = $"+{result.coinsEarned}";
            movesLeftText.text = result.movesLeft.ToString();
        }

        private IEnumerator AnimateSuccess(LevelResult result)
        {
            sunburst.DOKill();
            sunburst.localRotation = Quaternion.identity;
            sunburst.DORotate(new Vector3(0, 0, -360), 40f, RotateMode.FastBeyond360)
                .SetEase(Ease.Linear).SetLoops(-1).SetLink(gameObject);

            StartCoroutine(VictoryTextEffect.Animate(titleText, startDelay: 0.3f, punchScale: 1.3f,
                punchDuration: 0.4f, sparkleEffectPrefab: victorySparkleEffectPrefab));

            // Postcard tosses in, settling at its tilt.
            Quaternion tilt = postcard.localRotation;
            postcard.localScale = Vector3.one * 0.6f;
            postcard.localRotation = tilt * Quaternion.Euler(0, 0, -10);
            postcard.DOScale(1f, 0.55f).SetEase(Ease.OutBack).SetDelay(0.15f).SetLink(gameObject);
            postcard.DOLocalRotateQuaternion(tilt, 0.55f).SetEase(Ease.OutBack).SetDelay(0.15f).SetLink(gameObject);

            PopIn(streakCard, 0.45f);
            PopIn(chips, 0.6f);
            PopIn((RectTransform)continueButton.transform, 0.75f);

            foreach (StreakNode node in streakNodes)
            {
                if (!node.unlocked.activeSelf) continue;
                node.unlocked.transform.localScale = Vector3.zero;
                node.unlocked.transform.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetDelay(0.9f).SetLink(node.unlocked);
                node.rays.DORotate(new Vector3(0, 0, -360), 8f, RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear).SetLoops(-1).SetLink(node.unlocked);
            }

            yield return new WaitForSeconds(0.8f);
            yield return CountUp(coinsText, result.coinsEarned, "+");

            continueButton.transform.DOScale(1.05f, 0.8f).SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo).SetLink(continueButton.gameObject);
        }

        private static IEnumerator CountUp(TMP_Text text, int target, string prefix)
        {
            float duration = Mathf.Clamp(target * 0.04f, 0.3f, 1.5f);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                text.text = prefix + Mathf.RoundToInt(Mathf.Lerp(0, target, t / duration));
                yield return null;
            }
            text.text = prefix + target;
            text.transform.DOPunchScale(Vector3.one * 0.2f, 0.3f, 5, 0.8f).SetLink(text.gameObject);
        }

        private static void PopIn(RectTransform rt, float delay)
        {
            rt.DOKill();
            rt.localScale = Vector3.zero;
            rt.DOScale(1f, 0.4f).SetEase(Ease.OutBack).SetDelay(delay).SetLink(rt.gameObject);
        }

        // ─── Out of moves ────────────────────────────────────────────────────

        public void ShowFailure(Action onGiveUp)
        {
            Open(success: false);
            HideEGPElements();
            failMessage.text = "Better luck next time!";
            SetUpGiveUp(onGiveUp);
            PopIn(failCard, 0.1f);
        }

        public void ShowEGP(EGPRound offer, bool canAfford, Action onPurchase, Action onGiveUp)
        {
            Open(success: false);
            failMessage.text = $"So close! Keep going with {offer.contents.extraMoves} extra moves?";

            egpButton.gameObject.SetActive(true);
            egpButton.interactable = canAfford;
            egpButtonLabel.text = $"+{offer.contents.extraMoves} moves";
            egpPriceText.text = offer.price.ToString();
            egpButton.onClick.RemoveAllListeners();
            egpButton.onClick.AddListener(() => onPurchase?.Invoke());
            notEnoughCoins.SetActive(!canAfford);

            SetUpGiveUp(onGiveUp);
            PopIn(failCard, 0.1f);
        }

        public void HideEGPElements()
        {
            egpButton.gameObject.SetActive(false);
            notEnoughCoins.SetActive(false);
        }

        /// <summary>First press warns that the streak will be lost; the second gives up.</summary>
        private void SetUpGiveUp(Action onGiveUp)
        {
            giveUpWarning.SetActive(false);
            giveUpButtonLabel.text = "Give up";
            giveUpButton.onClick.RemoveAllListeners();
            giveUpButton.onClick.AddListener(() =>
            {
                giveUpWarning.SetActive(true);
                giveUpButtonLabel.text = "Give up anyway";
                giveUpButton.onClick.RemoveAllListeners();
                giveUpButton.onClick.AddListener(() => onGiveUp?.Invoke());
            });
        }

        // ─── Shared ──────────────────────────────────────────────────────────

        private void Open(bool success)
        {
            StopAllCoroutines();
            StopConfetti();
            gameObject.SetActive(true);
            successPanel.SetActive(success);
            failPanel.SetActive(!success);
            group.DOKill();
            group.alpha = 0f;
            group.DOFade(1f, 0.3f).SetLink(gameObject);
        }

        public void Hide()
        {
            StopAllCoroutines();
            StopConfetti();
            continueButton.transform.DOKill();
            continueButton.transform.localScale = Vector3.one;
            gameObject.SetActive(false);
        }

        private void StartConfetti()
        {
            if (confettiEffectPrefab == null) return;
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            activeConfettiInstance = Instantiate(confettiEffectPrefab);
            activeConfettiInstance.Play(canvas.transform);
        }

        private void StopConfetti()
        {
            if (activeConfettiInstance == null) return;
            activeConfettiInstance.Stop();
            Destroy(activeConfettiInstance.gameObject);
            activeConfettiInstance = null;
        }
    }
}
