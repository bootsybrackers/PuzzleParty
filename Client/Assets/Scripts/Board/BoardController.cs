using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using PuzzleParty.EGP;
using PuzzleParty.Levels;
using PuzzleParty.Maps;
using PuzzleParty.Progressions;
using PuzzleParty.Service;

namespace PuzzleParty.Board
{
    public enum MoveDirection
    {
        LEFT,
        RIGHT,
        UP,
        DOWN
    }

    public class BoardController : MonoBehaviour
    {
        /// <summary>Extra moves for a streak of 2 or more (streak intro's middle reward).</summary>
        public const int StreakBonusMoves = 20;

        [SerializeField]
        private LevelUIElements uiElements;

        [SerializeField] private InputHandler inputHandler;

        private ILevelService levelService;
        private IProgressionService progressionService;
        private ISceneLoader sceneLoader;
        private ITransitionService transitionService;
        private IEGPService egpService;
        private IBackendSyncService backendSync;
        private BoardView boardView;
        private BoardManager boardManager;
        private Level currentLevel;
        private HashSet<string> tilesMarkedCorrect = new HashSet<string>();
        private bool isFirstCheck = true;

        // Power-up tracking
        private bool hasUsedCompletePuzzle = false;
        private bool hasUsedSlot = false;
        private bool isSwapModeActive = false;
        private BoardTile swapFirstTile = null;

        void Start()
        {
            inputHandler.OnSwipe += OnSwipe;
            levelService = ServiceLocator.GetInstance().Get<LevelService>();
            progressionService = ServiceLocator.GetInstance().Get<ProgressionService>();
            sceneLoader = ServiceLocator.GetInstance().Get<SceneLoader>();
            transitionService = ServiceLocator.GetInstance().Get<TransitionService>();
            egpService = ServiceLocator.GetInstance().Get<EGPService>();
            backendSync = ServiceLocator.GetInstance().Get<BackendSyncService>();

            // Fade in from black when scene starts
            transitionService.FadeIn();

            if (backendSync.IsReady)
            {
                SetupLevel();
            }
            else
            {
                Debug.Log("[BoardController] Waiting for backend init before loading level");
                backendSync.OnReady += SetupLevel;
            }
        }

        void Update()
        {
#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.W))
                OnPuzzleSolved();
#endif
        }

        void OnSwipe(Vector3 startPos, MoveDirection direction)
        {
            BoardTile clickedTile = boardView.GetTileAtPosition(startPos);
            if (clickedTile == null) return;

            // Get the tile from the board with its current locked state
            BoardTile[][] currentBoard = boardManager.GetCurrentBoard();
            BoardTile actualTile = null;
            for (int i = 0; i < currentBoard.Length; i++)
            {
                for (int j = 0; j < currentBoard[i].Length; j++)
                {
                    BoardTile tile = currentBoard[i][j];
                    if (tile != null && tile.Row == clickedTile.Row && tile.Column == clickedTile.Column)
                    {
                        actualTile = tile;
                        break;
                    }
                }
                if (actualTile != null) break;
            }

            if (actualTile == null) return;

            if (boardManager.CanMoveTile(actualTile, direction))
            {
                boardManager.MoveTile(actualTile, direction);

                boardView.UpdateTilePositions(boardManager.GetCurrentBoard(), () => {
                    CheckForCorrectlyPlacedTiles();
                    CheckAndUnlockTiles();
                    CheckAndBreakIce();

                    if (boardManager.IsSolved)
                        OnPuzzleSolved();
                    else if (boardManager.MovesLeft <= 0)
                        OnOutOfMoves();
                });

                boardView.UpdateMovesDisplay(boardManager.MovesLeft);
            }
        }

        void SetupLevel()
        {
            Debug.Log($"[BoardController] SetupLevel called — backendSync.IsReady={backendSync?.IsReady}");
            egpService.ResetRounds();
#if UNITY_EDITOR
            // Level Editor "Test Level" override: launch a specific level regardless of progression.
            int forcedLevel = PlayerPrefs.GetInt("EditorForceLevel", -1);
            currentLevel = forcedLevel > 0 ? levelService.GetLevel(forcedLevel) : levelService.GetNextLevel();
#else
            currentLevel = levelService.GetNextLevel();
#endif

            if (currentLevel == null)
            {
                // No next level to play (e.g. all levels already beaten). The main menu's
                // Play button is disabled in this state so this shouldn't normally happen,
                // but GameScene can still be entered directly (Editor testing, a stale deep
                // link, etc.) - bail out to the main menu instead of crashing on
                // currentLevel.Id below and leaving the overlay's raw design-time content
                // on screen ("Well Done!" / "New Text" placeholders never get overwritten).
                Debug.LogWarning("[BoardController] No next level available - returning to main menu.");
                sceneLoader.LoadMainMenu();
                return;
            }

            Debug.Log($"[BoardController] Loading level {currentLevel.Id}");
            SetupTopBar();
            backendSync?.TrackEvent("game_start", new Dictionary<string, string> { { "level", currentLevel.Id.ToString() } });
            boardManager = new BoardManager(currentLevel);
            boardManager.Init();

            // Get current streak from progression
            Progression progression = progressionService.GetProgression();
            int currentStreak = progression.streak;

            boardView = GetComponent<BoardView>();
            boardView.Setup(currentLevel, boardManager.GetInitialBoard(), uiElements, currentStreak);

            // Initialize moves display
            boardView.UpdateMovesDisplay(boardManager.MovesLeft);

            // Hide game end overlay initially
            boardView.HideGameEndOverlay();

            // Reset tracking state
            tilesMarkedCorrect.Clear();
            isFirstCheck = true;
            inputHandler.DisableInput();

            // Reset power-up usage for this level
            hasUsedCompletePuzzle = false;
            hasUsedSlot = false;
            isSwapModeActive = false;
            swapFirstTile = null;
            SetupPowerUpButton();
            SetupSlotButton();

            // Unlock boosters based on streak: Peek at 1, Free move at 3
            SetBoosterLocked(uiElements.completePuzzleButton, currentStreak < 1);
            SetBoosterLocked(uiElements.slotButton, currentStreak < 3);

            // Apply moves bonus if streak >= 2. Applied to the underlying move count now
            // (gameplay is locked until the banner sequence below finishes anyway), but the
            // moves counter itself stays showing the original value and animates up to this
            // once the banner sequence reaches the moves icon - see BoardView.StartAnimation.
            if (currentStreak >= 2)
            {
                boardManager.AddMoves(StreakBonusMoves);
            }

            // Start the animation sequence with welcome text and scaling
            boardView.StartAnimation(boardManager.MovesLeft, () => {
                // After showing complete puzzle, animate the scramble
                boardView.AnimateScramble(boardManager.GetCurrentBoard(), () => {
                    // Do the first check to mark initially correct tiles without showing particles
                    CheckForCorrectlyPlacedTiles();

                    // Initialize chain state based on initial correct count (no animation)
                    int initialCorrectCount = boardManager.GetCorrectlyPlacedTilesCount();
                    boardView.UpdateChainProgress(initialCorrectCount);

                    // Now disable first check flag so future checks will show particles
                    isFirstCheck = false;

                    // Enable input after animations complete
                    inputHandler.EnableInput();
                });
            });
        }

        void CheckForCorrectlyPlacedTiles()
        {
            BoardTile[][] currentBoard = boardManager.GetCurrentBoard();

            for (int i = 0; i < currentBoard.Length; i++)
            {
                for (int j = 0; j < currentBoard[i].Length; j++)
                {
                    BoardTile tile = currentBoard[i][j];

                    // Check if tile is in correct position
                    if (tile != null && tile.Row == i && tile.Column == j)
                    {
                        string tileKey = $"{tile.Row}_{tile.Column}";

                        // If this tile hasn't been marked correct before
                        if (!tilesMarkedCorrect.Contains(tileKey))
                        {
                            tilesMarkedCorrect.Add(tileKey);

                            if (!isFirstCheck)
                            {
                                boardView.ShowCorrectTileEffect(tile.Row, tile.Column);
                            }
                        }
                    }
                    else
                    {
                        // If tile is not in correct position, remove it from the marked set
                        // so it can trigger particles again when placed correctly
                        if (tile != null)
                        {
                            string tileKey = $"{tile.Row}_{tile.Column}";
                            tilesMarkedCorrect.Remove(tileKey);
                        }
                    }
                }
            }

            // Update chain progress visualization (only after initial setup)
            if (!isFirstCheck)
            {
                int correctCount = boardManager.GetCorrectlyPlacedTilesCount();
                boardView.UpdateChainProgress(correctCount);
            }
        }

        void OnPuzzleSolved()
        {
            inputHandler.DisableInput();
            backendSync?.TrackEvent("game_end", new Dictionary<string, string> { { "level", currentLevel.Id.ToString() }, { "end_reason", "success" } });

            // Calculate coins earned (1 coin per remaining move)
            int coinsEarned = boardManager.MovesLeft;

            // Save progression
            Progression progression = progressionService.GetProgression();
            progression.coins += coinsEarned;

            // Update last beaten level if this is the next level
            progression.lastBeatenLevel = currentLevel.Id;

            progressionService.SaveProgression(progression);

            // Increment streak on win
            progressionService.IncrementStreak();
            _ = backendSync?.SyncAsync();

            // Recorded now rather than on Continue, so the menu still celebrates (and a map
            // completion still pays out) if the app is closed on the success screen.
            ServiceLocator.GetInstance().Get<LevelResultService>().Record(new LevelResult
            {
                levelId = currentLevel.Id,
                coinsEarned = coinsEarned,
                movesLeft = boardManager.MovesLeft,
                streak = progressionService.GetProgression().streak,
                completedMapId = MapCompletedBy(currentLevel.Id),
            });

            // Fill holes to show complete image, then show success overlay
            boardView.FillHolesAndShowOverlay(
                boardManager.GetInitialBoard(),
                success: true,
                coinsEarned: coinsEarned,
                onGiveUp: GiveUp,
                onNextLevel: LoadNextLevel
            );
        }

        void OnOutOfMoves()
        {
            inputHandler.DisableInput();

            // Check if EGP offer is available
            EGPRound offer = egpService.GetCurrentOffer();
            if (offer != null)
            {
                bool canAfford = egpService.CanAfford(progressionService);
                boardView.ShowEGPOverlay(
                    offer,
                    canAfford,
                    onPurchase: OnEGPPurchase,
                    onGiveUp: GiveUp
                );
            }
            else
            {
                progressionService.ResetStreak();

                // Show failure overlay
                boardView.ShowGameEndOverlay(
                    success: false,
                    coinsEarned: 0,
                    onGiveUp: GiveUp,
                    onNextLevel: LoadNextLevel
                );
            }
        }

        void OnEGPPurchase()
        {
            EGPContents contents = egpService.Purchase(progressionService);
            if (contents == null)
            {
                Debug.LogWarning("EGP purchase failed");
                return;
            }

            // Add extra moves
            boardManager.AddMoves(contents.extraMoves);
            boardView.UpdateMovesDisplay(boardManager.MovesLeft);

            // Hide overlay and resume gameplay
            boardView.HideGameEndOverlay();
            inputHandler.EnableInput();
        }

        void RestartLevel()
        {
            // Reset streak on manual restart
            progressionService.ResetStreak();

            // Clear all existing tile objects
            boardView.HideGameEndOverlay();

            // Destroy all tile GameObjects
            foreach (Transform child in boardView.transform)
            {
                Destroy(child.gameObject);
            }

            // Reset and setup level again
            SetupLevel();
        }

        void GiveUp()
        {
            backendSync?.TrackEvent("game_end", new Dictionary<string, string> { { "level", currentLevel.Id.ToString() }, { "end_reason", "fail" } });
            progressionService.ResetStreak();
            _ = backendSync?.SyncAsync();
            sceneLoader.LoadMainMenu();
        }

        void LoadNextLevel()
        {
            sceneLoader.LoadMainMenu();
        }

        /// <summary>The id of the map whose last level this is, or 0.</summary>
        static int MapCompletedBy(int levelId)
        {
            IMapService mapService = ServiceLocator.GetInstance().Get<MapService>();
            foreach (Map map in mapService.GetAllMaps())
            {
                if (map.endLevel == levelId)
                    return map.id;
            }
            return 0;
        }

        void SetupPowerUpButton()
        {
            if (uiElements.completePuzzleButton != null)
            {
                // Remove existing listeners
                uiElements.completePuzzleButton.onClick.RemoveAllListeners();

                // Add listener
                uiElements.completePuzzleButton.onClick.AddListener(OnCompletePuzzleButtonClicked);

                // Enable button (will be disabled after first use)
                uiElements.completePuzzleButton.interactable = true;
            }
            else
            {
                Debug.LogWarning("Complete Puzzle button is not assigned in UI Elements");
            }
        }

        void OnCompletePuzzleButtonClicked()
        {
            if (hasUsedCompletePuzzle)
            {
                Debug.LogWarning("Complete Puzzle power-up already used this level");
                return;
            }

            // Mark as used
            hasUsedCompletePuzzle = true;

            SetBoosterUsed(uiElements.completePuzzleButton);

            // Disable input during power-up
            inputHandler.DisableInput();

            // Show complete puzzle overlay for 3 seconds
            boardView.ShowCompletePuzzleOverlay(currentLevel.LevelSprite, () =>
            {
                inputHandler.EnableInput();
            });
        }

        /// <summary>City name, level pill and the map's background art.</summary>
        void SetupTopBar()
        {
            if (uiElements.levelTitleText != null)
                uiElements.levelTitleText.text = currentLevel.Name;
            if (uiElements.levelNumberText != null)
                uiElements.levelNumberText.text = $"Level {currentLevel.Id}";

            if (uiElements.backgroundArt != null)
            {
                IMapService mapService = ServiceLocator.GetInstance().Get<MapService>();
                foreach (Map map in mapService.GetAllMaps())
                {
                    if (!map.ContainsLevel(currentLevel.Id)) continue;
                    Sprite art = Resources.Load<Sprite>($"Images/Maps/map_{map.id}");
                    if (art != null) uiElements.backgroundArt.SetSprite(art);
                    break;
                }
            }
        }

        // Boosters keep their place in the redesigned HUD (BoosterButtonView) and show
        // locked / used states; buttons without one (old HUD) are hidden while locked.
        static void SetBoosterLocked(Button button, bool locked)
        {
            if (button == null) return;
            var view = button.GetComponent<BoosterButtonView>();
            if (view != null) view.SetLocked(locked);
            else button.gameObject.SetActive(!locked);
        }

        static void SetBoosterUsed(Button button)
        {
            if (button == null) return;
            var view = button.GetComponent<BoosterButtonView>();
            if (view != null) view.SetInteractable(false);
            else button.interactable = false;
        }

        void CheckAndUnlockTiles()
        {
            List<(int row, int col)> unlockedTiles = boardManager.CheckAndUnlockTiles();

            if (unlockedTiles.Count > 0)
            {
                // Trigger unlock animation for each tile
                foreach (var tile in unlockedTiles)
                {
                    boardView.AnimateUnlock(tile.row, tile.col);
                }

                // Force update tile positions to remove chains immediately if animation doesn't work
                // This will call UpdateChainOverlay for all tiles with the current locked state
                boardView.UpdateTilePositions(boardManager.GetCurrentBoard(), null);
            }
        }

        void CheckAndBreakIce()
        {
            List<(int row, int col)> brokeIce = boardManager.CheckAndBreakIce();

            if (brokeIce.Count > 0)
            {
                inputHandler.DisableInput();
                boardView.AnimateIceBreak(brokeIce, () => {
                    boardView.UpdateTilePositions(boardManager.GetCurrentBoard(), null);
                    inputHandler.EnableInput();
                });
            }
        }

        void SetupSlotButton()
        {
            if (uiElements.slotButton == null) return;
            uiElements.slotButton.onClick.RemoveAllListeners();
            uiElements.slotButton.onClick.AddListener(OnSlotButtonClicked);
            uiElements.slotButton.interactable = true;
        }

        void OnSlotButtonClicked()
        {
            if (hasUsedSlot || isSwapModeActive) return;

            hasUsedSlot = true;
            SetBoosterUsed(uiElements.slotButton);

            isSwapModeActive = true;
            swapFirstTile = null;

            inputHandler.DisableInput();
            inputHandler.EnableTapMode();
            inputHandler.OnTap += OnSwapTileTapped;

            boardView.ShowSwapMode();
        }

        void OnSwapTileTapped(Vector3 worldPos)
        {
            BoardTile tapped = boardView.GetTileAtPosition(worldPos);

            // Nothing under the tap point — see if it's an empty hole we can move the
            // already-selected tile into instead.
            if (tapped == null)
            {
                if (swapFirstTile == null) return;
                if (!boardView.TryGetGridPosition(worldPos, out int targetRow, out int targetCol)) return;

                BoardTile[][] board = boardManager.GetCurrentBoard();
                if (targetRow < 0 || targetRow >= board.Length ||
                    targetCol < 0 || targetCol >= board[targetRow].Length) return;
                if (board[targetRow][targetCol] != null) return; // not actually a hole

                BoardTile tileToMove = swapFirstTile;
                ExitSwapMode();

                if (!boardManager.PowerUpMoveTileToHole(tileToMove, targetRow, targetCol)) return;

                boardView.AnimateTileMoveToHole(tileToMove, targetRow, targetCol, OnPowerUpMoveResolved);
                boardView.UpdateMovesDisplay(boardManager.MovesLeft);
                return;
            }

            // Resolve the tile's current state from the board
            BoardTile[][] currentBoard = boardManager.GetCurrentBoard();
            BoardTile actualTile = null;
            for (int i = 0; i < currentBoard.Length; i++)
            {
                for (int j = 0; j < currentBoard[i].Length; j++)
                {
                    BoardTile t = currentBoard[i][j];
                    if (t != null && t.Row == tapped.Row && t.Column == tapped.Column)
                    { actualTile = t; break; }
                }
                if (actualTile != null) break;
            }

            if (actualTile == null || actualTile.IsLocked || actualTile.IsIced) return;

            if (swapFirstTile == null)
            {
                swapFirstTile = actualTile;
                boardView.ShowTileSelectedForSwap(actualTile.Row, actualTile.Column);
            }
            else
            {
                // Same tile tapped again — deselect
                if (swapFirstTile.Row == actualTile.Row && swapFirstTile.Column == actualTile.Column)
                {
                    swapFirstTile = null;
                    boardView.ClearTileSelection();
                    return;
                }

                BoardTile tile1 = swapFirstTile;
                BoardTile tile2 = actualTile;

                ExitSwapMode();

                boardManager.PowerUpSwapTiles(tile1, tile2);

                boardView.AnimateTileSwap(tile1, tile2, OnPowerUpMoveResolved);

                boardView.UpdateMovesDisplay(boardManager.MovesLeft);
            }
        }

        void OnPowerUpMoveResolved()
        {
            CheckForCorrectlyPlacedTiles();
            CheckAndUnlockTiles();
            CheckAndBreakIce();

            if (boardManager.IsSolved)
                OnPuzzleSolved();
        }

        void ExitSwapMode()
        {
            isSwapModeActive = false;
            swapFirstTile = null;
            inputHandler.OnTap -= OnSwapTileTapped;
            inputHandler.DisableTapMode();
            boardView.HideSwapMode();
            inputHandler.EnableInput();
        }

    }
}