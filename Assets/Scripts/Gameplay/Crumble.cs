using System;
using System.Collections.Generic;

namespace TiltedKnight.Gameplay
{
    /// <summary>Pixel (voxel) body of a hit wall. Mirrors the JS vox object. bx/by/bz are Float32 in the JS, so they are float[] here.</summary>
    public class Vox
    {
        public int k, nx, ny, nz, rev; public bool dirty;   // rev: bumped whenever a pixel dies or recolours, so the renderer knows when to rebuild its mesh
        public byte[] hot, alive; public float[] bx, by, bz, j; public int[] cs; // cs: 3 packed colours (front, side, top) per pixel
    }

    public class Debris
    {
        public double x, y, z, vx, vy, vz, s; public int cF, cS, cT; public int own; public bool sl; public double t, e, mu, drag; public bool on, sup; public int i;
    }

    /// <summary>Port of the crumble physics block of WebPreview/index.html: voxelize, bonds, stress, settle, strike, debris physics.</summary>
    public partial class GameWorld
    {
        // PH settings (sub, tough, power, grav, rest, fric)
        public double PH_sub = 4, PH_tough = 1, PH_power = 1.6, PH_grav = 16, PH_rest = 0.28, PH_fric = 0.7;
        public List<Debris> debris = new List<Debris>();
        public const int MAXDEB = 4000;
        public Func<double> Rnd = new Random().NextDouble;
        bool wakeReq; double sT;
        // IMP
        bool impOn; double impX, impY, impZ, impR, impPw, impVx, impVy, impVz;

        public static Func<double> Mulberry32(uint a)
        {
            return () => { unchecked { a += 0x6D2B79F5u; uint t = (a ^ (a >> 15)) * (1u | a); t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t; return ((t ^ (t >> 14))) / 4294967296.0; } };
        }
        static double Hyp(double a, double b, double c) => Math.Sqrt(a * a + b * b + c * c);
        static int Round(double v) => (int)Math.Floor(v + 0.5); // JS Math.round

        static int Shade(string hex, double f)
        {
            int n = Convert.ToInt32(hex.Substring(1), 16);
            int r = Math.Min(255, Round((n >> 16) * f)), g = Math.Min(255, Round(((n >> 8) & 255) * f)), b = Math.Min(255, Round((n & 255) * f));
            return (r << 16) | (g << 8) | b;
        }
        void ShadeSet(string col, double j, out int front, out int side, out int top) { front = Shade(col, .8 * j); side = Shade(col, .6 * j); top = Shade(col, j); }

        public void Wake() { wakeReq = true; }
        public void Recolor(Wall w)
        {
            if (w.parts != null) { foreach (var q in w.parts) { q.col = Tint(w.col, q.f); RecolorOne(q); } } else RecolorOne(w);
        }
        void RecolorOne(Wall w)
        {
            if (w.vox == null) return; var v = w.vox; v.rev++;
            for (int i = 0; i < v.j.Length; i++) { ShadeSet(w.col, v.j[i], out v.cs[i * 3], out v.cs[i * 3 + 1], out v.cs[i * 3 + 2]); }
        }

        public void Voxelize(Wall w)
        {
            int k = w.k != 0 ? w.k : (int)PH_sub, nx = (int)(w.w * k), ny = (int)(w.h * k), nz = (int)(w.d * k), n = nx * ny * nz;
            var v = new Vox { k = k, nx = nx, ny = ny, nz = nz, hot = new byte[n], alive = new byte[n], bx = new float[n], by = new float[n], bz = new float[n], cs = new int[n * 3], j = new float[n] };
            for (int i = 0; i < n; i++) v.alive[i] = 1;
            for (int iz = 0; iz < nz; iz++) for (int iy = 0; iy < ny; iy++) for (int ix = 0; ix < nx; ix++)
            {
                int i = ix + nx * (iy + ny * iz);
                v.bx[i] = ix < nx - 1 ? (float)(.8 + .4 * Rnd()) : 0; v.by[i] = iy < ny - 1 ? (float)(.8 + .4 * Rnd()) : 0; v.bz[i] = iz < nz - 1 ? (float)(.8 + .4 * Rnd()) : 0;
                v.j[i] = 1; ShadeSet(w.col, 1, out v.cs[i * 3], out v.cs[i * 3 + 1], out v.cs[i * 3 + 2]);
            }
            w.vox = v;
        }

        void FreeCube(Wall w, int i)
        {
            var v = w.vox; int nx = v.nx, k = v.k, ix = i % nx, iy = (i / nx) % v.ny, iz = i / (nx * v.ny);
            v.alive[i] = 0; v.rev++; double x = w.x + (ix + .5) / k, y = (iy + .5) / k, z = w.z + (iz + .5) / k, vx = 0, vy = 0, vz = 0;
            if (impOn)
            {
                double dx = x - impX, dy = y - impY, dz = z - impZ, d = Hyp(dx, dy, dz);
                if (d < impR)
                {
                    double f = 1 - d / impR, sp = Math.Min(11, impPw * f * 8 * (.6 + .8 * Rnd()));
                    double rx = d > 1e-4 ? dx / d : 0, ry = d > 1e-4 ? dy / d : 1, rz = d > 1e-4 ? dz / d : 0;
                    double ax = .45 * rx + .9 * impVx, ay = .45 * ry + .9 * impVy, az = .45 * rz + .9 * impVz, l = Hyp(ax, ay, az); if (l == 0) l = 1;
                    vx = ax / l * sp; vy = ay / l * sp + 1.5 * f; vz = az / l * sp;
                }
            }
            var db = new Debris { x = x, y = y, z = z, vx = vx, vy = vy, vz = vz, s = 1.0 / k, cF = v.cs[i * 3], cS = v.cs[i * 3 + 1], cT = v.cs[i * 3 + 2], own = w.id, sl = false, t = 0 };
            db.e = PH_rest * (.5 + Rnd()); db.mu = PH_fric * (.7 + .6 * Rnd()); db.drag = .08 + .16 * Rnd();
            debris.Add(db); Wake();
        }

        int NBonds(Vox v, int i)
        {
            int nx = v.nx, ny = v.ny, st = nx * ny, ix = i % nx, iy = (i / nx) % ny, iz = i / st, c = 0;
            if (v.bx[i] > 0 && v.alive[i + 1] != 0) c++; if (ix > 0 && v.bx[i - 1] > 0 && v.alive[i - 1] != 0) c++;
            if (v.by[i] > 0 && v.alive[i + nx] != 0) c++; if (iy > 0 && v.by[i - nx] > 0 && v.alive[i - nx] != 0) c++;
            if (v.bz[i] > 0 && v.alive[i + st] != 0) c++; if (iz > 0 && v.bz[i - st] > 0 && v.alive[i - st] != 0) c++;
            return c;
        }

        public void DoWake()
        {
            if (!wakeReq) return; wakeReq = false;
            foreach (var d in debris) if (d.sl && d.y - d.s / 2 > -DepthAt((int)Math.Floor(d.x), (int)Math.Floor(d.z)) + .02) { d.sl = false; d.t = 0; }
        }

        bool Stress(Wall w)
        {
            var v = w.vox; int nx = v.nx, ny = v.ny, nz = v.nz, k = v.k, st = nx * ny, n = v.alive.Length;
            var alive = v.alive; var bx = v.bx; var by = v.by; var bz = v.bz;
            var cost = new int[n]; for (int i = 0; i < n; i++) cost[i] = 1000000000;
            var q = new List<int>();
            for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++) { int i = ix + st * iz; if (alive[i] != 0) { cost[i] = 0; q.Add(i); } }
            for (int c = 0; q.Count > 0; c++)
            {
                var next = new List<int>();
                for (int h = 0; h < q.Count; h++)
                {
                    int i = q[h]; if (cost[i] != c) continue; int ix = i % nx, iy = (i / nx) % ny, iz = i / st;
                    Action<int, bool> go = (j, up) => { int nc = c + (up ? 0 : 1); if (alive[j] != 0 && nc < cost[j]) { cost[j] = nc; if (up) q.Add(j); else next.Add(j); } };
                    if (by[i] > 0) go(i + nx, true); if (iy > 0 && by[i - nx] > 0) go(i - nx, false); if (bx[i] > 0) go(i + 1, false); if (ix > 0 && bx[i - 1] > 0) go(i - 1, false);
                    if (bz[i] > 0) go(i + st, false); if (iz > 0 && bz[i - st] > 0) go(i - st, false);
                }
                q = next;
            }
            int span = Math.Max(1, Round(1.6 * k * PH_tough * (w.str != 0 ? w.str : 1)));
            var over = new List<int>();
            for (int i = 0; i < n; i++) if (alive[i] != 0 && cost[i] > span) over.Add(i);
            if (over.Count > 0)
            {
                // JS Array.sort is stable: descending by cost, ties keep index order
                var idx = new List<int>(over); var ord = new int[idx.Count]; for (int a = 0; a < ord.Length; a++) ord[a] = a;
                var sorted = StableSort(over, (a, b) => cost[b].CompareTo(cost[a]));
                int take = (int)Math.Ceiling(over.Count * .35);
                for (int a = 0; a < take; a++) FreeCube(w, sorted[a]);
                return true;
            }
            double cap = Math.Max(w.h, 4) * 2.5 * k * PH_tough * (w.str != 0 ? w.str : 1), above = 0;
            var count = new int[ny];
            for (int i = 0; i < n; i++) if (alive[i] != 0) count[(i / nx) % ny]++;
            for (int y = ny - 1; y > 0; y--)
            {
                above += count[y]; if (above == 0) continue; var sup = new List<int>();
                for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++) { int i = ix + nx * (y + ny * iz); if (alive[i] != 0 && alive[i - nx] != 0 && by[i - nx] > 0) sup.Add(i); }
                if (sup.Count > 0 && above / sup.Count > cap) { foreach (int i in sup) by[i - nx] = 0; return true; }
            }
            return false;
        }
        static List<int> StableSort(List<int> src, Comparison<int> cmp)
        {
            var arr = new List<KeyValuePair<int, int>>(); for (int i = 0; i < src.Count; i++) arr.Add(new KeyValuePair<int, int>(i, src[i]));
            arr.Sort((a, b) => { int c = cmp(a.Value, b.Value); return c != 0 ? c : a.Key.CompareTo(b.Key); });
            var r = new List<int>(); foreach (var p in arr) r.Add(p.Value); return r;
        }

        public void Collapse(double dt)
        {
            sT += dt; if (sT < .09) return; sT = 0;
            foreach (var w in All()) if (w.vox != null && w.vox.dirty) { if (Stress(w)) Settle(w); else w.vox.dirty = false; }
        }

        void Settle(Wall w)
        {
            var v = w.vox; int nx = v.nx, ny = v.ny, nz = v.nz, st = nx * ny; var alive = v.alive;
            var seen = new byte[alive.Length]; var stack = new List<int>();
            for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++) { int i = ix + st * iz; if (alive[i] != 0) { seen[i] = 1; stack.Add(i); } }
            Action<int> go = j => { if (alive[j] != 0 && seen[j] == 0) { seen[j] = 1; stack.Add(j); } };
            while (stack.Count > 0)
            {
                int i = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1); int ix = i % nx, iy = (i / nx) % ny, iz = i / st;
                if (v.bx[i] > 0) go(i + 1); if (ix > 0 && v.bx[i - 1] > 0) go(i - 1); if (v.by[i] > 0) go(i + nx); if (iy > 0 && v.by[i - nx] > 0) go(i - nx);
                if (v.bz[i] > 0) go(i + st); if (iz > 0 && v.bz[i - st] > 0) go(i - st);
            }
            for (int i = 0; i < alive.Length; i++) if (alive[i] != 0 && seen[i] == 0) FreeCube(w, i);
        }

        void BreakBonds(Wall w, double cx, double cy, double cz, double R, double pw)
        {
            var v = w.vox; int nx = v.nx, ny = v.ny, k = v.k, st = nx * ny; var alive = v.alive;
            double T = .55 * PH_tough * (w.str != 0 ? w.str : 1), off = .5 / k; var A = new[] { v.bx, v.by, v.bz }; var step = new[] { 1, nx, st };
            for (int i = 0; i < alive.Length; i++)
            {
                if (alive[i] == 0) continue; int ix = i % nx, iy = (i / nx) % ny, iz = i / st;
                double px = w.x + (ix + .5) / k, py = (iy + .5) / k, pz = w.z + (iz + .5) / k;
                if (Math.Abs(px - cx) > R + 1 || Math.Abs(py - cy) > R + 1 || Math.Abs(pz - cz) > R + 1) continue;
                if (Hyp(px - cx, py - cy, pz - cz) < R) v.hot[i] = 1;
                for (int a = 0; a < 3; a++)
                {
                    double b = A[a][i]; if (b <= 0 || alive[i + step[a]] == 0) continue;
                    double d = Hyp(px + (a == 0 ? off : 0) - cx, py + (a == 1 ? off : 0) - cy, pz + (a == 2 ? off : 0) - cz); if (d >= R) continue;
                    double f = 1 - d / R, e = pw * f * f * (.6 + .8 * Rnd());
                    if (e > b * T) A[a][i] = 0; else A[a][i] = (float)(b * (1 - .3 * f));
                }
            }
            for (int i = 0; i < alive.Length; i++) if (alive[i] != 0 && NBonds(v, i) == 0) FreeCube(w, i);
            Settle(w); v.dirty = true;
        }

        /// <summary>strike(): camPos is the camera eye (CWl.cp) used for the blow direction; pass dir (unit-ish) to override.</summary>
        public void Strike(double cx, double cy, double cz, double pw, double[] camPos, double R = -1, double[] dir = null)
        {
            if (R < 0) R = .7 + .6 * pw;
            double vx = cx - camPos[0], vy = cy - camPos[1], vz = cz - camPos[2], l = Hyp(vx, vy, vz); if (l == 0) l = 1;
            if (dir != null) { vx = dir[0] * l; vy = dir[1] * l; vz = dir[2] * l; }
            impOn = true; impX = cx; impY = cy; impZ = cz; impR = R; impPw = pw; impVx = vx / l; impVy = vy / l; impVz = vz / l;
            foreach (var w in All())
            {
                double dx = Math.Max(Math.Max(w.x - cx, 0), cx - (w.x + w.w)), dy = Math.Max(Math.Max(-cy, 0), cy - w.h), dz = Math.Max(Math.Max(w.z - cz, 0), cz - (w.z + w.d));
                if (Hyp(dx, dy, dz) > R) continue; if (w.vox == null) Voxelize(w); BreakBonds(w, cx, cy, cz, R, pw);
            }
            foreach (var d in debris)
            {
                double dx = d.x - cx, dy = d.y - cy, dz = d.z - cz, dd = Hyp(dx, dy, dz);
                if (dd < R) { double f = 1 - dd / R, sp = pw * f * 6, l2 = dd != 0 ? dd : 1; d.vx += dx / l2 * sp; d.vy += dy / l2 * sp + 2 * f; d.vz += dz / l2 * sp; d.sl = false; d.t = 0; }
            }
            impOn = false;
        }

        // ---- debris physics ----
        double OverlapTop(double px, double py, double pz, double hs)
        {
            double top = -1e9, e = 1e-4, x0 = px - hs + e, x1 = px + hs - e, y0 = py - hs + e, y1 = py + hs - e, z0 = pz - hs + e, z1 = pz + hs - e;
            foreach (var w in All())
            {
                if (x1 <= w.x || x0 >= w.x + w.w || z1 <= w.z || z0 >= w.z + w.d || y0 >= w.h || y1 <= 0) continue;
                if (w.vox == null) { top = Math.Max(top, w.h); continue; }
                var v = w.vox; int k = v.k, nx = v.nx, ny = v.ny, nz = v.nz;
                int ax = Math.Max(0, (int)Math.Floor((x0 - w.x) * k)), bxx = Math.Min(nx - 1, (int)Math.Floor((x1 - w.x) * k)), ay = Math.Max(0, (int)Math.Floor(y0 * k)), byy = Math.Min(ny - 1, (int)Math.Floor(y1 * k)),
                    az = Math.Max(0, (int)Math.Floor((z0 - w.z) * k)), bzz = Math.Min(nz - 1, (int)Math.Floor((z1 - w.z) * k));
                for (int iz = az; iz <= bzz; iz++) for (int iy = ay; iy <= byy; iy++) for (int ix = ax; ix <= bxx; ix++) if (v.alive[ix + nx * (iy + ny * iz)] != 0) top = Math.Max(top, (iy + 1.0) / k);
            }
            return top;
        }
        bool OkH(Debris d, double hs)
        {
            int cx = (int)Math.Floor(d.x), cz = (int)Math.Floor(d.z); if (!InMap(cx, cz)) return false;
            if (-DepthAt(cx, cz) > d.y - hs + .02) return false;
            return OverlapTop(d.x, d.y, d.z, hs) < -1e8;
        }
        void StepDebris(double dt)
        {
            foreach (var d in debris)
            {
                if (d.sl) continue;
                d.vy -= PH_grav * dt; double dr = 1 - d.drag * dt; d.vx *= dr; d.vz *= dr;
                double sp0 = Hyp(d.vx, d.vy, d.vz); if (sp0 > 13) { double f = 13 / sp0; d.vx *= f; d.vy *= f; d.vz *= f; }
                double hs = d.s / 2; bool ground = false;
                double ox = d.x; d.x += d.vx * dt; if (!OkH(d, hs)) { d.x = ox; d.vx *= -d.e; }
                double oz = d.z; d.z += d.vz * dt; if (!OkH(d, hs)) { d.z = oz; d.vz *= -d.e; }
                double oy = d.y; d.y += d.vy * dt;
                double top = OverlapTop(d.x, d.y, d.z, hs);
                if (top > -1e8) { if (d.vy <= 0 && oy - hs >= top - .05) { d.y = top + hs; d.vy = Math.Abs(d.vy) > 1.5 ? -d.vy * d.e : 0; ground = true; } else { d.y = oy; d.vy = 0; } }
                double gh = -DepthAt((int)Math.Floor(d.x), (int)Math.Floor(d.z));
                if (d.y - hs < gh) { d.y = gh + hs; d.vy = d.vy < 0 ? (Math.Abs(d.vy) > 1.5 ? -d.vy * d.e : 0) : d.vy; ground = true; }
                if (ground) { double f = Math.Max(0, 1 - d.mu * dt * 14); d.vx *= f; d.vz *= f; }
                d.on = ground; d.sup = false;
            }
            Pairs();
            foreach (var d in debris)
            {
                if (d.sl) continue;
                if (d.sup) { d.vx *= .8; d.vy *= .8; d.vz *= .8; }
                if ((d.on || d.sup) && Hyp(d.vx, d.vy, d.vz) < .6) { d.t += dt; if (d.t > .35) { d.sl = true; d.vx = d.vy = d.vz = 0; } } else d.t = Math.Max(0, d.t - dt);
            }
        }
        void TryMove(Debris p, double dx, double dy, double dz)
        {
            double x = p.x, y = p.y, z = p.z; p.x += dx; p.y += dy; p.z += dz;
            if (!InMap((int)Math.Floor(p.x), (int)Math.Floor(p.z)) || OverlapTop(p.x, p.y, p.z, p.s / 2) > -1e8) { p.x = x; p.y = y; p.z = z; }
        }
        static int CellKey(int a, int b, int c) { unchecked { return (int)((long)a * 73856093L) ^ (int)((long)b * 19349663L) ^ (int)((long)c * 83492791L); } }
        void Pairs()
        {
            double cs = .1; foreach (var d in debris) if (d.s > cs) cs = d.s;
            var map = new Dictionary<int, List<Debris>>();
            for (int n = 0; n < debris.Count; n++)
            {
                var d = debris[n]; d.i = n; int k = CellKey((int)Math.Floor(d.x / cs), (int)Math.Floor(d.y / cs), (int)Math.Floor(d.z / cs));
                if (!map.TryGetValue(k, out var a)) map[k] = a = new List<Debris>(); a.Add(d);
            }
            foreach (var d in debris)
            {
                int ix = (int)Math.Floor(d.x / cs), iy = (int)Math.Floor(d.y / cs), iz = (int)Math.Floor(d.z / cs);
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) for (int c = -1; c <= 1; c++)
                {
                    if (!map.TryGetValue(CellKey(ix + a, iy + b, iz + c), out var L)) continue;
                    foreach (var e in L)
                    {
                        if (e.i <= d.i) continue;
                        double rx = e.x - d.x, ry = e.y - d.y, rz = e.z - d.z, dist = Hyp(rx, ry, rz), md = (d.s + e.s) * .48; if (dist >= md) continue;
                        double nx = dist > 1e-6 ? rx / dist : 0, ny = dist > 1e-6 ? ry / dist : 1, nz = dist > 1e-6 ? rz / dist : 0, pen = md - dist;
                        if (ny < -.4) d.sup = true; if (ny > .4) e.sup = true;
                        int wd = d.sl ? 0 : 1, we = e.sl ? 0 : 1, tw = wd + we; if (tw == 0) continue;
                        if (wd != 0) TryMove(d, -nx * pen * wd / tw, -ny * pen * wd / tw, -nz * pen * wd / tw); if (we != 0) TryMove(e, nx * pen * we / tw, ny * pen * we / tw, nz * pen * we / tw);
                        double vn = (e.vx - d.vx) * nx + (e.vy - d.vy) * ny + (e.vz - d.vz) * nz;
                        if (vn < 0)
                        {
                            double j = -(1 + PH_rest * .5) * vn / tw;
                            if (wd != 0) { d.vx -= nx * j; d.vy -= ny * j; d.vz -= nz * j; } if (we != 0) { e.vx += nx * j; e.vy += ny * j; e.vz += nz * j; }
                            if (-vn > 1.2) { d.sl = false; e.sl = false; d.t = 0; e.t = 0; }
                        }
                    }
                }
            }
        }
        public void Physics(double dt)
        {
            if (debris.Count == 0) return; int n = 2; double h = Math.Min(dt, .05) / n;
            for (int s = 0; s < n; s++) StepDebris(h);
            if (debris.Count > MAXDEB) { int rem = debris.Count - MAXDEB; debris = debris.FindAll(d => { if (rem > 0 && d.sl) { rem--; return false; } return true; }); }
        }

        /// <summary>One frame of the web preview's loop that concerns walls and rubble: collapse(dt); doWake(); physics(dt).</summary>
        public void TickWalls(double dt) { Collapse(dt); DoWake(); Physics(dt); }

        /// <summary>hitAct() once the hit target is known. The Hit tool strikes a pixel of an already-crumbling wall, a piece of rubble, or (first hit) turns a whole wall into pixels.</summary>
        public void HitPixel(Wall w, int i, bool rightButton, double[] camPos)
        {
            double pw = PH_power * (rightButton ? 2.2 : 1); var v = w.vox; int k = v.k, ix = i % v.nx, iy = (i / v.nx) % v.ny, iz = i / (v.nx * v.ny);
            Strike(w.x + (ix + .5) / k, (iy + .5) / k, w.z + (iz + .5) / k, pw, camPos);
        }
        public void HitDebris(Debris d, bool rightButton, double[] camPos) { Strike(d.x, d.y, d.z, PH_power * (rightButton ? 2.2 : 1), camPos); }
        public void HitBox(Wall w) { if (w.vox == null) Voxelize(w); }
        public void ClearDebris() { debris.Clear(); }
    }
}
