using System.Collections.Generic;
using System.IO;
using TiltedKnight.MapPreview;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TiltedKnight.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/TK_Map.unity from the baked data: the real painted ground of the web game (two detail tiers),
    /// every world prop at its exact position/size (incl. the runtime-recoloured biome variants), contact shadows, and the game's camera.
    /// Runs once automatically the first time the project opens; rebuild any time from  Tilted Knight > Build MAP scene.
    /// </summary>
    [InitializeOnLoad]
    public static class MapSceneBuilder
    {
        const string Root = "Assets/MapBake";
        const string ScenePath = "Assets/Scenes/TK_Map.unity";
        static string ProjectRoot { get { return Path.GetDirectoryName(Application.dataPath); } }

        static MapSceneBuilder()
        {
            if (Application.isBatchMode) return;
            if (!File.Exists(Path.Combine(ProjectRoot, Root + "/WorldProps.json"))) return;
            if (File.Exists(Path.Combine(ProjectRoot, ScenePath))) return;
            string key = "TK_MapAutoBuild_v1_" + Application.dataPath;
            if (EditorPrefs.GetBool(key, false)) return;
            EditorApplication.delayCall += () => { EditorPrefs.SetBool(key, true); Build(false); };
        }

        [MenuItem("Tilted Knight/Build MAP scene (rebuild)")]
        static void MenuBuild() { Build(true); }

        static Mesh UnitQuad()
        {
            string p = Root + "/Materials/UnitGroundQuad.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (m != null) return m;
            m = new Mesh { name = "UnitGroundQuad" };
            m.vertices = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1) };
            // image row 0 (top of the PNG) is the smallest z, so v = 1 at z = 0
            m.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static bool IntersectsDipWindow(float x0, float z0, float size)
        {
            const float showX = 6f, showZ = -16f, window = 44f;
            return x0 < showX + window && x0 + size > showX - window
                && z0 < showZ + window && z0 + size > showZ - window;
        }

        // Browser buildDip(): ground is lowered by the dip field, except the dirt clearing.
        // The browser samples the DR=4 field at integer tile corners for ground cells.
        static Mesh GroundDipMesh(string assetName, float x0, float z0, float size)
        {
            const int perTile = 1;
            int n = Mathf.Max(1, Mathf.RoundToInt(size * perTile));
            var vertices = new Vector3[(n + 1) * (n + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[n * n * 6];
            for (int j = 0; j <= n; j++)
            {
                float v = j / (float)n;
                for (int i = 0; i <= n; i++)
                {
                    float u = i / (float)n;
                    float wx = x0 + u * size, wz = z0 + v * size;
                    int k = j * (n + 1) + i;
                    vertices[k] = new Vector3(u, -(float)TiltedKnight.World.ForestGround.DipAt(wx, wz), v);
                    uv[k] = new Vector2(u, 1f - v);
                }
            }
            int ti = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + 1, d = a + n + 1, cc = d + 1;
                    triangles[ti++] = a; triangles[ti++] = d; triangles[ti++] = cc;
                    triangles[ti++] = a; triangles[ti++] = cc; triangles[ti++] = b;
                }
            var mesh = new Mesh { name = "GroundDip_" + assetName };
            if (vertices.Length > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string assetPath = Root + "/Materials/GroundDip_" + assetName + ".asset";
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
            return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        }


        sealed class CutoutMeta
        {
            public string id;
            public float ay,fx,fz;
            public CutoutMeta(string id,float ay,float fx,float fz){this.id=id;this.ay=ay;this.fx=fx;this.fz=fz;}
        }

        static readonly CutoutMeta[] BrowserCutouts =
        {
            new CutoutMeta("tree_a",.965f,.1f,.06f),new CutoutMeta("tree_b",.965f,.1f,.06f),
            new CutoutMeta("cactus_tall_branching",.93f,.26f,.14f),new CutoutMeta("cactus_round_flowering",.9f,.34f,.2f),
            new CutoutMeta("cactus_prickly_pear",.9f,.34f,.2f),new CutoutMeta("bones_horned_skull",.8f,.4f,.26f),
            new CutoutMeta("bones_horned_skull_variant",.8f,.4f,.26f),new CutoutMeta("bones_ribcage",.78f,.42f,.24f),
            new CutoutMeta("bones_ribcage_skull",.8f,.42f,.26f),new CutoutMeta("bones_ribcage_skull_variant",.8f,.42f,.26f),
            new CutoutMeta("bones_ribcage_variant",.78f,.42f,.24f),new CutoutMeta("snow_bush",.9f,.38f,.22f),
            new CutoutMeta("snow_ice_rocks",.86f,.4f,.24f),new CutoutMeta("snow_ice_spires",.9f,.34f,.2f),
            new CutoutMeta("mushroom_blue",.9f,.3f,.18f),new CutoutMeta("mushrooms_pink_cluster",.9f,.3f,.18f),
            new CutoutMeta("mushrooms_purple_orange_cluster",.9f,.3f,.18f),new CutoutMeta("crystals_amber_blue",.88f,.34f,.2f),
            new CutoutMeta("crystals_purple",.88f,.32f,.18f),new CutoutMeta("crystals_turquoise_purple",.88f,.34f,.2f)
        };

        static Sprite LoadArtCutout(string id,float ay)
        {
            string path="Assets/Art/world/cutouts/"+id+".png";
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if(sprite==null)return null;
            var ti=AssetImporter.GetAtPath(path) as TextureImporter;
            if(ti!=null)
            {
                var settings=new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                bool changed=ti.textureType!=TextureImporterType.Sprite
                    || ti.spriteImportMode!=SpriteImportMode.Single
                    || Mathf.Abs(ti.spritePixelsPerUnit-100f)>.001f
                    || settings.spriteAlignment!=(int)SpriteAlignment.Custom
                    || (ti.spritePivot-new Vector2(.5f,1f-ay)).sqrMagnitude>.000001f;
                if(changed)
                {
                    ti.textureType=TextureImporterType.Sprite;
                    ti.spriteImportMode=SpriteImportMode.Single;
                    ti.spritePixelsPerUnit=100f;
                    ti.alphaIsTransparency=true;
                    ti.mipmapEnabled=false;
                    ti.filterMode=FilterMode.Bilinear;
                    ti.textureCompression=TextureImporterCompression.Uncompressed;
                    settings.spriteAlignment=(int)SpriteAlignment.Custom;
                    settings.spriteMeshType=SpriteMeshType.FullRect;
                    ti.SetTextureSettings(settings);
                    ti.spritePivot=new Vector2(.5f,1f-ay);
                    ti.SaveAndReimport();
                    sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
                }
            }
            return sprite;
        }

        static Sprite LoadPropSprite(string id,float ay)
        {
            Sprite sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Props/"+id+".png");
            if(sprite!=null)return sprite;
            return LoadArtCutout(id,ay);
        }

        static void BuildPropCatalogue(MapData data,out TiltedKnight.MapPreview.PropType[] types,out Sprite[] sprites)
        {
            var typeList=new List<TiltedKnight.MapPreview.PropType>(data.types??new TiltedKnight.MapPreview.PropType[0]);
            var spriteList=new List<Sprite>(typeList.Count);
            var byId=new Dictionary<string,int>();
            for(int i=0;i<typeList.Count;i++)
            {
                var t=typeList[i];
                if(t==null){spriteList.Add(null);continue;}
                byId[t.id]=i;
                spriteList.Add(LoadPropSprite(t.id,t.ay));
            }

            // The browser's WP_TABLE references all cutout pack entries, not just
            // the subset used by the baked fixed-seed WorldProps.json. Register them
            // all so new scatter seeds can actually reach the other desert/snow items.
            foreach(var m in BrowserCutouts)
            {
                if(byId.ContainsKey(m.id))continue;
                Sprite sprite=LoadArtCutout(m.id,m.ay);
                if(sprite==null)continue;
                var t=new TiltedKnight.MapPreview.PropType
                {
                    id=m.id,w=Mathf.RoundToInt(sprite.rect.width),h=Mathf.RoundToInt(sprite.rect.height),
                    ay=m.ay,fx=m.fx,fz=m.fz
                };
                byId[m.id]=typeList.Count;
                typeList.Add(t);
                spriteList.Add(sprite);
            }

            types=typeList.ToArray();
            sprites=spriteList.ToArray();
        }

        static Material GetPropTintMaterial()
        {
            const string path=Root+"/Materials/WorldPropTint.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat!=null)return mat;
            var shader=Shader.Find("TiltedKnight/WorldPropTint");
            if(shader==null)
            {
                Debug.LogError("[TiltedKnight] WorldPropTint shader missing; browser biome-tint variants will use their untinted source sprites.");
                return null;
            }
            mat=new Material(shader){name="Browser biome prop tint"};
            AssetDatabase.CreateAsset(mat,path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        static Material GetMat(string path, Texture tex, string shaderName)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var sh = Shader.Find(shaderName);
                if (sh == null) sh = Shader.Find("Sprites/Default");
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.mainTexture = tex;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D ShadowTexture()
        {
            string path = Root + "/Materials/ShadowBlob.png";
            string full = Path.Combine(ProjectRoot, path);
            if (!File.Exists(full))
            {
                var t = new Texture2D(64, 32, TextureFormat.RGBA32, false);
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float nx = (x + 0.5f) / 64f * 2f - 1f, ny = (y + 0.5f) / 32f * 2f - 1f;
                        float d = Mathf.Sqrt(nx * nx + ny * ny);
                        float a = d >= 1f ? 0f : d < 0.6f ? Mathf.Lerp(0.38f, 0.18f, d / 0.6f) : Mathf.Lerp(0.18f, 0f, (d - 0.6f) / 0.4f);   // same soft falloff as the web game
                        t.SetPixel(x, y, new Color(14f / 255f, 26f / 255f, 18f / 255f, a));
                    }
                t.Apply();
                File.WriteAllBytes(full, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Build(bool interactive)
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

                string missing = MapBakeExtractor.EnsureExtracted();
                if (missing != null)
                {
                    Debug.LogError("[TiltedKnight] Map images missing: " + missing);
                    if (interactive) EditorUtility.DisplayDialog("Tilted Knight map", missing, "OK");
                    return;
                }
                EditorUtility.DisplayProgressBar("Tilted Knight map", "Importing the baked map art (first time takes a minute)...", 0.05f);
                Directory.CreateDirectory(Path.Combine(ProjectRoot, Root + "/Materials"));
                Directory.CreateDirectory(Path.Combine(ProjectRoot, "Assets/Scenes"));
                AssetDatabase.Refresh();
                AssetDatabase.ImportAsset(Root, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

                var data = JsonUtility.FromJson<MapData>(File.ReadAllText(Path.Combine(ProjectRoot, Root + "/WorldProps.json")));
                var plateBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestClearingBake.json");
                var refBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestRefBake.json");
                if (plateBake != null && refBake != null)
                {
                    TiltedKnight.World.ForestGround.Init(
                        JsonUtility.FromJson<TiltedKnight.World.PlateBake>(plateBake.text),
                        JsonUtility.FromJson<TiltedKnight.World.RefBake>(refBake.text));
                }
                else Debug.LogWarning("[TiltedKnight] Ground dip data missing; the map will use flat ground.");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                float pitch = data.cam.floor;

                // ---- ground ----
                EditorUtility.DisplayProgressBar("Tilted Knight map", "Ground...", 0.3f);
                var quad = UnitQuad();
                var groundRoot = new GameObject("Ground").transform;
                Transform hiRoot = null;
                int groundCount = 0, groundMissing = 0;
                foreach (var tier in data.tiers)
                {
                    var tr = new GameObject("Ground_" + tier.name).transform;
                    tr.SetParent(groundRoot, false);
                    if (tier.name == "hi") hiRoot = tr;
                    foreach (var f in tier.files)
                    {
                        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Ground/" + f.file);
                        if (tex == null) { groundMissing++; continue; }
                        var mat = GetMat(Root + "/Materials/" + Path.GetFileNameWithoutExtension(f.file) + ".mat", tex, "Unlit/Texture");
                        var go = new GameObject(Path.GetFileNameWithoutExtension(f.file));
                        go.transform.SetParent(tr, false);
                        bool detailedDip = TiltedKnight.World.ForestGround.IsReady && IntersectsDipWindow(f.x0, f.z0, f.size);
                        float baseDip = TiltedKnight.World.ForestGround.IsReady
                            ? (float)TiltedKnight.World.ForestGround.DipAt(f.x0 + f.size * 0.5f, f.z0 + f.size * 0.5f) : 0f;
                        go.transform.position = new Vector3(f.x0, tier.y - (detailedDip ? 0f : baseDip), f.z0);
                        go.transform.localScale = new Vector3(f.size, 1f, f.size);
                        go.AddComponent<MeshFilter>().sharedMesh = detailedDip
                            ? GroundDipMesh(tier.name + "_" + Path.GetFileNameWithoutExtension(f.file), f.x0, f.z0, f.size)
                            : quad;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = mat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        groundCount++;
                    }
                }

                // ---- props ----
                EditorUtility.DisplayProgressBar("Tilted Knight map", "Props...", 0.6f);
                var types = new Dictionary<string, PropType>();
                foreach (var t in data.types) types[t.id] = t;
                var sprites = new Dictionary<string, Sprite>();
                var propsRoot = new GameObject("Props").transform;
                var shadowRoot = new GameObject("ContactShadows").transform;
                var shadowMat = GetMat(Root + "/Materials/ShadowBlob.mat", ShadowTexture(), "Unlit/Transparent");
                int placed = 0, skipped = 0, shadows = 0;
                foreach (var p in data.props)
                {
                    PropType ty;
                    Sprite sp;
                    if (!types.TryGetValue(p.t, out ty)) { skipped++; continue; }
                    if (!sprites.TryGetValue(p.t, out sp))
                    {
                        sp = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Props/" + p.t + ".png");
                        sprites[p.t] = sp;
                    }
                    if (sp == null) { skipped++; continue; }

                    var go = new GameObject(p.t);
                    go.transform.SetParent(propsRoot, false);
                    go.transform.position = new Vector3(p.x, TiltedKnight.World.GroundElevation.YAt(p.x, p.z, true), p.z);
                    go.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
                    float s = p.wt * 100f / ty.w;                         // sprites are 100 px per unit
                    go.transform.localScale = new Vector3(s, s, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sp;
                    sr.sortingOrder = Mathf.RoundToInt(-p.z * 50f);       // nearer to the camera (smaller z) draws on top, like the game's depth sort
                    if (p.tint != null && p.tint.Length == 3) sr.color = new Color(p.tint[0], p.tint[1], p.tint[2], 1f);
                    placed++;

                    if (p.sh > 0)
                    {
                        float w = p.sh == 1 ? 0.80f * p.wt : 0.96f * p.wt;
                        float d = w * (p.sh == 1 ? 0.32f : 0.23f);
                        var sg = new GameObject("shadow");
                        sg.transform.SetParent(shadowRoot, false);
                        sg.transform.position = new Vector3(p.x - w * 0.5f, TiltedKnight.World.GroundElevation.YAt(p.x, p.z, true) + 0.02f, p.z - d * 0.5f);
                        sg.transform.localScale = new Vector3(w, 1f, d);
                        sg.AddComponent<MeshFilter>().sharedMesh = quad;
                        var smr = sg.AddComponent<MeshRenderer>();
                        smr.sharedMaterial = shadowMat;
                        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        smr.receiveShadows = false;
                        smr.sortingOrder = -32000;
                        shadows++;
                    }
                }

                // Load baked props plus the complete browser cutout pack, including sprites absent from the fixed-seed map bake.
                TiltedKnight.MapPreview.PropType[] propTypeCatalog;
                Sprite[] propCatalog;
                BuildPropCatalogue(data,out propTypeCatalog,out propCatalog);
                var propTintMaterial=GetPropTintMaterial();

                // ---- camera ----
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
                cam.fieldOfView = data.cam.fov;
                cam.farClipPlane = 2500f;
                cam.transparencySortMode = TransparencySortMode.Default;
                camGo.AddComponent<AudioListener>();
                var rig = camGo.AddComponent<MapCameraRig>();
                rig.pitch = pitch;
                rig.dist = data.cam.dist;
                rig.lookZ = data.cam.lookZ;
                rig.focus = new Vector2(data.spawn.x, data.spawn.z + data.cam.lookZ);
                rig.propsRoot = propsRoot;
                rig.shadowRoot = shadowRoot;
                rig.CaptureInitialProps(); // Awake ran when the camera component was added, before propsRoot was assigned.
                rig.SetFloorPitch(pitch);
                rig.hiRoot = hiRoot;
                rig.jumps = data.jumps;
                rig.spawn = new Vector2(data.spawn.x, data.spawn.z);
                rig.grove = new Vector2(data.show.x, data.show.z);

                // Player: the web game's player (logical point + black ring / white pole marker, P toggles it) driving GameWorld; the camera follows it
                var playerGo = new GameObject("Player");
                var player = playerGo.AddComponent<TiltedKnight.Gameplay.PlayerController>();
                rig.follow = player;
                playerGo.AddComponent<TiltedKnight.Gameplay.GameController>();   // tools, wall rendering, HUD and menu
                rig.Apply();

                var worldScatter = camGo.AddComponent<WorldPropScatter>();
                worldScatter.Initialize(rig, player, propsRoot, propTypeCatalog, propCatalog, shadowRoot, shadowMat, quad);
                worldScatter.tintMaterial=propTintMaterial;

                // Stage 1 + 2: the C# biome / forest ground code, wired in as the L-key live ground layer and the biome HUD
                var live = camGo.AddComponent<MapLiveGround>();
                live.plateBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestClearingBake.json");
                live.refBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestRefBake.json");
                if (live.plateBake == null || live.refBake == null) Debug.LogWarning("[TiltedKnight] Assets/Data/ForestClearingBake.json or ForestRefBake.json not found: the L-key live ground layer will not work.");

                // V13 dBlades: use the original extracted browser sprites, not generated substitutes.
                var blades = camGo.AddComponent<GrassBladeRenderer>();
                blades.plateBake = live.plateBake;
                blades.refBake = live.refBake;
                blades.bladeMeta = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Art/Extracted/Blades/blades_meta.json");
                var lightMarks = new List<Sprite>();
                var darkMarks = new List<Sprite>();
                var clumps = new List<Sprite>();
                var bladeGuids = AssetDatabase.FindAssets("blade_", new[] { "Assets/Art/Extracted/Blades" });
                // Reimport once through ArtImportSettings so each source sprite gets its browser-authored ground anchor.
                foreach (var guid in bladeGuids)
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
                foreach (var guid in bladeGuids)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                    if (sprite == null) continue;
                    string file = Path.GetFileNameWithoutExtension(assetPath);
                    if (file.Contains("_mark_l")) lightMarks.Add(sprite);
                    else if (file.Contains("_mark_d")) darkMarks.Add(sprite);
                    else if (file.Contains("_clump_c")) clumps.Add(sprite);
                }
                lightMarks.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                darkMarks.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                clumps.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                blades.lightMarks = lightMarks.ToArray();
                blades.darkMarks = darkMarks.ToArray();
                blades.clumps = clumps.ToArray();
                if (blades.lightMarks.Length == 0 || blades.darkMarks.Length == 0 || blades.clumps.Length == 0)
                    Debug.LogWarning("[TiltedKnight] V13 grass blade sprite bank incomplete; check Assets/Art/Extracted/Blades import settings.");

                Directory.CreateDirectory(Path.Combine(ProjectRoot, "Assets/Scenes"));
                EditorSceneManager.SaveScene(scene, ScenePath);
                var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
                bool has = false;
                foreach (var e in list) if (e.path == ScenePath) has = true;
                if (!has) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
                AssetDatabase.SaveAssets();

                string msg = "Map scene built: " + ScenePath + "\nGround tiles: " + groundCount + (groundMissing > 0 ? "  (MISSING " + groundMissing + ")" : "")
                    + "\nProps placed: " + placed + " of " + data.props.Length + (skipped > 0 ? "  (SKIPPED " + skipped + ")" : "")
                    + "\nContact shadows: " + shadows + "\n\nPress Play. WASD / drag to move, wheel to zoom, T top-down, 1-5 biomes.";
                Debug.Log("[TiltedKnight] " + msg);
                EditorUtility.ClearProgressBar();
                if (interactive || skipped > 0 || groundMissing > 0) EditorUtility.DisplayDialog("Tilted Knight map", msg, "OK");
            }
            catch (System.Exception ex)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogError("[TiltedKnight] Map build failed: " + ex + "\nFix the cause, then run  Tilted Knight > Build MAP scene (rebuild).");
            }
        }
    }
}
