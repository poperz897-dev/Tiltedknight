using System.Collections.Generic;
using System.IO;
using TiltedKnight.MapPreview;
using UnityEditor;
using UnityEngine;

namespace TiltedKnight.EditorTools
{
    /// <summary>Import settings for Assets/MapBake: ground = smooth, mip-mapped, clamped; props = sprites whose pivot is the point that touches the ground.</summary>
    public class MapBakeImport : AssetPostprocessor
    {
        // Bump this when import settings change so Unity reimports existing baked textures.
        public override uint GetVersion() { return 4; }

        static Dictionary<string, float> ay;

        static float AyOf(string id)
        {
            if (ay == null)
            {
                ay = new Dictionary<string, float>();
                string p = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets/MapBake/WorldProps.json");
                if (File.Exists(p))
                {
                    var d = JsonUtility.FromJson<MapData>(File.ReadAllText(p));
                    if (d != null && d.types != null) foreach (var t in d.types) ay[t.id] = t.ay;
                }
            }
            float v;
            return ay.TryGetValue(id, out v) ? v : 0.82f;
        }

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith("Assets/MapBake/Ground/"))
            {
                var ti = (TextureImporter)assetImporter;
                ti.textureType = TextureImporterType.Default;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 8;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 8192;
                // Preserve the painted colour variation in the source PNGs. The old
                // compressed 2048px import visibly smeared fine ground detail.
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.isReadable = false;
            }
            else if (assetPath.StartsWith("Assets/MapBake/Props/"))
            {
                var ti = (TextureImporter)assetImporter;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 100f;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 8192;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                // The runtime prop picker samples the original sprite alpha, like browser propAt().
                ti.isReadable = true;
                var s = new TextureImporterSettings();
                ti.ReadTextureSettings(s);
                s.spriteAlignment = (int)SpriteAlignment.Custom;
                s.spritePivot = new Vector2(0.5f, 1f - AyOf(Path.GetFileNameWithoutExtension(assetPath)));
                // Preserve the complete source canvas. Tight sprite meshes can discard
                // low-alpha antialiased pixels and complex shrub/tree contours,
                // visibly shaving off foliage and the bottom contact pixels.
                // Transparent pixels remain invisible with the normal sprite material.
                s.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(s);
            }
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var a in imported)
                if (a == "Assets/MapBake/WorldProps.json") { ay = null; break; }   // pivots are re-read next import
        }
    }
}
