using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TiltedKnight.MapPreview;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace TiltedKnight.Gameplay
{
    /// <summary>
    /// The tools, input, HUD and menu of WebPreview/index.html (Mine + Walls tools, wall type / direction / size / colour, add wall at
    /// player, room presets, wall list and inspector, Painted-ground switch), driving the ported GameWorld and drawing the walls with
    /// WallRenderer, plus the Hit (crumble) and Turret tools with the per-frame world tick (collapse, mobs, turrets, bullets, debris) and
    /// the renderers for crumbled walls / debris / bullets (CrumbleRenderer), turrets (TurretRenderer) and slimes (MobRenderer).
    /// The mixed-angle camera, wall-space selection, world-prop scatter and editor image workflow are ported; final visual parity and Unity runtime validation remain.
    /// Keys: Tab menu, H HUD, R new-wall direction, Delete/Backspace delete selected wall, P player marker, C/Home recentre camera.
    /// Mouse: left click acts on release (a drag over 6 px pans instead), right click acts at once.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public class GameController : MonoBehaviour
    {
        enum Tool { Mine, Walls, Hit, Turret }
        enum OutlineMode { Off, Hit, All }
        // what the mouse is over: the ground cell, or the nearest thing in front of it (wall id, a pixel of a crumbled wall, a whole intact wall box, a debris cube, a turret)
        struct Pick { public bool cell; public int cx, cz; public int wall; public Wall body; public int vi; public bool vox, box; public Debris deb; public Turret tur; }

        PlayerController player; MapCameraRig rig; Camera cam; WallRenderer walls; GameWorld W; StoneFloorRenderer stoneFloor; GameObject bakedGround; bool lastCoverMode = true;
        public GameWorld WorldState { get { return W; } }
        MapLiveGround liveGround;
        WorldPropScatter worldScatter;
        public Texture2D mobSheet;   // Explicit scene reference: Assets/Art/Extracted/Sheets/sprite_sheet.png
        public Texture2D tileAtlas;  // Explicit scene reference: Assets/Art/Extracted/Sheets/tile_atlas.png
        public Shader projectColorShader; // Explicit scene reference so Unity includes the dynamic wall/turret/crumble shader.
        bool pendOn; Vector2 pendPos; int pendBtn;   // JS pend: the first hit on an intact wall only turns it into pixels; the strike lands next frame
        bool showPlayerMarker;
        GameObject playerMarkerRoot;
        Mesh playerMarkerMesh;
        Material playerMarkerBlack, playerMarkerWhite;
        Renderer[] playerMarkerRenderers;
        MaterialPropertyBlock playerMarkerBlock;
        LineRenderer playerMarkerRingLine, playerMarkerPoleLine;

        // JS state: tool, hud, wType, orient, nw{w,d,h}, nwCol, sel
        Tool tool = Tool.Mine; OutlineMode outlineMode = OutlineMode.Off; bool hud = true, menuOpen = true;
        bool blackAndWhiteFloor;
        bool pillarType = false, sideFacing = false;
        int nwW = 3, nwD = 1, nwH = 3; string nwCol = "#c99b5e";
        int sel = 0;
        int presetIx = 0, roomL = 3, roomH = 3, roomT = 1;
        string[] presetKeys, presetNames;

        Pick hover; bool hasHover;
        Vector2 downPos; Pick downHit; bool downValid;
        Rect menuRect, hudRect; Vector2 scroll; string colBuf = "#c99b5e", selColBuf = "", importJson = "", layoutMessage = "";
        static readonly Regex Hex = new Regex("^#[0-9a-fA-F]{6}$");

        sealed class AddedPropSet
        {
            public string name;
            public Texture2D texture;
            public Sprite sprite;
            public readonly List<Transform> instances = new List<Transform>();
        }
        readonly List<AddedPropSet> addedPropSets = new List<AddedPropSet>();
        string propMessage = "";
        string pgBaseBuffer, pgClearingBuffer, pgDirtBuffer;
        bool pgPaintBuffersReady;
        const int AddedImageInstances = 5;

        [System.Serializable] sealed class LayoutExport { public CameraExport camera; public WallExport[] walls; }
        [System.Serializable] sealed class CameraExport { public float floorAngle, wallAngle, fov, distance; public bool linked; }
        [System.Serializable] sealed class WallExport { public string name, color; public double x, z, w, d, h; public bool pillars, axis, axisDefined; }

        void Awake()
        {
            // Run before the renderer components' Awake methods so their first
            // dynamically-created material already uses the serialized player-build shader.
            if (projectColorShader == null)
            {
#if UNITY_EDITOR
                projectColorShader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectColor.shader");
#endif
            }
            TKMaterials.Initialize(projectColorShader);
        }

        void Start()
        {
            player = GetComponent<PlayerController>();
            if (player != null && !player.isActiveAndEnabled) player = null;
            // The map/editor port must run before a controllable player exists.
            // Keep the player optional; GameWorld is also the standalone map-editing state.
            if (player != null) player.EnsureWorld();
            rig = FindObjectOfType<MapCameraRig>();
            liveGround = FindObjectOfType<MapLiveGround>();
            worldScatter = FindObjectOfType<WorldPropScatter>();
            cam = rig != null ? rig.GetComponent<Camera>() : Camera.main;
            if (projectColorShader == null)
            {
#if UNITY_EDITOR
                projectColorShader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectColor.shader");
#endif
            }
            TKMaterials.Initialize(projectColorShader);
            W = player != null ? player.World : new GameWorld();
            if (player == null && rig != null)
            {
                // Until gameplay adds a playable character, GameWorld and the camera's
                // playerless navigation anchor still carry the browser's logical player.
                W.plX = rig.spawn.x;
                W.plZ = rig.spawn.y;
                BuildPlayerMarker();
            }
            bakedGround = GameObject.Find("Ground");
            var floorGo = new GameObject("Stone floor runtime");
            stoneFloor = floorGo.AddComponent<StoneFloorRenderer>();
            stoneFloor.world = W;
            stoneFloor.rig = rig;
            // Keep the atlas as a serialized scene reference for standalone builds.
            // The editor-only AssetDatabase fallback is unavailable in a player.
            if (tileAtlas == null) tileAtlas = Resources.Load<Texture2D>("tile_atlas");
#if UNITY_EDITOR
            if (tileAtlas == null) tileAtlas = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/tile_atlas.png");
#endif
            stoneFloor.atlas = tileAtlas;
            stoneFloor.blackAndWhite = blackAndWhiteFloor;
            var go = new GameObject("Walls"); walls = go.AddComponent<WallRenderer>(); walls.world = W;
            var cg = new GameObject("Crumbled walls + debris"); cg.AddComponent<CrumbleRenderer>().world = W;
            var tg = new GameObject("Turrets"); var tr = tg.AddComponent<TurretRenderer>(); tr.world = W; tr.cam = cam;
            if (mobSheet == null) mobSheet = Resources.Load<Texture2D>("sprite_sheet");
#if UNITY_EDITOR
            if (mobSheet == null) mobSheet = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/sprite_sheet.png");
#endif
            var mg = new GameObject("Mobs"); var mr = mg.AddComponent<MobRenderer>(); mr.world = W; mr.cam = cam; mr.rig = rig; mr.sheet = mobSheet;
            if (mobSheet == null) Debug.LogWarning("TiltedKnight: sprite_sheet.png not found, slimes will not be drawn. Assign GameController.mobSheet.");
            var keys = new List<string>(); var names = new List<string>();
            foreach (var kv in GameWorld.PRESETS) { keys.Add(kv.Key); names.Add(kv.Value.name); }
            presetKeys = keys.ToArray(); presetNames = names.ToArray();
        }

        // Browser drawPlayer(): this is a logical position marker, not a playable sprite.
        // The map scene currently runs without PlayerController, so bind the marker
        // directly to the same GameWorld point used by WASD and camera navigation.
        void BuildPlayerMarker()
        {
            if (playerMarkerRoot != null || W == null) return;
            Shader shader = projectColorShader != null
                ? projectColorShader : Shader.Find("TiltedKnight/ProjectColor");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null)
            {
                Debug.LogError("[TiltedKnight] Player marker could not find a colour shader.");
                return;
            }

            playerMarkerBlack = new Material(shader) { color = Color.black, renderQueue = 3000, name = "Player marker black" };
            playerMarkerWhite = new Material(shader) { color = Color.white, renderQueue = 3001, name = "Player marker white" };
            playerMarkerRoot = new GameObject("Player marker");
            const int ringSegments = 20;
            const float ringRadius = .25f, lift = .02f, poleHeight = .9f;
            var vertices = new Vector3[ringSegments + 1];
            var triangles = new int[ringSegments * 3];
            vertices[0] = new Vector3(0, lift, 0);
            for (int i = 0; i < ringSegments; i++)
            {
                float angle = i / (float)ringSegments * 6.2832f;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * ringRadius, lift, Mathf.Sin(angle) * ringRadius);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % ringSegments + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            playerMarkerMesh = new Mesh { name = "Player marker ring" };
            playerMarkerMesh.vertices = vertices;
            playerMarkerMesh.triangles = triangles;
            playerMarkerMesh.RecalculateNormals();
            playerMarkerMesh.RecalculateBounds();

            var fill = new GameObject("PlayerRingFill");
            fill.transform.SetParent(playerMarkerRoot.transform, false);
            fill.AddComponent<MeshFilter>().sharedMesh = playerMarkerMesh;
            fill.AddComponent<MeshRenderer>().sharedMaterial = playerMarkerBlack;

            var outline = new GameObject("PlayerRingOutline");
            outline.transform.SetParent(playerMarkerRoot.transform, false);
            var ringLine = outline.AddComponent<LineRenderer>();
            playerMarkerRingLine = ringLine;
            ringLine.useWorldSpace = false;
            ringLine.loop = true;
            ringLine.positionCount = ringSegments;
            ringLine.widthMultiplier = .03f;
            ringLine.sharedMaterial = playerMarkerWhite;
            ringLine.startColor = Color.white;
            ringLine.endColor = Color.white;
            for (int i = 0; i < ringSegments; i++)
            {
                float angle = i / (float)ringSegments * 6.2832f;
                ringLine.SetPosition(i, new Vector3(Mathf.Cos(angle) * ringRadius, lift + .001f,
                    Mathf.Sin(angle) * ringRadius));
            }

            var pole = new GameObject("PlayerPole");
            pole.transform.SetParent(playerMarkerRoot.transform, false);
            var poleLine = pole.AddComponent<LineRenderer>();
            playerMarkerPoleLine = poleLine;
            poleLine.useWorldSpace = false;
            poleLine.positionCount = 2;
            poleLine.widthMultiplier = .03f;
            poleLine.sharedMaterial = playerMarkerWhite;
            poleLine.startColor = Color.white;
            poleLine.endColor = Color.white;
            poleLine.SetPosition(0, new Vector3(0, lift, 0));
            poleLine.SetPosition(1, new Vector3(0, poleHeight, 0));

            playerMarkerRenderers = playerMarkerRoot.GetComponentsInChildren<Renderer>(true);
            playerMarkerBlock = new MaterialPropertyBlock();
            playerMarkerRoot.SetActive(showPlayerMarker);
            UpdatePlayerMarker();
        }

        void UpdatePlayerMarker()
        {
            if (playerMarkerRoot == null || W == null) return;
            if (player != null)
            {
                playerMarkerRoot.SetActive(false);
                return;
            }

            // Browser drawPlayer() projects its ring and pole from world Y=0,
            // with a two-device-pixel white outline independent of camera zoom.
            const float groundY = 0f;
            Vector3 markerPosition = new Vector3((float)W.plX, groundY, (float)W.plZ);
            playerMarkerRoot.transform.position = markerPosition;
            if (rig != null)
            {
                const float probe = .1f;
                Vector3 a = rig.ProjectWorldToScreen(markerPosition, groundY);
                Vector3 b = rig.ProjectWorldToScreen(markerPosition + Vector3.right * probe, groundY);
                float pixelsPerWorld = Vector2.Distance(new Vector2(a.x,a.y),new Vector2(b.x,b.y))/probe;
                if (pixelsPerWorld > .0001f)
                {
                    float lineWidth = 2f/pixelsPerWorld;
                    if (playerMarkerRingLine != null) playerMarkerRingLine.widthMultiplier = lineWidth;
                    if (playerMarkerPoleLine != null) playerMarkerPoleLine.widthMultiplier = lineWidth;
                }
            }
            if (playerMarkerRenderers != null && playerMarkerBlock != null)
            {
                foreach (var renderer in playerMarkerRenderers)
                {
                    if (renderer == null) continue;
                    renderer.GetPropertyBlock(playerMarkerBlock);
                    playerMarkerBlock.SetFloat("_TKGroundY", groundY);
                    renderer.SetPropertyBlock(playerMarkerBlock);
                }
            }
            if (playerMarkerRoot.activeSelf != showPlayerMarker)
                playerMarkerRoot.SetActive(showPlayerMarker);
        }

        void OnDestroy()
        {
            // Release the playerless marker's dynamically-created render resources.
            if (playerMarkerRoot != null) Destroy(playerMarkerRoot);
            if (playerMarkerMesh != null) Destroy(playerMarkerMesh);
            if (playerMarkerBlack != null) Destroy(playerMarkerBlack);
            if (playerMarkerWhite != null) Destroy(playerMarkerWhite);

            // User-added images outlive their import call but belong to this controller.
            foreach (var set in addedPropSets)
            {
                if (set.sprite != null) Destroy(set.sprite);
                if (set.texture != null)
                {
                    if (rig != null) rig.ForgetPropAlpha(set.texture);
                    Destroy(set.texture);
                }
            }
            addedPropSets.Clear();
        }

        // ---------- helpers ----------
        Wall Sel() { foreach (var w in W.walls) if (w.id == sel) return w; return null; }
        static int ClampI(double v, int a, int b) { int r = (int)System.Math.Floor(v + 0.5); return Mathf.Max(a, Mathf.Min(b, r)); }
        void Dims(out int w, out int d, out int h) { if (sideFacing) { w = nwD; d = nwW; } else { w = nwW; d = nwD; } h = nwH; }
        void Changed() { walls.Rebuild(); }

        void SyncFloorMode(bool force)
        {
            if (bakedGround != null && bakedGround.activeSelf != W.COVER) bakedGround.SetActive(W.COVER);
            if (stoneFloor != null) stoneFloor.Refresh(force);
            lastCoverMode = W.COVER;
        }

        Wall AddWallHere(double x, double z, int w, int d, int h)
        {
            var o = W.AddWall(x, z, w, d, h, null, !sideFacing, pillarType, nwCol);   // JS addWall(): pil from wType, colour nwCol
            Changed(); return o;
        }
        void DelWall(int id) { W.DelWall(id); if (sel == id) sel = 0; Changed(); }
        void Recolor(Wall w, string hex) { w.col = hex; W.Recolor(w); Changed(); }   // GameWorld.Recolor retints the parts and every crumbled pixel (JS recolor())
        void Reshape(Wall w) { w.vox = null; w.parts = null; W.Flatten(w); Changed(); }   // JS: w.vox=null,w.parts=null; flatten(w)

        // ---------- picking ----------
        // Browser crumble impulses use CWl.cp (the wall camera eye), not the floor camera.
        double[] CamPos()
        {
            // GameController can receive its first Update while the camera rig is
            // still being resolved (for example during scene reloads). Never let
            // a missing camera turn the world tick into a NullReferenceException.
            Vector3 p;
            if (rig != null) p = rig.WallCameraPosition;
            else if (cam != null) p = cam.transform.position;
            else if (Camera.main != null) p = Camera.main.transform.position;
            else p = transform.position + new Vector3(0f, 24f, -24f);
            return new[] { (double)p.x, (double)p.y, (double)p.z };
        }

        // Resolve the ground hit against the same local dip field used by the rendered clearing.
        // A flat y=0 ray hit makes clicks drift away from the visible tile on sloped terrain.
        bool GroundHit(Ray ray, out Vector3 hit, out float distance)
        {
            hit = Vector3.zero;
            distance = 0f;
            float planeY = 0f;
            for (int i = 0; i < 4; i++)
            {
                Plane plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
                if (!plane.Raycast(ray, out distance)) return false;
                hit = ray.GetPoint(distance);
                planeY = TiltedKnight.World.GroundElevation.YAt(hit.x, hit.z, W.COVER);
            }
            return true;
        }

        // JS pickHit() takes the topmost polygon it drew; here: the nearest thing along the mouse ray.
        static bool HitProjectedTriangle(Vector2 point, Vector3 pa, Vector3 pb, Vector3 pc, out float depth)
        {
            depth = 0f;
            if (pa.z <= 0f || pb.z <= 0f || pc.z <= 0f) return false;
            Vector2 v0 = new Vector2(pb.x - pa.x, pb.y - pa.y);
            Vector2 v1 = new Vector2(pc.x - pa.x, pc.y - pa.y);
            Vector2 v2 = point - new Vector2(pa.x, pa.y);
            float d00 = Vector2.Dot(v0, v0), d01 = Vector2.Dot(v0, v1), d11 = Vector2.Dot(v1, v1);
            float d20 = Vector2.Dot(v2, v0), d21 = Vector2.Dot(v2, v1);
            float denom = d00 * d11 - d01 * d01;
            if (Mathf.Abs(denom) < 0.00001f) return false;
            float v = (d11 * d20 - d01 * d21) / denom;
            float w = (d00 * d21 - d01 * d20) / denom;
            float u = 1f - v - w;
            if (u < -0.001f || v < -0.001f || w < -0.001f) return false;
            depth = u * pa.z + v * pb.z + w * pc.z;
            return depth > 0f;
        }

        bool ProjectedQuadHit(Vector2 point, Vector3 pa, Vector3 pb, Vector3 pc, Vector3 pd, ref float bestDepth)
        {
            bool hit = false;
            float depth;
            if (HitProjectedTriangle(point, pa, pb, pc, out depth) && depth < bestDepth)
            { bestDepth = depth; hit = true; }
            if (HitProjectedTriangle(point, pa, pc, pd, out depth) && depth < bestDepth)
            { bestDepth = depth; hit = true; }
            return hit;
        }

        bool ProjectedBoxHit(Vector2 point, float x0, float y0, float z0,
            float x1, float y1, float z1, out float depth, float groundY = 0f)
        {
            depth = float.PositiveInfinity;
            Vector3 p000 = new Vector3(x0, y0, z0), p100 = new Vector3(x1, y0, z0);
            Vector3 p010 = new Vector3(x0, y1, z0), p110 = new Vector3(x1, y1, z0);
            Vector3 p001 = new Vector3(x0, y0, z1), p101 = new Vector3(x1, y0, z1);
            Vector3 p011 = new Vector3(x0, y1, z1), p111 = new Vector3(x1, y1, z1);
            Vector3 s000 = rig.ProjectWorldToScreen(p000, groundY), s100 = rig.ProjectWorldToScreen(p100, groundY);
            Vector3 s010 = rig.ProjectWorldToScreen(p010, groundY), s110 = rig.ProjectWorldToScreen(p110, groundY);
            Vector3 s001 = rig.ProjectWorldToScreen(p001, groundY), s101 = rig.ProjectWorldToScreen(p101, groundY);
            Vector3 s011 = rig.ProjectWorldToScreen(p011, groundY), s111 = rig.ProjectWorldToScreen(p111, groundY);
            float minX = Mathf.Min(Mathf.Min(Mathf.Min(s000.x, s100.x), Mathf.Min(s010.x, s110.x)), Mathf.Min(Mathf.Min(s001.x, s101.x), Mathf.Min(s011.x, s111.x)));
            float maxX = Mathf.Max(Mathf.Max(Mathf.Max(s000.x, s100.x), Mathf.Max(s010.x, s110.x)), Mathf.Max(Mathf.Max(s001.x, s101.x), Mathf.Max(s011.x, s111.x)));
            float minY = Mathf.Min(Mathf.Min(Mathf.Min(s000.y, s100.y), Mathf.Min(s010.y, s110.y)), Mathf.Min(Mathf.Min(s001.y, s101.y), Mathf.Min(s011.y, s111.y)));
            float maxY = Mathf.Max(Mathf.Max(Mathf.Max(s000.y, s100.y), Mathf.Max(s010.y, s110.y)), Mathf.Max(Mathf.Max(s001.y, s101.y), Mathf.Max(s011.y, s111.y)));
            if (point.x < minX - 1f || point.x > maxX + 1f || point.y < minY - 1f || point.y > maxY + 1f)
                return false;

            bool hit = false;
            hit |= ProjectedQuadHit(point, s000, s100, s110, s010, ref depth);
            hit |= ProjectedQuadHit(point, s001, s101, s111, s011, ref depth);
            hit |= ProjectedQuadHit(point, s000, s001, s011, s010, ref depth);
            hit |= ProjectedQuadHit(point, s100, s101, s111, s110, ref depth);
            hit |= ProjectedQuadHit(point, s000, s100, s101, s001, ref depth);
            hit |= ProjectedQuadHit(point, s010, s110, s111, s011, ref depth);
            return hit;
        }

        bool ProjectedVoxHit(Wall body, Vector2 point, out int index, out float depth)
        {
            index = -1;
            depth = float.PositiveInfinity;
            Vox vox = body.vox;
            if (vox == null) return false;
            float size = 1f / vox.k;
            bool hit = false;
            for (int iz = 0; iz < vox.nz; iz++)
                for (int iy = 0; iy < vox.ny; iy++)
                    for (int ix = 0; ix < vox.nx; ix++)
                    {
                        int i = ix + vox.nx * (iy + vox.ny * iz);
                        if (vox.alive[i] == 0) continue;
                        float x = (float)body.x + ix * size;
                        float y = iy * size;
                        float z = (float)body.z + iz * size;
                        float candidate;
                        if (ProjectedBoxHit(point, x, y, z, x + size, y + size, z + size, out candidate)
                            && candidate < depth)
                        { hit = true; index = i; depth = candidate; }
                    }
            return hit;
        }

        Pick PickAtProjected(Vector2 m)
        {
            var p = new Pick();
            float bestDepth = float.PositiveInfinity;
            Vector2 ground;
            if (rig.TryGetGroundPoint(m, out ground))
            {
                float groundY = TiltedKnight.World.GroundElevation.YAt(ground.x, ground.y, W.COVER);
                Vector3 hit = new Vector3(ground.x, groundY, ground.y);
                float depth = rig.ProjectWorldToScreen(hit, groundY).z;
                if (depth > 0f)
                {
                    bestDepth = depth;
                    p.cell = true;
                    p.cx = Mathf.FloorToInt(ground.x);
                    p.cz = Mathf.FloorToInt(ground.y);
                }
            }

            if (tool == Tool.Walls || tool == Tool.Hit)
            foreach (var body in W.All())
            {
                float depth;
                if (body.vox != null)
                {
                    int vi;
                    if (ProjectedVoxHit(body, m, out vi, out depth) && depth < bestDepth)
                    { p = new Pick { wall = body.id, body = body, vox = true, vi = vi }; bestDepth = depth; }
                }
                else if (ProjectedBoxHit(m, (float)body.x, 0f, (float)body.z,
                    (float)(body.x + body.w), (float)body.h, (float)(body.z + body.d), out depth) && depth < bestDepth)
                { p = new Pick { wall = body.id, body = body, box = true }; bestDepth = depth; }
            }

            if (tool == Tool.Hit)
            foreach (var debris in W.debris)
            {
                float half = (float)(debris.s * 0.5), depth;
                if (ProjectedBoxHit(m, (float)debris.x - half, (float)debris.y - half, (float)debris.z - half,
                    (float)debris.x + half, (float)debris.y + half, (float)debris.z + half, out depth) && depth < bestDepth)
                { p = new Pick { deb = debris }; bestDepth = depth; }
            }
            if (tool == Tool.Turret)
            foreach (var turret in W.turrets)
            {
                float depth;
                float baseY = TiltedKnight.World.GroundElevation.YAt(turret.x + .5, turret.z + .5, W.COVER);
                if (ProjectedBoxHit(m, (float)turret.x - .46f, baseY, (float)turret.z - .46f,
                    (float)turret.x + .46f, baseY + .98f + (float)GameWorld.TL + .27f, (float)turret.z + .46f, out depth, baseY)
                    && depth < bestDepth)
                { p = new Pick { tur = turret }; bestDepth = depth; }
            }
            return p;
        }

        Pick PickAt(Vector2 m)
        {
            if (rig != null && !rig.linkFloorWall && Mathf.Abs(rig.wallPitch - rig.pitch) > 0.001f)
                return PickAtProjected(m);
            var p = new Pick();
            Ray ray = cam.ScreenPointToRay(m);
            double ox = ray.origin.x, oy = ray.origin.y, oz = ray.origin.z, dx = ray.direction.x, dy = ray.direction.y, dz = ray.direction.z, best = double.MaxValue, t, t1;
            Vector3 groundHit;
            float groundDistance;
            if (GroundHit(ray, out groundHit, out groundDistance))
            {
                best = groundDistance;
                p.cell = true;
                p.cx = Mathf.FloorToInt(groundHit.x);
                p.cz = Mathf.FloorToInt(groundHit.z);
            }
            foreach (var b in W.All())
            {
                int vi;
                if (b.vox != null)
                {
                    if (VoxPick.RayVox(b, ox, oy, oz, dx, dy, dz, out vi, out t) && t < best) { p = new Pick { wall = b.id, body = b, vox = true, vi = vi }; best = t; }
                }
                else if (VoxPick.RayBox(ox, oy, oz, dx, dy, dz, b.x, 0, b.z, b.x + b.w, b.h, b.z + b.d, out t, out t1) && t < best) { p = new Pick { wall = b.id, body = b, box = true }; best = t; }
            }
            foreach (var d in W.debris) if (VoxPick.RayDebris(d, ox, oy, oz, dx, dy, dz, out t) && t < best) { p = new Pick { deb = d }; best = t; }
            foreach (var u in W.turrets)
            {
                double baseY = TiltedKnight.World.GroundElevation.YAt(u.x + .5, u.z + .5, W.COVER);
                if (VoxPick.RayBox(ox, oy, oz, dx, dy, dz, u.x - .46, baseY, u.z - .46,
                    u.x + .46, baseY + .98 + GameWorld.TL + .27, u.z + .46, out t, out t1) && t < best)
                { p = new Pick { tur = u }; best = t; }
            }
            return p;
        }

        bool OverUI(Vector2 m)
        {
            Vector2 g = new Vector2(m.x, Screen.height - m.y);
            return (menuOpen && menuRect.Contains(g)) || (hud && hudRect.Contains(g))
                || (liveGround != null && liveGround.PointerOverMinimap(m));
        }

        // ---------- act() ----------
        void Act(int btn, Pick h)
        {
            if (tool == Tool.Hit) { HitAct(btn, h); return; }
            if (tool == Tool.Turret)
            {
                Turret tu = h.tur; if (tu == null && h.cell) tu = W.turrets.Find(o => (int)System.Math.Floor(o.x) == h.cx && (int)System.Math.Floor(o.z) == h.cz);
                if (btn == 2 && tu != null) W.turrets.Remove(tu); else if (btn == 0 && h.cell && tu == null) W.AddTurret(h.cx, h.cz);
                return;
            }
            if (tool == Tool.Walls)
            {
                if (btn == 2) { if (h.wall != 0) DelWall(h.wall); return; }
                if (btn == 0)
                {
                    if (h.wall != 0) { sel = h.wall; SyncSel(); }
                    else if (h.cell) { int w, d, hh; Dims(out w, out d, out hh); var o = AddWallHere(h.cx, h.cz, w, d, hh); sel = o.id; SyncSel(); }
                }
                return;
            }
            if (h.cell && W.Dig(btn, h.cx, h.cz)) { if (stoneFloor != null) stoneFloor.Refresh(true); }
        }
        // JS hitAct(): left = strike, right = heavy blow (x2.2). The first hit on an intact wall only turns it into pixels; the strike lands next frame.
        void HitAct(int btn, Pick h)
        {
            if (btn != 0 && btn != 2) return; bool right = btn == 2;
            if (h.vox) W.HitPixel(h.body, h.vi, right, CamPos());
            else if (h.deb != null) W.HitDebris(h.deb, right, CamPos());
            else if (h.box && h.body != null && h.body.vox == null) { W.HitBox(h.body); Changed(); pendOn = true; pendPos = Input.mousePosition; pendBtn = btn; }
        }
        void SyncSel() { var w = Sel(); selColBuf = w != null ? w.col : ""; }

        // ---------- per frame ----------
        void Update()
        {
            if (player == null)
            {
                PlayerController candidate = GetComponent<PlayerController>();
                if (candidate != null && candidate.isActiveAndEnabled) player = candidate;
            }
            bool typing = rig != null && rig.keyboardBlocked;
            if (player != null) player.EnsureWorld();
            if (W == null)
            {
                W = player != null ? player.World : new GameWorld();
                if (player == null && rig != null) { W.plX = rig.spawn.x; W.plZ = rig.spawn.y; }
            }
            if (W == null) return;
            if (player == null && rig != null)
            {
                // Keep the no-player navigation anchor as the browser's logical
                // player position, but move it through GameWorld.Move() so map
                // bounds and intact/crumbled wall collision match canStand().
                Vector2 logicalPosition = rig.NavigationPosition;
                W.plX = logicalPosition.x;
                W.plZ = logicalPosition.y;
                if (!typing)
                    W.Move(System.Math.Min(.05, (double)Time.unscaledDeltaTime),
                        Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow),
                        Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow),
                        Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow),
                        Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow));
                rig.SetNavigationPosition(new Vector2((float)W.plX, (float)W.plZ));
            }
            W.Tick(System.Math.Min(.05, (double)Time.deltaTime), CamPos());   // JS frame(): collapse, doWake, stepMobs, stepTurrets, physics
            UpdatePlayerMarker();
            if (lastCoverMode != W.COVER) SyncFloorMode(true);
            if (pendOn) { pendOn = false; var ph = PickAt(pendPos); if (ph.vox || ph.deb != null) HitAct(pendBtn, ph); }   // processPend()
            Vector2 m = Input.mousePosition;
            bool over = OverUI(m);
            if (rig != null) rig.mouseBlocked = over;

            if (!typing)
            {
                if (Input.GetKeyDown(KeyCode.Tab)) menuOpen = !menuOpen;
                if (Input.GetKeyDown(KeyCode.H)) hud = !hud;
                if (player == null && Input.GetKeyDown(KeyCode.P))
                {
                    showPlayerMarker = !showPlayerMarker;
                    if (playerMarkerRoot != null) playerMarkerRoot.SetActive(showPlayerMarker);
                }
                if (Input.GetKeyDown(KeyCode.R)) sideFacing = !sideFacing;
                if (Input.GetKeyDown(KeyCode.O)) outlineMode = (OutlineMode)(((int)outlineMode + 1) % 3);
                if ((Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)) && sel != 0) DelWall(sel);
            }

            if (Input.GetMouseButtonDown(0) && rig != null) rig.TryBeginPropDrag(m, over);
            if (Input.GetMouseButtonDown(0)) { downValid = !over && (rig == null || !rig.propDragging); if (downValid) { downPos = m; downHit = PickAt(m); } }
            if (Input.GetMouseButtonUp(0) && downValid)
            {
                downValid = false;
                if ((m - downPos).magnitude <= 6f) Act(0, downHit);   // JS: acts on release unless it turned into a pan
            }
            if (Input.GetMouseButtonDown(1) && !over) Act(2, PickAt(m));

            hasHover = !over; if (hasHover) hover = PickAt(m);
        }

        // ---------- overlays (GL lines, drawn on top like the JS 2D overlay) ----------
        static Material glMat;
        static void EnsureGL()
        {
            if (glMat != null) return;
            glMat = new Material(Shader.Find("TiltedKnight/ProjectColor") ?? Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            glMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            glMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glMat.SetInt("_Cull", 0); glMat.SetInt("_ZWrite", 0);
            glMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        }
        static void Seg(Vector3 a, Vector3 b, bool dashed)
        {
            if (!dashed) { GL.Vertex(a); GL.Vertex(b); return; }
            float len = (b - a).magnitude; if (len < 1e-4f) return; Vector3 dir = (b - a) / len;
            for (float t = 0; t < len; t += 0.45f) { GL.Vertex(a + dir * t); GL.Vertex(a + dir * Mathf.Min(len, t + 0.25f)); }
        }
        static void Box(float x, float z, float w, float d, float h, bool dashed)
        {
            foreach (float y in new[] { 0.01f, h })
            {
                Vector3 a = new Vector3(x, y, z), b = new Vector3(x + w, y, z), c = new Vector3(x + w, y, z + d), e = new Vector3(x, y, z + d);
                Seg(a, b, dashed); Seg(b, c, dashed); Seg(c, e, dashed); Seg(e, a, dashed);
            }
            foreach (var p in new[] { new Vector2(x, z), new Vector2(x + w, z), new Vector2(x + w, z + d), new Vector2(x, z + d) })
                Seg(new Vector3(p.x, 0.01f, p.y), new Vector3(p.x, h, p.y), dashed);
        }

        // Match WebPreview's face() outline: only camera-facing faces are outlined.
        // In All mode, each visible face also receives its original tile/voxel subdivision grid.
        static void FaceGrid(Vector3 origin, Vector3 u, Vector3 v, int across, int high)
        {
            Vector3 a = origin, b = origin + u * across, c = b + v * high, d = origin + v * high;
            Seg(a, b, false); Seg(b, c, false); Seg(c, d, false); Seg(d, a, false);
            for (int i = 1; i < across; i++) Seg(origin + u * i, origin + u * i + v * high, false);
            for (int j = 1; j < high; j++) Seg(origin + v * j, origin + u * across + v * j, false);
        }

        void DrawVisibleBodyFaces(Wall body, Vector3 eye)
        {
            float x0 = (float)body.x, x1 = (float)(body.x + body.w);
            float z0 = (float)body.z, z1 = (float)(body.z + body.d), h = (float)body.h;
            int w = Mathf.Max(1, (int)body.w), d = Mathf.Max(1, (int)body.d), height = Mathf.Max(1, (int)body.h);
            if (eye.z < z0) FaceGrid(new Vector3(x0, 0.01f, z0), Vector3.right, Vector3.up, w, height);
            if (eye.z > z1) FaceGrid(new Vector3(x0, 0.01f, z1), Vector3.right, Vector3.up, w, height);
            if (eye.x < x0) FaceGrid(new Vector3(x0, 0.01f, z0), Vector3.forward, Vector3.up, d, height);
            if (eye.x > x1) FaceGrid(new Vector3(x1, 0.01f, z0), Vector3.forward, Vector3.up, d, height);
            if (eye.y > h) FaceGrid(new Vector3(x0, h + 0.01f, z0), Vector3.right, Vector3.forward, w, d);
        }

        // Draw only exposed, camera-facing voxel faces. The browser's drawVox() computes
        // this neighbour mask before calling cube(); doing the same here avoids outlining
        // hidden internal faces and keeps All/At hit consistent on damaged walls.
        void DrawVisibleVoxel(Wall body, int ix, int iy, int iz, float size, int hiddenFaces, Vector3 eye)
        {
            float x = (float)body.x + ix * size, y = iy * size, z = (float)body.z + iz * size;
            float x1 = x + size, y1 = y + size, z1 = z + size;
            Vector3 a = new Vector3(x, y, z), b = new Vector3(x1, y, z);
            Vector3 d = new Vector3(x, y, z1), cc = new Vector3(x1, y, z1);
            Vector3 e = a + Vector3.up * size, f = b + Vector3.up * size;
            Vector3 h = d + Vector3.up * size, g = cc + Vector3.up * size;
            if ((hiddenFaces & 1) == 0 && eye.z < z) { Seg(a, b, false); Seg(b, f, false); Seg(f, e, false); Seg(e, a, false); }
            if ((hiddenFaces & 2) == 0 && eye.z > z1) { Seg(d, cc, false); Seg(cc, g, false); Seg(g, h, false); Seg(h, d, false); }
            if ((hiddenFaces & 4) == 0 && eye.x < x) { Seg(a, d, false); Seg(d, h, false); Seg(h, e, false); Seg(e, a, false); }
            if ((hiddenFaces & 8) == 0 && eye.x > x1) { Seg(b, cc, false); Seg(cc, g, false); Seg(g, f, false); Seg(f, b, false); }
            if ((hiddenFaces & 16) == 0 && eye.y > y1) { Seg(e, f, false); Seg(f, g, false); Seg(g, h, false); Seg(h, e, false); }
        }

        void DrawVoxelOutlines(Wall body, bool hotOnly, Vector3 eye)
        {
            var vox = body.vox;
            if (vox == null || vox.hot == null || vox.alive == null || vox.k <= 0 ||
                vox.nx <= 0 || vox.ny <= 0 || vox.nz <= 0) return;
            int stride = vox.nx * vox.ny;
            int count = Mathf.Min(vox.alive.Length, Mathf.Min(vox.hot.Length, vox.nx * vox.ny * vox.nz));
            float size = 1f / vox.k;
            for (int i = 0; i < count; i++)
            {
                if (vox.alive[i] == 0 || (hotOnly && vox.hot[i] == 0)) continue;
                int ix = i % vox.nx, iy = (i / vox.nx) % vox.ny, iz = i / stride;
                int hidden = 0;
                if (iz > 0 && vox.alive[i - stride] != 0) hidden |= 1;
                if (iz + 1 < vox.nz && i + stride < count && vox.alive[i + stride] != 0) hidden |= 2;
                if (ix > 0 && vox.alive[i - 1] != 0) hidden |= 4;
                if (ix + 1 < vox.nx && i + 1 < count && vox.alive[i + 1] != 0) hidden |= 8;
                if (iy + 1 < vox.ny && i + vox.nx < count && vox.alive[i + vox.nx] != 0) hidden |= 16;
                if (hidden == 31) continue;
                DrawVisibleVoxel(body, ix, iy, iz, size, hidden, eye);
            }
        }

        void OnRenderObject()
        {
            if (W == null || cam == null || Camera.current != cam) return;
            EnsureGL(); glMat.SetPass(0);
            GL.PushMatrix(); GL.MultMatrix(Matrix4x4.identity); GL.Begin(GL.LINES); GL.Color(Color.white);
            if (hasHover && hover.cell)
            {
                if (tool == Tool.Mine && !W.COVER && System.Math.Sqrt(System.Math.Pow(W.plX - (hover.cx + .5), 2) + System.Math.Pow(W.plZ - (hover.cz + .5), 2)) <= GameWorld.REACH)
                { float x = hover.cx, z = hover.cz; Seg(new Vector3(x, .01f, z), new Vector3(x + 1, .01f, z), false); Seg(new Vector3(x + 1, .01f, z), new Vector3(x + 1, .01f, z + 1), false); Seg(new Vector3(x + 1, .01f, z + 1), new Vector3(x, .01f, z + 1), false); Seg(new Vector3(x, .01f, z + 1), new Vector3(x, .01f, z), false); }
                if (tool == Tool.Walls)
                {
                    int gx = ClampI(hover.cx, GameWorld.X0, GameWorld.X0 + GameWorld.MAP_W - 1), gz = ClampI(hover.cz, GameWorld.Z0, GameWorld.Z0 + GameWorld.MAP_H - 1);
                    int w, d, h; Dims(out w, out d, out h); Box(gx, gz, w, d, h, true);   // dashed placement preview
                }
            }
            Vector3 outlineEye = rig != null ? rig.WallCameraPosition : cam.transform.position;
            if (outlineMode == OutlineMode.All)
            {
                foreach (var wall in W.walls)
                    foreach (var body in W.Bodies(wall))
                        if (body.vox == null) DrawVisibleBodyFaces(body, outlineEye);
                        else DrawVoxelOutlines(body, false, outlineEye);
            }
            else if (outlineMode == OutlineMode.Hit)
            {
                foreach (var wall in W.walls)
                    foreach (var body in W.Bodies(wall))
                        if (body.vox != null) DrawVoxelOutlines(body, true, outlineEye);
            }
            var s = Sel();
            if (tool == Tool.Walls && s != null) Box((float)s.x, (float)s.z, (float)s.w, (float)s.d, (float)s.h, true);   // dashed selection box
            GL.End(); GL.PopMatrix();
        }

        // ---------- HUD + menu ----------
        Texture2D white; GUIStyle mono;
        void Fill(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }

        void OnGUI()
        {
#if UNITY_EDITOR
            HandleDroppedPropImages();
#endif
            if (W == null) return;
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            if (mono == null)
            {
                mono = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = false };
                var f = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Menlo", "Courier New" }, 13); if (f != null) mono.font = f;
                mono.normal.textColor = Color.white;
            }
            if (hud) DrawHud();
            if (menuOpen) DrawMenu(); else GUI.Label(new Rect(Screen.width - 150, 8, 140, 20), "Tab: menu");
            if (rig != null)
            {
                string focused = menuOpen ? GUI.GetNameOfFocusedControl() : "";
                rig.keyboardBlocked = focused == "pg_base_colour"
                    || focused == "pg_clearing_colour"
                    || focused == "pg_dirt_colour"
                    || focused == "layout_json"
                    || focused == "new_wall_colour"
                    || focused == "selected_wall_colour";
            }
        }

        void DrawHud()
        {
            var parts = new List<string>();
            foreach (var n in GameWorld.LAYER) parts.Add(n + " " + W.inv[n]);
            for (int i = 1; i < GameWorld.ORE.Length; i++) parts.Add(GameWorld.ORE[i] + " " + W.inv[GameWorld.ORE[i]]);
            string l1 = string.Join("   ", parts);
            string l2 = tool == Tool.Mine ? (W.COVER ? "MINE  off while the ground is painted (Menu > Display > Floor)" : "MINE  left click mine, right click fill")
                      : tool == Tool.Walls ? "WALLS  left click place or select, right click delete"
                      : tool == Tool.Turret ? "TURRET  left click place, right click remove"
                      : "HIT  left click strike, right click heavy blow";
            Vector2 s1 = mono.CalcSize(new GUIContent(l1)), s2 = mono.CalcSize(new GUIContent(l2));
            float w = Mathf.Max(s1.x, s2.x) + 16, hh = 13 * 2 + 22;
            hudRect = new Rect(8, 8, w, hh);
            Fill(hudRect, Color.black);
            Fill(new Rect(8, 8, w, 1), Color.white); Fill(new Rect(8, 8 + hh - 1, w, 1), Color.white); Fill(new Rect(8, 8, 1, hh), Color.white); Fill(new Rect(8 + w - 1, 8, 1, hh), Color.white);
            GUI.Label(new Rect(16, 12, w, 20), l1, mono); GUI.Label(new Rect(16, 12 + 13 + 8, w, 20), l2, mono);
        }

        float Sld(string label, float v, float lo, float hi, string fmt)
        {
            GUILayout.BeginHorizontal(); GUILayout.Label(label + "  " + v.ToString(fmt), GUILayout.Width(170));
            v = GUILayout.HorizontalSlider(v, lo, hi); GUILayout.EndHorizontal(); return v;
        }

        int Step(string label, int v, int lo, int hi)
        {
            GUILayout.BeginHorizontal(); GUILayout.Label(label, GUILayout.Width(90));
            if (GUILayout.Button("-", GUILayout.Width(28))) v--;
            GUILayout.Label(v.ToString(), GUILayout.Width(34));
            if (GUILayout.Button("+", GUILayout.Width(28))) v++;
            GUILayout.EndHorizontal(); return Mathf.Clamp(v, lo, hi);
        }

        void DrawMenu()
        {
            menuRect = new Rect(Screen.width - 318, 8, 310, Screen.height - 16);
            GUI.Box(menuRect, "TiltedKnight  floor + walls");
            GUILayout.BeginArea(new Rect(menuRect.x + 6, menuRect.y + 24, menuRect.width - 12, menuRect.height - 30));
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.Label("Tool");
            int t = GUILayout.Toolbar((int)tool, new[] { "Mine", "Walls", "Hit", "Turret" }); tool = (Tool)t;
            GUILayout.Label("Mine: left click digs, right click fills. Walls: click the floor to place, click a wall to select, right click to delete. Hit: left strikes, right is a heavy blow. Turret: left places, right removes.");

            GUILayout.Space(6); GUILayout.Label("Crumble");
            W.PH_sub = Mathf.Round(Sld("Pixels per tile", (float)W.PH_sub, 1, 6, "0"));
            W.PH_tough = Mathf.Round(Sld("Toughness", (float)W.PH_tough, .3f, 3f, "0.0") * 10f) / 10.0;
            W.PH_power = Mathf.Round(Sld("Blow power", (float)W.PH_power, .5f, 4f, "0.0") * 10f) / 10.0;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Repair wall")) { var rw = Sel(); if (rw != null) { rw.vox = null; rw.parts = null; W.debris.RemoveAll(d => d.own == rw.id); W.Wake(); Changed(); } }
            if (GUILayout.Button("Repair all walls")) { foreach (var rw in W.walls) { rw.vox = null; rw.parts = null; } W.ClearDebris(); Changed(); }
            if (GUILayout.Button("Clear debris (" + W.debris.Count + ")")) W.ClearDebris();
            GUILayout.EndHorizontal();

            GUILayout.Space(6); GUILayout.Label("Turrets");
            W.TU_on = GUILayout.Toggle(W.TU_on, " Firing");
            W.TU_rate = Mathf.Round(Sld("Shots per second", (float)W.TU_rate, 2, 30, "0"));
            W.TU_power = Mathf.Round(Sld("Bullet damage", (float)W.TU_power, .5f, 4f, "0.0") * 10f) / 10.0;
            if (GUILayout.Button("Clear turrets (" + W.turrets.Count + ")")) { W.turrets.Clear(); W.bullets.Clear(); }

            GUILayout.Space(6); GUILayout.Label("Mobs  " + W.LiveMobs().Count + "/" + System.Math.Min(GameWorld.MOB_CAP, W.MB_max));
            W.MB_on = GUILayout.Toggle(W.MB_on, " Generator on");
            int mx = (int)Mathf.Round(Sld("Max mobs", W.MB_max, 1, 10, "0")); if (mx != W.MB_max) { W.MB_max = System.Math.Min(GameWorld.MOB_CAP, mx); W.TrimMobs(); }
            W.MB_every = Mathf.Round(Sld("Spawn interval (s)", (float)W.MB_every, 1, 10, "0"));
            W.MB_hp = Mathf.Round(Sld("Mob health", (float)W.MB_hp, 4, 100, "0") / 2f) * 2.0;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn one")) W.SpawnMob(false);
            if (GUILayout.Button("Remove mobs (" + W.mobs.Count + ")")) W.mobs.Clear();
            GUILayout.EndHorizontal();

            GUILayout.Space(6); GUILayout.Label("Display");
            bool painted = GUILayout.Toggle(W.COVER, " Painted ground (digging paused)");
            if (painted != W.COVER) { W.SetCover(painted); SyncFloorMode(true); }
            if (rig != null)
            {
                bool linked = GUILayout.Toggle(rig.linkFloorWall, " Link floor and wall angles");
                if (linked != rig.linkFloorWall) rig.SetFloorWallLinked(linked);
                float floorAngle = Sld("Floor angle", rig.pitch, 20f, 90f, "0");
                if (!Mathf.Approximately(floorAngle, rig.pitch)) rig.SetFloorPitch(floorAngle);
                if (!rig.linkFloorWall)
                {
                    float wallAngle = Sld("Wall angle", rig.wallPitch, 10f, 90f, "0");
                    if (!Mathf.Approximately(wallAngle, rig.wallPitch)) rig.SetWallPitch(wallAngle);
                }
                float distance = Sld("Distance", rig.dist, 16f, 150f, "0");
                if (!Mathf.Approximately(distance, rig.dist)) { rig.dist = distance; rig.Apply(); }
                if (cam != null)
                {
                    float fov = Sld("Lens (field of view)", cam.fieldOfView, 4f, 50f, "0");
                    if (!Mathf.Approximately(fov, cam.fieldOfView)) { cam.fieldOfView = fov; rig.Apply(); }
                }
                if (GUILayout.Button("Reset to project values")) rig.ResetViewToProjectValues();
            }
            bool dipOn = GUILayout.Toggle(TiltedKnight.World.ForestGround.DipOn, " Lowered clearing and path edges");
            bool dipChanged = dipOn != TiltedKnight.World.ForestGround.DipOn;
            if (dipChanged) TiltedKnight.World.ForestGround.DipOn = dipOn;
            float oldDip = (float)TiltedKnight.World.ForestGround.DipAmt;
            float newDip = Sld("Edge drop (tiles)", oldDip, 0f, .4f, "0.00");
            if (!Mathf.Approximately(oldDip, newDip))
            {
                TiltedKnight.World.ForestGround.DipAmt = newDip;
                dipChanged = true;
            }
            if (dipChanged && liveGround != null) liveGround.RequestRepaint();
            float oldSnowHeight = (float)TiltedKnight.World.BiomeWorld.SnowUp;
            float newSnowHeight = Sld("Snow height (tiles)", oldSnowHeight, 0f, .6f, "0.00");
            if (!Mathf.Approximately(oldSnowHeight, newSnowHeight))
            {
                TiltedKnight.World.BiomeWorld.SnowUp = newSnowHeight;
                TiltedKnight.World.BiomeWorld.SnowReset();
                if (liveGround != null) liveGround.RequestRepaint();
            }
            GUILayout.Space(6); GUILayout.Label("Painted ground");
            if (!pgPaintBuffersReady)
            {
                pgBaseBuffer = TiltedKnight.World.ForestGround.BaseColorHex;
                pgClearingBuffer = TiltedKnight.World.ForestGround.ClearingColorHex;
                pgDirtBuffer = TiltedKnight.World.ForestGround.DirtColorHex;
                pgPaintBuffersReady = true;
            }
            int previousLook = TiltedKnight.World.ForestGround.LookPreset;
            int pgLook = GUILayout.Toolbar(previousLook, new[] { "Forest reference", "Forest", "Desert", "Night" });
            if (pgLook != previousLook)
            {
                if (pgLook == 0 || pgLook == 1)
                { pgBaseBuffer = "#3d7a5c"; pgClearingBuffer = "#67a866"; pgDirtBuffer = "#8a7350"; }
                else if (pgLook == 2)
                { pgBaseBuffer = "#e0914e"; pgClearingBuffer = "#f2b469"; pgDirtBuffer = "#b4603c"; }
                else
                { pgBaseBuffer = "#24505a"; pgClearingBuffer = "#3a7a72"; pgDirtBuffer = "#4d5470"; }
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Base colour", GUILayout.Width(90));
            GUI.SetNextControlName("pg_base_colour");
            pgBaseBuffer = GUILayout.TextField(pgBaseBuffer ?? "");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Clearing colour", GUILayout.Width(90));
            GUI.SetNextControlName("pg_clearing_colour");
            pgClearingBuffer = GUILayout.TextField(pgClearingBuffer ?? "");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Dirt colour", GUILayout.Width(90));
            GUI.SetNextControlName("pg_dirt_colour");
            pgDirtBuffer = GUILayout.TextField(pgDirtBuffer ?? "");
            GUILayout.EndHorizontal();

            float pgGreen = Sld("Clearing amount", (float)TiltedKnight.World.ForestGround.GreenAmount, 0f, 1f, "0.00");
            int pgSeed = Step("Paint seed", TiltedKnight.World.BiomeWorld.Seed, -99999, 99999);
            bool resetPaint = false;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New painting")) pgSeed = UnityEngine.Random.Range(1, 10000);
            if (GUILayout.Button("Reset look"))
            {
                TiltedKnight.World.ForestGround.ResetPaintSettings();
                pgBaseBuffer = TiltedKnight.World.ForestGround.BaseColorHex;
                pgClearingBuffer = TiltedKnight.World.ForestGround.ClearingColorHex;
                pgDirtBuffer = TiltedKnight.World.ForestGround.DirtColorHex;
                resetPaint = true;
                if (liveGround != null) liveGround.RequestRepaint();
            }
            GUILayout.EndHorizontal();
            if (!resetPaint && (pgLook != TiltedKnight.World.ForestGround.LookPreset || pgBaseBuffer != TiltedKnight.World.ForestGround.BaseColorHex
                || pgClearingBuffer != TiltedKnight.World.ForestGround.ClearingColorHex || pgDirtBuffer != TiltedKnight.World.ForestGround.DirtColorHex
                || !Mathf.Approximately(pgGreen, (float)TiltedKnight.World.ForestGround.GreenAmount) || pgSeed != TiltedKnight.World.BiomeWorld.Seed))
            {
                TiltedKnight.World.ForestGround.ApplyPaintSettings(pgLook, pgBaseBuffer, pgClearingBuffer, pgDirtBuffer, pgGreen, pgSeed);
                // Browser repaint() is immediate. Show/repaint the live camera patch as soon
                // as one of its procedural colour inputs changes.
                if (liveGround != null) liveGround.RequestRepaint();
            }
            if (GUILayout.Button("Preview current ground (64 × 64 tiles)"))
            {
                if (liveGround != null) liveGround.RequestRepaint();
            }
            GUILayout.Label("Preview follows the camera. Baked speckles and brush marks remain visible outside the colour preview.");

            if (player != null)
                player.showMarker = GUILayout.Toggle(player.showMarker, " Show player marker (P)");
            else
            {
                bool nextMarker = GUILayout.Toggle(showPlayerMarker, " Show player marker (P)");
                if (nextMarker != showPlayerMarker)
                {
                    showPlayerMarker = nextMarker;
                    if (playerMarkerRoot != null) playerMarkerRoot.SetActive(showPlayerMarker);
                }
            }
            hud = GUILayout.Toggle(hud, " Backpack and tool readout (H)");
            if (rig != null && rig.propsRoot != null)
            {
                bool propsOn = GUILayout.Toggle(rig.propsRoot.gameObject.activeSelf, " Preview world props");
                if (propsOn != rig.propsRoot.gameObject.activeSelf)
                {
                    rig.propsRoot.gameObject.SetActive(propsOn);
                    if (rig.shadowRoot != null) rig.shadowRoot.gameObject.SetActive(propsOn);
                }
                float previewScale = Sld("Preview size", rig.propsScale, 0.4f, 2.5f, "0.0");
                if (!Mathf.Approximately(previewScale, rig.propsScale)) rig.SetPropsScale(previewScale);
                rig.propsLocked = GUILayout.Toggle(rig.propsLocked, " Lock world props (clicks pass through)");
                GUILayout.Label("Unlock props, then drag a prop with the left mouse button.");
#if UNITY_EDITOR
                GUILayout.Label("Drop multiple image files onto the Game view or use Add image…");
#elif UNITY_STANDALONE_WIN
                GUILayout.Label("Use Add image… to select one or more PNG/JPG/BMP/TGA files.");
#else
                GUILayout.Label("Copy images into: " + Path.Combine(Application.persistentDataPath,"TiltedKnight","UserProps"));
#endif
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Berry grove")) rig.JumpToGrove();
                if (GUILayout.Button("Back to start")) rig.JumpToSpawn();
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Scatter again (new world seed)"))
                {
                    int count = worldScatter != null ? worldScatter.ScatterAgain() : 0;
                    propMessage = worldScatter != null
                        ? "Generated " + count + " browser-style props (WP seed " + worldScatter.seed + ")."
                        : "World-prop scatter is not initialized in this scene.";
                }
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Add image…")) AddUserPropImage();
                if (GUILayout.Button("Remove added (" + addedPropSets.Count + ")")) RemoveAddedProps();
                GUILayout.EndHorizontal();
                if (!string.IsNullOrEmpty(propMessage)) GUILayout.Label(propMessage);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy layout as JSON")) CopyLayout();
            if (GUILayout.Button("Import JSON")) ImportLayout();
            GUILayout.EndHorizontal();
            GUI.SetNextControlName("layout_json");
            importJson = GUILayout.TextArea(importJson, GUILayout.MinHeight(58));
            if (!string.IsNullOrEmpty(layoutMessage)) GUILayout.Label(layoutMessage);

            GUILayout.Space(6); GUILayout.Label("Old stone floor settings");
            GUILayout.Label("Changing these regenerates the original diggable floor and resets mined cells.");
            int floorStyle = GUILayout.Toolbar(blackAndWhiteFloor ? 1 : 0,
                new[] { "TiltedKnight stone", "Black & white" });
            bool nextBlackAndWhite = floorStyle == 1;
            if (nextBlackAndWhite != blackAndWhiteFloor)
            {
                blackAndWhiteFloor = nextBlackAndWhite;
                if (stoneFloor != null) stoneFloor.SetBlackAndWhite(blackAndWhiteFloor);
            }
            double oldPit = W.PIT_AMOUNT, oldNoise = W.NOISE_SCALE, oldFlat = W.FLAT_RADIUS;
            W.PIT_AMOUNT = Sld("Pit amount", (float)W.PIT_AMOUNT, 0f, 1f, "0.00");
            W.NOISE_SCALE = Sld("Noise scale", (float)W.NOISE_SCALE, .02f, .2f, "0.00");
            W.FLAT_RADIUS = Sld("Flat radius", (float)W.FLAT_RADIUS, 0f, 20f, "0");
            int oldSeed = W.SEED;
            int newSeed = Step("Seed", W.SEED, -99999, 99999);
            if (newSeed != W.SEED) W.SEED = newSeed;
            if (oldPit != W.PIT_AMOUNT || oldNoise != W.NOISE_SCALE || oldFlat != W.FLAT_RADIUS || oldSeed != W.SEED) { W.Regenerate(); if (stoneFloor != null) stoneFloor.Refresh(true); }
            if (GUILayout.Button("Regenerate floor")) { W.Regenerate(); if (stoneFloor != null) stoneFloor.Refresh(true); }
            if (GUILayout.Button("Reset floor settings"))
            { W.PIT_AMOUNT = .5; W.NOISE_SCALE = .07; W.FLAT_RADIUS = 7; W.SEED = 7; W.Regenerate(); if (stoneFloor != null) stoneFloor.Refresh(true); }


            GUILayout.Space(6); GUILayout.Label("Walls");
            outlineMode = (OutlineMode)GUILayout.Toolbar((int)outlineMode, new[] { "Outlines off", "At hit", "All outlines (O)" });
            int ty = GUILayout.Toolbar(pillarType ? 1 : 0, new[] { "Standard (3)", "Pillar (5)" });
            if ((ty == 1) != pillarType) { pillarType = ty == 1; nwW = pillarType ? 5 : 3; roomL = nwW; }
            sideFacing = GUILayout.Toolbar(sideFacing ? 1 : 0, new[] { "Front-facing", "Side-facing (R)" }) == 1;
            nwW = Step("Length", nwW, 1, 12); nwD = Step("Thickness", nwD, 1, 12); nwH = Step("Height", nwH, 1, 12);
            GUILayout.BeginHorizontal(); GUILayout.Label("Colour (new)", GUILayout.Width(90));
            GUI.SetNextControlName("new_wall_colour");
            colBuf = GUILayout.TextField(colBuf, 7); if (Hex.IsMatch(colBuf)) nwCol = colBuf.ToLowerInvariant();
            var oc = GUI.color; GUI.color = Hex.IsMatch(colBuf) ? ParseCol(colBuf) : Color.gray; GUILayout.Label(white, GUILayout.Width(24), GUILayout.Height(18)); GUI.color = oc; GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(player != null ? "Add wall at player" : "Add wall at spawn"))
            {
                int w, d, h; Dims(out w, out d, out h);
                var o = AddWallHere((int)System.Math.Floor(W.plX) - (int)System.Math.Floor(w / 2.0), (int)System.Math.Floor(W.plZ) + 2, w, d, h); sel = o.id; SyncSel();
            }
            if (GUILayout.Button("Remove all")) { W.walls.Clear(); sel = 0; Changed(); }
            if (GUILayout.Button("Colour all")) { foreach (var w in W.walls) Recolor(w, nwCol); SyncSel(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(4); GUILayout.Label("Room preset (PixelForge layout)");
            presetIx = GUILayout.SelectionGrid(presetIx, presetNames, 1);
            roomL = Step("Length", roomL, 1, 6); roomH = Step("Height", roomH, 1, 12); roomT = Step("Thickness", roomT, 1, 3);
            if (GUILayout.Button(player != null ? "Build room around player" : "Build room at spawn")) { W.NewPillar = pillarType; W.NewCol = nwCol; W.BuildRoom(presetKeys[presetIx], roomL, roomH, roomT); Changed(); }

            GUILayout.Space(6);
            if (W.walls.Count == 0) GUILayout.Label("No walls yet. Add one, build a room, or switch to the Walls tool and click the floor.");
            int del = 0, pick = 0;
            foreach (var w in W.walls)
            {
                GUILayout.BeginHorizontal();
                var st = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, fontStyle = w.id == sel ? FontStyle.Bold : FontStyle.Normal };
                if (GUILayout.Button(w.name + "   " + w.w + "x" + w.d + "x" + w.h, st)) pick = w.id;
                if (GUILayout.Button("x", GUILayout.Width(24))) del = w.id;
                GUILayout.EndHorizontal();
            }
            if (pick != 0) { sel = pick; SyncSel(); }
            if (del != 0) DelWall(del);

            var s = Sel();
            if (s != null)
            {
                GUILayout.Space(6); GUILayout.Label(s.name);
                int nx = Step("X", (int)s.x, GameWorld.X0, GameWorld.X0 + GameWorld.MAP_W - 1), nz = Step("Z", (int)s.z, GameWorld.Z0, GameWorld.Z0 + GameWorld.MAP_H - 1);
                int nh = Step("Height", (int)s.h, 1, 12), nw2 = Step("Width", (int)s.w, 1, 24), nd = Step("Depth", (int)s.d, 1, 24);
                if (nx != (int)s.x || nz != (int)s.z || nh != (int)s.h || nw2 != (int)s.w || nd != (int)s.d) { s.x = nx; s.z = nz; s.h = nh; s.w = nw2; s.d = nd; Reshape(s); }
                bool pil = GUILayout.Toggle(s.pil, " Pillars");
                if (pil != s.pil) { s.pil = pil; s.vox = null; s.parts = null; Changed(); }
                GUILayout.BeginHorizontal(); GUILayout.Label("Colour", GUILayout.Width(90));
                GUI.SetNextControlName("selected_wall_colour");
                string nb = GUILayout.TextField(selColBuf, 7);
                if (nb != selColBuf) { selColBuf = nb; if (Hex.IsMatch(nb)) Recolor(s, nb.ToLowerInvariant()); }
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Rotate 90"))
                {
                    double tmp = s.w; s.w = s.d; s.d = tmp; s.ax = !s.ax; Reshape(s);
                }
                if (GUILayout.Button("Duplicate"))
                {
                    var n = W.AddWall(s.x + s.w, s.z, (int)s.w, (int)s.d, (int)s.h, s.name + " copy", s.ax, s.pil, s.col); sel = n.id; SyncSel(); Changed();
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView(); GUILayout.EndArea();
        }

        void AddUserPropImage()
        {
            if (rig == null || rig.propsRoot == null)
            {
                propMessage = "World props are not available in this scene.";
                return;
            }

            string[] paths = null;
#if UNITY_EDITOR
            string path = EditorUtility.OpenFilePanelWithFilters(
                "Add image prop", "", new[] { "Image files", "png,jpg,jpeg,bmp,tga" });
            if (!string.IsNullOrEmpty(path)) paths = new[] { path };
#elif UNITY_STANDALONE_WIN
            paths = WindowsImagePicker.Open("Add image prop");
#else
            string folder = Path.Combine(Application.persistentDataPath,"TiltedKnight","UserProps");
            try
            {
                Directory.CreateDirectory(folder);
                paths = Directory.GetFiles(folder);
            }
            catch (System.Exception e)
            {
                propMessage = "Could not read the image import folder: " + e.Message;
                return;
            }
            if (paths.Length == 0)
                propMessage = "Copy PNG/JPG/BMP/TGA images into: " + folder;
#endif
            if (paths == null || paths.Length == 0) return;

            int imported = 0;
            foreach (string item in paths)
            {
                string ext = Path.GetExtension(item).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp" && ext != ".tga") continue;
                if (AddUserPropImageFromPath(item)) imported++;
            }
            if (imported > 0)
            {
                propMessage = "Imported " + imported + " image set(s).";
                if (worldScatter != null) worldScatter.RefreshGroundShading();
            }
#if !UNITY_EDITOR && !UNITY_STANDALONE_WIN
            else if (string.IsNullOrEmpty(propMessage)) propMessage = "No supported images found in the UserProps folder.";
#else
            else if (string.IsNullOrEmpty(propMessage)) propMessage = "No supported image was selected.";
#endif
        }

#if UNITY_EDITOR
        void HandleDroppedPropImages()
        {
            Event e = Event.current;
            if (e == null || (e.type != EventType.DragUpdated && e.type != EventType.DragPerform)) return;
            string[] paths = DragAndDrop.paths;
            if (paths == null || paths.Length == 0) return;

            bool hasImage = false;
            for (int i = 0; i < paths.Length; i++)
            {
                string ext = Path.GetExtension(paths[i]).ToLowerInvariant();
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".tga")
                { hasImage = true; break; }
            }
            if (!hasImage) return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                int imported = 0;
                foreach (string path in paths)
                {
                    string ext = Path.GetExtension(path).ToLowerInvariant();
                    if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp" && ext != ".tga") continue;
                    if (AddUserPropImageFromPath(path)) imported++;
                }
                propMessage = imported > 0
                    ? "Imported " + imported + " dropped image set(s)."
                    : "No dropped images could be imported.";
                if (imported > 0 && worldScatter != null) worldScatter.RefreshGroundShading();
            }
            e.Use();
        }
#endif

        bool AddUserPropImageFromPath(string path)
        {
            if (rig == null || rig.propsRoot == null || string.IsNullOrEmpty(path)) return false;
            byte[] bytes;
            try
            {
                var info = new FileInfo(path);
                const long maxEncodedBytes = 64L * 1024L * 1024L;
                if (!info.Exists) { propMessage = Path.GetFileName(path) + " no longer exists."; return false; }
                if (info.Length <= 0 || info.Length > maxEncodedBytes)
                {
                    propMessage = Path.GetFileName(path) + " must be a non-empty image no larger than 64 MB.";
                    return false;
                }
                bytes = File.ReadAllBytes(path);
            }
            catch (System.Exception e)
            {
                propMessage = "Could not read " + Path.GetFileName(path) + ": " + e.Message;
                return false;
            }

            // Runtime-loaded PNG/JPG pixels are sRGB, not linear-light data.
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            bool loaded = false;
            try { loaded = texture.LoadImage(bytes, false); }
            catch (System.Exception e)
            {
                Destroy(texture);
                propMessage = Path.GetFileName(path) + " could not be decoded: " + e.Message;
                return false;
            }
            if (!loaded)
            {
                Destroy(texture);
                propMessage = Path.GetFileName(path) + " is not a supported image.";
                return false;
            }
            const long maxTexturePixels = 33554432L;
            if (texture.width <= 0 || texture.height <= 0
                || texture.width > 8192 || texture.height > 8192
                || (long)texture.width * texture.height > maxTexturePixels)
            {
                Destroy(texture);
                propMessage = Path.GetFileName(path) + " exceeds the 8192 px dimension or 32-megapixel image limit.";
                return false;
            }
            texture.name = Path.GetFileNameWithoutExtension(path) + "_UserProp";
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.DontSave;

            // Browser defType() defaults: ay=.82. Unity uses 100 PPU, browser uses 150 px per tile.
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .18f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = texture.name + "_Sprite";
            sprite.hideFlags = HideFlags.DontSave;

            var set = new AddedPropSet { name = Path.GetFileNameWithoutExtension(path), texture = texture, sprite = sprite };
            int placed = 0;
            for (int n = 0; n < AddedImageInstances; n++)
            {
                for (int attempt = 0; attempt < 400; attempt++)
                {
                    float left = Screen.width * .07f;
                    float right = menuOpen ? Mathf.Max(left + 1f, menuRect.x - 12f) : Screen.width * .93f;
                    Vector2 sample = new Vector2(Random.Range(left, right), Random.Range(Screen.height * .10f, Screen.height * .80f));
                    Vector2 ground;
                    if (!rig.TryGetGroundPoint(sample, out ground)) continue;
                    int tx = Mathf.FloorToInt(ground.x), tz = Mathf.FloorToInt(ground.y);
                    if (!GameWorld.InMap(tx, tz)
                        || Vector2.Distance(new Vector2((float)W.plX, (float)W.plZ), ground) < 2.5f
                        || W.WallAt(tx, tz)) continue;

                    if (TiltedKnight.World.ForestGround.IsReady)
                    {
                        double soil, pathCoverage, forestWeight;
                        TiltedKnight.World.ForestGround.VegetationSample(ground.x, ground.y,
                            out soil, out pathCoverage, out forestWeight);
                        if (pathCoverage > .15) continue;
                    }
                    if (attempt < 350 && IsCrowdedPropSpot(ground)) continue;

                    var go = new GameObject(set.name);
                    go.transform.SetParent(rig.propsRoot, false);
                    go.transform.position = new Vector3(ground.x,
                        TiltedKnight.World.GroundElevation.YAt(ground.x, ground.y, W.COVER), ground.y);
                    go.transform.rotation = Quaternion.Euler(rig.pitch, 0f, 0f);
                    go.transform.localScale = Vector3.one * (2f / 3f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sprite;
                    var dragPolicy = go.AddComponent<BrowserPropDragPolicy>();
                    dragPolicy.fixedWorldProp = false; // Browser addPropFiles() creates props without fixed=true.
                    sr.sortingOrder = Mathf.RoundToInt(-ground.y * 50f);
                    rig.RegisterPropScale(go.transform);
                    set.instances.Add(go.transform);
                    placed++;
                    break;
                }
            }

            if (placed == 0)
            {
                Destroy(sprite);
                Destroy(texture);
                propMessage = "No safe visible placement was found for " + Path.GetFileName(path) + ".";
                return false;
            }
            addedPropSets.Add(set);
            rig.propsRoot.gameObject.SetActive(true);
            propMessage = "Added " + set.name + ": " + placed + " placed image(s).";
            Debug.Log("[TiltedKnight] " + propMessage);
            return true;
        }

        bool IsCrowdedPropSpot(Vector2 ground)
        {
            if (rig == null || rig.propsRoot == null) return false;
            foreach (Transform child in rig.propsRoot)
            {
                if (child == null || child.GetComponent<SpriteRenderer>() == null) continue;
                float dx = child.position.x - ground.x;
                float dz = (child.position.z - ground.y) * 1.4f;
                if (Mathf.Sqrt(dx * dx + dz * dz) < 2.6f) return true;
            }
            return false;
        }

        void RemoveAddedProps()
        {
            int removed = 0;
            foreach (var set in addedPropSets)
            {
                foreach (var instance in set.instances)
                {
                    if (instance == null) continue;
                    if (rig != null) rig.UnregisterPropScale(instance);
                    Destroy(instance.gameObject);
                    removed++;
                }
                if (set.sprite != null) Destroy(set.sprite);
                if (set.texture != null)
                {
                    if (rig != null) rig.ForgetPropAlpha(set.texture);
                    Destroy(set.texture);
                }
            }
            addedPropSets.Clear();
            if (removed > 0 && worldScatter != null) worldScatter.RefreshGroundShading();
            propMessage = removed > 0 ? "Removed " + removed + " added image prop(s)." : "No added image props to remove.";
        }


        void CopyLayout()
        {
            var export = new LayoutExport
            {
                camera = new CameraExport
                {
                    floorAngle = rig != null ? rig.pitch : 44f,
                    wallAngle = rig != null ? rig.wallPitch : 44f,
                    linked = rig == null || rig.linkFloorWall,
                    fov = cam != null ? cam.fieldOfView : 22f,
                    distance = rig != null ? rig.dist : 36f
                },
                walls = W.walls.ConvertAll(w => new WallExport
                {
                    name = w.name, x = w.x, z = w.z, w = w.w, d = w.d, h = w.h, color = w.col, pillars = w.pil, axis = w.ax, axisDefined = true
                }).ToArray()
            };
            GUIUtility.systemCopyBuffer = JsonUtility.ToJson(export, true);
            layoutMessage = "Layout JSON copied to clipboard.";
            Debug.Log("[TiltedKnight] Layout JSON copied to clipboard.");
        }

        // Import the same layout shape emitted by the browser and this Unity port.
        // Validate the complete payload before replacing the current layout.
        void ImportLayout()
        {
            LayoutExport data;
            try
            {
                data = JsonUtility.FromJson<LayoutExport>(importJson);
                if (data == null || data.walls == null)
                    throw new System.FormatException("JSON must contain a walls array.");
                foreach (var item in data.walls)
                {
                    if (item == null || item.w <= 0 || item.d <= 0 || item.h <= 0 ||
                        item.w > 24 || item.d > 24 || item.h > 12 ||
                        item.x < GameWorld.X0 || item.z < GameWorld.Z0 ||
                        item.x + item.w > GameWorld.X0 + GameWorld.MAP_W ||
                        item.z + item.d > GameWorld.Z0 + GameWorld.MAP_H ||
                        !Hex.IsMatch(item.color))
                        throw new System.FormatException("A wall has invalid dimensions, position or colour.");
                }
            }
            catch (System.Exception e)
            {
                layoutMessage = "Import failed: " + e.Message;
                return;
            }

            W.ClearDebris();
            W.walls.Clear();
            sel = 0;
            foreach (var item in data.walls)
            {
                var wall = W.AddWall(item.x, item.z, (int)item.w, (int)item.d, (int)item.h,
                    string.IsNullOrEmpty(item.name) ? null : item.name, item.axisDefined ? item.axis : item.w >= item.d, item.pillars, item.color.ToLowerInvariant());
                if (wall != null) sel = wall.id;
            }
            if (data.camera != null)
            {
                if (rig != null)
                {
                    rig.SetFloorWallLinked(data.camera.linked);
                    rig.SetFloorPitch(Mathf.Clamp(data.camera.floorAngle, 20f, 90f));
                    if (!data.camera.linked) rig.SetWallPitch(Mathf.Clamp(data.camera.wallAngle, 10f, 90f));
                    rig.dist = Mathf.Clamp(data.camera.distance, 16f, 150f);
                }
                if (cam != null) cam.fieldOfView = Mathf.Clamp(data.camera.fov, 4f, 50f);
                if (rig != null) rig.Apply();
            }
            Changed();
            SyncSel();
            layoutMessage = "Imported " + data.walls.Length + " walls.";
            Debug.Log("[TiltedKnight] Imported " + data.walls.Length + " walls from layout JSON.");
        }

        static Color ParseCol(string hex) { int n = System.Convert.ToInt32(hex.Substring(1), 16); return new Color32((byte)(n >> 16), (byte)((n >> 8) & 255), (byte)(n & 255), 255); }
    }
}
