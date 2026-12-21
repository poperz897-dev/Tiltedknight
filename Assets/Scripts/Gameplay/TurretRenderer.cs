using System;
using System.Collections.Generic;
using TiltedKnight.Core;
using UnityEngine;
using TiltedKnight.World;
using TiltedKnight.MapPreview;

namespace TiltedKnight.Gameplay
{
    /// <summary>
    /// Port of drawTurret() and its helpers (slabBox, mossTier, drum, studs, barrel, eye, crystal, hatch) from WebPreview/index.html:
    /// the stone-and-bronze emplacement with two plinth courses, iron mast, brass collars, turntable, riveted bronze body, twin barrels
    /// with brass bands, a glowing muzzle, visor slit, pulsing amber-crystal halo and outlined top hatch. Drum and plinth faces
    /// are culled against the wall camera; aim-dependent barrel ordering and the fine stone/mortar seams follow WebPreview's painter.
    /// The meshes are rebuilt every frame because each gun turns, recoils and changes its crystal pulse.
    /// </summary>
    public class TurretRenderer : MonoBehaviour
    {
        public GameWorld world; public Camera cam; public MapCameraRig rig;
        const double L = GameWorld.TL;
        Mesh mo, ma;
        readonly List<Vector3> ov = new List<Vector3>(), av = new List<Vector3>(); readonly List<Color32> oc = new List<Color32>(), ac = new List<Color32>(); readonly List<Vector2> ouv = new List<Vector2>(), auv = new List<Vector2>(); readonly List<int> ot = new List<int>(), at_ = new List<int>();
        Vector3 cp, cr, cu;
        float baseElevation;

        // TC palette from the JS
        const string st1 = "#7a6256", st2 = "#9a7e6c", iron = "#3b3d47", ironL = "#555966", bronze = "#a8794a", bronzeD = "#8f6338", bronzeL = "#b98a4e", brass = "#d9a84a", mossD = "#6f9a32", mossL = "#9bc84a";

        void Awake()
        {
            mo = new Mesh { name = "TurretsOpaque" }; ma = new Mesh { name = "TurretsAlpha" };
            var g1 = new GameObject("Turrets"); g1.transform.SetParent(transform, false); g1.AddComponent<MeshFilter>().sharedMesh = mo;
            var r1 = g1.AddComponent<MeshRenderer>(); r1.sharedMaterial = TKMaterials.Opaque();
            var g2 = new GameObject("Turret shadows"); g2.transform.SetParent(transform, false); g2.AddComponent<MeshFilter>().sharedMesh = ma;
            var r2 = g2.AddComponent<MeshRenderer>(); r2.sharedMaterial = TKMaterials.Alpha();
            var anchor = new MaterialPropertyBlock(); anchor.SetFloat("_TKUseVertexBaseY", 1f);
            r1.SetPropertyBlock(anchor); r2.SetPropertyBlock(anchor);
            mo.MarkDynamic(); ma.MarkDynamic();
        }

        // ---- colour helpers ----
        static Color32 Sh(string hex, double f, int a = 255)
        {
            int n = Convert.ToInt32(hex.Substring(1), 16);
            Func<int, byte> c = v => (byte)Math.Min(255, (int)Math.Floor(v * f + 0.5));
            return new Color32(c(n >> 16), c((n >> 8) & 255), c(n & 255), (byte)a);
        }
        static Color32 Rgba(int r, int g, int b, double a) { return new Color32((byte)r, (byte)g, (byte)b, (byte)Math.Round(a * 255)); }
        Vector3 P(double x, double y, double z) { return new Vector3((float)x, (float)y + baseElevation, (float)z); }

        // ---- geometry helpers ----
        void Poly(IList<Vector3> p, Color32 col)
        {
            var v = col.a < 255 ? av : ov; var c = col.a < 255 ? ac : oc; var uv = col.a < 255 ? auv : ouv; var t = col.a < 255 ? at_ : ot;
            int b = v.Count; for (int i = 0; i < p.Count; i++) { v.Add(p[i]); c.Add(col); uv.Add(new Vector2(baseElevation, 0f)); }
            // Both shared materials use Cull Off, so a second reversed triangle
            // would draw the same translucent pixel twice and darken every shadow/glow.
            for (int i = 1; i < p.Count - 1; i++) { t.Add(b); t.Add(b + i); t.Add(b + i + 1); }
        }
        void Line(Vector3 a, Vector3 b, float w, Color32 col)   // flat strip lying on a horizontal plate
        {
            Vector3 d = b - a; d.y = 0; if (d.sqrMagnitude < 1e-10f) return; d.Normalize(); Vector3 n = new Vector3(-d.z, 0, d.x) * (w / 2f);
            Poly(new[] { a - n, b - n, b + n, a + n }, col);
        }
        void Board(Vector3 p, float half, Color32 col)          // little camera-facing square (the JS fillRect rivets)
        {
            // JS fillRect keeps a 1.6 device-pixel minimum even when the map is
            // zoomed far out; the world-scaled term remains the authored .03/.035.
            float pixelsPerWorld=PixelsPerUnit(p,cr);
            if(pixelsPerWorld>.0001f)half=Mathf.Max(half,1.6f/pixelsPerWorld);
            p -= (cp - p).normalized * 0.012f;
            Poly(new[] { p - cr * half - cu * half, p + cr * half - cu * half, p + cr * half + cu * half, p - cr * half + cu * half }, col);
        }
        Vector3[] Ring(Turret t, double r, double y)
        {
            var p = new Vector3[24]; for (int i = 0; i < 24; i++) { double a = i / 24.0 * 6.2832; p[i] = P(t.x + Math.Cos(a) * r, y, t.z + Math.Sin(a) * r); } return p;
        }
        bool FacingAt(double x, double z, double nx, double nz)
        { return nx * (cp.x - x) + nz * (cp.z - z) > 0; }
        bool Facing(Turret t, double nx, double nz) { return FacingAt(t.x,t.z,nx,nz); }

        Vector2 ScreenPoint(Vector3 p)
        {
            Vector3 screen = rig != null
                ? rig.ProjectWorldToScreen(p,baseElevation)
                : cam.WorldToScreenPoint(p);
            return new Vector2(screen.x,screen.y);
        }

        float PixelsPerUnit(Vector3 point,Vector3 direction)
        {
            const float probe=.1f;
            return Vector2.Distance(ScreenPoint(point),ScreenPoint(point+direction.normalized*probe))/probe;
        }

        // Canvas strokes in the browser have a pixel width independent of world zoom.
        // Build a narrow world-space strip whose projected width matches that stroke.
        void ScreenLine(Vector3 a,Vector3 b,Color32 colour,float widthPixels=1f)
        {
            Vector3 delta=b-a;
            if(delta.sqrMagnitude<1e-10f)return;
            Vector3 midpoint=(a+b)*.5f;
            Vector3 view=(cp-midpoint).normalized;
            Vector3 side=Vector3.Cross(delta.normalized,view);
            if(side.sqrMagnitude<1e-10f)side=Vector3.Cross(delta.normalized,cr);
            if(side.sqrMagnitude<1e-10f)return;
            side.Normalize();
            float pixelsPerWorld=PixelsPerUnit(midpoint,side);
            if(pixelsPerWorld<.0001f)return;
            float halfWidth=Mathf.Clamp(widthPixels/pixelsPerWorld*.5f,.00005f,.05f);
            Vector3 offset=side*halfWidth;
            Vector3 lift=view*.002f;
            Poly(new[]{a-offset+lift,b-offset+lift,b+offset+lift,a+offset+lift},colour);
        }

        void ScreenOutline(IList<Vector3> points,Color32 colour,float widthPixels=1f)
        {
            if(points==null||points.Count<2)return;
            for(int i=0;i<points.Count;i++)
                ScreenLine(points[i],points[(i+1)%points.Count],colour,widthPixels);
        }

        void Glow(Vector3 centre,float radius,float alpha)
        {
            const int segments=24;
            int first=av.Count;
            av.Add(centre);ac.Add(Rgba(255,190,70,alpha));auv.Add(new Vector2(baseElevation,0f));
            for(int i=0;i<=segments;i++)
            {
                double angle=i/(double)segments*6.2832;
                Vector3 p=centre+cr*(Mathf.Cos((float)angle)*radius)+cu*(Mathf.Sin((float)angle)*radius);
                av.Add(p);ac.Add(Rgba(255,190,70,0));auv.Add(new Vector2(baseElevation,0f));
            }
            for(int i=0;i<segments;i++)
            {
                int a=first+1+i,b=a+1;
                // The alpha material is two-sided; emit each glow wedge once.
                at_.Add(first);at_.Add(a);at_.Add(b);
            }
        }

        void Drum(Turret t, double r0, double r1, double y0, double y1, string col, double amp = .35)
        {
            var lo = Ring(t, r0, y0); var hi = Ring(t, r1, y1);
            for (int i = 0; i < 24; i++)
            {
                double a = (i + .5) / 24 * 6.2832, nx = Math.Cos(a), nz = Math.Sin(a);
                if(!Facing(t,nx,nz))continue;
                var f = Sh(col, (.97 - amp) + amp * Math.Max(0, -.5 * nx - .86 * nz)); int j = (i + 1) % 24;
                Poly(new[] { lo[i], lo[j], hi[j], hi[i] }, f);
            }
            Poly(hi, Sh(col, 1.05));
        }

        void SlabBox(Turret t, double hx, double y0, double y1, string col)
        {
            double x0=t.x-hx,x1=t.x+hx,z0=t.z-hx,z1=t.z+hx;
            Color32 mortar=Rgba(24,16,14,.6);
            Action<double,double,double,double,double> side=(ax,az,bx,bz,f)=>
            {
                var q=new[]{P(ax,y0,az),P(bx,y0,bz),P(bx,y1,bz),P(ax,y1,az)};
                Poly(q,Sh(col,f));
                ScreenOutline(q,mortar,1f);
                ScreenLine(P((ax+bx)*.5,y0,(az+bz)*.5),P((ax+bx)*.5,y1,(az+bz)*.5),mortar,1f);
            };
            // Only paint the faces visible from the wall camera; drawing all four
            // sides made the hidden stone courses show through the plinth.
            if(cp.z<z0)side(x0,z0,x1,z0,.8);
            if(cp.z>z1)side(x0,z1,x1,z1,.8);
            if(cp.x<x0)side(x0,z0,x0,z1,.6);
            if(cp.x>x1)side(x1,z0,x1,z1,.6);
            var top=new[]{P(x0,y1,z0),P(x1,y1,z0),P(x1,y1,z1),P(x0,y1,z1)};
            Poly(top,Sh(col,1.05));
            ScreenOutline(top,mortar,1f);
        }

        void MossTier(Turret t, double hx, double y, bool big)
        {
            int tx = (int)Math.Floor(t.x), tz = (int)Math.Floor(t.z);
            Func<int, double> h = k => Noise.Hash(tx * 7 + k, tz * 13 + k, world.SEED + 77);
            int n = big ? 20 : 0;
            for (int i = 0; i < 4; i++)
            {
                if (h(n++) < .4) continue;
                int sx = (i & 1) != 0 ? 1 : -1, sz = (i & 2) != 0 ? 1 : -1; double cx = t.x + sx * hx, cz = t.z + sz * hx, s = .14 + h(n++) * .1, sw = big ? s : .07, sl = big ? s : s + .1;
                bool along = h(n++) < .5;
                Func<double, double, Vector3> pt = (u, v) => along ? P(cx - sx * u * sl / s, y + .003, cz - sz * v * sw / s) : P(cx - sx * v * sw / s, y + .003, cz - sz * u * sl / s);
                Poly(new[] { pt(0, 0), pt(s, 0), pt(s * .7, s * .4), pt(s * .5, s * .75), pt(s * .2, s), pt(0, s) }, Sh(mossD, 1));
                Poly(new[] { pt(.015, .015), pt(s * .5, .015), pt(s * .32, s * .3), pt(.015, s * .5) }, Sh(mossL, 1));
            }
        }

        void Studs(Turret t, double r, double y, int n, double off, string col)
        {
            var c = Sh(col, 1);
            for (int i = 0; i < n; i++)
            {
                double a = off + (double)i / n * 6.2832, nx = Math.Cos(a), nz = Math.Sin(a); if (!Facing(t, nx, nz)) continue;
                Board(P(t.x + nx * r, y, t.z + nz * r), .035f, c);
            }
        }

        void Barrel(Turret t)
        {
            double c = Math.Cos(t.a), s = Math.Sin(t.a), len = 1 - t.kick * .12, yT = .77 + L, yB = .68 + L, w = .065, hot = Math.Min(1, t.kick * 1.4);
            Func<double, double, double, Vector3> at = (d, off, y) => P(t.x + c * d - s * off, y, t.z + s * d + c * off);
            foreach (double off in new[] { -.12, .12 })
            {
                double[][] e = { new[] { .38, off - w }, new[] { len, off - w }, new[] { len, off + w }, new[] { .38, off + w } };
                var lo = new Vector3[4]; var hi = new Vector3[4];
                for (int i = 0; i < 4; i++) { lo[i] = at(e[i][0], e[i][1], yB); hi[i] = at(e[i][0], e[i][1], yT); }
                double[][] faceNormals={new[]{s,-c},new[]{c,s},new[]{-s,c},new[]{-c,-s}};
                for (int i = 0; i < 4; i++)
                {
                    int j=(i+1)%4;
                    double midD=(e[i][0]+e[j][0])*.5,midOff=(e[i][1]+e[j][1])*.5;
                    double faceX=t.x+c*midD-s*midOff,faceZ=t.z+s*midD+c*midOff;
                    if(!FacingAt(faceX,faceZ,faceNormals[i][0],faceNormals[i][1]))continue;
                    Poly(new[] { lo[i], lo[j], hi[j], hi[i] }, Sh((i % 2) != 0 ? "#26272f" : "#30323b", 1));
                }
                Poly(hi, Sh(ironL, 1));
                ScreenOutline(hi,Rgba(29,30,36,1),1f);
                foreach (double d in new[] { .5, .8 }) { double o = w + .012; Poly(new[] { at(d, off - o, yT + .004), at(d + .06, off - o, yT + .004), at(d + .06, off + o, yT + .004), at(d, off + o, yT + .004) }, Sh(brass, 1)); }
                Poly(new[] { at(.3 + .1, off - w - .02, yT + .004), at(.46, off - w - .02, yT + .004), at(.46, off + w + .02, yT + .004), at(.4, off + w + .02, yT + .004) }, Sh(bronzeD, 1));
                var mz = hot > .1 ? new Color32((byte)Math.Round(150 + 105 * hot), (byte)Math.Round(80 + 60 * hot), 28, 255) : Sh("#8d6a3a", 1);
                Poly(new[] { at(len - .1, off - w - .006, yT + .004), at(len, off - w - .006, yT + .004), at(len, off + w + .006, yT + .004), at(len - .1, off + w + .006, yT + .004) }, mz);
                if (t.kick > .55)
                {
                    Vector3 m = at(len + .1, off, (yT + yB) / 2) - (cp - at(len + .1, off, (yT + yB) / 2)).normalized * .03f;
                    double R = .08 + .06 * t.kick, r2 = R * .4;
                    for (int pass = 0; pass < 2; pass++)
                    {
                        var star = new List<Vector3>(); double k = pass == 0 ? 1 : .55;
                        for (int i = 0; i < 16; i++) { double a = i / 16.0 * 6.2832 + t.a * .3, rr = ((i % 2) != 0 ? r2 : R) * k; star.Add(m + cr * (float)(Math.Cos(a) * rr) + cu * (float)(Math.Sin(a) * rr) - (cp - m).normalized * (pass * .01f)); }
                        Poly(star, pass == 0 ? Sh("#ffb02e", 1) : Sh("#fff3a0", 1));
                    }
                }
            }
        }

        void Eye(Turret t)
        {
            double c = Math.Cos(t.a), s = Math.Sin(t.a); if (!Facing(t, c, s)) return;
            Func<double, double, double, Vector3> at = (d, off, y) => P(t.x + c * d - s * off, y + L, t.z + s * d + c * off);
            Poly(new[] { at(.418, -.15, .79), at(.418, .15, .79), at(.402, .13, .86), at(.402, -.13, .86) }, Sh("#16110e", 1));
            string col = t.kick > .2 ? "#fff3a0" : (t.aim != null && world.TU_on ? "#ffb02e" : "#8a5418");
            Poly(new[] { at(.42, -.11, .805), at(.42, .11, .805), at(.409, .09, .845), at(.409, -.09, .845) }, Sh(col, 1));
        }

        void Crystal(Turret t, double y)
        {
            double ph = Math.Atan2(cp.z - t.z, cp.x - t.x), R = .085;
            Func<double, Vector3> eq = a => P(t.x + Math.Cos(ph + a) * R, y + .1, t.z + Math.Sin(ph + a) * R);
            Vector3 A = P(t.x, y + .27, t.z), B = P(t.x, y, t.z), Lq = eq(1.5708), Rr = eq(-1.5708), F = eq(0);
            double pulse=.5+.5*Math.Sin(Time.unscaledTime*1000.0/420.0)+t.kick*.8;
            Glow(F,(float)(.3+.06*pulse),.28f+.16f*(float)pulse);
            Poly(new[] { A, Lq, B, Rr }, Sh("#c4741a", 1)); Poly(new[] { A, Lq, F }, Sh("#ffd877", 1)); Poly(new[] { A, F, Rr }, Sh("#ffb02e", 1));
            Poly(new[] { Lq, F, B }, Sh("#e08e1c", 1));
            var frontFace=new[]{F,Rr,B};
            Poly(frontFace,Sh("#c4741a",1));ScreenOutline(frontFace,Rgba(122,65,12,1),1f);
        }

        void Hatch(Turret t, double y)
        {
            double c = Math.Cos(t.a), s = Math.Sin(t.a);
            Func<double, double, Vector3> at = (d, off) => P(t.x + c * d - s * off, y + .004, t.z + s * d + c * off);
            var wedge=new[] { at(.06,-.13),at(.34,-.075),at(.34,.075),at(.06,.13) };
            var vent=new[] { at(-.33,-.13),at(-.1,-.13),at(-.1,.13),at(-.33,.13) };
            Poly(wedge,Sh(bronze,1));ScreenOutline(wedge,Rgba(40,24,10,.75),1f);       // forward wedge
            Poly(vent,Sh(bronzeD,1));ScreenOutline(vent,Rgba(40,24,10,.75),1f);       // rear vent plate
            float pixelsPerWorld=PixelsPerUnit(P(t.x,y,t.z),Vector3.right);
            foreach (double d in new[] { -.27, -.21, -.15 })
                ScreenLine(at(d,-.1)+Vector3.up*.001f,at(d,.1)+Vector3.up*.001f,Rgba(20,12,6,.8),Mathf.Max(1f,pixelsPerWorld*.018f));
            ScreenLine(at(0,-.36)+Vector3.up*.001f,at(0,.36)+Vector3.up*.001f,Rgba(40,24,10,.45),1f); // panel seam
            for (int i = 0; i < 8; i++) { double a = t.a + i * .7854 + .3927; Board(P(t.x + Math.Cos(a) * .3, y + .006, t.z + Math.Sin(a) * .3), .03f, Sh(brass, 1)); }   // bolt ring
            Poly(Ring(t, .17, y + .006), Sh(iron, 1)); Poly(Ring(t, .125, y + .008), Sh("#26272f", 1));                      // crystal socket
        }

        void DrawTurret(Turret t)
        {
            Poly(Ring(t, .66, .004), Rgba(0, 0, 0, .22));                                      // contact shadow
            SlabBox(t, .46, 0, .2, st1); MossTier(t, .46, .2, false);
            SlabBox(t, .38, .2, .38, st2); MossTier(t, .38, .38, true);
            Poly(Ring(t, .3, .384), Rgba(0, 0, 0, .28));                                       // shadow of the raised head on the plinth top
            Drum(t, .2, .17, .38, .46, iron, .25); Studs(t, .195, .43, 8, .4, brass);
            Drum(t, .1, .1, .46, .38 + L - .08, "#5a5d6a", .35);
            foreach (double y in new[] { .58, .38 + L * .6 }) Drum(t, .118, .118, y, y + .02, bronzeD, .25);
            Drum(t, .22, .2, .38 + L - .08, .38 + L, iron, .25);
            Drum(t, .33, .33, .38 + L, .46 + L, iron); Studs(t, .335, .43 + L, 10, 0, brass);
            Drum(t, .44, .42, .46 + L, .72 + L, bronze, .25);
            Drum(t, .455, .455, .54 + L, .59 + L, "#4a4c57", .25); Studs(t, .46, .565 + L, 10, t.a, brass);
            bool barrelBehind=Math.Sin(t.a)>0;
            if(barrelBehind)Barrel(t);
            Drum(t, .45, .43, .72 + L, .78 + L, bronzeD, .2); Drum(t, .43, .36, .78 + L, .88 + L, bronzeL, .18);
            Hatch(t, .88 + L); Crystal(t, .89 + L);
            if(!barrelBehind)Barrel(t);
            Eye(t);
        }

        void Upload(Mesh m, List<Vector3> v, List<Color32> c, List<Vector2> baseY, List<int> t)
        {
            m.Clear(); m.indexFormat = v.Count > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            if (v.Count == 0) return; m.SetVertices(v); m.SetColors(c); m.SetUVs(1, baseY); m.SetTriangles(t, 0); m.RecalculateBounds();
        }

        void LateUpdate()
        {
            if (world == null || cam == null) return;
            if (rig == null && cam != null) rig = cam.GetComponent<MapCameraRig>();
            cp = rig != null ? rig.WallCameraPosition : cam.transform.position;
            cr = Vector3.right;
            cu = rig != null ? Quaternion.Euler(rig.wallPitch, 0f, 0f) * Vector3.up : cam.transform.up;
            ov.Clear(); oc.Clear(); ouv.Clear(); ot.Clear(); av.Clear(); ac.Clear(); auv.Clear(); at_.Clear();
            foreach (var t in world.turrets)
            {
                baseElevation = GroundElevation.YAt(t.x + .5, t.z + .5, world.COVER);
                DrawTurret(t);
            }
            Upload(mo, ov, oc, ouv, ot); Upload(ma, av, ac, auv, at_);
        }
    }
}