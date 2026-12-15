using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using TMPro;
using PuzzleParty.EGP;
using PuzzleParty.Levels;
using PuzzleParty.Board.Effects;

namespace PuzzleParty.Board
{

    public class BoardView : MonoBehaviour
    {
        private Dictionary<string, GameObject> tileObjects = new Dictionary<string, GameObject>();
        private Level level;
        private LevelUIElements uiElements;
        private int currentStreak; // Current streak count for powerup display

        [Header("Effect Prefabs")]
        [SerializeField] private SparkleTrailEffect sparkleTrailEffectPrefab;
        [SerializeField] private BoardShineEffect boardShineEffectPrefab;
        [SerializeField] private TileSelectEffect tileSelectEffectPrefab;

        private BoardShineEffect activeShineEffect;
        private TileSelectEffect activeSelectEffect;

        [Header("Overlays")]
        [SerializeField] private GameEndOverlayController gameEndOverlay;
        [SerializeField] private ChainSystem chainSystem;
        [SerializeField] private IceSystem iceSystem;

        // Dynamic tile sizing
        private int tilePixelWidth;
        private int tilePixelHeight;
        private float desiredTileWorldWidth;
        private float desiredTileWorldHeight;
        private Vector2 boardWorldSize;

        // Puzzle images are 2:3 (1024x1536); see TileFactory.TEXTURE_WIDTH/HEIGHT.
        private const float BoardAspect = 2f / 3f;
        private static readonly Vector2 FallbackBoardWorldSize = new Vector2(4f, 6f);

        public void Setup(Level level, BoardTile[][] initialBoard, LevelUIElements uiElements, int currentStreak)
        {
            this.level = level;
            this.uiElements = uiElements;
            this.currentStreak = currentStreak;

            chainSystem.Initialize();
            chainSystem.SetTileObjects(tileObjects);
            iceSystem.Initialize();
            iceSystem.SetTileObjects(tileObjects);

            int cols = level.Columns;
            int rows = level.Rows;

            // Calculate dynamic tile size based on board dimensions
            // The texture is always 768x1152, divide it by the grid size
            tilePixelWidth = TileFactory.TEXTURE_WIDTH / cols;
            tilePixelHeight = TileFactory.TEXTURE_HEIGHT / rows;

            // The board fills this object's rect (the frame in the HUD) at the image's 2:3
            // aspect; tiles split it evenly, so they're slightly rectangular on e.g. 3x5 grids.
            boardWorldSize = MeasureBoardWorldSize();
            desiredTileWorldWidth = boardWorldSize.x / cols;
            desiredTileWorldHeight = boardWorldSize.y / rows;

            iceSystem.SetGridInfo(transform, cols, rows, desiredTileWorldWidth, desiredTileWorldHeight);

            Texture2D tex = level.LevelSprite.texture;
            Texture2D newTex = TileFactory.ResizeTexture(tex, TileFactory.TEXTURE_WIDTH, TileFactory.TEXTURE_HEIGHT);

            // Create tiles in their initial (correct) positions
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    BoardTile tile = initialBoard[i][j];
                    if (tile != null)
                    {
                        // For initial board: tile is at its solved position
                        // Texture slice: based on tile's identity (which piece of puzzle)
                        // Display position: based on where it is in the board array [i][j]
                        int displayCol = j + 1;  // Convert 0-indexed to 1-indexed
                        int displayRow = i + 1;  // Convert 0-indexed to 1-indexed

                        GameObject tileObj = TileFactory.CreateTile(newTex, tile.Column + 1, tile.Row + 1, displayCol, displayRow, tilePixelWidth, tilePixelHeight, desiredTileWorldWidth, desiredTileWorldHeight, cols, rows, transform);
                        string key = TileFactory.GetTileKey(tile.Row, tile.Column);
                        tileObjects[key] = tileObj;

                        // Don't add chains during setup - we'll add them after scramble animation
                    }
                }
            }
        }

        /// <summary>
        /// The largest 2:3 area that fits in this object's RectTransform, in world units. The
        /// canvas is in camera mode, so the rect's corners are world positions.
        /// </summary>
        private Vector2 MeasureBoardWorldSize()
        {
            var rect = transform as RectTransform;
            if (rect == null) return FallbackBoardWorldSize;

            Canvas.ForceUpdateCanvases(); // apply layout (frame aspect fitter) before measuring
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            float width = Vector3.Distance(corners[0], corners[3]);
            float height = Vector3.Distance(corners[0], corners[1]);
            if (width <= 0f || height <= 0f) return FallbackBoardWorldSize;

            if (width / height > BoardAspect) width = height * BoardAspect;
            else height = width / BoardAspect;
            return new Vector2(width, height);
        }

        public void StartAnimation(int finalMovesCount, System.Action onComplete)
        {
            StartCoroutine(ShowCompletePuzzle(finalMovesCount, onComplete));
        }

        private IEnumerator ShowCompletePuzzle(int finalMovesCount, System.Action onComplete)
        {
            // Board stays at full scale from the start - no scaling animation

            // Prepare banner and wait one frame to ensure changes are applied
            if (uiElements?.levelBanner != null)
            {
                // Set level name on banner
                if (uiElements?.levelBannerText != null)
                {
                    uiElements.levelBannerText.text = $"{level.Name}";
                }

                // Set initial alpha to 0 for fade-in effect
                CanvasGroup canvasGroup = uiElements.levelBanner.GetComponent<CanvasGroup>();
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 0f;
                }

                // Get RectTransform and store original position
                RectTransform rectTransform = uiElements.levelBanner.GetComponent<RectTransform>();
                if (rectTransform != null)
                {
                    Vector2 originalAnchoredPos = rectTransform.anchoredPosition;

                    // Position banner off-screen to the left (1200 pixels to ensure fully off-screen)
                    Vector2 bannerStartAnchoredPos = originalAnchoredPos;
                    bannerStartAnchoredPos.x -= 1200f;
                    rectTransform.anchoredPosition = bannerStartAnchoredPos;

                    // Wait one frame for changes to take effect
                    yield return null;
                }
            }

            // Setup streak icons immediately (visible when banner slides in)
            if (uiElements?.streakIcons != null && uiElements.streakIcons.Length == 3)
            {
                Sprite lockSprite = Resources.Load<Sprite>("Images/Icon_ImageIcon_lock_00");

                for (int i = 0; i < 3; i++)
                {
                    GameObject icon = uiElements.streakIcons[i];
                    if (icon != null)
                    {
                        // Show icon at full scale
                        icon.transform.localScale = Vector3.one;

                        // Tint icon based on active/passive state
                        Image img = icon.GetComponent<Image>();
                        if (img != null)
                        {
                            img.color = (i < currentStreak) ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f);
                        }

                        // Ensure CanvasGroup is fully visible
                        CanvasGroup iconCanvasGroup = icon.GetComponent<CanvasGroup>();
                        if (iconCanvasGroup == null)
                        {
                            iconCanvasGroup = icon.AddComponent<CanvasGroup>();
                        }
                        iconCanvasGroup.alpha = 1f;

                        // Remove any existing lock overlay
                        Transform existingLock = icon.transform.Find("LockOverlay");
                        if (existingLock != null)
                        {
                            Destroy(existingLock.gameObject);
                        }

                        // Add lock overlay on inactive icons
                        if (i >= currentStreak && lockSprite != null)
                        {
                            GameObject lockObj = new GameObject("LockOverlay");
                            lockObj.transform.SetParent(icon.transform, false);

                            Image lockImg = lockObj.AddComponent<Image>();
                            lockImg.sprite = lockSprite;
                            lockImg.raycastTarget = false;

                            RectTransform lockRect = lockObj.GetComponent<RectTransform>();
                            // Center the lock on the icon
                            lockRect.anchorMin = new Vector2(0.5f, 0.5f);
                            lockRect.anchorMax = new Vector2(0.5f, 0.5f);
                            lockRect.pivot = new Vector2(0.5f, 0.5f);
                            lockRect.anchoredPosition = Vector2.zero;
                            lockRect.sizeDelta = new Vector2(35f, 35f);
                        }
                    }
                }
            }

            // Step 1: Slide in banner from left
            if (uiElements?.levelBanner != null)
            {
                RectTransform rectTransform = uiElements.levelBanner.GetComponent<RectTransform>();
                CanvasGroup canvasGroup = uiElements.levelBanner.GetComponent<CanvasGroup>();

                // Ensure banner is fully visible (no fade)
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 1f;
                }

                if (rectTransform != null)
                {
                    // Calculate the target position (slide back to original position)
                    Vector2 targetAnchoredPos = rectTransform.anchoredPosition;
                    targetAnchoredPos.x += 1200f; // Move from left to original position

                    // Slide in the banner with smooth easing
                    rectTransform.DOAnchorPos(targetAnchoredPos, 0.6f).SetEase(Ease.OutBack);
                }
            }

            // Wait for banner slide-in to complete
            yield return new WaitForSeconds(0.6f);

            // Keep banner visible for a moment
            yield return new WaitForSeconds(0.5f);

            // Animate powerup unlocks (icon to button/text effects), in a fixed presentation
            // order regardless of which combination is active: painting, then extra moves,
            // then the glove.
            if (currentStreak >= 1 && uiElements.streakIcons != null && uiElements.streakIcons.Length > 0)
            {
                // Painting unlock animation (streak >= 1)
                if (uiElements.completePuzzleButton != null)
                {
                    yield return StartCoroutine(AnimateIconToTarget(uiElements.streakIcons[0], uiElements.completePuzzleButton.transform));
                }
            }

            if (currentStreak >= 2 && uiElements.streakIcons != null && uiElements.streakIcons.Length > 1)
            {
                // Moves bonus animation (streak >= 2): fly the icon in, then count the moves
                // display up from its original value to the boosted total.
                if (uiElements.movesText != null)
                {
                    yield return StartCoroutine(AnimateIconToTarget(uiElements.streakIcons[1], uiElements.movesText.transform));
                    yield return StartCoroutine(AnimateMovesCounter(finalMovesCount));
                }
            }

            if (currentStreak >= 3 && uiElements.streakIcons != null && uiElements.streakIcons.Length > 2)
            {
                // Slot (glove) unlock animation (streak >= 3)
                if (uiElements.slotButton != null)
                {
                    yield return StartCoroutine(AnimateIconToTarget(uiElements.streakIcons[2], uiElements.slotButton.transform));
                }
            }

            // Step 2: Slide out banner to the left
            if (uiElements?.levelBanner != null)
            {
                RectTransform rectTransform = uiElements.levelBanner.GetComponent<RectTransform>();
                CanvasGroup exitCanvasGroup = uiElements.levelBanner.GetComponent<CanvasGroup>();

                if (rectTransform != null)
                {
                    Vector2 exitPos = rectTransform.anchoredPosition;
                    exitPos.x -= 1200f;

                    rectTransform.DOAnchorPos(exitPos, 0.5f)
                        .SetEase(Ease.InBack)
                        .OnComplete(() =>
                        {
                            if (exitCanvasGroup != null) exitCanvasGroup.alpha = 0f;
                        });
                }
            }

            // Wait for banner exit animation to complete
            yield return new WaitForSeconds(0.5f);

            // Brief pause before scrambling
            yield return new WaitForSeconds(0.3f);

            // Signal that we're ready to scramble
            onComplete?.Invoke();
        }

        private IEnumerator AnimateIconToTarget(GameObject sourceIcon, Transform target)
        {
            if (sourceIcon == null || target == null)
            {
                yield break;
            }

            // Get the canvas to parent sparkles to
            Canvas canvas = uiElements.levelBanner.GetComponentInParent<Canvas>();
            Transform sparkleParent = canvas != null ? canvas.transform : uiElements.levelBanner.transform.parent;

            // Get source and target positions
            RectTransform sourceRect = sourceIcon.GetComponent<RectTransform>();
            Vector3 sourcePos = sourceRect != null ? sourceRect.position : sourceIcon.transform.position;

            // Convert target position to the sparkle canvas coordinate space
            Vector3 targetPos;
            Canvas targetCanvas = target.GetComponentInParent<Canvas>();
            if (targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                Camera targetCam = targetCanvas.worldCamera ?? Camera.main;
                Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(targetCam, target.position);
                targetPos = new Vector3(screenPoint.x, screenPoint.y, 0f);
            }
            else
            {
                targetPos = target.position;
            }

            // Instantiate sparkle trail effect
            bool trailComplete = false;

            if (sparkleTrailEffectPrefab != null)
            {
                SparkleTrailEffect trail = Instantiate(sparkleTrailEffectPrefab);
                trail.Play(sourcePos, targetPos, sparkleParent, target, () => { trailComplete = true; });
            }
            else
            {
                Debug.LogWarning("SparkleTrailEffect prefab not assigned, skipping sparkle trail");
                trailComplete = true;
            }

            // Wait for the trail to complete
            while (!trailComplete)
            {
                yield return null;
            }
        }

        /// <summary>
        /// Counts the moves display up from whatever it's currently showing to targetMoves,
        /// timed to land right as the streak-bonus icon arrives at the moves counter.
        /// </summary>
        private IEnumerator AnimateMovesCounter(int targetMoves)
        {
            if (uiElements?.movesText == null) yield break;

            if (!int.TryParse(uiElements.movesText.text, out int startMoves) || startMoves == targetMoves)
            {
                uiElements.movesText.text = $"{targetMoves}";
                yield break;
            }

            float duration = Mathf.Clamp(Mathf.Abs(targetMoves - startMoves) * 0.03f, 0.3f, 1f);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                int current = Mathf.RoundToInt(Mathf.Lerp(startMoves, targetMoves, t));
                uiElements.movesText.text = $"{current}";
                yield return null;
            }

            uiElements.movesText.text = $"{targetMoves}";
            uiElements.movesText.transform.DOPunchScale(Vector3.one * 0.25f, 0.35f, 5, 0.8f)
                .SetLink(uiElements.movesText.gameObject);
        }

        public void AnimateScramble(BoardTile[][] scrambledBoard, System.Action onComplete)
        {
            DG.Tweening.Sequence scrambleSequence = DOTween.Sequence();

            // Track which tiles are still on the board
            HashSet<string> tilesInScrambledBoard = new HashSet<string>();

            // Animate each tile to its scrambled position
            for (int i = 0; i < scrambledBoard.Length; i++)
            {
                for (int j = 0; j < scrambledBoard[i].Length; j++)
                {
                    BoardTile tile = scrambledBoard[i][j];
                    if (tile != null)
                    {
                        string key = TileFactory.GetTileKey(tile.Row, tile.Column);
                        tilesInScrambledBoard.Add(key);

                        if (tileObjects.TryGetValue(key, out GameObject tileObj))
                        {
                            // Calculate target position based on scrambled board position (i, j)
                            Vector3 targetPos = TileFactory.GetTileLocalPosition(j + 1, i + 1, level.Columns, level.Rows, desiredTileWorldWidth, desiredTileWorldHeight, transform.lossyScale);

                            // Add this tile's movement to the sequence (all tiles move in parallel)
                            scrambleSequence.Join(tileObj.transform.DOLocalMove(targetPos, 1f).SetEase(Ease.InOutQuad));
                        }
                    }
                }
            }

            // Destroy tiles that are now holes (not in scrambled board)
            List<string> tilesToRemove = new List<string>();
            foreach (var kvp in tileObjects)
            {
                if (!tilesInScrambledBoard.Contains(kvp.Key))
                {
                    // Fade out and destroy this tile
                    GameObject tileObj = kvp.Value;
                    SpriteRenderer sr = tileObj.GetComponent<SpriteRenderer>();
                    if (sr != null)
                    {
                        scrambleSequence.Join(DOTween.ToAlpha(() => sr.color, x => sr.color = x, 0f, 1f));
                    }
                    tilesToRemove.Add(kvp.Key);
                }
            }

            // Call onComplete when animation finishes and clean up destroyed tiles
            scrambleSequence.OnComplete(() => {
                foreach (string key in tilesToRemove)
                {
                    if (tileObjects.TryGetValue(key, out GameObject tileObj))
                    {
                        Destroy(tileObj);
                        tileObjects.Remove(key);
                    }
                }

                // After scramble completes, add locks with animation
                AnimateLocksAppearing(scrambledBoard, () => {
                    iceSystem.AnimateIceAppearing(scrambledBoard);
                    onComplete?.Invoke();
                });
            });
        }

        private void AnimateLocksAppearing(BoardTile[][] scrambledBoard, System.Action onComplete)
        {
            // Calculate how many tiles are correctly placed after scramble
            int correctCount = 0;
            for (int i = 0; i < scrambledBoard.Length; i++)
            {
                for (int j = 0; j < scrambledBoard[i].Length; j++)
                {
                    BoardTile tile = scrambledBoard[i][j];
                    if (tile != null && tile.Row == i && tile.Column == j)
                    {
                        correctCount++;
                    }
                }
            }
            int tilesRemaining = Mathf.Max(1, 4 - correctCount); // At least 1 to show chains
            chainSystem.SetInitialState(tilesRemaining);

            // Find all locked tiles in the scrambled board
            List<GameObject> lockedTileObjects = new List<GameObject>();

            for (int i = 0; i < scrambledBoard.Length; i++)
            {
                for (int j = 0; j < scrambledBoard[i].Length; j++)
                {
                    BoardTile tile = scrambledBoard[i][j];
                    if (tile != null && tile.IsLocked)
                    {
                        string key = TileFactory.GetTileKey(tile.Row, tile.Column);
                        if (tileObjects.TryGetValue(key, out GameObject tileObj))
                        {
                            lockedTileObjects.Add(tileObj);
                        }
                    }
                }
            }

            if (lockedTileObjects.Count > 0)
            {

                // Add chains to all locked tiles with stagger animation
                DG.Tweening.Sequence lockSequence = DOTween.Sequence();

                for (int i = 0; i < lockedTileObjects.Count; i++)
                {
                    GameObject tileObj = lockedTileObjects[i];

                    // Add chain overlay with correct initial state
                    chainSystem.AddChainOverlay(tileObj, tilesRemaining);

                    float delay = i * 0.1f; // 0.1 second stagger between each lock

                    // Find the dark overlay and animate it
                    ChainOverlayController controller = tileObj.GetComponentInChildren<ChainOverlayController>();
                    if (controller != null)
                    {
                        SpriteRenderer darkSr = controller.DarkOverlayRenderer;
                        if (darkSr != null)
                        {
                            Color darkColor = darkSr.color;
                            float targetAlpha = darkColor.a;
                            darkColor.a = 0f;
                            darkSr.color = darkColor;
                            lockSequence.Insert(delay, darkSr.DOFade(targetAlpha, 0.5f));
                        }

                        SpriteRenderer chainSr = controller.ChainRenderer;
                        if (chainSr != null)
                        {
                            // Save the target scale
                            Vector3 targetScale = controller.transform.localScale;

                            // Start with scale 0
                            controller.transform.localScale = Vector3.zero;

                            // Animate scale up with bounce
                            lockSequence.Insert(delay, controller.transform.DOScale(targetScale, 0.5f).SetEase(Ease.OutBack).SetLink(controller.gameObject));

                            // Fade in chain sprite
                            Color color = chainSr.color;
                            color.a = 0f;
                            chainSr.color = color;
                            lockSequence.Insert(delay, chainSr.DOFade(1f, 0.5f));
                        }
                    }
                }

                lockSequence.OnComplete(() => onComplete?.Invoke());
            }
            else
            {
                onComplete?.Invoke();
            }
        }

        public BoardTile GetTileAtPosition(Vector3 worldPosition)
        {
            foreach (var kvp in tileObjects)
            {
                GameObject tileObj = kvp.Value;
                SpriteRenderer sr = tileObj.GetComponent<SpriteRenderer>();

                if (sr != null)
                {
                    Vector3 checkPosition = new Vector3(worldPosition.x, worldPosition.y, tileObj.transform.position.z);

                    if (sr.bounds.Contains(checkPosition))
                    {
                        string[] parts = kvp.Key.Split('_');
                        int row = int.Parse(parts[0]);
                        int col = int.Parse(parts[1]);
                        return new BoardTile { Row = row, Column = col };
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Resolves a world position to a physical board grid cell (array indices into
        /// BoardManager's board[][], i.e. row/column of the current layout - not the tile's
        /// home Row/Column identity). Works for holes too, since it's computed from grid
        /// geometry rather than from an existing tile GameObject like GetTileAtPosition is.
        /// Returns false if the position falls outside the board entirely.
        /// </summary>
        public bool TryGetGridPosition(Vector3 worldPosition, out int row, out int col)
        {
            row = -1;
            col = -1;

            if (level == null || desiredTileWorldWidth <= 0f || desiredTileWorldHeight <= 0f)
                return false;

            Vector3 local = transform.InverseTransformPoint(worldPosition);
            Vector3 scale = transform.lossyScale;
            float localX = local.x * scale.x;
            float localY = local.y * scale.y;

            float boardWidth = level.Columns * desiredTileWorldWidth;
            float boardHeight = level.Rows * desiredTileWorldHeight;
            float startX = -boardWidth / 2f + desiredTileWorldWidth / 2f;
            float startY = boardHeight / 2f - desiredTileWorldHeight / 2f;

            int displayCol = Mathf.RoundToInt((localX - startX) / desiredTileWorldWidth) + 1;
            int displayRow = Mathf.RoundToInt((startY - localY) / desiredTileWorldHeight) + 1;

            if (displayCol < 1 || displayCol > level.Columns || displayRow < 1 || displayRow > level.Rows)
                return false;

            row = displayRow - 1;
            col = displayCol - 1;
            return true;
        }

        public void UpdateTilePositions(BoardTile[][] currentBoard, System.Action onComplete = null)
        {
            // Animate tiles to their new positions
            bool hasAnimations = false;
            DG.Tweening.Sequence moveSequence = DOTween.Sequence();

            for (int i = 0; i < currentBoard.Length; i++)
            {
                for (int j = 0; j < currentBoard[i].Length; j++)
                {
                    BoardTile tile = currentBoard[i][j];
                    if (tile != null)
                    {
                        string key = TileFactory.GetTileKey(tile.Row, tile.Column);
                        if (tileObjects.TryGetValue(key, out GameObject tileObj))
                        {
                            Vector3 targetPos = TileFactory.GetTileLocalPosition(j + 1, i + 1, level.Columns, level.Rows, desiredTileWorldWidth, desiredTileWorldHeight, transform.lossyScale);
                            moveSequence.Join(tileObj.transform.DOLocalMove(targetPos, 0.25f).SetEase(Ease.OutBack));
                            hasAnimations = true;

                            // Update chain overlay based on locked state
                            chainSystem.UpdateChainOverlay(tileObj, tile.IsLocked);
                        }
                    }
                }
            }

            // Call onComplete when animations finish
            if (hasAnimations && onComplete != null)
            {
                moveSequence.OnComplete(() => onComplete?.Invoke());
            }
            else if (!hasAnimations && onComplete != null)
            {
                onComplete?.Invoke();
            }
        }

        public void UpdateMovesDisplay(int movesLeft)
        {
            if (uiElements?.movesText != null)
            {
                uiElements.movesText.text = $"{movesLeft}";
            }
        }

        public void ShowCorrectTileEffect(int tileRow, int tileCol)
        {
            string key = TileFactory.GetTileKey(tileRow, tileCol);

            if (tileObjects.TryGetValue(key, out GameObject tileObj))
            {
                if (uiElements?.correctTileParticlesPrefab != null)
                {

                    // Instantiate in world space at tile's position
                    Vector3 tileWorldPos = tileObj.transform.position;
                    ParticleSystem particles = Instantiate(
                        uiElements.correctTileParticlesPrefab,
                        tileWorldPos,
                        Quaternion.identity
                    );

                    // Keep particles at tile's XY position, but slightly in front in Z
                    Vector3 particlePos = tileWorldPos;
                    particlePos.z = tileWorldPos.z - 1f; // Slightly in front of the tile
                    particles.transform.position = particlePos;

                    // Don't override scale - use the prefab's scale
                    // particles.transform.localScale stays at prefab default

                    // Ensure particle system doesn't loop
                    var main = particles.main;
                    main.loop = false; // Play once only

                    // Ensure renderer is visible
                    var renderer = particles.GetComponent<ParticleSystemRenderer>();
                    if (renderer != null)
                    {
                        renderer.sortingOrder = 100; // Render on top
                    }

                    // Play the particle system - don't override settings, use prefab config
                    particles.Play();

                    // Destroy the particle system after it finishes playing
                    float duration = main.duration + main.startLifetime.constantMax;
                    Destroy(particles.gameObject, duration);
                }
                else
                {
                    Debug.LogWarning("No particle system prefab assigned! Using fallback effect.");
                    // Fallback: Create a simple scale pulse and glow effect if no particle system
                    SpriteRenderer sr = tileObj.GetComponent<SpriteRenderer>();
                    if (sr != null)
                    {
                        // Store original color
                        Color originalColor = sr.color;

                        // Create sequence for the effect
                        DG.Tweening.Sequence effectSequence = DOTween.Sequence().SetLink(tileObj);

                        // Scale pulse
                        effectSequence.Append(tileObj.transform.DOScale(tileObj.transform.localScale * 1.2f, 0.2f).SetEase(Ease.OutQuad));
                        effectSequence.Append(tileObj.transform.DOScale(tileObj.transform.localScale, 0.2f).SetEase(Ease.InQuad));

                        // Flash green color
                        effectSequence.Join(DOTween.To(() => sr.color, x => sr.color = x, Color.green, 0.2f));
                        effectSequence.Append(DOTween.To(() => sr.color, x => sr.color = x, originalColor, 0.2f));
                    }
                }
            }
        }

        public void FillHolesAndShowOverlay(BoardTile[][] completeBoard, bool success, int coinsEarned, System.Action onGiveUp, System.Action onNextLevel)
        {
            // First, fill in the holes to show complete image
            StartCoroutine(FillHolesAnimation(completeBoard, () => {
                // After holes are filled, show the overlay
                ShowGameEndOverlay(success, coinsEarned, onGiveUp, onNextLevel);
            }));
        }

        private IEnumerator FillHolesAnimation(BoardTile[][] completeBoard, System.Action onComplete)
        {
            // completeBoard has all tiles with no holes
            // We need to find positions that don't have tile objects currently and create them
            for (int i = 0; i < completeBoard.Length; i++)
            {
                for (int j = 0; j < completeBoard[i].Length; j++)
                {
                    BoardTile tile = completeBoard[i][j];

                    // If there's a tile in the complete board at this position
                    if (tile != null)
                    {
                        string key = TileFactory.GetTileKey(tile.Row, tile.Column);

                        // Check if we don't already have a tile object for this position
                        if (!tileObjects.ContainsKey(key))
                        {

                            int displayCol = j + 1;
                            int displayRow = i + 1;

                            Texture2D tex = level.LevelSprite.texture;
                            Texture2D resizedTex = TileFactory.ResizeTexture(tex, TileFactory.TEXTURE_WIDTH, TileFactory.TEXTURE_HEIGHT);

                            GameObject tileObj = TileFactory.CreateTile(resizedTex, tile.Column + 1, tile.Row + 1, displayCol, displayRow, tilePixelWidth, tilePixelHeight, desiredTileWorldWidth, desiredTileWorldHeight, level.Columns, level.Rows, transform);

                            // Add chain overlay if tile is locked
                            if (tile.IsLocked)
                            {
                                chainSystem.AddChainOverlay(tileObj);
                            }

                            // Start with alpha 0 for fade in effect
                            SpriteRenderer sr = tileObj.GetComponent<SpriteRenderer>();
                            if (sr != null)
                            {
                                Color color = sr.color;
                                color.a = 0f;
                                sr.color = color;

                                // Fade in the tile
                                sr.DOFade(1f, 0.5f).SetEase(Ease.InQuad);
                            }

                            tileObjects[key] = tileObj;
                        }
                    }
                }
            }

            yield return new WaitForSeconds(0.5f);
            onComplete?.Invoke();
        }

        public void ShowGameEndOverlay(bool success, int coinsEarned, System.Action onGiveUp, System.Action onNextLevel)
        {
            if (success)
                gameEndOverlay.ShowSuccess(coinsEarned, onNextLevel);
            else
                gameEndOverlay.ShowFailure(onGiveUp);
        }

        public void ShowEGPOverlay(EGPRound offer, bool canAfford, System.Action onPurchase, System.Action onGiveUp)
        {
            gameEndOverlay.ShowEGP(offer, canAfford, onPurchase, onGiveUp);
        }

        public void HideEGPElements()
        {
            gameEndOverlay.HideEGPElements();
        }

        public void HideGameEndOverlay()
        {
            gameEndOverlay.Hide();
        }

        /// <summary>
        /// Shows the complete puzzle image overlay for 3 seconds
        /// </summary>
        public void ShowCompletePuzzleOverlay(Sprite completeImage, System.Action onComplete = null)
        {
            if (completeImage == null)
            {
                Debug.LogError("Complete image sprite is null!");
                onComplete?.Invoke();
                return;
            }

            GameObject overlayObj = new GameObject("CompletePuzzleOverlay");

            // Add Canvas for UI overlay
            Canvas canvas = overlayObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // Above everything

            // No CanvasScaler: canvas units are screen pixels, so the image below can be
            // placed exactly over the board.

            // Add GraphicRaycaster for interaction blocking
            overlayObj.AddComponent<GraphicRaycaster>();

            // Add semi-transparent background
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(overlayObj.transform, false);
            Image bgImage = bgObj.AddComponent<Image>();
            bgImage.color = new Color(0, 0, 0, 0.7f); // Semi-transparent black
            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;

            // Add complete puzzle image
            GameObject imageObj = new GameObject("CompletePuzzle");
            imageObj.transform.SetParent(overlayObj.transform, false);
            Image puzzleImage = imageObj.AddComponent<Image>();
            puzzleImage.sprite = completeImage;
            puzzleImage.preserveAspect = true;

            RectTransform imageRect = imageObj.GetComponent<RectTransform>();
            // Cover the board exactly: project its world rect to screen pixels.
            Camera cam = Camera.main;
            Vector3 half = new Vector3(boardWorldSize.x / 2f, boardWorldSize.y / 2f, 0f);
            Vector2 screenMin = cam.WorldToScreenPoint(transform.position - half);
            Vector2 screenMax = cam.WorldToScreenPoint(transform.position + half);
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.zero;
            imageRect.pivot = new Vector2(0.5f, 0.5f);
            imageRect.sizeDelta = screenMax - screenMin;
            imageRect.anchoredPosition = (screenMin + screenMax) / 2f;

            // Fade in animation
            CanvasGroup canvasGroup = overlayObj.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;

            canvasGroup.DOFade(1f, 0.3f)
                .OnComplete(() =>
                {
                    DOVirtual.DelayedCall(3f, () =>
                    {
                        canvasGroup.DOFade(0f, 0.3f)
                            .OnComplete(() =>
                            {
                                Destroy(overlayObj);
                                onComplete?.Invoke();
                            });
                    });
                });
        }

        public void ShowSwapMode()
        {
            if (boardShineEffectPrefab == null) return;
            activeShineEffect = Instantiate(boardShineEffectPrefab, transform.position, Quaternion.identity);
            activeShineEffect.SetBoardSize(boardWorldSize.x, boardWorldSize.y);
            activeShineEffect.Play();
        }

        public void HideSwapMode()
        {
            ClearTileSelection();
            if (activeShineEffect != null)
            {
                var effect = activeShineEffect;
                activeShineEffect = null;
                effect.Stop(() => Destroy(effect.gameObject));
            }
        }

        public void ShowTileSelectedForSwap(int row, int col)
        {
            ClearTileSelection();

            string key = TileFactory.GetTileKey(row, col);
            if (!tileObjects.TryGetValue(key, out GameObject tileObj)) return;
            if (tileSelectEffectPrefab == null) return;

            Vector3 liftedWorldPos = LiftTile(tileObj);

            activeSelectEffect = Instantiate(tileSelectEffectPrefab);
            activeSelectEffect.Play(liftedWorldPos, desiredTileWorldWidth * SelectedTileScale, desiredTileWorldHeight * SelectedTileScale);
        }

        public void ClearTileSelection()
        {
            if (activeSelectEffect != null)
            {
                activeSelectEffect.Stop();
                activeSelectEffect = null;
            }
            DropLiftedTile();
        }

        // Selected tile "picked up" (mockup G2): slightly bigger, raised, drawn above its neighbours.
        private const float SelectedTileScale = 1.05f;
        private const float SelectedTileLift = 0.05f; // fraction of tile height
        private const int SelectedTileSortingOrder = 15;
        private GameObject liftedTile;
        private Vector3 liftedTileLocalPos;
        private Vector3 liftedTileLocalScale;
        private int liftedTileSortingOrder;

        /// <summary>Lifts the tile and returns the world position it rises to.</summary>
        private Vector3 LiftTile(GameObject tileObj)
        {
            DropLiftedTile();
            liftedTile = tileObj;
            liftedTileLocalPos = tileObj.transform.localPosition;
            liftedTileLocalScale = tileObj.transform.localScale;

            var sr = tileObj.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                liftedTileSortingOrder = sr.sortingOrder;
                sr.sortingOrder = SelectedTileSortingOrder;
            }

            float liftWorld = desiredTileWorldHeight * SelectedTileLift;
            Vector3 targetLocal = liftedTileLocalPos + new Vector3(0f, liftWorld / transform.lossyScale.y, 0f);
            tileObj.transform.DOKill();
            tileObj.transform.DOLocalMove(targetLocal, 0.12f).SetEase(Ease.OutQuad).SetLink(tileObj);
            tileObj.transform.DOScale(liftedTileLocalScale * SelectedTileScale, 0.12f).SetEase(Ease.OutBack).SetLink(tileObj);
            return tileObj.transform.position + new Vector3(0f, liftWorld, 0f);
        }

        /// <summary>Puts a lifted tile straight back (immediately: a swap may animate it next).</summary>
        private void DropLiftedTile()
        {
            if (liftedTile == null) return;
            liftedTile.transform.DOKill();
            liftedTile.transform.localPosition = liftedTileLocalPos;
            liftedTile.transform.localScale = liftedTileLocalScale;
            var sr = liftedTile.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = liftedTileSortingOrder;
            liftedTile = null;
        }

        public void AnimateTileSwap(BoardTile tile1, BoardTile tile2, System.Action onComplete)
        {
            string key1 = TileFactory.GetTileKey(tile1.Row, tile1.Column);
            string key2 = TileFactory.GetTileKey(tile2.Row, tile2.Column);

            if (!tileObjects.TryGetValue(key1, out GameObject obj1) ||
                !tileObjects.TryGetValue(key2, out GameObject obj2))
            {
                onComplete?.Invoke();
                return;
            }

            Vector3 startPos1 = obj1.transform.localPosition;
            Vector3 startPos2 = obj2.transform.localPosition;

            float arcHeight = Mathf.Max(desiredTileWorldWidth, desiredTileWorldHeight) * 1.4f;
            float duration = 0.45f;
            int done = 0;
            System.Action checkDone = () => { if (++done == 2) onComplete?.Invoke(); };

            // Tile 1 arcs upward
            DOVirtual.Float(0f, 1f, duration, t =>
            {
                if (obj1 == null) return;
                float x = Mathf.Lerp(startPos1.x, startPos2.x, t);
                float y = Mathf.Lerp(startPos1.y, startPos2.y, t) + Mathf.Sin(t * Mathf.PI) * arcHeight;
                obj1.transform.localPosition = new Vector3(x, y, startPos1.z);
            }).SetEase(Ease.InOutSine).OnComplete(() => checkDone());

            // Tile 2 arcs downward
            DOVirtual.Float(0f, 1f, duration, t =>
            {
                if (obj2 == null) return;
                float x = Mathf.Lerp(startPos2.x, startPos1.x, t);
                float y = Mathf.Lerp(startPos2.y, startPos1.y, t) - Mathf.Sin(t * Mathf.PI) * arcHeight;
                obj2.transform.localPosition = new Vector3(x, y, startPos2.z);
            }).SetEase(Ease.InOutSine).OnComplete(() => checkDone());

            // Scale both tiles down slightly at the midpoint for depth feel
            obj1.transform.DOScale(obj1.transform.localScale * 0.85f, duration * 0.5f)
                .SetEase(Ease.OutQuad)
                .OnComplete(() => obj1.transform.DOScale(obj1.transform.localScale / 0.85f, duration * 0.5f).SetEase(Ease.OutBack));

            obj2.transform.DOScale(obj2.transform.localScale * 0.85f, duration * 0.5f)
                .SetEase(Ease.OutQuad)
                .OnComplete(() => obj2.transform.DOScale(obj2.transform.localScale / 0.85f, duration * 0.5f).SetEase(Ease.OutBack));
        }

        /// <summary>
        /// Power-up variant of a tile move: hops the tile into an empty hole with the same
        /// arcing flourish as AnimateTileSwap, instead of the plain slide UpdateTilePositions
        /// uses for ordinary moves.
        /// </summary>
        public void AnimateTileMoveToHole(BoardTile tile, int targetRow, int targetCol, System.Action onComplete)
        {
            string key = TileFactory.GetTileKey(tile.Row, tile.Column);
            if (!tileObjects.TryGetValue(key, out GameObject obj))
            {
                onComplete?.Invoke();
                return;
            }

            Vector3 startPos = obj.transform.localPosition;
            Vector3 targetPos = TileFactory.GetTileLocalPosition(
                targetCol + 1, targetRow + 1, level.Columns, level.Rows,
                desiredTileWorldWidth, desiredTileWorldHeight, transform.lossyScale);
            targetPos.z = startPos.z;

            float arcHeight = Mathf.Max(desiredTileWorldWidth, desiredTileWorldHeight) * 1.4f;
            float duration = 0.4f;

            DOVirtual.Float(0f, 1f, duration, t =>
            {
                if (obj == null) return;
                float x = Mathf.Lerp(startPos.x, targetPos.x, t);
                float y = Mathf.Lerp(startPos.y, targetPos.y, t) + Mathf.Sin(t * Mathf.PI) * arcHeight;
                obj.transform.localPosition = new Vector3(x, y, startPos.z);
            }).SetEase(Ease.InOutSine).OnComplete(() => onComplete?.Invoke());

            obj.transform.DOScale(obj.transform.localScale * 0.85f, duration * 0.5f)
                .SetEase(Ease.OutQuad)
                .OnComplete(() => obj.transform.DOScale(obj.transform.localScale / 0.85f, duration * 0.5f).SetEase(Ease.OutBack));
        }

        public void AnimateIceBreak(List<(int row, int col)> icedPositions, System.Action onComplete)
            => iceSystem.AnimateIceBreak(icedPositions, onComplete);

        public void UpdateChainProgress(int correctlyPlacedCount)
            => chainSystem.UpdateChainProgress(correctlyPlacedCount);

        public void AnimateUnlock(int row, int col)
            => chainSystem.AnimateUnlock(row, col);
    }
}
