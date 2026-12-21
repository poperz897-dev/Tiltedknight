using System;
using System.Collections.Generic;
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

        [Serializable] sealed class BladeMeta
        {
            public float[] g;
        }

        readonly Dictionary<Vector2Int, List<GameObject>> live = new Dictionary<Vector2Int, List<GameObject>>();
        MapCameraRig rig;
        bool initialized;
        Vector2Int centerChunk;

        void Start()
        {
            rig = GetComponent<MapCameraRig>();
            try
            {
                if (plateBake == null || refBake == null) throw new InvalidOperationException("Forest bake TextAssets are not assigned.");
                ForestGround.Init(JsonUtility.FromJson<PlateBake>(plateBake.text), JsonUtility.FromJson<RefBake>(refBake.text));
                initialized = true;
                Refresh(true);
            }
            catch (Exception e) { Debug.LogError("[TiltedKnight] Grass blade initialization failed: " + e); enabled = false; }
        }

        void Update()
        {
            if (!initialized || rig == null) return;
            Vector2Int next = ChunkAt(rig.focus.x, rig.focus.y - rig.lookZ);
            if (next != centerChunk) Refresh(false);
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

        static uint MixSeed(int x, int z, int layer)
        {
            unchecked { return (uint)((x + 17) * 73856093 ^ (z + 31) * 19349663 ^ (layer + 5) * 83492791 ^ (11 + 3) * 2654435761); }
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
            BuildGrid(chunk, false, output, new RandomStream(MixSeed(chunk.x, chunk.y, 3)));
            BuildGrid(chunk, true, output, new RandomStream(MixSeed(chunk.x, chunk.y, 4)));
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
                if (soil > .22 || path > .05 || forest < .4) continue;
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
                    double density = .2 + .18 * Smooth(.3, .75, Noise(wx * .17 + 9, wz * .17 - 3, 722)) + .5 * rim;
                    if (k0 > density || clumps == null || clumps.Length == 0) continue;
                    sprite = clumps[Mathf.Min(clumps.Length - 1, (int)(k3 * clumps.Length))];
                    float t = (float)Smooth(70, 165, lum), lift = 1 + .1f * (1 - t);
                    tint = new Color((float)c[0] / 255f * lift * 1.02f, (float)c[1] / 255f * lift, (float)c[2] / 255f * lift * .94f, 1);
                    scale = ClumpScale * (.8f + .5f * k5);
                }
                else
                {
                    double density = .46 + .2 * Smooth(.3, .75, Noise(wx * .23 + 5, wz * .23 - 9, 712)) + .2 * rim;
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
                        tint = new Color(Mathf.Clamp01((float)c[0] / 255f * lift), Mathf.Clamp01((float)c[1] / 255f * lift),
                            Mathf.Clamp01((float)c[2] / 255f * lift), 1);
                    }
                    scale = MarkScale * (.78f + .5f * k5);
                }
                if (sprite == null) continue;
                var go = new GameObject(isClump ? "GrassBlade_Clump" : "GrassBlade_Mark");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(wx, .035f, wz);
                float flip = k4 < .5f ? -1f : 1f;
                go.transform.localScale = new Vector3(flip * scale * 100f / PixelsPerTile, scale * 100f / PixelsPerTile, 1);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite; sr.color = tint;
                sr.sortingOrder = Mathf.RoundToInt(-wz * 50f) + 1;
                output.Add(go);
            }
        }

        static double Smooth(double a, double b, double x)
        {
            double t = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        static double Noise(double x, double z, int seed) { return TiltedKnight.Core.Noise.VNoise(x, z, seed); }
    }
}
