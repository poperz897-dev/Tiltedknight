const {chromium}=require('playwright');
(async()=>{const b=await chromium.launch();const p=await b.newPage({viewport:{width:1344,height:768}});
p.on('pageerror',e=>console.log('PAGEERR',e.message));
await p.goto('http://localhost:8123/index.html#grove');await p.waitForTimeout(4000);
const r=await p.evaluate(()=>{setCam();const out={};
 for(const [id,sx,by,w] of [['mushroom_group_left',75,720,94],['mushroom_group_right',1295,270,46]]){
  const q=groundAt(sx*dpr,by*dpr),im=PIMG[id],p0={x:q.x,z:q.z,k:0},u=pxu(p0,0);
  out[id]={dx:q.x-SHOW.x,dz:q.z-SHOW.z,k:(w*dpr)/(im.naturalWidth*u),nw:im.naturalWidth,u:u};}
 return out;});
console.log(JSON.stringify(r));await b.close();})();
