using System;
using System.Collections.Generic;
using TiltedKnight.Core;
using TiltedKnight.Gameplay;
using UnityEngine;

namespace TiltedKnight.MapPreview
{
    /// <summary>
    /// Runtime visual port of WebPreview's old stone floor (drawCell/texQuad).
    /// Uses the original 8x8 tile atlas and the browser's deterministic tile,
    /// tint, ore and exposed-pit-wall rules. Only a camera-local window is meshed.
    /// </summary>
    public sealed class StoneFloorRenderer : MonoBehaviour
    {
        public GameWorld world;
        public MapCameraRig rig;
        public Texture2D atlas;
        public bool blackAndWhite;

        const int AtlasCells = 8, CellPx = 128, Gutter = 4, ArtPx = 120;
        static readonly int[] Plain = { 16, 17, 20, 5, 22, 24, 25, 10 };
        static readonly int[] Mossy = { 0, 1, 3, 4, 6, 7, 8, 9, 11, 12, 14, 15 };
        static readonly int[] Cracked = { 2, 19, 23, 27, 28, 13, 30, 31 };
        static readonly int[] SideX = { 1, -1, 0, 0 }, SideZ = { 0, 0, 1, -1 };
        static readonly Vector2[] UvTop = { new Vector2(0,0), new Vector2(0,1), new Vector2(1,1), new Vector2(1,0) };
        static readonly Vector2[] UvWallA = { new Vector2(0,1), new Vector2(1,1), new Vector2(1,0), new Vector2(0,0) };
        static readonly Vector2[] UvWallB = { new Vector2(1,1), new Vector2(0,1), new Vector2(0,0), new Vector2(1,0) };
        static readonly Color[] FloorTint = {
            Color.white, new Color(250/255f,232/255f,214/255f),
            new Color(206/255f,192/255f,190/255f), new Color(156/255f,152/255f,168/255f)
        };
        static readonly Color[] WallTint = {
            Color.white, new Color(236/255f,222/255f,208/255f),
            new Color(190/255f,180/255f,180/255f), new Color(146/255f,142/255f,156/255f)
        };
        static readonly float[] WallShade = { .84f, .84f, .78f, 1f };
        static readonly Color[] OreTint = {
            Color.clear, new Color(84/255f,80/255f,96/255f),
            new Color(176/255f,186/255f,206/255f), new Color(246/255f,206/255f,72/255f)
        };

        GameObject surface;
        Mesh mesh;
        Material material, blackAndWhiteMaterial;
        MeshRenderer surfaceRenderer;
        Camera sceneCamera;
        int lastX = int.MinValue, lastZ = int.MinValue, lastRadius = -1;
        int lastScreenWidth = -1, lastScreenHeight = -1;
        bool lastCover = true, lastBlackAndWhite;
        float lastWallPitch = float.NaN, lastFloorPitch = float.NaN;
        float lastFieldOfView = float.NaN, lastDistance = float.NaN;
        long lastDepthVersion = -1;

        void Start()
        {
            // StoneFloorRenderer is created on its own helper GameObject, not on the camera.
            // Resolve the actual projection camera through the rig or viewport bounds silently fall back.
            sceneCamera = rig != null ? rig.GetComponent<Camera>() : Camera.main;
            if (atlas == null)
            {
                atlas = Resources.Load<Texture2D>("tile_atlas");
#if UNITY_EDITOR
                if (atlas == null) atlas = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/tile_atlas.png");
#endif
            }
            if (atlas == null)
            {
                Debug.LogError("[TiltedKnight] Original tile_atlas.png not found; stone floor visuals cannot be rendered.");
                enabled = false;
                return;
            }
            Shader shader = Shader.Find("TiltedKnight/ProjectTexture");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Texture");
            material = new Material(shader) { mainTexture = atlas, name = "Original Stone Floor Atlas" };
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.renderQueue = 2450;
            Shader colourShader = Shader.Find("TiltedKnight/ProjectColor");
            if (colourShader == null) colourShader = Shader.Find("Unlit/Color");
            if (colourShader != null)
            {
                blackAndWhiteMaterial = new Material(colourShader) { name = "Black and white floor", renderQueue = 2450 };
                blackAndWhiteMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                blackAndWhiteMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                blackAndWhiteMaterial.SetInt("_ZWrite", 0);
            }
            surface = new GameObject("Original stone floor");
            surface.transform.SetParent(transform, false);
            var filter = surface.AddComponent<MeshFilter>();
            mesh = new Mesh { name = "StoneFloorVisibleWindow" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            filter.sharedMesh = mesh;
            surfaceRenderer = surface.AddComponent<MeshRenderer>();
            surfaceRenderer.sharedMaterial = blackAndWhite && blackAndWhiteMaterial != null
                ? blackAndWhiteMaterial : material;
            surfaceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surfaceRenderer.receiveShadows = false;
            Refresh(true);
        }

        int FallbackRadius()
        {
            return Mathf.Clamp(Mathf.CeilToInt(rig.dist * 1.8f) + 12, 48, 160);
        }

        bool TryGetViewportCellBounds(out int x0,out int z0,out int x1,out int z1)
        {
            x0=z0=x1=z1=0;
            if(sceneCamera==null)return false;
            Rect viewport=sceneCamera.pixelRect;
            if(viewport.width<=0f||viewport.height<=0f)return false;
            double minX=double.PositiveInfinity,minZ=double.PositiveInfinity;
            double maxX=double.NegativeInfinity,maxZ=double.NegativeInfinity;
            bool found=false;

            // Sample the active camera viewport, not the full game-window rectangle:
            // cameras can render into split-screen or inset pixelRects. Five samples
            // per axis also catch shallow-angle ground visible below the horizon.
            for(int j=0;j<=4;j++)
            for(int i=0;i<=4;i++)
            {
                Vector2 screen=new Vector2(viewport.xMin+viewport.width*(i*.25f),
                    viewport.yMin+viewport.height*(j*.25f));
                Vector2 hit;
                if(!rig.TryGetGroundPoint(screen,out hit))continue;
                Vector3 groundPoint=new Vector3(hit.x,0f,hit.y);
                if(Vector3.Distance(sceneCamera.transform.position,groundPoint)>sceneCamera.farClipPlane)continue;
                minX=Math.Min(minX,hit.x);minZ=Math.Min(minZ,hit.y);
                maxX=Math.Max(maxX,hit.x);maxZ=Math.Max(maxZ,hit.y);
                found=true;
            }
            return found && StoneFloorViewTracking.TryGetCellBounds(
                minX,minZ,maxX,maxZ,GameWorld.X0,GameWorld.Z0,
                GameWorld.MAP_W,GameWorld.MAP_H,8,out x0,out z0,out x1,out z1);
        }

        void RememberView(int cx,int cz,int radius)
        {
            lastX=cx;lastZ=cz;lastRadius=radius;lastCover=world.COVER;
            lastBlackAndWhite=blackAndWhite;
            lastDepthVersion=world.DepthVersion;lastWallPitch=rig.wallPitch;
            lastFloorPitch=rig.pitch;lastDistance=rig.dist;
            lastFieldOfView=sceneCamera!=null?sceneCamera.fieldOfView:float.NaN;
            lastScreenWidth=Screen.width;lastScreenHeight=Screen.height;
        }

        void LateUpdate()
        {
            if (world == null || rig == null || mesh == null) return;
            int cx = Mathf.FloorToInt(rig.focus.x), cz = Mathf.FloorToInt(rig.focus.y);
            int radius = FallbackRadius();
            bool coverChanged = lastCover != world.COVER;
            bool styleChanged = lastBlackAndWhite != blackAndWhite;
            bool moved = StoneFloorViewTracking.HasMoved(cx, cz, lastX, lastZ);
            bool cameraChanged = !Mathf.Approximately(lastWallPitch, rig.wallPitch)
                || !Mathf.Approximately(lastFloorPitch, rig.pitch)
                || !Mathf.Approximately(lastDistance, rig.dist)
                || (sceneCamera!=null&&!Mathf.Approximately(lastFieldOfView,sceneCamera.fieldOfView))
                || lastScreenWidth!=Screen.width || lastScreenHeight!=Screen.height;
            bool depthChanged = lastDepthVersion != world.DepthVersion;
            if (coverChanged || styleChanged || moved || radius != lastRadius || cameraChanged || depthChanged) Refresh(true);
        }

        public void Refresh(bool force)
        {
            if (world == null || rig == null || mesh == null) return;
            if (surface != null) surface.SetActive(!world.COVER);
            if (surfaceRenderer != null)
                surfaceRenderer.sharedMaterial = blackAndWhite && blackAndWhiteMaterial != null
                    ? blackAndWhiteMaterial : material;
            int cx = Mathf.FloorToInt(rig.focus.x), cz = Mathf.FloorToInt(rig.focus.y);
            int radius = FallbackRadius();
            if (world.COVER)
            {
                RememberView(cx,cz,radius);
                return;
            }

            int x0,z0,x1,z1;
            if(!TryGetViewportCellBounds(out x0,out z0,out x1,out z1))
            {
                x0=Mathf.Max(GameWorld.X0,cx-radius);
                x1=Mathf.Min(GameWorld.X0+GameWorld.MAP_W-1,cx+radius);
                z0=Mathf.Max(GameWorld.Z0,cz-radius);
                z1=Mathf.Min(GameWorld.Z0+GameWorld.MAP_H-1,cz+radius);
            }
            var vertices = new List<Vector3>(Mathf.Max(1024, (x1-x0+1)*(z1-z0+1)*8));
            var uvs = new List<Vector2>(vertices.Capacity);
            var colors = new List<Color>(vertices.Capacity);
            var triangles = new List<int>(vertices.Capacity * 2);
            var pitUv = new Vector2[4];
            // Browser drawCell() tests exposed pit faces against CWl.cp (the wall camera),
            // not the floor camera used for the ground projection.
            Vector3 cameraPosition = rig.WallCameraPosition;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int d = world.DepthAt(x, z);
                    float y = -d;
                    int floorCell = d == 0 ? FloorTile(x, z) : Mathf.Min(15, (int)(Noise.Hash(x, z, world.SEED + 11) * 16));
                    Vector2[] topUv = UvTop;
                    if (d != 0) { PitUv(x, z, pitUv); topUv = pitUv; }
                    Vector3 top0 = new Vector3(x, y + .018f, z);
                    Vector3 top1 = new Vector3(x, y + .018f, z + 1);
                    Vector3 top2 = new Vector3(x + 1, y + .018f, z + 1);
                    Vector3 top3 = new Vector3(x + 1, y + .018f, z);
                    if (blackAndWhite && blackAndWhiteMaterial != null)
                    {
                        AddSolidQuad(vertices, uvs, colors, triangles, top0, top1, top2, top3, Color.black);
                        AddFaceBorder(vertices, uvs, colors, triangles, top0, top1, top2, top3);
                    }
                    else
                    {
                        AddQuad(vertices, uvs, colors, triangles, top0, top1, top2, top3,
                            floorCell, d, topUv, FloorTint[Mathf.Clamp(d, 0, 3)]);
                    }

                    int ore = world.OreAt(x, z, d);
                    if (ore > 0)
                    {
                        if (blackAndWhite && blackAndWhiteMaterial != null)
                            AddTopNuggets(vertices, uvs, colors, triangles, x, y + .036f, z);
                        else
                            AddQuad(vertices, uvs, colors, triangles,
                                new Vector3(x + .15f, y + .035f, z + .15f), new Vector3(x + .15f, y + .035f, z + .85f),
                                new Vector3(x + .85f, y + .035f, z + .85f), new Vector3(x + .85f, y + .035f, z + .15f),
                                39, 20 + ore, UvTop, OreTint[ore]);
                    }

                    for (int side = 0; side < 4; side++)
                    {
                        int nx = x + SideX[side], nz = z + SideZ[side];
                        int nd = world.WallDepth(nx, nz);
                        if (nd <= d) continue;
                        // The browser only paints pit faces whose outward normal points toward the camera.
                        float mx = side < 2 ? x + (side == 0 ? 1f : 0f) : x + .5f;
                        float mz = side < 2 ? z + .5f : z + (side == 2 ? 1f : 0f);
                        if (SideX[side] * (cameraPosition.x - mx) + SideZ[side] * (cameraPosition.z - mz) <= 0f) continue;
                        Vector3 a, b;
                        if (side == 0) { a = new Vector3(x+1, 0, z); b = new Vector3(x+1, 0, z+1); }
                        else if (side == 1) { a = new Vector3(x, 0, z); b = new Vector3(x, 0, z+1); }
                        else if (side == 2) { a = new Vector3(x, 0, z+1); b = new Vector3(x+1, 0, z+1); }
                        else { a = new Vector3(x, 0, z); b = new Vector3(x+1, 0, z); }

                        for (int k = d; k < nd; k++)
                        {
                            Vector3 p0 = new Vector3(a.x, -k + .018f, a.z);
                            Vector3 p1 = new Vector3(b.x, -k + .018f, b.z);
                            Vector3 p2 = new Vector3(b.x, -k - 1 + .018f, b.z);
                            Vector3 p3 = new Vector3(a.x, -k - 1 + .018f, a.z);
                            int cell = k > 0
                                ? 32 + (int)(Noise.Hash(x * 31 + side, z * 17 + k, world.SEED + 24) * 4)
                                : ((((side < 2 ? z : x) & 1) == 0) ? 36 : 37);
                            Vector2[] wallUv = (side == 0 || side == 3) ? UvWallA : UvWallB;
                            if (blackAndWhite && blackAndWhiteMaterial != null)
                            {
                                AddSolidQuad(vertices, uvs, colors, triangles, p0, p1, p2, p3, Color.black);
                                AddFaceBorder(vertices, uvs, colors, triangles, p0, p1, p2, p3);
                                int monochromeOre = world.OreAt(x, z, k);
                                if (monochromeOre > 0)
                                    AddSideNuggets(vertices, uvs, colors, triangles, a, b, k, side);
                                continue;
                            }

                            Color tint = WallTint[Mathf.Clamp(k, 0, 3)] * WallShade[side];
                            AddQuadGradient(vertices, uvs, colors, triangles, p0, p1, p2, p3,
                                cell, 4 + Mathf.Min(k,3)*4 + side, wallUv, tint, tint * .8f);

                            // Ore is painted onto exposed pit faces too, offset slightly toward the viewer like the browser renderer.
                            int wallOre = world.OreAt(x, z, k);
                            if (wallOre > 0)
                            {
                                const float oreOffset = .012f;
                                Vector3 o0 = new Vector3(a.x + (b.x-a.x)*.15f + SideX[side]*oreOffset, -k-.15f, a.z + (b.z-a.z)*.15f + SideZ[side]*oreOffset);
                                Vector3 o1 = new Vector3(a.x + (b.x-a.x)*.85f + SideX[side]*oreOffset, -k-.15f, a.z + (b.z-a.z)*.85f + SideZ[side]*oreOffset);
                                Vector3 o2 = new Vector3(a.x + (b.x-a.x)*.85f + SideX[side]*oreOffset, -k-.85f, a.z + (b.z-a.z)*.85f + SideZ[side]*oreOffset);
                                Vector3 o3 = new Vector3(a.x + (b.x-a.x)*.15f + SideX[side]*oreOffset, -k-.85f, a.z + (b.z-a.z)*.15f + SideZ[side]*oreOffset);
                                AddQuad(vertices, uvs, colors, triangles, o0, o1, o2, o3,
                                    39, 20 + wallOre, wallUv, OreTint[wallOre]);
                            }
                        }
                    }
                }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
            mesh.RecalculateBounds();
            surface.SetActive(true);
            RememberView(cx,cz,radius);
        }

        public void SetBlackAndWhite(bool enabled)
        {
            if (blackAndWhite == enabled) return;
            blackAndWhite = enabled;
            Refresh(true);
        }

        static void AddSolidQuad(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour)
        {
            int start = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int i = 0; i < 4; i++) { uv.Add(Vector2.zero); col.Add(colour); }
            tri.Add(start); tri.Add(start + 1); tri.Add(start + 2);
            tri.Add(start); tri.Add(start + 2); tri.Add(start + 3);
        }

        // WebPreview draws each edge as a one-device-pixel Canvas stroke.
        // Derive a separate world-space width at each edge, perpendicular to that
        // edge in its face plane; this accounts for perspective and the different
        // screen scales of X- and Z-aligned edges.
        void AddFaceBorder(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 centre = (a + b + c + d) * .25f;
            Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
            if (normal.sqrMagnitude < .5f || rig == null) return;
            const float probe = .1f;
            Vector3[] points = { a, b, c, d };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p0 = points[i], p1 = points[(i + 1) & 3];
                Vector3 direction = (p1 - p0).normalized;
                Vector3 inward = Vector3.Cross(normal, direction).normalized;
                if (Vector3.Dot(inward, centre - (p0 + p1) * .5f) < 0f) inward = -inward;

                Vector3 midpoint = (p0 + p1) * .5f;
                Vector3 screen0 = rig.ProjectWorldToScreen(midpoint, 0f);
                Vector3 screen1 = rig.ProjectWorldToScreen(midpoint + inward * probe, 0f);
                float pixelsPerWorld = Vector2.Distance(
                    new Vector2(screen0.x, screen0.y),
                    new Vector2(screen1.x, screen1.y)) / probe;
                if (pixelsPerWorld <= .0001f || float.IsNaN(pixelsPerWorld) || float.IsInfinity(pixelsPerWorld))
                    continue;

                float halfWidth = Mathf.Clamp(1f / pixelsPerWorld, .001f, .15f) * .5f;
                Vector3 offset = inward * halfWidth;
                Vector3 lift = normal * .009f;
                // Centre the stroke on the shared cell edge. Adjacent cells then
                // draw the same strip instead of creating two parallel inset lines.
                AddSolidQuad(v, uv, col, tri, p0 - offset + lift, p1 - offset + lift,
                    p1 + offset + lift, p0 + offset + lift, Color.white);
            }
        }

        // WebPreview's poly() outlines every visible floor cell in one screen pixel.
        // Build a narrow inset strip on each face edge; this is projected with the
        // same camera shader as the cell, so it remains glued to the cell while panning.
        static void AddFaceBorder(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width)
        {
            Vector3 centre = (a + b + c + d) * .25f;
            Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
            if (normal.sqrMagnitude < .5f) return;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p0 = i == 0 ? a : i == 1 ? b : i == 2 ? c : d;
                Vector3 p1 = i == 0 ? b : i == 1 ? c : i == 2 ? d : a;
                Vector3 direction = (p1 - p0).normalized;
                Vector3 inward = Vector3.Cross(normal, direction).normalized;
                if (Vector3.Dot(inward, centre - (p0 + p1) * .5f) < 0f) inward = -inward;
                Vector3 offset = inward * (width * .5f);
                Vector3 lift = normal * .009f;
                // Centre the stroke on the shared cell edge. Adjacent cells then
                // draw the same strip instead of creating two parallel inset lines.
                AddSolidQuad(v, uv, col, tri, p0 - offset + lift, p1 - offset + lift,
                    p1 + offset + lift, p0 + offset + lift, Color.white);
            }
        }

        static void AddTopNuggets(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri,
            float x, float y, float z)
        {
            float[,] marks = { { .26f, .28f }, { .60f, .24f }, { .42f, .60f } };
            const float size = .17f * .7f;
            for (int i = 0; i < marks.GetLength(0); i++)
            {
                float x0 = x + .15f + marks[i, 0] * .7f;
                float z0 = z + .15f + marks[i, 1] * .7f;
                AddSolidQuad(v, uv, col, tri, new Vector3(x0, y, z0),
                    new Vector3(x0, y, z0 + size), new Vector3(x0 + size, y, z0 + size),
                    new Vector3(x0 + size, y, z0), Color.white);
            }
        }

        static void AddSideNuggets(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri,
            Vector3 a, Vector3 b, int depth, int side)
        {
            float[,] marks = { { .26f, .28f }, { .60f, .24f }, { .42f, .60f } };
            const float size = .17f * .7f, offset = .014f;
            Vector3 push = new Vector3(SideX[side] * offset, 0f, SideZ[side] * offset);
            for (int i = 0; i < marks.GetLength(0); i++)
            {
                float t0 = .15f + marks[i, 0] * .7f;
                float t1 = t0 + size;
                float y0 = -depth - .15f - marks[i, 1] * .7f;
                Vector3 p0 = Vector3.Lerp(a, b, t0) + push + Vector3.up * y0;
                Vector3 p1 = Vector3.Lerp(a, b, t1) + push + Vector3.up * y0;
                Vector3 p2 = p1 + Vector3.down * size;
                Vector3 p3 = p0 + Vector3.down * size;
                AddSolidQuad(v, uv, col, tri, p0, p1, p2, p3, Color.white);
            }
        }

        int FloorTile(int x, int z)
        {
            double damp = Noise.VNoise(x * .11, z * .11, world.SEED + 30);
            double t = Mathf.Clamp01((float)((damp - .45) / .25));
            double moss = .04 + .56 * t * t * (3 - 2 * t);
            int[] set = Noise.Hash(x, z, world.SEED + 21) < moss ? Mossy
                : Noise.Hash(x, z, world.SEED + 22) < .16 ? Cracked : Plain;
            return set[Mathf.Clamp((int)(Noise.Hash(x, z, world.SEED + 23) * set.Length), 0, set.Length - 1)];
        }

        void PitUv(int x, int z, Vector2[] r)
        {
            int rot = Mathf.Min(3, (int)(Noise.Hash(x, z, world.SEED + 12) * 4));
            r[0] = UvTop[rot]; r[1] = UvTop[(1 + rot) & 3];
            r[2] = UvTop[(2 + rot) & 3]; r[3] = UvTop[(3 + rot) & 3];
            if (Noise.Hash(x, z, world.SEED + 13) < .5) { Vector2 swap = r[1]; r[1] = r[3]; r[3] = swap; }
        }

        void AddQuadGradient(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, int cell, int tint, Vector2[] localUv,
            Color topColor, Color bottomColor)
        {
            int start = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int i = 0; i < 4; i++) uv.Add(AtlasUv(cell, localUv[i]));
            col.Add(topColor); col.Add(topColor); col.Add(bottomColor); col.Add(bottomColor);
            tri.Add(start); tri.Add(start+1); tri.Add(start+2);
            tri.Add(start); tri.Add(start+2); tri.Add(start+3);
        }

        void AddQuad(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, int cell, int tint, Vector2[] localUv, Color color)
        {
            int start = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int i = 0; i < 4; i++) uv.Add(AtlasUv(cell, localUv[i]));
            for (int i = 0; i < 4; i++) col.Add(color);
            tri.Add(start); tri.Add(start+1); tri.Add(start+2);
            tri.Add(start); tri.Add(start+2); tri.Add(start+3);
        }

        Vector2 AtlasUv(int cell, Vector2 p)
        {
            int col = cell % AtlasCells, row = cell / AtlasCells;
            float u = (col * CellPx + Gutter + p.x * ArtPx) / (AtlasCells * CellPx);
            float v = ((AtlasCells - 1 - row) * CellPx + Gutter + p.y * ArtPx) / (AtlasCells * CellPx);
            return new Vector2(u, v);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
            if (blackAndWhiteMaterial != null) Destroy(blackAndWhiteMaterial);
        }
    }
}