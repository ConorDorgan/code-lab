const {open}=require('./lib.cjs');const [part,parts]=process.argv.slice(2).map(Number);(async()=>{const {b,p}=await open({viewport:{width:900,height:600}});await p.addScriptTag({path:__dirname+'/bot.js'});await p.evaluate(async()=>{window.R=await import(new URL('./rules.js',location.href))});
const names=(await p.locator('.map span').allTextContents()).filter((_,i)=>i%parts===part);
for(const n of names){await p.click(`.map >> text="${n}"`);await p.evaluate(()=>document.getElementById('play').click());console.log(n.padEnd(16),JSON.stringify(await p.evaluate(()=>bot(150))));await p.evaluate(()=>document.getElementById('stop').click())}
await b.close()})().catch(e=>{console.error(e);process.exit(1)})
