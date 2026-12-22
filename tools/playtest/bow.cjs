const {open}=require('./lib.cjs');(async()=>{const {b,p}=await open();const S=(process.env.OUT||require('os').tmpdir())+'/';
await p.click('.map >> text="Wall Street"');await p.click('#play');
console.log(await p.evaluate(()=>{const g=editor.play;editor.stage.renderer.setAnimationLoop(null);window.draw=()=>{for(let i=0;i<25;i++)g.draw(.0001);for(let i=0;i<60;i++){editor.stage.camera.position.lerp(editor.stage.camera.position,1)}g.eased=false;g.draw(.001);editor.stage.renderer.render(editor.stage.scene,editor.stage.camera)};
const o=[];const isl=g.platforms.find(q=>q.item);g.respawn(isl);g.pos.z=isl.z-.4;g.tick();g.give('bow');g.tick();o.push(['ammo',g.item?.uses,'dummies',g.opponents.length]);
const d=g.opponents.map(d=>[d.x,d.y,d.z]).filter(d=>d[2]>g.pos.z+5)[0];g.look.yaw=Math.atan2(d[0]-g.pos.x,d[2]-g.pos.z);{const t=g.opponents.find(q=>q.z>g.pos.z+5);g.pos.x=t.x;g.pos.y=t.y;g.pos.z=t.z-12;g.look.yaw=0;g.tick()}g.use();for(let i=0;i<5;i++){g.tick();g.draw(1/60)}g.focus=null;draw();o.push(['arrows',g.gear.bow.arrows.length,'bow',g.gear.bow.mesh.visible]);return JSON.stringify(o)}));
await p.screenshot({path:S+'b1.png'});
console.log(await p.evaluate(()=>{const g=editor.play;let hit=null;for(let i=0;i<120;i++){g.tick();const h=g.opponents.find(d=>d.time);if(h&&!hit){hit=i;break}}for(let i=0;i<14;i++){g.tick();g.draw(1/60)}draw();return 'dummy hit after ticks: '+hit+' ammo '+g.item?.uses+' err'}));
await p.screenshot({path:S+'b2.png'});
await b.close()})().catch(e=>{console.error(e);process.exit(1)})
