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
        readonly MaterialPropertyBlock groundAnchorBlock = new MaterialPropertyBlock();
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
        void SetGroundAnchor(Renderer renderer,float groundY)
        {
            if(renderer==null)return;
            renderer.GetPropertyBlock(groundAnchorBlock);
            groundAnchorBlock.SetFloat("_TKGroundY",groundY);
            renderer.SetPropertyBlock(groundAnchorBlock);
        }

        /// <summary>Make user-imported sprites follow the same wall projection as baked and scattered props.</summary>
        public void ConfigurePropRenderer(SpriteRenderer renderer)
        {
            if(renderer==null)return;
            if(propsRoot!=null)
            {
                foreach(Transform child in propsRoot)
                {
                    var existing=child.GetComponent<SpriteRenderer>();
                    if(existing==null || existing==renderer || existing.sharedMaterial==null
                        || existing.sharedMaterial.shader==null
                        || existing.sharedMaterial.shader.name!="TiltedKnight/WorldPropTint")continue;
                    renderer.sharedMaterial=existing.sharedMaterial;
                    break;
                }
            }
            renderer.transform.rotation=Quaternion.Euler(wallPitch,0f,0f);
            SetGroundAnchor(renderer,renderer.transform.position.y);
        }

        public int ResetPropsToBakedLayout()
        {
            int restored = 0;
            bool cover = follow == null || follow.World == null || follow.World.COVER;
            foreach (var state in initialProps)
            {
                if (state.transform == null) continue;
                state.transform.position = new Vector3(state.position.x,
                    GroundElevation.YAt(state.position.x, state.position.z, cover), state.position.z);
                state.transform.rotation = Quaternion.Euler(wallPitch,0f,0f);
                Vector3 baseScale;
                if (!propBaseScales.TryGetValue(state.transform, out baseScale))
                {
                    baseScale = state.scale;
                    propBaseScales[state.transform] = baseScale;
                }
                state.transform.localScale = baseScale * propsScale;
                var sr = state.transform.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    sr.sortingOrder = Mathf.RoundToInt(-state.position.z * 50f);
                    SetGroundAnchor(sr,state.transform.position.y);
                }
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

        /// <summary>
        /// Project exactly like WebPreview's P(x,y,z): the floor-camera point at
        /// the object's ground anchor plus the wall-camera vertical displacement.
        /// Screen coordinates use Unity's bottom-left origin, matching Input.mousePosition.
        /// </summary>
        public Vector3 ProjectWorldToScreen(Vector3 world, float groundY = 0f)
        {
            if (cam == null) cam = GetComponent<Camera>();
            Rect r = cam.pixelRect;
            WorldScreenPoint p = WorldProjectionMath.Project(
                focus.x, focus.y, dist, cam.fieldOfView, pitch, wallPitch, linkFloorWall,
                r.xMin, r.yMin, r.width, r.height,
                world.x, world.y, world.z, groundY);
            return new Vector3((float)p.x, (float)p.y, (float)p.depth);
        }

        bool hiOn = true;

        public bool TryBeginPropDrag(Vector2 screenPosition, bool overUi)
        {
            if (overUi || propsLocked || propsRoot == null || !propsRoot.gameObject.activeInHierarchy) return false;
            float best = float.PositiveInfinity;
            Transform chosen = null;
            foreach (Transform child in propsRoot)
            {
                var sr = child.GetComponent<SpriteRenderer>();
                if (sr == null || !sr.enabled || sr.sprite == null) continue;
                float depth;
                if (ProjectedPropHit(child,sr,screenPosition,out depth) && depth < best)
                { best = depth; chosen = child; }
            }
            if (chosen == null) return false;
            Vector2 ground;
            if (!GroundUnderMouse(out ground)) return false;
            draggedProp = chosen;
            propOffset = new Vector2(chosen.position.x - ground.x, chosen.position.z - ground.y);
            propDragging = true;
            return true;
        }

        bool ProjectedPropHit(Transform child,SpriteRenderer renderer,Vector2 point,out float depth)
        {
            depth=float.PositiveInfinity;
            Bounds bounds=renderer.sprite.bounds;
            float z=bounds.center.z;
            Vector3 p0=ProjectWorldToScreen(child.TransformPoint(new Vector3(bounds.min.x,bounds.min.y,z)),child.position.y);
            Vector3 p1=ProjectWorldToScreen(child.TransformPoint(new Vector3(bounds.min.x,bounds.max.y,z)),child.position.y);
            Vector3 p2=ProjectWorldToScreen(child.TransformPoint(new Vector3(bounds.max.x,bounds.max.y,z)),child.position.y);
            Vector3 p3=ProjectWorldToScreen(child.TransformPoint(new Vector3(bounds.max.x,bounds.min.y,z)),child.position.y);

            float c0=Cross(p1.x-p0.x,p1.y-p0.y,point.x-p0.x,point.y-p0.y);
            float c1=Cross(p2.x-p1.x,p2.y-p1.y,point.x-p1.x,point.y-p1.y);
            float c2=Cross(p3.x-p2.x,p3.y-p2.y,point.x-p2.x,point.y-p2.y);
            float c3=Cross(p0.x-p3.x,p0.y-p3.y,point.x-p3.x,point.y-p3.y);
            bool positive=c0>=0f&&c1>=0f&&c2>=0f&&c3>=0f;
            bool negative=c0<=0f&&c1<=0f&&c2<=0f&&c3<=0f;
            if(!positive&&!negative)return false;

            depth=(p0.z+p1.z+p2.z+p3.z)*.25f;
            return depth>0f;
        }

        static float Cross(float ax,float ay,float bx,float by)
        {
            return ax*by-ay*bx;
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
                if (sprite != null)
                {
                    sprite.sortingOrder = Mathf.RoundToInt(-pz * 50f);
                    SetGroundAnchor(sprite,draggedProp.position.y);
                }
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
            Ray ray = cam.ScreenPointToRay(screenPosition);
            float planeY = 0f;
            Vector3 hit = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                Plane plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
                float distance;
                if (!plane.Raycast(ray, out distance) || distance < 0f) return false;
                hit = ray.GetPoint(distance);
                bool cover = follow == null || follow.World == null || follow.World.COVER;
                planeY = GroundElevation.YAt(hit.x, hit.z, cover);
            }
            v = new Vector2(hit.x, hit.z);
            return true;
        }

        void ApplyPropPitch()
        {
            if (propsRoot == null) return;
            Quaternion q = Quaternion.Euler(wallPitch, 0f, 0f);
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
            ApplyPropPitch();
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
            ApplyPropPitch();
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
                    SetGroundAnchor(child.GetComponent<SpriteRenderer>(),p.y);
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
