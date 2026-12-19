const {chromium}=require('playwright');
(async()=>{
  const [,, url, out, w='1344', h='768']=process.argv;
  const b=await chromium.launch();const p=await b.newPage({viewport:{width:+w,height:+h}});
  p.on('pageerror',e=>console.log('PAGEERR',e.message));p.on('console',m=>{if(m.type()==='error')console.log('CONSOLE',m.text())});
  await p.goto(url);await p.waitForTimeout(4000);
  await p.keyboard.press('Tab');await p.waitForTimeout(2500);
  await p.screenshot({path:out});await b.close();
})();
