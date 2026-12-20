const {chromium}=require('playwright');const fs=require('fs');
(async()=>{
  const b=await chromium.launch();const p=await b.newPage({viewport:{width:1344,height:768}});
  await p.goto('file:///home/claude/proj/tk_pkg/index.html#grove');await p.waitForTimeout(2500);
  const r=await p.evaluate(()=>{setCam();const out=[];const NX=144,NZ=100,cs=.25,x0=-18,z0=-12;
   for(let j=0;j<NZ;j++)for(let i=0;i<NX;i++){const q=P(SHOW.x+x0+(i+.5)*cs,0,SHOW.z+z0+(j+.5)*cs);out.push(q[0],q[1]);}return out;});
  fs.writeFileSync('grid_screen.json',JSON.stringify(r));console.log(r.length);await b.close();})();
