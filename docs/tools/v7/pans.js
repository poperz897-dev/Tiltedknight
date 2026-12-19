const {chromium}=require('playwright');
(async()=>{const b=await chromium.launch();const p=await b.newPage({viewport:{width:1344,height:768}});
const errs=[];p.on('pageerror',e=>errs.push(e.message));p.on('console',m=>{if(m.type()==='error')errs.push(m.text())});
await p.goto('http://localhost:8123/index.html#grove');await p.waitForTimeout(4500);await p.keyboard.press('Tab');await p.waitForTimeout(1500);
const shots=[['pan_right',()=>{pan.x=16;pan.z=0;}],['pan_up',()=>{pan.x=0;pan.z=18;}],['pan_far',()=>{pan.x=-24;pan.z=-14;}]];
for(const [n,f] of shots){await p.evaluate(f);await p.waitForTimeout(3500);await p.screenshot({path:'pan_'+n+'.png'});}
await p.evaluate(()=>{pan.x=0;pan.z=0;});await p.waitForTimeout(800);
for(let i=0;i<6;i++){await p.mouse.move(672,384);await p.mouse.wheel(0,300);await p.waitForTimeout(150);}
await p.waitForTimeout(3500);await p.screenshot({path:'pan_zoomout.png'});
console.log('errors',JSON.stringify(errs));await b.close();})();
