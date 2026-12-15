using UnityEditor;

namespace PuzzleParty.EditorTools.UIKit
{
    /// <summary>
    /// Import settings for the photos: map art (full-screen backgrounds) and level pictures
    /// (the board, the postcard and the collection's thumbnails).
    /// - Mipmaps: the same picture is drawn from full screen down to ~1/4 size (thumbnails);
    ///   shrinking a texture that far without mipmaps aliases into a grainy speckle.
    /// - High-quality compression: the art is soft, blurred photography with smooth skies, which
    ///   Normal compression (DXT1 in the editor, ASTC 6x6 on devices) breaks into blocks and bands.
    /// </summary>
    public class ArtImportSettings : AssetPostprocessor
    {
        private const string MapFolder = "Assets/Resources/Images/Maps/";
        private const string LevelFolder = "Assets/Resources/Levels/";

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(MapFolder) && !assetPath.StartsWith(LevelFolder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter; // keeps thumbnails crisp
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.crunchedCompression = false;
        }
    }
}
