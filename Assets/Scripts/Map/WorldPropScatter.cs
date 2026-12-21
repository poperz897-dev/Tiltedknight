using System;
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
            public float k, weight, radius;
            public Choice(string id,float k,float weight,float radius,string tint=null)
            {this.id=id;this.k=k;this.weight=weight;this.radius=radius;this.tint=tint;}
            public string VariantId { get { return string.IsNullOrEmpty(tint)?id:id+"__"+tint; } }
        }
        sealed class SceneItem
        {
            public string id,tint;
            public float dx,dz,k;
            public SceneItem(string id,float dx,float dz,float k,string tint=null)
            {this.id=id;this.dx=dx;this.dz=dz;this.k=k;this.tint=tint;}
            public string VariantId { get { return string.IsNullOrEmpty(tint)?id:id+"__"+tint; } }
        }
        sealed class Placement { public string id,baseId; public float x,z,k,radius; }
        struct Site
        {
            public float x,z,a,b,c;
            public Site(float x,float z,float a,float b,float c){this.x=x;this.z=z;this.a=a;this.b=b;this.c=c;}
        }
        sealed class RandomStream
        {
            uint state;
            public RandomStream(int seed){state=unchecked((uint)seed);}
            public float Next()
            {
                unchecked
                {
                    state+=0x6D2B79F5u;uint t=state;
                    t=(t^(t>>15))*(1u|t);
                    t=(t+((t^(t>>7))*(61u|t)))^t;
                    return (t^(t>>14))/4294967296f;
                }
            }
        }

        static readonly float[] Density={.7f,1f,1f,1f,.9f};
        const float TreeK=.0064f,CutoutScale=1.45f;
        const int Origin=-320,MapSize=640,GridCell=6,SiteCell=4;
        const float ShowX=6f,ShowZ=-16f,ShowRadius=7.2f;
        static readonly HashSet<string> Cutouts=new HashSet<string>{
            "cactus_tall_branching","cactus_round_flowering","cactus_prickly_pear",
            "bones_horned_skull","bones_horned_skull_variant","bones_ribcage","bones_ribcage_skull","bones_ribcage_skull_variant","bones_ribcage_variant",
            "snow_bush","snow_ice_rocks","snow_ice_spires","mushroom_blue","mushrooms_pink_cluster","mushrooms_purple_orange_cluster",
            "crystals_amber_blue","crystals_purple","crystals_turquoise_purple","mushroom_group_left","mushroom_group_right"
        };
        static readonly Choice[][] Tables={
            new Choice[]{
                new Choice("tree_a",TreeK,2,2.3f),new Choice("tree_b",TreeK,2,2.3f),
                new Choice("stump",.0055f,1,1.3f),new Choice("log",.0055f,.8f,1.7f),new Choice("hollow",.0055f,.45f,1.4f),
                new Choice("berry_bush_small",.0075f,1,1.4f),new Choice("berry_bush_small_mirror",.0075f,1,1.4f),
                new Choice("berry_bush_double",.0075f,.55f,1.9f),new Choice("berry_bush_double_mirror",.0075f,.55f,1.9f),
                new Choice("special_bush_a_r3c3",.0038f,.9f,1),new Choice("special_bush_a_r4c4",.0038f,.8f,1),
                new Choice("special_bush_b_r1c1",.0038f,.8f,1),new Choice("special_bush_b_r2c1",.0038f,.7f,1),
                new Choice("special_bush_a_r2c4",.0038f,.6f,1),new Choice("special_bush_a_r3c1",.0038f,.6f,1),
                new Choice("mushroom_group_left",.0021f,.45f,1.3f),new Choice("mushroom_group_right",.0023f,.4f,1.3f),
                new Choice("stepstone_2",.0058f,.3f,.9f),new Choice("stepstone_4",.0045f,.3f,.9f),new Choice("terrain_rock_slab",.0011f,.35f,1.6f)
            },
            new Choice[]{
                new Choice("snow_bush",.0075f,1.3f,1.1f),new Choice("snow_ice_rocks",.0085f,1.2f,1.6f),new Choice("snow_ice_spires",.009f,1.1f,1.1f),
                new Choice("special_bush_a_r3c3",.0038f,.3f,1,"frost"),new Choice("special_bush_b_r1c1",.0038f,.25f,1,"frost"),
                new Choice("stump",.0055f,.35f,1.3f,"frost"),new Choice("log",.0055f,.3f,1.7f,"frost"),
                new Choice("terrain_rock_slab",.0012f,.5f,1.7f,"frostRock"),new Choice("stepstone_2",.0058f,.4f,.9f,"frostRock"),
                new Choice("stepstone_5",.008f,.3f,.6f,"frostRock")
            },
            new Choice[]{
                new Choice("cactus_tall_branching",.0095f,1.1f,.9f),new Choice("cactus_round_flowering",.008f,.8f,1),
                new Choice("cactus_prickly_pear",.0085f,.9f,1.1f),new Choice("bones_horned_skull",.0075f,.3f,1.3f),
                new Choice("bones_horned_skull_variant",.0075f,.3f,1.3f),new Choice("bones_ribcage",.0075f,.25f,1.4f),
                new Choice("bones_ribcage_skull",.0072f,.22f,1.5f),new Choice("bones_ribcage_skull_variant",.007f,.22f,1.5f),
                new Choice("bones_ribcage_variant",.0075f,.25f,1.4f),
                new Choice("special_bush_a_r3c3",.0038f,.45f,1,"scorch"),new Choice("special_bush_b_r1c1",.0038f,.4f,1,"scorch"),
                new Choice("stump",.0055f,.4f,1.3f,"bleach"),new Choice("log",.0055f,.35f,1.7f,"bleach"),
                new Choice("terrain_rock_slab",.0012f,.8f,1.7f,"sandrock"),new Choice("stepstone_2",.0058f,.5f,.9f,"sandrock"),
                new Choice("stepstone_5",.008f,.4f,.6f,"sandrock")
            },
            new Choice[]{
                new Choice("mushroom_blue",.0078f,1.3f,1.4f),new Choice("mushrooms_pink_cluster",.0075f,1.1f,1.4f),
                new Choice("mushrooms_purple_orange_cluster",.0078f,1.1f,1.5f),
                new Choice("mushroom_group_left",.0023f,.45f,1.4f,"blueCap"),new Choice("mushroom_group_right",.0025f,.4f,1,"purpCap"),
                new Choice("crystals_purple",.0062f,.3f,1),new Choice("special_bush_a_r3c3",.0038f,.4f,1,"violet"),
                new Choice("stump",.0055f,.3f,1.3f,"violetWood"),new Choice("terrain_rock_slab",.0011f,.35f,1.6f,"violetRock"),
                new Choice("stepstone_2",.0058f,.3f,.9f,"violetRock")
            },
            new Choice[]{
                new Choice("crystals_amber_blue",.0072f,1.2f,1.2f),new Choice("crystals_purple",.0068f,1.2f,1.1f),
                new Choice("crystals_turquoise_purple",.0068f,1.2f,1.2f),new Choice("terrain_rock_slab",.0012f,1.1f,1.7f,"cave"),
                new Choice("stepstone_2",.0058f,.8f,.9f,"cave"),new Choice("stepstone_4",.0045f,.8f,.9f,"cave"),
                new Choice("stepstone_5",.008f,.6f,.6f,"cave"),new Choice("stump",.0055f,.25f,1.3f,"cave"),
                new Choice("mushroom_group_left",.0021f,.35f,1.3f,"caveCap")
            }
        };
        static readonly SceneItem[][][] Poi={
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("item_vine_crate",0,0,.0056f),new SceneItem("item_coin",-.9f,.8f,.0036f),
                    new SceneItem("item_coin",-.3f,1.1f,.0036f),new SceneItem("item_coin",.4f,.9f,.0036f),
                    new SceneItem("log",1.9f,-.5f,.0055f),new SceneItem("item_apple",-1.6f,.4f,.004f)},
                new SceneItem[]{new SceneItem("item_potion_health",0,0,.0027f),new SceneItem("stump",-1.3f,.2f,.0055f),new SceneItem("item_apple",.9f,.5f,.004f)}
            },
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("snow_ice_rocks",0,0,.0085f),new SceneItem("item_flame_gem",0,-.4f,.0048f),
                    new SceneItem("snow_ice_spires",2.2f,.6f,.009f),new SceneItem("snow_bush",-2f,.7f,.0075f)},
                new SceneItem[]{new SceneItem("item_vine_crate",0,0,.0056f,"frost"),new SceneItem("item_coin",-.9f,.9f,.0036f),
                    new SceneItem("item_coin",.6f,1f,.0036f),new SceneItem("snow_bush",2f,.3f,.0075f)}
            },
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("bones_ribcage_skull",0,0,.0072f),new SceneItem("item_vine_crate",2.2f,.4f,.0056f,"bleach"),
                    new SceneItem("item_potion_health",-1.8f,.5f,.0027f),new SceneItem("item_coin",.3f,1.3f,.0036f)},
                new SceneItem[]{new SceneItem("bones_horned_skull",0,0,.0075f),new SceneItem("cactus_tall_branching",2.2f,-.2f,.0095f),
                    new SceneItem("item_coin",-.8f,.9f,.0036f),new SceneItem("item_coin",-.2f,1.2f,.0036f),new SceneItem("item_coin",.5f,1f,.0036f)}
            },
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("mushrooms_pink_cluster",-2.4f,-.5f,.0075f),new SceneItem("creature_mushroom",0,0,.0045f),
                    new SceneItem("creature_mushroom",2.3f,.7f,.0045f),new SceneItem("item_flame_gem",.8f,1.4f,.0048f)},
                new SceneItem[]{new SceneItem("mushroom_blue",2.4f,.1f,.0078f),new SceneItem("creature_mushroom",0,0,.0045f),
                    new SceneItem("item_potion_health",-1.3f,.9f,.0027f)}
            },
            new SceneItem[][]{
                new SceneItem[]{new SceneItem("crystals_amber_blue",-2.2f,-.1f,.0072f),new SceneItem("item_vine_crate",0,0,.0056f,"cave"),
                    new SceneItem("item_coin",-.9f,.9f,.0036f),new SceneItem("item_flame_gem",1.5f,.6f,.0048f),
                    new SceneItem("crystals_purple",2.7f,-.2f,.0068f)}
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

        public MapCameraRig rig;
        public PlayerController player;
        public Transform propsRoot;
        public PropType[] propTypes;
        public Sprite[] propSprites;
        public int seed=1;
        public int placedCount { get; private set; }

        readonly Dictionary<string,PropType> typeById=new Dictionary<string,PropType>();
        readonly Dictionary<string,Sprite> spriteById=new Dictionary<string,Sprite>();
        readonly Dictionary<string,int> used=new Dictionary<string,int>();
        readonly Dictionary<long,List<Placement>> spatial=new Dictionary<long,List<Placement>>();
        readonly List<Placement> placements=new List<Placement>();
        readonly List<Transform> spawned=new List<Transform>();
        readonly double[] biomeWeights=new double[BiomeWorld.NB];
        bool initialized;

        public void Initialize(MapCameraRig cameraRig,PlayerController playerController,Transform root,PropType[] types,Sprite[] sprites)
        {
            rig=cameraRig;player=playerController;propsRoot=root;propTypes=types;propSprites=sprites;
            typeById.Clear();spriteById.Clear();
            if(types!=null)foreach(var t in types)if(t!=null)typeById[t.id]=t;
            if(types!=null&&sprites!=null)for(int i=0;i<Math.Min(types.Length,sprites.Length);i++)
                if(types[i]!=null&&sprites[i]!=null)spriteById[types[i].id]=sprites[i];
            initialized=rig!=null&&player!=null&&propsRoot!=null&&typeById.Count>0;
        }

        public int ScatterAgain()
        {
            if(!initialized||!ForestGround.IsReady)return 0;
            seed=unchecked(seed+1);
            ClearScatter();
            int count=BuildWorldProps();
            placedCount=count;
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
            spawned.Clear();placements.Clear();spatial.Clear();used.Clear();placedCount=0;
            if(rig!=null)rig.ResetPropsToBakedLayout();
        }

        int BuildWorldProps()
        {
            int seedBits=unchecked((int)(unchecked((uint)(BiomeWorld.Seed+5))*2654435761u) ^ (int)(unchecked((uint)seed)*40503u));
            var random=new RandomStream(seedBits);
            var camps=new List<Vector2>();
            for(int biome=0;biome<BiomeWorld.NB;biome++)
            {
                var scenes=Poi[biome];int made=0;
                for(int attempt=0;attempt<400&&made<7;attempt++)
                {
                    float x=Origin+8f+random.Next()*(MapSize-16f),z=Origin+8f+random.Next()*(MapSize-16f);
                    int scene=Mathf.Min(scenes.Length-1,(int)(random.Next()*scenes.Length));
                    if(BiomeWorld.BiomeW(x,z,biome)<.8||Blocked(x,z))continue;
                    bool far=true;
                    for(int i=0;i<camps.Count;i++)if(Vector2.Distance(camps[i],new Vector2(x,z))<36f){far=false;break;}
                    if(!far)continue;
                    camps.Add(new Vector2(x,z));made++;
                    foreach(var item in scenes[scene])
                        Place(item.VariantId,item.id,x+item.dx,z+item.dz,item.k*(Cutouts.Contains(item.id)?CutoutScale:1f),.6f);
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

                int pick=0;float accum=0;
                for(int b=0;b<BiomeWorld.NB;b++){accum+=(float)biomeWeights[b];if(site.c<=accum){pick=b;break;}}
                var choices=Tables[pick];float total=0;
                var localCounts=new Dictionary<string,int>();
                Near(site.x,site.z,16,p=>{if(Distance(site.x,site.z,p.x,p.z)<16){int n;localCounts.TryGetValue(p.id,out n);localCounts[p.id]=n+1;}});
                var weights=new float[choices.Length];
                for(int i=0;i<choices.Length;i++)
                {
                    var ch=choices[i];int cap=(Caps.ContainsKey(ch.id)?Caps[ch.id]:20)*9,already;
                    used.TryGetValue(ch.id,out already);
                    int local;localCounts.TryGetValue(ch.VariantId,out local);
                    float weight=already>=cap?0:ch.weight*(1f-.6f*already/cap)/(1f+2.2f*local);
                    if(ch.id.StartsWith("tree_",StringComparison.Ordinal)&&
                       (Distance(site.x,site.z,(float)player.Position.x,(float)player.Position.y)<7||
                        Distance(site.x,site.z,ShowX,ShowZ)<ShowRadius+6||TreeTouchesPath(site.x,site.z)))weight=0;
                    weights[i]=weight;total+=weight;
                }
                if(total<=0)continue;
                float q=site.b*total;Choice chosen=choices[0];
                for(int i=0;i<choices.Length;i++){q-=weights[i];if(q<=0){chosen=choices[i];break;}}
                bool ok=true;
                Near(site.x,site.z,3.5f,p=>{
                    float dx=p.x-site.x,dz=(p.z-site.z)*1.3f;
                    if(Mathf.Sqrt(dx*dx+dz*dz)<(p.radius>0?p.radius:1f)+chosen.radius+.9f)ok=false;
                });
                if(!ok)continue;
                Place(chosen.VariantId,chosen.id,site.x,site.z,chosen.k*(Cutouts.Contains(chosen.id)?CutoutScale:1f),chosen.radius*(Cutouts.Contains(chosen.id)?1.3f:1f));
            }

            int rendered=0;
            foreach(var p in placements)if(InstantiatePlacement(p))rendered++;
            return rendered;
        }

        bool Blocked(float x,float z)
        {
            if(Distance(x,z,(float)player.Position.x,(float)player.Position.y)<2.5f)return true;
            if(Distance(x,z,ShowX,ShowZ)<ShowRadius+2.5f)return true;
            double soil,path,forest;ForestGround.VegetationSample(x,z,out soil,out path,out forest);
            return path>.12||soil>.25||BiomeWorld.BiomeW(x,z,BiomeWorld.Ice)>.12;
        }

        bool TreeTouchesPath(float x,float z)
        {return PathAt(x+1.7f,z)>.1||PathAt(x-1.7f,z)>.1||PathAt(x,z+1.3f)>.1||PathAt(x,z-1.3f)>.1;}

        double PathAt(float x,float z)
        {double soil,path,forest;ForestGround.VegetationSample(x,z,out soil,out path,out forest);return path;}

        static float Distance(float x,float z,float px,float pz)
        {float dx=x-px,dz=z-pz;return Mathf.Sqrt(dx*dx+dz*dz);}

        static long CellKey(int x,int z){return ((long)x<<32)^(uint)z;}

        void Add(Placement p)
        {
            placements.Add(p);
            int i=Mathf.FloorToInt((p.x-Origin)/GridCell),j=Mathf.FloorToInt((p.z-Origin)/GridCell);
            long key=CellKey(i,j);List<Placement> list;
            if(!spatial.TryGetValue(key,out list)){list=new List<Placement>();spatial.Add(key,list);}
            list.Add(p);
        }

        void Near(float x,float z,float radius,Action<Placement> action)
        {
            int i0=Mathf.FloorToInt((x-radius-Origin)/GridCell),i1=Mathf.FloorToInt((x+radius-Origin)/GridCell);
            int j0=Mathf.FloorToInt((z-radius-Origin)/GridCell),j1=Mathf.FloorToInt((z+radius-Origin)/GridCell);
            for(int j=j0;j<=j1;j++)for(int i=i0;i<=i1;i++)
            {
                List<Placement> list;
                if(spatial.TryGetValue(CellKey(i,j),out list))for(int n=0;n<list.Count;n++)action(list[n]);
            }
        }

        void Place(string id,string baseId,float x,float z,float k,float radius)
        {
            if(!typeById.ContainsKey(id)||!spriteById.ContainsKey(id))return;
            Add(new Placement{id=id,baseId=baseId,x=x,z=z,k=k,radius=radius});
            int count;used.TryGetValue(baseId,out count);used[baseId]=count+1;
        }

        bool InstantiatePlacement(Placement p)
        {
            Sprite sprite;PropType type;
            if(!spriteById.TryGetValue(p.id,out sprite)||sprite==null||!typeById.TryGetValue(p.id,out type))return false;
            var go=new GameObject(p.id);go.transform.SetParent(propsRoot,false);
            go.transform.position=new Vector3(p.x,GroundElevation.YAt(p.x,p.z,true),p.z);
            go.transform.rotation=Quaternion.Euler(rig.pitch,0,0);
            float scale=p.k*100f;go.transform.localScale=new Vector3(scale,scale,1);
            var sr=go.AddComponent<SpriteRenderer>();sr.sprite=sprite;
            sr.sortingOrder=Mathf.RoundToInt(-p.z*50f);
            rig.RegisterPropScale(go.transform);spawned.Add(go.transform);
            return true;
        }
    }
}
