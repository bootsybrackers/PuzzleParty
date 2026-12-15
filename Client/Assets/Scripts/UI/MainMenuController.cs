using System.Collections;
using UnityEngine;
using DG.Tweening;
using PuzzleParty.Maps;
using PuzzleParty.Service;
using PuzzleParty.Progressions;
using PuzzleParty.Levels;
using PuzzleParty.Postcards;
using PuzzleParty.UI.Departures;

namespace PuzzleParty.UI
{
    /// <summary>
    /// Main menu: the departures board for the current map (DeparturesView). Coming back from a
    /// won level, the board flips that level to LANDED and the next to BOARDING, its landing
    /// light comes on, the coins count up and the "postcard added" badge shows; finishing a map
    /// shows the map completion overlay first, then flips in the next map.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private DeparturesView view;
        [SerializeField] private MapCompletionOverlayController mapCompletionOverlay;
        [SerializeField] private Collection.PostcardsView postcardsView;

        private ISceneLoader sceneLoader;
        private IProgressionService progressionService;
        private IMapService mapService;
        private ITransitionService transitionService;
        private ILevelService levelService;
        private IPostcardService postcardService;

        void Start()
        {
            var services = ServiceLocator.GetInstance();
            sceneLoader = services.Get<SceneLoader>();
            progressionService = services.Get<ProgressionService>();
            mapService = services.Get<MapService>();
            transitionService = services.Get<TransitionService>();
            levelService = services.Get<LevelService>();
            postcardService = services.Get<PostcardService>();

            view.PlayButton.onClick.AddListener(OnPlayButtonClicked);
            view.PostcardsButton.onClick.AddListener(OpenPostcards);
            view.PlayButton.transform.DOScale(1.05f, 0.8f).SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo).SetLink(view.PlayButton.gameObject);

            // Did we just win a level (and maybe finish a whole map)? Taking the result clears
            // it, so the celebration plays once.
            LevelResult result = services.Get<LevelResultService>().Take();
            if (result != null) postcardService.AddNew();

            // Hidden debug overlay (3 taps in the top-left corner).
            DebugOverlayController debug = gameObject.AddComponent<DebugOverlayController>();
            debug.OnClose = () => StartCoroutine(Refresh(flip: false));

            // "Out of content" overlay: shown when there's no next level or map left.
            EOCOverlayController eocOverlay = gameObject.AddComponent<EOCOverlayController>();

            int lastBeaten = progressionService.GetProgression().lastBeatenLevel;
            bool outOfContent = mapService.IsOutOfContent(lastBeaten);
            bool justCompletedMap = result != null && result.CompletedMap && !outOfContent;
            Map map = mapService.GetCurrentMap(lastBeaten);
            bool justLandedHere = result != null && !justCompletedMap && map != null && map.ContainsLevel(result.levelId);

            int coins = progressionService.GetProgression().coins;
            view.SetCoins(justLandedHere ? coins - result.coinsEarned : coins);
            view.SetNewPostcards(postcardService.NewCount);
            view.HidePostcardAdded();
            UpdatePlayButton();

            if (outOfContent)
                StartCoroutine(Refresh(flip: false));          // the finished last map, all landed
            else if (justLandedHere)
                StartCoroutine(ShowMap(map, landedOffset: -1, flip: false)); // as it was before this win
            else
                view.ClearBoard();                               // flips in once the screen is up

            transitionService.FadeIn(() =>
            {
                if (outOfContent)
                    eocOverlay.Show();
                else if (justCompletedMap)
                    StartCoroutine(ShowMapCompletion(result.completedMapId));
                else if (justLandedHere)
                    StartCoroutine(CelebrateLanding(map, result, coins));
                else
                    StartCoroutine(Refresh(flip: true));
            });
        }

        private void OnPlayButtonClicked()
        {
            sceneLoader.LoadGame();
        }

        private void OpenPostcards()
        {
            postcardService.ClearNew();
            view.SetNewPostcards(0);
            view.HidePostcardAdded();
            postcardsView.Open(mapService, postcardService, levelService,
                progressionService.GetProgression().lastBeatenLevel, OnPlayButtonClicked);
        }

        private void UpdatePlayButton()
        {
            // No level left: don't send the player into a level that doesn't exist
            // (GetNextLevel() returning null would crash BoardController).
            Level nextLevel = levelService.GetNextLevel();
            view.SetPlay(nextLevel != null ? $"Level {nextLevel.Id}" : "Play", nextLevel != null);
        }

        /// <summary>Shows the current map; landedOffset shows it as it was before recent wins.</summary>
        private IEnumerator ShowMap(Map map, int landedOffset, bool flip)
        {
            int landed = Mathf.Max(0, postcardService.GetCollectedCount(map) + landedOffset);
            yield return view.ShowMap(map, postcardService.GetPostcards(map), landed, NextMap(map), flip);
        }

        private IEnumerator Refresh(bool flip)
        {
            view.SetCoins(progressionService.GetProgression().coins);
            UpdatePlayButton();
            Map map = mapService.GetCurrentMap(progressionService.GetProgression().lastBeatenLevel);
            if (map != null) yield return ShowMap(map, 0, flip);
        }

        private IEnumerator CelebrateLanding(Map map, LevelResult result, int coins)
        {
            yield return new WaitForSeconds(0.3f);
            yield return ShowMap(map, 0, flip: true);
            view.PunchLight(result.levelId - map.startLevel);
            Postcard postcard = postcardService.GetPostcard(result.levelId);
            if (postcard != null) view.ShowPostcardAdded(postcard.City);
            yield return view.CountCoins(coins - result.coinsEarned, coins);
        }

        private IEnumerator ShowMapCompletion(int completedMapId)
        {
            yield return new WaitForSeconds(0.1f);
            Map completedMap = mapService.GetMapById(completedMapId);
            if (completedMap == null || mapCompletionOverlay == null)
            {
                yield return Refresh(flip: true);
                yield break;
            }

            Map next = NextMap(completedMap);
            mapCompletionOverlay.Show(completedMap.DisplayName, next?.DisplayName,
                () => StartCoroutine(Refresh(flip: true))); // coins include the map bonus by now
        }

        private Map NextMap(Map map)
        {
            Map[] all = mapService.GetAllMaps();
            for (int i = 0; i < all.Length - 1; i++)
                if (all[i].id == map.id) return all[i + 1];
            return null;
        }

        void OnDestroy()
        {
            if (view != null && view.PlayButton != null)
            {
                view.PlayButton.onClick.RemoveListener(OnPlayButtonClicked);
                view.PostcardsButton.onClick.RemoveListener(OpenPostcards);
                view.PlayButton.transform.DOKill();
            }
        }
    }
}
