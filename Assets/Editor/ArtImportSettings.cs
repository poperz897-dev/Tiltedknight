using System.IO;
using UnityEditor;
using UnityEngine;

namespace TiltedKnight.EditorTools
{
    /// <summary>Everything under Assets/Art is imported as a Sprite the first time Unity sees it (pixel-art friendly: no mipmaps, no compression blur).
    /// Only runs for freshly imported files, so settings you change by hand are never overwritten.</summary>
    public class ArtImportSettings : AssetPostprocessor
    {
        [System.Serializable] sealed class BladePivot
        {
            public string file;
            public float w, h, ax, ay;
        }

        [System.Serializable] sealed class BladePivotList
        {
            public BladePivot[] items;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            if (assetImporter.importSettingsMissing)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 64;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 4096;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
            }

            if (assetPath.StartsWith("Assets/Art/Extracted/Blades/blade_"))
                ApplyBladePivot(ti);
        }

        void ApplyBladePivot(TextureImporter ti)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string metadataPath = Path.Combine(projectRoot, "Assets/Art/Extracted/Blades/blades_meta.json");
            if (!File.Exists(metadataPath)) return;
            var wrapped = "{\"items\":" + File.ReadAllText(metadataPath) + "}";
            var list = JsonUtility.FromJson<BladePivotList>(wrapped);
            if (list == null || list.items == null) return;
            string file = Path.GetFileName(assetPath);
            foreach (var item in list.items)
            {
                if (item == null || item.file != file || item.w <= 0 || item.h <= 0) continue;
                // TextureImporterSettings owns spriteAlignment in Unity 2022.3.
                // Unity custom pivots are measured from the bottom-left.
                var settings = new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                ti.SetTextureSettings(settings);
                ti.spritePivot = new Vector2(item.ax / item.w, 1f - item.ay / item.h);
                return;
            }
        }
    }
}
