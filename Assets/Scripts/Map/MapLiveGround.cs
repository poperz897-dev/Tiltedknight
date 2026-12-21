using System.Collections;
using TiltedKnight.World;
using UnityEngine;

namespace TiltedKnight.MapPreview
{
    /// <summary>
    /// Connects the baked map to the C# ground code (Stage 1 biomes + Stage 2 forest ground).
    ///  - HUD: the biome at the middle of the screen, from BiomeWorld (Stage 1).
    ///  - L: paints a window of ground around the camera focus LIVE from WorldGround.Color (Stage 1 + 2), on top of the baked ground,
    ///    so the two can be compared directly. Press L again to hide it, press it again later to repaint around the new focus.
    /// The live layer is colour only (the game's soil, blend and shading maths), without the baked speckles, blades and shrubs,
    /// so it is a check of the colour maths, not a replacement for the baked ground.
    /// </summary>
    [RequireComponent(typeof(MapCameraRig))]
    public class MapLiveGround : MonoBehaviour
    {
        public TextAsset plateBake, refBake;     // Assets/Data/ForestClearingBake.json, Assets/Data/ForestRefBake.json (assigned by the scene builder)
        public int windowTiles = 64;             // size of the live window in tiles
        public int pixelsPerTile = 8;

        MapCameraRig rig;
        GameObject layer;
        Texture2D tex;
        Coroutine job;
        bool inited, failed;
        string status = "";
        string biome = "";

        void Awake() { rig = GetComponent<MapCameraRig>(); }

        bool EnsureInit()
        {
            if (inited) return true;
            if (failed) return false;
            if (plateBake == null || refBake == null) { failed = true; status = "live ground: bake files not assigned"; return false; }
            try
            {
                if (!ForestGround.IsReady)
                    ForestGround.Init(JsonUtility.FromJson<PlateBake>(plateBake.text), JsonUtility.FromJson<RefBake>(refBake.text));
                inited = true;
            }
            catch (System.Exception e) { failed = true; status = "live ground failed: " + e.Message; Debug.LogError("[TiltedKnight] " + e); }
            return inited;
        }

        void Update()
        {
            if (rig == null) return;
            biome = BiomeWorld.Names[BiomeWorld.BiomeAt(rig.focus.x, rig.focus.y - rig.lookZ)];
            if (!Input.GetKeyDown(KeyCode.L)) return;
            if (layer != null && layer.activeSelf && job == null) { layer.SetActive(false); status = "live ground hidden"; return; }
            if (job != null) return;
            if (!EnsureInit()) return;
            job = StartCoroutine(Paint(rig.focus.x, rig.focus.y - rig.lookZ));
        }

        IEnumerator Paint(float cx, float cz)
        {
            int n = windowTiles * pixelsPerTile;
            float x0 = Mathf.Round(cx - windowTiles * 0.5f), z0 = Mathf.Round(cz - windowTiles * 0.5f);
            if (tex == null || tex.width != n) { tex = new Texture2D(n, n, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Bilinear; }
            var px = new Color32[n * n];
            float t0 = Time.realtimeSinceStartup, slice = Time.realtimeSinceStartup;
            for (int j = 0; j < n; j++)
            {
                double wz = z0 + (j + 0.5) / pixelsPerTile;
                for (int i = 0; i < n; i++)
                {
                    double wx = x0 + (i + 0.5) / pixelsPerTile;
                    double[] c = WorldGround.Color(wx, wz);
                    px[j * n + i] = new Color32(B(c[0]), B(c[1]), B(c[2]), 255);
                }
                if (Time.realtimeSinceStartup - slice > 0.008f)
                {
                    status = "live ground: painting " + (100 * j / n) + "%";
                    yield return null;
                    slice = Time.realtimeSinceStartup;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            if (layer == null) layer = MakeLayer();
            layer.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = tex;
            layer.transform.position = new Vector3(x0, 0.08f, z0);
            layer.transform.localScale = new Vector3(windowTiles, 1f, windowTiles);
            layer.SetActive(true);
            status = "live ground shown (" + windowTiles + "x" + windowTiles + " tiles, " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s). L = hide";
            job = null;
        }

        static byte B(double v) { return (byte)Mathf.Clamp(Mathf.RoundToInt((float)v), 0, 255); }

        GameObject MakeLayer()
        {
            var go = new GameObject("LiveGround (Stage 1+2)");
            var mesh = new Mesh { name = "LiveGroundQuad" };
            mesh.vertices = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };   // texture row j = world z0 + j
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var sh = Shader.Find("Unlit/Texture");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(sh);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        void OnGUI()
        {
            GUI.Label(new Rect(14, 104, 520, 20), "Biome here: " + biome + "     L = live ground (Stage 1+2 C#) on/off");
            if (status.Length > 0) GUI.Label(new Rect(14, 124, 520, 20), status);
        }
    }
}
