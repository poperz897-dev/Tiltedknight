using System;
using System.Collections.Generic;
using TiltedKnight.Core;
using TiltedKnight.World;
using UnityEngine;

namespace TiltedKnight.MapPreview
{
    /// <summary>
    /// Runtime port of WebPreview's ground_v9 dBushes() layer.
    /// Uses the original WebPreview PNGs, the same chunk-local random stream,
    /// the same A/B sprite order, and the same world-space rejection masks.
    /// </summary>
    public sealed class MapBushRenderer : MonoBehaviour
    {
        public MapCameraRig rig;
        public Sprite[] groupASprites;
        public Sprite[] groupBSprites;
        [Range(0, 1)] public int group;
        public bool visible = true;

        const int ChunkTiles = 8;
        const int PixelsPerTile = 64;
        const int PixelsPerChunk = ChunkTiles * PixelsPerTile;
        const int MarginPixels = 8;
        const int ChunkGrid = 3;
        const double ShowX = 6.0, ShowZ = -16.0, ShowRadius = 7.2;
        const double SpriteK = 56.0 / PixelsPerTile / 250.0;

        static readonly string[] GroupAIds =
        {
            "r1c3", "r3c1", "r3c3", "r1c4", "r2c4", "r3c4", "r4c4", "r4c2"
        };
        static readonly string[] GroupBIds =
        {
            "r1c1", "r1c2", "r2c1", "r2c2", "r2c3", "r3c2", "r4c1", "r4c3"
        };

        Transform bushRoot;
        int lastChunkX = int.MinValue, lastChunkZ = int.MinValue;
        int lastRadius = -1, lastGroup = -1, lastSeed = int.MinValue, lastGroundRevision = int.MinValue;
        float lastPitch = float.NaN;
        bool rebuilding;

        struct Candidate
        {
            public float u, v, scale;
            public int sprite;
            public bool flip;
        }

        void Start()
        {
            if (rig == null) rig = GetComponent<MapCameraRig>();
            if (rig == null) rig = FindObjectOfType<MapCameraRig>();
            EnsureRoot();
            RebuildVisible();
        }

        void OnEnable()
        {
            if (Application.isPlaying) return;
            if (rig == null) rig = GetComponent<MapCameraRig>();
        }

        void Update()
        {
            if (!visible || rig == null || !ForestGround.IsReady) return;
            EnsureRoot();

            int cx = ChunkIndex(rig.focus.x - BiomeWorld.X0);
            int cz = ChunkIndex(rig.focus.y - BiomeWorld.Z0);
            int radius = Mathf.Clamp(Mathf.CeilToInt((rig.dist * .72f + 14f) / ChunkTiles), 5, 15);
            bool groundChanged = lastSeed != BiomeWorld.Seed
                || lastGroundRevision != ForestGround.SettingsRevision;
            if (cx != lastChunkX || cz != lastChunkZ || radius != lastRadius
                || group != lastGroup || groundChanged)
            {
                RebuildVisible();
            }

            if (!Mathf.Approximately(lastPitch, rig.pitch))
            {
                Quaternion rotation = Quaternion.Euler(rig.pitch, 0f, 0f);
                for (int i = 0; i < bushRoot.childCount; i++)
                    bushRoot.GetChild(i).rotation = rotation;
                lastPitch = rig.pitch;
            }
        }

        public void SetGroup(int value)
        {
            int next = Mathf.Clamp(value, 0, 1);
            if (group == next) return;
            group = next;
            RebuildVisible();
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (bushRoot != null) bushRoot.gameObject.SetActive(value);
            if (value) RebuildVisible();
        }

        void EnsureRoot()
        {
            if (bushRoot != null) return;
            var go = new GameObject("GroundBushes");
            Transform parent = rig != null && rig.propsRoot != null ? rig.propsRoot.parent : null;
            if (parent != null) go.transform.SetParent(parent, false);
            bushRoot = go.transform;
        }

        static int ChunkIndex(float localWorld)
        {
            return Mathf.Clamp(Mathf.FloorToInt(localWorld / ChunkTiles), 0,
                BiomeWorld.MapW / ChunkTiles - 1);
        }

        void Clear()
        {
            if (bushRoot == null) return;
            for (int i = bushRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = bushRoot.GetChild(i);
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }

        void RebuildVisible()
        {
            if (rebuilding || !visible || rig == null || !ForestGround.IsReady) return;
            Sprite[] sprites = group == 0 ? groupASprites : groupBSprites;
            if (sprites == null || sprites.Length != 8) return;
            for (int i = 0; i < sprites.Length; i++) if (sprites[i] == null) return;

            rebuilding = true;
            EnsureRoot();
            Clear();

            int centreX = ChunkIndex(rig.focus.x - BiomeWorld.X0);
            int centreZ = ChunkIndex(rig.focus.y - BiomeWorld.Z0);
            int radius = Mathf.Clamp(Mathf.CeilToInt((rig.dist * .72f + 14f) / ChunkTiles), 5, 15);
            int minX = Math.Max(0, centreX - radius), maxX = Math.Min(79, centreX + radius);
            int minZ = Math.Max(0, centreZ - radius), maxZ = Math.Min(79, centreZ + radius);
            Quaternion rotation = Quaternion.Euler(rig.pitch, 0f, 0f);

            for (int nz = minZ; nz <= maxZ; nz++)
            for (int nx = minX; nx <= maxX; nx++)
                BuildChunk(nx, nz, sprites, rotation);

            lastChunkX = centreX;
            lastChunkZ = centreZ;
            lastRadius = radius;
            lastGroup = group;
            lastSeed = BiomeWorld.Seed;
            lastGroundRevision = ForestGround.SettingsRevision;
            lastPitch = rig.pitch;
            rebuilding = false;
        }

        void BuildChunk(int nx, int nz, Sprite[] sprites, Quaternion rotation)
        {
            // Exact WebPreview paintDecor() layer index: dBushes is layer 5.
            int seed;
            unchecked
            {
                seed = (nx + 17) * 73856093
                    ^ (nz + 31) * 19349663
                    ^ (5 + 5) * 83492791
                    ^ (BiomeWorld.Seed + 3) * (int)2654435761u;
            }
            var random = new BrowserRandom(seed);
            var candidates = new List<Candidate>(3);
            float cell = PixelsPerChunk / (float)ChunkGrid;

            for (int cj = 0; cj < ChunkGrid; cj++)
            for (int ci = 0; ci < ChunkGrid; ci++)
            {
                int spriteIndex = Mathf.Clamp((int)(random.Next() * sprites.Length), 0, sprites.Length - 1);
                float scale = .88f + (float)random.Next() * .24f;
                bool flip = random.Next() < .5;
                float ju = (float)random.Next();
                float jv = (float)random.Next();
                bool skip = random.Next() < .8;
                if (skip) continue;

                float halfWidth = sprites[spriteIndex].rect.width * (float)SpriteK * scale
                    * PixelsPerTile * .5f + 6f;
                float u = ci * cell + halfWidth + ju * Mathf.Max(0f, cell - 2f * halfWidth);
                float v = cj * cell + cell * .3f + jv * cell * .4f;

                // WebPreview's seen() retains a sprite only if its screen-space extent
                // intersects this chunk plus the eight-pixel neighbour margin.
                float screenRadius = sprites[spriteIndex].rect.width * (float)SpriteK * scale * PixelsPerTile;
                if (u + screenRadius < -MarginPixels || u - screenRadius > PixelsPerChunk + MarginPixels
                    || v + screenRadius < -MarginPixels || v - screenRadius > PixelsPerChunk + MarginPixels)
                    continue;

                candidates.Add(new Candidate { u = u, v = v, scale = scale, sprite = spriteIndex, flip = flip });
            }

            candidates.Sort((a, b) => a.v.CompareTo(b.v));
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate candidate = candidates[i];
                double wx = BiomeWorld.X0 + nx * ChunkTiles + candidate.u / PixelsPerTile;
                double wz = BiomeWorld.Z0 + nz * ChunkTiles + candidate.v / PixelsPerTile;
                if (!KeepBush(wx, wz)) continue;

                Sprite sprite = sprites[candidate.sprite];
                float worldWidth = sprite.rect.width * (float)SpriteK * candidate.scale;
                float ppuScale = worldWidth * 100f / sprite.rect.width;
                float y = GroundElevation.YAt((float)wx, (float)wz, true) + .015f;

                var go = new GameObject("shrub_" + (group == 0 ? "a_" : "b_") +
                    (group == 0 ? GroupAIds[candidate.sprite] : GroupBIds[candidate.sprite]));
                go.transform.SetParent(bushRoot, false);
                go.transform.position = new Vector3((float)wx, y, (float)wz);
                go.transform.rotation = rotation;
                go.transform.localScale = new Vector3(ppuScale, ppuScale, 1f);

                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.flipX = candidate.flip;
                // WebPreview paints its ground decoration before world props. Keep
                // these behind every baked/runtime prop but above the ground meshes.
                renderer.sortingOrder = -30000 + Mathf.RoundToInt(-(float)wz * 10f);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        static bool KeepBush(double wx, double wz)
        {
            double soil, path, forestWeight;
            ForestGround.VegetationSample(wx, wz, out soil, out path, out forestWeight);
            if (soil > .6 || forestWeight < .6) return false;
            if (Noise.VNoise(wx * .07 + 3, wz * .07 - 8, BiomeWorld.Seed + 444) < .5) return false;
            double dx = wx - ShowX, dz = wz - ShowZ;
            if (dx * dx + dz * dz < (ShowRadius + 1) * (ShowRadius + 1)) return false;

            // Exact MUSH_ZONES from WebPreview's two SHOWLIST mushroom groupings.
            // The browser keeps all painted vegetation clear of these picture bounds.
            if (wx > -4.37765 && wx < -1.12235 && wz > -24.99 && wz < -23.1069) return false;
            if (wx > 17.22495 && wx < 19.91505 && wz > -15.32 && wz < -12.512) return false;

            // Match the browser's path exclusion test at the centre and the four
            // shoulder probes. A bush must not intrude into the sunken path.
            if (path > .04) return false;
            PathAt(wx + .55, wz, out path); if (path > .04) return false;
            PathAt(wx - .55, wz, out path); if (path > .04) return false;
            PathAt(wx, wz - .45, out path); if (path > .04) return false;
            PathAt(wx, wz + .2, out path); if (path > .04) return false;
            return true;
        }

        static void PathAt(double x, double z, out double path)
        {
            double soil, forest;
            ForestGround.VegetationSample(x, z, out soil, out path, out forest);
        }

        struct BrowserRandom
        {
            uint state;
            public BrowserRandom(int seed) { state = unchecked((uint)seed); }
            public double Next()
            {
                unchecked
                {
                    state += 0x6D2B79F5u;
                    uint t = state;
                    t = (t ^ (t >> 15)) * (1u | t);
                    t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                    return (t ^ (t >> 14)) / 4294967296.0;
                }
            }
        }
    }
}