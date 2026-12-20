using UnityEditor;
using UnityEngine;

namespace TiltedKnight.EditorTools
{
    /// <summary>Everything under Assets/Art is imported as a Sprite the first time Unity sees it (pixel-art friendly: no mipmaps, no compression blur).
    /// Only runs for freshly imported files, so settings you change by hand are never overwritten.</summary>
    public class ArtImportSettings : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/")) return;
            if (!assetImporter.importSettingsMissing) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 64;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
