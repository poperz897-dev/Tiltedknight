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
const BIO_CEN  =[[2,-6],[0,-250],[250,0],[-250,0],[0,250]];     // forest sits on spawn; the others are centred just past the map edge so each gets a big, irregular slice
const BIO_SCALE=[.8,1,1,1,1];                              // forest distance is multiplied by this, so it wins a bigger area (about 50 tiles each way from spawn)
const BIO_BLEND=36;                                          // tiles over which two biomes fade into each other (the border is also warped by noise)
const _BW=new Float32Array(NB);
let pgFrame=0;

function biomeMix(wx,wz){               // fills _BW with the weight of each biome here (sums to 1); returns the strongest
  // v14: no more straight wedges. The position is warped by big slow noise (lumps ~80 tiles across) and every biome also gets its own lumpy noise,
  // so each biome is a rounded, irregular region instead of a triangle cut by straight lines.
  const s=PG.seed+900,
    qx=wx+(vnoise(wx*.008+3.1,wz*.008-8.2,s)-.5)*210+(vnoise(wx*.03-2,wz*.03+6,s+1)-.5)*46+(vnoise(wx*.1-2,wz*.1+6,s+1)-.5)*8,
    qz=wz+(vnoise(wx*.008-9.4,wz*.008+1.7,s+2)-.5)*210+(vnoise(wx*.03+4,wz*.03-1,s+3)-.5)*46+(vnoise(wx*.1+4,wz*.1-1,s+3)-.5)*8;
  let dm=1e9,best=0;const d=[0,0,0,0,0];
  for(let i=0;i<NB;i++){const dd=Math.hypot(qx-BIO_CEN[i][0],qz-BIO_CEN[i][1])*BIO_SCALE[i]+(vnoise(wx*.01+i*7.3,wz*.01-i*3.1,s+10+i)-.5)*150;d[i]=dd;if(dd<dm){dm=dd;best=i;}}
  let sum=0;for(let i=0;i<NB;i++){const w=1-sstep(0,BIO_BLEND,d[i]-dm);_BW[i]=w;sum+=w;}
  for(let i=0;i<NB;i++)_BW[i]/=sum;
  return best;}
const forestW=(wx,wz)=>{biomeMix(wx,wz);return _BW[B_FOREST];};
function biomeAt(wx,wz){return biomeMix(wx,wz);}
function biomeW(wx,wz,i){biomeMix(wx,wz);return _BW[i];}

// ---- ground colours (each returns [r,g,b]) ----
// ---- v14b: the snow is PAINTED with a round brush. Dabs (round, slightly oval) are scattered on a loose grid, only deep inside the ice biome, so nothing follows the biome border.
// Each dab is a soft dome: its height falls away smoothly to nothing at its edge (the slope tilts down toward the rim), and dabs that touch melt together. No lattice, no steps.
let SNOW_UP=.26;const SQ=6;   // SNOW_UP = how tall the painted snow is, in tiles (slider in the Display panel)
const DAB_CELL=16,_dabs=new Map();
function dabHash(i,j,s){let n=(Math.imul(i,374761393)+Math.imul(j,668265263)+Math.imul(s,1274126177))|0;n=Math.imul(n^(n>>>13),1274126177);return((n^(n>>>16))>>>0)/4294967296;}
function dabsIn(ci,cj){const k=ci+','+cj;let L=_dabs.get(k);if(L)return L;L=[];
  for(let n=0;n<3;n++){const s=PG.seed+n*131,r0=dabHash(ci,cj,s+1);if(r0>(n===0?.55:n===1?.3:.12))continue;
    const x=X0+(ci+dabHash(ci,cj,s+2))*DAB_CELL-0,z=Z0+(cj+dabHash(ci,cj,s+3))*DAB_CELL,r=2.6+dabHash(ci,cj,s+4)*4.6,st=1+dabHash(ci,cj,s+5)*.45,an=dabHash(ci,cj,s+6)*6.283;
    let ok=true;for(let q=0;q<5&&ok;q++){const a2=q*1.2566,rr=q?r*st*1.25:0;if(biomeW(x+Math.cos(a2)*rr,z+Math.sin(a2)*rr,B_ICE)<.97)ok=false;}   // the whole dab must sit inside the ice biome
    if(ok)L.push({x,z,r,st,ca:Math.cos(an),sa:Math.sin(an),w:dabHash(ci,cj,s+7)*40});}
  _dabs.set(k,L);return L;}
function snowH(wx,wz){   // 0..1 height of the painted snow here (1 = full height)
  const ci=Math.floor((wx-X0)/DAB_CELL),cj=Math.floor((wz-Z0)/DAB_CELL);let keep=1;
  for(let j=cj-1;j<=cj+1;j++)for(let i=ci-1;i<=ci+1;i++){const L=dabsIn(i,j);
    for(let q=0;q<L.length;q++){const d=L[q],dx=wx-d.x,dz=wz-d.z,u=(dx*d.ca+dz*d.sa)/d.st,v=-dx*d.sa+dz*d.ca;
      let dist=Math.sqrt(u*u+v*v);if(dist>=d.r*1.4)continue;
      dist*=1+(vnoise(wx*.13+d.w,wz*.13-d.w,PG.seed+540)-.5)*.55+(vnoise(wx*.5-d.w,wz*.5+d.w,PG.seed+541)-.5)*.16;      // lobed, wobbly outline like hand-painted snow patches
      const tt=1-dist/d.r;if(tt<=0)continue;const h=sstep(0,.5,tt)*(.88+.12*tt);keep*=1-h;}}
  return 1-keep;}
function snowCover(wx,wz){return sstep(0,.1,snowH(wx,wz));}                  // 1 = snow, 0 = bare frozen blue ice
function snowCoverIw(wx,wz,iw){return snowCover(wx,wz);}
function snowDropAt(wx,wz){return-SNOW_UP*snowH(wx,wz);}
function snowSlab(wx,wz){   // the painted look of the snow slab, baked into the ground colour: returns [kind,amount] where kind 0 none, 1 top, 2 side face, 3 foot line, 4 contact shadow
  const L=SNOW_UP*1.7,h0=snowH(wx,wz),hb=snowH(wx,wz-L),hs=snowH(wx+.3,wz-L-.5);
  if(h0<=.02&&hb<=.02&&hs<=.02)return null;
  const top=sstep(.07,.1,h0),base=sstep(.07,.1,hb);
  if(top>.5){const lip=1-sstep(.07,.1,snowH(wx-.13,wz-.13)),soft=1-sstep(.07,.1,snowH(wx+.22,wz+.22));return[1,top,lip,soft,h0];}
  if(base>.02&&top<.98){const foot=1-sstep(.07,.1,snowH(wx,wz-L-.12));return[2,base*(1-top),foot,top,h0];}
  const sh=sstep(.05,.3,hs)*(1-base);return sh>.01?[4,sh]:null;}
let _snV=null,_snE=null;const _snHs=new Map();
function snowReset(){_snV=null;_snE=null;_snHs.clear();_dabs.clear();}
function snowV(x,z){return 0;}
function snowV_old(x,z){if(!_snV)_snV=new Float32Array((MAP_W+1)*(MAP_H+1)).fill(NaN);const k=(z-Z0)*(MAP_W+1)+(x-X0);let v=_snV[k];if(v!==v){v=snowDropAt(x,z);_snV[k]=v;}return v;}
function snowHs(cx,cz){const k=cx+cz*PN;let a=_snHs.get(k);if(a!==undefined)return a;
  if(biomeRange(cx,cz,B_ICE)<.12){_snHs.set(k,null);return null;}
  const SV=PCH*SQ+1;a=new Float32Array(SV*SV);const x0=X0+cx*PCH,z0=Z0+cz*PCH;
  for(let j=0;j<SV;j++)for(let i=0;i<SV;i++)a[j*SV+i]=snowDropAt(x0+i/SQ,z0+j/SQ);_snHs.set(k,a);return a;}
function snowEdgeCell(x,z){return 0;}
function snowEdgeCell_old(x,z){                                                // 0 = flat, 1 = gentle mound (4 x 4 quarter tiles), 2 = the edge of the snow (8 x 8)
  if(!_snE)_snE=new Uint8Array(MAP_W*MAP_H);const k=(x-X0)+(z-Z0)*MAP_W;if(_snE[k])return _snE[k]-1;
  const cx=((x-X0)/PCH)|0,cz=((z-Z0)/PCH)|0,a=snowHs(cx,cz);let kind=0;
  if(a){const SV=PCH*SQ+1,i0=((x-X0)%PCH)*SQ,j0=((z-Z0)%PCH)*SQ;let mn=9,mx=-9;
    for(let j=0;j<=SQ;j++)for(let i=0;i<=SQ;i++){const v=a[(j0+j)*SV+i0+i];if(v<mn)mn=v;if(v>mx)mx=v;}const r=mx-mn;kind=r>.03?2:0;}
  _snE[k]=kind+1;return kind;}
function snowDropBil(wx,wz){
  const cx=Math.floor((wx-X0)/PCH),cz=Math.floor((wz-Z0)/PCH);if(cx<0||cz<0||cx>=PN||cz>=PN)return 0;const a=snowHs(cx,cz);if(!a)return 0;
  const SV=PCH*SQ+1,u=(wx-X0-cx*PCH)*SQ,v=(wz-Z0-cz*PCH)*SQ,i=Math.min(SV-2,u|0),j=Math.min(SV-2,v|0),fu=u-i,fv=v-j,k=j*SV+i;
  return(a[k]*(1-fu)+a[k+1]*fu)*(1-fv)+(a[k+SV]*(1-fu)+a[k+SV+1]*fu)*fv;}
function snowElev(wx,wz){const r=1.8;return(snowDropBil(wx,wz)*2+snowDropBil(wx+r,wz)+snowDropBil(wx-r,wz)+snowDropBil(wx,wz+r)+snowDropBil(wx,wz-r))/6;}   // what actors and props stand at: smoothed over ~2 tiles, so there is no wobble
function paintSnowEdge(x,z,img,tp,full,mo,sx,sy){
  const Q=6,st=SQ/Q,qt=tp/Q,cx=((x-X0)/PCH)|0,cz=((z-Z0)/PCH)|0,a=snowHs(cx,cz),SV=PCH*SQ+1,i0=((x-X0)%PCH)*SQ,j0=((z-Z0)%PCH)*SQ,asc=x<Math.floor(CF.cp[0]);
  const H=[];for(let j=0;j<=Q;j++){const row=[];for(let i=0;i<=Q;i++)row.push(dipAt(x+i/Q,z+j/Q)+a[(j0+j*st)*SV+i0+i*st]);H.push(row);}
  const flat=(i,j)=>{const h=H[j][i];return Math.abs(H[j][i+1]-h)<.002&&Math.abs(H[j+1][i]-h)<.002&&Math.abs(H[j+1][i+1]-h)<.002;};
  g.imageSmoothingEnabled=true;
  const draw=(ia,ib,j)=>{                                                   // quarter-tile columns ia..ib-1 of row j as one parallelogram (flat runs are merged, so a cell is ~12 pieces, not 36)
    const wx0=x+ia/Q,wx1=x+ib/Q,wz0=z+j/Q,wz1=z+(j+1)/Q,h00=H[j][ia],h01=H[j+1][ia],h11=H[j+1][ib],h10=H[j][ib];
    const A=P(wx0,-h00,wz0),B=P(wx0,-h01,wz1),C=P(wx1,-h11,wz1),D=P(wx1,-h10,wz0),w=(ib-ia)*qt,ax=sx+ia*qt,ay=sy+j*qt,pad=.6;
    const err=Math.hypot(C[0]-(D[0]+B[0]-A[0]),C[1]-(D[1]+B[1]-A[1]));
    if(err<1.4*dpr){                                                       // no clip needed: a source rectangle maps exactly onto a parallelogram
      const ux=(D[0]-A[0])/w,uy=(D[1]-A[1])/w,vx=(B[0]-A[0])/qt,vy=(B[1]-A[1])/qt;
      g.setTransform(ux,uy,vx,vy,A[0]-ux*pad-vx*pad,A[1]-uy*pad-vy*pad);
      const sx0=Math.max(0,ax-pad),sy0=Math.max(0,ay-pad),sw=Math.min(full,ax+w+pad)-sx0,sh=Math.min(full,ay+qt+pad)-sy0;
      g.drawImage(img,sx0,sy0,sw,sh,sx0-ax+pad,sy0-ay+pad,sw,sh);g.setTransform(1,0,0,1,0,0);}
    else{const x1=Math.max(0,ax-1),y1=Math.max(0,ay-1),sr=[x1,y1,Math.min(full,ax+w+1)-x1,Math.min(full,ay+qt+1)-y1],sA=[ax,ay],sD=[ax+w,ay],sC=[ax+w,ay+qt],sB=[ax,ay+qt];paintTri(img,sr,sA,sD,sC,A,D,C);paintTri(img,sr,sA,sC,sB,A,C,B);}
    };
  for(let j=Q-1;j>=0;j--){let i=0;const runs=[];
    while(i<Q){if(flat(i,j)){let e=i+1;while(e<Q&&flat(e,j)&&Math.abs(H[j][e]-H[j][i])<.002)e++;runs.push([i,e]);i=e;}else{runs.push([i,i+1]);i++;}}
    if(asc)for(const r of runs)draw(r[0],r[1],j);else for(let k=runs.length-1;k>=0;k--)draw(runs[k][0],runs[k][1],j);}}
function iceSheetAt(wx,wz){return 1-snowCover(wx,wz);}                    // (kept for the decor: "sheet" = bare ice)
function iceCol(wx,wz){
  const s=PG.seed+500,n1=vnoise(wx*.04,wz*.04,s+7),n2=vnoise(wx*.11+5,wz*.11-3,s+8),n3=vnoise(wx*.35,wz*.35,s+2),n4=vnoise(wx*1.4,wz*1.4,s+3),cov=snowCover(wx,wz);
  let ice=mixc([150,204,226],[192,230,244],sstep(.25,.8,n2));                 // the frozen blue layer
  ice=mixc(ice,[118,176,208],sstep(.55,.9,n1)*.45);                           // deeper blue where the ice is thick
  ice=mixc(ice,[196,230,250],sstep(.7,.95,n3)*.35);                          // pale streaks
  const r1=Math.abs(vnoise(wx*.5+11,wz*.5-6,s+5)-.5);ice=mixc(ice,[120,164,204],(1-sstep(0,.012,r1))*.18);   // hairline cracks
  let snow=mixc([226,238,250],[250,253,255],sstep(.3,.8,n3));                // snow on top
  snow=mixc(snow,[176,204,232],sstep(.55,.9,vnoise(wx*.18-4,wz*.18+9,s+4))*.5);   // blue shadows between the drifts
  let c=mixc(ice,snow,cov*.96);                                              // snow lies on top of the ice
  const S=snowSlab(wx,wz);if(S){
    if(S[0]===1){const lit=mixc([236,244,252],[252,254,255],S[4]);let q=mixc(c,lit,S[1]*.9);q=mixc(q,[170,196,226],S[3]*.22*S[1]);q=mixc(q,[255,255,255],S[2]*.8*S[1]);c=q;}   // top: puffy, white lip on the light side, a touch of blue on the far side
    else if(S[0]===2){let q=mixc(c,[142,180,216],S[1]*.92);q=mixc(q,[92,132,182],S[2]*.55*S[1]);c=q;}   // front face of the slab, darker at its foot
    else c=mixc(c,[104,148,196],S[1]*.3);}   // soft contact shadow on the ice
  const k=(n4-.5)*12;return[c[0]+k,c[1]+k,c[2]+k*.6];}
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
let _tpSpots=null;
function biomeSpots(){if(_tpSpots)return _tpSpots;const sum=[0,0,0,0,0].map(()=>[0,0,0]);
  for(let z=Z0+8;z<Z0+MAP_H;z+=8)for(let x=X0+8;x<X0+MAP_W;x+=8){const b=biomeMix(x,z);if(_BW[b]>.97){sum[b][0]+=x;sum[b][1]+=z;sum[b][2]++;}}
  _tpSpots=sum.map((a,i)=>{const cx=a[2]?a[0]/a[2]:BIO_CEN[i][0],cz=a[2]?a[1]/a[2]:BIO_CEN[i][1];let bx=cx,bz=cz,bs=-1;   // the most inside point near the middle of the biome
    for(let dz=-40;dz<=40;dz+=4)for(let dx=-40;dx<=40;dx+=4){const x=cx+dx,z=cz+dz;if(x<X0+4||z<Z0+4||x>=X0+MAP_W-4||z>=Z0+MAP_H-4)continue;biomeMix(x,z);const sc=_BW[i]-Math.hypot(dx,dz)*.002;if(sc>bs){bs=sc;bx=x;bz=z;}}
    return[bx,bz];});return _tpSpots;}
function tpBiome(i){const c=i===0?[2,-6]:biomeSpots()[i];goTo(c[0]+.5,c[1]+.5);pan.x=pan.z=0;}   // jump to a spot well inside that biome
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

// ======== BIOME GROUND DECOR (painted into each 8x8-tile chunk, like the forest's grass and pebbles) ========
// Same rules as the forest layers: a fixed number of random numbers is drawn per object BEFORE any test, so two chunks that share an edge paint identical objects there.
// Flat things (drifts, ripples, cracks, spores) are painted on the floor; upright grass tufts use the same "stand-up" transform as the forest tufts.
// The big landmark objects (cacti, crystals, mushrooms, bones, snow rocks) are NOT painted any more: they are your cutout sprites in assets/world/cutouts, placed by props_world.js.
function uprF(nx,nz){const cx=X0+nx*PCH+PCH/2,cz=Z0+nz*PCH+PCH/2,o=P(cx,0,cz),u1=P(cx+1,0,cz),v1=P(cx,0,cz+1),
  m00=(u1[0]-o[0])/PTP,m10=(u1[1]-o[1])/PTP,m01=(v1[0]-o[0])/PTP,m11=(v1[1]-o[1])/PTP,det=m00*m11-m01*m10;if(Math.abs(det)<1e-9)return null;
  return{n00:m11/det,n01:-m01/det,n10:-m10/det,n11:m00/det,un:Math.abs(u1[0]-o[0])/PTP};}
function upr(x,F,u,v,ox,oy,fn){x.save();x.translate(u+ox,v+oy);x.transform(F.n00,F.n10,F.n01,F.n11,0,0);x.scale(F.un,F.un);x.lineJoin='round';x.lineCap='round';fn();x.restore();}
const rgba=(c,a)=>'rgba('+(c[0]|0)+','+(c[1]|0)+','+(c[2]|0)+','+a+')';
function softOval(x,px,py,rx,ry,rot,col,a){x.save();x.translate(px,py);x.rotate(rot);x.scale(1,ry/rx);const gr=x.createRadialGradient(0,0,0,0,0,rx);gr.addColorStop(0,rgba(col,a));gr.addColorStop(.6,rgba(col,a*.5));gr.addColorStop(1,rgba(col,0));x.fillStyle=gr;x.fillRect(-rx,-rx,rx*2,rx*2);x.restore();}
function contactShadow(x,w,a){x.save();x.scale(1,.28);const gr=x.createRadialGradient(0,0,0,0,0,w);gr.addColorStop(0,'rgba(10,8,24,'+a+')');gr.addColorStop(1,'rgba(10,8,24,0)');x.fillStyle=gr;x.beginPath();x.arc(0,0,w,0,6.283);x.fill();x.restore();}
function glowDot(x,px,py,r,col,a){const gr=x.createRadialGradient(px,py,0,px,py,r);gr.addColorStop(0,rgba(col,a));gr.addColorStop(.35,rgba(col,a*.45));gr.addColorStop(1,rgba(col,0));x.fillStyle=gr;x.fillRect(px-r,py-r,r*2,r*2);}
const hmix=(a,b)=>((a*7919+b*104729)>>>0);

// ---------- ICE ----------
function dIceDrifts(x,R,nx,nz,ox,oy){
  for(let i=0;i<16;i++){const u=R()*PCS,v=R()*PCS,r=36+R()*100,rot=(R()-.5)*.8,k=R(),a=.4+R()*.3;if(!seen(u,v,r*1.4,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_ICE)<.3)continue;const sheet=iceSheetAt(wx,wz);
    if(sheet>.7&&k<.7)continue;                                           // bare ice has fewer drifts
    softOval(x,u+ox+r*.16,v+oy+r*.2,r*.95,r*.42,rot,[120,158,200],a*.38);  // blue shadow side
    softOval(x,u+ox,v+oy,r,r*.46,rot,[252,254,255],a*.7);}}              // bright snow
function dIceCracks(x,R,nx,nz,ox,oy){
  for(let i=0;i<5;i++){let u=R()*PCS,v=R()*PCS,ang=R()*6.283;const n=7+((R()*7)|0),L=14+R()*18,J=[],B=R(),Bs=R();for(let k=0;k<n*2;k++)J.push(R());
    if(!seen(u,v,n*L,ox,oy))continue;const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_ICE)<.5||iceSheetAt(wx,wz)<.55)continue;
    const pts=[[u,v]];for(let k=0;k<n;k++){ang+=(J[k]-.5)*1.1;u+=Math.cos(ang)*L*(.6+J[n+k]);v+=Math.sin(ang)*L*(.6+J[n+k])*.9;pts.push([u,v]);}
    const stroke=(P0,col,w)=>{x.strokeStyle=col;x.lineWidth=w;x.beginPath();P0.forEach((p,k)=>k?x.lineTo(p[0]+ox,p[1]+oy):x.moveTo(p[0]+ox,p[1]+oy));x.stroke();};
    x.lineCap='round';x.lineJoin='round';stroke(pts,'rgba(44,88,140,.5)',2.2);stroke(pts,'rgba(224,246,255,.55)',.9);
    if(B<.7){const k0=2+((Bs*(n-4))|0),br=[pts[k0]];let a2=ang+(Bs<.5?1:-1)*.9,bu=pts[k0][0],bv=pts[k0][1];for(let k=0;k<4;k++){a2+=(J[k]-.5)*.9;bu+=Math.cos(a2)*L*.7;bv+=Math.sin(a2)*L*.6;br.push([bu,bv]);}stroke(br,'rgba(44,88,140,.42)',1.5);}}}
function dIceSparkle(x,R,nx,nz,ox,oy){                                      // v14: little white dots
  const cl=[];for(let k=0;k<9;k++)cl.push([R()*PCS,R()*PCS,30+R()*90]);
  for(let i=0;i<260;i++){const k0=R(),k1=R(),k2=R(),k3=R(),k4=R();let u,v;if(k0<.45){u=k1*PCS;v=k2*PCS;}else{const c=cl[(k1*9)|0],a=k2*6.283,r=c[2]*Math.sqrt(k3);u=c[0]+Math.cos(a)*r;v=c[1]+Math.sin(a)*r;}
    if(!seen(u,v,6,ox,oy))continue;const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_ICE)<.8)continue;
    const r=.9+k4*1.9,px=u+ox,py=v+oy;x.fillStyle=k3<.25?'rgba(214,240,255,.9)':'rgba(255,255,255,.9)';x.beginPath();x.arc(px,py,r,0,6.283);x.fill();}}
function snowSprite(b){                                                    // the forest blade's SHAPE only: a flat white silhouette with a soft vertical gradient. No outline, none of the forest's green.
  if(b._snow)return b._snow;const c=document.createElement('canvas');c.width=b.w;c.height=b.h;const q=c.getContext('2d');q.drawImage(b.im,0,0);
  q.globalCompositeOperation='source-in';const gr=q.createLinearGradient(0,b.h,0,0);gr.addColorStop(0,'rgb(150,184,226)');gr.addColorStop(.55,'rgb(214,232,248)');gr.addColorStop(1,'rgb(255,255,255)');q.fillStyle=gr;q.fillRect(0,0,b.w,b.h);
  return b._snow=Object.assign({},b,{im:c});}
function dSnowBlades(x,R,nx,nz,ox,oy){                                      // v14: the forest's grass-blade sprites, recoloured to snow-grass, only on snow
  if(typeof BLD==='undefined'||BLD.n<(typeof BLADES!=='undefined'?BLADES.length:0)||!BLD.l.length)return;
  const cx=X0+nx*PCH+PCH/2,cz=Z0+nz*PCH+PCH/2,o=P(cx,0,cz),u1=P(cx+1,0,cz),v1=P(cx,0,cz+1);
  const m00=(u1[0]-o[0])/PTP,m10=(u1[1]-o[1])/PTP,m01=(v1[0]-o[0])/PTP,m11=(v1[1]-o[1])/PTP,det=m00*m11-m01*m10;if(Math.abs(det)<1e-9)return;
  const M=[m11/det,-m10/det,-m01/det,m00/det],un=Math.abs(u1[0]-o[0])/PTP,items=[];
  const grid=(cellT,isClump)=>{const N=Math.round(PCH/cellT),cp=PCS/N;
    for(let j=0;j<N;j++)for(let i=0;i<N;i++){const k0=R(),k1=R(),k2=R(),k3=R(),k4=R(),k5=R(),k6=R();
      const u=(i+.12+.76*k1)*cp,v=(j+.12+.76*k2)*cp;if(!seen(u,v,50,ox,oy))continue;
      const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_ICE)<.55)continue;
      const cov=snowCover(wx,wz);if(cov<.35)continue;                                         // only where snow lies
      const dn=isClump?.18+.3*cov:.34+.3*cov;if(k0>dn)continue;
      if(isClump){const b=BLD.c[(k3*BLD.c.length)|0];items.push({b:snowSprite(b),tone:[255,255,255],fl:k4<.5,sc:BLD_CFG.clump*(.8+.5*k5),u,v});}
      else{const dark=k3<.4&&BLD.d.length,b=dark?BLD.d[(k6*BLD.d.length)|0]:BLD.l[(k6*BLD.l.length)|0];
        items.push({b:snowSprite(b),tone:dark?[196,214,240]:[255,255,255],fl:k4<.5,sc:BLD_CFG.mark*(.78+.5*k5),u,v});}}};
  grid(BLD_CFG.markCell,false);grid(BLD_CFG.clumpCell,true);
  items.sort((a,b)=>a.v-b.v);for(const it of items)bladeDraw(x,it.b,it.tone,it.fl,it.sc,it.u+ox,it.v+oy,M,un,1);}
function dIceTufts(x,R,nx,nz,ox,oy){const F=uprF(nx,nz);if(!F)return;
  for(let i=0;i<22;i++){const u=R()*PCS,v=R()*PCS,w=22+R()*26,nb=5+((R()*5)|0),k=R(),sd=R()*9999;if(k>.6||!seen(u,v,60,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_ICE)<.6||vnoise(wx*.09+1,wz*.09-4,PG.seed+510)<.4)continue;
    upr(x,F,u,v,ox,oy,()=>{const q=rng(sd|0);contactShadow(x,w*.5,.25);
      x.fillStyle='rgba(240,248,255,.95)';x.beginPath();x.ellipse(0,1,w*.5,w*.15,0,0,6.283);x.fill();
      for(let b=0;b<nb;b++){const f=nb>1?b/(nb-1)-.5:0,bx=f*w*.7,L=14+q()*16,lean=f*10+(q()-.5)*6;
        for(const[c,s]of[['rgba(88,130,178,.95)',1],['rgba(198,228,248,.95)',.5]]){x.fillStyle=c;x.beginPath();x.moveTo(bx-1.5*s,0);x.quadraticCurveTo(bx+lean*.3,-L*.55,bx+lean,-L);x.quadraticCurveTo(bx+lean*.3+1.5*s,-L*.55,bx+1.5*s,0);x.fill();}
        x.fillStyle='#fff';x.beginPath();x.arc(bx+lean,-L,1.5,0,6.283);x.fill();}});}}

// ---------- DESERT ----------
function dDuneRipples(x,R,nx,nz,ox,oy){x.lineCap='round';
  for(let i=0;i<80;i++){const u=R()*PCS,v=R()*PCS,L=26+R()*70,bend=(R()-.5)*26,lite=R()<.55,w=1.6+R()*1.8,a=.16+R()*.14;if(!seen(u,v,L,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_DESERT)<.4||desertHard(wx,wz)>.5)continue;
    const dx=-.57*L/2,dz=.82*L/2;x.strokeStyle=lite?'rgba(255,236,178,'+a+')':'rgba(176,112,62,'+(a*.9)+')';x.lineWidth=w;
    x.beginPath();x.moveTo(u+ox-dx,v+oy-dz);x.quadraticCurveTo(u+ox+bend*.82,v+oy+bend*.57,u+ox+dx,v+oy+dz);x.stroke();}}
function dDesertBlotches(x,R,nx,nz,ox,oy){
  for(let i=0;i<12;i++){const u=R()*PCS,v=R()*PCS,r=50+R()*120,lite=R()<.5,a=.05+R()*.06,rot=R()*3.14;if(!seen(u,v,r*1.3,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_DESERT)<.35)continue;softOval(x,u+ox,v+oy,r,r*.5,rot,lite?[255,232,170]:[190,118,66],a);}}
function dDesertPebbles(x,R,nx,nz,ox,oy){
  for(let c=0;c<7;c++){const cu=R()*PCS,cv=R()*PCS,n=3+((R()*6)|0),keep=R(),S=[];for(let k=0;k<n;k++)S.push([(R()-.5)*60,(R()-.5)*44,3+R()*7,R()]);
    if(keep>.7||!seen(cu,cv,60,ox,oy))continue;const[wx,wz]=wxz(nx,nz,cu,cv);if(biomeW(wx,wz,B_DESERT)<.5)continue;
    for(const s of S){const px=cu+ox+s[0],py=cv+oy+s[1],r=s[2];x.fillStyle='rgba(70,36,18,.3)';x.beginPath();x.ellipse(px+1,py+2,r,r*.55,0,0,6.283);x.fill();
      x.fillStyle=s[3]<.5?'#a96a42':'#bf8758';x.beginPath();x.ellipse(px,py,r,r*.6,0,0,6.283);x.fill();x.fillStyle='rgba(255,224,170,.55)';x.beginPath();x.ellipse(px-r*.2,py-r*.2,r*.55,r*.3,0,0,6.283);x.fill();}}}
function dDesertCracks(x,R,nx,nz,ox,oy){x.lineCap='round';x.lineJoin='round';
  for(let i=0;i<6;i++){let u=R()*PCS,v=R()*PCS,ang=R()*6.283;const n=5+((R()*6)|0),L=12+R()*14,J=[];for(let k=0;k<n;k++)J.push(R());
    if(!seen(u,v,n*L,ox,oy))continue;const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_DESERT)<.5||desertHard(wx,wz)<.6)continue;
    x.strokeStyle='rgba(86,44,26,.5)';x.lineWidth=1.5;x.beginPath();x.moveTo(u+ox,v+oy);
    for(let k=0;k<n;k++){ang+=(J[k]<.5?-1:1)*(.5+J[(k+2)%n]*.7);u+=Math.cos(ang)*L;v+=Math.sin(ang)*L*.9;x.lineTo(u+ox,v+oy);}x.stroke();}}
function dDryTufts(x,R,nx,nz,ox,oy){const F=uprF(nx,nz);if(!F)return;
  for(let i=0;i<14;i++){const u=R()*PCS,v=R()*PCS,w=20+R()*22,nb=5+((R()*5)|0),k=R(),sd=R()*9999;if(k>.5||!seen(u,v,60,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_DESERT)<.65||desertHard(wx,wz)>.3||vnoise(wx*.08+2,wz*.08-1,PG.seed+610)<.45)continue;
    upr(x,F,u,v,ox,oy,()=>{const q=rng(sd|0);contactShadow(x,w*.5,.2);
      for(let b=0;b<nb;b++){const f=nb>1?b/(nb-1)-.5:0,bx=f*w*.6,L=12+q()*18,lean=f*14+(q()-.5)*8;
        for(const[c,s]of[['rgba(138,104,48,.95)',1],['rgba(222,196,112,.95)',.5]]){x.fillStyle=c;x.beginPath();x.moveTo(bx-1.4*s,0);x.quadraticCurveTo(bx+lean*.3,-L*.55,bx+lean,-L);x.quadraticCurveTo(bx+lean*.3+1.4*s,-L*.55,bx+1.4*s,0);x.fill();}}});}}

// ---------- MUSHROOM HOLLOW ----------
function dGlowBlotches(x,R,nx,nz,ox,oy){
  for(let i=0;i<16;i++){const u=R()*PCS,v=R()*PCS,r=40+R()*120,t=R(),a=.05+R()*.08,rot=R()*3.14;if(!seen(u,v,r*1.3,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_MUSH)<.35)continue;
    const col=t<.25?[24,20,70]:t<.5?[90,200,240]:t<.75?[170,120,245]:[226,130,236];softOval(x,u+ox,v+oy,r,r*.5,rot,col,t<.25?a*1.6:a);}}
function dSpores(x,R,nx,nz,ox,oy){
  const cl=[];for(let k=0;k<10;k++)cl.push([R()*PCS,R()*PCS,40+R()*100]);
  for(let i=0;i<150;i++){const k0=R(),k1=R(),k2=R(),k3=R(),k4=R();let u,v;if(k0<.35){u=k1*PCS;v=k2*PCS;}else{const c=cl[(k1*10)|0],a=k2*6.283,r=c[2]*Math.sqrt(k3);u=c[0]+Math.cos(a)*r;v=c[1]+Math.sin(a)*r;}
    if(!seen(u,v,10,ox,oy))continue;const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_MUSH)<.4)continue;
    const col=k3<.4?[150,232,255]:k3<.75?[214,170,255]:[170,255,226],r=1+k4*1.7,px=u+ox,py=v+oy;
    glowDot(x,px,py,r*4.2,col,.32);x.fillStyle=rgba(mixc(col,[255,255,255],.5),.95);x.beginPath();x.arc(px,py,r*.6,0,6.283);x.fill();}}
function dGlowTufts(x,R,nx,nz,ox,oy){const F=uprF(nx,nz);if(!F)return;
  for(let i=0;i<16;i++){const u=R()*PCS,v=R()*PCS,w=22+R()*24,nb=5+((R()*5)|0),k=R(),sd=R()*9999,hue=R();if(k>.55||!seen(u,v,60,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_MUSH)<.6)continue;
    const d=hue<.5?[[40,84,150],[96,200,226]]:[[88,52,150],[196,140,240]];
    upr(x,F,u,v,ox,oy,()=>{const q=rng(sd|0);contactShadow(x,w*.5,.28);
      for(let b=0;b<nb;b++){const f=nb>1?b/(nb-1)-.5:0,bx=f*w*.7,L=14+q()*18,lean=f*12+(q()-.5)*8;
        for(const[c,s]of[[d[0],1],[d[1],.5]]){x.fillStyle=rgba(c,.96);x.beginPath();x.moveTo(bx-1.6*s,0);x.quadraticCurveTo(bx+lean*.3,-L*.55,bx+lean,-L);x.quadraticCurveTo(bx+lean*.3+1.6*s,-L*.55,bx+1.6*s,0);x.fill();}
        glowDot(x,bx+lean,-L,5,d[1],.7);}});}}

// ---------- UNDERGROUND (teaser) ----------
function dCaveStones(x,R,nx,nz,ox,oy){
  for(let i=0;i<16;i++){const u=R()*PCS,v=R()*PCS,rx=7+R()*20,ry=rx*(.5+R()*.2),rot=(R()-.5)*.7,k=R();if(k>.55||!seen(u,v,rx+6,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_CAVE)<.5)continue;x.save();x.translate(u+ox,v+oy);x.rotate(rot);
    x.fillStyle='rgba(6,4,14,.5)';x.beginPath();x.ellipse(1.5,3,rx,ry,0,0,6.283);x.fill();x.fillStyle='#3d3b54';x.beginPath();x.ellipse(0,0,rx,ry,0,0,6.283);x.fill();
    x.fillStyle='#5c5a7a';x.beginPath();x.ellipse(-rx*.1,-ry*.25,rx*.8,ry*.62,0,0,6.283);x.fill();x.restore();}}
function dCaveGlow(x,R,nx,nz,ox,oy){
  for(let i=0;i<10;i++){const u=R()*PCS,v=R()*PCS,r=50+R()*110,t=R(),rot=R()*3.14;if(!seen(u,v,r*1.3,ox,oy))continue;const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_CAVE)<.4)continue;
    softOval(x,u+ox,v+oy,r,r*.5,rot,t<.5?[10,8,22]:t<.8?[70,130,160]:[130,90,190],t<.5?.16:.07);}}

const BIO_DECOR=[null,[dIceDrifts,dIceSparkle,dSnowBlades],[dDesertBlotches,dDuneRipples,dDesertCracks,dDesertPebbles,dDryTufts],
  [dGlowBlotches,dSpores,dGlowTufts],[dCaveGlow,dCaveStones]];
function paintBiomeDecor(x,cx,cz){
  for(let bi=1;bi<NB;bi++){if(biomeRange(cx,cz,bi)<.03)continue;
    BIO_DECOR[bi].forEach((fn,li)=>{for(let nz=cz-1;nz<=cz+1;nz++)for(let nx=cx-1;nx<=cx+1;nx++){
      if(nx<0||nz<0||nx>=PN||nz>=PN)continue;
      fn(x,rng(Math.imul(nx+71,73856093)^Math.imul(nz+53,19349663)^Math.imul(bi*16+li+90,83492791)^Math.imul(PG.seed+9,2654435761)),nx,nz,(nx-cx)*PCS,(nz-cz)*PCS);}});}}
