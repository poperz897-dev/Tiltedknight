using System;
using System.Collections.Generic;
using System.IO;
using TiltedKnight.World;
using UnityEngine;

namespace TiltedKnight.MapPreview
{
    /// <summary>
    /// Runtime port of WebPreview's V13 dBlades layer. Uses the original extracted sprites,
    /// deterministic per-chunk placement, forest soil/path masks and ground-colour tinting.
    /// </summary>
    [RequireComponent(typeof(MapCameraRig))]
    public sealed class GrassBladeRenderer : MonoBehaviour
    {
        const int ChunkTiles = 8;
        const float PixelsPerTile = 64f;
        const float MarkCell = .54f, ClumpCell = 1.5f;
        const float MarkScale = .8f, ClumpScale = .62f;
        const int MapOrigin = -320, MapSize = 640;

        public TextAsset plateBake, refBake;
        public Sprite[] lightMarks, darkMarks, clumps;
        public TextAsset bladeMeta;
        readonly Dictionary<string, float[]> bladeRatios = new Dictionary<string, float[]>();

        [Serializable] sealed class BladeMeta
        {
            public string file;
            public float[] g;
        }

        [Serializable] sealed class BladeMetaFile
        {
            public BladeMeta[] items;
        }

        struct MushroomZone
        {
            public float x0, x1, z0, z1;
            public MushroomZone(float x0, float x1, float z0, float z1)
            { this.x0 = x0; this.x1 = x1; this.z0 = z0; this.z1 = z1; }
        }

        static readonly MushroomZone[] MushroomZones =
        {
            // Exact SHOWLIST positions, source image dimensions and scales from WebPreview/index.html.
            new MushroomZone(-4.37765f, -1.12235f, -25.99f, -23.1069f),
            new MushroomZone(17.22495f, 19.91505f, -15.32f, -12.512f)
        };

        readonly Dictionary<Vector2Int, List<GameObject>> live = new Dictionary<Vector2Int, List<GameObject>>();
        MapCameraRig rig;
        Transform bladeRoot;
        bool initialized;
        Vector2Int centerChunk;

        void Start()
        {
            rig = GetComponent<MapCameraRig>();
            try
            {
                if (plateBake == null || refBake == null) throw new InvalidOperationException("Forest bake TextAssets are not assigned.");
                if (!ForestGround.IsReady)
                    ForestGround.Init(JsonUtility.FromJson<PlateBake>(plateBake.text), JsonUtility.FromJson<RefBake>(refBake.text));
                LoadBladeMetadata();
                var root = new GameObject("Grass blades");
                bladeRoot = root.transform;
                bladeRoot.position = Vector3.zero;
                bladeRoot.rotation = Quaternion.identity;
                bladeRoot.localScale = Vector3.one;
                initialized = true;
                Refresh(true);
            }
            catch (Exception e) { Debug.LogError("[TiltedKnight] Grass blade initialization failed: " + e); enabled = false; }
        }

        void LoadBladeMetadata()
        {
            if (bladeMeta == null) throw new InvalidOperationException("The original blades_meta.json asset is not assigned.");
            var wrapped = "{\"items\":" + bladeMeta.text + "}";
            var data = JsonUtility.FromJson<BladeMetaFile>(wrapped);
            if (data == null || data.items == null || data.items.Length != 29)
                throw new InvalidOperationException("blades_meta.json must contain the 29 original blade sprite records.");
            bladeRatios.Clear();
            foreach (var item in data.items)
            {
                if (item == null || string.IsNullOrEmpty(item.file) || item.g == null || item.g.Length < 3) continue;
                bladeRatios[Path.GetFileNameWithoutExtension(item.file)] = item.g;
            }
            if (bladeRatios.Count != 29)
                throw new InvalidOperationException("Could not read all 29 blade colour-ratio records.");
        }

        static bool MushroomAllowed(float wx, float wz)
        {
            for (int i = 0; i < MushroomZones.Length; i++)
            {
                var m = MushroomZones[i];
                if (wx > m.x0 && wx < m.x1 && wz > m.z0 && wz < m.z1) return false;
            }
            return true;
        }

        float[] BladeRatio(Sprite sprite)
        {
            float[] ratio;
            if (sprite != null && bladeRatios.TryGetValue(sprite.name, out ratio)) return ratio;
            return new[] { 1f, 1f, 1f };
        }

        void Update()
        {
            if (!initialized || rig == null) return;
            Vector2Int next = ChunkAt(rig.focus.x, rig.focus.y - rig.lookZ);
            if (next != centerChunk) Refresh(false);
        }

        public void RefreshGroundHeight()
        {
            if (!initialized) return;
            foreach (var chunk in live.Values)
                foreach (var go in chunk)
                {
                    if (go == null) continue;
                    Vector3 p = go.transform.position;
                    p.y = -(float)ForestGround.DipAt(p.x, p.z) + .035f;
                    go.transform.position = p;
                }
        }

        static Vector2Int ChunkAt(float x, float z)
        {
            return new Vector2Int(Mathf.FloorToInt((x - MapOrigin) / ChunkTiles), Mathf.FloorToInt((z - MapOrigin) / ChunkTiles));
        }

        void Refresh(bool first)
        {
            centerChunk = ChunkAt(rig.focus.x, rig.focus.y - rig.lookZ);
            var wanted = new HashSet<Vector2Int>();
            for (int dz = -2; dz <= 2; dz++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    var key = new Vector2Int(centerChunk.x + dx, centerChunk.y + dz);
                    if (key.x < 0 || key.y < 0 || key.x >= MapSize / ChunkTiles || key.y >= MapSize / ChunkTiles) continue;
                    wanted.Add(key);
                    if (!live.ContainsKey(key)) live.Add(key, BuildChunk(key));
                }
            var remove = new List<Vector2Int>();
            foreach (var pair in live) if (!wanted.Contains(pair.Key)) remove.Add(pair.Key);
            foreach (var key in remove)
            {
                foreach (var go in live[key]) if (go != null) Destroy(go);
                live.Remove(key);
            }
        }

        /// <summary>Rebuild streamed blade chunks after the browser's PG seed or ground masks change.</summary>
        public void Regenerate()
        {
            if (!initialized) return;
            foreach (var chunk in live.Values)
                foreach (var go in chunk)
                    if (go != null) Destroy(go);
            live.Clear();
            centerChunk = new Vector2Int(int.MinValue, int.MinValue);
            Refresh(true);
        }

        static uint MixSeed(int x, int z, int layer)
        {
            unchecked
            {
                int spatial = (x + 17) * 73856093 ^ (z + 31) * 19349663 ^ (layer + 5) * 83492791;
                uint seed = (uint)(BiomeWorld.Seed + 3) * 2654435761u;
                return (uint)spatial ^ seed;
            }
        }

        sealed class RandomStream
        {
            uint state;
            public RandomStream(uint seed) { state = seed; }
            public float Next()
            {
                unchecked
                {
                    state += 0x6D2B79F5u;
                    uint t = state;
                    t = (t ^ (t >> 15)) * (1u | t);
                    t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                    return (t ^ (t >> 14)) / 4294967296f;
                }
            }
        }

        List<GameObject> BuildChunk(Vector2Int chunk)
        {
            var output = new List<GameObject>();
            // The browser uses one deterministic stream for the complete dBlades layer:
            // mark cells consume their draws first, then clump cells continue that same stream.
            var random = new RandomStream(MixSeed(chunk.x, chunk.y, 4));
            BuildGrid(chunk, false, output, random);
            BuildGrid(chunk, true, output, random);
            return output;
        }

        void BuildGrid(Vector2Int chunk, bool isClump, List<GameObject> output, RandomStream random)
        {
            float cell = isClump ? ClumpCell : MarkCell;
            int count = Mathf.RoundToInt(ChunkTiles / cell);
            float step = (float)ChunkTiles / count;
            for (int j = 0; j < count; j++)
            for (int i = 0; i < count; i++)
            {
                float k0 = random.Next(), k1 = random.Next(), k2 = random.Next();
                float k3 = random.Next(), k4 = random.Next(), k5 = random.Next(), k6 = random.Next();
                float localX = (i + .12f + .76f * k1) * step;
                float localZ = (j + .12f + .76f * k2) * step;
                float wx = MapOrigin + chunk.x * ChunkTiles + localX;
                float wz = MapOrigin + chunk.y * ChunkTiles + localZ;
                if (wx < MapOrigin || wz < MapOrigin || wx >= MapOrigin + MapSize || wz >= MapOrigin + MapSize) continue;

                double soil, path, forest;
                ForestGround.VegetationSample(wx, wz, out soil, out path, out forest);
                if (soil > .22 || path > .05 || !MushroomAllowed(wx, wz)) continue;
                double[] c = ForestGround.Color(wx, wz);
                if (c[1] < c[0] * 1.03) continue;

                double lum = c[0] * .3 + c[1] * .59 + c[2] * .11;
                double rim = Math.Max(Smooth(.02, .2, soil) * (1 - Smooth(.2, .22, soil)),
                    Smooth(.04, .5, path) * (1 - Smooth(.5, 1, path)));
                Sprite sprite;
                Color tint;
                float scale;
                if (isClump)
                {
                    double density = .2 + .18 * Smooth(.3, .75, Noise(wx * .17 + 9, wz * .17 - 3, 711)) + .5 * rim;
                    if (k0 > density || clumps == null || clumps.Length == 0) continue;
                    sprite = clumps[Mathf.Min(clumps.Length - 1, (int)(k3 * clumps.Length))];
                    float t = (float)Smooth(70, 165, lum), lift = 1 + .1f * (1 - t);
                    float[] g = BladeRatio(sprite);
                    tint = new Color(
                        Mathf.Clamp01((float)c[0] / 255f * lift * 1.02f * g[0]),
                        Mathf.Clamp01((float)c[1] / 255f * lift * g[1]),
                        Mathf.Clamp01((float)c[2] / 255f * lift * .94f * g[2]), 1);
                    scale = ClumpScale * (.8f + .5f * k5);
                }
                else
                {
                    double density = .46 + .2 * Smooth(.3, .75, Noise(wx * .23 + 5, wz * .23 - 9, 701)) + .2 * rim;
                    if (k0 > density || lightMarks == null || lightMarks.Length == 0) continue;
                    float t = (float)Smooth(115, 160, lum);
                    bool dark = k3 < .36f * t && darkMarks != null && darkMarks.Length > 0;
                    Sprite[] bank = dark ? darkMarks : lightMarks;
                    sprite = bank[Mathf.Min(bank.Length - 1, (int)(k6 * bank.Length))];
                    if (dark) tint = new Color((float)c[0] / 255f, (float)c[1] / 255f, (float)c[2] / 255f, 1);
                    else
                    {
                        // Original blade metadata ratios are baked into the PNG; this keeps the ground hue and lifts only slightly.
                        float lift = 1 + .3f * (1 - (float)Smooth(55, 140, lum));
                        float[] g = BladeRatio(sprite);
                        float blueRatio = Mathf.Min(g[2], (g[0] + g[1]) * .45f);
                        tint = new Color(
                            Mathf.Clamp01((float)c[0] / 255f * (1 + (g[0] - 1) * lift)),
                            Mathf.Clamp01((float)c[1] / 255f * (1 + (g[1] - 1) * lift)),
                            Mathf.Clamp01((float)c[2] / 255f * (1 + (blueRatio - 1) * lift)), 1);
                    }
                    scale = MarkScale * (.78f + .5f * k5);
                }
                if (sprite == null) continue;

                // WebPreview paints the complete forest decor layer through a biome mask:
                // alpha = smoothstep(.4, .65, forestWeight). Without this, Unity's blades
                // remain fully visible right across the forest/ice/desert/mushroom borders.
                float forestAlpha = (float)Smooth(.4, .65, forest);
                if (forestAlpha <= 0f) continue;
                tint.a *= forestAlpha;

                var go = new GameObject(isClump ? "GrassBlade_Clump" : "GrassBlade_Mark");
                // Grass belongs to world space, not the camera. Parenting it to the
                // moving camera makes every blade drift as the camera pans/zooms.
                go.transform.SetParent(bladeRoot, false);
                go.transform.position = new Vector3(wx, -(float)ForestGround.DipAt(wx, wz) + .035f, wz);
                // Browser bladeDraw paints the cut-outs onto the ground plane. These objects
                // are children of the tilted camera, so set a world-space ground orientation
                // instead of inheriting the camera-facing SpriteRenderer orientation.
                go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                float flip = k4 < .5f ? -1f : 1f;
                go.transform.localScale = new Vector3(flip * scale, scale, 1);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite; sr.color = tint;
                sr.sortingOrder = Mathf.RoundToInt(wz * 50f) + 1;
                output.Add(go);
            }
        }

        void OnDestroy()
        {
            if (bladeRoot != null) Destroy(bladeRoot.gameObject);
        }

        static double Smooth(double a, double b, double x)
        {
            double t = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        static double Noise(double x, double z, int seed) { return TiltedKnight.Core.Noise.VNoise(x, z, seed); }
    }
}
