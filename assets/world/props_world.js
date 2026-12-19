// ======== WORLD PROPS (v12) ========
// Spreads your existing sprites over the whole map, biome by biome. The old "scatter in the current view" is replaced by a world-fixed layout:
//  * a jittered grid of candidate sites, thinned by a low-frequency "thicket" noise (so there are open meadows AND clumps, never an even carpet)
//  * every type is penalised by how many of the same type are already nearby, so the same asset does not loom around one area
//  * minimum spacing between props (each type has its own footprint radius)
//  * biome variants of your art are made at load time by recolouring (frosted bushes, bleached desert wood, blue/purple mushroom groups, dark cave rocks ...)
// Edit WP_TABLE to change what grows where. Weights are relative, k = tiles per picture pixel (same meaning as SHOWLIST in index.html), r = footprint radius in tiles.

const WP={seed:1,density:{0:.5,1:.5,2:.5,3:.62,4:.4},locked:true};          // density = chance a candidate site gets a prop, per biome (forest is lower: it already has painted grass and shrubs)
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
// biome -> list of [base sprite, tint recipe or null, k, weight, footprint radius]
const WP_TABLE={
  0:[['stump',null,.0055,1,1.3],['log',null,.0055,.8,1.7],['hollow',null,.0055,.45,1.4],
     ['berry_bush_small',null,.0075,1,1.4],['berry_bush_small_mirror',null,.0075,1,1.4],['berry_bush_double',null,.0075,.55,1.9],['berry_bush_double_mirror',null,.0075,.55,1.9],
     ['special_bush_a_r3c3',null,.0038,.9,1],['special_bush_a_r4c4',null,.0038,.8,1],['special_bush_b_r1c1',null,.0038,.8,1],['special_bush_b_r2c1',null,.0038,.7,1],['special_bush_a_r2c4',null,.0038,.6,1],['special_bush_a_r3c1',null,.0038,.6,1],
     ['mushroom_group_left',null,.0021,.45,1.3],['mushroom_group_right',null,.0023,.4,1],
     ['stepstone_2',null,.0058,.3,.9],['stepstone_4',null,.0045,.3,.9],['terrain_rock_slab',null,.0011,.35,1.6]],
  1:[['special_bush_a_r3c3','frost',.0038,1,1],['special_bush_b_r1c1','frost',.0038,.9,1],['special_bush_a_r3c1','frost',.0038,.7,1],['special_bush_b_r2c1','frost',.0038,.7,1],
     ['stump','frost',.0055,.7,1.3],['log','frost',.0055,.55,1.7],['berry_bush_small','frost',.0075,.6,1.4],
     ['terrain_rock_slab','frostRock',.0012,1.4,1.7],['stepstone_2','frostRock',.0058,.7,.9],['stepstone_4','frostRock',.0045,.7,.9],['stepstone_5','frostRock',.008,.5,.6],['hollow','frost',.0055,.25,1.4]],
  2:[['special_bush_a_r3c3','scorch',.0038,1,1],['special_bush_b_r1c1','scorch',.0038,.8,1],['special_bush_a_r4c4','scorch',.0038,.8,1],['special_bush_a_r3c1','scorch',.0038,.6,1],
     ['stump','bleach',.0055,.8,1.3],['log','bleach',.0055,.7,1.7],['hollow','bleach',.0055,.35,1.4],
     ['terrain_rock_slab','sandrock',.0012,1.3,1.7],['stepstone_2','sandrock',.0058,.7,.9],['stepstone_4','sandrock',.0045,.6,.9],['stepstone_5','sandrock',.008,.5,.6]],
  3:[['mushroom_group_left','blueCap',.0023,1.2,1.4],['mushroom_group_right','blueCap',.0025,1,1],['mushroom_group_left','purpCap',.0023,.9,1.4],['mushroom_group_right','purpCap',.0025,.8,1],
     ['special_bush_a_r3c3','violet',.0038,.8,1],['special_bush_b_r1c1','violet',.0038,.7,1],['special_bush_a_r4c4','violet',.0038,.6,1],
     ['stump','violetWood',.0055,.5,1.3],['log','violetWood',.0055,.45,1.7],['berry_bush_small','violet',.0075,.35,1.4],
     ['terrain_rock_slab','violetRock',.0011,.55,1.6],['stepstone_2','violetRock',.0058,.45,.9]],
  4:[['terrain_rock_slab','cave',.0012,1.3,1.7],['stepstone_2','cave',.0058,.8,.9],['stepstone_4','cave',.0045,.8,.9],['stepstone_5','cave',.008,.6,.6],
     ['stump','cave',.0055,.3,1.3],['mushroom_group_left','caveCap',.0021,.4,1.3],['special_bush_a_r3c1','cave',.0038,.4,1]]};
// small hand-placed scenes (one "camp" per spot): [type, dx, dz, k, tint]
const WP_POI={
  0:[[['item_vine_crate',0,0,.0056],['item_coin',-.9,.8,.0036],['item_coin',-.3,1.1,.0036],['item_coin',.4,.9,.0036],['log',1.9,-.5,.0055],['item_apple',-1.6,.4,.004]],
     [['item_potion_health',0,0,.0027],['stump',-1.3,.2,.0055],['item_apple',.9,.5,.004]]],
  1:[[['terrain_rock_slab',0,0,.0013,'frostRock'],['item_flame_gem',0,-.35,.0048],['stepstone_2',-2,.8,.0058,'frostRock'],['stepstone_4',2.1,.6,.0045,'frostRock']],
     [['item_vine_crate',0,0,.0056,'frost'],['item_coin',-.9,.9,.0036],['item_coin',.6,1,.0036]]],
  2:[[['item_vine_crate',0,0,.0056,'bleach'],['item_potion_health',1.4,.3,.0027],['terrain_rock_slab',-1.8,.4,.0011,'sandrock'],['item_coin',-.3,1,.0036]],
     [['log',0,0,.0055,'bleach'],['item_coin',-.8,.8,.0036],['item_coin',-.2,1.1,.0036],['item_coin',.5,.9,.0036]]],
  3:[[['creature_mushroom',0,0,.0045],['creature_mushroom',2.3,.7,.0045],['mushroom_group_left',-2.6,-.6,.0023,'blueCap'],['item_flame_gem',.8,1.3,.0048]],
     [['creature_mushroom',0,0,.0045],['mushroom_group_right',1.9,.1,.0025,'purpCap'],['item_potion_health',-1.2,.9,.0027]]],
  4:[[['item_vine_crate',0,0,.0056,'cave'],['item_coin',-.9,.8,.0036],['item_flame_gem',1.5,.5,.0048],['terrain_rock_slab',-2.3,.2,.0011,'cave']]]};

const WP_VARIANTS=new Map();            // id -> {base,tint}
const vid=(base,tint)=>tint?base+'__'+tint:base;
function registerWorldVariants(){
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
  const blocked=(x,z)=>Math.hypot(x-pl.x,z-pl.z)<2.5||Math.hypot(x-SHOW.x,z-SHOW.z)<SHOW.r+2.5||pathField(x,z)>.12||dirtAt(x,z)>.25;
  const place=(base,tint,x,z,k,r,fixedNB)=>{const id=vid(base,tint);if(!PT[id])return null;const fw=forestW(x,z);const p={t:id,x,z,k,r,fixed:true,nb:fw<.5};add(p);return p;};
  // 1. scenes ("camps"): a few per biome, spread out; made first so scattered props leave room for them
  const camps=[];
  for(let b=0;b<NB;b++){const scenes=WP_POI[b];if(!scenes)continue;let n=0;
    for(let t=0;t<400&&n<(b===0?3:3);t++){const x=X0+8+rnd()*(MAP_W-16),z=Z0+8+rnd()*(MAP_H-16),s=Math.floor(rnd()*scenes.length);
      if(biomeW(x,z,b)<.8||blocked(x,z)||camps.some(c=>Math.hypot(c.x-x,c.z-z)<36))continue;
      camps.push({x,z});n++;for(const[ty,dx,dz,k,tint]of scenes[s])place(ty,tint,x+dx,z+dz,k,.6);}}
  // 2. scatter
  const CELL=4;
  for(let gz=Z0+1;gz<Z0+MAP_H-1;gz+=CELL)for(let gx=X0+1;gx<X0+MAP_W-1;gx+=CELL){
    const x=gx+rnd()*CELL,z=gz+rnd()*CELL,rA=rnd(),rB=rnd(),rC=rnd();
    biomeMix(x,z);let pick=0,acc=0,dens=0;for(let i=0;i<NB;i++){dens+=_BW[i]*WP.density[i];}
    for(let i=0;i<NB;i++){acc+=_BW[i];if(rC<=acc){pick=i;break;}}
    const cl=vnoise(x*.055+3,z*.055-9,PG.seed+420)*.65+vnoise(x*.16,z*.16,PG.seed+421)*.35;        // thicket noise
    if(rA>dens*(.15+1.7*sstep(.35,.7,cl)))continue;
    if(blocked(x,z))continue;
    const T=WP_TABLE[pick];let tw=0;const ws=[];
    const cnt={};near(x,z,16,p=>{if(Math.hypot(p.x-x,p.z-z)<16)cnt[p.t]=(cnt[p.t]||0)+1;});
    for(const r of T){const w=r[3]/(1+2.2*(cnt[vid(r[0],r[1])]||0));ws.push(w);tw+=w;}   // the more of this type nearby, the less likely it is again
    let q=rB*tw,ch=T[0];for(let i=0;i<T.length;i++){q-=ws[i];if(q<=0){ch=T[i];break;}}
    let ok=true;near(x,z,3.5,p=>{if(Math.hypot(p.x-x,(p.z-z)*1.3)<(p.r||1)+ch[4]+.9)ok=false;});if(!ok)continue;
    place(ch[0],ch[1],x,z,ch[2],ch[4]);}
  return out;}
