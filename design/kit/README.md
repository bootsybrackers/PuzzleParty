# UI kit

Shared building blocks for the redesigned UI (see `design/PLAN.md`), generated from the mockups
in `design/screens/`.

## Pipeline

1. **Sprites:** `kit.mjs` describes each kit sprite (buttons, pills, cards, icons...) using the
   mockup CSS. `node design/kit/bake.mjs [name-filter]` renders them with headless Chrome at 3x
   into `Client/Assets/UI/Sprites/Kit/` and writes `kit-manifest.json` (9-slice borders and
   shadow margins). Needs Node 18+ and Google Chrome (`CHROME=/path` to override).
2. **Import:** `UIKitSpriteImporter` imports everything under `Assets/UI/Sprites/` at 300 pixels
   per unit (3x art, so 1 design px = 1 canvas unit) and applies the manifest's 9-slice borders.
3. **Build:** in Unity, **PuzzleParty > UI Kit > Build All**. It creates the TMP font assets and
   their Stroke / StrokeShadow presets (`Assets/UI/Fonts/SDF/`), regenerates the kit prefabs
   (`Assets/UI/Prefabs/Kit/`), and the showcase scene `Assets/Scenes/UIKitTest.unity`.
   Batch mode (with Unity closed):

   ```bash
   Unity -batchmode -projectPath Client \
     -executeMethod PuzzleParty.EditorTools.UIKit.UIKitBuilder.BuildAllBatch \
     -previewOut /abs/path/preview.png -logFile - -quit
   ```

   `-previewOut` also renders the test scene to a 1170x2532 PNG.

## Conventions

- **Canvas:** the `KitCanvas` prefab: Screen Space Overlay, CanvasScaler 390x844 (the mockup
  artboard) with "Expand", so mockup px values carry over 1:1. Full-bleed art goes under
  `Background`, everything else under `SafeArea`.
- **Kit images** extend past their parent by the sprite's shadow margins
  (`KitFactory.KitImage`), so a parent's rect is the element's box as drawn in the mockup.
- **Fonts:** Luckiest Guy (titles, buttons), Fredoka Bold / SemiBold (body), Space Mono Bold
  (departures board), Caveat Bold (postcard handwriting). The licenses are in
  `Client/Assets/UI/Fonts/Licenses/`.
- **Text stroke:** the mockups' `-webkit-text-stroke` with `paint-order: stroke fill` is a navy
  outline about 0.1em wide outside the letters. That is the `Stroke` preset; `StrokeShadow` adds
  the titles' solid navy drop.
- **Prefabs are generated:** change `KitFactory` / `UIKitBuilder`, not the prefab files.
  Screen builders in later phases reuse `KitFactory`.
- **Colours:** `PuzzleParty.UI.Kit.UIColors`.
