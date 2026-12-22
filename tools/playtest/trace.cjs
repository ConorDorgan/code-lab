const {open}=require('./lib.cjs');(async()=>{const {b,p}=await open({viewport:{width:900,height:600}});await p.addScriptTag({path:__dirname+'/bot.js'});
for(const n of process.argv.slice(2)){await p.click(`.map >> text="${n}"`);await p.evaluate(()=>document.getElementById('play').click());
console.log('\n'+n+'\n'+await p.evaluate(()=>{const g=editor.play,o=[],tick=g.tick.bind(g);let ls='',st=null,n=0;o.push(editor.result.route.map(s=>s.piece+(s.axis?'w'+s.side+'['+s.x[0]+' z'+s.z+' y'+s.y+']':'')).join(' '));
g.tick=()=>{const f=g.falling;tick();n++;const q=`${n} ${g.pos.x.toFixed(1)},${g.pos.y.toFixed(1)},${g.pos.z.toFixed(1)}`;if(g.motor.state!==ls){ls=g.motor.state;o.push(q+' '+ls)}const s=g.standing?.phase;if(s!==st){st=s;o.push(q+(s===undefined?' air':' on '+(s-1)))}if(g.falling&&!f)o.push(q+' FELL')};
bot(70);const e=o.findIndex(x=>x.includes('FELL'));return [o[0],...o.slice(Math.max(1,e-12),e+1)].join('\n')}));await p.evaluate(()=>document.getElementById('stop').click())}
await b.close()})().catch(e=>{console.error(e);process.exit(1)})
