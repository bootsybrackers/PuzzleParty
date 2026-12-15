# UI redesign plan

Replace the current UI with the screens in `design/screens/` (HTML mockups, 390×844).
Treat the mockups as reference for colours, sizes, spacing, radii and shadows; reimplement in uGUI.

## Screens and flow

Departures (G1) → Streak intro (G2a) → In game (G2) → Postcard collected (G3) → Departures with
"postcard added" badge (G4). Postcards collection (G5) opens from the Postcards button.

## Decisions (2026-12-15)

| Topic | Decision | Effect on the designs |
|---|---|---|
| Map unlock | Stays at all 12 levels of the map (`maps.json`) | Departures footer and G5 progress bar count to 12, not 8 ("DEPARTS AFTER 12 LANDINGS", 12 dots, "x / 12"). On the last map there is no "next map": show a final-map variant instead. |
| Booster inventory | None for now | No count badges. Boosters stay streak-unlocked, one use per level. Booster buttons keep fixed slots and show locked / available / used states. |
| Stars | Ignored | Drop the star row on G3 and star marks on G5 cards. |
| Balance | Keep current | Streak bonus stays +20 moves (G2a / G3 show "+20", not "+5"). Coins stay 1 per move left. |
| Event buttons | Removed for now | Keep an empty, reserved container in the Departures layout for them later. |
| Pause button | Removed for now | In-game top bar keeps an empty left slot so the title stays centred. |

Consequence: no new progression fields need syncing, so **no server changes** are needed.
Collected postcards come from `lastBeatenLevel`.

## Technical approach

- **Canvas:** every scene uses one setup: Screen Space Overlay, CanvasScaler "Scale With Screen Size",
  reference 390×844, so mockup pixel values carry over 1:1. A SafeArea wrapper handles notches.
- **UI kit:** shared parts: navy `#17325C` borders, glossy buttons (yellow, green, red, purple, blue),
  pills, white cards, badges, split-flap letter tile. Bake them as 9-slice sprites by rendering the
  mockup HTML in a headless browser at 3×, with a script that can regenerate them. Icons (inline SVGs)
  go through the same pipeline into PNGs.
- **Fonts:** Luckiest Guy, Fredoka (500/600/700), Space Mono Bold, Caveat Bold (Google Fonts, OFL),
  as TextMesh Pro font assets. Stroked text uses TMP outline + underlay material presets, one per
  stroke width. CSS `paint-order: stroke fill` puts the whole stroke outside the letters, so tune the
  TMP outline width to match.
- **Board:** tiles are world-space sprites. Fit the board's world rect to the G2 white frame's UI rect.
  New selected-tile look: yellow border, lifted, glow.
- **Prefab authoring:** build screen prefabs from editor scripts (repeatable, diff-able) rather than
  hand-editing scene YAML. Verify the results in the Editor, or with Unity MCP when it is connected.

## Phases

Each phase leaves the game playable: old screens are swapped out one at a time.

0. **Foundation:** canvas and safe area, fonts and text presets, colour constants, sprite bake
   pipeline, kit prefabs, a test scene showing every component. **Done**: see `design/kit/README.md`.
   Later phases add their screen-specific sprites to `design/kit/kit.mjs` and build their screens
   with `KitFactory`.
1. **Data:** per-level postcard content: add `fact` and `country` (stamp code, e.g. "VE") to each
   level JSON, `LevelConf` and `Level`, and draft facts for all 36 levels. Add a short display name
   per map ("South America"). Add a postcard service (collection per map, derived from progression).
   Replace the `JustCompletedLevel` / `JustCompletedMap` PlayerPrefs flags with a proper pending
   result record (drives the G4 badge and the map-complete flow). **Done**: `PostcardService`,
   `LevelResultService` (recorded on solve, taken by the main menu), level editor fields.
   Map display names: Europe / United States / South America.
2. **In game (G2):** top bar (empty left slot, city title + level pill, moves card), board frame,
   booster bar with Peek and Free move (locked / available / used), selected-tile style.
   **Done**: built into GameScene by `GameHudBuilder` (PuzzleParty > UI Kit > Build Game HUD).
   The board now measures itself from the frame instead of a fixed 4x6 world size.
3. **Streak intro (G2a):** replaces the level-banner sequence in `BoardView.ShowCompletePuzzle`.
   Reuse the fly-to-target animation; "+20" lands on the moves card.
   **Done**: `StreakIntroView`, built by `GameHudBuilder`; the old `BannerCanvas` is deleted.
   Shown before every level, streak 0 included (all rewards locked, with how to earn them).
   No "+1 FREE" booster badges (no booster inventory).
4. **Postcard collected (G3):** replaces the success panel of `GameEndOverlayController`: postcard
   with the solved image, fact and stamp, streak progress, coins and moves-left chips, Continue
   button. No stars. Restyle the fail and EGP (coin offer) panels with the kit.
   **Done**: `GameEndOverlayController` rewritten, built by `GameEndOverlayBuilder` (run by Build
   Game HUD). The coins chip shows coins earned, i.e. moves left at 1 coin each.
5. **Departures (G1/G4):** replaces the atlas (`MainMenuView`, `LevelMarkerView`): split-flap board
   with flip animation, 12-landing progress, reserved event space, Postcards and Play buttons,
   "postcard added" badge on return. Restyle the map-complete and out-of-content overlays.
   **Done**: `DeparturesView` + `SplitFlapText`, built by `MainMenuBuilder` (PuzzleParty > UI Kit >
   Build Main Menu); `MainMenuController` rewritten. The event row is an empty reserved rect.
   New-postcard count kept by `PostcardService` (cleared when the collection opens, phase 6).
   The Postcards button does nothing until phase 6. `MainMenuView`/`LevelMarkerView` are now
   unused (phase 8 removes them).
6. **Postcards collection (G5):** map tabs, 12-card grid, "next stop" and locked cards,
   next-map progress bar (or final-map variant), detail view reusing the G3 postcard card.
   **Done**: `PostcardsView`, a panel over the main menu built by `MainMenuBuilder`; the big
   postcard is now `PostcardCardView`, shared with the win screen. Opening it clears the
   new-postcards count. No stars.
7. **Other screens:** splash, loading, debug overlay, transitions in the new style.
   **Done**: `BootScreensBuilder` rebuilds the splash (studio logo on cream) and loading
   (map art, tilted stamp logo, kit progress bar with a plane, travel status lines) scenes.
   Scene fades are navy instead of black; the debug panel uses the kit colours.
8. **Cleanup:** delete the atlas code and art, unused sprites and the old Layer Lab assets.
   Update CLAUDE.md.
   **Done**: removed `MainMenuView`/`LevelMarkerView`, `StartScene`, the Layer Lab pack (both
   `Resources/Images/UI` and the parked `Editor/UnusedAssetPacks`), and every asset not reachable
   from the build scenes, the kit or a `Resources.Load` path. CLAUDE.md documents the builders.
