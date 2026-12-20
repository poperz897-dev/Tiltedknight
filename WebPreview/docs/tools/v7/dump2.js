const {chromium}=require('playwright');const fs=require('fs');
(async()=>{
  const b=await chromium.launch();const p=await b.newPage({viewport:{width:1344,height:768}});
  await p.goto('http://localhost:8123/index.html#grove');await p.waitForTimeout(3000);
  const r=await p.evaluate(()=>{setCam();const out=[];const NX=352,NZ=320,cs=.125,x0=-22,z0=-14;
   for(let j=0;j<NZ;j++)for(let i=0;i<NX;i++){const q=P(SHOW.x+x0+(i+.5)*cs,0,SHOW.z+z0+(j+.5)*cs);out.push(q[0]/dpr,q[1]/dpr);}return {o:out,dpr:dpr,CW:CW,CH:CH};});
  fs.writeFileSync('grid2.json',JSON.stringify(r));console.log(r.o.length,r.dpr,r.CW,r.CH);await b.close();})();
