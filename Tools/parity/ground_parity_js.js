// Runs the ORIGINAL web game's forestGround() / groundCol() and writes ground_points.csv + ground_expected.csv. (node + playwright; serve WebPreview on :8765)
const {chromium}=require('playwright');const fs=require('fs');
let st=777;const rnd=()=>{st=(Math.imul(st,1103515245)+12345)>>>0;return st/4294967296;};
const pts=[];
for(let i=0;i<3000;i++)pts.push([6-30+rnd()*60,-16-30+rnd()*60]);       // the clearing, plate edge and paths around SHOW
for(let i=0;i<1500;i++)pts.push([-320+rnd()*640,-320+rnd()*640]);       // whole world, all biomes and blends
for(let i=0;i<500;i++)pts.push([-60+rnd()*120,-60+rnd()*120]);          // forest hub
(async()=>{const b=await chromium.launch();const p=await b.newPage();
 await p.goto('http://localhost:8765/index.html');await p.waitForFunction(()=>typeof groundCol==='function'&&typeof forestGround==='function',null,{timeout:120000});
 const res=await p.evaluate(pts=>pts.map(([x,z])=>{const f=forestGround(x,z),w=groundCol(x,z);return ['G',x,z,...f,...w].join(',');}).join('\n'),pts);
 fs.writeFileSync('ground_expected.csv',res+'\n');
 fs.writeFileSync('ground_points.csv',pts.map(q=>'G,'+q.join(',')).join('\n')+'\n');

 // Compare the local shade sampler with the original browser shadedSprite() field.
 const shadePts=[];
 for(let i=0;i<1800;i++){
   const x=i<1200 ? 6-34+rnd()*68 : -90+rnd()*180;
   const z=i<1200 ? -16-34+rnd()*68 : -90+rnd()*180;
   shadePts.push([x,z]);
 }
 await p.waitForFunction(()=>typeof shadeAt==='function'&&typeof groundColRef==='function');
 // shadeAt() assumes shadeRange() has already initialised its percentile limits,
 // as it is in normal rendering when shadedSprite() requests a shade map.
 await p.evaluate(()=>shadeRange());
 const shadeExpected=await p.evaluate(points=>points.map(([x,z])=>{
   const c=groundColRef(x,z),d=shadeAt(x,z)*sstep(4,26,c[1]-c[0]);
   return ['S',x,z,d].join(',');
 }).join('\n'),shadePts);
 fs.writeFileSync('shade_expected.csv',shadeExpected+'\n');
 fs.writeFileSync('shade_points.csv',shadePts.map(q=>'S,'+q.join(',')).join('\n')+'\n');
 console.log('ground lines',res.split('\n').length,'shade lines',shadeExpected.split('\n').length);
 await b.close();})();
