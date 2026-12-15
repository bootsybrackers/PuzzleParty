using System.IO;
using UnityEditor;
using UnityEngine;

namespace PuzzleParty.EditorTools.UIKit
{
    /// <summary>
    /// Import settings for everything under Assets/UI/Sprites: UI sprites baked at 3x, imported
    /// at 300 pixels per unit so one design px is one canvas unit (CanvasScaler reference
    /// resolution 390x844, 100 reference pixels per unit). Kit sprites also get their 9-slice
    /// borders from kit-manifest.json, and reimport when the manifest changes.
    /// </summary>
    public class UIKitSpriteImporter : AssetPostprocessor
    {
        private const string UISpriteFolder = "Assets/UI/Sprites/";
        public const float PixelsPerUnit = 300f;

        // Bump to reimport every UI sprite after changing the settings below.
        public override uint GetVersion() => 2;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(UISpriteFolder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            // Baked at 3x: anywhere the screen has fewer pixels than that (lower-density phones,
            // the editor's Game view) the sprites are drawn smaller, and without mipmaps their
            // edges and fine detail alias into grain.
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            // 9-slicing needs a full-rect mesh.
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            if (!assetPath.StartsWith(KitManifest.SpriteFolder + "/")) return;

            context.DependsOnSourceAsset(KitManifest.Path);
            KitSpriteInfo info = KitManifest.Load()?.Find(Path.GetFileNameWithoutExtension(assetPath));
            importer.spriteBorder = info != null && info.IsSliced
                ? new Vector4(info.border.l, info.border.b, info.border.r, info.border.t)  // Unity order: L, B, R, T
                : Vector4.zero;
        }
    }
}
