const {chromium}=require('playwright');
(async()=>{
  const A=[['tall_a',30,548],['tall_b',158,598],['tall_a',122,628],['wide',1100,648],['tall_b',1155,640],['tall_a',418,766],['tall_b',1150,150],['tall_a',1212,148],['tall_b',100,185],['tall_a',138,172],['tall_a',1060,600],
   ['m_big',80,697],['m_red',40,672],['m_orange',90,724],['m_orange',1283,262],['m_red',1306,264],['m_orange',213,172],['m_red',234,170],['fern',372,722],['fern',1255,150]];
  const b=await chromium.launch();const p=await b.newPage({viewport:{width:1344,height:768}});
  await p.goto('file:///home/claude/proj/tk_pkg/index.html#grove');await p.waitForTimeout(2500);
  const r=await p.evaluate(A=>{setCam();return A.map(([n,x,y])=>{const q=groundAt(x,y);return [n,+(q.x-SHOW.x).toFixed(2),+(q.z-SHOW.z).toFixed(2)];});},A);
  console.log(JSON.stringify(r));await b.close();})();
