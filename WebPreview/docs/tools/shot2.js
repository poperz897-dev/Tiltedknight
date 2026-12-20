const {chromium}=require('playwright');
(async()=>{
  const b=await chromium.launch();const p=await b.newPage({viewport:{width:1344,height:768}});
  const errs=[];p.on('pageerror',e=>errs.push(e.message));
  await p.goto('file:///home/claude/proj/tk_pkg/index.html#grove');await p.waitForTimeout(3000);await p.keyboard.press('Tab');
  const shots=[['pan_right',()=>goTo(SHOW.x+16,SHOW.z-4.5)],['pan_up',()=>goTo(SHOW.x-2,SHOW.z+6)],['pan_far',()=>{goTo(-14,-2)}],['zoom_out',()=>{goTo(SHOW.x+.5,SHOW.z-4.5);cam.dist=62}],['back_home',()=>{cam.dist=36;goTo(SHOW.x+.5,SHOW.z-4.5)}]];
  for(const [n,f] of shots){await p.evaluate(f);await p.waitForTimeout(2800);await p.screenshot({path:`v6_${n}.png`});}
  // perf: average frame time over 3s at home view
  const fps=await p.evaluate(()=>new Promise(r=>{let n=0,t0=performance.now();function f(){n++;if(performance.now()-t0>3000)r(n/3);else requestAnimationFrame(f);}requestAnimationFrame(f);}));
  console.log('fps',fps.toFixed(1),'errors',JSON.stringify(errs));await b.close();})();
