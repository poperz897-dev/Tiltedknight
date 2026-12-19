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

// ======== BIOME GROUND DECOR (painted into each 8x8-tile chunk, like the forest's grass and pebbles) ========
// Same rules as the forest layers: a fixed number of random numbers is drawn per object BEFORE any test, so two chunks that share an edge paint identical objects there.
// Flat things (drifts, ripples, cracks, spores) are painted on the floor; upright things (crystals, cacti, mushrooms, tufts) use the same "stand-up" transform as the forest tufts.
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
function dIceSparkle(x,R,nx,nz,ox,oy){
  const cl=[];for(let k=0;k<9;k++)cl.push([R()*PCS,R()*PCS,30+R()*90]);
  for(let i=0;i<150;i++){const k0=R(),k1=R(),k2=R(),k3=R(),k4=R();let u,v;if(k0<.4){u=k1*PCS;v=k2*PCS;}else{const c=cl[(k1*9)|0],a=k2*6.283,r=c[2]*Math.sqrt(k3);u=c[0]+Math.cos(a)*r;v=c[1]+Math.sin(a)*r;}
    if(!seen(u,v,6,ox,oy))continue;const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_ICE)<.4)continue;
    const r=1+k4*2.4,px=u+ox,py=v+oy,cyan=k3<.3;x.strokeStyle=cyan?'rgba(150,230,255,.7)':'rgba(255,255,255,.75)';x.lineWidth=.9;x.beginPath();
    if(k4>.55){x.moveTo(px-r*1.8,py);x.lineTo(px+r*1.8,py);x.moveTo(px,py-r*1.8);x.lineTo(px,py+r*1.8);x.stroke();}
    else{x.fillStyle=x.strokeStyle;x.beginPath();x.arc(px,py,r*.55,0,6.283);x.fill();}}}
function dIceTufts(x,R,nx,nz,ox,oy){const F=uprF(nx,nz);if(!F)return;
  for(let i=0;i<22;i++){const u=R()*PCS,v=R()*PCS,w=22+R()*26,nb=5+((R()*5)|0),k=R(),sd=R()*9999;if(k>.6||!seen(u,v,60,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_ICE)<.6||vnoise(wx*.09+1,wz*.09-4,PG.seed+510)<.4)continue;
    upr(x,F,u,v,ox,oy,()=>{const q=rng(sd|0);contactShadow(x,w*.5,.25);
      x.fillStyle='rgba(240,248,255,.95)';x.beginPath();x.ellipse(0,1,w*.5,w*.15,0,0,6.283);x.fill();
      for(let b=0;b<nb;b++){const f=nb>1?b/(nb-1)-.5:0,bx=f*w*.7,L=14+q()*16,lean=f*10+(q()-.5)*6;
        for(const[c,s]of[['rgba(88,130,178,.95)',1],['rgba(198,228,248,.95)',.5]]){x.fillStyle=c;x.beginPath();x.moveTo(bx-1.5*s,0);x.quadraticCurveTo(bx+lean*.3,-L*.55,bx+lean,-L);x.quadraticCurveTo(bx+lean*.3+1.5*s,-L*.55,bx+1.5*s,0);x.fill();}
        x.fillStyle='#fff';x.beginPath();x.arc(bx+lean,-L,1.5,0,6.283);x.fill();}});}}
function crystalCluster(x,w,h,base,lite,dark,glow){   // upright faceted crystals, origin at the base
  glowDot(x,0,-h*.45,h*.9,glow,.28);contactShadow(x,w*.7,.3);
  const sh=[[0,0,1],[-.55,-.1,.62],[.5,-.05,.7],[-.25,.1,.46],[.28,.12,.4]];
  for(const[dx,dy,sc]of sh){const cw=w*.26*sc+3,ch=h*sc,bx=dx*w*.5,by=dy*10;
    x.fillStyle=rgba(dark,.97);x.beginPath();x.moveTo(bx,by);x.lineTo(bx+cw,by-ch*.18);x.lineTo(bx+cw*.62,by-ch*.82);x.lineTo(bx,by-ch);x.closePath();x.fill();   // shaded face
    x.fillStyle=rgba(base,.97);x.beginPath();x.moveTo(bx,by);x.lineTo(bx-cw,by-ch*.2);x.lineTo(bx-cw*.6,by-ch*.82);x.lineTo(bx,by-ch);x.closePath();x.fill();   // lit face
    x.fillStyle=rgba(lite,.9);x.beginPath();x.moveTo(bx-cw*.6,by-ch*.82);x.lineTo(bx,by-ch);x.lineTo(bx+cw*.2,by-ch*.84);x.lineTo(bx-cw*.2,by-ch*.7);x.closePath();x.fill();   // bright tip
    x.strokeStyle=rgba(dark,.8);x.lineWidth=1;x.beginPath();x.moveTo(bx,by);x.lineTo(bx,by-ch);x.stroke();}}
function dIceCrystals(x,R,nx,nz,ox,oy){const F=uprF(nx,nz);if(!F)return;
  for(let i=0;i<14;i++){const u=R()*PCS,v=R()*PCS,h=34+R()*46,k=R();if(k>.36||!seen(u,v,90,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_ICE)<.65||vnoise(wx*.06+7,wz*.06,PG.seed+511)<.52)continue;
    upr(x,F,u,v,ox,oy,()=>crystalCluster(x,h*.8,h,[150,214,244],[236,252,255],[70,128,188],[120,210,255]));}}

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
function drawCactus(x,kind,h,w){
  const G=[76,130,84],D=[44,92,62],L=[132,180,112];
  const trunk=(cx,cy,tw,th)=>{const gr=x.createLinearGradient(cx-tw,0,cx+tw,0);gr.addColorStop(0,rgba(L,1));gr.addColorStop(.45,rgba(G,1));gr.addColorStop(1,rgba(D,1));
    x.fillStyle=gr;x.beginPath();x.moveTo(cx-tw,cy);x.lineTo(cx-tw,cy-th+tw);x.arc(cx,cy-th+tw,tw,Math.PI,0);x.lineTo(cx+tw,cy);x.closePath();x.fill();
    x.strokeStyle=rgba(D,.9);x.lineWidth=1;x.stroke();x.strokeStyle='rgba(30,70,46,.5)';for(const f of[-.5,0,.5]){x.beginPath();x.moveTo(cx+f*tw,cy);x.lineTo(cx+f*tw,cy-th+tw*1.2);x.stroke();}
    x.fillStyle='rgba(255,244,200,.8)';for(let k=0;k<th/9;k++){x.fillRect(cx-tw*.7+((k*7)%3)*tw*.7,cy-k*9-4,1.2,1.2);}};
  contactShadow(x,w*1.1,.32);
  if(kind===0){const tw=w*.5;trunk(0,0,tw,h);                         // saguaro with two arms
    const arm=(side,ay,len)=>{const ax=side*tw*1.9;x.fillStyle=rgba(G,1);x.strokeStyle=rgba(D,.9);x.lineWidth=1;const aw=tw*.62;
      x.beginPath();x.moveTo(side*tw*.6,-ay);x.lineTo(ax-side*aw,-ay);x.lineTo(ax-side*aw,-ay-len+aw);x.arc(ax,-ay-len+aw,aw,Math.PI,0,side<0?true:false);x.lineTo(ax+side*aw,-ay+aw*1.4);x.lineTo(side*tw*.6,-ay+aw*1.4);x.closePath();x.fill();x.stroke();};
    arm(-1,h*.42,h*.34);arm(1,h*.58,h*.28);}
  else{const r=w*.62;for(let k=0;k<2;k++){const cx=k?r*.9:0,rr=k?r*.7:r;const gr=x.createRadialGradient(cx-rr*.3,-rr*1.1,rr*.1,cx,-rr*.8,rr*1.1);gr.addColorStop(0,rgba(L,1));gr.addColorStop(.6,rgba(G,1));gr.addColorStop(1,rgba(D,1));
    x.fillStyle=gr;x.beginPath();x.ellipse(cx,-rr*.8,rr,rr*.85,0,0,6.283);x.fill();x.strokeStyle=rgba(D,.9);x.lineWidth=1;x.stroke();
    x.strokeStyle='rgba(30,70,46,.5)';for(const f of[-.55,0,.55]){x.beginPath();x.ellipse(cx,-rr*.8,rr*Math.abs(f)+.01,rr*.85,0,-1.57,1.57);x.stroke();}
    x.fillStyle='#f0a0c0';x.beginPath();x.arc(cx,-rr*1.6,rr*.2,0,6.283);x.fill();}}}
function dCacti(x,R,nx,nz,ox,oy){const F=uprF(nx,nz);if(!F)return;
  for(let i=0;i<10;i++){const u=R()*PCS,v=R()*PCS,h=64+R()*50,w=18+R()*8,kind=R()<.62?0:1,k=R();if(k>.3||!seen(u,v,130,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_DESERT)<.7||desertHard(wx,wz)>.5||vnoise(wx*.07+9,wz*.07-3,PG.seed+611)<.5)continue;
    upr(x,F,u,v,ox,oy,()=>drawCactus(x,kind,kind?w*1.6:h,kind?w:w));}}

// ---------- MUSHROOM HOLLOW ----------
const MUSH_CAPS=[[78,116,240],[158,92,230],[62,196,226],[218,112,230],[112,92,236]];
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
function drawMushroom(x,w,col,sd){
  const q=rng(sd|0),h=w*(.55+q()*.2),sw=w*.2,sh=w*(.45+q()*.35),lite=mixc(col,[255,255,255],.45),dark=mixc(col,[16,10,50],.5),sc=[236,226,255];
  contactShadow(x,w*.55,.34);
  const gs=x.createLinearGradient(-sw,0,sw,0);gs.addColorStop(0,rgba([246,238,255],1));gs.addColorStop(1,rgba([156,140,206],1));
  x.fillStyle=gs;x.beginPath();x.moveTo(-sw*1.2,0);x.quadraticCurveTo(-sw*.7,-sh*.5,-sw*.8,-sh);x.lineTo(sw*.8,-sh);x.quadraticCurveTo(sw*.7,-sh*.5,sw*1.2,0);x.closePath();x.fill();
  x.strokeStyle='rgba(60,40,110,.7)';x.lineWidth=1;x.stroke();
  x.fillStyle=rgba(dark,1);x.beginPath();x.ellipse(0,-sh,w*.5,w*.12,0,0,6.283);x.fill();                        // gills
  const gc=x.createRadialGradient(-w*.15,-sh-h*.8,w*.05,0,-sh-h*.4,w*.6);gc.addColorStop(0,rgba(lite,1));gc.addColorStop(.55,rgba(col,1));gc.addColorStop(1,rgba(dark,1));
  x.fillStyle=gc;x.beginPath();x.moveTo(-w*.5,-sh);x.bezierCurveTo(-w*.52,-sh-h*1.25,w*.52,-sh-h*1.25,w*.5,-sh);x.bezierCurveTo(w*.3,-sh+h*.14,-w*.3,-sh+h*.14,-w*.5,-sh);x.closePath();x.fill();
  x.strokeStyle=rgba(mixc(dark,[0,0,30],.5),.85);x.lineWidth=1.2;x.stroke();
  x.fillStyle='rgba(236,246,255,.88)';for(let k=0;k<4+((q()*3)|0);k++){const a=q()*3.1+.05,rr=q()*.5;x.beginPath();x.ellipse(Math.cos(a+3.14)*w*.34*rr*1.6,-sh-h*(.35+Math.sin(a)*.5*(1-rr*.4)),w*(.04+q()*.05),w*(.03+q()*.03),0,0,6.283);x.fill();}
  x.fillStyle='rgba(255,255,255,.35)';x.beginPath();x.ellipse(-w*.18,-sh-h*.75,w*.14,h*.1,-.5,0,6.283);x.fill();}
function dMushrooms(x,R,nx,nz,ox,oy){const F=uprF(nx,nz);if(!F)return;
  const items=[];
  for(let i=0;i<16;i++){const u=R()*PCS,v=R()*PCS,w=30+R()*38,n=1+((R()*3)|0),ci=(R()*MUSH_CAPS.length)|0,k=R(),sd=R()*99999,J=[R(),R(),R(),R(),R(),R()];if(k>.32||!seen(u,v,120,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_MUSH)<.55||vnoise(wx*.08-2,wz*.08+5,PG.seed+711)<.46)continue;items.push({u,v,w,n,ci,sd,J});}
  items.sort((a,b)=>a.v-b.v);
  for(const t of items){const sub=[];for(let k=0;k<t.n;k++)sub.push({du:(t.J[k*2]-.5)*t.w*1.5,dv:(t.J[k*2+1]-.3)*t.w*.5,w:t.w*(k?(.4+t.J[k]*.35):1),ci:(t.ci+(k?((t.J[k+3]*3)|0):0))%MUSH_CAPS.length});
    sub.sort((a,b)=>a.dv-b.dv);for(const s of sub)upr(x,F,t.u+s.du,t.v+s.dv,ox,oy,()=>drawMushroom(x,s.w,MUSH_CAPS[s.ci],t.sd+s.du));}}

// ---------- UNDERGROUND (teaser) ----------
function dCaveStones(x,R,nx,nz,ox,oy){
  for(let i=0;i<16;i++){const u=R()*PCS,v=R()*PCS,rx=7+R()*20,ry=rx*(.5+R()*.2),rot=(R()-.5)*.7,k=R();if(k>.55||!seen(u,v,rx+6,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_CAVE)<.5)continue;x.save();x.translate(u+ox,v+oy);x.rotate(rot);
    x.fillStyle='rgba(6,4,14,.5)';x.beginPath();x.ellipse(1.5,3,rx,ry,0,0,6.283);x.fill();x.fillStyle='#3d3b54';x.beginPath();x.ellipse(0,0,rx,ry,0,0,6.283);x.fill();
    x.fillStyle='#5c5a7a';x.beginPath();x.ellipse(-rx*.1,-ry*.25,rx*.8,ry*.62,0,0,6.283);x.fill();x.restore();}}
function dCaveGlow(x,R,nx,nz,ox,oy){
  for(let i=0;i<10;i++){const u=R()*PCS,v=R()*PCS,r=50+R()*110,t=R(),rot=R()*3.14;if(!seen(u,v,r*1.3,ox,oy))continue;const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_CAVE)<.4)continue;
    softOval(x,u+ox,v+oy,r,r*.5,rot,t<.5?[10,8,22]:t<.8?[70,130,160]:[130,90,190],t<.5?.16:.07);}}
function dCaveCrystals(x,R,nx,nz,ox,oy){const F=uprF(nx,nz);if(!F)return;
  for(let i=0;i<12;i++){const u=R()*PCS,v=R()*PCS,h=30+R()*50,k=R(),vi=R()<.4;if(k>.5||!seen(u,v,100,ox,oy))continue;
    const[wx,wz]=wxz(nx,nz,u,v);if(biomeW(wx,wz,B_CAVE)<.65||vnoise(wx*.07+1,wz*.07+8,PG.seed+811)<.5)continue;
    upr(x,F,u,v,ox,oy,()=>vi?crystalCluster(x,h*.8,h,[170,120,240],[236,214,255],[84,50,150],[170,120,255]):crystalCluster(x,h*.8,h,[90,206,228],[214,252,255],[34,108,140],[90,220,240]));}}

const BIO_DECOR=[null,[dIceDrifts,dIceCracks,dIceSparkle,dIceTufts,dIceCrystals],[dDesertBlotches,dDuneRipples,dDesertCracks,dDesertPebbles,dDryTufts,dCacti],
  [dGlowBlotches,dSpores,dGlowTufts,dMushrooms],[dCaveGlow,dCaveStones,dCaveCrystals]];
function paintBiomeDecor(x,cx,cz){
  for(let bi=1;bi<NB;bi++){if(biomeRange(cx,cz,bi)<.03)continue;
    BIO_DECOR[bi].forEach((fn,li)=>{for(let nz=cz-1;nz<=cz+1;nz++)for(let nx=cx-1;nx<=cx+1;nx++){
      if(nx<0||nz<0||nx>=PN||nz>=PN)continue;
      fn(x,rng(Math.imul(nx+71,73856093)^Math.imul(nz+53,19349663)^Math.imul(bi*16+li+90,83492791)^Math.imul(PG.seed+9,2654435761)),nx,nz,(nx-cx)*PCS,(nz-cz)*PCS);}});}}
