using System;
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

        // WebPreview's SHOWLIST entries are appended by showProps() without fixed=true.
        // Match their authored anchors in WorldProps.json so the Unity scene preserves
        // their draggable showcase behavior while the biome-wide worldProps stay locked.
        struct BrowserShowcaseProp
        {
            public readonly string id;
            public readonly float dx, dz;
            public BrowserShowcaseProp(string id, float dx, float dz)
            { this.id = id; this.dx = dx; this.dz = dz; }
        }

        static readonly BrowserShowcaseProp[] BrowserShowcaseProps =
        {
            new BrowserShowcaseProp("creature_pitcher_plant",0,0),
            new BrowserShowcaseProp("creature_berry_brute",.2f,-3f),
            new BrowserShowcaseProp("stump",-4.6f,-1.4f),
            new BrowserShowcaseProp("stump",4.8f,-2f),
            new BrowserShowcaseProp("log",-3.8f,3.5f),
            new BrowserShowcaseProp("hollow",4.1f,3.4f),
            new BrowserShowcaseProp("special_bush_a_r1c3",-5.4f,.9f),
            new BrowserShowcaseProp("special_bush_a_r4c4",5.6f,.4f),
            new BrowserShowcaseProp("special_bush_a_r3c1",-3.4f,-4f),
            new BrowserShowcaseProp("special_bush_a_r1c4",3.6f,-4f),
            new BrowserShowcaseProp("special_bush_a_r2c4",-1.6f,4.6f),
            new BrowserShowcaseProp("special_bush_a_r3c3",1.8f,4.8f),
            new BrowserShowcaseProp("special_bush_a_r4c2",-5.6f,-3f),
            new BrowserShowcaseProp("special_bush_a_r3c4",5.7f,-3.6f),
            new BrowserShowcaseProp("special_bush_a_r1c4",-1.9f,2.9f),
            new BrowserShowcaseProp("special_bush_a_r3c1",2.1f,2.7f),
            new BrowserShowcaseProp("special_bush_a_r2c4",-1.6f,-1.5f),
            new BrowserShowcaseProp("special_bush_a_r3c3",1.7f,-1.4f),
            new BrowserShowcaseProp("item_coin",-.9f,-4.1f),
            new BrowserShowcaseProp("item_coin",0,-4.4f),
            new BrowserShowcaseProp("item_coin",.9f,-4.1f),
            new BrowserShowcaseProp("item_potion_health",-4.6f,-2.6f),
            new BrowserShowcaseProp("item_flame_gem",4.6f,-.9f),
            new BrowserShowcaseProp("item_vine_crate",-6f,3f),
            new BrowserShowcaseProp("mushroom_group_left",-8.75f,-8.99f),
            new BrowserShowcaseProp("mushroom_group_right",12.57f,1.68f),
            new BrowserShowcaseProp("berry_bush_small_mirror",8.45f,-8.37f),
            new BrowserShowcaseProp("stepstone_1",-2.55f,-.15f),
            new BrowserShowcaseProp("stepstone_3",-3.15f,-.75f),
            new BrowserShowcaseProp("stepstone_5",-1.95f,.25f),
            new BrowserShowcaseProp("stepstone_5m",-2.05f,-.55f),
            new BrowserShowcaseProp("stepstone_2",2.55f,-1.85f),
            new BrowserShowcaseProp("stepstone_1",1.85f,-1.25f),
            new BrowserShowcaseProp("stepstone_3m",2.45f,-1.05f),
            new BrowserShowcaseProp("stepstone_5",3.15f,-1.05f),
            new BrowserShowcaseProp("stepstone_5m",3.25f,-1.55f),
            new BrowserShowcaseProp("stepstone_4",3.9f,-2.4f),
            new BrowserShowcaseProp("berry_bush_double_mirror",13.04f,5.14f),
            new BrowserShowcaseProp("berry_bush_small",-11.64f,.37f)
        };

        static bool IsBrowserShowcaseProp(XZ show, PropInst prop)
        {
            if (show == null || prop == null) return false;
            for (int i = 0; i < BrowserShowcaseProps.Length; i++)
            {
                BrowserShowcaseProp candidate = BrowserShowcaseProps[i];
                if (candidate.id == prop.t
                    && Mathf.Abs(prop.x - (show.x + candidate.dx)) <= .001f
                    && Mathf.Abs(prop.z - (show.z + candidate.dz)) <= .001f)
                    return true;
            }
            return false;
        }

        static MapSceneBuilder()
        {
            if (Application.isBatchMode) return;
            if (!File.Exists(Path.Combine(ProjectRoot, Root + "/WorldProps.json"))) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                EnsureGroundReferenceResources();

                // Existing local scenes are generated and intentionally not committed.
                // Apply the current source-of-truth migration to old generated scenes,
                // including the playerless editor setup and current forest bake references.
                if (File.Exists(Path.Combine(ProjectRoot, ScenePath)))
                {
                    string migrationKey = "TK_MapVisualFix_v15_" + Application.dataPath;
                    if (!EditorPrefs.GetBool(migrationKey, false) && MigrateExistingGeneratedScene())
                        EditorPrefs.SetBool(migrationKey, true);
                    return;
                }

                string key = "TK_MapAutoBuild_v1_" + Application.dataPath;
                if (EditorPrefs.GetBool(key, false)) return;
                Build(false);
                // A missing/unpulled LFS archive is a recoverable first-import
                // failure. Do not mark auto-build complete unless TK_Map was saved;
                // the next Unity launch must retry after the user runs git lfs pull.
                if (File.Exists(Path.Combine(ProjectRoot, ScenePath)))
                    EditorPrefs.SetBool(key, true);
                else
                    EditorPrefs.DeleteKey(key);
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

                // Run the same full source validation used by a fresh map build.
                // A legacy scene must not be marked migrated if its LFS payload,
                // forest bakes, sprite sheets, shader or any canonical prop source
                // is missing; otherwise it would remain half-working permanently.
                string missing = MapBakeExtractor.EnsureExtracted();
                if (missing != null)
                {
                    Debug.LogWarning("[TiltedKnight] Generated-scene migration is waiting for map art: " + missing);
                    return false;
                }
                string sourceMapPath = Path.Combine(ProjectRoot, Root + "/WorldProps.json");
                if (!File.Exists(sourceMapPath))
                {
                    Debug.LogWarning("[TiltedKnight] Generated-scene migration cannot find " + Root + "/WorldProps.json.");
                    return false;
                }
                MapData sourceMapData = JsonUtility.FromJson<MapData>(File.ReadAllText(sourceMapPath));
                ValidateMapInputs(sourceMapData);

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
                            // Old generated scenes may still reference the duplicate
                            // MapBake copy of a browser cutout. Rebind the base cutout
                            // objects to the exact WebPreview-matched Art PNG.
                            CutoutMeta cutout = BrowserCutoutOf(sprite.gameObject.name);
                            if (cutout != null)
                            {
                                Sprite browserSprite = LoadArtCutout(cutout.id, cutout.ay);
                                if (browserSprite != null && sprite.sprite != browserSprite)
                                {
                                    sprite.sprite = browserSprite;
                                    changed = true;
                                }
                            }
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

                // Explicitly serialize these textures into every existing generated scene.
                // Player builds cannot use the AssetDatabase fallback used below in the Editor.
                Texture2D runtimeMobSheet = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/sprite_sheet.png");
                Texture2D runtimeTileAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/tile_atlas.png");
                Shader runtimeProjectColorShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectColor.shader");
                if (sceneController != null)
                {
                    if (sceneController.mobSheet != runtimeMobSheet)
                    { sceneController.mobSheet = runtimeMobSheet; changed = true; }
                    if (sceneController.tileAtlas != runtimeTileAtlas)
                    { sceneController.tileAtlas = runtimeTileAtlas; changed = true; }
                    if (sceneController.projectColorShader != runtimeProjectColorShader)
                    { sceneController.projectColorShader = runtimeProjectColorShader; changed = true; }
                }

                if (sceneRig == null)
                {
                    Debug.LogWarning("[TiltedKnight] Generated TK_Map has no MapCameraRig; migration was not marked complete.");
                    return false;
                }

                if (sceneRig != null)
                {
                    // The WebPreview art pack is the source of truth for prop pixels.
                    // Older TK_Map scenes may still hold Sprite references to the
                    // separately extracted MapBake copy. Rebind every matching prop,
                    // retaining its existing transform, size and ground anchor.
                    Transform scenePropsRoot = sceneRig.propsRoot;
                    if (scenePropsRoot == null)
                    {
                        foreach (var root in scene.GetRootGameObjects())
                        {
                            if (root.name == "Props") { scenePropsRoot = root.transform; break; }
                            Transform child = root.transform.Find("Props");
                            if (child != null) { scenePropsRoot = child; break; }
                        }
                    }
                    var sourceTypes = new Dictionary<string,TiltedKnight.MapPreview.PropType>();
                    if (sourceMapData != null && sourceMapData.types != null)
                        foreach (var type in sourceMapData.types)
                            if (type != null && !string.IsNullOrEmpty(type.id)) sourceTypes[type.id] = type;

                    if (scenePropsRoot != null)
                    {
                        foreach (var spriteRenderer in scenePropsRoot.GetComponentsInChildren<SpriteRenderer>(true))
                        {
                            if (spriteRenderer == null) continue;
                            string assetId = spriteRenderer.gameObject.name;
                            int variant = assetId.LastIndexOf("__",StringComparison.Ordinal);
                            if (variant > 0) assetId = assetId.Substring(0,variant);

                            // Repair this metadata on old generated scenes too. Once
                            // present, preserve the saved flag (a user may have moved
                            // a showcase prop since the source scene was first built).
                            if (spriteRenderer.GetComponent<BrowserPropDragPolicy>() == null)
                            {
                                var dragPolicy = spriteRenderer.gameObject.AddComponent<BrowserPropDragPolicy>();
                                var showcaseProbe = new PropInst
                                {
                                    t = assetId,
                                    x = spriteRenderer.transform.position.x,
                                    z = spriteRenderer.transform.position.z
                                };
                                dragPolicy.fixedWorldProp = !IsBrowserShowcaseProp(
                                    sourceMapData != null ? sourceMapData.show : null, showcaseProbe);
                                changed = true;
                            }

                            TiltedKnight.MapPreview.PropType sourceType;
                            float anchor = sourceTypes.TryGetValue(assetId,out sourceType) && sourceType != null
                                ? sourceType.ay : .82f;
                            string artPropPath = "Assets/Art/props/" + assetId + ".png";
                            CutoutMeta artCutout = BrowserCutoutOf(assetId);
                            bool hasCanonicalArt = AssetDatabase.LoadAssetAtPath<Texture2D>(artPropPath) != null
                                || artCutout != null;
                            if (!hasCanonicalArt) continue;

                            Sprite sourceSprite = LoadPropSprite(assetId,anchor);
                            if (sourceSprite != null && spriteRenderer.sprite != sourceSprite)
                            {
                                spriteRenderer.sprite = sourceSprite;
                                changed = true;
                            }
                        }

                        if (sceneRig.propsRoot != scenePropsRoot)
                        { sceneRig.propsRoot = scenePropsRoot; changed = true; }
                    }

                    // Restore all runtime-scatter dependencies in older generated scenes.
                    // A scene may still render its already-baked props when these fields
                    // are absent, but Scatter again then silently loses biome tints and
                    // contact shadows. Keep the rig and scatter bound to the same roots.
                    Transform sceneShadowRoot = null;
                    foreach (var root in scene.GetRootGameObjects())
                    {
                        if (root.name == "ContactShadows")
                        { sceneShadowRoot = root.transform; break; }
                        Transform child = root.transform.Find("ContactShadows");
                        if (child != null) { sceneShadowRoot = child; break; }
                    }
                    if (sceneShadowRoot == null && scenePropsRoot != null)
                    {
                        var shadowRootObject = new GameObject("ContactShadows");
                        // Additive migration can run while another scene is active.
                        // Ensure a newly created root is saved into TK_Map itself.
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(
                            shadowRootObject, scene);
                        sceneShadowRoot = shadowRootObject.transform;
                        changed = true;
                    }
                    if (sceneShadowRoot != null && sceneRig.shadowRoot != sceneShadowRoot)
                    { sceneRig.shadowRoot = sceneShadowRoot; changed = true; }

                    if (sceneScatter == null && scenePropsRoot != null)
                    {
                        sceneScatter = sceneRig.gameObject.AddComponent<WorldPropScatter>();
                        changed = true;
                    }

                    // Rebuild the runtime scatter catalogue too, so regenerated props
                    // use those same exact source sprites instead of stale serialized ones.
                    if (sceneScatter != null && sourceMapData != null)
                    {
                        TiltedKnight.MapPreview.PropType[] sourcePropTypes;
                        Sprite[] sourcePropSprites;
                        BuildPropCatalogue(sourceMapData,out sourcePropTypes,out sourcePropSprites);
                        if (!SamePropTypes(sceneScatter.propTypes,sourcePropTypes))
                        { sceneScatter.propTypes=sourcePropTypes; changed=true; }
                        if (!SamePropSprites(sceneScatter.propSprites,sourcePropSprites))
                        { sceneScatter.propSprites=sourcePropSprites; changed=true; }
                        if (sceneScatter.rig != sceneRig)
                        { sceneScatter.rig=sceneRig; changed=true; }
                        if (sceneScatter.player != null && !sceneScatter.player.gameplayEnabled)
                        { sceneScatter.player=null; changed=true; }
                        if (sceneScatter.propsRoot != scenePropsRoot)
                        { sceneScatter.propsRoot=scenePropsRoot; changed=true; }
                        if (sceneScatter.shadowRoot != sceneShadowRoot)
                        { sceneScatter.shadowRoot=sceneShadowRoot; changed=true; }

                        var runtimeShadowMaterial = GetMat(
                            Root + "/Materials/ShadowBlob.mat", ShadowTexture(),
                            "TiltedKnight/ProjectTransparentTexture");
                        if (sceneScatter.shadowMaterial != runtimeShadowMaterial)
                        { sceneScatter.shadowMaterial=runtimeShadowMaterial; changed=true; }
                        var runtimeShadowMesh = UnitQuad();
                        if (sceneScatter.shadowMesh != runtimeShadowMesh)
                        { sceneScatter.shadowMesh=runtimeShadowMesh; changed=true; }
                        var runtimeTintMaterial = GetPropTintMaterial();
                        if (sceneScatter.tintMaterial != runtimeTintMaterial)
                        { sceneScatter.tintMaterial=runtimeTintMaterial; changed=true; }
                    }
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

                bool hasPlayablePlayer = scenePlayer != null && scenePlayer.gameplayEnabled
                    && scenePlayer.isActiveAndEnabled && scenePlayer.gameObject.activeInHierarchy;
                if (sceneRig != null && !hasPlayablePlayer)
                {
                    if (sceneRig.follow != null) { sceneRig.follow = null; changed = true; }
                    if (sceneRig.enablePlayerFollow) { sceneRig.enablePlayerFollow = false; changed = true; }
                    if (sceneScatter != null && sceneScatter.player != null)
                    { sceneScatter.player = null; changed = true; }

                    Texture2D mobSheet = runtimeMobSheet;
                    Texture2D tileAtlas = runtimeTileAtlas;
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
                        sceneController = sceneRig.gameObject.AddComponent<TiltedKnight.Gameplay.GameController>();
                        changed = true;
                    }
                    else sceneController = sceneRig.GetComponent<TiltedKnight.Gameplay.GameController>();
                    if (sceneController != null)
                    {
                        if (sceneController.mobSheet != mobSheet)
                        { sceneController.mobSheet = mobSheet; changed = true; }
                        if (sceneController.tileAtlas != tileAtlas)
                        { sceneController.tileAtlas = tileAtlas; changed = true; }
                        if (sceneController.projectColorShader != runtimeProjectColorShader)
                        { sceneController.projectColorShader = runtimeProjectColorShader; changed = true; }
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
                    Debug.Log("[TiltedKnight] Updated generated TK_Map: refreshed forest bakes, rebound props to exact WebPreview art, updated scatter sprites, removed the placeholder player, and repaired materials.");
                }

                // Older generated projects can have a valid TK_Map scene that is
                // absent from Build Settings. The fresh-scene path adds it, so the
                // migration path must repair that omission as well; otherwise an
                // Editor preview works but a standalone build can start with no scene.
                var buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
                bool sceneInBuild = false;
                for (int i = 0; i < buildScenes.Count; i++)
                    if (buildScenes[i].path == ScenePath)
                    {
                        sceneInBuild = true;
                        if (!buildScenes[i].enabled)
                        {
                            buildScenes[i] = new EditorBuildSettingsScene(ScenePath, true);
                            EditorBuildSettings.scenes = buildScenes.ToArray();
                        }
                        break;
                    }
                if (!sceneInBuild)
                {
                    buildScenes.Add(new EditorBuildSettingsScene(ScenePath, true));
                    EditorBuildSettings.scenes = buildScenes.ToArray();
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

        static Sprite LoadArtSprite(string path,float ay)
        {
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

        static Sprite LoadArtCutout(string id,float ay)
        {
            return LoadArtSprite("Assets/Art/world/cutouts/"+id+".png",ay);
        }

        static CutoutMeta BrowserCutoutOf(string id)
        {
            for(int i=0;i<BrowserCutouts.Length;i++)
                if(BrowserCutouts[i].id==id)return BrowserCutouts[i];
            return null;
        }

        static Sprite LoadPropSprite(string id,float ay)
        {
            // The browser cutout pack is the source of truth for these sprites.
            // Prefer its exact PNG over the older extracted map-bake copy.
            CutoutMeta cutout=BrowserCutoutOf(id);
            if(cutout!=null)
            {
                Sprite browserSprite=LoadArtCutout(id,cutout.ay);
                if(browserSprite!=null)return browserSprite;
            }
            // WebPreview's exact original image is also mirrored under Assets/Art.
            // Prefer it to the old extracted map-bake copy, which can be from an
            // earlier crop/anchor revision even when its filename is identical.
            Sprite sourceProp=LoadArtSprite("Assets/Art/props/"+id+".png",ay);
            if(sourceProp!=null)return sourceProp;

            Sprite sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Props/"+id+".png");
            if(sprite!=null)return sprite;
            return LoadArtCutout(id,ay);
        }

        static bool SamePropSprites(Sprite[] a,Sprite[] b)
        {
            if(a==null||b==null||a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
            return true;
        }

        static bool SamePropTypes(TiltedKnight.MapPreview.PropType[] a,
            TiltedKnight.MapPreview.PropType[] b)
        {
            if(a==null||b==null||a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)
            {
                var x=a[i];var y=b[i];
                if(x==null||y==null){if(x!=y)return false;continue;}
                if(x.id!=y.id||x.w!=y.w||x.h!=y.h
                    ||!Mathf.Approximately(x.ay,y.ay)
                    ||!Mathf.Approximately(x.fx,y.fx)
                    ||!Mathf.Approximately(x.fz,y.fz))return false;
            }
            return true;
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
                if(sprite==null)
                    throw new InvalidOperationException("Required browser cutout '" + m.id + "' disappeared after map preflight.");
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

        static Dictionary<string,Sprite> ValidateMapInputs(MapData data)
        {
            if (data == null) throw new InvalidOperationException("WorldProps.json could not be parsed.");
            if (data.map == null || data.cam == null || data.spawn == null || data.show == null
                || data.types == null || data.props == null || data.tiers == null || data.jumps == null)
                throw new InvalidOperationException("WorldProps.json is missing a required map, camera, spawn, show, types, props, tiers or jumps section.");
            if (data.map.X0 != TiltedKnight.Gameplay.GameWorld.X0
                || data.map.Z0 != TiltedKnight.Gameplay.GameWorld.Z0
                || data.map.W != TiltedKnight.Gameplay.GameWorld.MAP_W
                || data.map.H != TiltedKnight.Gameplay.GameWorld.MAP_H
                || data.map.PCH != 8)
                throw new InvalidOperationException("WorldProps.json map dimensions/origin no longer match the Unity world constants.");
            if (float.IsNaN(data.cam.floor) || float.IsInfinity(data.cam.floor)
                || float.IsNaN(data.cam.fov) || float.IsInfinity(data.cam.fov)
                || float.IsNaN(data.cam.dist) || float.IsInfinity(data.cam.dist)
                || float.IsNaN(data.cam.lookZ) || float.IsInfinity(data.cam.lookZ)
                || data.cam.floor < 20f || data.cam.floor > 90f
                || data.cam.fov <= 0f || data.cam.fov >= 180f || data.cam.dist <= 0f)
                throw new InvalidOperationException("WorldProps.json contains invalid default camera values.");
            if (float.IsNaN(data.spawn.x) || float.IsInfinity(data.spawn.x)
                || float.IsNaN(data.spawn.z) || float.IsInfinity(data.spawn.z)
                || float.IsNaN(data.spawn.r) || float.IsInfinity(data.spawn.r) || data.spawn.r < 0f
                || float.IsNaN(data.show.x) || float.IsInfinity(data.show.x)
                || float.IsNaN(data.show.z) || float.IsInfinity(data.show.z)
                || float.IsNaN(data.show.r) || float.IsInfinity(data.show.r) || data.show.r < 0f)
                throw new InvalidOperationException("WorldProps.json contains invalid spawn or grove coordinates.");
            if (!TiltedKnight.Gameplay.GameWorld.InMap(
                Mathf.FloorToInt(data.spawn.x), Mathf.FloorToInt(data.spawn.z)))
                throw new InvalidOperationException("WorldProps.json spawn point is outside the playable map.");
            if (data.tiers.Length != 2 || data.types.Length == 0 || data.props.Length == 0)
                throw new InvalidOperationException("WorldProps.json must contain exactly two ground tiers plus non-empty prop-type and placement lists.");
            if (data.jumps.Length != TiltedKnight.World.BiomeWorld.NB)
                throw new InvalidOperationException("WorldProps.json must contain one jump point for every biome.");
            foreach (var jump in data.jumps)
                if (jump == null || string.IsNullOrEmpty(jump.name)
                    || float.IsNaN(jump.x) || float.IsInfinity(jump.x)
                    || float.IsNaN(jump.z) || float.IsInfinity(jump.z))
                    throw new InvalidOperationException("WorldProps.json contains an invalid biome jump point.");

            // The authored forest masks are required by the map's terrain height, palette,
            // navigation exclusions and prop placement. Never save a plausible-looking but
            // flat/incomplete scene when either source is absent.
            if (AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestClearingBake.json") == null)
                throw new InvalidOperationException("Required Assets/Data/ForestClearingBake.json is missing.");
            if (AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestRefBake.json") == null)
                throw new InvalidOperationException("Required Assets/Data/ForestRefBake.json is missing.");
            if (AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/tile_atlas.png") == null)
                throw new InvalidOperationException("Required Assets/Art/Extracted/Sheets/tile_atlas.png is missing; the old stone floor cannot render.");
            if (AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Extracted/Sheets/sprite_sheet.png") == null)
                throw new InvalidOperationException("Required Assets/Art/Extracted/Sheets/sprite_sheet.png is missing; slime animations cannot render.");
            if (AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectColor.shader") == null)
                throw new InvalidOperationException("Required Assets/Shaders/ProjectColor.shader is missing; dynamic walls, debris and turrets cannot render.");
            if (AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectTexture.shader") == null)
                throw new InvalidOperationException("Required Assets/Shaders/ProjectTexture.shader is missing; baked ground and the stone atlas cannot use the browser camera projection.");
            if (AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ProjectTransparentTexture.shader") == null)
                throw new InvalidOperationException("Required Assets/Shaders/ProjectTransparentTexture.shader is missing; browser-style contact shadows cannot render.");
            if (AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/WorldPropTint.shader") == null)
                throw new InvalidOperationException("Required Assets/Shaders/WorldPropTint.shader is missing; tinted biome props cannot match the browser.");

            var sprites = new Dictionary<string,Sprite>(data.types.Length);
            var types = new Dictionary<string,PropType>(data.types.Length);
            foreach (var type in data.types)
            {
                if (type == null || string.IsNullOrEmpty(type.id))
                    throw new InvalidOperationException("WorldProps.json contains a prop type with no id.");
                if (type.w <= 0 || type.h <= 0 || float.IsNaN(type.ay)
                    || float.IsInfinity(type.ay) || type.ay < 0f || type.ay > 1f
                    || float.IsNaN(type.fx) || float.IsInfinity(type.fx) || type.fx <= 0f || type.fx > 1f
                    || float.IsNaN(type.fz) || float.IsInfinity(type.fz) || type.fz <= 0f || type.fz > 1f)
                    throw new InvalidOperationException("Invalid dimensions, ground anchor or scatter footprint for prop type '" + type.id + "'.");
                if (types.ContainsKey(type.id))
                    throw new InvalidOperationException("WorldProps.json contains duplicate prop type '" + type.id + "'.");

                types.Add(type.id,type);
                Sprite sprite = LoadPropSprite(type.id,type.ay);
                if (sprite == null)
                    throw new InvalidOperationException("Missing source image for prop type '" + type.id
                        + "'. Expected Assets/Art/props, Assets/Art/world/cutouts or Assets/MapBake/Props.");

                if (Mathf.Abs(sprite.rect.width - type.w) > .01f
                    || Mathf.Abs(sprite.rect.height - type.h) > .01f)
                    throw new InvalidOperationException("Prop source dimensions do not match WorldProps.json for '"
                        + type.id + "': expected " + type.w + "x" + type.h + ", imported "
                        + sprite.rect.width + "x" + sprite.rect.height + ".");

                sprites.Add(type.id,sprite);
            }

            // The browser's weighted scatter table can spawn these extra biome cutouts
            // even when a particular seed does not place them in WorldProps.json.
            // Treat the complete cutout set as required source art, not an optional
            // catalogue entry that silently disappears from future Scatter Again runs.
            foreach (var cutout in BrowserCutouts)
            {
                Sprite sprite = LoadArtCutout(cutout.id,cutout.ay);
                if (sprite == null)
                    throw new InvalidOperationException("Missing browser cutout source image 'Assets/Art/world/cutouts/"
                        + cutout.id + ".png'.");
                if (sprite.rect.width <= 0f || sprite.rect.height <= 0f)
                    throw new InvalidOperationException("Browser cutout '" + cutout.id + "' has an empty imported sprite rectangle.");
            }

            int placementIndex = 0;
            foreach (var prop in data.props)
            {
                if (prop == null || string.IsNullOrEmpty(prop.t))
                    throw new InvalidOperationException("WorldProps.json contains an empty prop placement at index " + placementIndex + ".");
                if (float.IsNaN(prop.x) || float.IsInfinity(prop.x)
                    || float.IsNaN(prop.z) || float.IsInfinity(prop.z)
                    || float.IsNaN(prop.wt) || float.IsInfinity(prop.wt) || prop.wt <= 0f
                    || prop.sh < 0 || prop.sh > 2
                    || (prop.tint != null && (prop.tint.Length != 3
                        || float.IsNaN(prop.tint[0]) || float.IsInfinity(prop.tint[0])
                        || float.IsNaN(prop.tint[1]) || float.IsInfinity(prop.tint[1])
                        || float.IsNaN(prop.tint[2]) || float.IsInfinity(prop.tint[2]))))
                    throw new InvalidOperationException("Prop placement " + placementIndex + " contains invalid coordinates, scale, shadow or tint data.");
                if (!types.ContainsKey(prop.t))
                    throw new InvalidOperationException("Prop placement " + placementIndex
                        + " references missing type '" + prop.t + "'.");
                placementIndex++;
            }

            int groundFiles = 0, lowTileCount = 0, highTileCount = 0;
            int highMinX = data.map.W, highMinZ = data.map.H, highMaxX = 0, highMaxZ = 0;
            long highTileArea = 0;
            var tierNames = new HashSet<string>();
            var groundPaths = new HashSet<string>();
            var coveredLowTiles = new bool[checked(data.map.W * data.map.H)];
            var coveredHighTiles = new bool[checked(data.map.W * data.map.H)];
            foreach (var tier in data.tiers)
            {
                if (tier == null || string.IsNullOrEmpty(tier.name) || tier.files == null)
                    throw new InvalidOperationException("WorldProps.json contains an invalid ground tier.");
                if (!tierNames.Add(tier.name) || (tier.name != "low" && tier.name != "hi"))
                    throw new InvalidOperationException("WorldProps.json must contain one unique 'low' tier and one unique 'hi' tier.");
                foreach (var file in tier.files)
                {
                    if (file == null || string.IsNullOrEmpty(file.file) || file.size <= 0f
                        || float.IsNaN(file.x0) || float.IsInfinity(file.x0)
                        || float.IsNaN(file.z0) || float.IsInfinity(file.z0)
                        || float.IsNaN(file.size) || float.IsInfinity(file.size))
                        throw new InvalidOperationException("Ground tier '" + tier.name + "' contains an invalid tile record.");
                    if (Path.GetFileName(file.file) != file.file || !file.file.EndsWith(".png",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Ground tier '" + tier.name + "' contains an unsafe/non-PNG file path.");
                    string path = Root + "/Ground/" + file.file;
                    if (!groundPaths.Add(path))
                        throw new InvalidOperationException("WorldProps.json references the ground image more than once: '" + path + "'.");
                    if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
                        throw new InvalidOperationException("Missing required ground image '" + path + "'.");
                    if (tier.name == "low")
                    {
                        lowTileCount++;
                        int ix = Mathf.RoundToInt(file.x0 - data.map.X0);
                        int iz = Mathf.RoundToInt(file.z0 - data.map.Z0);
                        int side = Mathf.RoundToInt(file.size);
                        if (!Mathf.Approximately(file.x0, data.map.X0 + ix)
                            || !Mathf.Approximately(file.z0, data.map.Z0 + iz)
                            || !Mathf.Approximately(file.size, side)
                            || ix < 0 || iz < 0 || side <= 0 || ix + side > data.map.W || iz + side > data.map.H)
                            throw new InvalidOperationException("Low-detail ground tile '" + path + "' is not aligned to the map tile grid.");
                        for (int z = iz; z < iz + side; z++)
                        for (int x = ix; x < ix + side; x++)
                        {
                            int index = z * data.map.W + x;
                            if (coveredLowTiles[index])
                                throw new InvalidOperationException("Low-detail ground tiles overlap at world tile ("
                                    + (data.map.X0 + x) + "," + (data.map.Z0 + z) + ").");
                            coveredLowTiles[index] = true;
                        }
                    }
                    else if (tier.name == "hi")
                    {
                        highTileCount++;
                        int ix = Mathf.RoundToInt(file.x0 - data.map.X0);
                        int iz = Mathf.RoundToInt(file.z0 - data.map.Z0);
                        int side = Mathf.RoundToInt(file.size);
                        if (!Mathf.Approximately(file.x0, data.map.X0 + ix)
                            || !Mathf.Approximately(file.z0, data.map.Z0 + iz)
                            || !Mathf.Approximately(file.size, side)
                            || ix < 0 || iz < 0 || side <= 0 || ix + side > data.map.W || iz + side > data.map.H)
                            throw new InvalidOperationException("High-detail ground tile '" + path + "' is not aligned to the map tile grid.");
                        highMinX = Mathf.Min(highMinX, ix); highMinZ = Mathf.Min(highMinZ, iz);
                        highMaxX = Mathf.Max(highMaxX, ix + side); highMaxZ = Mathf.Max(highMaxZ, iz + side);
                        highTileArea += (long)side * side;
                        for (int z = iz; z < iz + side; z++)
                        for (int x = ix; x < ix + side; x++)
                        {
                            int index = z * data.map.W + x;
                            if (coveredHighTiles[index])
                                throw new InvalidOperationException("High-detail ground tiles overlap at world tile ("
                                    + (data.map.X0 + x) + "," + (data.map.Z0 + z) + ").");
                            coveredHighTiles[index] = true;
                        }
                    }
                    groundFiles++;
                }
            }
            if (groundFiles == 0 || !tierNames.Contains("low") || !tierNames.Contains("hi"))
                throw new InvalidOperationException("WorldProps.json must contain both non-empty low and high ground tiers.");
            int lowCoverage = 0, highCoverage = 0;
            for (int i = 0; i < coveredLowTiles.Length; i++)
            {
                if (coveredLowTiles[i]) lowCoverage++;
                if (coveredHighTiles[i]) highCoverage++;
            }
            if (lowCoverage != data.map.W * data.map.H)
                throw new InvalidOperationException("Low-detail ground tier covers " + lowCoverage + " of "
                    + (data.map.W * data.map.H) + " map tiles; every world tile must have a base ground image.");
            long highBoundsArea = (long)(highMaxX - highMinX) * (highMaxZ - highMinZ);
            if (lowTileCount != 25 || highTileCount != 9 || highMinX >= highMaxX || highMinZ >= highMaxZ
                || highTileArea != highBoundsArea || highCoverage != highBoundsArea)
                throw new InvalidOperationException("Ground detail tiles must contain 25 base chunks and a complete non-overlapping 3x3 high-detail region.");

            Debug.Log("[TiltedKnight] Map input preflight passed: " + groundFiles + " ground images, "
                + sprites.Count + " prop source images and " + placementIndex + " placements.");
            return sprites;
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
                // Resolve and validate every referenced image before replacing the open scene.
                // A missing tile, missing prop or mismatched sprite canvas must stop the build
                // rather than leave a partially populated map that looks like a rendering crop.
                Dictionary<string,Sprite> sourceSprites = ValidateMapInputs(data);

                var plateBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestClearingBake.json");
                var refBake = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/ForestRefBake.json");
                if (plateBake == null || refBake == null)
                    throw new InvalidOperationException("Required forest ground bake JSON files are missing.");
                TiltedKnight.World.ForestGround.Init(
                    JsonUtility.FromJson<TiltedKnight.World.PlateBake>(plateBake.text),
                    JsonUtility.FromJson<TiltedKnight.World.RefBake>(refBake.text));
                EnsureGroundReferenceResources();
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                float pitch = data.cam.floor;

                // ---- ground ----
                EditorUtility.DisplayProgressBar("Tilted Knight map", "Ground...", 0.3f);
                var quad = UnitQuad();
                var groundRoot = new GameObject("Ground").transform;
                Transform hiRoot = null;
                int groundCount = 0;
                foreach (var tier in data.tiers)
                {
                    var tr = new GameObject("Ground_" + tier.name).transform;
                    tr.SetParent(groundRoot, false);
                    if (tier.name == "hi") hiRoot = tr;
                    foreach (var f in tier.files)
                    {
                        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Ground/" + f.file);
                        if (tex == null)
                            throw new InvalidOperationException("Ground image disappeared after preflight: '" + f.file + "'.");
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
                var propsRoot = new GameObject("Props").transform;
                var shadowRoot = new GameObject("ContactShadows").transform;
                var shadowMat = GetMat(Root + "/Materials/ShadowBlob.mat", ShadowTexture(), "TiltedKnight/ProjectTransparentTexture");
                int placed = 0, shadows = 0;
                foreach (var p in data.props)
                {
                    PropType ty;
                    Sprite sp;
                    if (!types.TryGetValue(p.t, out ty)
                        || !sourceSprites.TryGetValue(p.t, out sp) || sp == null)
                        throw new InvalidOperationException("Validated prop source disappeared for '" + p.t + "'.");

                    var go = new GameObject(p.t);
                    go.transform.SetParent(propsRoot, false);
                    go.transform.position = new Vector3(p.x, TiltedKnight.World.GroundElevation.YAt(p.x, p.z, true), p.z);
                    go.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
                    float s = p.wt * 100f / ty.w;                         // sprites are 100 px per unit
                    go.transform.localScale = new Vector3(s, s, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sp;
                    var dragPolicy = go.AddComponent<BrowserPropDragPolicy>();
                    dragPolicy.fixedWorldProp = !IsBrowserShowcaseProp(data.show, p);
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

                if (placed != data.props.Length)
                    throw new InvalidOperationException("Only " + placed + " of " + data.props.Length
                        + " validated prop placements were built.");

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
                var controller = camGo.AddComponent<TiltedKnight.Gameplay.GameController>();   // tools, wall rendering, HUD and menu
                controller.mobSheet = runtimeMobSheet;
                controller.tileAtlas = runtimeTileAtlas;
                controller.projectColorShader = runtimeProjectColorShader;
                rig.Apply();

                var worldScatter = camGo.AddComponent<WorldPropScatter>();
                worldScatter.tintMaterial=propTintMaterial;
                worldScatter.Initialize(rig, null, propsRoot, propTypeCatalog, propCatalog, shadowRoot, shadowMat, quad);

                // Stage 1 + 2: the C# biome / forest ground code, wired in as the L-key live ground layer and the biome HUD
                var live = camGo.AddComponent<MapLiveGround>();
                live.plateBake = plateBake;
                live.refBake = refBake;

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
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new System.InvalidOperationException("Unity did not save " + ScenePath + ".");
                var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
                bool has = false;
                foreach (var e in list) if (e.path == ScenePath) has = true;
                if (!has) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
                AssetDatabase.SaveAssets();

                string msg = "Map scene built: " + ScenePath + "\\nGround tiles: " + groundCount
                    + "\\nProps placed: " + placed + " of " + data.props.Length
                    + "\\nContact shadows: " + shadows + "\\n\\nPress Play. WASD / drag to move, wheel to zoom, T top-down, 1-5 biomes.";
                Debug.Log("[TiltedKnight] " + msg);
                EditorUtility.ClearProgressBar();
                if (interactive) EditorUtility.DisplayDialog("Tilted Knight map", msg, "OK");
            }
            catch (System.Exception ex)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogError("[TiltedKnight] Map build failed: " + ex + "\nFix the cause, then run  Tilted Knight > Build MAP scene (rebuild).");
            }
        }
    }
}
