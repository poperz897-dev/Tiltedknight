using System.Collections;
using TiltedKnight.Core;
using TiltedKnight.World;
using UnityEngine;

namespace TiltedKnight.Demo
{
    /// <summary>
    /// Press Play in any (even empty) scene: builds a camera and bakes a patch of the frozen biome with the painted-snow look.
    /// A slider on screen sets the snow height (thickness of the front face), same as the preview's "Snow height" slider.
    /// </summary>
    public class SnowDemo : MonoBehaviour
    {
        const double CenterX = -13, CenterZ = -235;   // a spot deep inside the ice biome in the web preview
        const int TilesW = 48, TilesH = 28, Ppu = 16; // region size in tiles, pixels per tile

        SnowField field;
        Texture2D tex;
        SpriteRenderer sr;
        float height = 0.26f;
        Coroutine baking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindObjectOfType<SnowDemo>() != null) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("TK_")) return; // gallery scenes made by the preview builder
            new GameObject("SnowDemo").AddComponent<SnowDemo>();
        }

        void Start()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = TilesH * 0.5f;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.backgroundColor = new Color(0.62f, 0.8f, 0.9f);
            cam.clearFlags = CameraClearFlags.SolidColor;

            field = new SnowField { Up = height };
            tex = new Texture2D(TilesW * Ppu, TilesH * Ppu, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), Ppu);
            var holder = new GameObject("FrozenGround");
            sr = holder.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            Rebake();
        }

        void Rebake()
        {
            if (baking != null) StopCoroutine(baking);
            field.Up = height;
            baking = StartCoroutine(Bake());
        }

        /// <summary>Row by row over several frames, so the editor never freezes.</summary>
        IEnumerator Bake()
        {
            int w = tex.width, h = tex.height;
            double zMax = CenterZ + TilesH * 0.5, xMin = CenterX - TilesW * 0.5;
            var row = new Color32[w];
            const int rowsPerFrame = 12;
            for (int py = 0; py < h; py++)
            {
                double wz = zMax - (py + 0.5) / Ppu;   // texture y goes up, world z goes down the screen
                for (int px = 0; px < w; px++)
                {
                    double wx = xMin + (px + 0.5) / Ppu;
                    Rgb c = IceGround.Colour(field, wx, wz);
                    row[px] = new Color32(Clamp(c.R), Clamp(c.G), Clamp(c.B), 255);
                }
                tex.SetPixels32(0, py, w, 1, row);
                if (py % rowsPerFrame == rowsPerFrame - 1) { tex.Apply(false); yield return null; }
            }
            tex.Apply(false);
            baking = null;
        }

        static byte Clamp(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v); }

        void OnGUI()
        {
            GUI.Label(new Rect(16, 12, 320, 22), "Snow height (tiles): " + height.ToString("0.00"));
            float nh = GUI.HorizontalSlider(new Rect(16, 36, 240, 20), height, 0f, 0.6f);
            if (Mathf.Abs(nh - height) > 0.001f) { height = nh; }
            if (Event.current.type == EventType.MouseUp && Mathf.Abs((float)field.Up - height) > 0.001f) Rebake();
        }
    }
}
