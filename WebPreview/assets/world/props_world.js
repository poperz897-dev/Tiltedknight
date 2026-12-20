// ======== WORLD PROPS (v12) ========
// Spreads your existing sprites over the whole map, biome by biome. The old "scatter in the current view" is replaced by a world-fixed layout:
//  * a jittered grid of candidate sites, thinned by a low-frequency "thicket" noise (so there are open meadows AND clumps, never an even carpet)
//  * every type is penalised by how many of the same type are already nearby, so the same asset does not loom around one area
//  * minimum spacing between props (each type has its own footprint radius)
//  * biome variants of your art are made at load time by recolouring (frosted bushes, bleached desert wood, blue/purple mushroom groups, dark cave rocks ...)
// Edit WP_TABLE to change what grows where. Weights are relative, k = tiles per picture pixel (same meaning as SHOWLIST in index.html), r = footprint radius in tiles.

const WP={seed:1,density:{0:.7,1:1,2:1,3:1,4:.9},locked:true};          // density = chance a candidate site gets a prop, per biome (forest is lower: it already has painted grass and shrubs)
// ---- recolour recipes: [blend mode, colour, alpha]; the silhouette of the original sprite is always kept ----
const WP_TINT={
  frost:  [['saturation','#808080',.45],['color','#a9d2f4',.62],['screen','#ffffff',.26]],
  frostRock:[['color','#c8e2fa',.75],['screen','#ffffff',.22]],
  scorch: [['color','#c9a14c',.82],['screen','#ffe3a0',.1]],
  bleach: [['saturation','#808080',.7],['screen','#fff1d2',.36]],
  sandrock:[['color','#d98c52',.72],['screen','#ffd9a0',.08]],
  blueCap:[['hue','#4a78ff',1],['screen','#9ab4ff',.08]],
  purpCap:[['hue','#a456ec',1],['screen','#d2a0ff',.08]],
  violet: [['color','#7c5ee0',.72],['screen','#a890ff',.12]],
  violetWood:[['color','#6a4cc0',.55],['multiply','#c8b8ff',1]],
  violetRock:[['color','#8466d8',.66],['screen','#b8a4ff',.1]],
  cave:   [['color','#4b5a8c',.62],['multiply','#9aa0c8',1]],
  caveCap:[['hue','#2fb8c8',1],['multiply','#8890b8',1]]};
// ---- your cutout pack (assets/world/cutouts): registered as props at load. ay = where the ground contact sits (0 top .. 1 bottom), fx/fz = footprint for depth sorting ----
const WP_CUTOUTS=[
  ['cactus_tall_branching',.93,.26,.14],['cactus_round_flowering',.9,.34,.2],['cactus_prickly_pear',.9,.34,.2],
  ['bones_horned_skull',.8,.4,.26],['bones_horned_skull_variant',.8,.4,.26],['bones_ribcage',.78,.42,.24],['bones_ribcage_skull',.8,.42,.26],['bones_ribcage_skull_variant',.8,.42,.26],['bones_ribcage_variant',.78,.42,.24],
  ['snow_bush',.9,.38,.22],['snow_ice_rocks',.86,.4,.24],['snow_ice_spires',.9,.34,.2],
  ['mushroom_blue',.9,.3,.18],['mushrooms_pink_cluster',.9,.3,.18],['mushrooms_purple_orange_cluster',.9,.3,.18],
  ['crystals_amber_blue',.88,.34,.2],['crystals_purple',.88,.32,.18],['crystals_turquoise_purple',.88,.34,.2]];
// ---- forest trees (assets/world/cutouts/tree_a.png, tree_b.png). Their own size, kept out of the WP_CUT_SCALE boost. ----
const WP_TREES=[['tree_a',.965,.1,.06],['tree_b',.965,.1,.06]];
const WP_TREE_K=.0064;                     // tiles per picture pixel: a tree is about 3 tiles wide
// biome -> list of [sprite, tint recipe or null, k, weight, footprint radius]   (k = tiles per picture pixel)
const WP_TABLE={
  0:[['tree_a',null,WP_TREE_K,2,2.3],['tree_b',null,WP_TREE_K,2,2.3],
     ['stump',null,.0055,1,1.3],['log',null,.0055,.8,1.7],['hollow',null,.0055,.45,1.4],
     ['berry_bush_small',null,.0075,1,1.4],['berry_bush_small_mirror',null,.0075,1,1.4],['berry_bush_double',null,.0075,.55,1.9],['berry_bush_double_mirror',null,.0075,.55,1.9],
     ['special_bush_a_r3c3',null,.0038,.9,1],['special_bush_a_r4c4',null,.0038,.8,1],['special_bush_b_r1c1',null,.0038,.8,1],['special_bush_b_r2c1',null,.0038,.7,1],['special_bush_a_r2c4',null,.0038,.6,1],['special_bush_a_r3c1',null,.0038,.6,1],
     ['mushroom_group_left',null,.0021,.45,1.3],['mushroom_group_right',null,.0023,.4,1],
     ['stepstone_2',null,.0058,.3,.9],['stepstone_4',null,.0045,.3,.9],['terrain_rock_slab',null,.0011,.35,1.6]],
  1:[['snow_bush',null,.0075,1.3,1.1],['snow_ice_rocks',null,.0085,1.2,1.6],['snow_ice_spires',null,.009,1.1,1.1],
     ['special_bush_a_r3c3','frost',.0038,.3,1],['special_bush_b_r1c1','frost',.0038,.25,1],['stump','frost',.0055,.35,1.3],['log','frost',.0055,.3,1.7],
     ['terrain_rock_slab','frostRock',.0012,.5,1.7],['stepstone_2','frostRock',.0058,.4,.9],['stepstone_5','frostRock',.008,.3,.6]],
  2:[['cactus_tall_branching',null,.0095,1.1,.9],['cactus_round_flowering',null,.008,.8,1],['cactus_prickly_pear',null,.0085,.9,1.1],
     ['bones_horned_skull',null,.0075,.3,1.3],['bones_horned_skull_variant',null,.0075,.3,1.3],['bones_ribcage',null,.0075,.25,1.4],['bones_ribcage_skull',null,.0072,.22,1.5],['bones_ribcage_skull_variant',null,.007,.22,1.5],['bones_ribcage_variant',null,.0075,.25,1.4],
     ['special_bush_a_r3c3','scorch',.0038,.45,1],['special_bush_b_r1c1','scorch',.0038,.4,1],['stump','bleach',.0055,.4,1.3],['log','bleach',.0055,.35,1.7],
     ['terrain_rock_slab','sandrock',.0012,.8,1.7],['stepstone_2','sandrock',.0058,.5,.9],['stepstone_5','sandrock',.008,.4,.6]],
  3:[['mushroom_blue',null,.0078,1.3,1.4],['mushrooms_pink_cluster',null,.0075,1.1,1.4],['mushrooms_purple_orange_cluster',null,.0078,1.1,1.5],
     ['mushroom_group_left','blueCap',.0023,.45,1.4],['mushroom_group_right','purpCap',.0025,.4,1],['crystals_purple',null,.0062,.3,1],
     ['special_bush_a_r3c3','violet',.0038,.4,1],['stump','violetWood',.0055,.3,1.3],['terrain_rock_slab','violetRock',.0011,.35,1.6],['stepstone_2','violetRock',.0058,.3,.9]],
  4:[['crystals_amber_blue',null,.0072,1.2,1.2],['crystals_purple',null,.0068,1.2,1.1],['crystals_turquoise_purple',null,.0068,1.2,1.2],
     ['terrain_rock_slab','cave',.0012,1.1,1.7],['stepstone_2','cave',.0058,.8,.9],['stepstone_4','cave',.0045,.8,.9],['stepstone_5','cave',.008,.6,.6],
     ['stump','cave',.0055,.25,1.3],['mushroom_group_left','caveCap',.0021,.35,1.3]]};
// small hand-placed scenes (one "camp" per spot): [sprite, dx, dz, k, tint]
const WP_POI={
  0:[[['item_vine_crate',0,0,.0056],['item_coin',-.9,.8,.0036],['item_coin',-.3,1.1,.0036],['item_coin',.4,.9,.0036],['log',1.9,-.5,.0055],['item_apple',-1.6,.4,.004]],
     [['item_potion_health',0,0,.0027],['stump',-1.3,.2,.0055],['item_apple',.9,.5,.004]]],
  1:[[['snow_ice_rocks',0,0,.0085],['item_flame_gem',0,-.4,.0048],['snow_ice_spires',2.2,.6,.009],['snow_bush',-2,.7,.0075]],
     [['item_vine_crate',0,0,.0056,'frost'],['item_coin',-.9,.9,.0036],['item_coin',.6,1,.0036],['snow_bush',2,.3,.0075]]],
  2:[[['bones_ribcage_skull',0,0,.0072],['item_vine_crate',2.2,.4,.0056,'bleach'],['item_potion_health',-1.8,.5,.0027],['item_coin',.3,1.3,.0036]],
     [['bones_horned_skull',0,0,.0075],['cactus_tall_branching',2.2,-.2,.0095],['item_coin',-.8,.9,.0036],['item_coin',-.2,1.2,.0036],['item_coin',.5,1,.0036]]],
  3:[[['mushrooms_pink_cluster',-2.4,-.5,.0075],['creature_mushroom',0,0,.0045],['creature_mushroom',2.3,.7,.0045],['item_flame_gem',.8,1.4,.0048]],
     [['mushroom_blue',2.4,.1,.0078],['creature_mushroom',0,0,.0045],['item_potion_health',-1.3,.9,.0027]]],
  4:[[['crystals_amber_blue',-2.2,-.1,.0072],['item_vine_crate',0,0,.0056,'cave'],['item_coin',-.9,.9,.0036],['item_flame_gem',1.5,.6,.0048],['crystals_purple',2.7,-.2,.0068]]]};

const WP_CUT_SCALE=1.45;
// Hard limit on how many of one sprite shape (tinted or not) exist in the whole world. This is what stops any asset from spamming.
const WP_CAP={_:20,tree_a:30,tree_b:30,stepstone_2:16,stepstone_4:14,stepstone_5:14,terrain_rock_slab:20,stump:16,log:12,hollow:8,
  berry_bush_small:14,berry_bush_small_mirror:14,berry_bush_double:9,berry_bush_double_mirror:9,mushroom_group_left:12,mushroom_group_right:12,
  bones_horned_skull:5,bones_horned_skull_variant:5,bones_ribcage:5,bones_ribcage_skull:5,bones_ribcage_skull_variant:5,bones_ribcage_variant:5,   // bones are rare finds
  special_bush_a_r3c3:16,special_bush_b_r1c1:14,special_bush_a_r4c4:10,special_bush_b_r2c1:10,special_bush_a_r2c4:10,special_bush_a_r3c1:10};
const WP_VARIANTS=new Map();            // id -> {base,tint}
const vid=(base,tint)=>tint?base+'__'+tint:base;
function registerWorldVariants(){
  if(!WP.scaled){WP.scaled=1;const C=new Set(WP_CUTOUTS.map(c=>c[0]));            // the cutouts are the landmark objects, so they get a size boost (WP_CUT_SCALE) on top of the k values in the tables
    for(const b in WP_TABLE)for(const r of WP_TABLE[b])if(C.has(r[0])){r[2]*=WP_CUT_SCALE;r[4]*=1.3;}
    for(const b in WP_POI)for(const sc of WP_POI[b])for(const r of sc)if(C.has(r[0]))r[3]*=WP_CUT_SCALE;}
  for(const[id,ay,fx,fz]of WP_TREES)defType(id,'assets/world/cutouts/'+id+'.png',{ay,fx,fz,count:0});
  for(const[id,ay,fx,fz]of WP_CUTOUTS)defType(id,'assets/world/cutouts/'+id+'.png',{ay,fx,fz,count:0});
  const want=new Set();
  for(const b in WP_TABLE)for(const r of WP_TABLE[b])if(r[1])want.add(r[0]+'|'+r[1]);
  for(const b in WP_POI)for(const sc of WP_POI[b])for(const r of sc)if(r[4])want.add(r[0]+'|'+r[4]);
  for(const w of want){const[base,tint]=w.split('|'),id=vid(base,tint);
    if(!PT[base])continue;PT[id]=Object.assign({},PT[base]);PCOUNT[id]=0;PIMG[id]={complete:false,naturalWidth:0,naturalHeight:0};WP_VARIANTS.set(id,{base,tint});}
  let tries=0;const iv=setInterval(()=>{let pending=0;
    for(const[id,v]of WP_VARIANTS){const cur=PIMG[id];if(cur.complete&&cur.naturalWidth)continue;const bi=PIMG[v.base];
      if(!bi||!bi.complete||!bi.naturalWidth){pending++;continue;}
      const c=document.createElement('canvas'),w=bi.naturalWidth,h=bi.naturalHeight;c.width=w;c.height=h;const x=c.getContext('2d');x.drawImage(bi,0,0);
      for(const[mode,col,al]of WP_TINT[v.tint]){x.globalCompositeOperation=mode;x.globalAlpha=al;x.fillStyle=col;x.fillRect(0,0,w,h);}
      x.globalAlpha=1;x.globalCompositeOperation='destination-in';x.drawImage(bi,0,0);x.globalCompositeOperation='source-over';
      c.naturalWidth=w;c.naturalHeight=h;c.complete=true;PIMG[id]=c;
      try{const d=x.getImageData(0,0,w,h).data,a=new Uint8Array(w*h);for(let i=0;i<a.length;i++)a[i]=d[i*4+3];PALPHA[id]=a;}catch(e){}}   // click mask (not possible when the page is opened straight from disk)
    if(!pending||++tries>300)clearInterval(iv);},120);}

function worldProps(){
  const out=[],GC=6,grid=new Map(),gk=(i,j)=>i+','+j,rnd=rng(Math.imul(PG.seed+5,2654435761)^Math.imul(WP.seed,40503));
  const add=p=>{out.push(p);const k=gk(Math.floor((p.x-X0)/GC),Math.floor((p.z-Z0)/GC));let L=grid.get(k);if(!L)grid.set(k,L=[]);L.push(p);};
  const near=(x,z,R,fn)=>{const i0=Math.floor((x-R-X0)/GC),i1=Math.floor((x+R-X0)/GC),j0=Math.floor((z-R-Z0)/GC),j1=Math.floor((z+R-Z0)/GC);
    for(let j=j0;j<=j1;j++)for(let i=i0;i<=i1;i++){const L=grid.get(gk(i,j));if(L)for(const p of L)fn(p);}};
  const blocked=(x,z)=>Math.hypot(x-pl.x,z-pl.z)<2.5||Math.hypot(x-SHOW.x,z-SHOW.z)<SHOW.r+2.5||pathField(x,z)>.12||dirtAt(x,z)>.25||biomeW(x,z,B_ICE)>.12;   // v14: the snow biome has no props at all
  const place=(base,tint,x,z,k,r,fixedNB)=>{const id=vid(base,tint);if(!PT[id])return null;const fw=forestW(x,z);const p={t:id,x,z,k,r,fixed:true,nb:fw<.5};add(p);return p;};
  // 1. scenes ("camps"): a few per biome, spread out; made first so scattered props leave room for them
  const camps=[];
  for(let b=0;b<NB;b++){const scenes=WP_POI[b];if(!scenes)continue;let n=0;
    for(let t=0;t<400&&n<7;t++){const x=X0+8+rnd()*(MAP_W-16),z=Z0+8+rnd()*(MAP_H-16),s=Math.floor(rnd()*scenes.length);
      if(biomeW(x,z,b)<.8||blocked(x,z)||camps.some(c=>Math.hypot(c.x-x,c.z-z)<36))continue;
      camps.push({x,z});n++;for(const[ty,dx,dz,k,tint]of scenes[s])place(ty,tint,x+dx,z+dz,k,.6);}}
  // 2. scatter. Sites are visited in random order, so the per-sprite caps fill evenly across the map instead of from the top-left corner.
  const CELL=4,sites=[],used={};
  for(const o of out)used[o.t.replace(/__.*/,'')]=(used[o.t.replace(/__.*/,'')]||0)+1;
  for(let gz=Z0+1;gz<Z0+MAP_H-1;gz+=CELL)for(let gx=X0+1;gx<X0+MAP_W-1;gx+=CELL)sites.push([gx+rnd()*CELL,gz+rnd()*CELL,rnd(),rnd(),rnd()]);
  for(let i=sites.length-1;i>0;i--){const j=Math.floor(rnd()*(i+1)),t=sites[i];sites[i]=sites[j];sites[j]=t;}
  const isTree=n=>n.charCodeAt(0)===116&&n.startsWith('tree_');
  for(const[x,z,rA,rB,rC]of sites){
    biomeMix(x,z);let pick=0,acc=0,dens=0;for(let i=0;i<NB;i++){dens+=_BW[i]*WP.density[i];}
    for(let i=0;i<NB;i++){acc+=_BW[i];if(rC<=acc){pick=i;break;}}
    const cl=vnoise(x*.055+3,z*.055-9,PG.seed+420)*.65+vnoise(x*.16,z*.16,PG.seed+421)*.35;        // thicket noise
    if(rA>dens*(.15+1.7*sstep(.35,.7,cl)))continue;
    if(blocked(x,z))continue;
    const T=WP_TABLE[pick];let tw=0;const ws=[];
    const cnt={};near(x,z,16,p=>{if(Math.hypot(p.x-x,p.z-z)<16)cnt[p.t]=(cnt[p.t]||0)+1;});
    for(const r of T){const cap=(WP_CAP[r[0]]||WP_CAP._)*9,u=used[r[0]]||0;
      let w=u>=cap?0:r[3]*(1-.6*u/cap)/(1+2.2*(cnt[vid(r[0],r[1])]||0));                              // nothing past its cap; the more of this type nearby (or already placed), the less likely it is again
      if(isTree(r[0])&&(Math.hypot(x-pl.x,z-pl.z)<7||Math.hypot(x-SHOW.x,z-SHOW.z)<SHOW.r+6||[[1.7,0],[-1.7,0],[0,1.3],[0,-1.3]].some(d=>pathField(x+d[0],z+d[1])>.1)))w=0;   // trees keep off the spawn, the clearing and the paths
      ws.push(w);tw+=w;}
    if(tw<=0)continue;
    let q=rB*tw,ch=T[0];for(let i=0;i<T.length;i++){q-=ws[i];if(q<=0){ch=T[i];break;}}
    let ok=true;near(x,z,3.5,p=>{if(Math.hypot(p.x-x,(p.z-z)*1.3)<(p.r||1)+ch[4]+.9)ok=false;});if(!ok)continue;
    place(ch[0],ch[1],x,z,ch[2],ch[4]);used[ch[0]]=(used[ch[0]]||0)+1;}
  return out;}
