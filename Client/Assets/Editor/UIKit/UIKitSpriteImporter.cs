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

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(UISpriteFolder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.mipmapEnabled = false;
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
