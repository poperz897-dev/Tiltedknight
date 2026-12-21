using System;
using TiltedKnight.Core;

namespace TiltedKnight.World
{
    /// <summary>Shape of Assets/Data/ForestClearingBake.json (the "PLB" ground plate). Plain fields so Unity's JsonUtility can fill it.</summary>
    [Serializable]
    public class PlateBake
    {
        public int w, h;
        public float x0, z0, cs;
        public string rgb, valid, soil, path;
    }

    /// <summary>Shape of Assets/Data/ForestRefBake.json (the "REFB" colour/mask fields).</summary>
    [Serializable]
    public class RefBake
    {
        public int w, h;
        public float x0, z0, cs;
        public string soil, sand, valid, gr, so, sa;
    }

    /// <summary>
    /// Exact port of the forest ground colour of the web game (index.html, "FOREST REFERENCE GROUND" + "GEMINI GROUND PLATE" + V11 path field
    /// + the clearing dip / hillshade). Covers the default look (PG.ref = true); the old non-reference look (groundColOld) is not ported.
    /// Everything is a pure function of world position. Call Init once with the two bakes before using Color().
    /// </summary>
    public static class ForestGround
    {
        static int Seed { get { return BiomeWorld.Seed; } } // PG.seed
        public static int LookPreset = 0; // 0 reference, 1 forest, 2 desert, 3 night
        public static string BaseColorHex = "#3d7a5c", ClearingColorHex = "#67a866", DirtColorHex = "#8a7350";
        public static double GreenAmount = .5, DirtAmount = 1;
        public static int SettingsRevision { get; private set; }
        static double[] LegacyO = {61,122,92}, LegacyG = {103,168,102}, LegacyD = {138,115,80};
        static double[] LegacyOd, LegacyOl, LegacyGd, LegacyGl;

        // Startup sampling uses the procedural fallback before the reference bakes
        // are assigned. Build its derived palette during type initialization, not
        // only after the user first changes a paint setting.
        static ForestGround()
        {
            BuildLegacyPalette();
        }

        const double ShowX = 6, ShowZ = -16;                   // SHOW (grove centre)
        const int X0 = BiomeWorld.X0, Z0 = BiomeWorld.Z0, MapW = BiomeWorld.MapW, MapH = BiomeWorld.MapH;

        // ---- bakes ----
        static byte[] plRgb, plValid, plSoil, plPath;
        static int plW, plH; static double plX0, plZ0, plCs;
        static byte[] rSoil, rSand, rValid, rGr, rSo, rSa;
        static int rW, rH; static double rX0, rZ0, rCs;
        static bool ready;
        static bool HasBakeArrays
        {
            get
            {
                return plRgb != null && plValid != null && plSoil != null && plPath != null
                    && rSoil != null && rSand != null && rValid != null
                    && rGr != null && rSo != null && rSa != null;
            }
        }
        public static bool IsReady { get { return ready; } }

        // ---- dip (clearing is lifted), see buildDip() in the JS ----
        const int DR = 4, DNX = MapW * DR + 1, DNZ = MapH * DR + 1;
        public static bool DipOn = true;
        public static double DipAmt = .25;
        const double DipW = 2.8;
        static float[] dipFine;

        // ---- palette (RP) ----
        static readonly double[] Dg = { 37, 62, 56 }, G1 = { 53, 80, 61 }, G2 = { 62, 99, 65 }, G3 = { 88, 115, 73 }, G4 = { 111, 141, 82 }, G5 = { 122, 160, 86 };
        static readonly double[] Olive = { 107, 105, 67 }, Moss = { 115, 133, 72 }, Sand = { 172, 147, 92 }, SandOl = { 136, 134, 77 };
        static readonly double[] SoilD = { 90, 74, 56 }, SoilW = { 106, 90, 65 }, SoilO = { 96, 90, 61 };

        static readonly double[][] Arms =
        {
            new[] { -5.1, -8.9, -.10, -1, 3.0, 26 }, new[] { 13.2, -1.6, 1, -.10, 2.8, 26 },
            new[] { -6.2, 10.6, -.25, 1, 3.2, 26 }, new[] { 5.6, 9.6, .25, 1, 2.4, 22 }
        };

        static double SStep(double a, double b, double x) { return Noise.SStep(a, b, x); }
        static double V(double x, double y, int s) { return Noise.VNoise(x, y, s); }
        static double[] Mix(double[] a, double[] b, double t) { return new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t }; }
        static double[] C(double r, double g, double b) { return new[] { r, g, b }; }

        static double[] ParseHex(string hex, double[] fallback)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#') return fallback;
            try
            {
                int n = Convert.ToInt32(hex.Substring(1), 16);
                return new[] { (double)((n >> 16) & 255), (double)((n >> 8) & 255), (double)(n & 255) };
            }
            catch { return fallback; }
        }

        static string NormalHex(string value, string fallback)
        {
            return ParseHex(value, null) == null ? fallback : value.ToLowerInvariant();
        }

        static void BuildLegacyPalette()
        {
            LegacyO = ParseHex(BaseColorHex, new[] {61.0,122.0,92.0});
            LegacyG = ParseHex(ClearingColorHex, new[] {103.0,168.0,102.0});
            LegacyD = ParseHex(DirtColorHex, new[] {138.0,115.0,80.0});
            LegacyOd = Mix(LegacyO, C(70,28,12), .28);
            LegacyOl = Mix(LegacyO, C(255,226,160), .30);
            LegacyGd = Mix(LegacyG, C(12,56,34), .32);
            LegacyGl = Mix(LegacyG, C(226,255,140), .32);
        }

        /// <summary>
        /// Applies the browser's PG palette/seed/look controls. The reference look
        /// retains the baked Gemini plate; the three procedural looks use the same
        /// noise and colour equations as groundColOld()/rawCol()/zoneG().
        /// </summary>
        public static void ApplyPaintSettings(int preset, string baseHex, string clearingHex,
            string dirtHex, double green, int seed)
        {
            preset = Math.Max(0, Math.Min(3, preset));
            string defaultO = preset == 2 ? "#e0914e" : preset == 3 ? "#24505a" : "#3d7a5c";
            string defaultG = preset == 2 ? "#f2b469" : preset == 3 ? "#3a7a72" : "#67a866";
            string defaultD = preset == 2 ? "#b4603c" : preset == 3 ? "#4d5470" : "#8a7350";
            baseHex = NormalHex(baseHex, defaultO);
            clearingHex = NormalHex(clearingHex, defaultG);
            dirtHex = NormalHex(dirtHex, defaultD);
            double dirt = preset >= 2 ? .8 : 1.0;
            bool changed = LookPreset != preset || BaseColorHex != baseHex
                || ClearingColorHex != clearingHex || DirtColorHex != dirtHex
                || Math.Abs(GreenAmount - Math.Max(0, Math.Min(1, green))) > 1e-8
                || Math.Abs(DirtAmount - dirt) > 1e-8 || BiomeWorld.Seed != seed;
            if (!changed) return;

            LookPreset = preset;
            BaseColorHex = baseHex;
            ClearingColorHex = clearingHex;
            DirtColorHex = dirtHex;
            GreenAmount = Math.Max(0, Math.Min(1, green));
            DirtAmount = dirt;
            if (BiomeWorld.Seed != seed) BiomeWorld.SetSeed(seed);
            BuildLegacyPalette();
            if (ready) BuildDip();
            SettingsRevision++;
        }

        public static void ResetPaintSettings()
        {
            ApplyPaintSettings(0, "#3d7a5c", "#67a866", "#8a7350", .5, 11);
        }

        static double GreenThreshold(double value)
        {
            double[] x = {0,.1,.25,.35,.5,.75,1};
            double[] y = {.95,.673,.59,.555,.5,.41,.27};
            for (int i=1;i<x.Length;i++)
                if (value <= x[i]) return y[i-1] + (y[i]-y[i-1])*(value-x[i-1])/(x[i]-x[i-1]);
            return y[y.Length-1];
        }

        static double ZoneGreen(double wx, double wz)
        {
            int seed = Seed;
            double qx = wx + (V(wx*.1+30.7,wz*.1-12.3,seed+5)-.5)*10;
            double qz = wz + (V(wx*.1-7.1,wz*.1+44.9,seed+6)-.5)*10;
            double n = .6*V(qx*.07,qz*.07,seed)
                + .28*V(qx*.16+9.2,qz*.16-3.3,seed+1)
                + .12*V(qx*.45,qz*.45,seed+2)
                + (V(wx*1.4,wz*1.4,seed+9)-.5)*.05;
            double threshold = GreenThreshold(GreenAmount);
            return SStep(threshold-.13,threshold+.13,n);
        }

        static double[] RawLegacyColor(double wx, double wz)
        {
            int seed = Seed;
            double g = ZoneGreen(wx,wz);
            var baseColor = Mix(LegacyO,LegacyG,g);
            double tone = (V(wx*.2+3.3,wz*.2+8.8,seed+3)-.5)*.22
                + (V(wx*.65,wz*.65,seed+4)-.5)*.07
                + (V(wx*.07-5,wz*.07+2,seed+7)-.5)*.26;
            return tone < 0 ? Mix(baseColor,Mix(LegacyOd,LegacyGd,g),-tone*1.4)
                : Mix(baseColor,Mix(LegacyOl,LegacyGl,g),tone*1.1);
        }

        static double DirtAt(double wx, double wz)
        {
            // Reference masks are unavailable until Init() has loaded both bake assets.
            // Use the same procedural soil field as the alternate looks during startup.
            // BuildDip runs before ready is published, but after every validated bake
            // array has been assigned. Use the reference mask as soon as it is complete.
            if (LookPreset == 0 && HasBakeArrays) return RefSoilAt(wx,wz);
            int seed = Seed;
            double n = .7*V(wx*.17+61,wz*.17-23,seed+11)
                + .3*V(wx*.6,wz*.6,seed+12)
                + (V(wx*2.6,wz*2.6,seed+13)-.5)*.14;
            return SStep(.56,.76,n)*Math.Min(1,DirtAmount);
        }

        static double[] LegacyGroundColor(double wx, double wz)
        {
            var c = Mix(RawLegacyColor(wx,wz),LegacyD,DirtAt(wx,wz)*.7);
            double dx=wx-ShowX,dz=wz-ShowZ;
            if (dx*dx+dz*dz > (7.2+2)*(7.2+2)) return c;
            double n=(V(wx*.9,wz*.9,31)-.5)*1.6;
            double d=Math.Sqrt(dx*.85*dx*.85+dz*1.15*dz*1.15)+n;
            double w=1-SStep(7.2-2.6,7.2,d);
            double ring=SStep(7.2-1,7.2,d)*(1-SStep(7.2,7.2+1.2,d));
            return Mix(Mix(c,C(86,64,92),w*.8),LegacyD,ring*.55);
        }

        public static void Init(PlateBake plb, RefBake refb)
        {
            // Invalidate the previous state before decoding anything. If a scene reload
            // supplies a missing/corrupt bake, callers must never mistake old arrays for
            // a successfully initialized current world.
            ready = false;
            dipFine = null;
            plRgb = plValid = plSoil = plPath = null;
            rSoil = rSand = rValid = rGr = rSo = rSa = null;
            propShadeRangeSeed = int.MinValue;

            if (plb == null) throw new ArgumentNullException("plb", "ForestClearingBake.json was not assigned or could not be parsed.");
            if (refb == null) throw new ArgumentNullException("refb", "ForestRefBake.json was not assigned or could not be parsed.");
            if (plb.w < 2 || plb.h < 2 || plb.cs <= 0f)
                throw new InvalidOperationException("ForestClearingBake.json has invalid dimensions or cell size.");
            if (refb.w < 2 || refb.h < 2 || refb.cs <= 0f || (refb.w & 1) != 0 || (refb.h & 1) != 0)
                throw new InvalidOperationException("ForestRefBake.json has invalid dimensions or cell size.");

            byte[] nextPlRgb = Convert.FromBase64String(plb.rgb);
            byte[] nextPlValid = Convert.FromBase64String(plb.valid);
            byte[] nextPlSoil = Convert.FromBase64String(plb.soil);
            byte[] nextPlPath = Convert.FromBase64String(plb.path);
            byte[] nextRSoil = Convert.FromBase64String(refb.soil);
            byte[] nextRSand = Convert.FromBase64String(refb.sand);
            byte[] nextRValid = Convert.FromBase64String(refb.valid);
            byte[] nextRGr = Convert.FromBase64String(refb.gr);
            byte[] nextRSo = Convert.FromBase64String(refb.so);
            byte[] nextRSa = Convert.FromBase64String(refb.sa);

            int platePixels = checked(plb.w * plb.h);
            int referencePixels = checked(refb.w * refb.h);
            int referenceColourPixels = checked((refb.w / 2) * (refb.h / 2) * 3);
            if (nextPlRgb.Length != platePixels * 3 || nextPlValid.Length != platePixels
                || nextPlSoil.Length != platePixels || nextPlPath.Length != platePixels)
                throw new InvalidOperationException("ForestClearingBake.json contains fields with unexpected byte lengths.");
            if (nextRSoil.Length != referencePixels || nextRSand.Length != referencePixels
                || nextRValid.Length != referencePixels || nextRGr.Length != referenceColourPixels
                || nextRSo.Length != referenceColourPixels || nextRSa.Length != referenceColourPixels)
                throw new InvalidOperationException("ForestRefBake.json contains fields with unexpected byte lengths.");

            plRgb = nextPlRgb; plValid = nextPlValid; plSoil = nextPlSoil; plPath = nextPlPath;
            plW = plb.w; plH = plb.h; plX0 = plb.x0; plZ0 = plb.z0; plCs = plb.cs;
            rSoil = nextRSoil; rSand = nextRSand; rValid = nextRValid;
            rGr = nextRGr; rSo = nextRSo; rSa = nextRSa;
            rW = refb.w; rH = refb.h; rX0 = refb.x0; rZ0 = refb.z0; rCs = refb.cs;

            BuildDip();
            ready = true;
            propShadeRangeSeed = int.MinValue;
        }

        // bilinear sample of an interleaved byte field (_bl in the JS)
        static double Bl(byte[] a, int w, int h, int ch, int c, double u, double v)
        {
            u = Math.Min(w - 1.001, Math.Max(0, u - .5)); v = Math.Min(h - 1.001, Math.Max(0, v - .5));
            int i = (int)u, j = (int)v; double fu = u - i, fv = v - j; int k = (j * w + i) * ch + c;
            return (a[k] * (1 - fu) + a[k + ch] * fu) * (1 - fv) + (a[k + w * ch] * (1 - fu) + a[k + w * ch + ch] * fu) * fv;
        }

        /// <summary>[r,g,b,valid,soil,path] of the Gemini ground plate at a position relative to SHOW.</summary>
        static double[] PlateAt(double rx, double rz)
        {
            double u = (rx - plX0) / plCs, v = (rz - plZ0) / plCs;
            var o = new double[6];
            if (u < 1 || v < 1 || u > plW - 1 || v > plH - 1) return o;
            for (int c = 0; c < 3; c++) o[c] = Bl(plRgb, plW, plH, 3, c, u, v);
            o[3] = Bl(plValid, plW, plH, 1, 0, u, v) / 255; o[4] = Bl(plSoil, plW, plH, 1, 0, u, v) / 255; o[5] = Bl(plPath, plW, plH, 1, 0, u, v) / 255;
            return o;
        }

        /// <summary>0 soil, 1 sand, 2 valid, 3-5 grass rgb, 6-8 soil rgb, 9-11 sand rgb; rx,rz relative to SHOW.</summary>
        static double[] RefLook(double rx, double rz)
        {
            var o = new double[12];
            double u = (rx - rX0) / rCs, v = (rz - rZ0) / rCs;
            if (u < 1 || v < 1 || u > rW - 1 || v > rH - 1) return o;
            o[0] = Bl(rSoil, rW, rH, 1, 0, u, v) / 255; o[1] = Bl(rSand, rW, rH, 1, 0, u, v) / 255; o[2] = Bl(rValid, rW, rH, 1, 0, u, v) / 255;
            double u2 = u / 2, v2 = v / 2;
            for (int c = 0; c < 3; c++) { o[3 + c] = Bl(rGr, 72, 50, 3, c, u2, v2); o[6 + c] = Bl(rSo, 72, 50, 3, c, u2, v2); o[9 + c] = Bl(rSa, 72, 50, 3, c, u2, v2); }
            return o;
        }

        static double[] RefWarp(double wx, double wz)
        {
            int s = Seed;
            return new[]
            {
                wx + (V(wx * .33 + 5.1, wz * .33 - 9.7, s + 41) - .5) * 1.0 + (V(wx * 1.3, wz * 1.3, s + 42) - .5) * .35,
                wz + (V(wx * .33 - 3.3, wz * .33 + 6.2, s + 43) - .5) * 1.0 + (V(wx * 1.3 + 9, wz * 1.3, s + 45) - .5) * .35
            };
        }

        static double[] RampG(double t)
        {
            double[] pos = { 0, .22, .42, .6, .8, 1 };
            double[][] col = { Dg, G1, G2, G3, G4, G5 };
            for (int i = 1; i < 6; i++)
                if (t <= pos[i]) return Mix(col[i - 1], col[i], (t - pos[i - 1]) / (pos[i] - pos[i - 1]));
            return G5;
        }

        static double ForestWeight(double wx, double wz) { return (float)BiomeWorld.ForestW(wx, wz); }   // _BW is a Float32Array in the JS

        static double PathBite(double wx, double wz, double c)
        {
            if (c <= .02 || c >= .97) return c;
            return Math.Max(0, c - SStep(.58, .68, V(wx * 2.3 + 7, wz * 2.3 - 4, Seed + 104)) * (1 - SStep(.55, .95, c)) * .8);
        }

        static double PathProc(double wx, double wz)
        {
            int s = Seed; double m = 9;
            double qx = wx + (V(wx * .07 + 2.1, wz * .07 - 5.3, s + 81) - .5) * 16 + (V(wx * .21, wz * .21 + 3, s + 82) - .5) * 3.4;
            double qz = wz + (V(wx * .07 - 8.4, wz * .07 + 1.7, s + 83) - .5) * 16 + (V(wx * .21 + 6, wz * .21, s + 84) - .5) * 3.4;
            double a = Math.Abs(V(qx * .05 + 11.3, qz * .05 - 2.7, s + 85) - .5), b = Math.Abs(V(qx * .083 - 4.2, qz * .083 + 9.1, s + 86) - .5);
            double gate = SStep(.40, .62, V(wx * .055 - 3, wz * .055 + 8, s + 88));
            double wid = (.020 + .030 * V(wx * .11 + 4, wz * .11 - 1, s + 87)) * (.25 + .75 * gate);
            if (gate > .02) m = Math.Min(a / wid, b / (wid * .8));
            m += (1 - gate) * (.9 + (V(wx * 1.25, wz * 1.25, s + 97) - .35) * 2.4);
            double rx = wx - ShowX, rz = wz - ShowZ;
            for (int k = 0; k < Arms.Length; k++)
            {
                var A = Arms[k]; double ln = Math.Sqrt(A[2] * A[2] + A[3] * A[3]), dx = A[2] / ln, dz = A[3] / ln, px = rx - A[0], pz = rz - A[1], t = px * dx + pz * dz;
                if (t < -2 || t > A[5]) continue;
                double wd = (V(t * .12 + k * 7.3, k * 3.1, s + 100) - .5) * 5.5 + (V(t * .37 + k, k * 1.7, s + 101) - .5) * 1.4;
                double off = px * -dz + pz * dx - wd, u = Math.Max(0, t) / A[5];
                double hw = .5 * A[4] * (1 + .5 * (V(t * .3 + k * 5, k * 9.1, s + 102) - .5)) * (1 - SStep(.38, 1, u));
                double mm = Math.Abs(off) / Math.Max(.05, hw);
                mm += SStep(.55, 1, u) * (V(wx * 1.2, wz * 1.2, s + 103) - .35) * 2;
                if (mm < m) m = mm;
            }
            double edge = (V(wx * .9 + 5, wz * .9 - 3, s + 89) - .5) * .7 + (V(wx * 2.6, wz * 2.6, s + 90) - .5) * .5 + (V(wx * 7.2, wz * 7.2, s + 91) - .5) * .22;
            return PathBite(wx, wz, 1 - SStep(.62, 1.3, m + edge)) * SStep(.45, .8, ForestWeight(wx, wz));
        }

        // ---- reference soil mask + clearing dip ----
        static double RefSoilAt(double wx, double wz)
        {
            var P0 = PlateAt(wx - ShowX, wz - ShowZ);
            if (P0[3] > .999) return SStep(.3, .7, P0[4] + (V(wx * 1.8, wz * 1.8, Seed + 46) - .5) * .14);
            var w = RefWarp(wx, wz); var L = RefLook(w[0] - ShowX, w[1] - ShowZ);
            return SStep(.4, .6, L[0] * L[2] + (V(wx * 1.8, wz * 1.8, Seed + 46) - .5) * .2);
        }

        static void BuildDip()
        {
            dipFine = new float[DNX * DNZ];
            for (int q = 0; q < dipFine.Length; q++) dipFine[q] = 1;
            const int WR = 44; const double INF = 1e9, S2 = 1.4142;
            int i0 = Math.Max(0, (int)Math.Floor((ShowX - WR - X0) * DR)), i1 = Math.Min(DNX - 1, (int)Math.Ceiling((ShowX + WR - X0) * DR));
            int j0 = Math.Max(0, (int)Math.Floor((ShowZ - WR - Z0) * DR)), j1 = Math.Min(DNZ - 1, (int)Math.Ceiling((ShowZ + WR - Z0) * DR));
            int WW = i1 - i0 + 1, WH = j1 - j0 + 1, N = WW * WH;
            var d = new float[N];
            for (int j = 0; j < WH; j++)
                for (int i = 0; i < WW; i++)
                {
                    double wx = X0 + (double)(i + i0) / DR, wz = Z0 + (double)(j + j0) / DR;
                    d[j * WW + i] = (float)((Math.Abs(wx - ShowX) < 30 && Math.Abs(wz - ShowZ) < 30 && DirtAt(wx, wz) > .5) ? 0 : INF);
                }
            for (int j = 0; j < WH; j++)
                for (int i = 0; i < WW; i++)
                {
                    double v = d[j * WW + i];
                    if (i > 0) v = Math.Min(v, d[j * WW + i - 1] + 1);
                    if (j > 0)
                    {
                        v = Math.Min(v, d[(j - 1) * WW + i] + 1);
                        if (i > 0) v = Math.Min(v, d[(j - 1) * WW + i - 1] + S2);
                        if (i < WW - 1) v = Math.Min(v, d[(j - 1) * WW + i + 1] + S2);
                    }
                    d[j * WW + i] = (float)v;
                }
            for (int j = WH - 1; j >= 0; j--)
                for (int i = WW - 1; i >= 0; i--)
                {
                    double v = d[j * WW + i];
                    if (i < WW - 1) v = Math.Min(v, d[j * WW + i + 1] + 1);
                    if (j < WH - 1)
                    {
                        v = Math.Min(v, d[(j + 1) * WW + i] + 1);
                        if (i < WW - 1) v = Math.Min(v, d[(j + 1) * WW + i + 1] + S2);
                        if (i > 0) v = Math.Min(v, d[(j + 1) * WW + i - 1] + S2);
                    }
                    d[j * WW + i] = (float)v;
                }
            var f = new float[N];
            for (int k = 0; k < N; k++) f[k] = (float)SStep(0, DipW, Math.Min((double)d[k], 1e4) / DR);
            var t = new float[N]; const int r = 3;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int j = 0; j < WH; j++)
                    for (int i = 0; i < WW; i++)
                    {
                        double a = 0; int c = 0;
                        for (int q = -r; q <= r; q++) { int ii = i + q; if (ii < 0 || ii >= WW) continue; a += f[j * WW + ii]; c++; }
                        t[j * WW + i] = (float)(a / c);
                    }
                for (int j = 0; j < WH; j++)
                    for (int i = 0; i < WW; i++)
                    {
                        double a = 0; int c = 0;
                        for (int q = -r; q <= r; q++) { int jj = j + q; if (jj < 0 || jj >= WH) continue; a += t[jj * WW + i]; c++; }
                        f[j * WW + i] = (float)(a / c);
                    }
            }
            for (int j = 0; j < WH; j++)
                for (int i = 0; i < WW; i++) dipFine[(j + j0) * DNX + i + i0] = f[j * WW + i];
        }

        public static void FlattenDip(double x, double z, double w, double d)
        {
            if (!ready || dipFine == null) return;
            int i0 = Math.Max(0, (int)Math.Floor((x - X0) * DR));
            int i1 = Math.Min(DNX - 1, (int)Math.Floor((x + w - X0) * DR));
            int j0 = Math.Max(0, (int)Math.Floor((z - Z0) * DR));
            int j1 = Math.Min(DNZ - 1, (int)Math.Floor((z + d - Z0) * DR));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    dipFine[j * DNX + i] = 0f;
        }

        public static double DipAt(double wx, double wz)
        {
            if (!ready || dipFine == null || !DipOn || DipAmt <= 0) return 0;
            double u = (wx - X0) * DR, v = (wz - Z0) * DR;
            u = Math.Min(DNX - 1.001, Math.Max(0, u)); v = Math.Min(DNZ - 1.001, Math.Max(0, v));
            int i = (int)u, j = (int)v; double fu = u - i, fv = v - j; int k = j * DNX + i;
            return DipAmt * ((dipFine[k] * (1 - fu) + dipFine[k + 1] * fu) * (1 - fv) + (dipFine[k + DNX] * (1 - fu) + dipFine[k + DNX + 1] * fu) * fv);
        }

        static double[] Hillshade(double[] c, double wx, double wz)
        {
            if (!DipOn || DipAmt <= 0) return c;
            const double e = .25;
            double gx = (DipAt(wx + e, wz) - DipAt(wx - e, wz)) / (2 * e), gz = (DipAt(wx, wz + e) - DipAt(wx, wz - e)) / (2 * e);
            double val = -(gx * -.75 + gz * .66), f = Math.Min(1.08, Math.Max(.92, 1 - .9 * val * (DipAmt > 0 ? 1 : 0)));
            return new[] { c[0] * f, c[1] * f, c[2] * (f > 1 ? f * .97 : f) };
        }

        // ---- the colour itself ----
        static double[] ColorProc(double wx, double wz)
        {
            int s = Seed;
            var w = RefWarp(wx, wz); var L = RefLook(w[0] - ShowX, w[1] - ShowZ); double vd = L[2];
            double nf = .6 * V(wx * .05, wz * .05, s + 51) + .4 * V(wx * .13 + 7, wz * .13 - 4, s + 52);
            var gr = RampG(Math.Min(1, Math.Max(0, (nf - .28) * 2.1)));
            if (vd > 0) gr = Mix(gr, C(L[3], L[4], L[5]), vd);
            double tone = (V(wx * .5 + 3.1, wz * .5 + 8.8, s + 3) - .5) * .30 + (V(wx * 1.6, wz * 1.6, s + 4) - .5) * .14;
            gr = tone < 0 ? Mix(gr, C(34, 62, 50), -tone * 1.3) : Mix(gr, C(168, 198, 96), tone * 1.1);
            double sandF = PathProc(wx, wz), sm0 = vd > 0 ? sandF * (1 - vd) + L[1] * vd : sandF;
            double sa = SStep(.38, .62, sm0 + (V(wx * 1.7, wz * 1.7, s + 47) - .5) * .3 + (V(wx * 4.2, wz * 4.2, s + 48) - .5) * .12);
            var sc = vd > 0 ? Mix(Sand, C(L[9], L[10], L[11]), vd * .7) : Sand;
            double sn = V(wx * .8, wz * .8, s + 49) - .5;
            sc = sn < 0 ? Mix(sc, SandOl, -sn * .9) : Mix(sc, C(196, 170, 112), sn * .6);
            var c = Mix(gr, sc, sa * .97);
            double soilR = L[0] * vd, sm = SStep(.4, .6, soilR + (V(wx * 1.8, wz * 1.8, s + 46) - .5) * .2 + (V(wx * 5.3, wz * 5.3, s + 50) - .5) * .07);
            if (sm > 0)
            {
                double n1 = V(wx * .38 + 11, wz * .38 - 5, s + 60), n2 = V(wx * .9 - 4, wz * .9 + 13, s + 61), n3 = V(wx * 2.4, wz * 2.4, s + 62);
                var so = C(L[6], L[7], L[8]);
                so = n1 < .5 ? Mix(so, SoilD, (.5 - n1) * 1.4) : Mix(so, SoilW, (n1 - .5) * 1.3);
                so = Mix(so, SoilO, SStep(.55, .8, n2) * .6);
                so = n3 < .5 ? Mix(so, C(72, 58, 42), (.5 - n3) * .5) : Mix(so, C(118, 100, 74), (n3 - .5) * .5);
                double edge = 1 - SStep(.55, .95, soilR);
                so = Mix(so, Olive, edge * .5 * (.5 + n2));
                c = Mix(c, so, sm);
                double ring = 1 - Math.Abs(2 * sm - 1); c = Mix(c, Moss, ring * .28);
            }
            return c;
        }

        /// <summary>
        /// Exact V13 vegetation masks used by the browser's dBlades layer.
        /// Returns soil and path coverage (0..1) plus the forest biome weight.
        /// Requires Init() with the same PLB/REFB bakes used by Color().
        /// </summary>
        public static void VegetationSample(double wx, double wz, out double soil, out double path, out double forestWeight)
        {
            // Vegetation can be queried by renderers before the bake TextAssets are restored.
            // Keep those queries procedural until the authored masks are available.
            if (!ready)
            {
                soil = DirtAt(wx, wz);
                path = PathProc(wx, wz);
                forestWeight = ForestWeight(wx, wz);
                return;
            }
            soil = DirtAt(wx, wz);
            forestWeight = ForestWeight(wx, wz);
            var p = PlateAt(wx - ShowX, wz - ShowZ);
            double valid = p[3];
            if (valid <= 0) path = PathProc(wx, wz);
            else
            {
                double sd = p[0] - p[1];
                double pl = Math.Max(p[5], SStep(2, 12, sd) * (1 - SStep(.15, .45, p[4])) * SStep(90, 115, p[0]));
                double e = (V(wx * .9 + 5, wz * .9 - 3, Seed + 89) - .5) * .55
                    + (V(wx * 2.6, wz * 2.6, Seed + 90) - .5) * .42
                    + (V(wx * 7.2, wz * 7.2, Seed + 91) - .5) * .2;
                double q = PathBite(wx, wz, SStep(.22, .78, pl + e + .1));
                path = valid >= 1 ? q : q * valid + PathProc(wx, wz) * (1 - valid);
            }
        }


        struct FastRefLook
        {
            public double soil, sand, valid;
            public GroundRgb grass, soilColour, sandColour;
        }

        static GroundRgb RgbFast(double r,double g,double b) { return new GroundRgb(r,g,b); }
        static GroundRgb RgbFast(double[] c) { return new GroundRgb(c[0],c[1],c[2]); }
        static GroundRgb MixFast(GroundRgb a,GroundRgb b,double t)
        {
            return new GroundRgb(a.r+(b.r-a.r)*t,a.g+(b.g-a.g)*t,a.b+(b.b-a.b)*t);
        }

        static void RefWarpFast(double wx,double wz,out double x,out double z)
        {
            int s=Seed;
            x=wx+(V(wx*.33+5.1,wz*.33-9.7,s+41)-.5)+(V(wx*1.3,wz*1.3,s+42)-.5)*.35;
            z=wz+(V(wx*.33-3.3,wz*.33+6.2,s+43)-.5)+(V(wx*1.3+9,wz*1.3,s+45)-.5)*.35;
        }

        static FastRefLook RefLookFast(double rx,double rz)
        {
            FastRefLook o=default(FastRefLook);
            double u=(rx-rX0)/rCs,v=(rz-rZ0)/rCs;
            if(u<1||v<1||u>rW-1||v>rH-1)return o;
            o.soil=Bl(rSoil,rW,rH,1,0,u,v)/255;
            o.sand=Bl(rSand,rW,rH,1,0,u,v)/255;
            o.valid=Bl(rValid,rW,rH,1,0,u,v)/255;
            double u2=u/2,v2=v/2;
            o.grass=new GroundRgb(Bl(rGr,72,50,3,0,u2,v2),Bl(rGr,72,50,3,1,u2,v2),Bl(rGr,72,50,3,2,u2,v2));
            o.soilColour=new GroundRgb(Bl(rSo,72,50,3,0,u2,v2),Bl(rSo,72,50,3,1,u2,v2),Bl(rSo,72,50,3,2,u2,v2));
            o.sandColour=new GroundRgb(Bl(rSa,72,50,3,0,u2,v2),Bl(rSa,72,50,3,1,u2,v2),Bl(rSa,72,50,3,2,u2,v2));
            return o;
        }

        static GroundRgb PlateAtFast(double rx,double rz,out double valid,out double soil,out double path)
        {
            double u=(rx-plX0)/plCs,v=(rz-plZ0)/plCs;
            if(u<1||v<1||u>plW-1||v>plH-1)
            {valid=soil=path=0;return default(GroundRgb);}
            GroundRgb colour=new GroundRgb(
                Bl(plRgb,plW,plH,3,0,u,v),
                Bl(plRgb,plW,plH,3,1,u,v),
                Bl(plRgb,plW,plH,3,2,u,v));
            valid=Bl(plValid,plW,plH,1,0,u,v)/255;
            soil=Bl(plSoil,plW,plH,1,0,u,v)/255;
            path=Bl(plPath,plW,plH,1,0,u,v)/255;
            return colour;
        }

        static GroundRgb RampGFast(double t)
        {
            if(t<=.22)return MixFast(RgbFast(Dg),RgbFast(G1),t/.22);
            if(t<=.42)return MixFast(RgbFast(G1),RgbFast(G2),(t-.22)/.20);
            if(t<=.60)return MixFast(RgbFast(G2),RgbFast(G3),(t-.42)/.18);
            if(t<=.80)return MixFast(RgbFast(G3),RgbFast(G4),(t-.60)/.20);
            if(t<=1.0)return MixFast(RgbFast(G4),RgbFast(G5),(t-.80)/.20);
            return RgbFast(G5);
        }

        // Browser WebPreview/index.html: meadowCol(), shadeRange() and shadeAt().
        // The percentile sample stream is intentionally fixed at mulb(5), while the
        // sampled colour field still follows PG.seed, just like the browser.
        static int propShadeRangeSeed = int.MinValue;
        static double propShadeDark, propShadeLight, propShadeHigh;

        static double MulberryNext(ref uint state)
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

        public static GroundRgb SampleMeadowColor(double wx, double wz)
        {
            // The authored meadow reference is optional during scene/domain startup.
            // Use the procedural colour field until the bake data has been restored.
            if (!ready) return RawLegacyColorFast(wx, wz);
            double warpedX, warpedZ;
            RefWarpFast(wx, wz, out warpedX, out warpedZ);
            FastRefLook look = RefLookFast(warpedX - ShowX, warpedZ - ShowZ);
            int seed = Seed;
            double nf = .6 * V(wx * .05, wz * .05, seed + 51)
                + .4 * V(wx * .13 + 7, wz * .13 - 4, seed + 52);
            GroundRgb grass = RampGFast(Math.Min(1, Math.Max(0, (nf - .28) * 2.1)));
            if (look.valid > 0) grass = MixFast(grass, look.grass, look.valid);
            double tone = (V(wx * .5 + 3.1, wz * .5 + 8.8, seed + 3) - .5) * .30
                + (V(wx * 1.6, wz * 1.6, seed + 4) - .5) * .14;
            return tone < 0
                ? MixFast(grass, RgbFast(34, 62, 50), -tone * 1.3)
                : MixFast(grass, RgbFast(168, 198, 96), tone * 1.1);
        }

        static void EnsurePropShadeRange()
        {
            if (propShadeRangeSeed == Seed) return;
            var luminance = new double[2500];
            uint randomState = 5u;
            for (int i = 0; i < luminance.Length; i++)
            {
                double x = ShowX + (MulberryNext(ref randomState) - .5) * 34;
                double z = ShowZ + (MulberryNext(ref randomState) - .5) * 34;
                GroundRgb colour = SampleMeadowColor(x, z);
                luminance[i] = colour.r * .3 + colour.g * .59 + colour.b * .11;
            }
            Array.Sort(luminance);
            propShadeDark = luminance[(int)(luminance.Length * .04)];
            propShadeLight = luminance[(int)(luminance.Length * .70)];
            propShadeHigh = luminance[(int)(luminance.Length * .97)];
            propShadeRangeSeed = Seed;
        }

        // Returns the browser's shadeAt() result, gated by the actual ground's
        // green-vs-red channel just as shadedSprite() does. Soil and sand are not shaded.
        public static double PropGroundShade(double wx, double wz)
        {
            if (LookPreset != 0) return 0;
            // WebPreview marks each prop with nb = forestW(x,z) < .5 and
            // shadedSprite() skips those sprites entirely. The RGB gate below
            // alone is insufficient: ice and some non-forest biomes are green
            // enough to pass it, which incorrectly paints meadow lighting onto
            // snow/desert/mushroom/cave props.
            if (ForestWeight(wx, wz) < .5) return 0;
            EnsurePropShadeRange();
            GroundRgb meadow = SampleMeadowColor(wx, wz);
            double lum = meadow.r * .3 + meadow.g * .59 + meadow.b * .11;
            double shade = lum < propShadeLight
                ? -Math.Min(1, (propShadeLight - lum) / Math.Max(1e-9, propShadeLight - propShadeDark))
                : Math.Min(1, (lum - propShadeLight) / Math.Max(1e-9, propShadeHigh - propShadeLight));
            GroundRgb ground = SampleColor(wx, wz);
            return Math.Max(-1, shade * SStep(4, 26, ground.g - ground.r));
        }

        static double RefSoilAtFast(double wx,double wz)
        {
            double valid,soil,path;
            PlateAtFast(wx-ShowX,wz-ShowZ,out valid,out soil,out path);
            if(valid>.999)return SStep(.3,.7,soil+(V(wx*1.8,wz*1.8,Seed+46)-.5)*.14);
            double x,z;
            RefWarpFast(wx,wz,out x,out z);
            FastRefLook look=RefLookFast(x-ShowX,z-ShowZ);
            return SStep(.4,.6,look.soil*look.valid+(V(wx*1.8,wz*1.8,Seed+46)-.5)*.2);
        }

        static double DirtAtFast(double wx,double wz)
        {
            // RefSoilAtFast reads the bake arrays; only use it after a complete Init().
            if(LookPreset==0 && HasBakeArrays)return RefSoilAtFast(wx,wz);
            int seed=Seed;
            double n=.7*V(wx*.17+61,wz*.17-23,seed+11)
                +.3*V(wx*.6,wz*.6,seed+12)
                +(V(wx*2.6,wz*2.6,seed+13)-.5)*.14;
            return SStep(.56,.76,n)*Math.Min(1,DirtAmount);
        }

        static GroundRgb ColorProcFast(double wx,double wz)
        {
            int s=Seed;
            double warpedX,warpedZ;
            RefWarpFast(wx,wz,out warpedX,out warpedZ);
            FastRefLook L=RefLookFast(warpedX-ShowX,warpedZ-ShowZ);
            double vd=L.valid;
            double nf=.6*V(wx*.05,wz*.05,s+51)+.4*V(wx*.13+7,wz*.13-4,s+52);
            GroundRgb gr=RampGFast(Math.Min(1,Math.Max(0,(nf-.28)*2.1)));
            if(vd>0)gr=MixFast(gr,L.grass,vd);
            double tone=(V(wx*.5+3.1,wz*.5+8.8,s+3)-.5)*.30+(V(wx*1.6,wz*1.6,s+4)-.5)*.14;
            gr=tone<0?MixFast(gr,RgbFast(34,62,50),-tone*1.3):MixFast(gr,RgbFast(168,198,96),tone*1.1);

            double sandF=PathProc(wx,wz),sm0=vd>0?sandF*(1-vd)+L.sand*vd:sandF;
            double sa=SStep(.38,.62,sm0+(V(wx*1.7,wz*1.7,s+47)-.5)*.3+(V(wx*4.2,wz*4.2,s+48)-.5)*.12);
            GroundRgb sc=vd>0?MixFast(RgbFast(Sand),L.sandColour,vd*.7):RgbFast(Sand);
            double sn=V(wx*.8,wz*.8,s+49)-.5;
            sc=sn<0?MixFast(sc,RgbFast(SandOl),-sn*.9):MixFast(sc,RgbFast(196,170,112),sn*.6);
            GroundRgb c=MixFast(gr,sc,sa*.97);

            double soilR=L.soil*vd;
            double sm=SStep(.4,.6,soilR+(V(wx*1.8,wz*1.8,s+46)-.5)*.2+(V(wx*5.3,wz*5.3,s+50)-.5)*.07);
            if(sm>0)
            {
                double n1=V(wx*.38+11,wz*.38-5,s+60),n2=V(wx*.9-4,wz*.9+13,s+61),n3=V(wx*2.4,wz*2.4,s+62);
                GroundRgb so=L.soilColour;
                so=n1<.5?MixFast(so,RgbFast(SoilD),(.5-n1)*1.4):MixFast(so,RgbFast(SoilW),(n1-.5)*1.3);
                so=MixFast(so,RgbFast(SoilO),SStep(.55,.8,n2)*.6);
                so=n3<.5?MixFast(so,RgbFast(72,58,42),(.5-n3)*.5):MixFast(so,RgbFast(118,100,74),(n3-.5)*.5);
                double edge=1-SStep(.55,.95,soilR);
                so=MixFast(so,RgbFast(Olive),edge*.5*(.5+n2));
                c=MixFast(c,so,sm);
                double ring=1-Math.Abs(2*sm-1);
                c=MixFast(c,RgbFast(Moss),ring*.28);
            }
            return c;
        }

        static GroundRgb HillshadeFast(GroundRgb c,double wx,double wz)
        {
            if(!DipOn||DipAmt<=0)return c;
            const double e=.25;
            double gx=(DipAt(wx+e,wz)-DipAt(wx-e,wz))/(2*e);
            double gz=(DipAt(wx,wz+e)-DipAt(wx,wz-e))/(2*e);
            double val=-(gx*-.75+gz*.66);
            double factor=Math.Min(1.08,Math.Max(.92,1-.9*val*(DipAmt>0?1:0)));
            return new GroundRgb(c.r*factor,c.g*factor,c.b*(factor>1?factor*.97:factor));
        }

        static GroundRgb RawLegacyColorFast(double wx,double wz)
        {
            double g=ZoneGreen(wx,wz);
            GroundRgb baseColour=MixFast(RgbFast(LegacyO),RgbFast(LegacyG),g);
            double tone=(V(wx*.2+3.3,wz*.2+8.8,Seed+3)-.5)*.22
                +(V(wx*.65,wz*.65,Seed+4)-.5)*.07
                +(V(wx*.07-5,wz*.07+2,Seed+7)-.5)*.26;
            return tone<0
                ?MixFast(baseColour,MixFast(RgbFast(LegacyOd),RgbFast(LegacyGd),g),-tone*1.4)
                :MixFast(baseColour,MixFast(RgbFast(LegacyOl),RgbFast(LegacyGl),g),tone*1.1);
        }

        static GroundRgb LegacyGroundColorFast(double wx,double wz)
        {
            GroundRgb c=MixFast(RawLegacyColorFast(wx,wz),RgbFast(LegacyD),DirtAtFast(wx,wz)*.7);
            double dx=wx-ShowX,dz=wz-ShowZ;
            if(dx*dx+dz*dz>(7.2+2)*(7.2+2))return c;
            double n=(V(wx*.9,wz*.9,31)-.5)*1.6;
            double d=Math.Sqrt(dx*.85*dx*.85+dz*1.15*dz*1.15)+n;
            double w=1-SStep(7.2-2.6,7.2,d);
            double ring=SStep(7.2-1,7.2,d)*(1-SStep(7.2,7.2+1.2,d));
            return MixFast(MixFast(c,RgbFast(86,64,92),w*.8),RgbFast(LegacyD),ring*.55);
        }

        /// <summary>Allocation-free counterpart of the original array-based forest colour function.</summary>
        public static GroundRgb SampleColor(double wx,double wz)
        {
            // Pre-init calls are covered by Tools/parity/GroundParity.cs because the
            // Unity editor can sample the map before scene bake assets are restored.
            // Map preview can begin painting before its serialized bake TextAssets have
            // been restored (notably during Unity scene/domain reload). Keep the map
            // renderable with the procedural forest palette until Init supplies the
            // authored plate/reference data; never let a missing optional bake crash
            // the paint coroutine.
            if(!ready)return LegacyGroundColorFast(wx,wz);
            if(LookPreset!=0)return LegacyGroundColorFast(wx,wz);
            GroundRgb c0=ColorProcFast(wx,wz);
            double valid,soil,path;
            GroundRgb plate=PlateAtFast(wx-ShowX,wz-ShowZ,out valid,out soil,out path);
            if(valid<=0)return HillshadeFast(c0,wx,wz);
            GroundRgb c=plate;
            double n1=V(wx*.45+3.3,wz*.45-7.1,Seed+71)-.5;
            double n2=V(wx*1.5-2,wz*1.5+5,Seed+72)-.5;
            if(soil>.2)
            {
                double k=soil*(n1*26+n2*12);
                c=RgbFast(c.r+k*1.0,c.g+k*.85,c.b+k*.6);
            }
            else
            {
                double n3=V(wx*3.4+1.7,wz*3.4-4.2,Seed+73)-.5;
                double n4=V(wx*7.5-5,wz*7.5+2,Seed+74)-.5;
                double k=n1*10+n2*8+n3*15+n4*9;
                c=RgbFast(c.r+k*.7,c.g+k,c.b+k*.45);
            }
            return HillshadeFast(valid>=1?c:MixFast(c0,c,valid),wx,wz);
        }

        /// <summary>Forest ground colour (RGB 0..255, unclamped). Uses the allocation-free sampler.</summary>
        public static double[] Color(double wx, double wz)
        {
            return SampleColor(wx,wz).ToArray();
        }

    }
}
