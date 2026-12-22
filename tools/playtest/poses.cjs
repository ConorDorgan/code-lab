// Pictures of each weapon in the runner's hands from the side: running, aiming level, aiming up, and on a wall.
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
(async () => {
  const { b, p } = await open({ viewport: { width: 700, height: 560 } });
  await p.addStyleTag({ content: '#hud,#hint,#note,#item,#health,.cross,.scope,#toast{opacity:0}' });
  await p.click('#play');
  await p.evaluate(() => { editor.stage.renderer.setAnimationLoop(null); });
  for (const id of process.argv.slice(2).length ? process.argv.slice(2) : ['bow', 'pistol', 'sniper', 'rope_spear']) for (const pose of ['run', 'aim', 'up', 'wall']) {
    await p.evaluate(([id, pose]) => {
      const g = editor.play, { camera, renderer, scene } = editor.stage;
      g.respawn(g.platforms[0]); g.give(id); g.look.yaw = 0; g.look.pitch = pose === 'up' ? -0.4 : 0.15;
      g.aim.held = pose === 'aim' || pose === 'up';
      const pick = g.pickAnimation, on = pose === 'wall' ? 'WallRunLeft' : pose === 'run' ? 'Run' : 'Idle';
      g.pickAnimation = () => on;
      for (let i = 0; i < 40; i++) { g.tick(); g.draw(1 / 60); }
      g.pickAnimation = pick;
      g.runner.visible = true;
      const at = g.runner.position;
      camera.fov = 40; camera.updateProjectionMatrix();
      camera.position.set(at.x - 2.2, at.y + 1.5, at.z + 2.2); camera.lookAt(at.x, at.y + 0.85, at.z + 0.2);
      renderer.render(scene, camera);
    }, [id, pose]);
    await p.screenshot({ path: `${OUT}pose-${id}-${pose}.png` });
  }
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });
