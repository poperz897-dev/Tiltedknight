using System;
using System.Collections.Generic;
using TiltedKnight.Core;

namespace TiltedKnight.Gameplay
{
    /// <summary>Wall box, same fields as the web preview's wall object (index.html addWall).</summary>
    public class Wall
    {
        public int id; public bool ax, pil; public string name; public int x, z, w, d, h; public string col;
        public Wall[] parts; // pillar bodies (bodies())
        public string tintedCol; public float f = 1f; public int k = 1; // part-only fields
    }

    /// <summary>Port of the dig / depth / wall / player-collision logic in WebPreview/index.html (constants block, act(), canStand(), move()).
    /// No UnityEngine dependency so it can be parity-tested against the JS.</summary>
    public class GameWorld
    {
        public const int MAP_W = 640, MAP_H = 640, MAXD = 3, X0 = -320, Z0 = -320;
        public const int LOOK_Z = 3;
        public const double REACH = 4.5, SPEED = 4, RADIUS = 0.22;
        public static readonly string[] LAYER = { "Flagstone", "Rubble", "Stone", "Bedrock" };
        public static readonly string[] ORE = { "", "Coal", "Iron", "Gold" };
        // CLEAR rectangle and terrain params
        const int CLEAR_X = -13, CLEAR_Z = -5, CLEAR_W = 28, CLEAR_H = 25;
        public double PIT_AMOUNT = 0.5, NOISE_SCALE = 0.07, FLAT_RADIUS = 7;
        public int SEED = 7;

        public readonly byte[] depths = new byte[MAP_W * MAP_H];
        public readonly byte[] depthBak = new byte[MAP_W * MAP_H];
        public bool COVER = true; // painted ground on (default): pits filled, digging paused
        public readonly Dictionary<string, int> inv = new Dictionary<string, int>();
        public List<Wall> walls = new List<Wall>();
        public int nid = 1;
        public double plX = 0.5, plZ = 0.5;

        public GameWorld()
        {
            foreach (var n in LAYER) inv[n] = 0;
            for (int i = 1; i < ORE.Length; i++) inv[ORE[i]] = 0;
            GenDepths();
        }

        public static bool InMap(int x, int z) => x >= X0 && x < X0 + MAP_W && z >= Z0 && z < Z0 + MAP_H;
        public static int Idx(int x, int z) => (x - X0) + (z - Z0) * MAP_W;
        public int DepthAt(int x, int z) => InMap(x, z) ? depths[Idx(x, z)] : 0;
        public int WallDepth(int x, int z) => InMap(x, z) ? depths[Idx(x, z)] : MAXD + 1;
        public bool Blocked(int x, int z) => !InMap(x, z) || DepthAt(x, z) > 0;

        public int OreAt(int x, int z, int k)
        {
            if (k < 1) return 0;
            double r = Noise.Hash(x, z, SEED + 1000 + k);
            if (r < 0.07) return 1; if (k >= 2 && r < 0.11) return 2; if (k >= 3 && r < 0.135) return 3; return 0;
        }

        public int DemoDepth(int x, int z)
        {
            if (PIT_AMOUNT <= 0) return 0;
            if (x >= CLEAR_X && x < CLEAR_X + CLEAR_W && z >= CLEAR_Z && z < CLEAR_Z + CLEAR_H) return 0;
            if (Math.Sqrt((double)x * x + (double)z * z) < FLAT_RADIUS) return 0;
            double sc = NOISE_SCALE;
            double n = 0.8 * Noise.VNoise(x * sc, z * sc, SEED) + 0.2 * Noise.VNoise(x * sc * 2.3 + 17.3, z * sc * 2.3 - 9.1, SEED + 1);
            double t = 0.80 - 0.22 * PIT_AMOUNT;
            if (n < t) return 0; if (n < t + 0.05) return 1; if (n < t + 0.10) return 2; return 3;
        }

        public void GenDepths()
        {
            for (int x = X0; x < X0 + MAP_W; x++) for (int z = Z0; z < Z0 + MAP_H; z++) depths[Idx(x, z)] = (byte)DemoDepth(x, z);
            Array.Copy(depths, depthBak, depths.Length);
            if (COVER) Array.Clear(depths, 0, depths.Length);
        }

        public void SetCover(bool on)
        {
            if (on == COVER) return; COVER = on;
            if (on) { Array.Copy(depths, depthBak, depths.Length); Array.Clear(depths, 0, depths.Length); }
            else { Array.Copy(depthBak, depths, depths.Length); foreach (var w in walls) Flatten(w); }
        }
        public void Regenerate() { GenDepths(); foreach (var w in walls) Flatten(w); }

        // ---- walls ----
        public void Flatten(Wall w) { for (int x = w.x; x < w.x + w.w; x++) for (int z = w.z; z < w.z + w.d; z++) if (InMap(x, z)) depths[Idx(x, z)] = 0; }
        static int ClampI(double v, int a, int b) { int r = (int)Math.Floor(v + 0.5); /* JS Math.round */ return Math.Max(a, Math.Min(b, r)); }

        public Wall AddWall(double x, double z, int w, int d, int h, string name, bool ax, bool pillar = false, string col = "#c99b5e")
        {
            var o = new Wall { id = nid++, ax = ax, pil = pillar, x = ClampI(x, X0, X0 + MAP_W - 1), z = ClampI(z, Z0, Z0 + MAP_H - 1), w = w, d = d, h = h, col = col };
            o.name = name ?? "Wall " + nid;
            walls.Add(o); Flatten(o); return o;
        }
        public void DelWall(int id) { walls.RemoveAll(w => w.id == id); }

        public bool WallAt(int cx, int cz)
        {
            foreach (var w in walls) if (cx + 1 > w.x + 0.05 && cx < w.x + w.w - 0.05 && cz + 1 > w.z + 0.05 && cz < w.z + w.d - 0.05) return true;
            return false;
        }

        static string Tint(string hex, double f)
        {
            int n = Convert.ToInt32(hex.Substring(1), 16);
            Func<int, string> c = v => Math.Min(255, (int)Math.Floor(v * f + 0.5)).ToString("x2");
            return "#" + c(n >> 16) + c((n >> 8) & 255) + c(n & 255);
        }

        /// <summary>bodies(w): a pillar wall is a post, a span and a post; any other wall is itself.</summary>
        public Wall[] Bodies(Wall w)
        {
            if (!w.pil) return new[] { w };
            if (w.parts != null) return w.parts;
            bool ax = w.ax; int L = ax ? w.w : w.d, T = ax ? w.d : w.w;
            // fractional geometry is stored in PartBox (see below)
            var list = new List<Wall>();
            list.Add(MakePart(w, 0, 1, true)); if (L > 2) list.Add(MakePart(w, 1, L - 2, false)); if (L > 1) list.Add(MakePart(w, L - 1, 1, true));
            w.parts = list.ToArray(); return w.parts;
        }

        public class PartBox : Wall { public double bx, bz, bw, bd; }
        Wall MakePart(Wall w, int a, int len, bool pillar)
        {
            bool ax = w.ax; int T = ax ? w.d : w.w; double inset = pillar ? 0 : .125, th = T - inset * 2; float f = pillar ? .68f : 1.15f;
            return new PartBox { id = w.id, f = f, col = Tint(w.col, f), h = w.h, k = 4,
                bx = ax ? w.x + a : w.x + inset, bz = ax ? w.z + inset : w.z + a, bw = ax ? len : th, bd = ax ? th : len };
        }
        static void Box(Wall b, out double x, out double z, out double w, out double d)
        {
            if (b is PartBox p) { x = p.bx; z = p.bz; w = p.bw; d = p.bd; } else { x = b.x; z = b.z; w = b.w; d = b.d; }
        }

        /// <summary>solidCol(): an intact wall is solid everywhere (voxel crumble state is not ported yet).</summary>
        public virtual bool SolidCol(Wall w, double px, double pz) => true;

        public bool CanStand(double x, double z)
        {
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            {
                double px = x + sx * RADIUS, pz = z + sz * RADIUS;
                if (Blocked((int)Math.Floor(px), (int)Math.Floor(pz))) return false;
                foreach (var w in walls) foreach (var b in Bodies(w))
                {
                    Box(b, out double bx, out double bz, out double bw, out double bd);
                    if (px > bx && px < bx + bw && pz > bz && pz < bz + bd && SolidCol(b, px, pz)) return false;
                }
            }
            return true;
        }

        /// <summary>move(dt): ix/iz from WASD or arrows (+x right, +z up), axis-separated collision.</summary>
        public void Move(double dt, bool right, bool left, bool up, bool down)
        {
            double ix = (right ? 1 : 0) - (left ? 1 : 0), iz = (up ? 1 : 0) - (down ? 1 : 0);
            double l = Math.Sqrt(ix * ix + iz * iz); if (l == 0) return; ix /= l; iz /= l;
            double nx = plX + ix * SPEED * dt; if (CanStand(nx, plZ)) plX = nx;
            double nz = plZ + iz * SPEED * dt; if (CanStand(plX, nz)) plZ = nz;
        }

        /// <summary>Mine tool click: btn 0 digs (left), btn 2 fills (right). Returns true if the click changed something.</summary>
        public bool Dig(int btn, int cx, int cz)
        {
            if (!InMap(cx, cz)) return false;
            if (COVER) return false;
            if (Math.Sqrt((plX - (cx + .5)) * (plX - (cx + .5)) + (plZ - (cz + .5)) * (plZ - (cz + .5))) > REACH) return false;
            double nx = Math.Min(Math.Max(plX, cx), cx + 1), nz = Math.Min(Math.Max(plZ, cz), cz + 1);
            if ((plX - nx) * (plX - nx) + (plZ - nz) * (plZ - nz) < 0.09) return false;
            if (WallAt(cx, cz)) return false;
            int d = DepthAt(cx, cz);
            if (btn == 0) { if (d >= MAXD) return false; int o = OreAt(cx, cz, d); inv[o != 0 ? ORE[o] : LAYER[d]]++; depths[Idx(cx, cz)] = (byte)(d + 1); return true; }
            if (btn == 2) { if (d <= 0) return false; string it = LAYER[Math.Min(d - 1, MAXD)]; if (inv[it] <= 0) return false; inv[it]--; depths[Idx(cx, cz)] = (byte)(d - 1); return true; }
            return false;
        }

        // ---- room builder (PRESETS / buildRoom) ----
        public static readonly Dictionary<string, (string name, string front, string back, string left, string right, int[] cor)> PRESETS =
            new Dictionary<string, (string, string, string, string, string, int[])>
        {
            { "full", ("Full square", "11111", "11111", "11111", "11111", new[] { 1, 1, 1, 1 }) },
            { "frontRow", ("Front row only", "11111", "00000", "00000", "00000", new[] { 0, 0, 0, 0 }) },
            { "frontBack", ("Front + back", "11111", "11111", "00000", "00000", new[] { 0, 0, 0, 0 }) },
            { "openFront", ("Open at front", "00000", "11111", "11110", "11110", new[] { 0, 0, 1, 1 }) },
            { "single", ("One wall per side", "00100", "00100", "00100", "00100", new[] { 0, 0, 0, 0 }) },
        };
        const int SLOTS = 5;
        public void BuildRoom(string key, int L, int H, int T)
        {
            var p = PRESETS[key]; int W = SLOTS * L; double x0 = -W / 2.0, x1 = W / 2.0, z0 = -W / 2.0, z1 = W / 2.0;
            double ox = (W % 2 != 0) ? Math.Floor(plX) + .5 : Math.Floor(plX + 0.5);
            double oz = (W % 2 != 0) ? Math.Floor(plZ) + .5 : Math.Floor(plZ + 0.5);
            Action<string, double, double, int, int> add = (name, xmin, zmin, sx, sz) =>
                AddWall(ox + xmin, oz - (zmin + sz), sx, sz, H, name, !(name.Contains(" left ") || name.Contains(" right ")));
            foreach (var s in new[] { "front", "back" }) { string row = s == "front" ? p.front : p.back; for (int i = 0; i < SLOTS; i++) if (row[i] == '1') add("Room " + s + " " + (i + 1), x0 + i * L, s == "front" ? z1 : z0 - T, L, T); }
            foreach (var s in new[] { "left", "right" }) { string row = s == "left" ? p.left : p.right; for (int i = 0; i < SLOTS; i++) if (row[i] == '1') add("Room " + s + " " + (i + 1), s == "left" ? x0 - T : x1, z0 + i * L, T, L); }
            var cb = new (string n, double x, double z)[] { ("front-left", x0 - T, z1), ("front-right", x1, z1), ("back-left", x0 - T, z0 - T), ("back-right", x1, z0 - T) };
            for (int i = 0; i < 4; i++) if (p.cor[i] != 0) add("Room corner " + cb[i].n, cb[i].x, cb[i].z, T, T);
        }
    }
}
