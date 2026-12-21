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
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                EnsureGroundReferenceResources();
                MapBushAssetImporter.EnsureImported();

                // Existing local scenes are generated and intentionally not committed.
                // Migrate the current generated scene once so it stops adding a second
                // copy of the already-baked browser grass layer and removes the old
                // whole-sprite tint approximation from baked props.
                if (File.Exists(Path.Combine(ProjectRoot, ScenePath)))
                {
                    string migrationKey = "TK_MapVisualFix_v8_" + Application.dataPath;
                    if (!EditorPrefs.GetBool(migrationKey, false) && MigrateExistingGeneratedScene())
                        EditorPrefs.SetBool(migrationKey, true);
                    return;
                }

                string key = "TK_MapAutoBuild_v1_" + Application.dataPath;
                if (EditorPrefs.GetBool(key, false)) return;
                EditorPrefs.SetBool(key, true);
                Build(false);
            };
        }

        static bool MigrateExistingGeneratedScene()
        {
            var scene = EditorSceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (openedHere)
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

                // Do not save over unrelated unsaved work in a scene the user is editing.
                if (!openedHere && scene.isDirty)
                {
                    Debug.LogWarning("[TiltedKnight] Visual migration skipped because TK_Map has unsaved edits. Save/reload the scene to apply it.");
                    return false;
                }

                bool changed = false;

                // Existing generated scenes keep their material assets. Upgrade the
                // contact-shadow material too, otherwise old scenes would still draw
                // shadows through Unity's unrelated default camera projection.
                var projectedShadowMaterial = GetMat(
                    Root + "/Materials/ShadowBlob.mat", ShadowTexture(),
                    "TiltedKnight/ProjectTransparentTexture");
                foreach (var root in scene.GetRootGameObjects())
                {
                    var duplicateBlades = root.GetComponentInChildren<GrassBladeRenderer>(true);
                    if (duplicateBlades != null)
                    {
                        UnityEngine.Object.DestroyImmediate(duplicateBlades, true);
                        changed = true;
                    }

                    Transform props = root.name == "Props" ? root.transform : root.transform.Find("Props");
                    if (props != null)
                    {
                        foreach (var sprite in props.GetComponentsInChildren<SpriteRenderer>(true))
                        {
                            if (sprite == null) continue;
                            if (sprite.color != Color.white)
                            {
                                sprite.color = Color.white;
                                changed = true;
                            }
                            // Baked props are screen-facing billboards, not terrain
                            // meshes. Undo the previous migration's wrong material.
                            if (sprite.sharedMaterial != null
                                && sprite.sharedMaterial.shader != null
                                && sprite.sharedMaterial.shader.name == "TiltedKnight/WorldPropTint")
                            {
                                sprite.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                                changed = true;
                            }
                        }
                    }
                    Transform shadows = root.name == "ContactShadows"
                        ? root.transform : root.transform.Find("ContactShadows");
                    if (shadows != null && projectedShadowMaterial != null)
                    {
                        foreach (var shadowRenderer in shadows.GetComponentsInChildren<Renderer>(true))
                        {
                            if (shadowRenderer == null || shadowRenderer.sharedMaterial == projectedShadowMaterial) continue;
                            shadowRenderer.sharedMaterial = projectedShadowMaterial;
                            changed = true;
                        }
                    }
                }

                // Older generated scenes attached GameController to a placeholder
                // Player object. Migrate that controller to the camera and remove the
                // placeholder so the map/editor no longer depends on a player component.
                MapCameraRig sceneRig = null;
                TiltedKnight.Gameplay.PlayerController scenePlayer = null;
                WorldPropScatter sceneScatter = null;
                MapLiveGround sceneLiveGround = null;
                TiltedKnight.Gameplay.GameController sceneController = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (sceneRig == null) sceneRig = root.GetComponentInChildren<MapCameraRig>(true);
                    if (scenePlayer == null) scenePlayer = root.GetComponentInChildren<TiltedKnight.Gameplay.PlayerController>(true);
                    if (sceneScatter == null) sceneScatter = root.GetComponentInChildren<WorldPropScatter>(true);
                    if (sceneLiveGround == null) sceneLiveGround = root.GetComponentInChildren<MapLiveGround>(true);
                    if (sceneController == null) sceneController = root.GetComponentInChildren<TiltedKnight.Gameplay.GameController>(true);
                }

                if (sceneRig != null)
                {
                    // Existing generated scenes can retain missing bake references after
                    // assets were moved/reimported. Restore the exact data sources used by
                    // the current map preview before any Paint coroutine starts.
                    if (sceneLiveGround == null)
                    {
                        sceneLiveGround = sceneRig.gameObject.AddComponent<MapLiveGround>();
                        changed = true;
                    }
                    var plateBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestClearingBake.json");
                    var refBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestRefBake.json");
                    if (plateBake != null && sceneLiveGround.plateBake != plateBake)
                    { sceneLiveGround.plateBake = plateBake; changed = true; }
                    if (refBake != null && sceneLiveGround.refBake != refBake)
                    { sceneLiveGround.refBake = refBake; changed = true; }
                }

                if (sceneRig != null)
                {
                    var sceneBushRenderer = sceneRig.GetComponent<MapBushRenderer>();
                    if (sceneBushRenderer == null)
                    {
                        sceneBushRenderer = sceneRig.gameObject.AddComponent<MapBushRenderer>();
                        changed = true;
                    }
                    if (sceneBushRenderer.rig != sceneRig) { sceneBushRenderer.rig = sceneRig; changed = true; }
                    Sprite[] bushA = LoadBushSprites(false);
                    Sprite[] bushB = LoadBushSprites(true);
                    if (!SameSprites(sceneBushRenderer.groupASprites, bushA))
                    { sceneBushRenderer.groupASprites = bushA; changed = true; }
                    if (!SameSprites(sceneBushRenderer.groupBSprites, bushB))
                    { sceneBushRenderer.groupBSprites = bushB; changed = true; }
                }

                bool hasPlayablePlayer = scenePlayer != null && scenePlayer.gameplayEnabled
                    && scenePlayer.isActiveAndEnabled && scenePlayer.gameObject.activeInHierarchy;
                if (sceneRig != null && !hasPlayablePlayer)
                {
                    if (sceneRig.follow != null) { sceneRig.follow = null; changed = true; }
                    if (sceneRig.enablePlayerFollow) { sceneRig.enablePlayerFollow = false; changed = true; }
                    if (sceneScatter != null && sceneScatter.player != null)
                    { sceneScatter.player = null; changed = true; }

                    Texture2D mobSheet = sceneController != null ? sceneController.mobSheet : null;
                    if (sceneController != null && sceneController.gameObject != sceneRig.gameObject)
                    {
                        UnityEngine.Object.DestroyImmediate(sceneController, true);
                        sceneController = null;
                        changed = true;
                    }
                    if (scenePlayer != null)
                    {
                        UnityEngine.Object.DestroyImmediate(scenePlayer.gameObject, true);
                        changed = true;
                    }
                    if (sceneRig.GetComponent<TiltedKnight.Gameplay.GameController>() == null)
                    {
                        var controller = sceneRig.gameObject.AddComponent<TiltedKnight.Gameplay.GameController>();
                        controller.mobSheet = mobSheet;
                        changed = true;
                    }
                }

                AssetDatabase.SaveAssets();
                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                    {
                        Debug.LogError("[TiltedKnight] Could not save the generated TK_Map visual migration.");
                        return false;
                    }
                    Debug.Log("[TiltedKnight] Updated generated TK_Map: refreshed forest bake references, removed the placeholder player, and restored browser prop materials.");
                }
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError("[TiltedKnight] Could not migrate generated TK_Map: " + e);
                return false;
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }


        static readonly string[] BushGroupAIds =
        {
            "r1c3", "r3c1", "r3c3", "r1c4", "r2c4", "r3c4", "r4c4", "r4c2"
        };
        static readonly string[] BushGroupBIds =
        {
            "r1c1", "r1c2", "r2c1", "r2c2", "r2c3", "r3c2", "r4c1", "r4c3"
        };

        static Sprite[] LoadBushSprites(bool groupB)
        {
            string group = groupB ? "b" : "a";
            string[] ids = groupB ? BushGroupBIds : BushGroupAIds;
            var sprites = new Sprite[ids.Length];
            for (int i = 0; i < ids.Length; i++)
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(
                    Root + "/GroundV9/shrub_" + group + "_" + ids[i] + ".png");
            return sprites;
        }

        static bool SameSprites(Sprite[] a, Sprite[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        const int GroundReferencePixelsPerTile = 2;
        const int GroundReferenceSize = 640 * GroundReferencePixelsPerTile;
        const string GroundReferencePath = "Assets/Resources/TiltedKnight/WorldGroundReference_v2.png";
        const string GroundOverlayMaterialPath = "Assets/Resources/TiltedKnight/FullMapGroundOverlay.mat";

        /// <summary>
        /// Makes the default browser ground-colour field available as a runtime resource.
        /// The scene's baked PNGs already contain the original colour/detail. At runtime,
        /// a ratio texture can therefore apply palette/seed/snow changes without replacing
        /// those baked details.
        /// </summary>
        static void EnsureGroundReferenceResources()
        {
            string root = Path.Combine(ProjectRoot, "Assets/Resources/TiltedKnight");
            Directory.CreateDirectory(root);
            string referenceFullPath = Path.Combine(ProjectRoot, GroundReferencePath);

            if (!File.Exists(referenceFullPath))
            {
                string error = MapBakeExtractor.EnsureExtracted();
                if (error != null)
                {
                    Debug.LogWarning("[TiltedKnight] Full-map ground reference not baked: " + error);
                    return;
                }
                var plate = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestClearingBake.json");
                var reference = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestRefBake.json");
                if (plate == null || reference == null)
                {
                    Debug.LogWarning("[TiltedKnight] Full-map ground reference not baked: the forest bake TextAssets are missing.");
                    return;
                }
                if (!TiltedKnight.World.ForestGround.IsReady)
                {
                    TiltedKnight.World.ForestGround.Init(
                        JsonUtility.FromJson<TiltedKnight.World.PlateBake>(plate.text),
                        JsonUtility.FromJson<TiltedKnight.World.RefBake>(reference.text));
                }

                int oldSeed = TiltedKnight.World.BiomeWorld.Seed;
                double oldSnow = TiltedKnight.World.BiomeWorld.SnowUp;
                int oldLook = TiltedKnight.World.ForestGround.LookPreset;
                string oldBase = TiltedKnight.World.ForestGround.BaseColorHex;
                string oldClearing = TiltedKnight.World.ForestGround.ClearingColorHex;
                string oldDirt = TiltedKnight.World.ForestGround.DirtColorHex;
                double oldGreen = TiltedKnight.World.ForestGround.GreenAmount;
                bool oldDipOn = TiltedKnight.World.ForestGround.DipOn;
                double oldDipAmount = TiltedKnight.World.ForestGround.DipAmt;

                try
                {
                    TiltedKnight.World.ForestGround.ApplyPaintSettings(
                        0, "#3d7a5c", "#67a866", "#8a7350", .5, 11);
                    TiltedKnight.World.BiomeWorld.SnowUp = .26;
                    TiltedKnight.World.BiomeWorld.SnowReset();
                    TiltedKnight.World.ForestGround.DipOn = true;
                    TiltedKnight.World.ForestGround.DipAmt = .25;

                    var pixels = new Color32[GroundReferenceSize * GroundReferenceSize];
                    float slice = Time.realtimeSinceStartup;
                    for (int z = 0; z < GroundReferenceSize; z++)
                    {
                        double wz = TiltedKnight.World.BiomeWorld.Z0
                            + (z + .5) / (double)GroundReferencePixelsPerTile;
                        for (int x = 0; x < GroundReferenceSize; x++)
                        {
                            double wx = TiltedKnight.World.BiomeWorld.X0
                                + (x + .5) / (double)GroundReferencePixelsPerTile;
                            TiltedKnight.World.GroundRgb c = TiltedKnight.World.WorldGround.SampleColor(wx, wz);
                            pixels[z * GroundReferenceSize + x] = new Color32(
                                (byte)Mathf.Clamp(Mathf.RoundToInt((float)c.r), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt((float)c.g), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt((float)c.b), 0, 255), 255);
                        }
                        if ((z & 15) == 0)
                        {
                            EditorUtility.DisplayProgressBar("Tilted Knight ground",
                                "Baking the default 640x640 browser ground colour field...",
                                z / (float)GroundReferenceSize);
                        }
                    }

                    var texture = new Texture2D(GroundReferenceSize, GroundReferenceSize,
                        TextureFormat.RGBA32, false, false);
                    texture.name = "WorldGroundReference";
                    texture.SetPixels32(pixels);
                    texture.Apply(false, false);
                    File.WriteAllBytes(referenceFullPath, texture.EncodeToPNG());
                    Object.DestroyImmediate(texture);
                    AssetDatabase.ImportAsset(GroundReferencePath, ImportAssetOptions.ForceUpdate);

                    var importer = AssetImporter.GetAtPath(GroundReferencePath) as TextureImporter;
                    if (importer != null)
                    {
                        importer.textureType = TextureImporterType.Default;
                        importer.npotScale = TextureImporterNPOTScale.None;
                        importer.sRGBTexture = false;
                        importer.isReadable = true;
                        importer.mipmapEnabled = false;
                        importer.filterMode = FilterMode.Bilinear;
                        importer.wrapMode = TextureWrapMode.Clamp;
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        importer.SaveAndReimport();
                    }
                }
                finally
                {
                    TiltedKnight.World.ForestGround.ApplyPaintSettings(
                        oldLook, oldBase, oldClearing, oldDirt, oldGreen, oldSeed);
                    TiltedKnight.World.BiomeWorld.SnowUp = oldSnow;
                    TiltedKnight.World.BiomeWorld.SnowReset();
                    TiltedKnight.World.ForestGround.DipOn = oldDipOn;
                    TiltedKnight.World.ForestGround.DipAmt = oldDipAmount;
                    EditorUtility.ClearProgressBar();
                }
            }
            else
            {
                var importer = AssetImporter.GetAtPath(GroundReferencePath) as TextureImporter;
                if (importer != null && (!importer.isReadable || importer.sRGBTexture
                    || importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp))
                {
                    importer.sRGBTexture = false;
                    importer.isReadable = true;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
            }

            if (AssetDatabase.LoadAssetAtPath<Material>(GroundOverlayMaterialPath) == null)
            {
                var shader = Shader.Find("TiltedKnight/FullMapGroundOverlay");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = "Full-map ground colour overlay" };
                    AssetDatabase.CreateAsset(mat, GroundOverlayMaterialPath);
                }
                else Debug.LogWarning("[TiltedKnight] FullMapGroundOverlay shader has not imported yet.");
            }
        }

        [MenuItem("Tilted Knight/Bake full-map ground reference")]
        static void MenuBakeGroundReference()
        {
            EnsureGroundReferenceResources();
            EditorUtility.DisplayDialog("Tilted Knight ground",
                File.Exists(Path.Combine(ProjectRoot, GroundReferencePath))
                    ? "The default ground reference texture is ready."
                    : "The ground reference could not be baked. Check the Console for the missing bake assets.",
                "OK");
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
            if(AssetDatabase.LoadAssetAtPath<Texture2D>(path)==null)return null;
            var ti=AssetImporter.GetAtPath(path) as TextureImporter;
            if(ti!=null)
            {
                var settings=new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                bool changed=ti.textureType!=TextureImporterType.Sprite
                    || ti.spriteImportMode!=SpriteImportMode.Single
                    || Mathf.Abs(ti.spritePixelsPerUnit-100f)>.001f
                    || !ti.isReadable
                    || settings.spriteAlignment!=(int)SpriteAlignment.Custom
                    || settings.spriteMeshType!=SpriteMeshType.FullRect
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
                    ti.isReadable=true;
                    settings.spriteAlignment=(int)SpriteAlignment.Custom;
                    settings.spriteMeshType=SpriteMeshType.FullRect;
                    ti.SetTextureSettings(settings);
                    ti.spritePivot=new Vector2(.5f,1f-ay);
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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
            var shader = Shader.Find(shaderName);
            if (mat == null)
            {
                if (shader == null) shader = Shader.Find("Sprites/Default");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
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
                EnsureGroundReferenceResources();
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
                        var mat = GetMat(Root + "/Materials/" + Path.GetFileNameWithoutExtension(f.file) + ".mat", tex, "TiltedKnight/ProjectTexture");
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
                var shadowMat = GetMat(Root + "/Materials/ShadowBlob.mat", ShadowTexture(), "TiltedKnight/ProjectTransparentTexture");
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
                    // Keep the source sprite's authored colours. WebPreview shades props per pixel
                    // from the ground beneath them; applying p.tint as one SpriteRenderer colour
                    // washes the entire image and is not equivalent to shadedSprite().
                    placed++;

                    if (p.sh > 0)
                    {
                        float w = p.sh == 1 ? 0.80f * p.wt : 0.96f * p.wt;
                        // Browser drawProp(): mushroom ry/rx=.22; berry ry/rx=.16.
                        float d = w * (p.sh == 1 ? 0.22f : 0.16f);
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
                cam.useOcclusionCulling = false;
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

                // No playable player exists in this port stage. Keep the camera and
                // map editor independent; player-follow can be enabled when gameplay is added.
                rig.follow = null;
                camGo.AddComponent<TiltedKnight.Gameplay.GameController>();   // tools, wall rendering, HUD and menu
                rig.Apply();

                var worldScatter = camGo.AddComponent<WorldPropScatter>();
                worldScatter.tintMaterial=propTintMaterial;
                worldScatter.Initialize(rig, null, propsRoot, propTypeCatalog, propCatalog, shadowRoot, shadowMat, quad);

                var bushRenderer = camGo.AddComponent<MapBushRenderer>();
                bushRenderer.rig = rig;
                bushRenderer.groupASprites = LoadBushSprites(false);
                bushRenderer.groupBSprites = LoadBushSprites(true);

                // Stage 1 + 2: the C# biome / forest ground code, wired in as the L-key live ground layer and the biome HUD
                var live = camGo.AddComponent<MapLiveGround>();
                live.plateBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestClearingBake.json");
                live.refBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestRefBake.json");
                if (live.plateBake == null || live.refBake == null) Debug.LogWarning("[TiltedKnight] Assets/Data/ForestClearingBake.json or ForestRefBake.json not found: the L-key live ground layer will not work.");

                // Browser projection can bring geometry into the viewport even when
                // its original 3D bounds lie outside Unity's camera frustum. Keep the
                // generated world renderers alive until the shader projects them.
                foreach (var rootObject in scene.GetRootGameObjects())
                    foreach (var renderer in rootObject.GetComponentsInChildren<Renderer>(true))
                        MapCameraRig.ApplyBrowserProjectionBounds(renderer);

                // Do not add a second dBlades population here. The baked Ground PNGs already contain
                // WebPreview's seeded dBlades layer, composited by paintDecor() into each ground chunk.
                // A runtime SpriteRenderer scatter on top duplicates that layer, leaks past the map edge,
                // and creates thousands of extra GameObjects. Keep the baked browser result as the one source.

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
