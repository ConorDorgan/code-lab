const { chromium } = require('playwright'); const fs=require('fs'), path=require('path');
// bare leaves out the storm models, to see the stand-ins.
exports.open = async ({bare,...o}={}) => {
  const b = await chromium.launch({args:['--use-gl=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']});
  const c = await b.newContext({viewport:{width:1360,height:820},...o}); const p = await c.newPage();
  p.on('console',m=>{ if(['error','warning'].includes(m.type()) && !/GPU stall|GL Driver/.test(m.text())) console.log('CONSOLE',m.type(),m.text().slice(0,300))}); p.on('pageerror',e=>console.log('PAGEERROR',e.stack.slice(0,500)));
  await p.route('https://cdn.jsdelivr.net/npm/three@0.180.0/**', r=>r.fulfill({path:path.join(process.env.THREE_DIR||path.join(__dirname,'node_modules/three'),r.request().url().split('three@0.180.0/')[1]),contentType:'text/javascript'}));
  await p.route('https://fonts.g*/**', r=>r.abort());
  if(bare) await p.route(/(storm_cloud|lightning_bolt|meteor)\.glb/, r=>r.fulfill({status:404,body:''}));
  await p.goto(`http://localhost:${process.env.PORT||4321}/?editor`); await p.waitForFunction(()=>window.editor,{timeout:40000}); if(!o.rivals) await p.selectOption('#rivals','0'); return {b,p};
};
