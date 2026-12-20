using System;

namespace TiltedKnight.Core
{
    /// <summary>Port of the web preview's hash / vnoise / sstep (WebPreview/index.html). Same numbers, so the Unity map matches the preview.</summary>
    public static class Noise
    {
        public static double SStep(double a, double b, double x)
        {
            double t = Math.Min(1.0, Math.Max(0.0, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        public static double Hash(int ix, int iy, int s)
        {
            unchecked
            {
                uint h = (uint)ix * 374761393u + (uint)iy * 668265263u + (uint)s * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h = h ^ (h >> 16);
                return h / 4294967295.0;
            }
        }

        /// <summary>Hash used by the snow dabs (dabHash in biomes.js).</summary>
        public static double DabHash(int i, int j, int s)
        {
            unchecked
            {
                uint n = (uint)i * 374761393u + (uint)j * 668265263u + (uint)s * 1274126177u;
                n = (n ^ (n >> 13)) * 1274126177u;
                n ^= n >> 16;
                return n / 4294967296.0;
            }
        }

        public static double VNoise(double x, double y, int s)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            double tx = x - x0, ty = y - y0;
            tx = tx * tx * (3 - 2 * tx);
            ty = ty * ty * (3 - 2 * ty);
            double a = Hash(x0, y0, s), b = Hash(x0 + 1, y0, s), c = Hash(x0, y0 + 1, s), d = Hash(x0 + 1, y0 + 1, s);
            double ab = a + (b - a) * tx;
            return ab + ((c + (d - c) * tx) - ab) * ty;
        }
    }

    public struct Rgb
    {
        public double R, G, B;
        public Rgb(double r, double g, double b) { R = r; G = g; B = b; }
        public static Rgb Mix(Rgb a, Rgb b, double t) => new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    }
}
