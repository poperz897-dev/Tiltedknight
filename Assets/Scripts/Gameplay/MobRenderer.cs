using System;
using System.Collections.Generic;
using UnityEngine;
using TiltedKnight.World;

namespace TiltedKnight.Gameplay
{
    /// <summary>
    /// Port of drawMob() from WebPreview/index.html. A mob is the slime sprite sheet (Assets/Art/Extracted/Sheets/sprite_sheet.png, frame
    /// rectangles + foot anchors in MobSpriteMeta, generated from the JS SM table) drawn as a camera-facing billboard anchored on the foot
    /// point: scale SK x row scale, mirrored by m.face, a soft round contact shadow on the ground, a white flash when hurt (source-atop
    /// white at min(.75, flash)), a fade-out after the death animation, a small side wobble on stretch3 / groomC2 and a health bar once
    /// hurt. m.face is chosen exactly like the JS: from whether the heading points left or right on screen (dead zone .12 world units).
    /// </summary>
    public class MobRenderer : MonoBehaviour
    {
        public GameWorld world; public Camera cam; public Texture2D sheet;

        Mesh body, flash, bars, shadows; Material matBody, matFlash, matBars, matShadows;
        Texture2D white;
        MapCameraRig rig;
        readonly List<Vector3> bv = new List<Vector3>(), fv = new List<Vector3>(), sv = new List<Vector3>(), hv = new List<Vector3>();
        readonly List<Vector2> bu = new List<Vector2>(), fu = new List<Vector2>();
        readonly List<Vector2> bgy = new List<Vector2>(), fgy = new List<Vector2>(), sgy = new List<Vector2>(), hgy = new List<Vector2>();
        readonly List<Color32> bc = new List<Color32>(), fc = new List<Color32>(), sc = new List<Color32>(), hc = new List<Color32>();
        readonly List<int> bt = new List<int>(), ft = new List<int>(), st = new List<int>(), ht = new List<int>();

        static GameObject Child(Transform parent, string name, Mesh m, Material mat)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat; return g;
        }

        static void ConfigureTransparent(Material material,int queue)
        {
            material.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite",0);
            material.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.LessEqual);
            material.SetFloat("_TKUseVertexBaseY",1f);
            material.renderQueue=queue;
        }

        static Material MakeProjectedTexture(int queue)
        {
            Shader shader=Shader.Find("TiltedKnight/ProjectTexture");
            if(shader==null)shader=Shader.Find("Sprites/Default");
            var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            ConfigureTransparent(material,queue);
            return material;
        }

        static Material MakeProjectedColor(int queue)
        {
            Shader shader=Shader.Find("TiltedKnight/ProjectColor");
            if(shader==null)shader=Shader.Find("Hidden/Internal-Colored");
            var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            ConfigureTransparent(material,queue);
            return material;
        }

        void Awake()
        {
            body = new Mesh { name = "MobBodies" }; flash = new Mesh { name = "MobFlash" }; bars = new Mesh { name = "MobBars" }; shadows = new Mesh { name = "MobShadows" };
            foreach (var m in new[] { body, flash, bars, shadows }) m.MarkDynamic();
            rig=cam!=null?cam.GetComponent<MapCameraRig>():null;
            matShadows=MakeProjectedColor(3000);
            matBody=MakeProjectedTexture(3010);
            matFlash=MakeProjectedTexture(3011);
            matBars=MakeProjectedColor(3020);
            Child(transform, "Mob shadows", shadows, matShadows);
            Child(transform, "Mob bodies", body, matBody); Child(transform, "Mob flash", flash, matFlash);
            Child(transform, "Mob health bars", bars, matBars);
        }

        void EnsureTextures()
        {
            if (sheet == null) return;
            if (matBody.mainTexture != sheet) matBody.mainTexture = sheet;
            if (white != null) return;
            // white silhouette of the sheet for the hurt flash: copy through a RenderTexture (the imported sheet is not CPU-readable), keep alpha, set rgb to 255
            var rt = RenderTexture.GetTemporary(sheet.width, sheet.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active; Graphics.Blit(sheet, rt); RenderTexture.active = rt;
            var tmp = new Texture2D(sheet.width, sheet.height, TextureFormat.RGBA32, false);
            tmp.ReadPixels(new Rect(0, 0, sheet.width, sheet.height), 0, 0); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            var px = tmp.GetPixels32(); for (int i = 0; i < px.Length; i++) { px[i].r = 255; px[i].g = 255; px[i].b = 255; }
            tmp.SetPixels32(px); tmp.Apply(); tmp.filterMode = FilterMode.Bilinear; white = tmp; matFlash.mainTexture = white;
        }

        static void Q(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2);
        }
        static void Cols(List<Color32> c, Color32 col, int n) { for (int i = 0; i < n; i++) c.Add(col); }

        void LateUpdate()
        {
            if (world == null || cam == null) return;
            // GameController assigns cam after AddComponent (Awake has already run).
            if (rig == null) rig = cam.GetComponent<MapCameraRig>();
            EnsureTextures();
            // Mob sprites are screen-facing in the browser's wall camera, while their
            // ground shadows remain on the floor plane.
            Quaternion wallRotation = rig != null ? Quaternion.Euler(rig.wallPitch, 0f, 0f) : cam.transform.rotation;
            Vector3 cr = Vector3.right, cu = wallRotation * Vector3.up, cf = wallRotation * Vector3.forward;
            bv.Clear(); fv.Clear(); sv.Clear(); hv.Clear(); bu.Clear(); fu.Clear(); bgy.Clear(); fgy.Clear(); sgy.Clear(); hgy.Clear(); bc.Clear(); fc.Clear(); sc.Clear(); hc.Clear(); bt.Clear(); ft.Clear(); st.Clear(); ht.Clear();

            // far to near, so overlapping slimes stack the way drawScene() paints them
            var order = new List<Mob>(world.mobs);
            Vector3 cpos = rig != null ? rig.WallCameraPosition : cam.transform.position;
            order.Sort((a, b) => (new Vector3((float)b.x, 0, (float)b.z) - cpos).sqrMagnitude.CompareTo((new Vector3((float)a.x, 0, (float)a.z) - cpos).sqrMagnitude));
            double dieLen = GameWorld.AN["die"].len;

            foreach (var m in order)
            {
                string fn = world.AnimFrame(m); double[] s; if (!MobSpriteMeta.SM.TryGetValue(fn, out s)) continue;
                double k = MobSpriteMeta.SK * s[7];
                Vector3 baseP = new Vector3((float)m.x, GroundElevation.YAt(m.x, m.z, world.COVER), (float)m.z);
                // heading -> screen side (JS: hx = screen x of the heading point minus the base point, dead zone .12 * u)
                double hx = Math.Cos(m.a) * cr.x + Math.Sin(m.a) * cr.z; if (Math.Abs(hx) > .12) m.face = hx > 0 ? 1 : -1;
                double al = m.born; if (m.hp <= 0 && m.ft > dieLen) al *= Math.Max(0, 1 - (m.ft - dieLen) / .7);
                byte a8 = (byte)Mathf.Clamp((float)(al * 255), 0, 255);

                // round contact shadow, 20 points, rgba(0,0,0,.26) x alpha
                if (s[6] > 0)
                {
                    double rr = s[6] * k * .5 * .95; int b0 = sv.Count; sv.Add(baseP + Vector3.up * .004f);
                    for (int i = 0; i < 20; i++) { double a = i / 20.0 * 6.2832; sv.Add(new Vector3((float)(m.x + Math.Cos(a) * rr), baseP.y + .004f, (float)(m.z + Math.Sin(a) * rr))); }
                    BaseYs(sgy,baseP.y,21);
                    var shc = new Color32(0, 0, 0, (byte)Math.Round(.26 * al * 255)); Cols(sc, shc, 21);
                    for (int i = 0; i < 20; i++) { st.Add(b0); st.Add(b0 + 1 + i); st.Add(b0 + 1 + (i + 1) % 20); st.Add(b0); st.Add(b0 + 1 + (i + 1) % 20); st.Add(b0 + 1 + i); }
                }

                // billboard quad: x from -ax*k to (w-ax)*k mirrored by face; y from ay*k above the foot to (h-ay)*k below it
                float wob = (fn == "stretch3" || fn == "groomC2") ? (float)(Math.Sin(m.ft * 70) * .035) : 0f;
                Vector3 o = baseP + cr * wob - cf * .35f;   // nudged toward the camera so the lower part of the sprite is not clipped by the ground
                float xl = (float)(-s[4] * k) * (float)m.face, xr = (float)((s[2] - s[4]) * k) * (float)m.face, yt = (float)(s[5] * k), yb = (float)(-(s[3] - s[5]) * k);
                Vector3 p0 = o + cr * xl + cu * yb, p1 = o + cr * xr + cu * yb, p2 = o + cr * xr + cu * yt, p3 = o + cr * xl + cu * yt;
                if (sheet != null)
                {
                    float W = sheet.width, H = sheet.height, u0 = (float)s[0] / W, u1 = (float)(s[0] + s[2]) / W, v0 = 1f - (float)(s[1] + s[3]) / H, v1 = 1f - (float)s[1] / H;
                    Vector2 uA = new Vector2(u0, v0), uB = new Vector2(u1, v0), uC = new Vector2(u1, v1), uD = new Vector2(u0, v1);
                    // unmirrored geometry has p0 = left; when mirrored the quad's x range is reversed, which is the mirror image already (u runs the same way)
                    Q(bv, bt, p0, p1, p2, p3); bu.Add(uA); bu.Add(uB); bu.Add(uC); bu.Add(uD); BaseYs(bgy,baseP.y,4); Cols(bc, new Color32(255, 255, 255, a8), 4);
                    if (m.flash > .05)
                    {
                        byte fa = (byte)Mathf.Clamp((float)(Math.Min(.75, m.flash) * al * 255), 0, 255);
                        Q(fv, ft, p0, p1, p2, p3); fu.Add(uA); fu.Add(uB); fu.Add(uC); fu.Add(uD); BaseYs(fgy,baseP.y,4); Cols(fc, new Color32(255, 255, 255, fa), 4);
                    }
                }

                // health bar (once hurt): .6 wide, .07 tall, a little above the sprite, black frame + red fill
                if (m.hp > 0 && m.hp < m.max)
                {
                    float w = .6f, hh = .07f, e = .012f; Vector3 top = o + cu * (yt + .08f) - cf * .02f;
                    Vector3 l = top - cr * (w / 2f);
                    Q(hv, ht, l - cr * e - cu * e, l + cr * (w + e) - cu * e, l + cr * (w + e) + cu * (hh + e), l - cr * e + cu * (hh + e)); BaseYs(hgy,baseP.y,4); Cols(hc, new Color32(0, 0, 0, 255), 4);
                    float fw = w * Mathf.Max(0f, (float)(m.hp / m.max)); Vector3 l2 = l - cf * .005f;
                    Q(hv, ht, l2, l2 + cr * fw, l2 + cr * fw + cu * hh, l2 + cu * hh); BaseYs(hgy,baseP.y,4); Cols(hc, new Color32(0xe0, 0x46, 0x46, 255), 4);
                }
            }
            Up(body, bv, bt, bc, bu, bgy); Up(flash, fv, ft, fc, fu, fgy); Up(bars, hv, ht, hc, null, hgy); Up(shadows, sv, st, sc, null, sgy);
        }

        static void BaseYs(List<Vector2> values,float groundY,int count)
        {
            var anchor=new Vector2(groundY,0f);
            for(int i=0;i<count;i++)values.Add(anchor);
        }

        static void Up(Mesh m, List<Vector3> v, List<int> t, List<Color32> c, List<Vector2> uv, List<Vector2> baseY)
        {
            m.Clear(); if (v.Count == 0) return;
            m.SetVertices(v); m.SetColors(c);
            if (uv != null) m.SetUVs(0, uv);
            m.SetUVs(1,baseY);
            m.SetTriangles(t, 0); m.RecalculateBounds();
        }

        void OnDestroy()
        {
            if(body!=null)Destroy(body);
            if(flash!=null)Destroy(flash);
            if(bars!=null)Destroy(bars);
            if(shadows!=null)Destroy(shadows);
            if(matBody!=null)Destroy(matBody);
            if(matFlash!=null)Destroy(matFlash);
            if(matBars!=null)Destroy(matBars);
            if(matShadows!=null)Destroy(matShadows);
            if(white!=null)Destroy(white);
        }
    }
}