using System.Collections.Generic;
using TiltedKnight.Gameplay;
using TiltedKnight.MapPreview;
using TiltedKnight.World;
using UnityEngine;

namespace TiltedKnight.MapPreview
{
    /// <summary>
    /// The web game's camera, in Unity: perspective, vertical FOV 22, floor angle 44 deg, distance 36, looking at a ground point.
    /// World axes are the game's: x = right, z = up the screen (north). One game tile = one Unity unit.
    /// Controls: WASD/arrows or drag (any mouse button) = move, wheel = zoom, T = top-down / tilted, 1-5 = jump to a biome,
    /// 0 = spawn, G = berry grove, H = hide/show props, J = hide/show the high-detail hub ground.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class MapCameraRig : MonoBehaviour
    {
        public float pitch = 44f, dist = 36f;
        public Vector2 focus = new Vector2(0.5f, 3.5f);   // ground point at the centre of the screen (x, z)
        public Transform propsRoot, hiRoot;
        public JumpPoint[] jumps;
        public Vector2 spawn, grove;
        public float lookZ = 3f;
        /// <summary>When set, the camera follows the player like the web game (focus = player + pan + LOOK_Z); WASD/arrows then move the player, drag pans, C / Home recentres.</summary>
        public PlayerController follow;
        Vector2 pan;
        public bool mouseBlocked;      // set by GameController while the pointer is over the menu / HUD
        public bool propsLocked = true;
        public float propsScale { get; private set; } = 1f;
        readonly Dictionary<Transform, Vector3> propBaseScales = new Dictionary<Transform, Vector3>();
        bool propScalesCached;
        public bool propDragging { get; private set; }
        Transform draggedProp;
        Vector2 propOffset;
        bool leftMoved; Vector2 downPx;

        Camera cam;
        bool dragging;
        Vector2 anchor;
        float tiltedPitch = 44f;
        bool showHelp = true;

        void Awake() { cam = GetComponent<Camera>(); tiltedPitch = pitch; }

        public void Apply()
        {
            if (cam == null) cam = GetComponent<Camera>();
            float p = pitch * Mathf.Deg2Rad;
            transform.position = new Vector3(focus.x, Mathf.Sin(p) * dist, focus.y - Mathf.Cos(p) * dist);
            transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            cam.nearClipPlane = Mathf.Clamp(dist * 0.1f, 0.5f, 40f);   // keeps the depth buffer precise when zoomed far out
            if (hiRoot != null && Application.isPlaying) hiRoot.gameObject.SetActive(dist < 400f && hiOn);
        }

        bool hiOn = true;

        public bool TryBeginPropDrag(Vector2 screenPosition, bool overUi)
        {
            if (overUi || propsLocked || propsRoot == null || !propsRoot.gameObject.activeInHierarchy) return false;
            Ray ray = cam.ScreenPointToRay(screenPosition);
            float best = float.MaxValue;
            Transform chosen = null;
            foreach (Transform child in propsRoot)
            {
                var sr = child.GetComponent<SpriteRenderer>();
                if (sr == null || !sr.enabled) continue;
                float distance;
                if (sr.bounds.IntersectRay(ray, out distance) && distance < best)
                { best = distance; chosen = child; }
            }
            if (chosen == null) return false;
            Vector2 ground;
            if (!GroundUnderMouse(out ground)) return false;
            draggedProp = chosen;
            propOffset = new Vector2(chosen.position.x - ground.x, chosen.position.z - ground.y);
            propDragging = true;
            return true;
        }

        bool MoveDraggedProp()
        {
            if (!propDragging) return false;
            if (!Input.GetMouseButton(0) || draggedProp == null)
            { propDragging = false; draggedProp = null; return true; }
            Vector2 ground;
            if (GroundUnderMouse(out ground))
            {
                float px = ground.x + propOffset.x, pz = ground.y + propOffset.y;
                draggedProp.position = new Vector3(px, -(float)ForestGround.DipAt(px, pz), pz);
            }
            return true;
        }

        bool GroundUnderMouse(out Vector2 v)
        {
            v = Vector2.zero;
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            float planeY = 0f, t = 0f;
            Vector3 h = Vector3.zero;
            // Match GameController's terrain-aware picking: resolve the ray against the local dip field.
            for (int i = 0; i < 4; i++)
            {
                Plane plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
                if (!plane.Raycast(ray, out t)) return false;
                h = ray.GetPoint(t);
                planeY = -(float)ForestGround.DipAt(h.x, h.z);
            }
            v = new Vector2(h.x, h.z);
            return true;
        }

        void SetPitch(float value)
        {
            pitch = value;
            if (propsRoot != null)
            {
                Quaternion q = Quaternion.Euler(pitch, 0f, 0f);
                foreach (Transform c in propsRoot) c.rotation = q;
            }
        }

        void JumpTo(float x, float z)
        {
            if (follow != null)
            {
                follow.Teleport(new Vector2(x, z));
                pan = Vector2.zero;
                ClampPan();
                return;
            }
            focus = new Vector2(x, z + lookZ);
        }

        public void SetFloorPitch(float value)
        {
            SetPitch(value);
            Apply();
        }

        /// <summary>Apply the browser preview-size control without moving props or changing their spacing.</summary>
        public void SetPropsScale(float value)
        {
            propsScale = Mathf.Clamp(value, 0.4f, 2.5f);
            if (propsRoot == null) return;
            if (!propScalesCached)
            {
                foreach (Transform child in propsRoot)
                    propBaseScales[child] = child.localScale;
                propScalesCached = true;
            }
            foreach (Transform child in propsRoot)
            {
                Vector3 baseScale;
                if (propBaseScales.TryGetValue(child, out baseScale))
                    child.localScale = baseScale * propsScale;
            }
        }

        public void JumpToSpawn() { JumpTo(spawn.x, spawn.y); }
        public void JumpToGrove() { JumpTo(grove.x + 0.5f, grove.y - 4.5f); }

        // JS clampPan(): keep the camera target inside the map
        void ClampPan()
        {
            Vector2 p = follow.Position;
            pan.x = Mathf.Clamp(pan.x, GameWorld.X0 - p.x, GameWorld.X0 + GameWorld.MAP_W - p.x);
            pan.y = Mathf.Clamp(pan.y, GameWorld.Z0 - p.y, GameWorld.Z0 + GameWorld.MAP_H - p.y);
        }

        void Update()
        {
            if (cam == null) cam = GetComponent<Camera>();

            if (follow == null)
            {
                float speed = 14f * (dist / 36f) * (Input.GetKey(KeyCode.LeftShift) ? 3f : 1f);
                Vector2 mv = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                focus += mv * speed * Time.unscaledDeltaTime;
            }

            float sc = mouseBlocked ? 0f : Input.mouseScrollDelta.y;
            if (Mathf.Abs(sc) > 0.01f) dist = Mathf.Clamp(dist * Mathf.Pow(0.88f, sc), 4f, 900f);

            bool propWasDragging = MoveDraggedProp();
            bool down = !propWasDragging && (Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2));
            if (follow != null)
            {
                bool left = Input.GetMouseButton(0);
                if (Input.GetMouseButtonDown(0)) { leftMoved = false; downPx = Input.mousePosition; }
                if (left && !leftMoved && ((Vector2)Input.mousePosition - downPx).magnitude > 6f) leftMoved = true;   // JS: pd.moved after 6 px
                if (!left) leftMoved = false;
                down = !propWasDragging && (Input.GetMouseButton(2) || (left && leftMoved));
                if (mouseBlocked && !dragging) down = false;
            }
            if (!down) dragging = false;
            else
            {
                Vector2 hit;
                if (GroundUnderMouse(out hit))
                {
                    if (!dragging) { dragging = true; anchor = hit; }
                    else if (follow != null) { pan += anchor - hit; ClampPan(); }
                    else focus += anchor - hit;
                }
            }

            if (Input.GetKeyDown(KeyCode.T)) SetPitch(pitch > 80f ? tiltedPitch : 90f);
            if (Input.GetKeyDown(KeyCode.H) && propsRoot != null && follow == null) propsRoot.gameObject.SetActive(!propsRoot.gameObject.activeSelf);
            if (Input.GetKeyDown(KeyCode.J)) hiOn = !hiOn;
            if (Input.GetKeyDown(KeyCode.F1)) showHelp = !showHelp;
            if (Input.GetKeyDown(KeyCode.Alpha0)) JumpTo(spawn.x, spawn.y);
            if (Input.GetKeyDown(KeyCode.G)) JumpToGrove();
            if (jumps != null)
                for (int i = 0; i < jumps.Length && i < 5; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) JumpTo(jumps[i].x, jumps[i].z);

            if (follow != null)
            {
                if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Home)) pan = Vector2.zero;   // JS: C / Home recentre
                ClampPan();
                focus = follow.Position + pan + new Vector2(0f, lookZ);
            }

            Apply();
        }

        void OnGUI()
        {
            if (!showHelp) { GUI.Label(new Rect(10, 8, 300, 20), "F1: help"); return; }
            Vector2 g;
            string where = GroundUnderMouse(out g) ? "  cursor tile x " + g.x.ToString("0.0") + "  z " + g.y.ToString("0.0") : "";
            GUI.Box(new Rect(8, 8, 520, 92), "");
            GUI.Label(new Rect(14, 10, 510, 20), "Tilted Knight map   zoom " + dist.ToString("0") + where);
            GUI.Label(new Rect(14, 30, 510, 20), "WASD / drag = move   wheel = zoom   T = top-down   Shift = fast");
            string jl = "";
            if (jumps != null) for (int i = 0; i < jumps.Length && i < 5; i++) jl += (i + 1) + " " + jumps[i].name + "   ";
            GUI.Label(new Rect(14, 50, 510, 20), jl);
            GUI.Label(new Rect(14, 70, 510, 20), "0 spawn   G berry grove   H props on/off   J hub detail on/off   F1 hide");
        }
    }
}
