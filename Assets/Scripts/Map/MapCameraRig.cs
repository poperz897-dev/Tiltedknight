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
        public float pitch = 44f, wallPitch = 44f, dist = 36f;
        public bool linkFloorWall = true;
        public Vector2 focus = new Vector2(0.5f, 3.5f);   // ground point at the centre of the screen (x, z)
        public Transform propsRoot, shadowRoot, hiRoot;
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
        readonly Dictionary<Transform, Vector3> shadowBaseScales = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Transform, Vector3> shadowBasePositions = new Dictionary<Transform, Vector3>();
        bool propScalesCached;
        public bool propDragging { get; private set; }
        Transform draggedProp;
        Vector2 propOffset;
        bool leftMoved; Vector2 downPx;

        Camera cam;
        bool dragging;
        Vector2 anchor;
        float tiltedPitch = 44f, tiltedWallPitch = 44f;
        bool topDown;
        bool showHelp = true;
        MapLiveGround liveGround;
        float lastSnowUp = float.NaN, lastDipAmount = float.NaN;
        bool lastDipOn, lastCover;
        int lastGroundRevision = -1;

        struct PropStartState
        {
            public Transform transform;
            public Vector3 position;
            public Vector3 scale;
            public Quaternion rotation;
            public int sortingOrder;
        }
        readonly List<PropStartState> initialProps = new List<PropStartState>();

        void Awake()
        {
            cam = GetComponent<Camera>();
            liveGround = GetComponent<MapLiveGround>();
            tiltedPitch = pitch;
            tiltedWallPitch = wallPitch;
            if (linkFloorWall) wallPitch = pitch;
            CaptureInitialProps();
        }

        public void CaptureInitialProps()
        {
            initialProps.Clear();
            propBaseScales.Clear();
            shadowBaseScales.Clear();
            shadowBasePositions.Clear();
            propScalesCached = false;
            if (shadowRoot != null)
                foreach (Transform shadow in shadowRoot)
                    if (shadow != null)
                    {
                        shadowBaseScales[shadow] = shadow.localScale;
                        shadowBasePositions[shadow] = shadow.position;
                    }
            if (propsRoot == null) return;
            foreach (Transform child in propsRoot)
            {
                var sr = child.GetComponent<SpriteRenderer>();
                if (sr == null) continue;
                initialProps.Add(new PropStartState
                {
                    transform = child,
                    position = child.position,
                    scale = child.localScale,
                    rotation = child.rotation,
                    sortingOrder = sr.sortingOrder
                });
            }
        }

        /// <summary>
        /// Restore the baked, fixed-seed browser scatter after props have been moved or resized.
        /// The browser's current PG/WP seed pair is fixed, so its scatter resolves to this same layout.
        /// User-added image props are not part of this snapshot and are left in place.
        /// </summary>
        public int ResetPropsToBakedLayout()
        {
            int restored = 0;
            bool cover = follow == null || follow.World == null || follow.World.COVER;
            foreach (var state in initialProps)
            {
                if (state.transform == null) continue;
                state.transform.position = new Vector3(state.position.x,
                    GroundElevation.YAt(state.position.x, state.position.z, cover), state.position.z);
                state.transform.rotation = state.rotation;
                Vector3 baseScale;
                if (!propBaseScales.TryGetValue(state.transform, out baseScale))
                {
                    baseScale = state.scale;
                    propBaseScales[state.transform] = baseScale;
                }
                state.transform.localScale = baseScale * propsScale;
                var sr = state.transform.GetComponent<SpriteRenderer>();
                if (sr != null) sr.sortingOrder = Mathf.RoundToInt(-state.position.z * 50f);
                restored++;
            }
            return restored;
        }

        public void Apply()
        {
            if (cam == null) cam = GetComponent<Camera>();
            float p = pitch * Mathf.Deg2Rad;
            transform.position = new Vector3(focus.x, Mathf.Sin(p) * dist, focus.y - Mathf.Cos(p) * dist);
            transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            cam.nearClipPlane = Mathf.Clamp(dist * 0.1f, 0.5f, 40f);
            if (hiRoot != null && Application.isPlaying) hiRoot.gameObject.SetActive(dist < 400f && hiOn);
            UpdateProjectionMatrices();
        }

        public Vector3 WallCameraPosition
        {
            get
            {
                float a = wallPitch * Mathf.Deg2Rad;
                return new Vector3(focus.x, Mathf.Sin(a) * dist, focus.y - Mathf.Cos(a) * dist);
            }
        }

        static Matrix4x4 ViewAt(Vector3 position, Quaternion rotation)
        {
            return Matrix4x4.Scale(new Vector3(1f, 1f, -1f))
                * Matrix4x4.TRS(position, rotation, Vector3.one).inverse;
        }

        void UpdateProjectionMatrices()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null) return;
            Matrix4x4 gpuProjection = GL.GetGPUProjectionMatrix(cam.projectionMatrix, cam.targetTexture != null);
            Matrix4x4 floorView = ViewAt(transform.position, transform.rotation);
            float a = wallPitch * Mathf.Deg2Rad;
            Vector3 wallPosition = new Vector3(focus.x, Mathf.Sin(a) * dist, focus.y - Mathf.Cos(a) * dist);
            Quaternion wallRotation = Quaternion.Euler(wallPitch, 0f, 0f);
            Shader.SetGlobalMatrix("_TKFloorVP", gpuProjection * floorView);
            Shader.SetGlobalMatrix("_TKWallVP", gpuProjection * ViewAt(wallPosition, wallRotation));
            bool independent = !linkFloorWall && Mathf.Abs(wallPitch - pitch) > 0.001f;
            Shader.SetGlobalFloat("_TKProjectIndependent", independent ? 1f : 0f);
        }

        void OnPreCull()
        {
            UpdateProjectionMatrices();
        }

        Vector3 ProjectAtPitch(Vector3 world, float angle)
        {
            float a = angle * Mathf.Deg2Rad;
            float sn = Mathf.Sin(a), cs = Mathf.Cos(a);
            Vector3 cp = new Vector3(focus.x, sn * dist, focus.y - cs * dist);
            float dy = world.y - cp.y, dz = world.z - cp.z;
            float depth = Mathf.Max(0.3f, -dy * sn + dz * cs);
            float vertical = dy * cs + dz * sn;
            float focal = (cam.pixelRect.height * 0.5f) / Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * 0.5f);
            Rect r = cam.pixelRect;
            return new Vector3(r.xMin + r.width * 0.5f + (world.x - cp.x) * focal / depth,
                r.yMin + r.height * 0.5f + vertical * focal / depth, depth);
        }

        public Vector3 ProjectWorldToScreen(Vector3 world)
        {
            if (cam == null) cam = GetComponent<Camera>();
            Vector3 floorPoint = cam.WorldToScreenPoint(world);
            if (linkFloorWall || Mathf.Abs(wallPitch - pitch) < 0.001f || Mathf.Abs(world.y) < 0.000001f)
                return floorPoint;
            Vector3 ground = new Vector3(world.x, 0f, world.z);
            Vector3 floorGround = cam.WorldToScreenPoint(ground);
            Vector3 wallPoint = ProjectAtPitch(world, wallPitch);
            Vector3 wallGround = ProjectAtPitch(ground, wallPitch);
            return new Vector3(floorGround.x + wallPoint.x - wallGround.x,
                floorGround.y + wallPoint.y - wallGround.y, floorGround.z + wallPoint.z - wallGround.z);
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
                bool cover = follow == null || follow.World == null || follow.World.COVER;
                draggedProp.position = new Vector3(px, GroundElevation.YAt(px, pz, cover), pz);
                var sprite = draggedProp.GetComponent<SpriteRenderer>();
                if (sprite != null) sprite.sortingOrder = Mathf.RoundToInt(-pz * 50f);
            }
            return true;
        }

        bool GroundUnderMouse(out Vector2 v)
        {
            return TryGetGroundPoint(Input.mousePosition, out v);
        }

        public bool TryGetGroundPoint(Vector2 screenPosition, out Vector2 v)
        {
            v = Vector2.zero;
            if (cam == null) cam = GetComponent<Camera>();
            bool independent = !linkFloorWall && Mathf.Abs(wallPitch - pitch) > 0.001f;
            Ray ray = cam.ScreenPointToRay(screenPosition);
            float t;
            if (!independent)
            {
                float planeY = 0f;
                Vector3 h = Vector3.zero;
                for (int i = 0; i < 4; i++)
                {
                    Plane plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
                    if (!plane.Raycast(ray, out t) || t < 0f) return false;
                    h = ray.GetPoint(t);
                    bool cover = follow == null || follow.World == null || follow.World.COVER;
                    planeY = GroundElevation.YAt(h.x, h.z, cover);
                }
                v = new Vector2(h.x, h.z);
                return true;
            }

            // Solve the browser's mixed projection against the actual ground elevation.
            Plane basePlane = new Plane(Vector3.up, Vector3.zero);
            if (!basePlane.Raycast(ray, out t) || t < 0f) return false;
            Vector3 seed = ray.GetPoint(t);
            Vector2 xz = new Vector2(seed.x, seed.z);
            bool coverMode = follow == null || follow.World == null || follow.World.COVER;
            for (int iteration = 0; iteration < 12; iteration++)
            {
                float y = GroundElevation.YAt(xz.x, xz.y, coverMode);
                Vector3 world = new Vector3(xz.x, y, xz.y);
                Vector3 screen = ProjectWorldToScreen(world);
                Vector2 error = new Vector2(screen.x - screenPosition.x, screen.y - screenPosition.y);
                if (error.sqrMagnitude < 0.01f) { v = xz; return screen.z > 0f; }

                const float step = 0.04f;
                float yx = GroundElevation.YAt(xz.x + step, xz.y, coverMode);
                float yz = GroundElevation.YAt(xz.x, xz.y + step, coverMode);
                Vector3 sx = ProjectWorldToScreen(new Vector3(xz.x + step, yx, xz.y));
                Vector3 sz = ProjectWorldToScreen(new Vector3(xz.x, yz, xz.y + step));
                float ax = (sx.x - screen.x) / step, ay = (sx.y - screen.y) / step;
                float bx = (sz.x - screen.x) / step, by = (sz.y - screen.y) / step;
                float determinant = ax * by - bx * ay;
                if (Mathf.Abs(determinant) < 0.0001f) return false;
                float dx = (error.x * by - bx * error.y) / determinant;
                float dz = (ax * error.y - error.x * ay) / determinant;
                float magnitude = Mathf.Sqrt(dx * dx + dz * dz);
                if (magnitude > 32f) { float scale = 32f / magnitude; dx *= scale; dz *= scale; }
                xz.x -= dx;
                xz.y -= dz;
            }
            float finalY = GroundElevation.YAt(xz.x, xz.y, coverMode);
            Vector3 finalScreen = ProjectWorldToScreen(new Vector3(xz.x, finalY, xz.y));
            if (new Vector2(finalScreen.x - screenPosition.x, finalScreen.y - screenPosition.y).sqrMagnitude > 1f)
                return false;
            v = xz;
            return finalScreen.z > 0f;
        }

        void ApplyPropPitch()
        {
            if (propsRoot == null) return;
            Quaternion q = Quaternion.Euler(pitch, 0f, 0f);
            foreach (Transform child in propsRoot) child.rotation = q;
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
            pitch = Mathf.Clamp(value, 20f, 90f);
            if (pitch < 80f) tiltedPitch = pitch;
            if (linkFloorWall)
            {
                wallPitch = pitch;
                if (wallPitch < 80f) tiltedWallPitch = wallPitch;
            }
            topDown = pitch >= 89.5f && wallPitch >= 89.5f;
            ApplyPropPitch();
            Apply();
        }

        public void SetWallPitch(float value)
        {
            wallPitch = Mathf.Clamp(value, 20f, 90f);
            if (wallPitch < 80f) tiltedWallPitch = wallPitch;
            topDown = pitch >= 89.5f && wallPitch >= 89.5f;
            Apply();
        }

        public void SetFloorWallLinked(bool linked)
        {
            linkFloorWall = linked;
            if (linked)
            {
                wallPitch = pitch;
                if (wallPitch < 80f) tiltedWallPitch = wallPitch;
            }
            topDown = pitch >= 89.5f && wallPitch >= 89.5f;
            Apply();
        }

        void ToggleTopDown()
        {
            if (!topDown)
            {
                if (pitch < 80f) tiltedPitch = pitch;
                if (wallPitch < 80f) tiltedWallPitch = wallPitch;
                pitch = 90f;
                wallPitch = 90f;
                topDown = true;
            }
            else
            {
                pitch = tiltedPitch;
                wallPitch = linkFloorWall ? pitch : tiltedWallPitch;
                topDown = false;
            }
            ApplyPropPitch();
            Apply();
        }

        public void ResetViewToProjectValues()
        {
            linkFloorWall = true;
            tiltedPitch = 44f;
            tiltedWallPitch = 44f;
            pitch = 44f;
            wallPitch = 44f;
            topDown = false;
            dist = 36f;
            ApplyPropPitch();
            if (cam == null) cam = GetComponent<Camera>();
            if (cam != null) cam.fieldOfView = 22f;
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
                if (!propBaseScales.TryGetValue(child, out baseScale))
                {
                    baseScale = child.localScale;
                    propBaseScales[child] = baseScale;
                }
                child.localScale = baseScale * propsScale;
            }
            if (shadowRoot != null)
            {
                foreach (Transform shadow in shadowRoot)
                {
                    if (shadow == null) continue;
                    Vector3 baseScale, basePosition;
                    if (!shadowBaseScales.TryGetValue(shadow, out baseScale))
                    {
                        baseScale = shadow.localScale;
                        shadowBaseScales[shadow] = baseScale;
                    }
                    if (!shadowBasePositions.TryGetValue(shadow, out basePosition))
                    {
                        basePosition = shadow.position;
                        shadowBasePositions[shadow] = basePosition;
                    }
                    Vector3 scaled = baseScale * propsScale;
                    float centerX = basePosition.x + baseScale.x * .5f;
                    float centerZ = basePosition.z + baseScale.z * .5f;
                    shadow.localScale = scaled;
                    Vector3 p = basePosition;
                    p.x = centerX - scaled.x * .5f;
                    p.z = centerZ - scaled.z * .5f;
                    p.y = GroundElevation.YAt(centerX, centerZ, follow == null || follow.World == null || follow.World.COVER) + .02f;
                    shadow.position = p;
                }
            }
        }

        public void RegisterPropScale(Transform child)
        {
            if (child == null) return;
            propBaseScales[child] = child.localScale;
            child.localScale = child.localScale * propsScale;
        }

        public void UnregisterPropScale(Transform child)
        {
            if (child != null) propBaseScales.Remove(child);
        }

        public void RegisterShadowScale(Transform child)
        {
            if (child == null) return;
            Vector3 baseScale = child.localScale;
            Vector3 basePosition = child.position;
            shadowBaseScales[child] = baseScale;
            shadowBasePositions[child] = basePosition;
            Vector3 scaled = baseScale * propsScale;
            float centerX = basePosition.x + baseScale.x * .5f;
            float centerZ = basePosition.z + baseScale.z * .5f;
            child.localScale = scaled;
            child.position = new Vector3(centerX - scaled.x*.5f,
                GroundElevation.YAt(centerX, centerZ, follow == null || follow.World == null || follow.World.COVER)+.02f,
                centerZ - scaled.z*.5f);
        }

        public void UnregisterShadowScale(Transform child)
        {
            if (child != null)
            {
                shadowBaseScales.Remove(child);
                shadowBasePositions.Remove(child);
            }
        }

        public void JumpToWorld(float x, float z) { JumpTo(x, z); }

        public void JumpToSpawn() { JumpTo(spawn.x, spawn.y); }
        public void JumpToGrove() { JumpTo(grove.x + 0.5f, grove.y - 4.5f); }

        // JS clampPan(): keep the camera target inside the map
        void ClampPan()
        {
            Vector2 p = follow.Position;
            pan.x = Mathf.Clamp(pan.x, GameWorld.X0 - p.x, GameWorld.X0 + GameWorld.MAP_W - p.x);
            pan.y = Mathf.Clamp(pan.y, GameWorld.Z0 - p.y, GameWorld.Z0 + GameWorld.MAP_H - p.y);
        }

        void SyncPropElevations()
        {
            bool cover = follow == null || follow.World == null || follow.World.COVER;
            float snow = (float)BiomeWorld.SnowUp;
            float dip = (float)ForestGround.DipAmt;
            bool dipOn = ForestGround.DipOn;
            int groundRevision = ForestGround.SettingsRevision;
            if (cover == lastCover && dipOn == lastDipOn
                && Mathf.Approximately(snow, lastSnowUp)
                && Mathf.Approximately(dip, lastDipAmount)
                && groundRevision == lastGroundRevision) return;
            if (propsRoot != null)
            {
                foreach (Transform child in propsRoot)
                {
                    Vector3 p = child.position;
                    p.y = GroundElevation.YAt(p.x, p.z, cover);
                    child.position = p;
                }
            }
            if (shadowRoot != null)
            {
                foreach (Transform shadow in shadowRoot)
                {
                    if (shadow == null) continue;
                    Vector3 p = shadow.position;
                    float anchorX = p.x + shadow.localScale.x * .5f;
                    float anchorZ = p.z + shadow.localScale.z * .5f;
                    p.y = GroundElevation.YAt(anchorX, anchorZ, cover) + .02f;
                    shadow.position = p;
                }
            }
            lastCover = cover;
            lastDipOn = dipOn;
            lastSnowUp = snow;
            lastDipAmount = dip;
            lastGroundRevision = groundRevision;
        }

        void Update()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (liveGround == null) liveGround = GetComponent<MapLiveGround>();

            SyncPropElevations();

            if (follow == null)
            {
                float speed = 14f * (dist / 36f) * (Input.GetKey(KeyCode.LeftShift) ? 3f : 1f);
                Vector2 mv = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                focus += mv * speed * Time.unscaledDeltaTime;
            }

            bool overMapUi = liveGround != null && liveGround.PointerOverMinimap(Input.mousePosition);
            bool overUi = mouseBlocked || overMapUi;
            float sc = overUi ? 0f : Input.mouseScrollDelta.y;
            if (Mathf.Abs(sc) > 0.01f) dist = Mathf.Clamp(dist * Mathf.Pow(0.88f, sc), 4f, 900f);

            bool propWasDragging = MoveDraggedProp();
            bool down = !overUi && !propWasDragging && (Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2));
            if (follow != null)
            {
                bool left = Input.GetMouseButton(0);
                if (Input.GetMouseButtonDown(0)) { leftMoved = false; downPx = Input.mousePosition; }
                if (left && !leftMoved && ((Vector2)Input.mousePosition - downPx).magnitude > 6f) leftMoved = true;   // JS: pd.moved after 6 px
                if (!left) leftMoved = false;
                down = !overUi && !propWasDragging && (Input.GetMouseButton(2) || (left && leftMoved));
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

            if (Input.GetKeyDown(KeyCode.T)) ToggleTopDown();
            if (Input.GetKeyDown(KeyCode.H) && propsRoot != null && follow == null)
            {
                bool show = !propsRoot.gameObject.activeSelf;
                propsRoot.gameObject.SetActive(show);
                if (shadowRoot != null) shadowRoot.gameObject.SetActive(show);
            }
            if (Input.GetKeyDown(KeyCode.J)) hiOn = !hiOn;
            if (Input.GetKeyDown(KeyCode.F1)) showHelp = !showHelp;
            if (Input.GetKeyDown(KeyCode.Alpha0)) JumpTo(spawn.x, spawn.y);
            if (Input.GetKeyDown(KeyCode.G)) JumpToGrove();
            for (int i = 0; i < BiomeWorld.NB; i++)
            {
                if (!Input.GetKeyDown(KeyCode.Alpha1 + i)) continue;
                double x, z;
                BiomeWorld.BiomeJumpPoint(i, out x, out z);
                JumpTo((float)(x + .5), (float)(z + .5));
            }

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
