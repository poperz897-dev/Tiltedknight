using System.Collections.Generic;
using UnityEngine;

namespace TiltedKnight.Gameplay
{
    /// <summary>Marks a wall collider with the wall's id (used for picking, like the JS hits[] list).</summary>
    public class WallRef : MonoBehaviour { public int id; }

    /// <summary>
    /// Draws the walls of a GameWorld the way drawBox() does in WebPreview/index.html: each wall body is a box whose front/back faces
    /// are the wall colour x0.8, whose side faces are x0.6 and whose top is x1.0 (shade(), Math.round). A pillar wall is three bodies
    /// (post, span, post) from GameWorld.Bodies(), already tinted by the C# port. The JS paints back-to-front by hand; here the depth
    /// buffer does it. Call Rebuild() after any change to world.walls (and after a wall is first hit, so its box is replaced by pixels).
    /// </summary>
    public class WallRenderer : MonoBehaviour
    {
        public GameWorld world;
        readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();

        Material MatFor(string hex, float f)
        {
            int n = System.Convert.ToInt32(hex.Substring(1), 16);
            int r = Mathf.Min(255, Mathf.FloorToInt(((n >> 16) & 255) * f + 0.5f));
            int g = Mathf.Min(255, Mathf.FloorToInt(((n >> 8) & 255) * f + 0.5f));
            int b = Mathf.Min(255, Mathf.FloorToInt((n & 255) * f + 0.5f));
            int key = (r << 16) | (g << 8) | b;
            Material m;
            if (!mats.TryGetValue(key, out m))
            {
                m = new Material((Shader.Find("TiltedKnight/ProjectColor") ?? Shader.Find("Unlit/Color"))) { color = new Color32((byte)r, (byte)g, (byte)b, 255) };
                mats[key] = m;
            }
            return m;
        }

        public void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                var mf = c.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
                c.SetActive(false); Destroy(c);
            }
            if (world == null) return;
            foreach (var w in world.walls)
                foreach (var b in world.Bodies(w))
                    if (b.vox == null) Build(w.id, b);   // a crumbled body is drawn pixel by pixel by CrumbleRenderer
        }

        // two windings: two-sided, the depth test hides what the JS would not draw
        static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 bb, Vector3 c, Vector3 d)
        {
            int i = v.Count; v.Add(a); v.Add(bb); v.Add(c); v.Add(d);
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        void Build(int id, Wall b)
        {
            float x0 = (float)b.x, x1 = (float)(b.x + b.w), z0 = (float)b.z, z1 = (float)(b.z + b.d), h = (float)b.h;
            var v = new List<Vector3>(); var tf = new List<int>(); var ts = new List<int>(); var tt = new List<int>();
            Quad(v, tf, new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, h, z0), new Vector3(x0, h, z0));
            Quad(v, tf, new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, h, z1), new Vector3(x0, h, z1));
            Quad(v, ts, new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x0, h, z1), new Vector3(x0, h, z0));
            Quad(v, ts, new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x1, h, z1), new Vector3(x1, h, z0));
            Quad(v, tt, new Vector3(x0, h, z0), new Vector3(x0, h, z1), new Vector3(x1, h, z1), new Vector3(x1, h, z0));
            var mesh = new Mesh { name = "Wall" + id };
            mesh.SetVertices(v); mesh.subMeshCount = 3;
            mesh.SetTriangles(tf, 0); mesh.SetTriangles(ts, 1); mesh.SetTriangles(tt, 2);
            mesh.RecalculateBounds();

            var go = new GameObject("Wall " + id);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { MatFor(b.col, 0.8f), MatFor(b.col, 0.6f), MatFor(b.col, 1f) };
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3((x0 + x1) / 2f, h / 2f, (z0 + z1) / 2f); bc.size = new Vector3(x1 - x0, h, z1 - z0);
            go.AddComponent<WallRef>().id = id;
        }
    }
}
