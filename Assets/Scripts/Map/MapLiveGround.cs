using System.Collections;
using System.Collections.Generic;
using TiltedKnight.World;
using UnityEngine;

namespace TiltedKnight.MapPreview
{
    /// <summary>
    /// Connects the baked map to the C# ground code (Stage 1 biomes + Stage 2 forest ground).
    ///  - HUD: the biome at the middle of the screen, from BiomeWorld (Stage 1).
    ///  - L: paints a window of ground around the camera focus LIVE from WorldGround.Color (Stage 1 + 2), on top of the baked ground,
    ///    so the two can be compared directly. Press L again to hide it, press it again later to repaint around the new focus.
    /// The live layer is colour only (the game's soil, blend and shading maths), without the baked speckles, blades and shrubs,
    /// so it is a check of the colour maths, not a replacement for the baked ground.
    /// </summary>
    [RequireComponent(typeof(MapCameraRig))]
    public class MapLiveGround : MonoBehaviour
    {
        public TextAsset plateBake, refBake;     // Assets/Data/ForestClearingBake.json, Assets/Data/ForestRefBake.json
        public Material groundOverlayMaterial;
        public Texture2D groundReferenceColor;
        public int windowTiles = 64;             // size of the live comparison window
        public int pixelsPerTile = 8;

        MapCameraRig rig;
        GameObject layer;
        Texture2D tex;
        Coroutine job, mapColorJob;
        bool inited, failed, mapOverlayResourcesChecked, mapOverlayCached, mapColorPending;
        bool mapColorReady;
        Texture2D mapRatioTexture;
        Color32[] groundReferencePixels, mapRatioPixels;
        int bakedMapSeed = int.MinValue, bakedMapSettingsRevision = -1;
        float bakedMapSnow = float.NaN, bakedMapDipAmount = float.NaN;
        bool bakedMapDipOn;
        int buildingMapSeed = int.MinValue, buildingMapSettingsRevision = -1;
        float buildingMapSnow = float.NaN, buildingMapDipAmount = float.NaN;
        bool buildingMapDipOn;
        sealed class GroundRendererState
        {
            public Renderer renderer;
            public Material originalMaterial;
            public Texture originalTexture;
            public MaterialPropertyBlock block;
        }
        readonly List<GroundRendererState> groundRenderers = new List<GroundRendererState>();
        string status = "";
        string biome = "";
        float renderedSnowUp = float.NaN;
        bool lastDipOn;
        float lastDipAmount;
        readonly List<MeshFilter> dipMeshes = new List<MeshFilter>();
        struct FlatGroundTile { public Transform transform; public float x, z, tierY; }
        readonly List<FlatGroundTile> flatGroundTiles = new List<FlatGroundTile>();
        GrassBladeRenderer bladeRenderer;
        int lastSettingsRevision = -1;
        int lastSeed = int.MinValue;
        float lastPaintX = float.NaN, lastPaintZ = float.NaN;
        const int MiniSize = 150;
        static readonly Color32[] MiniColours = {
            new Color32(70,150,84,255), new Color32(204,228,246,255),
            new Color32(232,188,108,255), new Color32(88,70,170,255),
            new Color32(60,56,84,255)
        };
        Texture2D minimap, whitePixel, playerMarker;
        bool minimapDragging;
        bool repaintPending;
        Rect MinimapRect { get { return new Rect(12f, Screen.height-MiniSize-12f, MiniSize, MiniSize); } }

        void Awake()
        {
            rig = GetComponent<MapCameraRig>();
            bladeRenderer = GetComponent<GrassBladeRenderer>();
            // Height, path and vegetation queries are used by the live map runtime,
            // not just by the optional L comparison overlay.
            if (EnsureInit())
            {
                CacheDipMeshes();
                lastDipOn = ForestGround.DipOn;
                lastDipAmount = (float)ForestGround.DipAmt;
                lastSettingsRevision = ForestGround.SettingsRevision;
                lastSeed = BiomeWorld.Seed;
            }
            BuildMinimap();
        }

        void BuildMinimap()
        {
            minimap = new Texture2D(MiniSize, MiniSize, TextureFormat.RGBA32, false, true);
            minimap.name = "TiltedKnight biome minimap";
            minimap.filterMode = FilterMode.Bilinear;
            minimap.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[MiniSize*MiniSize];
            var weights = new double[BiomeWorld.NB];
            for (int j=0;j<MiniSize;j++)
            for (int i=0;i<MiniSize;i++)
            {
                double wx=BiomeWorld.X0+(i+.5)/MiniSize*BiomeWorld.MapW;
                double wz=BiomeWorld.Z0+(j+.5)/MiniSize*BiomeWorld.MapH;
                BiomeWorld.BiomeMix(wx,wz,weights);
                double r=0,g=0,b=0;
                for(int k=0;k<BiomeWorld.NB;k++)
                { r+=MiniColours[k].r*weights[k]; g+=MiniColours[k].g*weights[k]; b+=MiniColours[k].b*weights[k]; }
                int row=MiniSize-1-j;
                pixels[row*MiniSize+i]=new Color32((byte)Mathf.Clamp(Mathf.RoundToInt((float)r),0,255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt((float)g),0,255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt((float)b),0,255),255);
            }
            minimap.SetPixels32(pixels); minimap.Apply(false,true);
            whitePixel=new Texture2D(1,1,TextureFormat.RGBA32,false,true);
            whitePixel.SetPixel(0,0,Color.white); whitePixel.Apply(false,true);
            playerMarker=new Texture2D(16,16,TextureFormat.RGBA32,false,true);
            playerMarker.name="Minimap player marker";
            var markerPixels=new Color32[16*16];
            for(int y=0;y<16;y++) for(int x=0;x<16;x++)
            {
                float dx=x-7.5f,dy=y-7.5f,d=Mathf.Sqrt(dx*dx+dy*dy);
                markerPixels[y*16+x]=d<=7.5f?(d<=5.2f?new Color32(255,255,255,255):new Color32(0,0,0,255)):new Color32(0,0,0,0);
            }
            playerMarker.SetPixels32(markerPixels); playerMarker.Apply(false,true);
        }

        void RebuildMinimap()
        {
            if (minimap != null) Destroy(minimap);
            if (whitePixel != null) Destroy(whitePixel);
            if (playerMarker != null) Destroy(playerMarker);
            BuildMinimap();
        }

        public void RequestRepaint()
        {
            if (rig == null || !EnsureInit()) return;
            if (layer == null) layer = MakeLayer();
            layer.SetActive(true);
            if (job != null) { repaintPending = true; return; }
            repaintPending = false;
            job = StartCoroutine(Paint(rig.focus.x, rig.focus.y - rig.lookZ));
        }

        public bool PointerOverMinimap(Vector2 screenBottomLeft)
        {
            Vector2 gui=new Vector2(screenBottomLeft.x,Screen.height-screenBottomLeft.y);
            Rect r=MinimapRect;
            return minimapDragging || r.Contains(gui) || new Rect(r.x,r.y-22,r.width,22).Contains(gui);
        }

        void JumpFromMinimap(Vector2 guiPoint)
        {
            if(rig==null)return;
            Rect r=MinimapRect;
            float x=BiomeWorld.X0+(guiPoint.x-r.x)/r.width*BiomeWorld.MapW;
            float z=BiomeWorld.Z0+(guiPoint.y-r.y)/r.height*BiomeWorld.MapH;
            x=Mathf.Clamp(x,BiomeWorld.X0+1.5f,BiomeWorld.X0+BiomeWorld.MapW-1.5f);
            z=Mathf.Clamp(z,BiomeWorld.Z0+1.5f,BiomeWorld.Z0+BiomeWorld.MapH-1.5f);
            rig.JumpToWorld(x,z);
        }

        void DrawMinimap()
        {
            if(minimap==null||rig==null)return;
            Rect r=MinimapRect;
            GUI.color=new Color(.04f,.04f,.04f,.9f);
            GUI.Box(new Rect(r.x-1,r.y-23,r.width+2,r.height+24),"");
            GUI.color=Color.white;
            if (rig.follow != null) rig.follow.EnsureWorld();
            Vector2 p=rig.NavigationPosition;
            GUI.Label(new Rect(r.x+5,r.y-21,r.width-10,20),biome+"  ·  1–5 jump");
            GUI.DrawTexture(r,minimap,ScaleMode.StretchToFill,false);
            float mx=r.x+(p.x-BiomeWorld.X0)/BiomeWorld.MapW*r.width;
            float my=r.y+(p.y-BiomeWorld.Z0)/BiomeWorld.MapH*r.height;
            float vw=26f/BiomeWorld.MapW*r.width,vh=16f/BiomeWorld.MapH*r.height;
            GUI.color=new Color(1,1,1,.75f);
            GUI.DrawTexture(new Rect(mx-vw*.5f,my-vh*.5f,vw,1),whitePixel);
            GUI.DrawTexture(new Rect(mx-vw*.5f,my+vh*.5f-1,vw,1),whitePixel);
            GUI.DrawTexture(new Rect(mx-vw*.5f,my-vh*.5f,1,vh),whitePixel);
            GUI.DrawTexture(new Rect(mx+vw*.5f-1,my-vh*.5f,1,vh),whitePixel);
            GUI.color=Color.white;
            GUI.DrawTexture(new Rect(mx-5,my-5,10,10),playerMarker);
            GUI.color=Color.white;
            Event e=Event.current;
            if(e.type==EventType.MouseDown&&e.button==0&&r.Contains(e.mousePosition))
            { minimapDragging=true; JumpFromMinimap(e.mousePosition); e.Use(); }
            else if(minimapDragging&&(e.type==EventType.MouseDrag||e.type==EventType.MouseMove))
            { JumpFromMinimap(e.mousePosition); e.Use(); }
            else if(minimapDragging&&e.type==EventType.MouseUp)
            { JumpFromMinimap(e.mousePosition); minimapDragging=false; e.Use(); }
        }

        void CacheDipMeshes()
        {
            dipMeshes.Clear();
            flatGroundTiles.Clear();
            GameObject groundRoot = GameObject.Find("Ground");
            if (groundRoot == null) return;
            foreach (var filter in groundRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter == null || filter.sharedMesh == null) continue;
                if (filter.sharedMesh.name.StartsWith("GroundDip_"))
                {
                    var copy = Instantiate(filter.sharedMesh);
                    copy.name = filter.sharedMesh.name + "_Runtime";
                    filter.sharedMesh = copy;
                    dipMeshes.Add(filter);
                }
                else if (filter.sharedMesh.name == "UnitGroundQuad" || filter.sharedMesh.name == "UnitQuad")
                {
                    // Non-detailed tiles are kept as quads at tierY - DipAt(tile centre).
                    // Cache tierY so they can follow DipOn/DipAmt and PG seed changes too.
                    float x = filter.transform.position.x + filter.transform.localScale.x * .5f;
                    float z = filter.transform.position.z + filter.transform.localScale.z * .5f;
                    float currentDip = (float)ForestGround.DipAt(x, z);
                    flatGroundTiles.Add(new FlatGroundTile
                    {
                        transform = filter.transform, x = x, z = z,
                        tierY = filter.transform.position.y + currentDip
                    });
                }
            }
        }

        void RefreshDipMeshes()
        {
            for (int i = 0; i < flatGroundTiles.Count; i++)
            {
                var tile = flatGroundTiles[i];
                if (tile.transform == null) continue;
                Vector3 p = tile.transform.position;
                p.y = tile.tierY - (float)ForestGround.DipAt(tile.x, tile.z);
                tile.transform.position = p;
            }
            foreach (var filter in dipMeshes)
            {
                if (filter == null || filter.sharedMesh == null) continue;
                var mesh = filter.sharedMesh;
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 oldWorld = filter.transform.TransformPoint(vertices[i]);
                    float y = -(float)ForestGround.DipAt(oldWorld.x, oldWorld.z);
                    Vector3 local = filter.transform.InverseTransformPoint(new Vector3(oldWorld.x, y, oldWorld.z));
                    vertices[i].y = local.y;
                }
                mesh.vertices = vertices;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
            if (bladeRenderer != null) bladeRenderer.RefreshGroundHeight();
        }

        bool EnsureInit()
        {
            // The static ForestGround data can be reset independently of this
            // component (for example after an editor/domain reload). Never trust
            // the instance flag unless the shared data is still initialized.
            if (ForestGround.IsReady) { inited = true; failed = false; return true; }
            inited = false;
            if (failed) return false;
            // Scene builders assign TextAssets immediately after AddComponent(), but
            // Unity invokes Awake before those assignments. Treat null as pending, not fatal.
            if (plateBake == null || refBake == null)
            { status = "live ground: waiting for forest bake assets"; return false; }
            try
            {
                ForestGround.Init(JsonUtility.FromJson<PlateBake>(plateBake.text), JsonUtility.FromJson<RefBake>(refBake.text));
                inited = true;
            }
            catch (System.Exception e) { failed = true; status = "live ground failed: " + e.Message; Debug.LogError("[TiltedKnight] " + e); }
            return inited;
        }

        void Update()
        {
            if (minimapDragging && !Input.GetMouseButton(0)) minimapDragging = false;
            if (rig == null) return;
            // Static ground data can be reset independently of this component.
            // Reinitialise from the assigned bake assets before any colour sampling.
            if (!ForestGround.IsReady)
            {
                inited = false;
                if (EnsureInit())
                {
                    CacheDipMeshes();
                    lastDipOn = ForestGround.DipOn;
                    lastDipAmount = (float)ForestGround.DipAmt;
                    lastSettingsRevision = ForestGround.SettingsRevision;
                    lastSeed = BiomeWorld.Seed;
                }
            }
            if (bladeRenderer == null) bladeRenderer = GetComponent<GrassBladeRenderer>();
            if (!mapOverlayResourcesChecked) TryInitialiseFullMapOverlay();
            if (rig.follow != null) rig.follow.EnsureWorld();
            Vector2 location = rig.NavigationPosition;
            biome = BiomeWorld.Names[BiomeWorld.BiomeAt(location.x, location.y)];

            bool dipChanged = lastDipOn != ForestGround.DipOn
                || !Mathf.Approximately(lastDipAmount, (float)ForestGround.DipAmt);
            bool settingsChanged = ForestGround.IsReady && lastSettingsRevision != ForestGround.SettingsRevision;
            bool seedChanged = lastSeed != BiomeWorld.Seed;
            if (ForestGround.IsReady && (dipChanged || settingsChanged))
            {
                RefreshDipMeshes();
                lastDipOn = ForestGround.DipOn;
                lastDipAmount = (float)ForestGround.DipAmt;
            }
            if (settingsChanged && bladeRenderer != null) bladeRenderer.Regenerate();
            if (seedChanged)
            {
                RebuildMinimap();
                lastSeed = BiomeWorld.Seed;
            }
            if (settingsChanged) lastSettingsRevision = ForestGround.SettingsRevision;

            float cx = rig.focus.x, cz = rig.focus.y - rig.lookZ;
            bool patchMoved = !float.IsNaN(lastPaintX)
                && (Mathf.Abs(cx - lastPaintX) > windowTiles * .25f
                    || Mathf.Abs(cz - lastPaintZ) > windowTiles * .25f);
            bool snowChanged = !Mathf.Approximately(renderedSnowUp, (float)BiomeWorld.SnowUp);
            bool fullMapColourChanged = false;
            if (mapColorJob != null)
                fullMapColourChanged = buildingMapSeed != BiomeWorld.Seed
                    || buildingMapSettingsRevision != ForestGround.SettingsRevision
                    || !Mathf.Approximately(buildingMapSnow, (float)BiomeWorld.SnowUp)
                    || buildingMapDipOn != ForestGround.DipOn
                    || !Mathf.Approximately(buildingMapDipAmount, (float)ForestGround.DipAmt);
            else if (mapColorReady)
                fullMapColourChanged = bakedMapSeed != BiomeWorld.Seed
                    || bakedMapSettingsRevision != ForestGround.SettingsRevision
                    || !Mathf.Approximately(bakedMapSnow, (float)BiomeWorld.SnowUp)
                    || bakedMapDipOn != ForestGround.DipOn
                    || !Mathf.Approximately(bakedMapDipAmount, (float)ForestGround.DipAmt);
            // Only refresh for actual map-colour inputs. renderedSnowUp belongs to the
            // optional L comparison patch and remains NaN while that patch is hidden.
            if (mapOverlayCached && (settingsChanged || seedChanged || fullMapColourChanged))
                RequestFullMapColourRefresh();
            if (layer != null && layer.activeSelf && (dipChanged || settingsChanged || seedChanged || patchMoved || snowChanged))
                repaintPending = true;
            // Browser ground chunks stream around the current view. Keep the live patch
            // centred on the camera/player rather than at its original L-key position.
            if (layer != null && layer.activeSelf && job == null
                && (repaintPending || patchMoved || snowChanged))
            {
                repaintPending = false;
                if (EnsureInit()) job = StartCoroutine(Paint(cx, cz));
                return;
            }

            if (!Input.GetKeyDown(KeyCode.L)) return;
            if (layer != null && layer.activeSelf && job == null) { layer.SetActive(false); status = "live ground hidden"; return; }
            if (job != null) return;
            if (!EnsureInit()) return;
            job = StartCoroutine(Paint(rig.focus.x, rig.focus.y - rig.lookZ));
        }

        IEnumerator Paint(float cx, float cz)
        {
            // A coroutine can outlive a domain/static reset. Revalidate immediately
            // before sampling so it cannot spam ForestGround.Init exceptions.
            if (!EnsureInit()) { job = null; yield break; }
            int n = windowTiles * pixelsPerTile;
            float x0 = Mathf.Round(cx - windowTiles * 0.5f), z0 = Mathf.Round(cz - windowTiles * 0.5f);
            if (tex == null || tex.width != n) { tex = new Texture2D(n, n, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Bilinear; }
            var px = new Color32[n * n];
            float t0 = Time.realtimeSinceStartup, slice = Time.realtimeSinceStartup;
            for (int j = 0; j < n; j++)
            {
                // A repaint may be suspended across an editor/domain reset. Do not
                // sample static ground data until its bake has been restored.
                if (!ForestGround.IsReady && !EnsureInit())
                {
                    job = null;
                    yield break;
                }
                double wz = z0 + (j + 0.5) / pixelsPerTile;
                for (int i = 0; i < n; i++)
                {
                    double wx = x0 + (i + 0.5) / pixelsPerTile;
                    // Sample the allocation-free colour struct; this loop writes hundreds of
                    // thousands of pixels whenever the live comparison patch is repainted.
                    GroundRgb c = WorldGround.SampleColor(wx, wz);
                    px[j * n + i] = new Color32(B(c.r), B(c.g), B(c.b), 255);
                }
                if (Time.realtimeSinceStartup - slice > 0.008f)
                {
                    status = "live ground: painting " + (100 * j / n) + "%";
                    yield return null;
                    slice = Time.realtimeSinceStartup;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            if (layer == null) layer = MakeLayer();
            layer.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = tex;
            layer.transform.position = new Vector3(x0, 0.08f, z0);
            layer.transform.localScale = new Vector3(windowTiles, 1f, windowTiles);
            UpdateLiveMeshHeight(x0, z0);
            lastPaintX = cx;
            lastPaintZ = cz;
            layer.SetActive(true);
            renderedSnowUp = (float)BiomeWorld.SnowUp;
            status = "live ground shown (" + windowTiles + "x" + windowTiles + " tiles, " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s). L = hide";
            job = null;
        }

        void UpdateLiveMeshHeight(float x0, float z0)
        {
            if (layer == null) return;
            var filter = layer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return;
            var mesh = filter.sharedMesh;
            var vertices = mesh.vertices;
            const int subdivisions = 4;
            int side = windowTiles * subdivisions + 1;
            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                int k = z * side + x;
                double wx = x0 + x / (double)subdivisions;
                double wz = z0 + z / (double)subdivisions;
                vertices[k].y = -(float)ForestGround.DipAt(wx, wz);
            }
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }


        void TryInitialiseFullMapOverlay()
        {
            mapOverlayResourcesChecked = true;
            if (groundOverlayMaterial == null)
                groundOverlayMaterial = Resources.Load<Material>("TiltedKnight/FullMapGroundOverlay");
            if (groundReferenceColor == null)
                groundReferenceColor = Resources.Load<Texture2D>("TiltedKnight/WorldGroundReference_v2");
            if (groundOverlayMaterial == null || groundReferenceColor == null)
            {
                status = "Full-map palette overlay unavailable; baked ground remains unchanged.";
                Debug.LogWarning("[TiltedKnight] Full-map palette resources are missing. Rebuild the MAP scene or use Tilted Knight > Bake full-map ground reference.");
                return;
            }
            try
            {
                if (groundReferenceColor.width <= 0 || groundReferenceColor.height <= 0
                    || groundReferenceColor.width != groundReferenceColor.height)
                    throw new System.InvalidOperationException(
                        "WorldGroundReference must be a non-empty square texture; imported size is "
                        + groundReferenceColor.width + " x " + groundReferenceColor.height + ".");
                // The scene's Ground PNGs are already the browser's baked artwork at the
                // default source settings. The reference texture was baked from the same
                // default WorldGround.SampleColor() values, so building a 1280x1280 ratio
                // texture on every launch only repeats the same colour field and stalls
                // startup. Defer that expensive pass until a paint/seed/snow setting changes.
                CacheGroundRenderers();
                if (groundRenderers.Count > 0)
                {
                    bakedMapSeed = BiomeWorld.Seed;
                    bakedMapSettingsRevision = ForestGround.SettingsRevision;
                    bakedMapSnow = (float)BiomeWorld.SnowUp;
                    bakedMapDipOn = ForestGround.DipOn;
                    bakedMapDipAmount = (float)ForestGround.DipAmt;
                    mapColorReady = true;
                    status = "Using the baked browser ground; palette recalculation is deferred until settings change.";
                }
            }
            catch (System.Exception e)
            {
                status = "Full-map palette overlay unavailable: " + e.Message;
                Debug.LogWarning("[TiltedKnight] " + status);
                mapOverlayCached = false;
            }
        }

        void CacheGroundRenderers()
        {
            if (mapOverlayCached) return;
            var root = GameObject.Find("Ground");
            if (root == null || groundOverlayMaterial == null) return;
            groundRenderers.Clear();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer == null || renderer.sharedMaterial == null) continue;
                Texture originalTexture = renderer.sharedMaterial.mainTexture;
                if (originalTexture == null) continue;
                groundRenderers.Add(new GroundRendererState
                {
                    renderer = renderer,
                    originalMaterial = renderer.sharedMaterial,
                    originalTexture = originalTexture,
                    block = new MaterialPropertyBlock()
                });
            }
            mapOverlayCached = groundRenderers.Count > 0;
        }

        void RequestFullMapColourRefresh()
        {
            if (!mapOverlayCached || groundReferenceColor == null) return;
            if (mapColorJob != null) { mapColorPending = true; return; }
            mapColorPending = false;
            mapColorJob = StartCoroutine(BuildFullMapRatioTexture());
        }

        IEnumerator BuildFullMapRatioTexture()
        {
            int renderSeed = BiomeWorld.Seed;
            int renderSettingsRevision = ForestGround.SettingsRevision;
            float renderSnow = (float)BiomeWorld.SnowUp;
            buildingMapSeed = renderSeed;
            buildingMapSettingsRevision = renderSettingsRevision;
            buildingMapSnow = renderSnow;
            buildingMapDipOn = ForestGround.DipOn;
            buildingMapDipAmount = (float)ForestGround.DipAmt;
            // The browser reference is baked at 2 pixels per tile. Keep the ratio
            // field at that native resolution so sub-tile snow lips, slab edges and
            // biome transitions are not averaged away to one sample per tile.
            const int baselineSize = 1280;
            const int perTile = 2;
            const int size = baselineSize;
            if (groundReferencePixels == null)
            {
                try
                {
                    Color32[] imported = groundReferenceColor.GetPixels32();
                    int sourceWidth = groundReferenceColor.width;
                    int sourceHeight = groundReferenceColor.height;
                    if (sourceWidth <= 0 || sourceHeight != sourceWidth
                        || imported == null || imported.Length != sourceWidth * sourceHeight)
                        throw new System.InvalidOperationException(
                            "Expected a readable square reference; imported size is "
                            + sourceWidth + " x " + sourceHeight + ".");

                    // Unity may downscale a source PNG to the platform's texture
                    // import limit (for example 1024 instead of 1280). The browser
                    // bake is still a 1280-square sampling grid, so resample the
                    // imported square texture instead of disabling the whole overlay.
                    if (sourceWidth == baselineSize)
                        groundReferencePixels = imported;
                    else
                    {
                        Color32[] normalized = new Color32[baselineSize * baselineSize];
                        for (int y = 0; y < baselineSize; y++)
                        {
                            int sourceY = Mathf.Min(sourceHeight - 1,
                                Mathf.FloorToInt((y + 0.5f) * sourceHeight / baselineSize));
                            for (int x = 0; x < baselineSize; x++)
                            {
                                int sourceX = Mathf.Min(sourceWidth - 1,
                                    Mathf.FloorToInt((x + 0.5f) * sourceWidth / baselineSize));
                                normalized[y * baselineSize + x] = imported[sourceY * sourceWidth + sourceX];
                            }
                        }
                        groundReferencePixels = normalized;
                        Debug.LogWarning("[TiltedKnight] WorldGroundReference was imported at "
                            + sourceWidth + " x " + sourceHeight + "; resampled to "
                            + baselineSize + " x " + baselineSize + " for the browser ground bake.");
                    }
                }
                catch (System.Exception e)
                {
                    status = "Ground reference texture is not readable: " + e.Message;
                    mapColorJob = null;
                    yield break;
                }
            }
            Color32[] baseline = groundReferencePixels;
            if (baseline == null || baseline.Length != baselineSize * baselineSize)
            {
                status = "Ground reference normalization failed; expected "
                    + baselineSize + " x " + baselineSize + " pixels.";
                mapColorJob = null;
                yield break;
            }

            if (mapRatioPixels == null || mapRatioPixels.Length != size * size)
                mapRatioPixels = new Color32[size * size];
            var ratioPixels = mapRatioPixels;
            float slice = Time.realtimeSinceStartup;
            for (int z = 0; z < size; z++)
            {
                double wz = BiomeWorld.Z0 + (z + .5) / (double)perTile;
                for (int x = 0; x < size; x++)
                {
                    double wx = BiomeWorld.X0 + (x + .5) / (double)perTile;
                    GroundRgb current = WorldGround.SampleColor(wx, wz);
                    Color32 original = baseline[z * baselineSize + x];
                    ratioPixels[z * size + x] = new Color32(
                        EncodeRatio(current.r, original.r),
                        EncodeRatio(current.g, original.g),
                        EncodeRatio(current.b, original.b), 255);
                }
                if (Time.realtimeSinceStartup - slice > .01f)
                {
                    status = "Full-map ground palette: " + (100 * z / size) + "%";
                    yield return null;
                    slice = Time.realtimeSinceStartup;
                }
            }

            if (mapRatioTexture == null)
            {
                mapRatioTexture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
                mapRatioTexture.name = "Full-map ground colour ratios";
                mapRatioTexture.wrapMode = TextureWrapMode.Clamp;
                mapRatioTexture.filterMode = FilterMode.Bilinear;
            }
            mapRatioTexture.SetPixels32(ratioPixels);
            mapRatioTexture.Apply(false, false);
            ApplyGroundRatioTexture();
            bakedMapSeed = renderSeed;
            bakedMapSettingsRevision = renderSettingsRevision;
            bakedMapSnow = renderSnow;
            bakedMapDipOn = buildingMapDipOn;
            bakedMapDipAmount = buildingMapDipAmount;
            mapColorReady = true;
            status = "Full-map palette applied (seed " + bakedMapSeed + ").";
            mapColorJob = null;

            if (mapColorPending)
            {
                mapColorPending = false;
                RequestFullMapColourRefresh();
            }
        }

        static byte EncodeRatio(double current, byte original)
        {
            float baseGamma = original / 255f;
            float currentGamma = Mathf.Clamp01((float)(current / 255.0));
            float baseLinear = Mathf.GammaToLinearSpace(baseGamma);
            float currentLinear = Mathf.GammaToLinearSpace(currentGamma);
            float ratio = baseLinear > .0005f ? currentLinear / baseLinear : 1f;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp(ratio, 0f, 4f) * 63.75f), 0, 255);
        }

        void ApplyGroundRatioTexture()
        {
            foreach (var state in groundRenderers)
            {
                if (state.renderer == null) continue;
                state.block.Clear();
                state.block.SetTexture("_MainTex", state.originalTexture);
                state.block.SetTexture("_RatioTex", mapRatioTexture);
                state.block.SetVector("_MapOrigin", new Vector4(BiomeWorld.X0, BiomeWorld.Z0, 0, 0));
                state.block.SetFloat("_MapSize", BiomeWorld.MapW);
                state.renderer.sharedMaterial = groundOverlayMaterial;
                state.renderer.SetPropertyBlock(state.block);
            }
        }

        void OnDestroy()
        {
            foreach (var state in groundRenderers)
            {
                if (state.renderer == null) continue;
                state.renderer.sharedMaterial = state.originalMaterial;
                state.renderer.SetPropertyBlock(null);
            }
            // MakeLayer() owns both the comparison mesh and its material. The
            // object is intentionally not parented to this component (it uses
            // world-space placement), so destroy all three explicitly on teardown.
            if (layer != null)
            {
                var filter = layer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
                var renderer = layer.GetComponent<MeshRenderer>();
                if (renderer != null && renderer.sharedMaterial != null) Destroy(renderer.sharedMaterial);
                Destroy(layer);
                layer = null;
            }
            if (mapRatioTexture != null) Destroy(mapRatioTexture);
            if (tex != null) Destroy(tex);
            if (minimap != null) Destroy(minimap);
            if (whitePixel != null) Destroy(whitePixel);
            if (playerMarker != null) Destroy(playerMarker);
        }

        static byte B(double v) { return (byte)Mathf.Clamp(Mathf.RoundToInt((float)v), 0, 255); }

        GameObject MakeLayer()
        {
            var go = new GameObject("LiveGround (Stage 1+2)");
            const int subdivisions = 4;
            int side = windowTiles * subdivisions + 1;
            var vertices = new Vector3[side * side];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[(side - 1) * (side - 1) * 6];
            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                int k = z * side + x;
                float u = x / (float)(side - 1), v = z / (float)(side - 1);
                vertices[k] = new Vector3(u, 0f, v);
                uv[k] = new Vector2(u, 1f - v);
            }
            int ti = 0;
            for (int z = 0; z < side - 1; z++)
            for (int x = 0; x < side - 1; x++)
            {
                int a = z * side + x, b = a + 1, d = a + side, c = d + 1;
                triangles[ti++] = a; triangles[ti++] = d; triangles[ti++] = c;
                triangles[ti++] = a; triangles[ti++] = c; triangles[ti++] = b;
            }
            var mesh = new Mesh { name = "LiveGroundDipGrid", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var sh = Shader.Find("TiltedKnight/ProjectTexture");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(sh);
            mr.sharedMaterial.SetFloat("_ZWrite", 0f);
            mr.sharedMaterial.renderQueue = 1995;
            mr.sortingOrder = -32000;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        void OnGUI()
        {
            DrawMinimap();
            GUI.Label(new Rect(14, 104, 520, 20), "Biome here: " + biome + "     L = live ground (Stage 1+2 C#) on/off");
            if (status.Length > 0) GUI.Label(new Rect(14, 124, 520, 20), status);
        }
    }
}
