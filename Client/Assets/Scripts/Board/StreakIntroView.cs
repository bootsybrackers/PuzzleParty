using System;
using System.Collections;
using DG.Tweening;
using PuzzleParty.Board.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PuzzleParty.Board
{
    /// <summary>
    /// The streak intro shown before each level (mockup G2a): the board dims, a red "Win streak!"
    /// ribbon slides in with the three streak rewards (earned or locked), each earned reward flies
    /// to what it unlocks (Peek, the moves card, Free move), then the player taps to start.
    /// Built by GameHudBuilder.
    /// </summary>
    public class StreakIntroView : MonoBehaviour, IPointerClickHandler
    {
        public const int MaxStreak = 3;

        [Serializable]
        public class Reward
        {
            public GameObject earned;
            public GameObject locked;
            public RectTransform disc;  // the earned reward's disc: punches, and the token leaves from it
            public RectTransform token; // flies to the target; lives in the effects canvas
        }

        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform ribbon;
        [SerializeField] private TextMeshProUGUI streakText;
        [SerializeField] private Reward[] rewards = new Reward[MaxStreak];
        [SerializeField] private CanvasGroup tapHint;
        [SerializeField] private RectTransform sparkleParent;   // scaled so the trail's sizes suit this canvas
        [SerializeField] private GameObject movesBonusBadge;    // "+20" on the moves card
        [SerializeField] private CanvasGroup[] hudGroups;       // HUD bars drawn above the dim: no taps while it's up

        private const float RibbonSlide = 600f;
        private const float TokenFlight = 0.65f; // matches SparkleTrailEffect's trail duration

        private Vector2 ribbonHome;
        private bool homeStored;
        private bool waitingForTap;
        private bool tapped;

        /// <summary>
        /// Runs the whole intro. targets[i] is where reward i flies (null skips the flight);
        /// onLanded(i) runs once it arrives (e.g. counting the moves up) and may return null.
        /// Finishes after the player taps and the intro has gone.
        /// </summary>
        public IEnumerator Play(int streak, Transform[] targets, SparkleTrailEffect trailPrefab, Func<int, IEnumerator> onLanded)
        {
            Show(streak);
            SetHudTaps(false);

            ribbon.anchoredPosition = ribbonHome - new Vector2(RibbonSlide, 0);
            group.alpha = 0f;
            group.DOFade(1f, 0.25f).SetLink(gameObject);
            yield return ribbon.DOAnchorPos(ribbonHome, 0.55f).SetEase(Ease.OutBack).SetLink(gameObject).WaitForCompletion();
            yield return new WaitForSeconds(0.25f);

            for (int i = 0; i < MaxStreak; i++)
            {
                if (streak <= i || targets == null || i >= targets.Length || targets[i] == null) continue;
                yield return FlyReward(i, targets[i], trailPrefab);
                if (i == 1 && movesBonusBadge != null) PopIn(movesBonusBadge);
                IEnumerator landed = onLanded?.Invoke(i);
                if (landed != null) yield return landed;
            }

            // Tap anywhere to start.
            tapHint.gameObject.SetActive(true);
            tapHint.alpha = 0f;
            tapHint.DOFade(1f, 0.25f).SetLink(gameObject);
            tapHint.transform.DOScale(1.06f, 0.6f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(tapHint.gameObject);
            tapped = false;
            waitingForTap = true;
            while (!tapped) yield return null;
            waitingForTap = false;

            tapHint.transform.DOKill();
            ribbon.DOAnchorPos(ribbonHome + new Vector2(RibbonSlide, 0), 0.4f).SetEase(Ease.InBack).SetLink(gameObject);
            if (movesBonusBadge != null)
                movesBonusBadge.transform.DOScale(0f, 0.25f).SetDelay(0.15f).SetEase(Ease.InBack).SetLink(movesBonusBadge);
            yield return group.DOFade(0f, 0.3f).SetDelay(0.15f).SetLink(gameObject).WaitForCompletion();

            Hide();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (waitingForTap) tapped = true;
        }

        /// <summary>The intro at rest: ribbon in place, rewards set for the streak, no tap hint yet.</summary>
        public void Show(int streak)
        {
            if (!homeStored) { ribbonHome = ribbon.anchoredPosition; homeStored = true; }
            gameObject.SetActive(true);
            group.alpha = 1f;
            ribbon.anchoredPosition = ribbonHome;
            streakText.text = $"{Mathf.Clamp(streak, 0, MaxStreak)} / {MaxStreak}";
            for (int i = 0; i < rewards.Length; i++)
            {
                rewards[i].earned.SetActive(streak > i);
                rewards[i].locked.SetActive(streak <= i);
                if (rewards[i].token != null) rewards[i].token.gameObject.SetActive(false);
            }
            tapHint.gameObject.SetActive(false);
            if (movesBonusBadge != null) movesBonusBadge.SetActive(false);
        }

        /// <summary>The intro's end state, rewards delivered and waiting for the tap (for previews).</summary>
        public void ShowWaitingForTap(int streak)
        {
            Show(streak);
            tapHint.gameObject.SetActive(true);
            tapHint.alpha = 1f;
            if (movesBonusBadge != null) movesBonusBadge.SetActive(streak >= 2);
        }

        private void Hide()
        {
            SetHudTaps(true);
            ribbon.anchoredPosition = ribbonHome;
            gameObject.SetActive(false);
        }

        private IEnumerator FlyReward(int index, Transform target, SparkleTrailEffect trailPrefab)
        {
            Reward reward = rewards[index];
            reward.disc.DOPunchScale(Vector3.one * 0.18f, 0.3f, 6, 0.8f).SetLink(reward.disc.gameObject);
            yield return new WaitForSeconds(0.15f);

            Vector3 from = reward.disc.position;
            Vector3 to = target.position;
            bool trailDone = trailPrefab == null;
            if (trailPrefab != null)
            {
                SparkleTrailEffect trail = Instantiate(trailPrefab);
                trail.Play(from, to, sparkleParent, target, () => trailDone = true);
            }

            RectTransform token = reward.token;
            if (token != null)
            {
                // Arc out sideways, towards the screen's centre line, like the mockup's paths.
                Vector3 control = Vector3.Lerp(from, to, 0.5f) + (Vector3)(Vector2.Perpendicular(to - from).normalized
                    * Vector3.Distance(from, to) * 0.25f * (from.x < to.x ? -1f : 1f));
                token.gameObject.SetActive(true);
                token.position = from;
                token.localScale = Vector3.one;
                DOVirtual.Float(0f, 1f, TokenFlight, t =>
                {
                    float u = 1f - t;
                    token.position = u * u * from + 2f * u * t * control + t * t * to;
                }).SetEase(Ease.InQuad).SetLink(token.gameObject);
                token.DOScale(0.6f, 0.15f).SetDelay(TokenFlight - 0.1f).SetLink(token.gameObject)
                    .OnComplete(() => token.gameObject.SetActive(false));
            }

            float waited = 0f;
            while (!trailDone && waited < 3f) { waited += Time.deltaTime; yield return null; }
            if (trailPrefab == null) yield return new WaitForSeconds(TokenFlight);
        }

        private static void PopIn(GameObject go)
        {
            go.SetActive(true);
            go.transform.localScale = Vector3.zero;
            go.transform.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetLink(go);
        }

        private void SetHudTaps(bool on)
        {
            if (hudGroups == null) return;
            foreach (CanvasGroup g in hudGroups)
                if (g != null) g.blocksRaycasts = on;
        }
    }
}
