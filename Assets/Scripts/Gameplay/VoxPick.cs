using System;

namespace TiltedKnight.Gameplay
{
    /// <summary>
    /// Ray picking for the crumble tool. The JS picks by testing the mouse against the projected polygons it drew last frame (hits[]);
    /// Unity has no such list, so the same question is answered analytically: the nearest thing along the mouse ray among the
    /// standing pixels of crumbled walls, the box of an intact wall, debris cubes and turrets.
    /// No UnityEngine dependency, so it is unit-testable outside the editor.
    /// </summary>
    public static class VoxPick
    {
        /// <summary>Slab test of a ray against an axis-aligned box. t0 = entry distance (clamped to 0), t1 = exit distance.</summary>
        public static bool RayBox(double ox, double oy, double oz, double dx, double dy, double dz,
                                  double x0, double y0, double z0, double x1, double y1, double z1, out double t0, out double t1)
        {
            t0 = 0; t1 = double.MaxValue;
            if (!Slab(ox, dx, x0, x1, ref t0, ref t1)) return false;
            if (!Slab(oy, dy, y0, y1, ref t0, ref t1)) return false;
            if (!Slab(oz, dz, z0, z1, ref t0, ref t1)) return false;
            return t1 >= t0;
        }

        static bool Slab(double o, double d, double lo, double hi, ref double t0, ref double t1)
        {
            if (Math.Abs(d) < 1e-12) return o >= lo && o <= hi;
            double a = (lo - o) / d, b = (hi - o) / d;
            if (a > b) { double s = a; a = b; b = s; }
            if (a > t0) t0 = a;
            if (b < t1) t1 = b;
            return t0 <= t1;
        }

        /// <summary>First standing pixel of a crumbled body along the ray (3D grid walk). index = x + nx*(y + ny*z), the JS vox index.</summary>
        public static bool RayVox(Wall w, double ox, double oy, double oz, double dx, double dy, double dz, out int index, out double t)
        {
            index = -1; t = 0; var v = w.vox; if (v == null) return false;
            double t0, t1;
            if (!RayBox(ox, oy, oz, dx, dy, dz, w.x, 0, w.z, w.x + v.nx / (double)v.k, v.ny / (double)v.k, w.z + v.nz / (double)v.k, out t0, out t1)) return false;
            double k = v.k, e = 1e-7;
            // grid-space start point just inside the box
            double px = (ox + dx * (t0 + e) - w.x) * k, py = (oy + dy * (t0 + e)) * k, pz = (oz + dz * (t0 + e) - w.z) * k;
            int ix = Clamp((int)Math.Floor(px), v.nx - 1), iy = Clamp((int)Math.Floor(py), v.ny - 1), iz = Clamp((int)Math.Floor(pz), v.nz - 1);
            int sx = dx > 0 ? 1 : -1, sy = dy > 0 ? 1 : -1, sz = dz > 0 ? 1 : -1;
            // distance (in ray parameter) to the next grid plane on each axis, and between planes
            double tx = NextT(ox, dx, w.x, k, ix, sx), ty = NextT(oy, dy, 0, k, iy, sy), tz = NextT(oz, dz, w.z, k, iz, sz);
            double ddx = Math.Abs(dx) < 1e-12 ? double.MaxValue : 1.0 / (k * Math.Abs(dx));
            double ddy = Math.Abs(dy) < 1e-12 ? double.MaxValue : 1.0 / (k * Math.Abs(dy));
            double ddz = Math.Abs(dz) < 1e-12 ? double.MaxValue : 1.0 / (k * Math.Abs(dz));
            double cur = t0;
            int guard = v.nx + v.ny + v.nz + 8;
            while (guard-- > 0)
            {
                if (ix < 0 || iy < 0 || iz < 0 || ix >= v.nx || iy >= v.ny || iz >= v.nz) return false;
                int i = ix + v.nx * (iy + v.ny * iz);
                if (v.alive[i] != 0) { index = i; t = cur; return true; }
                if (tx <= ty && tx <= tz) { cur = tx; tx += ddx; ix += sx; }
                else if (ty <= tz) { cur = ty; ty += ddy; iy += sy; }
                else { cur = tz; tz += ddz; iz += sz; }
            }
            return false;
        }

        static int Clamp(int v, int hi) { return v < 0 ? 0 : (v > hi ? hi : v); }

        // ray parameter at which the ray crosses the far side of cell `i` on one axis
        static double NextT(double o, double d, double origin, double k, int i, int s)
        {
            if (Math.Abs(d) < 1e-12) return double.MaxValue;
            double plane = origin + (s > 0 ? i + 1 : i) / k;
            return (plane - o) / d;
        }

        /// <summary>Ray against a debris cube (centre d.x/y/z, edge d.s).</summary>
        public static bool RayDebris(Debris d, double ox, double oy, double oz, double dx, double dy, double dz, out double t)
        {
            double h = d.s / 2, t1;
            return RayBox(ox, oy, oz, dx, dy, dz, d.x - h, d.y - h, d.z - h, d.x + h, d.y + h, d.z + h, out t, out t1);
        }
    }
}