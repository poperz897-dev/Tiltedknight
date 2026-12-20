using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEngine;

namespace TiltedKnight.EditorTools
{
    /// <summary>
    /// The map images (Assets/MapBake/Ground and Assets/MapBake/Props, ~82 MB) live in the repo inside TiltedKnight_Unity_Map.zip (Git LFS).
    /// This unpacks just those PNGs into Assets/MapBake the first time the project opens (and on demand from the Tilted Knight menu),
    /// so the map scene is built from the real baked images. Needs the zip to be a real file, not the small LFS pointer: run  git lfs pull.
    /// </summary>
    public static class MapBakeExtractor
    {
        const string ZipName = "TiltedKnight_Unity_Map.zip";
        const string Prefix = "Assets/MapBake/";
        static string ProjectRoot { get { return Path.GetDirectoryName(Application.dataPath); } }

        public static bool ImagesPresent()
        {
            string g = Path.Combine(ProjectRoot, "Assets/MapBake/Ground"), p = Path.Combine(ProjectRoot, "Assets/MapBake/Props");
            return Directory.Exists(g) && Directory.GetFiles(g, "*.png").Length >= 34 && Directory.Exists(p) && Directory.GetFiles(p, "*.png").Length >= 73;
        }

        /// <summary>Returns null when the images are in place, otherwise a message saying exactly what is wrong.</summary>
        public static string EnsureExtracted()
        {
            if (ImagesPresent()) return null;
            string zip = Path.Combine(ProjectRoot, ZipName);
            if (!File.Exists(zip)) return ZipName + " is not in the project root (" + ProjectRoot + "). Get it from the repo, or unzip it into the project root.";
            if (new FileInfo(zip).Length < 1000000) return ZipName + " is only the small Git LFS pointer file. Run  git lfs pull  in the project folder, then use Tilted Knight > Extract map images.";
            int n = 0;
            using (var a = ZipFile.OpenRead(zip))
            {
                foreach (var e in a.Entries)
                {
                    if (!e.FullName.StartsWith(Prefix) || !e.FullName.EndsWith(".png")) continue;
                    string dest = Path.Combine(ProjectRoot, e.FullName);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    e.ExtractToFile(dest, true);
                    n++;
                }
            }
            Debug.Log("[TiltedKnight] Extracted " + n + " map images from " + ZipName);
            AssetDatabase.Refresh();
            return ImagesPresent() ? null : "Extracted " + n + " images but the expected 34 ground + 73 prop images are not all there.";
        }

        [MenuItem("Tilted Knight/Extract map images from zip")]
        static void Menu()
        {
            string err = EnsureExtracted();
            if (err != null) EditorUtility.DisplayDialog("Tilted Knight map", err, "OK");
            else EditorUtility.DisplayDialog("Tilted Knight map", "Map images are in Assets/MapBake.", "OK");
        }
    }
}
