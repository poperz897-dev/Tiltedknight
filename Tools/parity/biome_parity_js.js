// Runs the ORIGINAL web game's functions and writes points.csv + expected.csv. (node + playwright; serve WebPreview on :8765)
const {chromium}=require('playwright');const fs=require('fs');
let st=12345;const rnd=()=>{st=(Math.imul(st,1103515245)+12345)>>>0;return st/4294967296;};
const pts=[];
for(let i=0;i<2500;i++)pts.push([-320+rnd()*640,-320+rnd()*640]);
for(let i=0;i<1500;i++)pts.push([-120+rnd()*240,-320+rnd()*190]);   // ice region: exercises the snow dabs
const ints=[];for(let i=0;i<400;i++)ints.push([Math.floor((rnd()-.5)*2000),Math.floor((rnd()-.5)*2000),Math.floor(rnd()*3000)]);
const fl=[];for(let i=0;i<400;i++)fl.push([(rnd()-.5)*300,(rnd()-.5)*300,Math.floor(rnd()*3000)]);
(async()=>{const b=await chromium.launch();const p=await b.newPage();
 await p.goto('http://localhost:8765/index.html');await p.waitForFunction(()=>typeof biomeMix==='function'&&typeof iceCol==='function',null,{timeout:120000});
 const res=await p.evaluate(({pts,ints,fl})=>{
   const L=[];
   for(const[a,b,s]of ints){L.push(['H',a,b,s,hash(a,b,s)].join(','));L.push(['D',a,b,s,dabHash(a,b,s)].join(','));}
   for(const[x,y,s]of fl)L.push(['V',x,y,s,vnoise(x,y,s)].join(','));
   for(const[x,z]of pts){biomeMix(x,z);const w=Array.from(_BW);
     const sl=snowSlab(x,z);
     L.push(['P',x,z,...w,snowH(x,z),snowCover(x,z),...iceCol(x,z),...desertCol(x,z),...mushCol(x,z),...caveCol(x,z),sl?sl[0]:0,sl?sl[1]:0].join(','));}
   const spots=biomeSpots();
   for(let i=0;i<5;i++){const c=i===0?[2,-6]:spots[i];L.push(['J',i,c[0],c[1]].join(','));}
   return L.join('\n');},{pts,ints,fl});
 fs.writeFileSync('expected.csv',res+'\n');
 const pl=[];for(const a of ints){pl.push('H,'+a.join(','));pl.push('D,'+a.join(','));}for(const a of fl)pl.push('V,'+a.join(','));for(const a of pts)pl.push('P,'+a.join(','));for(let i=0;i<5;i++)pl.push('J,'+i+',0');fs.writeFileSync('points.csv',pl.join('\n')+'\n');
 console.log('expected lines',res.split('\n').length);await b.close();})();
