using System;
using System.Collections;
using System.Collections.Generic;
using TiltedKnight.Core;
using TiltedKnight.Gameplay;
using TiltedKnight.World;
using UnityEngine;

namespace TiltedKnight.MapPreview
{
    /// <summary>Deterministic C# port of WebPreview/assets/world/props_world.js.</summary>
    public sealed class WorldPropScatter : MonoBehaviour
    {
        sealed class Choice
        {
            public string id, tint;
            public double k, weight, radius;
            public Choice(string id,double k,double weight,double radius,string tint=null)
            {this.id=id;this.k=k;this.weight=weight;this.radius=radius;this.tint=tint;}
            public string VariantId { get { return string.IsNullOrEmpty(tint)?id:id+"__"+tint; } }
        }
        sealed class SceneItem
        {
            public string id,tint;
            public double dx,dz,k;
            public SceneItem(string id,double dx,double dz,double k,string tint=null)
            {this.id=id;this.dx=dx;this.dz=dz;this.k=k;this.tint=tint;}
            public string VariantId { get { return string.IsNullOrEmpty(tint)?id:id+"__"+tint; } }
        }
        sealed class Placement { public string id,baseId; public double x,z,k,radius; }
        struct Site
        {
            public double x,z,a,b,c;
            public Site(double x,double z,double a,double b,double c){this.x=x;this.z=z;this.a=a;this.b=b;this.c=c;}
        }
        sealed class RandomStream
        {
            uint state;
            public RandomStream(int seed){state=unchecked((uint)seed);}
            public double Next()
            {
                unchecked
                {
                    state+=0x6D2B79F5u;uint t=state;
                    t=(t^(t>>15))*(1u|t);
                    t=(t+((t^(t>>7))*(61u|t)))^t;
                    return (t^(t>>14))/4294967296.0;
                }
            }
        }

        static readonly double[] Density={.7,1,1,1,.9};
        const double TreeK=.0064,CutoutScale=1.45;
        const int Origin=-320,MapSize=640,GridCell=6,SiteCell=4;
        const double ShowX=6,ShowZ=-16,ShowRadius=7.2;
        static readonly HashSet<string> Cutouts=new HashSet<string>{
            "cactus_tall_branching","cactus_round_flowering","cactus_prickly_pear",
            "bones_horned_skull","bones_horned_skull_variant","bones_ribcage","bones_ribcage_skull","bones_ribcage_skull_variant","bones_ribcage_variant",
            "snow_bush","snow_ice_rocks","snow_ice_spires","mushroom_blue","mushrooms_pink_cluster","mushrooms_purple_orange_cluster",
            "crystals_amber_blue","crystals_purple","crystals_turquoise_purple"
        };
        static readonly Choice[][] Tables={
            new Choice[]{
                new Choice("tree_a",TreeK,2,2.3),new Choice("tree_b",TreeK,2,2.3),
                new Choice("stump",.0055,1,1.3),new Choice("log",.0055,.8,1.7),new Choice("hollow",.0055,.45,1.4),
                new Choice("berry_bush_small",.0075,1,1.4),new Choice("berry_bush_small_mirror",.0075,1,1.4),
                new Choice("berry_bush_double",.0075,.55,1.9),new Choice("berry_bush_double_mirror",.0075,.55,1.9),
                new Choice("special_bush_a_r3c3",.0038,.9,1),new Choice("special_bush_a_r4c4",.0038,.8,1),
                new Choice("special_bush_b_r1c1",.0038,.8,1),new Choice("special_bush_b_r2c1",.0038,.7,1),
                new Choice("special_bush_a_r2c4",.0038,.6,1),new Choice("special_bush_a_r3c1",.0038,.6,1),
                new Choice("mushroom_group_left",.0021,.45,1.3),new Choice("mushroom_group_right",.0023,.4,1),
                new Choice("stepstone_2",.0058,.3,.9),new Choice("stepstone_4",.0045,.3,.9),new Choice("terrain_rock_slab",.0011,.35,1.6)
            },
            new Choice[]{
                new Choice("snow_bush",.0075,1.3,1.1),new Choice("snow_ice_rocks",.0085,1.2,1.6),new Choice("snow_ice_spires",.009,1.1,1.1),
                new Choice("special_bush_a_r3c3",.0038,.3,1,"frost"),new Choice("special_bush_b_r1c1",.0038,.25,1,"frost"),
                new Choice("stump",.0055,.35,1.3,"frost"),new Choice("log",.0055,.3,1.7,"frost"),
                new Choice("terrain_rock_slab",.0012,.5,1.7,"frostRock"),new Choice("stepstone_2",.0058,.4,.9,"frostRock"),
                new Choice("stepstone_5",.008,.3,.6,"frostRock")
            },
            new Choice[]{
                new Choice("cactus_tall_branching",.0095,1.1,.9),new Choice("cactus_round_flowering",.008,.8,1),
                new Choice("cactus_prickly_pear",.0085,.9,1.1),new Choice("bones_horned_skull",.0075,.3,1.3),
                new Choice("bones_horned_skull_variant",.0075,.3,1.3),new Choice("bones_ribcage",.0075,.25,1.4),
                new Choice("bones_ribcage_skull",.0072,.22,1.5),new Choice("bones_ribcage_skull_variant",.007,.22,1.5),
                new Choice("bones_ribcage_variant",.0075,.25,1.4),
                new Choice("special_bush_a_r3c3",.0038,.45,1,"scorch"),new Choice("special_bush_b_r1c1",.0038,.4,1,"scorch"),
                new Choice("stump",.0055,.4,1.3,"bleach"),new Choice("log",.0055,.35,1.7,"bleach"),
                new Choice("terrain_rock_slab",.0012,.8,1.7,"sandrock"),new Choice("stepstone_2",.0058,.5,.9,"sandrock"),
                new Choice("stepstone_5",.008,.4,.6,"sandrock")
            },
            new Choice[]{
                new Choice("mushroom_blue",.0078,1.3,1.4),new Choice("mushrooms_pink_cluster",.0075,1.1,1.4),
                new Choice("mushrooms_purple_orange_cluster",.0078,1.1,1.5),
                new Choice("mushroom_group_left",.0023,.45,1.4,"blueCap"),new Choice("mushroom_group_right",.0025,.4,1,"purpCap"),
                new Choice("crystals_purple",.0062,.3,1),new Choice("special_bush_a_r3c3",.0038,.4,1,"violet"),
                new Choice("stump",.0055,.3,1.3,"violetWood"),new Choice("terrain_rock_slab",.0011,.35,1.6,"violetRock"),
                new Choice("stepstone_2",.0058,.3,.9,"violetRock")
            },
            new Choice[]{
                new Choice("crystals_amber_blue",.0072,1.2,1.2),new Choice("crystals_purple",.0068,1.2,1.1),
                new Choice("crystals_turquoise_purple",.0068,1.2,1.2),new Choice("terrain_rock_slab",.0012,1.1,1.7,"cave"),
                new Choice("stepstone_2",.0058,.8,.9,"cave"),new Choice("stepstone_4",.0045,.8,.9,"cave"),
                new Choice("stepstone_5",.008,.6,.6,"cave"),new Choice("stump",.0055,.25,1.3,"cave"),
                new Choice("mushroom_group_left",.0021,.35,1.3,"caveCap")
            }
        };
        static readonly SceneItem[][][] Poi={
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("item_vine_crate",0,0,.0056),new SceneItem("item_coin",-.9,.8,.0036),
                    new SceneItem("item_coin",-.3,1.1,.0036),new SceneItem("item_coin",.4,.9,.0036),
                    new SceneItem("log",1.9,-.5,.0055),new SceneItem("item_apple",-1.6,.4,.004)},
                new SceneItem[]{new SceneItem("item_potion_health",0,0,.0027),new SceneItem("stump",-1.3,.2,.0055),new SceneItem("item_apple",.9,.5,.004)}
            },
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("snow_ice_rocks",0,0,.0085),new SceneItem("item_flame_gem",0,-.4,.0048),
                    new SceneItem("snow_ice_spires",2.2,.6,.009),new SceneItem("snow_bush",-2,.7,.0075)},
                new SceneItem[]{new SceneItem("item_vine_crate",0,0,.0056,"frost"),new SceneItem("item_coin",-.9,.9,.0036),
                    new SceneItem("item_coin",.6,1,.0036),new SceneItem("snow_bush",2,.3,.0075)}
            },
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("bones_ribcage_skull",0,0,.0072),new SceneItem("item_vine_crate",2.2,.4,.0056,"bleach"),
                    new SceneItem("item_potion_health",-1.8,.5,.0027),new SceneItem("item_coin",.3,1.3,.0036)},
                new SceneItem[]{new SceneItem("bones_horned_skull",0,0,.0075),new SceneItem("cactus_tall_branching",2.2,-.2,.0095),
                    new SceneItem("item_coin",-.8,.9,.0036),new SceneItem("item_coin",-.2,1.2,.0036),new SceneItem("item_coin",.5,1,.0036)}
            },
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("mushrooms_pink_cluster",-2.4,-.5,.0075),new SceneItem("creature_mushroom",0,0,.0045),
                    new SceneItem("creature_mushroom",2.3,.7,.0045),new SceneItem("item_flame_gem",.8,1.4,.0048)},
                new SceneItem[]{new SceneItem("mushroom_blue",2.4,.1,.0078),new SceneItem("creature_mushroom",0,0,.0045),
                    new SceneItem("item_potion_health",-1.3,.9,.0027)}
            },
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("crystals_amber_blue",-2.2,-.1,.0072),new SceneItem("item_vine_crate",0,0,.0056,"cave"),
                    new SceneItem("item_coin",-.9,.9,.0036),new SceneItem("item_flame_gem",1.5,.6,.0048),
                    new SceneItem("crystals_purple",2.7,-.2,.0068)}
            }
        };
        static readonly Dictionary<string,int> Caps=new Dictionary<string,int>{
            {"tree_a",30},{"tree_b",30},{"stepstone_2",16},{"stepstone_4",14},{"stepstone_5",14},{"terrain_rock_slab",20},
            {"stump",16},{"log",12},{"hollow",8},{"berry_bush_small",14},{"berry_bush_small_mirror",14},
            {"berry_bush_double",9},{"berry_bush_double_mirror",9},{"mushroom_group_left",12},{"mushroom_group_right",12},
            {"bones_horned_skull",5},{"bones_horned_skull_variant",5},{"bones_ribcage",5},{"bones_ribcage_skull",5},
            {"bones_ribcage_skull_variant",5},{"bones_ribcage_variant",5},{"special_bush_a_r3c3",16},{"special_bush_b_r1c1",14},
            {"special_bush_a_r4c4",10},{"special_bush_b_r2c1",10},{"special_bush_a_r2c4",10},{"special_bush_a_r3c1",10}
        };


        struct TintOp
        {
            public int mode;
            public Color color;
            public float alpha;
            public TintOp(int mode,string hex,float alpha)
            { this.mode=mode; this.color=ParseHexColor(hex); this.alpha=alpha; }
        }

        static Color ParseHexColor(string hex)
        {
            int n=Convert.ToInt32(hex.Substring(1),16);
            return new Color(((n>>16)&255)/255f,((n>>8)&255)/255f,(n&255)/255f,1f);
        }

        static readonly Dictionary<string,TintOp[]> TintRecipes = new Dictionary<string,TintOp[]>
        {
            {"frost",new[]{new TintOp(1,"#808080",.45f),new TintOp(0,"#a9d2f4",.62f),new TintOp(2,"#ffffff",.26f)}},
            {"frostRock",new[]{new TintOp(0,"#c8e2fa",.75f),new TintOp(2,"#ffffff",.22f)}},
            {"scorch",new[]{new TintOp(0,"#c9a14c",.82f),new TintOp(2,"#ffe3a0",.1f)}},
            {"bleach",new[]{new TintOp(1,"#808080",.7f),new TintOp(2,"#fff1d2",.36f)}},
            {"sandrock",new[]{new TintOp(0,"#d98c52",.72f),new TintOp(2,"#ffd9a0",.08f)}},
            {"blueCap",new[]{new TintOp(4,"#4a78ff",1f),new TintOp(2,"#9ab4ff",.08f)}},
            {"purpCap",new[]{new TintOp(4,"#a456ec",1f),new TintOp(2,"#d2a0ff",.08f)}},
            {"violet",new[]{new TintOp(0,"#7c5ee0",.72f),new TintOp(2,"#a890ff",.12f)}},
            {"violetWood",new[]{new TintOp(0,"#6a4cc0",.55f),new TintOp(3,"#c8b8ff",1f)}},
            {"violetRock",new[]{new TintOp(0,"#8466d8",.66f),new TintOp(2,"#b8a4ff",.1f)}},
            {"cave",new[]{new TintOp(0,"#4b5a8c",.62f),new TintOp(3,"#9aa0c8",1f)}},
            {"caveCap",new[]{new TintOp(4,"#2fb8c8",1f),new TintOp(3,"#8890b8",1f)}}
        };

        bool ResolveAsset(string id,string baseId,out PropType type,out Sprite sprite)
        {
            bool ignored;
            return ResolveAsset(id,baseId,out type,out sprite,out ignored);
        }

        bool ResolveAsset(string id,string baseId,out PropType type,out Sprite sprite,out bool usedBaseFallback)
        {
            if(typeById.TryGetValue(id,out type) && spriteById.TryGetValue(id,out sprite) && sprite!=null)
            { usedBaseFallback=false; return true; }
            if(typeById.TryGetValue(baseId,out type) && spriteById.TryGetValue(baseId,out sprite) && sprite!=null)
            { usedBaseFallback=id!=baseId; return true; }
            type=null;sprite=null;usedBaseFallback=false;return false;
        }

        void ApplyTint(SpriteRenderer renderer,string variantId,string baseId)
        {
            if(renderer==null || string.IsNullOrEmpty(variantId) || variantId==baseId || tintMaterial==null)return;
            string marker="__";
            int split=variantId.LastIndexOf(marker,StringComparison.Ordinal);
            if(split<0 || split+marker.Length>=variantId.Length)return;
            string recipeName=variantId.Substring(split+marker.Length);
            TintOp[] recipe;
            if(!TintRecipes.TryGetValue(recipeName,out recipe))return;
            renderer.sharedMaterial=tintMaterial;
            tintBlock.Clear();
            tintBlock.SetFloat("_TintCount",recipe.Length);
            for(int i=0;i<3;i++)
            {
                if(i<recipe.Length)
                {
                    tintBlock.SetFloat("_TintMode"+i,recipe[i].mode);
                    tintBlock.SetVector("_TintColor"+i,new Vector4(
                        recipe[i].color.r,recipe[i].color.g,recipe[i].color.b,recipe[i].color.a));
                    tintBlock.SetFloat("_TintAlpha"+i,recipe[i].alpha);
                }
                else
                {
                    tintBlock.SetFloat("_TintMode"+i,0);
                    tintBlock.SetColor("_TintColor"+i,Color.white);
                    tintBlock.SetFloat("_TintAlpha"+i,0);
                }
            }
            renderer.SetPropertyBlock(tintBlock);
        }

        public MapCameraRig rig;
        public PlayerController player;
        public Transform propsRoot, shadowRoot;
        public Material shadowMaterial;
        public Mesh shadowMesh;
        public Material tintMaterial;
        public PropType[] propTypes;
        public Sprite[] propSprites;
        public int seed=1;
        public int placedCount { get; private set; }

        bool PaintedGroundActive
        {
            get
            {
                if (rig != null) return rig.PaintedGroundActive;
                if (player != null && player.isActiveAndEnabled && player.gameObject.activeInHierarchy)
                    return player.World.COVER;
                return true;
            }
        }

        Vector2 PlayerPosition
        {
            get
            {
                if (player != null && player.isActiveAndEnabled && player.gameObject.activeInHierarchy)
                    return player.Position;
                return rig != null ? rig.NavigationPosition : new Vector2(.5f, .5f);
            }
        }

        readonly Dictionary<string,PropType> typeById=new Dictionary<string,PropType>();
        readonly Dictionary<string,Sprite> spriteById=new Dictionary<string,Sprite>();
        readonly Dictionary<string,int> used=new Dictionary<string,int>();
        readonly Dictionary<long,List<Placement>> spatial=new Dictionary<long,List<Placement>>();
        readonly List<Placement> placements=new List<Placement>();
        readonly List<Transform> spawned=new List<Transform>();
        readonly List<Transform> spawnedShadows=new List<Transform>();
        // Fixed-seed world scatter baked into the initial scene. On regeneration,
        // hide only objects with the browser's fixed=true flag; the non-fixed SHOWLIST
        // showcase objects remain visible just as showProps() appends them in the browser.
        readonly List<GameObject> bakedProps=new List<GameObject>();
        readonly List<GameObject> bakedShadows=new List<GameObject>();
        readonly HashSet<GameObject> bakedShowcaseProps=new HashSet<GameObject>();
        readonly HashSet<GameObject> bakedShowcaseShadows=new HashSet<GameObject>();
        readonly Dictionary<Transform,Transform> shadowByProp=new Dictionary<Transform,Transform>();
        readonly double[] biomeWeights=new double[BiomeWorld.NB];
        readonly MaterialPropertyBlock tintBlock = new MaterialPropertyBlock();
        bool initialized;
        int lastGroundSeed = int.MinValue;
        int lastGroundSettingsRevision = int.MinValue;
        double lastGroundSnowUp = double.NaN, lastGroundDipAmount = double.NaN;
        float lastPropsScale = float.NaN, lastPropPitch = float.NaN, lastPropWallPitch = float.NaN;
        bool lastGroundDipOn, lastPropLinkFloorWall, lastPropDragging;
        const int GroundShadeWidth = 16, GroundShadeHeight = 12;
        static readonly int GroundShadeTexId = Shader.PropertyToID("_GroundShadeTex");
        static readonly int HasGroundShadeId = Shader.PropertyToID("_HasGroundShade");
        readonly MaterialPropertyBlock groundShadeBlock = new MaterialPropertyBlock();
        readonly Dictionary<SpriteRenderer, Texture2D> groundShadeTextures = new Dictionary<SpriteRenderer, Texture2D>();
        Coroutine groundShadeRefresh;

        sealed class PropSortItem
        {
            public SpriteRenderer renderer;
            public double x0, x1, z0, z1;
        }
        bool propSortInitialized;
        float lastSortCameraX = float.NaN, lastSortCameraZ = float.NaN;
        float lastSortDistance = float.NaN, lastSortFloorPitch = float.NaN, lastSortWallPitch = float.NaN;
        bool lastSortLinked;

        public void Initialize(MapCameraRig cameraRig,PlayerController playerController,Transform root,PropType[] types,Sprite[] sprites,
            Transform shadows,Material shadowMat,Mesh shadowQuad)
        {
            rig=cameraRig;player=playerController;propsRoot=root;propTypes=types;propSprites=sprites;
            shadowRoot=shadows;shadowMaterial=shadowMat;shadowMesh=shadowQuad;
            propSortInitialized = false;
            bakedProps.Clear();
            bakedShadows.Clear();
            bakedShowcaseProps.Clear();
            bakedShowcaseShadows.Clear();
            shadowByProp.Clear();
            var bakedByAnchor = new Dictionary<long, Transform>();
            if (propsRoot != null)
                foreach (Transform child in propsRoot)
                    if (child != null && child.GetComponent<SpriteRenderer>() != null)
                    {
                        bakedProps.Add(child.gameObject);
                        BrowserPropDragPolicy dragPolicy = child.GetComponent<BrowserPropDragPolicy>();
                        if (dragPolicy != null && !dragPolicy.fixedWorldProp)
                            bakedShowcaseProps.Add(child.gameObject);
                        bakedByAnchor[PropAnchorKey(child.position.x, child.position.z)] = child;
                    }
            if (shadowRoot != null)
                foreach (Transform shadow in shadowRoot)
                    if (shadow != null && shadow.GetComponent<MeshRenderer>() != null)
                    {
                        bakedShadows.Add(shadow.gameObject);
                        Vector3 size = shadow.lossyScale;
                        float propX = shadow.position.x + size.x * .5f;
                        float propZ = shadow.position.z + size.z * .5f;
                        Transform prop;
                        if (bakedByAnchor.TryGetValue(PropAnchorKey(propX, propZ), out prop))
                        {
                            shadowByProp[prop] = shadow;
                            if (bakedShowcaseProps.Contains(prop.gameObject))
                                bakedShowcaseShadows.Add(shadow.gameObject);
                        }
                    }
            typeById.Clear();spriteById.Clear();
            if(types!=null)foreach(var t in types)if(t!=null)typeById[t.id]=t;
            if(types!=null&&sprites!=null)for(int i=0;i<Math.Min(types.Length,sprites.Length);i++)
                if(types[i]!=null&&sprites[i]!=null)spriteById[types[i].id]=sprites[i];
            // The browser map and editor are valid before a playable player exists.
            // Use the authored spawn point anywhere the scatter logic needs a player anchor.
            initialized=rig!=null&&propsRoot!=null&&typeById.Count>0;
            lastGroundSeed = BiomeWorld.Seed;
            lastGroundSettingsRevision = ForestGround.IsReady ? ForestGround.SettingsRevision : int.MinValue;
            lastGroundSnowUp = BiomeWorld.SnowUp;
            lastGroundDipOn = ForestGround.DipOn;
            lastGroundDipAmount = ForestGround.DipAmt;
            if (rig != null)
            {
                lastPropsScale = rig.propsScale;
                lastPropPitch = rig.pitch;
                lastPropWallPitch = rig.wallPitch;
                lastPropLinkFloorWall = rig.linkFloorWall;
                lastPropDragging = rig.propDragging;
            }
            if (initialized && ForestGround.IsReady) RefreshGroundShading();
        }

        void Update()
        {
            if (!initialized || !ForestGround.IsReady) return;
            bool seedChanged = lastGroundSeed != BiomeWorld.Seed;
            bool settingsChanged = lastGroundSettingsRevision != ForestGround.SettingsRevision;
            bool snowChanged = Math.Abs(lastGroundSnowUp - BiomeWorld.SnowUp) > 1e-9;
            bool dipChanged = lastGroundDipOn != ForestGround.DipOn
                || Math.Abs(lastGroundDipAmount - ForestGround.DipAmt) > 1e-9;
            bool cameraGridChanged = rig != null && (
                !Mathf.Approximately(lastPropsScale, rig.propsScale)
                || !Mathf.Approximately(lastPropPitch, rig.pitch)
                || !Mathf.Approximately(lastPropWallPitch, rig.wallPitch)
                || lastPropLinkFloorWall != rig.linkFloorWall);
            bool propDragEnded = rig != null && lastPropDragging && !rig.propDragging;
            if (rig != null) lastPropDragging = rig.propDragging;
            if (propDragEnded) propSortInitialized = false;
            if (!seedChanged && !settingsChanged && !snowChanged && !dipChanged
                && !cameraGridChanged && !propDragEnded) return;

            if (seedChanged)
            {
                lastGroundSeed = BiomeWorld.Seed;
                ClearScatter();
                int count = BuildWorldProps();
                placedCount = count;
                Debug.Log("[TiltedKnight] Regenerated biome props for PG seed " + lastGroundSeed + ": " + count + " props.");
            }

            lastGroundSettingsRevision = ForestGround.SettingsRevision;
            lastGroundSnowUp = BiomeWorld.SnowUp;
            lastGroundDipOn = ForestGround.DipOn;
            lastGroundDipAmount = ForestGround.DipAmt;
            if (rig != null)
            {
                lastPropsScale = rig.propsScale;
                lastPropPitch = rig.pitch;
                lastPropWallPitch = rig.wallPitch;
                lastPropLinkFloorWall = rig.linkFloorWall;
            }
            RefreshGroundShading();
        }

        /// <summary>
        /// Rebuilds the browser's 16x12 per-pixel ground shade mask for each forest prop.
        /// This deliberately runs over multiple frames so a full-world seed change does
        /// not freeze the editor/game while thousands of sprites are updated.
        /// </summary>
        void Start()
        {
            // Initialize() is also called by MapSceneBuilder while creating the
            // scene in the Editor. Runtime-only dictionaries and flags are not
            // serialized, so rebuild them from the serialized references on load.
            if (!initialized)
                Initialize(rig, player, propsRoot, propTypes, propSprites,
                    shadowRoot, shadowMaterial, shadowMesh);
        }

        public void RefreshGroundShading()
        {
            // Scene generation calls Initialize() outside Play mode. Coroutines
            // are only valid at runtime; Start() will schedule this after loading.
            if (!Application.isPlaying || !initialized || !ForestGround.IsReady
                || propsRoot == null || tintMaterial == null) return;
            if (groundShadeRefresh != null) StopCoroutine(groundShadeRefresh);
            groundShadeRefresh = StartCoroutine(RefreshGroundShadingRoutine());
        }

        IEnumerator RefreshGroundShadingRoutine()
        {
            ReleaseGroundShadeTextures();
            var renderers = propsRoot.GetComponentsInChildren<SpriteRenderer>(true);
            int processed = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer sr = renderers[i];
                if (sr == null) continue;
                sr.sharedMaterial = tintMaterial;
                SetGroundShade(sr, null);

                if (ForestGround.LookPreset == 0 && sr.gameObject.activeInHierarchy
                    && BiomeWorld.ForestW(sr.transform.position.x, sr.transform.position.z) >= .5)
                {
                    Texture2D shade = BuildGroundShadeTexture(sr);
                    if (shade != null)
                    {
                        SetGroundShade(sr, shade);
                        groundShadeTextures[sr] = shade;
                    }
                }

                if (++processed % 16 == 0) yield return null;
            }
            groundShadeRefresh = null;
        }

        void SetGroundShade(SpriteRenderer sr, Texture2D texture)
        {
            if (sr == null) return;
            sr.GetPropertyBlock(groundShadeBlock);
            groundShadeBlock.SetTexture(GroundShadeTexId, texture != null ? texture : Texture2D.whiteTexture);
            groundShadeBlock.SetFloat(HasGroundShadeId, texture != null ? 1f : 0f);
            sr.SetPropertyBlock(groundShadeBlock);
        }

        Texture2D BuildGroundShadeTexture(SpriteRenderer sr)
        {
            Sprite sprite = sr.sprite;
            if (sprite == null) return null;
            float width = sprite.bounds.size.x * sr.transform.lossyScale.x;
            float height = sprite.bounds.size.y * sr.transform.lossyScale.y;
            float spriteHeight = sprite.rect.height;
            if (width <= 0f || height <= 0f || spriteHeight <= 0f) return null;

            // Browser shadedSprite() converts its screen-pixel sprite height to
            // ground-space depth using P(x,0,z+1)-P(x,0,z). Convert Unity's local
            // sprite height with the exact same camera projection, instead of
            // treating a camera-facing sprite's local Y as a ground-Z distance.
            Vector3 anchor = sr.transform.position;
            Vector3 anchorScreen = rig.ProjectWorldToScreen(anchor, anchor.y);
            Vector3 spriteUpScreen = rig.ProjectWorldToScreen(anchor + sr.transform.up, anchor.y);
            Vector3 flatGroundScreen = rig.ProjectWorldToScreen(new Vector3(anchor.x, 0f, anchor.z), 0f);
            Vector3 nextGroundScreen = rig.ProjectWorldToScreen(new Vector3(anchor.x, 0f, anchor.z + 1f), 0f);
            float screenPixelsPerSpriteUnit = Vector2.Distance(
                new Vector2(anchorScreen.x, anchorScreen.y),
                new Vector2(spriteUpScreen.x, spriteUpScreen.y));
            float screenPixelsPerGroundUnit = Mathf.Abs(nextGroundScreen.y - flatGroundScreen.y);
            if (screenPixelsPerGroundUnit > 0.0001f)
                height *= screenPixelsPerSpriteUnit / screenPixelsPerGroundUnit;

            float anchorFromTop = 1f - sprite.pivot.y / spriteHeight;
            string typeId = sr.gameObject.name;
            int variantSplit = typeId.LastIndexOf("__", StringComparison.Ordinal);
            if (variantSplit > 0) typeId = typeId.Substring(0, variantSplit);
            PropType shadeType;
            if (typeById.TryGetValue(typeId, out shadeType) && shadeType != null)
                anchorFromTop = shadeType.ay;
            float anchorX = sr.transform.position.x;
            float anchorZ = sr.transform.position.z;
            bool berryBush = sr.gameObject.name.StartsWith("berry_bush", StringComparison.Ordinal);

            var pixels = new Color32[GroundShadeWidth * GroundShadeHeight];
            for (int j = 0; j < GroundShadeHeight; j++)
            for (int i = 0; i < GroundShadeWidth; i++)
            {
                double wx = anchorX + ((i + .5) / GroundShadeWidth - .5) * width;
                double wz = anchorZ + (anchorFromTop - (j + .5) / GroundShadeHeight) * height;
                double d = ForestGround.PropGroundShade(wx, wz);
                if (berryBush) d -= Math.Max(0, (j + .5) / GroundShadeHeight - .5) * .32;
                d = Math.Max(-1, d);

                double mr = d < 0 ? 1 + d * .42 : 1;
                double mg = d < 0 ? 1 + d * .34 : 1;
                double mb = d < 0 ? 1 + d * .28 : 1;
                byte highlight = (byte)Mathf.Clamp(Mathf.RoundToInt((float)(d > 0 ? d * .2 * 255 : 0)), 0, 255);
                int y = GroundShadeHeight - 1 - j; // browser canvas rows start at the top
                pixels[y * GroundShadeWidth + i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt((float)(mr * 255)), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt((float)(mg * 255)), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt((float)(mb * 255)), 0, 255),
                    highlight);
            }

            var texture = new Texture2D(GroundShadeWidth, GroundShadeHeight, TextureFormat.RGBA32, false, true);
            texture.name = "Ground shade " + sr.gameObject.name;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void ReleaseGroundShadeTextures()
        {
            foreach (var pair in groundShadeTextures)
            {
                if (pair.Key != null) SetGroundShade(pair.Key, null);
                if (pair.Value != null) Destroy(pair.Value);
            }
            groundShadeTextures.Clear();
        }

        public int ScatterAgain()
        {
            if(!initialized||!ForestGround.IsReady)return 0;
            seed=unchecked(seed+1);
            ClearScatter();
            int count=BuildWorldProps();
            placedCount=count;
            RefreshGroundShading();
            Debug.Log("[TiltedKnight] Browser-style scatter seed "+seed+": "+count+" props.");
            return count;
        }

        void ClearScatter()
        {
            for(int i=spawned.Count-1;i>=0;i--)
            {
                Transform t=spawned[i];if(t==null)continue;
                if(rig!=null)rig.UnregisterPropScale(t);
                Destroy(t.gameObject);
            }
            spawned.Clear();
            for(int i=spawnedShadows.Count-1;i>=0;i--)
            {
                if(spawnedShadows[i]==null) continue;
                if(rig!=null) rig.UnregisterShadowScale(spawnedShadows[i]);
                Destroy(spawnedShadows[i].gameObject);
            }
            spawnedShadows.Clear();
            // Keep the original SHOWLIST entries (the berry-grove showcase) and
            // their contact shadows: browser scatterProps() always appends showProps()
            // after replacing the worldProps population.
            var showcaseShadowPairs = new List<KeyValuePair<Transform,Transform>>();
            foreach (var pair in shadowByProp)
                if (pair.Key != null && bakedShowcaseProps.Contains(pair.Key.gameObject))
                    showcaseShadowPairs.Add(pair);
            shadowByProp.Clear();
            for (int i = 0; i < showcaseShadowPairs.Count; i++)
                shadowByProp[showcaseShadowPairs[i].Key] = showcaseShadowPairs[i].Value;

            placements.Clear();spatial.Clear();used.Clear();placedCount=0;
            if(rig!=null)rig.ResetPropsToBakedLayout();
            // The browser replaces props=[] before ScatterAgain()/seed rebuild.
            // Hide the fixed world scatter and its separate shadows, but preserve
            // the non-fixed showcase props that are rebuilt by showProps().
            for(int i=0;i<bakedProps.Count;i++)
                if(bakedProps[i]!=null && !bakedShowcaseProps.Contains(bakedProps[i]))
                    bakedProps[i].SetActive(false);
            for(int i=0;i<bakedShadows.Count;i++)
                if(bakedShadows[i]!=null && !bakedShowcaseShadows.Contains(bakedShadows[i]))
                    bakedShadows[i].SetActive(false);
        }

        void LateUpdate()
        {
            if (initialized && rig != null && propsRoot != null)
            {
                Vector3 camera = rig.WallCameraPosition;
                bool viewChanged = !propSortInitialized
                    || Mathf.Abs(camera.x - lastSortCameraX) > .01f
                    || Mathf.Abs(camera.z - lastSortCameraZ) > .01f
                    || !Mathf.Approximately(rig.dist, lastSortDistance)
                    || !Mathf.Approximately(rig.pitch, lastSortFloorPitch)
                    || !Mathf.Approximately(rig.wallPitch, lastSortWallPitch)
                    || rig.linkFloorWall != lastSortLinked;
                // WebPreview re-runs sortItems() every frame while a prop is
                // being dragged because its footprint moves and its array slot has
                // been moved to the end. Re-sort after release too.
                if (viewChanged || rig.propDragging) ApplyBrowserPropSort();
            }

            if (shadowByProp.Count == 0) return;
            bool cover = PaintedGroundActive;
            foreach (var pair in shadowByProp)
            {
                Transform prop = pair.Key, shadow = pair.Value;
                if (prop == null || shadow == null) continue;
                Vector3 p = prop.position;
                Vector3 size = shadow.localScale;
                shadow.position = new Vector3(p.x-size.x*.5f,
                    GroundElevation.YAt(p.x,p.z,cover)+.025f,
                    p.z-size.z*.5f);
            }
        }

        // Port of WebPreview's rel()/sortItems() for the visible prop billboards.
        // Bounding boxes use the same per-type fx/fz footprints; the camera tie-break
        // uses the wall camera position, exactly like ecx() and CWl.cp[2].
        void ApplyBrowserPropSort()
        {
            var items = new List<PropSortItem>();
            SpriteRenderer[] renderers = propsRoot.GetComponentsInChildren<SpriteRenderer>(false);
            float margin = Mathf.Max(Screen.width, Screen.height) * .22f;
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer sr = renderers[i];
                if (sr == null || !sr.enabled || sr.sprite == null) continue;
                Transform tr = sr.transform;
                Vector3 position = tr.position;
                Vector3 screen = rig.ProjectWorldToScreen(position, position.y);
                float screenY = Screen.height - screen.y;
                if (screen.x < -margin || screen.x > Screen.width + margin
                    || screenY < -margin * 1.6f || screenY > Screen.height + margin)
                    continue;

                PropType type;
                // World variants carry a "__recipe" suffix but share the base
                // sprite's browser depth-sorting footprint.
                string typeId = tr.gameObject.name;
                int variantSplit = typeId.LastIndexOf("__", StringComparison.Ordinal);
                if (variantSplit > 0) typeId = typeId.Substring(0, variantSplit);
                if (!typeById.TryGetValue(typeId, out type)) continue;
                double width = sr.sprite.rect.width * Math.Abs(tr.lossyScale.x) / 100.0;
                items.Add(new PropSortItem
                {
                    renderer = sr,
                    x0 = position.x - type.fx * width,
                    x1 = position.x + type.fx * width,
                    z0 = position.z - type.fz * width,
                    z1 = position.z + type.fz * width
                });
            }

            int n = items.Count;
            if (n == 0)
            {
                propSortInitialized = true;
                return;
            }

            var degree = new int[n];
            var adjacent = new List<int>[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) adjacent[i] = new List<int>();

            double cameraX = rig.WallCameraPosition.x;
            double cameraZ = rig.WallCameraPosition.z;
            for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                int relation = BrowserPropRelation(items[i], items[j], cameraX, cameraZ);
                if (relation > 0) { adjacent[i].Add(j); degree[j]++; }
                else if (relation < 0) { adjacent[j].Add(i); degree[i]++; }
            }

            int step = Math.Max(1, 32000 / Math.Max(1, n));
            for (int rank = 0; rank < n; rank++)
            {
                int chosen = -1;
                // The browser chooses the zero-indegree item with the greatest z0.
                for (int i = 0; i < n; i++)
                    if (!done[i] && degree[i] == 0
                        && (chosen < 0 || items[i].z0 > items[chosen].z0))
                        chosen = i;
                // If overlapping footprints create a cycle, match the browser's
                // deterministic fallback: select the remaining item with least degree.
                if (chosen < 0)
                    for (int i = 0; i < n; i++)
                        if (!done[i] && (chosen < 0 || degree[i] < degree[chosen]))
                            chosen = i;

                done[chosen] = true;
                items[chosen].renderer.sortingOrder = -16000 + rank * step;
                List<int> outgoing = adjacent[chosen];
                for (int i = 0; i < outgoing.Count; i++) degree[outgoing[i]]--;
            }

            // Browser drawProp() paints the contact shadow immediately before
            // that prop. Keep each runtime shadow in the same local painter slot,
            // rather than placing all shadows behind the entire prop population.
            foreach (var pair in shadowByProp)
            {
                Transform prop = pair.Key, shadow = pair.Value;
                if (prop == null || shadow == null) continue;
                var sprite = prop.GetComponent<SpriteRenderer>();
                var shadowRenderer = shadow.GetComponent<MeshRenderer>();
                if (sprite != null && shadowRenderer != null)
                    shadowRenderer.sortingOrder = Mathf.Max(-32768, sprite.sortingOrder - 1);
            }

            propSortInitialized = true;
            lastSortCameraX = (float)cameraX;
            lastSortCameraZ = (float)cameraZ;
            lastSortDistance = rig.dist;
            lastSortFloorPitch = rig.pitch;
            lastSortWallPitch = rig.wallPitch;
            lastSortLinked = rig.linkFloorWall;
        }

        static int BrowserPropRelation(PropSortItem a, PropSortItem b, double cameraX, double cameraZ)
        {
            if (a.z0 >= b.z1)
            {
                double midpoint = (a.z0 + b.z1) * .5;
                return cameraZ < midpoint ? 1 : -1;
            }
            if (b.z0 >= a.z1)
            {
                double midpoint = (b.z0 + a.z1) * .5;
                return cameraZ < midpoint ? -1 : 1;
            }
            if (a.x0 >= b.x1)
            {
                double midpoint = (a.x0 + b.x1) * .5;
                return cameraX < midpoint ? 1 : -1;
            }
            if (b.x0 >= a.x1)
            {
                double midpoint = (b.x0 + a.x1) * .5;
                return cameraX < midpoint ? -1 : 1;
            }
            return 0;
        }

        void OnDestroy()
        {
            if (groundShadeRefresh != null) StopCoroutine(groundShadeRefresh);
            ReleaseGroundShadeTextures();
        }

        int BuildWorldProps()
        {
            int seedBits=unchecked((int)(unchecked((uint)(BiomeWorld.Seed+5))*2654435761u) ^ (int)(unchecked((uint)seed)*40503u));
            var random=new RandomStream(seedBits);
            var camps=new List<double[]>();
            for(int biome=0;biome<BiomeWorld.NB;biome++)
            {
                var scenes=Poi[biome];int made=0;
                for(int attempt=0;attempt<400&&made<7;attempt++)
                {
                    double x=Origin+8+random.Next()*(MapSize-16),z=Origin+8+random.Next()*(MapSize-16);
                    int scene=Mathf.Min(scenes.Length-1,(int)(random.Next()*scenes.Length));
                    if(BiomeWorld.BiomeW(x,z,biome)<.8||Blocked(x,z))continue;
                    bool far=true;
                    for(int i=0;i<camps.Count;i++)if(Distance(camps[i][0],camps[i][1],x,z)<36){far=false;break;}
                    if(!far)continue;
                    camps.Add(new[]{x,z});made++;
                    foreach(var item in scenes[scene])
                        Place(item.VariantId,item.id,x+item.dx,z+item.dz,item.k*(Cutouts.Contains(item.id)?CutoutScale:1),.6);
                }
            }

            var sites=new List<Site>(160*160);
            for(int gz=Origin+1;gz<Origin+MapSize-1;gz+=SiteCell)
            for(int gx=Origin+1;gx<Origin+MapSize-1;gx+=SiteCell)
                sites.Add(new Site(gx+random.Next()*SiteCell,gz+random.Next()*SiteCell,random.Next(),random.Next(),random.Next()));
            for(int i=sites.Count-1;i>0;i--)
            {
                int j=(int)(random.Next()*(i+1));Site tmp=sites[i];sites[i]=sites[j];sites[j]=tmp;
            }

            foreach(var site in sites)
            {
                BiomeWorld.BiomeMix(site.x,site.z,biomeWeights);
                double density=0;
                for(int b=0;b<BiomeWorld.NB;b++)density+=(float)biomeWeights[b]*Density[b];
                double cl=Noise.VNoise(site.x*.055+3,site.z*.055-9,BiomeWorld.Seed+420)*.65+
                          Noise.VNoise(site.x*.16,site.z*.16,BiomeWorld.Seed+421)*.35;
                if(site.a>density*(.15+1.7*Noise.SStep(.35,.7,cl)))continue;
                if(Blocked(site.x,site.z))continue;

                int pick=0;double accum=0;
                for(int b=0;b<BiomeWorld.NB;b++){accum+=(float)biomeWeights[b];if(site.c<=accum){pick=b;break;}}
                var choices=Tables[pick];double total=0;
                var localCounts=new Dictionary<string,int>();
                Near(site.x,site.z,16,p=>{if(Distance(site.x,site.z,p.x,p.z)<16){int n;localCounts.TryGetValue(p.id,out n);localCounts[p.id]=n+1;}});
                var weights=new double[choices.Length];
                for(int i=0;i<choices.Length;i++)
                {
                    var ch=choices[i];int cap=(Caps.ContainsKey(ch.id)?Caps[ch.id]:20)*9,already;
                    used.TryGetValue(ch.id,out already);
                    int local;localCounts.TryGetValue(ch.VariantId,out local);
                    double weight=already>=cap?0:ch.weight*(1-.6*already/(double)cap)/(1+2.2*local);
                    if(ch.id.StartsWith("tree_",StringComparison.Ordinal)&&
                       (Distance(site.x,site.z,PlayerPosition.x,PlayerPosition.y)<7||
                        Distance(site.x,site.z,ShowX,ShowZ)<ShowRadius+6||TreeTouchesPath(site.x,site.z)))weight=0;
                    weights[i]=weight;total+=weight;
                }
                if(total<=0)continue;
                double q=site.b*total;Choice chosen=choices[0];
                for(int i=0;i<choices.Length;i++){q-=weights[i];if(q<=0){chosen=choices[i];break;}}
                // WebPreview.registerWorldVariants() scales both the cutout sprite
                // size and its footprint radius before any candidate-site spacing
                // checks. Apply the 1.3 radius multiplier here, not only after acceptance.
                double chosenRadius=chosen.radius*(Cutouts.Contains(chosen.id)?1.3:1);
                bool ok=true;
                Near(site.x,site.z,3.5,p=>{
                    double dx=p.x-site.x,dz=(p.z-site.z)*1.3;
                    if(Math.Sqrt(dx*dx+dz*dz)<(p.radius>0?p.radius:1)+chosenRadius+.9)ok=false;
                });
                if(!ok)continue;
                Place(chosen.VariantId,chosen.id,site.x,site.z,chosen.k*(Cutouts.Contains(chosen.id)?CutoutScale:1),chosenRadius);
            }

            int rendered=0;
            foreach(var p in placements)if(InstantiatePlacement(p))rendered++;
            propSortInitialized=false;
            return rendered;
        }

        bool Blocked(double x,double z)
        {
            if(Distance(x,z,PlayerPosition.x,PlayerPosition.y)<2.5)return true;
            if(Distance(x,z,ShowX,ShowZ)<ShowRadius+2.5)return true;
            double soil,path,forest;ForestGround.VegetationSample(x,z,out soil,out path,out forest);
            return path>.12||soil>.25||BiomeWorld.BiomeW(x,z,BiomeWorld.Ice)>.12;
        }

        bool TreeTouchesPath(double x,double z)
        {return PathAt(x+1.7,z)>.1||PathAt(x-1.7,z)>.1||PathAt(x,z+1.3)>.1||PathAt(x,z-1.3)>.1;}

        double PathAt(double x,double z)
        {double soil,path,forest;ForestGround.VegetationSample(x,z,out soil,out path,out forest);return path;}

        static double Distance(double x,double z,double px,double pz)
        {double dx=x-px,dz=z-pz;return Math.Sqrt(dx*dx+dz*dz);}

        static long PropAnchorKey(float x,float z)
        {
            long ix=(long)Math.Round(x*1000.0,MidpointRounding.AwayFromZero);
            uint iz=unchecked((uint)(int)Math.Round(z*1000.0,MidpointRounding.AwayFromZero));
            return (ix<<32)^iz;
        }

        static long CellKey(int x,int z){return ((long)x<<32)^(uint)z;}

        void Add(Placement p)
        {
            placements.Add(p);
            int i=(int)Math.Floor((p.x-Origin)/GridCell),j=(int)Math.Floor((p.z-Origin)/GridCell);
            long key=CellKey(i,j);List<Placement> list;
            if(!spatial.TryGetValue(key,out list)){list=new List<Placement>();spatial.Add(key,list);}
            list.Add(p);
        }

        void Near(double x,double z,double radius,Action<Placement> action)
        {
            int i0=(int)Math.Floor((x-radius-Origin)/GridCell),i1=(int)Math.Floor((x+radius-Origin)/GridCell);
            int j0=(int)Math.Floor((z-radius-Origin)/GridCell),j1=(int)Math.Floor((z+radius-Origin)/GridCell);
            for(int j=j0;j<=j1;j++)for(int i=i0;i<=i1;i++)
            {
                List<Placement> list;
                if(spatial.TryGetValue(CellKey(i,j),out list))for(int n=0;n<list.Count;n++)action(list[n]);
            }
        }

        void Place(string id,string baseId,double x,double z,double k,double radius)
        {
            PropType resolvedType; Sprite resolvedSprite;
            if(!ResolveAsset(id,baseId,out resolvedType,out resolvedSprite))return;
            Add(new Placement{id=id,baseId=baseId,x=x,z=z,k=k,radius=radius});
            int count;used.TryGetValue(baseId,out count);used[baseId]=count+1;
        }

        bool InstantiatePlacement(Placement p)
        {
            Sprite sprite;PropType type;bool usedBaseFallback;
            if(!ResolveAsset(p.id,p.baseId,out type,out sprite,out usedBaseFallback))return false;
            var go=new GameObject(p.id);go.transform.SetParent(propsRoot,false);
            bool cover = PaintedGroundActive;
            go.transform.position=new Vector3((float)p.x,GroundElevation.YAt(p.x,p.z,cover),(float)p.z);
            go.transform.rotation=Quaternion.Euler(rig.pitch,0,0);
            float scale=(float)(p.k*100.0);go.transform.localScale=new Vector3(scale,scale,1);
            var sr=go.AddComponent<SpriteRenderer>();sr.sprite=sprite;
            var dragPolicy = go.AddComponent<BrowserPropDragPolicy>();
            dragPolicy.fixedWorldProp = true; // worldProps() calls place(..., fixed=true)
            if (tintMaterial != null) sr.sharedMaterial = tintMaterial;
            if(usedBaseFallback) ApplyTint(sr,p.id,p.baseId);
            sr.sortingOrder=Mathf.RoundToInt((float)(-p.z*50.0));
            rig.RegisterPropScale(go.transform);spawned.Add(go.transform);

            // Match drawProp()'s soft ground-contact shadows for these two asset groups.
            if (shadowRoot != null && shadowMaterial != null && shadowMesh != null)
            {
                bool mushroom = p.id.StartsWith("mushroom_group",StringComparison.Ordinal);
                bool berry = p.id.StartsWith("berry_bush",StringComparison.Ordinal);
                if (mushroom || berry)
                {
                    float width = (float)(type.w * p.k);
                    float shadowWidth = width * (mushroom ? .80f : .96f);
                    float shadowDepth = width * (mushroom ? .176f : .1536f);
                    var shadow = new GameObject("World prop contact shadow");
                    shadow.transform.SetParent(shadowRoot,false);
                    shadow.transform.position = new Vector3((float)p.x-shadowWidth*.5f,
                        GroundElevation.YAt(p.x,p.z,cover)+.025f,
                        (float)p.z-shadowDepth*.5f);
                    shadow.transform.localScale = new Vector3(shadowWidth,1f,shadowDepth);
                    rig.RegisterShadowScale(shadow.transform);
                    shadow.AddComponent<MeshFilter>().sharedMesh = shadowMesh;
                    var mr = shadow.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = shadowMaterial;
                    MapCameraRig.ApplyBrowserProjectionBounds(mr);
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.sortingOrder = -32000;
                    spawnedShadows.Add(shadow.transform);
                    shadowByProp[go.transform] = shadow.transform;
                }
            }
            return true;
        }
    }
}
