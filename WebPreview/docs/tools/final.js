const {chromium}=require('playwright');
(async()=>{
  const b=await chromium.launch();const p=await b.newPage({viewport:{width:1344,height:768}});
  const errs=[];p.on('pageerror',e=>errs.push(e.message));p.on('console',m=>{if(m.type()==='error')errs.push(m.text())});
  await p.goto('http://localhost:8765/index.html#grove');await p.waitForTimeout(3500);await p.keyboard.press('Tab');await p.waitForTimeout(1500);
  await p.screenshot({path:'v6_final.png'});
  const det=await p.evaluate(()=>{const h=c=>c.c.toDataURL().length+':'+c.c.toDataURL().slice(-200);const a=genChunk(8,8),b=genChunk(8,8),c=genChunk(9,8),d=genChunk(9,8);return [h(a)===h(b),h(c)===h(d),a.c.toDataURL()===b.c.toDataURL()];});
  const shots=[['pan_right',()=>goTo(SHOW.x+16,SHOW.z-4.5)],['pan_up',()=>goTo(SHOW.x-2,SHOW.z+8)],['pan_far',()=>goTo(-14,-2)],['zoom_out',()=>{goTo(SHOW.x+.5,SHOW.z-4.5);cam.dist=62}]];
  for(const [n,f] of shots){await p.evaluate(f);await p.waitForTimeout(2800);await p.screenshot({path:`v6_${n}.png`});}
  await p.evaluate(()=>{cam.dist=36;goTo(SHOW.x+.5,SHOW.z-4.5)});await p.waitForTimeout(2000);
  const fps=await p.evaluate(()=>new Promise(r=>{let n=0,t0=performance.now();function f(){n++;if(performance.now()-t0>3000)r(n/3);else requestAnimationFrame(f);}requestAnimationFrame(f);}));
  // old stone floor still works + old look still works
  await p.evaluate(()=>{document.getElementById('lk_desert').click()});await p.waitForTimeout(2500);await p.screenshot({path:'v6_look_desert.png'});
  await p.evaluate(()=>{document.getElementById('lk_ref').click()});await p.waitForTimeout(1500);
  await p.evaluate(()=>{document.getElementById('fl_norm').click()});await p.waitForTimeout(2500);await p.screenshot({path:'v6_old_stone.png'});
  console.log('deterministic',JSON.stringify(det),'fps',fps.toFixed(1),'errors',JSON.stringify(errs));await b.close();})();
