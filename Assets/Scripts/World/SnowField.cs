using System;
using System.Collections.Generic;
using TiltedKnight.Core;

namespace TiltedKnight.World
{
    /// <summary>
    /// Snow painted with round brush dabs (port of dabsIn / snowH / snowSlab in WebPreview/assets/world/biomes.js).
    /// Each dab is a soft dome; dabs that touch merge. The thickness (Up) is the "own height" of the painted snow.
    /// </summary>
    public class SnowField
    {
        public double Up = 0.26;              // how tall the snow is, in tiles
        public int Seed = 11;                 // PG.seed in the preview
        public double X0 = -320, Z0 = -320;   // map origin (MAP origin in the preview)
        public const double Cell = 16;        // DAB_CELL

        /// <summary>1 = fully inside the ice biome. Dabs are only placed where this is ~1 around the whole dab. Default: everywhere.</summary>
        public Func<double, double, double> IceWeight = (x, z) => 1.0;

        class Dab { public double X, Z, R, St, Ca, Sa, W; }
        readonly Dictionary<long, List<Dab>> cache = new Dictionary<long, List<Dab>>();

        public void Clear() { cache.Clear(); }

        static long Key(int i, int j) { return ((long)i << 32) ^ (uint)j; }

        List<Dab> DabsIn(int ci, int cj)
        {
            long k = Key(ci, cj);
            if (cache.TryGetValue(k, out var L)) return L;
            L = new List<Dab>();
            for (int n = 0; n < 3; n++)
            {
                int s = Seed + n * 131;
                double r0 = Noise.DabHash(ci, cj, s + 1);
                if (r0 > (n == 0 ? .55 : n == 1 ? .3 : .12)) continue;
                double x = X0 + (ci + Noise.DabHash(ci, cj, s + 2)) * Cell;
                double z = Z0 + (cj + Noise.DabHash(ci, cj, s + 3)) * Cell;
                double r = 2.6 + Noise.DabHash(ci, cj, s + 4) * 4.6;
                double st = 1 + Noise.DabHash(ci, cj, s + 5) * .45;
                double an = Noise.DabHash(ci, cj, s + 6) * 6.283;
                bool ok = true;
                for (int q = 0; q < 5 && ok; q++)
                {
                    double a2 = q * 1.2566, rr = q > 0 ? r * st * 1.25 : 0;
                    if (IceWeight(x + Math.Cos(a2) * rr, z + Math.Sin(a2) * rr) < .97) ok = false;
                }
                if (ok) L.Add(new Dab { X = x, Z = z, R = r, St = st, Ca = Math.Cos(an), Sa = Math.Sin(an), W = Noise.DabHash(ci, cj, s + 7) * 40 });
            }
            cache[k] = L;
            return L;
        }

        /// <summary>0..1 height of the painted snow at a world position (1 = full height).</summary>
        public double H(double wx, double wz)
        {
            int ci = (int)Math.Floor((wx - X0) / Cell), cj = (int)Math.Floor((wz - Z0) / Cell);
            double keep = 1;
            for (int j = cj - 1; j <= cj + 1; j++)
                for (int i = ci - 1; i <= ci + 1; i++)
                {
                    var L = DabsIn(i, j);
                    for (int q = 0; q < L.Count; q++)
                    {
                        var d = L[q];
                        double dx = wx - d.X, dz = wz - d.Z;
                        double u = (dx * d.Ca + dz * d.Sa) / d.St, v = -dx * d.Sa + dz * d.Ca;
                        double dist = Math.Sqrt(u * u + v * v);
                        if (dist >= d.R * 1.4) continue;
                        dist *= 1 + (Noise.VNoise(wx * .13 + d.W, wz * .13 - d.W, Seed + 540) - .5) * .55
                                  + (Noise.VNoise(wx * .5 - d.W, wz * .5 + d.W, Seed + 541) - .5) * .16;   // lobed, wobbly outline
                        double tt = 1 - dist / d.R;
                        if (tt <= 0) continue;
                        double h = Noise.SStep(0, .5, tt) * (.88 + .12 * tt);
                        keep *= 1 - h;
                    }
                }
            return 1 - keep;
        }

        /// <summary>1 where snow lies, 0 on bare ice.</summary>
        public double Cover(double wx, double wz) { return Noise.SStep(0, .1, H(wx, wz)); }

        public enum SlabKind { None = 0, Top = 1, Side = 2, Shadow = 4 }
        public struct Slab { public SlabKind Kind; public double A, B, C, D; }

        /// <summary>The painted look of the snow slab (crisp outline, lit lip, front face, foot line, contact shadow).</summary>
        public Slab SlabAt(double wx, double wz)
        {
            double L = Up * 1.7, h0 = H(wx, wz), hb = H(wx, wz - L), hs = H(wx + .3, wz - L - .5);
            if (h0 <= .02 && hb <= .02 && hs <= .02) return default(Slab);
            double top = Noise.SStep(.07, .1, h0), bas = Noise.SStep(.07, .1, hb);
            if (top > .5)
            {
                double lip = 1 - Noise.SStep(.07, .1, H(wx - .13, wz - .13));
                double soft = 1 - Noise.SStep(.07, .1, H(wx + .22, wz + .22));
                return new Slab { Kind = SlabKind.Top, A = top, B = lip, C = soft, D = h0 };
            }
            if (bas > .02 && top < .98)
            {
                double foot = 1 - Noise.SStep(.07, .1, H(wx, wz - L - .12));
                return new Slab { Kind = SlabKind.Side, A = bas * (1 - top), B = foot, C = top, D = h0 };
            }
            double sh = Noise.SStep(.05, .3, hs) * (1 - bas);
            return sh > .01 ? new Slab { Kind = SlabKind.Shadow, A = sh } : default(Slab);
        }
    }
}
