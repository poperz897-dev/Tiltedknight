using UnityEngine;
using TiltedKnight.World;

namespace TiltedKnight.Gameplay
{
    /// <summary>
    /// The player of the web game, in Unity. In WebPreview/index.html the player is a logical point (pl.x, pl.z) moved by move(dt)
    /// and drawn by drawPlayer() as a black ring (radius .25, white outline) plus a white pole .9 tall. There is no sprite and no
    /// animation in the original, so none is invented here. The marker is hidden by default and toggled with P (showPl).
    /// Movement is GameWorld.Move (already ported + parity-tested): WASD or arrows, 4 tiles/s, axis-separated collision.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public bool showMarker = false;          // JS: let showPl=false
        [Tooltip("Leave disabled until the playable character is implemented.")]
        public bool gameplayEnabled;
        GameWorld world;

        // Keep the logical world alive even if Unity invokes a dependent component
        // before this component's Awake (or after a scene/domain reload).
        public GameWorld World
        {
            get
            {
                if (world == null) world = new GameWorld();
                return world;
            }
        }

        const int RING = 20;                     // JS: 20-point ring
        const float RING_R = 0.25f, POLE_H = 0.9f;
        GameObject disc, outline, pole;
        Mesh markerMesh;
        Material markerBlackMaterial, markerWhiteMaterial;
        Renderer[] projectionRenderers;
        MaterialPropertyBlock projectionBlock;

        public Vector2 Position
        {
            get
            {
                EnsureWorld();
                GameWorld current = World;
                return new Vector2((float)current.plX, (float)current.plZ);
            }
        }

        public void EnsureWorld()
        {
            if (world == null) world = new GameWorld();
        }

        public void Teleport(Vector2 position)
        {
            EnsureWorld();
            World.plX = position.x;
            World.plZ = position.y;
            Sync();
        }

        void Awake()
        {
            // The current Unity port has no playable character yet. A scene may
            // still contain this placeholder component; keep it inert by default.
            if (!gameplayEnabled) { enabled = false; return; }
            EnsureWorld();             // plX = plZ = 0.5 like the JS `pl`
            BuildMarker();
            projectionRenderers = GetComponentsInChildren<Renderer>(true);
            projectionBlock = new MaterialPropertyBlock();
            ApplyVisibility();
            Sync();
        }

        void Update()
        {
            if (!gameplayEnabled) return;
            EnsureWorld();
            // JS frame(): dt = min(.05, elapsed); move(dt)
            double dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            bool r = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
            bool l = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
            bool u = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
            bool d = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            World.Move(dt, r, l, u, d);

            if (Input.GetKeyDown(KeyCode.P)) { showMarker = !showMarker; ApplyVisibility(); }   // JS: KeyP toggles showPl
            Sync();
        }

        void Sync()
        {
            EnsureWorld();
            float groundY = GroundElevation.YAt(World.plX, World.plZ, World.COVER);
            transform.position = new Vector3((float)World.plX, groundY, (float)World.plZ);
            if (projectionRenderers == null || projectionBlock == null) return;
            foreach (var renderer in projectionRenderers)
            {
                renderer.GetPropertyBlock(projectionBlock);
                projectionBlock.SetFloat("_TKGroundY", groundY);
                renderer.SetPropertyBlock(projectionBlock);
            }
        }
        void ApplyVisibility() { disc.SetActive(showMarker); outline.SetActive(showMarker); pole.SetActive(showMarker); }

        void OnDestroy()
        {
            if (markerMesh != null) Destroy(markerMesh);
            if (markerBlackMaterial != null) Destroy(markerBlackMaterial);
            if (markerWhiteMaterial != null) Destroy(markerWhiteMaterial);
        }

        void BuildMarker()
        {
            Shader sh = Shader.Find("Sprites/Default");
            markerBlackMaterial = new Material(Shader.Find("TiltedKnight/ProjectColor") ?? sh) { color = Color.black, renderQueue = 3000 };
            markerWhiteMaterial = new Material(Shader.Find("TiltedKnight/ProjectColor") ?? sh) { color = Color.white, renderQueue = 3001 };
            const float lift = 0.02f;            // keeps the ring off the ground quads (no z-fight)

            // filled ring (black)
            var verts = new Vector3[RING + 1]; var tris = new int[RING * 3];
            verts[0] = new Vector3(0, lift, 0);
            for (int i = 0; i < RING; i++)
            {
                float t = i / (float)RING * 6.2832f;
                verts[i + 1] = new Vector3(Mathf.Cos(t) * RING_R, lift, Mathf.Sin(t) * RING_R);
                tris[i * 3] = 0; tris[i * 3 + 1] = (i + 1) % RING + 1; tris[i * 3 + 2] = i + 1;   // clockwise seen from above = faces up
            }
            markerMesh = new Mesh { name = "PlayerRing", vertices = verts, triangles = tris };
            markerMesh.RecalculateNormals(); markerMesh.RecalculateBounds();
            disc = new GameObject("PlayerRingFill"); disc.transform.SetParent(transform, false);
            disc.AddComponent<MeshFilter>().sharedMesh = markerMesh;
            disc.AddComponent<MeshRenderer>().sharedMaterial = markerBlackMaterial;

            // white outline
            outline = new GameObject("PlayerRingOutline"); outline.transform.SetParent(transform, false);
            var lr = outline.AddComponent<LineRenderer>();
            lr.useWorldSpace = false; lr.loop = true; lr.positionCount = RING;
            lr.widthMultiplier = 0.03f; lr.sharedMaterial = markerWhiteMaterial;
            for (int i = 0; i < RING; i++)
            {
                float t = i / (float)RING * 6.2832f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(t) * RING_R, lift + 0.001f, Mathf.Sin(t) * RING_R));
            }

            // white pole, ground to .9 up
            pole = new GameObject("PlayerPole"); pole.transform.SetParent(transform, false);
            var pl = pole.AddComponent<LineRenderer>();
            pl.useWorldSpace = false; pl.positionCount = 2; pl.widthMultiplier = 0.03f; pl.sharedMaterial = markerWhiteMaterial;
            pl.SetPosition(0, new Vector3(0, lift, 0)); pl.SetPosition(1, new Vector3(0, POLE_H, 0));
        }
    }
}
