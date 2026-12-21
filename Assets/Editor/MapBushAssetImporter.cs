using System.IO;
using UnityEditor;
using UnityEngine;

namespace TiltedKnight.EditorTools
{
    /// <summary>
    /// Imports the exact hand-cut shrub sprites used by WebPreview's ground_v9
    /// layer. The source PNGs remain the originals under WebPreview; this copies
    /// them into Assets so Unity builds include them in player builds as well.
    /// </summary>
    [InitializeOnLoad]
    public static class MapBushAssetImporter
    {
        const string SourceRelative = "WebPreview/assets/ground_v9";
        const string Destination = "Assets/MapBake/GroundV9";
        static readonly string[] GroupA =
        {
            "r1c3", "r3c1", "r3c3", "r1c4", "r2c4", "r3c4", "r4c4", "r4c2"
        };
        static readonly string[] GroupB =
        {
            "r1c1", "r1c2", "r2c1", "r2c2", "r2c3", "r3c2", "r4c1", "r4c3"
        };

        static MapBushAssetImporter()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += EnsureImported;
        }

        public static bool EnsureImported()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string sourceRoot = Path.Combine(projectRoot, SourceRelative);
            string destinationRoot = Path.Combine(projectRoot, Destination);
            if (!Directory.Exists(sourceRoot))
            {
                Debug.LogWarning("[TiltedKnight] Original WebPreview shrub source folder is missing: " + sourceRoot);
                return false;
            }

            Directory.CreateDirectory(destinationRoot);
            bool complete = true;
            CopyGroup(sourceRoot, destinationRoot, "a", GroupA, ref complete);
            CopyGroup(sourceRoot, destinationRoot, "b", GroupB, ref complete);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string group in new[] { "a", "b" })
            {
                string[] ids = group == "a" ? GroupA : GroupB;
                foreach (string id in ids)
                {
                    string assetPath = Destination + "/shrub_" + group + "_" + id + ".png";
                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer == null) { complete = false; continue; }

                    bool changed = false;
                    if (importer.textureType != TextureImporterType.Sprite)
                    { importer.textureType = TextureImporterType.Sprite; changed = true; }
                    if (importer.spriteImportMode != SpriteImportMode.Single)
                    { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                    if (importer.spritePixelsPerUnit != 100f)
                    { importer.spritePixelsPerUnit = 100f; changed = true; }
                    if (importer.spriteAlignment != (int)SpriteAlignment.Custom)
                    { importer.spriteAlignment = (int)SpriteAlignment.Custom; changed = true; }
                    if (importer.spritePivot != new Vector2(.5f, .2f))
                    { importer.spritePivot = new Vector2(.5f, .2f); changed = true; }
                    if (importer.spriteMeshType != SpriteMeshType.FullRect)
                    { importer.spriteMeshType = SpriteMeshType.FullRect; changed = true; }
                    if (importer.alphaIsTransparency != true)
                    { importer.alphaIsTransparency = true; changed = true; }
                    if (importer.mipmapEnabled)
                    { importer.mipmapEnabled = false; changed = true; }
                    if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                    { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                    if (importer.filterMode != FilterMode.Bilinear)
                    { importer.filterMode = FilterMode.Bilinear; changed = true; }
                    if (changed) importer.SaveAndReimport();
                }
            }
            return complete;
        }

        static void CopyGroup(string sourceRoot, string destinationRoot, string group, string[] ids, ref bool complete)
        {
            foreach (string id in ids)
            {
                string file = "shrub_" + group + "_" + id + ".png";
                string source = Path.Combine(sourceRoot, file);
                string destination = Path.Combine(destinationRoot, file);
                if (!File.Exists(source)) { complete = false; Debug.LogWarning("[TiltedKnight] Missing original shrub sprite: " + source); continue; }
                bool copy = !File.Exists(destination);
                if (!copy)
                {
                    var srcInfo = new FileInfo(source);
                    var dstInfo = new FileInfo(destination);
                    copy = srcInfo.Length != dstInfo.Length || srcInfo.LastWriteTimeUtc > dstInfo.LastWriteTimeUtc;
                }
                if (copy) File.Copy(source, destination, true);
            }
        }
    }
}