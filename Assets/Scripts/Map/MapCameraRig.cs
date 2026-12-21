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
    /// 0 = spawn, G = berry grove, J = hide/show the high-detail hub ground.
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
        [Tooltip("Enable only after the actual player is implemented and present in the scene.")]
        public bool enablePlayerFollow;
        Vector2 pan;
        // The browser stores logical player position separately from camera pan.
        // Keep those two states distinct even while the actual PlayerController
        // has not yet been implemented in this Unity port.
        Vector2 playerlessAnchor, playerlessPan;
        bool playerlessNavigationInitialised;
        public bool mouseBlocked;      // set by GameController while the pointer is over the menu / HUD
        public bool keyboardBlocked;   // set while a browser-equivalent text field has focus
        public bool propsLocked = true;
        public float propsScale { get; private set; } = 1f;
        readonly Dictionary<Transform, Vector3> propBaseScales = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Transform, Vector3> shadowBaseScales = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Transform, Vector3> shadowBasePositions = new Dictionary<Transform, Vector3>();
        // Browser propAt() ignores transparent PNG pixels (alpha <= 40). Cache a
        // compact alpha mask per imported sprite texture so drag picking can do the same.
        readonly Dictionary<Texture2D, byte[]> propAlphaMasks = new Dictionary<Texture2D, byte[]>();
        readonly HashSet<Texture2D> unreadablePropTextures = new HashSet<Texture2D>();
        bool propScalesCached;
        public bool propDragging { get; private set; }
        Transform draggedProp;
        public Transform DraggedProp { get { return draggedProp; } }
        Vector2 propOffset;
        bool leftMoved; Vector2 downPx;

        Camera cam;
        GameController worldController;
        bool dragging;
        Vector2 lastDragScreen;
        float tiltedPitch = 44f, tiltedWallPitch = 44f;
        bool topDown;
        bool showHelp = false;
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
        readonly HashSet<Renderer> projectionBoundsRenderers = new HashSet<Renderer>();

        void Awake()
        {
            cam = GetComponent<Camera>();
            liveGround = GetComponent<MapLiveGround>();
            // This port currently has no playable player. Ignore stale scene references
            // unless player-follow is deliberately enabled for a later gameplay build.
            if (!enablePlayerFollow) follow = null;
            tiltedPitch = pitch;
            tiltedWallPitch = wallPitch;
            if (linkFloorWall) wallPitch = pitch;
            CaptureInitialProps();
        }

        void Start()
        {
            if (follow == null || !enablePlayerFollow)
            {
                playerlessAnchor = new Vector2(focus.x, focus.y - lookZ);
                playerlessPan = Vector2.zero;
                playerlessNavigationInitialised = true;
            }
            // Renderer.bounds overrides are runtime-only in Unity scenes. Reapply
            // them after the generated scene has loaded, before the first camera draw.
            RefreshBrowserProjectionBounds();
            ApplyBrowserDrawOrder();
            if (cam != null) cam.useOcclusionCulling = false;
            UpdateProjectionMatrices();
        }

        void LateUpdate()
        {
            // Catch renderers created later by walls, mobs, debris and live ground.
            // Only newly discovered renderers are changed; this scan runs twice a second.
            bool startupScan = Time.frameCount < 120 && Time.frameCount % 10 == 0;
            if (startupScan || Time.frameCount % 30 == 0)
            {
                RefreshBrowserProjectionBounds();
                // Generated ground materials can be swapped when overlays/biome
                // settings change. Reassert the browser's painter-order contract.
                ApplyBrowserDrawOrder();
            }
        }

        /// <summary>
        /// The browser paints the ground first and everything else on top of it. The ground must
        /// therefore not write depth, or it cuts off the part of each billboard below its pivot.
        /// Also repairs prop sprites left without a material by the earlier scene migration.
        /// </summary>
        void ApplyBrowserDrawOrder()
        {
            var ground = GameObject.Find("Ground");
            if (ground != null)
                foreach (var r in ground.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var m = r.sharedMaterial;
                    if (m == null) continue;
                    // Ground is a painted canvas, not 3D geometry. It must neither
                    // write depth nor depth-test against billboard props: otherwise a
                    // projected ground fragment can erase the lower part of a tree,
                    // bush or mushroom even when the ground is drawn first.
                    if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                    if (m.HasProperty("_ZTest")) m.SetFloat("_ZTest", 8f); // CompareFunction.Always
                    m.renderQueue = 1990;
                    // Keep both baked ground tiers behind all world sprites.
                    string parentName = r.transform.parent != null ? r.transform.parent.name : "";
                    r.sortingOrder = parentName == "Ground_hi" ? -32001 : -32002;
                }

            if (propsRoot == null) return;
            Material spriteMaterial = null;
            foreach (var sr in propsRoot.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.sharedMaterial != null) continue;
                if (spriteMaterial == null) spriteMaterial = new Material(Shader.Find("Sprites/Default"));
                sr.sharedMaterial = spriteMaterial;
                // World props are foreground billboards. Give them a consistent
                // transparent queue so they are painted after the ground canvas.
                sr.sharedMaterial.renderQueue = 3000;
            }
        }

        void RefreshBrowserProjectionBounds()
        {
            foreach (var renderer in FindObjectsOfType<Renderer>())
            {
                if (renderer != null && !projectionBoundsRenderers.Contains(renderer)
                    && ApplyBrowserProjectionBounds(renderer))
                    projectionBoundsRenderers.Add(renderer);
            }
            projectionBoundsRenderers.RemoveWhere(renderer => renderer == null);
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
            bool cover = PaintedGroundActive;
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
            // Keep the near plane close to the camera. The old dist * 0.1 setting
            // clipped foreground terrain and tall props at the default 36-unit distance.
            // The browser-compatible shader clamps depth independently; keep the
            // real camera near plane small for Unity's renderer-level bookkeeping.
            cam.nearClipPlane = 0.1f;
            cam.useOcclusionCulling = false;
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

        void UpdateProjectionMatrices()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null) return;

            bool independent = !linkFloorWall && Mathf.Abs(wallPitch - pitch) > 0.001f;
            Rect viewport = cam.pixelRect;
            float aspect = viewport.height > 0.5f
                ? viewport.width / viewport.height
                : cam.aspect;
            float tanHalfFov = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Matrix4x4 gpuProjection = GL.GetGPUProjectionMatrix(
                cam.projectionMatrix, cam.targetTexture != null);

            // The browser projects from these camera values directly. Supplying
            // them avoids platform-dependent clip-space matrix differences.
            Shader.SetGlobalVector("_TKCameraParams",
                new Vector4(focus.x, focus.y, dist, tanHalfFov));
            Shader.SetGlobalVector("_TKCameraAngles",
                new Vector4(pitch * Mathf.Deg2Rad, wallPitch * Mathf.Deg2Rad,
                    Mathf.Max(0.0001f, aspect), independent ? 1f : 0f));
            Shader.SetGlobalVector("_TKDepthProjection",
                new Vector4(gpuProjection.m22, gpuProjection.m23, 0f, 0f));
        }

        public static bool ApplyBrowserProjectionBounds(Renderer renderer)
        {
            if (renderer == null) return false;
            // Only shaders that replace clip-space XY need this override. Ordinary
            // SpriteRenderers remain normally culled and keep their real sort bounds.
            bool projected = false;
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || materials[i].shader == null) continue;
                string shaderName = materials[i].shader.name;
                if (shaderName == "TiltedKnight/ProjectTexture"
                    || shaderName == "TiltedKnight/ProjectColor"
                    || shaderName == "TiltedKnight/ProjectTransparentTexture"
                    || shaderName == "TiltedKnight/FullMapGroundOverlay")
                {
                    projected = true;
                    break;
                }
            }
            if (!projected) return false;

            // WebPreview clips projected pixels at the canvas edge. Unity performs
            // CPU frustum culling before the custom vertex shader, so keep these
            // projected renderers alive until their vertices reach the GPU.
            renderer.bounds = new Bounds(Vector3.zero,
                new Vector3(10000f, 10000f, 10000f));
            return true;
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
            if (overUi || propsRoot == null || !propsRoot.gameObject.activeInHierarchy) return false;
            if (cam == null) cam = GetComponent<Camera>();
            Ray ray = cam.ScreenPointToRay(screenPosition);
            Transform chosen = null;
            // WebPreview propAt() searches propDrawn from last to first, meaning
            // the visually topmost sorted sprite gets the drag hit. Unity child
            // enumeration order is not render order, so test by sortingOrder first.
            var candidates = new List<SpriteRenderer>();
            foreach (Transform child in propsRoot)
            {
                var sr = child.GetComponent<SpriteRenderer>();
                if (sr != null && sr.enabled && sr.sprite != null) candidates.Add(sr);
            }
            candidates.Sort((a, b) => b.sortingOrder.CompareTo(a.sortingOrder));
            foreach (SpriteRenderer sr in candidates)
            {
                float distance;
                if (!TryHitPropAlpha(sr, ray, out distance)) continue;

                // WebPreview's lock only skips props carrying fixed=true. The
                // berry-grove showcase objects and images imported by the user
                // have no fixed flag and remain draggable even while locked.
                BrowserPropDragPolicy policy = sr.GetComponent<BrowserPropDragPolicy>();
                if (propsLocked && policy != null && policy.fixedWorldProp) continue;

                chosen = sr.transform;
                break;
            }
            if (chosen == null) return false;
            Vector2 ground;
            if (!GroundUnderMouse(out ground)) return false;
            draggedProp = chosen;
            // WebPreview removes a grabbed prop from its current array slot and
            // pushes it to the end. Sibling order preserves that final tie-break
            // in the browser-equivalent sorting graph.
            chosen.SetAsLastSibling();
            propOffset = new Vector2(chosen.position.x - ground.x, chosen.position.z - ground.y);
            propDragging = true;
            return true;
        }

        /// <summary>Release cached alpha data when a temporary imported image is removed.</summary>
        public void ForgetPropAlpha(Texture2D texture)
        {
            if(texture==null)return;
            propAlphaMasks.Remove(texture);
            unreadablePropTextures.Remove(texture);
        }

        bool TryHitPropAlpha(SpriteRenderer renderer,Ray ray,out float distance)
        {
            distance=float.PositiveInfinity;
            Sprite sprite=renderer.sprite;
            if(sprite==null)return false;
            Plane spritePlane=new Plane(renderer.transform.forward,renderer.transform.position);
            if(!spritePlane.Raycast(ray,out distance)||distance<0f)return false;

            Vector3 local=renderer.transform.InverseTransformPoint(ray.GetPoint(distance));
            Bounds bounds=sprite.bounds;
            if(local.x<bounds.min.x||local.x>bounds.max.x||local.y<bounds.min.y||local.y>bounds.max.y)
                return false;
            if(renderer.flipX)local.x=bounds.min.x+bounds.max.x-local.x;
            if(renderer.flipY)local.y=bounds.min.y+bounds.max.y-local.y;

            Texture2D texture=sprite.texture;
            if(texture==null)return true;
            byte[] alpha;
            if(!propAlphaMasks.TryGetValue(texture,out alpha))
            {
                if(unreadablePropTextures.Contains(texture))return true;
                try
                {
                    Color32[] pixels=texture.GetPixels32();
                    alpha=new byte[pixels.Length];
                    for(int i=0;i<pixels.Length;i++)alpha[i]=pixels[i].a;
                    propAlphaMasks.Add(texture,alpha);
                }
                catch(UnityException)
                {
                    // Match the browser's fallback when it cannot read image alpha:
                    // the visible sprite rectangle remains draggable.
                    unreadablePropTextures.Add(texture);
                    return true;
                }
            }

            Rect rect=sprite.textureRect;
            int width=texture.width,height=texture.height;
            if(width<=0||height<=0||alpha.Length!=width*height)return true;
            float u=(local.x-bounds.min.x)/Mathf.Max(0.000001f,bounds.size.x);
            float v=(local.y-bounds.min.y)/Mathf.Max(0.000001f,bounds.size.y);
            int px=Mathf.Clamp(Mathf.FloorToInt(rect.x+u*rect.width),0,width-1);
            int py=Mathf.Clamp(Mathf.FloorToInt(rect.y+v*rect.height),0,height-1);
            return alpha[py*width+px]>40;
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
                bool cover = PaintedGroundActive;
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
            Ray ray = cam.ScreenPointToRay(screenPosition);
            float planeY = 0f;
            Vector3 hit = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                Plane plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
                float distance;
                if (!plane.Raycast(ray, out distance) || distance < 0f) return false;
                hit = ray.GetPoint(distance);
                bool cover = PaintedGroundActive;
                planeY = GroundElevation.YAt(hit.x, hit.z, cover);
            }
            v = new Vector2(hit.x, hit.z);
            return true;
        }

        void ApplyPropPitch()
        {
            if (propsRoot == null) return;
            Quaternion q = Quaternion.Euler(pitch, 0f, 0f);
            foreach (Transform child in propsRoot) child.rotation = q;
        }

        void EnsurePlayerlessNavigation()
        {
            if (playerlessNavigationInitialised) return;
            playerlessAnchor = new Vector2(focus.x, focus.y - lookZ);
            playerlessPan = Vector2.zero;
            playerlessNavigationInitialised = true;
        }

        public Vector2 NavigationPosition
        {
            get
            {
                if (follow != null && enablePlayerFollow && follow.isActiveAndEnabled
                    && follow.gameObject.activeInHierarchy)
                    return follow.Position;
                EnsurePlayerlessNavigation();
                return playerlessAnchor;
            }
        }

        void SetPlayerlessFocus()
        {
            EnsurePlayerlessNavigation();
            focus = playerlessAnchor + playerlessPan + new Vector2(0f, lookZ);
        }

        public void SetNavigationPosition(Vector2 worldPosition)
        {
            // GameController supplies the result of GameWorld.Move(), so this
            // anchor follows the browser's collision-tested logical player.
            if (follow != null && enablePlayerFollow && follow.isActiveAndEnabled
                && follow.gameObject.activeInHierarchy) return;
            EnsurePlayerlessNavigation();
            playerlessAnchor = worldPosition;
            SetPlayerlessFocus();
        }

        void JumpTo(float x, float z)
        {
            if (follow != null && enablePlayerFollow && follow.isActiveAndEnabled
                && follow.gameObject.activeInHierarchy)
            {
                // WebPreview goTo() moves the logical player but deliberately
                // preserves the user's current pan offset.
                follow.Teleport(new Vector2(x, z));
                return;
            }
            // WebPreview's goTo() moves the logical anchor, not the camera pan.
            // Preserve the user's offset; C/Home is the explicit recenter command.
            EnsurePlayerlessNavigation();
            playerlessAnchor = new Vector2(x, z);
            SetPlayerlessFocus();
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
            wallPitch = Mathf.Clamp(value, 10f, 90f);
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

        void OnDestroy()
        {
            propAlphaMasks.Clear();
            unreadablePropTextures.Clear();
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
                    p.y = GroundElevation.YAt(centerX, centerZ, PaintedGroundActive) + .02f;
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
                GroundElevation.YAt(centerX, centerZ, PaintedGroundActive)+.02f,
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
            if (follow == null || !enablePlayerFollow || !follow.isActiveAndEnabled
                || !follow.gameObject.activeInHierarchy)
            {
                EnsurePlayerlessNavigation();
                // Exact WebPreview clampPan(): pan is clamped relative to the
                // logical player position, not to the camera's screen focus.
                playerlessPan.x = Mathf.Clamp(playerlessPan.x,
                    GameWorld.X0 - playerlessAnchor.x,
                    GameWorld.X0 + GameWorld.MAP_W - playerlessAnchor.x);
                playerlessPan.y = Mathf.Clamp(playerlessPan.y,
                    GameWorld.Z0 - playerlessAnchor.y,
                    GameWorld.Z0 + GameWorld.MAP_H - playerlessAnchor.y);
                SetPlayerlessFocus();
                return;
            }
            follow.EnsureWorld();
            Vector2 p = follow.Position;
            pan.x = Mathf.Clamp(pan.x, GameWorld.X0 - p.x, GameWorld.X0 + GameWorld.MAP_W - p.x);
            pan.y = Mathf.Clamp(pan.y, GameWorld.Z0 - p.y, GameWorld.Z0 + GameWorld.MAP_H - p.y);
        }

        GameWorld WorldStateForGround
        {
            get
            {
                if (worldController == null) worldController = GetComponent<GameController>();
                if (worldController != null && worldController.WorldState != null)
                    return worldController.WorldState;
                if (follow != null && follow.isActiveAndEnabled && follow.gameObject.activeInHierarchy)
                    return follow.World;
                return null;
            }
        }

        public bool PaintedGroundActive
        {
            get
            {
                GameWorld state = WorldStateForGround;
                // The authored map starts in painted-ground mode. Once GameController
                // has created its world, its COVER flag is authoritative even when no
                // PlayerController exists in the scene.
                return state == null || state.COVER;
            }
        }

        void SyncPropElevations()
        {
            bool cover = PaintedGroundActive;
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


            bool overMapUi = liveGround != null && liveGround.PointerOverMinimap(Input.mousePosition);
            bool overUi = mouseBlocked || overMapUi;
            float sc = overUi ? 0f : Input.mouseScrollDelta.y;
            if (Mathf.Abs(sc) > 0.01f)
            {
                // Match WebPreview's wheel handler: fixed 3-unit steps near the
                // default zoom, 6-unit steps farther out, and the same 16–150 range.
                // Exponential 0.88 scaling made one wheel notch alter the whole
                // world (including every contact shadow) far more than the browser.
                float step = dist < 45f ? 3f : 6f;
                dist = Mathf.Clamp(dist + (sc > 0f ? -step : step), 16f, 150f);
            }

            bool propWasDragging = MoveDraggedProp();
            bool left = Input.GetMouseButton(0);
            if (Input.GetMouseButtonDown(0)) { leftMoved = false; downPx = Input.mousePosition; }
            if (left && !leftMoved && ((Vector2)Input.mousePosition - downPx).magnitude > 6f)
                leftMoved = true;   // WebPreview: left pan begins only after the 6px drag threshold.
            if (!left) leftMoved = false;
            // Right mouse remains the browser's heavy-hit action; only left-drag and
            // middle-drag pan the camera, whether or not a playable player exists.
            bool down = !overUi && !propWasDragging
                && (Input.GetMouseButton(2) || (left && leftMoved));
            if (!down) dragging = false;
            else
            {
                Vector2 currentScreen = Input.mousePosition;
                if (!dragging)
                {
                    dragging = true;
                    // WebPreview keeps the original mouse-down point until the
                    // 6px left-drag threshold is crossed, so include that initial
                    // movement in the first pan delta. Middle-button panning starts now.
                    lastDragScreen = leftMoved && !Input.GetMouseButton(2)
                        ? downPx : currentScreen;
                }

                // WebPreview recomputes groundAt(pd.last) and groundAt(mouse) using
                // the current camera every frame. Storing a world-space anchor is not
                // equivalent after the camera itself has moved and causes drag drift.
                Vector2 previousHit, currentHit;
                if (TryGetGroundPoint(lastDragScreen, out previousHit)
                    && TryGetGroundPoint(currentScreen, out currentHit))
                {
                    Vector2 delta = previousHit - currentHit;
                    if (follow != null && enablePlayerFollow && follow.isActiveAndEnabled
                        && follow.gameObject.activeInHierarchy)
                    {
                        pan += delta;
                        ClampPan();
                    }
                    else
                    {
                        EnsurePlayerlessNavigation();
                        playerlessPan += delta;
                        ClampPan();
                    }
                }
                lastDragScreen = currentScreen;
            }

            if (!keyboardBlocked)
            {
                if (Input.GetKeyDown(KeyCode.T)) ToggleTopDown();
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
            }

            if (follow != null && enablePlayerFollow && follow.isActiveAndEnabled
                && follow.gameObject.activeInHierarchy)
            {
                if (!keyboardBlocked && (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Home))) pan = Vector2.zero;   // JS: C / Home recentre
                ClampPan();
                focus = follow.Position + pan + new Vector2(0f, lookZ);
            }
            else
            {
                EnsurePlayerlessNavigation();
                if (!keyboardBlocked && (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Home)))
                {
                    // Browser C/Home clears pan only; it does not teleport the
                    // logical player back to spawn.
                    playerlessPan = Vector2.zero;
                    SetPlayerlessFocus();
                }
                ClampPan();
            }

            Apply();
        }

        void OnGUI()
        {
            // The GameController already draws the HUD at the top-left. Keep this
            // optional camera help hidden by default so two IMGUI panels never overlap.
            if (!showHelp) return;
            Vector2 g;
            string where = GroundUnderMouse(out g) ? "  cursor tile x " + g.x.ToString("0.0") + "  z " + g.y.ToString("0.0") : "";
            const float helpY = 62f;
            GUI.Box(new Rect(8, helpY, 520, 92), "");
            GUI.Label(new Rect(14, helpY + 2, 510, 20), "Tilted Knight map   zoom " + dist.ToString("0") + where);
            GUI.Label(new Rect(14, helpY + 22, 510, 20), "WASD / drag = move   wheel = zoom   T = top-down");
            string jl = "";
            if (jumps != null) for (int i = 0; i < jumps.Length && i < 5; i++) jl += (i + 1) + " " + jumps[i].name + "   ";
            GUI.Label(new Rect(14, helpY + 42, 510, 20), jl);
            GUI.Label(new Rect(14, helpY + 62, 510, 20), "0 spawn   G berry grove   J hub detail on/off   props in menu   F1 hide");
        }
    }
}
