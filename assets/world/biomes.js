// ======== WORLD / BIOMES (v12) ========
// The map is 192 x 192 tiles. The forest (with your dirt clearing + berry grove) is the hub around spawn; the other biomes grow out of it:
//     north = ICE        east = DESERT        west = MUSHROOM (blue / purple)        south = UNDERGROUND (teaser)
// Everything here is a pure function of world position + PG.seed, so chunks join without seams and the same seed gives the same world.
// This file is loaded BEFORE the main script: it only calls things from index.html (vnoise, mixc, sstep, PG, ...) inside functions, never at load time.
//
// To tune the layout: BIO_CEN (where each biome is centred) and BIO_SCALE (how big it is; smaller = bigger area), BIO_BLEND (soft-border width).
// To add a biome later: add a row to BIOMES, BIO_CEN, BIO_SCALE, a colour function in BIO_COL, and (optionally) decor painters in BIO_DECOR.

const BIOMES=[
  {id:'forest',   name:'Green Forest'},
  {id:'ice',      name:'Frozen Tundra'},
  {id:'desert',   name:'Sun-baked Desert'},
  {id:'mushroom', name:'Glowcap Hollow'},
  {id:'cave',     name:'Underground (coming soon)'}];
const B_FOREST=0,B_ICE=1,B_DESERT=2,B_MUSH=3,B_CAVE=4,NB=5;
const BIO_CEN  =[[2,-6],[0,-96],[96,0],[-96,0],[0,96]];     // forest sits on spawn; the others are centred just past the map edge so each gets a big, irregular slice
const BIO_SCALE=[.86,1,1,1,1];                              // forest distance is multiplied by this, so it wins a bigger area (about 50 tiles each way from spawn)
const BIO_BLEND=9;                                          // tiles over which two biomes fade into each other (the border is also warped by noise)
const _BW=new Float32Array(NB);
let pgFrame=0;

function biomeMix(wx,wz){               // fills _BW with the weight of each biome here (sums to 1); returns the strongest
  const s=PG.seed+900,
    qx=wx+(vnoise(wx*.045+3.1,wz*.045-8.2,s)-.5)*26+(vnoise(wx*.13-2,wz*.13+6,s+1)-.5)*7,
    qz=wz+(vnoise(wx*.045-9.4,wz*.045+1.7,s+2)-.5)*26+(vnoise(wx*.13+4,wz*.13-1,s+3)-.5)*7;
  let dm=1e9,best=0;const d=[0,0,0,0,0];
  for(let i=0;i<NB;i++){const dd=Math.hypot(qx-BIO_CEN[i][0],qz-BIO_CEN[i][1])*BIO_SCALE[i];d[i]=dd;if(dd<dm){dm=dd;best=i;}}
  let sum=0;for(let i=0;i<NB;i++){const w=1-sstep(0,BIO_BLEND,d[i]-dm);_BW[i]=w;sum+=w;}
  for(let i=0;i<NB;i++)_BW[i]/=sum;
  return best;}
const forestW=(wx,wz)=>{biomeMix(wx,wz);return _BW[B_FOREST];};
function biomeAt(wx,wz){return biomeMix(wx,wz);}
function biomeW(wx,wz,i){biomeMix(wx,wz);return _BW[i];}

// ---- ground colours (each returns [r,g,b]) ----
function iceSheetAt(wx,wz){const s=PG.seed+500;return sstep(.5,.62,.62*vnoise(wx*.04,wz*.04,s)+.38*vnoise(wx*.11+5,wz*.11-3,s+1));}
function iceCol(wx,wz){
  const s=PG.seed+500,n2=vnoise(wx*.11+5,wz*.11-3,s+1),n3=vnoise(wx*.35,wz*.35,s+2),n4=vnoise(wx*1.4,wz*1.4,s+3),sheet=iceSheetAt(wx,wz);
  let snow=mixc([212,228,243],[248,252,255],sstep(.3,.8,n3));
  snow=mixc(snow,[168,198,228],sstep(.55,.9,vnoise(wx*.18-4,wz*.18+9,s+4))*.6);            // blue shadows between the drifts
  let ice=mixc([112,170,212],[178,224,242],n3);ice=mixc(ice,[78,134,190],sstep(.6,.9,n2)*.55);
  const r1=Math.abs(vnoise(wx*.5+11,wz*.5-6,s+5)-.5),r2=Math.abs(vnoise(wx*1.15,wz*1.15+3,s+6)-.5);
  const crack=Math.max(1-sstep(0,.02,r1),(1-sstep(0,.013,r2))*.7)*sheet;
  let c=mixc(snow,ice,sheet);c=mixc(c,[52,98,152],crack*.6);
  const k=(n4-.5)*14;return[c[0]+k,c[1]+k,c[2]+k*.6];}
function desertHard(wx,wz){const s=PG.seed+600;return sstep(.57,.69,vnoise(wx*.07+8,wz*.07-2,s+4)*.7+vnoise(wx*.25,wz*.25,s+5)*.3);}
function desertCol(wx,wz){
  const s=PG.seed+600,t=wx*.82+wz*.57+vnoise(wx*.06,wz*.06,s)*9+(vnoise(wx*.2,wz*.2,s+1)-.5)*3,
    dune=.5+.5*Math.sin(t*.33+vnoise(wx*.03,wz*.03,s+2)*6),rip=.5+.5*Math.sin(t*2.1),lit=Math.cos(t*.33+vnoise(wx*.03,wz*.03,s+2)*6);
  let c=mixc([224,172,96],[244,210,142],Math.min(1,Math.max(0,dune*.8+(vnoise(wx*.3,wz*.3,s+3)-.5)*.5)));
  if(lit<0)c=mixc(c,[196,130,74],Math.min(.45,-lit*.4*dune));                     // lee side of a dune is a little darker
  const hard=desertHard(wx,wz);
  c=mixc(c,mixc([192,120,72],[166,94,58],vnoise(wx*.4,wz*.4,s+6)),hard*.85);       // hard orange clay
  const cr=Math.abs(vnoise(wx*.7+2,wz*.7-9,s+7)-.5);c=mixc(c,[110,60,38],(1-sstep(0,.02,cr))*hard*.55);   // dry cracks on the clay
  const f=(1-hard)*(.955+.075*rip)+hard*1;return[c[0]*f,c[1]*f,c[2]*f];}
function mushCol(wx,wz){
  const s=PG.seed+700,n1=vnoise(wx*.05,wz*.05,s),n2=vnoise(wx*.14+4,wz*.14-7,s+1),n3=vnoise(wx*.5,wz*.5,s+2),n4=vnoise(wx*1.7,wz*1.7,s+3);
  let c=mixc([54,50,128],[108,76,172],sstep(.35,.7,n1));                             // indigo ground, violet where the spores gather
  c=mixc(c,[56,112,200],sstep(.55,.85,n2)*.7);                                       // blue moss
  c=mixc(c,[30,28,80],sstep(.5,.8,vnoise(wx*.09-3,wz*.09+2,s+4))*.4);               // deep shade under the big caps
  c=mixc(c,[112,186,226],sstep(.74,.9,n3*.6+n2*.4)*.4);                             // pale glowing moss
  c=mixc(c,[196,120,226],sstep(.8,.95,vnoise(wx*.25+9,wz*.25,s+5))*.28);
  const k=(n4-.5)*16;return[c[0]+k*.7,c[1]+k*.6,c[2]+k];}
function caveCol(wx,wz){
  const s=PG.seed+800,n1=vnoise(wx*.07,wz*.07,s),n2=vnoise(wx*.3,wz*.3,s+1),n3=vnoise(wx*1.3,wz*1.3,s+2);
  let c=mixc([36,34,52],[60,56,80],sstep(.35,.75,n1));c=mixc(c,[26,24,40],sstep(.55,.85,n2)*.5);
  c=mixc(c,[64,94,120],sstep(.78,.92,vnoise(wx*.15+3,wz*.15-5,s+3))*.5);
  const cr=Math.abs(vnoise(wx*.6+7,wz*.6+1,s+4)-.5);c=mixc(c,[20,18,32],(1-sstep(0,.012,cr))*.45);
  const k=(n3-.5)*10;return[c[0]+k,c[1]+k,c[2]+k*1.2];}
const BIO_COL=[null,iceCol,desertCol,mushCol,caveCol];

// the original forest ground, renamed; groundCol() now blends it with the other biomes
function groundCol(wx,wz){
  const best=biomeMix(wx,wz),w0=_BW[0],w1=_BW[1],w2=_BW[2],w3=_BW[3],w4=_BW[4];
  if(w0>.9995)return forestGround(wx,wz);
  let r=0,g=0,b=0;const W=[w0,w1,w2,w3,w4];
  for(let i=0;i<NB;i++){const w=W[i];if(w<.002)continue;const c=i===0?forestGround(wx,wz):BIO_COL[i](wx,wz);r+=c[0]*w;g+=c[1]*w;b+=c[2]*w;}
  return[r,g,b];}

// ---- the mask of forest-only paint: which chunks need the forest layers (grass tufts, blotches, bushes, flowers) at all ----
function forestRange(cx,cz){          // min / max forest weight inside a chunk (sampled on a coarse grid, margin included)
  let mn=1,mx=0;const x0=X0+cx*PCH-1,z0=Z0+cz*PCH-1;
  for(let j=0;j<=5;j++)for(let i=0;i<=5;i++){const f=forestW(x0+i*(PCH+2)/5,z0+j*(PCH+2)/5);if(f<mn)mn=f;if(f>mx)mx=f;}
  return[mn,mx];}
function biomeRange(cx,cz,bi){let mx=0;const x0=X0+cx*PCH-1,z0=Z0+cz*PCH-1;
  for(let j=0;j<=5;j++)for(let i=0;i<=5;i++){const f=biomeW(x0+i*(PCH+2)/5,z0+j*(PCH+2)/5,bi);if(f>mx)mx=f;}return mx;}

// ---- HUD: biome name + minimap (click it to jump there) ----
const WORLD_UI={mm:null,mx:null,img:null,hud:null,last:-1,seen:null};
function buildWorldUI(){
  const box=document.createElement('div');box.id='worldui';
  box.style.cssText='position:fixed;left:12px;bottom:calc(12px + env(safe-area-inset-bottom,0px));z-index:5;font:12px/1.35 system-ui,sans-serif;color:#fff;user-select:none;-webkit-user-select:none';
  const hud=document.createElement('div');hud.style.cssText='background:rgba(8,8,8,.78);padding:5px 10px;border-radius:10px 10px 0 0;border:1px solid rgba(255,255,255,.2);border-bottom:0;width:'+(150-22)+'px;white-space:nowrap';
  const cv=document.createElement('canvas');cv.width=cv.height=150;cv.style.cssText='position:static;width:150px;height:150px;display:block;border:1px solid rgba(255,255,255,.3);border-radius:0 0 10px 10px;cursor:pointer;background:#000;touch-action:none';
  box.appendChild(hud);box.appendChild(cv);document.body.appendChild(box);
  WORLD_UI.hud=hud;WORLD_UI.mm=cv;WORLD_UI.mx=cv.getContext('2d');
  const N=150,im=WORLD_UI.mx.createImageData(N,N),key=[[70,150,84],[204,228,246],[232,188,108],[88,70,170],[60,56,84]];   // minimap colours
  for(let j=0;j<N;j++)for(let i=0;i<N;i++){const wx=X0+(i+.5)/N*MAP_W,wz=Z0+(j+.5)/N*MAP_H;biomeMix(wx,wz);let r=0,g=0,b=0;for(let k=0;k<NB;k++){r+=key[k][0]*_BW[k];g+=key[k][1]*_BW[k];b+=key[k][2]*_BW[k];}
    const q=(j*N+i)*4;im.data[q]=r;im.data[q+1]=g;im.data[q+2]=b;im.data[q+3]=255;}
  WORLD_UI.img=im;
  const jump=e=>{const R=cv.getBoundingClientRect(),x=X0+(e.clientX-R.left)/R.width*MAP_W,z=Z0+(e.clientY-R.top)/R.height*MAP_H;goTo(Math.min(X0+MAP_W-1.5,Math.max(X0+1.5,x)),Math.min(Z0+MAP_H-1.5,Math.max(Z0+1.5,z)));pan.x=pan.z=0;e.preventDefault();e.stopPropagation();};
  cv.addEventListener('pointerdown',e=>{jump(e);cv.setPointerCapture(e.pointerId);cv._d=1;});cv.addEventListener('pointermove',e=>{if(cv._d)jump(e);});cv.addEventListener('pointerup',()=>cv._d=0);
  addEventListener('keydown',e=>{const t=e.target&&e.target.tagName;if(t==='INPUT'||t==='SELECT'||t==='TEXTAREA')return;const k=e.key;if(k>='1'&&k<='5'&&!e.ctrlKey&&!e.metaKey&&!e.altKey){tpBiome(+k-1);}});}
function tpBiome(i){const c=[[2,-6],[0,-70],[70,0],[-70,0],[0,70]][i];goTo(c[0]+.5,c[1]+.5);pan.x=pan.z=0;}   // jump to a spot well inside that biome
function worldUIFrame(){
  if(!WORLD_UI.hud)return;
  const b=biomeMix(pl.x,pl.z);
  if(b!==WORLD_UI.last){WORLD_UI.last=b;WORLD_UI.hud.textContent=BIOMES[b].name+'   ·   keys 1-5 jump';}
  const m=WORLD_UI.mx,N=150;m.putImageData(WORLD_UI.img,0,0);
  const px=(pl.x-X0)/MAP_W*N,pz=(pl.z-Z0)/MAP_H*N;m.fillStyle='#fff';m.strokeStyle='#000';m.lineWidth=2;m.beginPath();m.arc(px,pz,4,0,6.283);m.stroke();m.fill();
  m.strokeStyle='rgba(255,255,255,.7)';m.lineWidth=1;const vw=26/MAP_W*N,vh=16/MAP_H*N;m.strokeRect(px-vw/2,pz-vh/2,vw,vh);}

// ---- which cells of the map are on screen (the map is big now, so the draw loop only visits these) ----
function visBox(){const pts=[[0,0],[CW,0],[0,CH],[CW,CH],[CW/2,0],[CW/2,CH],[0,CH/2],[CW,CH/2]];let a=1e9,b=-1e9,c=1e9,d=-1e9;
  for(const[sx,sy]of pts){const q=groundAt(sx,sy);if(!isFinite(q.x)||!isFinite(q.z))continue;a=Math.min(a,q.x);b=Math.max(b,q.x);c=Math.min(c,q.z);d=Math.max(d,q.z);}
  if(a>b||c>d)return[X0,X0+MAP_W-1,Z0,Z0+MAP_H-1];
  const m=4;return[Math.max(X0,Math.floor(a)-m),Math.min(X0+MAP_W-1,Math.ceil(b)+m),Math.max(Z0,Math.floor(c)-m),Math.min(Z0+MAP_H-1,Math.ceil(d)+m+6)];}
// painted chunks that have not been on screen for a while are dropped so a long walk does not eat memory
function evictChunks(){if(pgChunks.size<200)return;for(const[k,ch]of pgChunks)if((ch.used||0)<pgFrame-180)pgChunks.delete(k);}
