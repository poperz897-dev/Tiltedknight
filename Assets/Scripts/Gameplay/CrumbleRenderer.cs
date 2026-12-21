using System.Collections.Generic;
using UnityEngine;

namespace TiltedKnight.Gameplay
{
    /// <summary>
    /// Draws what drawVox() / cube() / drawScene() draw in WebPreview/index.html: every standing pixel of a crumbled wall as a cube whose
    /// z faces use colour 0 (wall x0.8 x jitter), x faces colour 1 (x0.6) and top colour 2 (x1.0); the bottom face is never drawn and a
    /// face with a standing neighbour is skipped. Debris pieces and turret bullets are cubes with their own three packed colours.
    /// The JS orders everything by hand (sortItems); here the depth buffer does it. Walls that were never hit stay boxes (WallRenderer).
    /// The white hit/all voxel outlines are drawn by GameController's projected GL overlay so they share the exact picker/camera path.
    /// </summary>
    public class CrumbleRenderer : MonoBehaviour
    {
        public GameWorld world;

        class BodyMesh { public GameObject go; public Mesh mesh; public Vox vox; public int rev = -1; }
        readonly Dictionary<Wall, BodyMesh> bodies = new Dictionary<Wall, BodyMesh>();
        readonly List<Wall> seen = new List<Wall>();
        Material mat;
        Mesh dynMesh; MeshFilter dynFilter;
        readonly List<Vector3> V = new List<Vector3>(); readonly List<Color32> C = new List<Color32>(); readonly List<int> T = new List<int>();

        void Awake()
        {
            mat = TKMaterials.Opaque();
            var go = new GameObject("Debris + bullets"); go.transform.SetParent(transform, false);
            dynFilter = go.AddComponent<MeshFilter>(); go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            dynMesh = new Mesh { name = "DebrisBullets", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; dynMesh.MarkDynamic();
            dynFilter.sharedMesh = dynMesh;
        }

        static Color32 Col(int rgb) { return new Color32((byte)((rgb >> 16) & 255), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), 255); }

        // two windings so winding order never matters (the JS has no back-face culling either, it just paints in order)
        static void Quad(List<Vector3> v, List<Color32> c, List<int> t, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color32 col)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(d); v.Add(e); c.Add(col); c.Add(col); c.Add(col); c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2);
        }

        // the five faces cube() can draw (no bottom); mask bits like the JS: 1 -z, 2 +z, 4 -x, 8 +x, 16 +y neighbour present
        static void Cube(List<Vector3> v, List<Color32> c, List<int> t, float x0, float y0, float z0, float s, Color32 cf, Color32 cs, Color32 ct, int m)
        {
            float x1 = x0 + s, y1 = y0 + s, z1 = z0 + s;
            if ((m & 1) == 0) Quad(v, c, t, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), cf);
            if ((m & 2) == 0) Quad(v, c, t, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), cf);
            if ((m & 4) == 0) Quad(v, c, t, new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), cs);
            if ((m & 8) == 0) Quad(v, c, t, new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), cs);
            if ((m & 16) == 0) Quad(v, c, t, new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), ct);
        }

        Mesh BuildVox(Wall w, Mesh reuse)
        {
            var v = w.vox; int nx = v.nx, ny = v.ny, nz = v.nz; float s = 1f / v.k;
            V.Clear(); C.Clear(); T.Clear();
            for (int iz = 0; iz < nz; iz++) for (int iy = 0; iy < ny; iy++) for (int ix = 0; ix < nx; ix++)
            {
                int i = ix + nx * (iy + ny * iz); if (v.alive[i] == 0) continue;
                int m = 0;
                if (A(v, ix, iy, iz - 1)) m |= 1; if (A(v, ix, iy, iz + 1)) m |= 2; if (A(v, ix - 1, iy, iz)) m |= 4; if (A(v, ix + 1, iy, iz)) m |= 8; if (A(v, ix, iy + 1, iz)) m |= 16;
                if (m == 31) continue;
                Cube(V, C, T, (float)w.x + ix * s, iy * s, (float)w.z + iz * s, s, Col(v.cs[i * 3]), Col(v.cs[i * 3 + 1]), Col(v.cs[i * 3 + 2]), m);
            }
            var mesh = reuse != null ? reuse : new Mesh { name = "Crumbled wall" };
            mesh.Clear(); mesh.indexFormat = V.Count > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(V); mesh.SetColors(C); mesh.SetTriangles(T, 0); mesh.RecalculateBounds();
            return mesh;
        }
        static bool A(Vox v, int x, int y, int z) { return x >= 0 && x < v.nx && y >= 0 && y < v.ny && z >= 0 && z < v.nz && v.alive[x + v.nx * (y + v.ny * z)] != 0; }

        void LateUpdate()
        {
            if (world == null) return;
            // 1) crumbled bodies: (re)build the mesh when the body is new, was re-voxelized, or a pixel changed
            seen.Clear();
            foreach (var b in world.All())
            {
                if (b.vox == null) continue;
                seen.Add(b);
                BodyMesh bm;
                if (!bodies.TryGetValue(b, out bm)) { bm = new BodyMesh(); bm.go = new GameObject("Crumbled wall " + b.id); bm.go.transform.SetParent(transform, false); bm.go.AddComponent<MeshFilter>(); bm.go.AddComponent<MeshRenderer>().sharedMaterial = mat; bodies[b] = bm; }
                if (bm.vox != b.vox || bm.rev != b.vox.rev)
                {
                    bm.mesh = BuildVox(b, bm.mesh); bm.go.GetComponent<MeshFilter>().sharedMesh = bm.mesh; bm.vox = b.vox; bm.rev = b.vox.rev;
                }
            }
            // 2) drop meshes of bodies that were repaired, deleted or replaced
            List<Wall> gone = null;
            foreach (var kv in bodies) if (!seen.Contains(kv.Key)) { if (gone == null) gone = new List<Wall>(); gone.Add(kv.Key); }
            if (gone != null) foreach (var g in gone) { var bm = bodies[g]; if (bm.mesh != null) Destroy(bm.mesh); Destroy(bm.go); bodies.Remove(g); }

            // 3) debris + bullets: rebuilt every frame (they move)
            V.Clear(); C.Clear(); T.Clear();
            foreach (var d in world.debris) { float h = (float)d.s / 2f; Cube(V, C, T, (float)d.x - h, (float)d.y - h, (float)d.z - h, (float)d.s, Col(d.cF), Col(d.cS), Col(d.cT), 0); }
            foreach (var b in world.bullets) { float h = (float)b.s / 2f; Cube(V, C, T, (float)b.x - h, (float)b.y - h, (float)b.z - h, (float)b.s, Col(b.cF), Col(b.cS), Col(b.cT), 0); }
            dynMesh.Clear();
            if (V.Count > 0) { dynMesh.SetVertices(V); dynMesh.SetColors(C); dynMesh.SetTriangles(T, 0); dynMesh.RecalculateBounds(); }
        }
    }
}