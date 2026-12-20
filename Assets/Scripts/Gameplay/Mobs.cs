using System;
using System.Collections.Generic;
using System.Linq;

namespace TiltedKnight.Gameplay
{
    public class Anim { public string[] f; public double[] d; public double fps; public double len; }

    public class Mob
    {
        public double x, z, a, vx, vz, hp, max, wt, flash, face, born, sleepIn, wakeIn, cd, slot, pcd, ft;
        public string st, an; public bool f4;
    }
    public class Turret { public double x, z, a = -Math.PI / 2, cd, re, kick; public double[] aim; public Mob tgt; }
    public class Bullet { public double x, y, z, vx, vy, vz, s, life; public int cF, cS, cT; }

    /// <summary>Port of the slime mobs + turrets + bullets block of WebPreview/index.html (mob AI, generator, sleeper rule, turret targeting and fire).</summary>
    public partial class GameWorld
    {
        public const double TL = .8, BSP = 20; public const int MOB_CAP = 10;
        public double TU_rate = 15, TU_power = 2, TU_range = 16; public bool TU_on = true;
        public bool MB_on = true; public int MB_max = MOB_CAP; public double MB_every = 3, MB_hp = 40, MB_speed = 1, MB_run = 2.1, MB_r = .34, MB_h = .9, MB_aggro = 8, MB_reach = 1.15, MB_t = .5;
        public List<Turret> turrets = new List<Turret>(); public List<Bullet> bullets = new List<Bullet>(); public List<Mob> mobs = new List<Mob>();

        public static readonly Dictionary<string, Anim> AN = BuildAnims();
        static readonly Dictionary<string, string> ST_AN = new Dictionary<string, string> {
            { "idle", "idle" }, { "walk", "walk" }, { "chase", "run" }, { "attack", "attack" }, { "hurt", "hurt" }, { "dying", "die" }, { "fall1", "fall1" }, { "fall2", "fall2" },
            { "sleep", "sleep" }, { "wake", "wake" }, { "stretch", "stretch" }, { "frolic", "frolic" }, { "groom", "groom" } };
        static Dictionary<string, Anim> BuildAnims()
        {
            Func<string[], double[], double, Anim> A = (f, d, fps) => { var a = new Anim { f = f, d = d, fps = fps }; if (d != null) a.len = d.Sum(); return a; };
            var walk = new[] { "walk0", "walk1", "walk2", "walk3", "walk4" };
            return new Dictionary<string, Anim> {
                { "idle", A(new[] { "idle0", "idle1", "idle2", "idle3" }, null, 4) }, { "walk", A(walk, null, 8) }, { "run", A(walk, null, 13) },
                { "attack", A(new[] { "attack0", "attack1", "attack2", "attack3", "attack4" }, new[] { .14, .15, .16, .22, .16 }, 0) },
                { "hurt", A(new[] { "hurt0" }, new[] { .3 }, 0) }, { "die", A(new[] { "hurt1", "hurt2", "hurt3" }, new[] { .4, .5, 1.2 }, 0) },
                { "fall1", A(new[] { "fall10", "fall11", "fall12", "fall13", "fall14" }, new[] { .22, .22, .22, .3, .22 }, 0) },
                { "fall2", A(new[] { "fall20", "fall21", "fall22", "fall23", "fall24" }, new[] { .22, .24, .26, .3, .34 }, 0) },
                { "sleep", A(new[] { "sleep0", "sleep1", "sleep2" }, null, .8) }, { "wake", A(new[] { "sleep3", "sleep4" }, new[] { .55, .4 }, 0) },
                { "stretch", A(new[] { "stretch0", "stretch1", "stretch2", "stretch3", "stretch4" }, new[] { .3, .9, .45, .6, .35 }, 0) },
                { "frolic", A(new[] { "frolic0", "frolic1", "frolic2", "frolic3", "frolic4" }, new[] { .3, .2, .32, .26, .3 }, 0) },
                { "groom", A(new[] { "groomA0", "groomA1", "groomA2", "groomA3", "groomA4", "groomB0", "groomB1", "groomB2", "groomB3", "groomC0", "groomC1", "groomC2", "groomC3", "groomC4" },
                    new[] { .3, .3, .35, .4, .35, .3, .4, .4, .35, .3, .3, .35, .3, .35 }, 0) } };
        }

        static double H2(double a, double b) => Math.Sqrt(a * a + b * b);
        bool AnimDone(Mob m) { var A = AN[m.an]; return A.d != null && m.ft >= A.len; }
        public string AnimFrame(Mob m)
        {
            var A = AN[m.an];
            if (A.d != null) { double t = m.ft; int i = 0; while (i < A.d.Length - 1 && t >= A.d[i]) { t -= A.d[i]; i++; } return A.f[i]; }
            return A.f[(int)Math.Floor(m.ft * A.fps) % A.f.Length];
        }
        void MobSet(Mob m, string st, double t0 = 0) { m.f4 = false; m.st = st; m.an = ST_AN[st]; m.ft = t0; m.vx = m.vz = 0; }
        bool Asleep(Mob m) => m.hp > 0 && (m.st == "fall1" || m.st == "fall2" || m.st == "sleep");
        public List<Mob> LiveMobs() => mobs.Where(m => m.hp > 0).ToList();

        public bool AddTurret(int x, int z)
        {
            if (WallAt(x, z) || DepthAt(x, z) > 0 || turrets.Any(t => Math.Floor(t.x) == x && Math.Floor(t.z) == z)) return false;
            turrets.Add(new Turret { x = x + .5, z = z + .5 }); return true;
        }

        public bool SolidAt(double x, double y, double z)
        {
            foreach (var w in All())
            {
                if (x < w.x || x >= w.x + w.w || z < w.z || z >= w.z + w.d || y < 0 || y >= w.h) continue;
                var v = w.vox; if (v == null) return true;
                int ix = Math.Min(v.nx - 1, (int)Math.Floor((x - w.x) * v.k)), iy = (int)Math.Floor(y * v.k), iz = Math.Min(v.nz - 1, (int)Math.Floor((z - w.z) * v.k));
                if (v.alive[ix + v.nx * (iy + v.ny * iz)] != 0) return true;
            }
            return false;
        }

        bool MobCanStand(double x, double z, double r = -1)
        {
            if (r < 0) r = MB_r;
            var ws = All();
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            {
                double px = x + sx * r, pz = z + sz * r;
                if (Blocked((int)Math.Floor(px), (int)Math.Floor(pz))) return false;
                foreach (var w in ws) if (px > w.x && px < w.x + w.w && pz > w.z && pz < w.z + w.d && SolidCol(w, px, pz)) return false;
            }
            foreach (var t in turrets) if (Math.Abs(x - t.x) < .5 + r && Math.Abs(z - t.z) < .5 + r) return false;
            return true;
        }

        public Mob SpawnMob(bool asl)
        {
            if (LiveMobs().Count >= Math.Min(MOB_CAP, MB_max)) return null;
            for (int n = 0; n < 40; n++)
            {
                int pn = turrets.Count + 1, pi = (int)Math.Floor(Rnd() * pn);
                double ax = pi < turrets.Count ? turrets[pi].x : plX, az = pi < turrets.Count ? turrets[pi].z : plZ;
                double a = Rnd() * 6.2832, d = 5 + Rnd() * 11, x = ax + Math.Cos(a) * d, z = az + Math.Sin(a) * d;
                if (!MobCanStand(x, z) || H2(x - plX, z - plZ) < 3.5) continue;
                var m = new Mob { x = x, z = z, a = Rnd() * 6.2832, vx = 0, vz = 0, hp = MB_hp, max = MB_hp, wt = 1 + Rnd() * 2, flash = 0, face = Rnd() < .5 ? 1 : -1, born = 0, sleepIn = 20 + Rnd() * 30, wakeIn = 0, cd = 0, slot = Rnd() * 6.2832, pcd = Rnd() * 6 };
                MobSet(m, asl ? "sleep" : "idle", Rnd() * 3); if (asl) m.wakeIn = 25 + Rnd() * 35;
                mobs.Add(m); return m;
            }
            return null;
        }

        void KeepSleeper()
        {
            if (!MB_on) return; var live = LiveMobs(); if (live.Any(Asleep)) return;
            var calm = live.Where(m => (m.st == "idle" || m.st == "walk") && H2(m.x - plX, m.z - plZ) > 5).ToList();
            if (calm.Count > 0) MobSet(calm[(int)Math.Floor(Rnd() * calm.Count)], "fall1");
            else if (live.Count < Math.Min(MOB_CAP, MB_max)) SpawnMob(true);
        }

        public void HurtMob(Mob m, double dmg)
        {
            if (m.hp <= 0) return; m.hp -= dmg; m.flash = 1;
            if (m.hp <= 0) MobSet(m, "dying"); else if (Asleep(m)) MobSet(m, "wake"); else if (m.st != "wake") MobSet(m, "hurt");
            KeepSleeper();
        }
        public void TrimMobs()
        {
            int cap = Math.Min(MOB_CAP, MB_max);
            while (LiveMobs().Count > cap) { var live = LiveMobs(); var rev = Enumerable.Reverse(live).ToList(); var v = rev.FirstOrDefault(m => !Asleep(m)) ?? live[live.Count - 1]; mobs.Remove(v); }
        }
        void MoveMob(Mob m, double dt)
        {
            bool stuck = !MobCanStand(m.x, m.z);
            if (m.vx != 0) { double nx = m.x + m.vx * dt; if (stuck || MobCanStand(nx, m.z)) m.x = nx; else { m.vx = 0; if (m.st == "walk") m.wt = 0; } }
            if (m.vz != 0) { double nz = m.z + m.vz * dt; if (stuck || MobCanStand(m.x, nz)) m.z = nz; else { m.vz = 0; if (m.st == "walk") m.wt = 0; } }
        }

        void StepMob(Mob m, double dt)
        {
            m.flash = Math.Max(0, m.flash - dt * 5); m.born = Math.Min(1, m.born + dt * 2); m.ft += dt; m.cd -= dt; m.pcd -= dt;
            if (m.st == "stretch" || m.st == "frolic" || m.st == "groom")
            {
                if (H2(plX - m.x, plZ - m.z) < MB_aggro) MobSet(m, "idle");
                else { if (AnimDone(m)) { MobSet(m, "idle"); m.wt = .8 + Rnd() * 2; } return; }
            }
            switch (m.st)
            {
                case "dying": return;
                case "hurt": if (AnimDone(m)) MobSet(m, "idle"); return;
                case "fall1": if (AnimDone(m)) MobSet(m, "fall2"); return;
                case "fall2": if (AnimDone(m)) { MobSet(m, "sleep"); m.wakeIn = 25 + Rnd() * 35; } return;
                case "sleep": m.wakeIn -= dt; if (m.wakeIn <= 0) { if (mobs.Any(o => o != m && Asleep(o))) MobSet(m, "wake"); else m.wakeIn = 6; } return;
                case "wake": if (AnimDone(m)) { MobSet(m, "idle"); m.sleepIn = 25 + Rnd() * 35; } return;
                case "attack": if (AnimDone(m)) { m.cd = 1.4; MobSet(m, "idle"); } return;
            }
            double dx = plX - m.x, dz = plZ - m.z, d = H2(dx, dz);
            if (d < MB_aggro)
            {
                m.a = Math.Atan2(dz, dx);
                double sr = MB_reach - .2, sl = m.slot, tx = plX + Math.Cos(sl) * sr, tz = plZ + Math.Sin(sl) * sr, mh = Math.Atan2(tz - m.z, tx - m.x);
                Action go = () => { if (H2(tx - m.x, tz - m.z) > .2) { m.vx = Math.Cos(mh) * MB_run; m.vz = Math.Sin(mh) * MB_run; MoveMob(m, dt); } };
                if (d < MB_reach)
                {
                    if (m.cd <= 0)
                    {
                        if (m.st == "chase") { bool on4 = AnimFrame(m) == "walk4", seen = on4 && m.f4; m.f4 = on4; if (!seen) { go(); return; } }
                        MobSet(m, "attack", m.st == "chase" ? AN["attack"].d[0] : 0);
                    }
                    else if (m.st != "idle") MobSet(m, "idle");
                    return;
                }
                if (m.st != "chase") MobSet(m, "chase");
                go(); return;
            }
            if (m.st == "chase") MobSet(m, "idle");
            m.sleepIn -= dt;
            if (m.sleepIn <= 0 && m.st == "idle" && d > 5) { m.sleepIn = 25 + Rnd() * 35; MobSet(m, "fall1"); return; }
            m.wt -= dt;
            if (m.wt <= 0)
            {
                if (m.st == "idle" && m.pcd <= 0 && Rnd() < .5) { MobSet(m, new[] { "stretch", "frolic", "groom" }[(int)Math.Floor(Rnd() * 3)]); m.pcd = 8 + Rnd() * 10; m.wt = 1 + Rnd() * 2; return; }
                if (m.st == "walk" || Rnd() < .3) { MobSet(m, "idle"); m.wt = 1 + Rnd() * 3; } else { MobSet(m, "walk"); m.a = Rnd() * 6.2832; m.wt = 1.2 + Rnd() * 2.5; }
            }
            if (m.st == "walk") { m.vx = Math.Cos(m.a) * MB_speed; m.vz = Math.Sin(m.a) * MB_speed; MoveMob(m, dt); }
        }

        public void StepMobs(double dt)
        {
            KeepSleeper();
            if (MB_on) { MB_t -= dt; if (MB_t <= 0) { MB_t = MB_every; SpawnMob(false); } }
            foreach (var m in mobs.ToList()) StepMob(m, dt);
            var live = LiveMobs();
            foreach (var m in live)
            {
                if (Asleep(m) || m.st == "hurt" || m.st == "wake") continue;
                foreach (var o in live)
                {
                    if (o == m) continue; double dx = m.x - o.x, dz = m.z - o.z, d = H2(dx, dz);
                    if (d < .8 && d > 1e-3) { double p = (.8 - d) * Math.Min(1, dt * 5), nx = m.x + dx / d * p, nz = m.z + dz / d * p; if (MobCanStand(nx, nz)) { m.x = nx; m.z = nz; } }
                }
            }
            mobs = mobs.Where(m => m.hp > 0 || m.ft < AN["die"].len + .7).ToList();
        }

        // ---- turrets ----
        double[] AimPoint(Turret t, Mob m) { double d = H2(m.x - t.x, m.z - t.z), tt = Math.Max(0, d - .85) / BSP; return new[] { m.x + m.vx * tt, .38, m.z + m.vz * tt }; }
        bool ClearShot(Turret t, double[] a)
        {
            double dx = a[0] - t.x, dz = a[2] - t.z, l = H2(dx, dz); if (l == 0) l = 1;
            double x = t.x + dx / l * .85, y = .82 + TL, z = t.z + dz / l * .85, ex = a[0] - x, ey = a[1] - y, ez = a[2] - z; int n = Math.Max(1, (int)Math.Ceiling(H2(ex, ez) / .2));
            for (int i = 1; i < n; i++) { double f = (double)i / n; if (SolidAt(x + ex * f, y + ey * f, z + ez * f)) return false; }
            return true;
        }
        bool Shootable(Turret t, Mob m) => m.hp > 0 && H2(m.x - t.x, m.z - t.z) < TU_range && ClearShot(t, AimPoint(t, m));
        Mob PickMob(Turret t) { Mob best = null; double bd = 1e9; foreach (var m in mobs) { double d = H2(m.x - t.x, m.z - t.z); if (d < bd && Shootable(t, m)) { bd = d; best = m; } } return best; }

        public void StepTurrets(double dt, double[] camPos)
        {
            foreach (var t in turrets)
            {
                t.re -= dt; t.cd -= dt; t.kick = Math.Max(0, t.kick - dt * 8);
                if (t.tgt != null && t.tgt.hp <= 0) t.tgt = null;
                if (t.re <= 0) { t.re = .15; if (!(t.tgt != null && Shootable(t, t.tgt))) t.tgt = PickMob(t); }
                t.aim = t.tgt != null ? AimPoint(t, t.tgt) : null; bool ready = false;
                if (t.aim != null)
                {
                    double da = Math.Atan2(t.aim[2] - t.z, t.aim[0] - t.x) - t.a; da = Math.Atan2(Math.Sin(da), Math.Cos(da));
                    double turn = Math.Sign(da) * Math.Min(Math.Abs(da), 6 * dt); t.a += turn; ready = Math.Abs(da - turn) < .1;
                }
                if (TU_on && t.aim != null && ready && t.cd <= 0)
                {
                    t.cd = 1 / TU_rate; t.kick = 1; double c = Math.Cos(t.a), s = Math.Sin(t.a), x = t.x + c * .85, y = .82 + TL, z = t.z + s * .85;
                    double dx = t.aim[0] - x, dz = t.aim[2] - z, dist = Math.Max(.5, H2(dx, dz)), sl = (t.aim[1] - y) / dist, l = Math.Sqrt(1 + sl * sl);
                    Func<double> jit = () => (Rnd() - .5) * .4;
                    var b = new Bullet { x = x, y = y, z = z, s = .14, life = (TU_range + 1.5) / BSP };
                    b.vx = dx / dist * BSP / l + jit(); b.vy = sl * BSP / l + jit(); b.vz = dz / dist * BSP / l + jit();
                    ShadeSet("#ffc24a", 1.15, out b.cF, out b.cS, out b.cT);
                    bullets.Add(b);
                }
            }
            var keep = new List<Bullet>();
            foreach (var b in bullets)
            {
                b.life -= dt; int n = (int)Math.Ceiling(dt * BSP / .1); if (n == 0) n = 1; bool removed = false;
                for (int i = 0; i < n && !removed; i++)
                {
                    b.x += b.vx * dt / n; b.y += b.vy * dt / n; b.z += b.vz * dt / n;
                    foreach (var m in mobs.ToList()) if (m.hp > 0 && b.y >= 0 && b.y <= MB_h && Math.Abs(b.x - m.x) < MB_r + .07 && Math.Abs(b.z - m.z) < MB_r + .07) { HurtMob(m, TU_power); removed = true; break; }
                    if (removed) break;
                    if (SolidAt(b.x, b.y, b.z)) { Strike(b.x, b.y, b.z, TU_power, camPos, .5, new[] { b.vx / BSP, b.vy / BSP, b.vz / BSP }); removed = true; break; }
                    if (b.y < 0) { removed = true; break; }
                }
                if (!removed && b.life > 0) keep.Add(b);
            }
            bullets = keep;
        }

        /// <summary>One frame in the order of the web preview's main loop (after move()): collapse, doWake, stepMobs, stepTurrets, physics.</summary>
        public void Tick(double dt, double[] camPos) { Collapse(dt); DoWake(); StepMobs(dt); StepTurrets(dt, camPos); Physics(dt); }
    }
}
