// Uses the real mouse to check aiming and every weapon: turning, right click, left click, lock-on, the rope, being pulled, and Esc.
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
let failed = 0;
const check = (name, ok, extra = '') => { if (!ok) failed++; console.log(ok ? 'ok  ' : 'FAIL', name, extra); };
(async () => {
  const { b, p } = await open();
  // The numbers move at real speed, so wait for things to happen instead of counting frames.
  const until = (f, arg, ms = 15000) => p.waitForFunction(f, arg, { timeout: ms, polling: 50 }).then(() => true, () => false);
  const read = (f, arg) => p.evaluate(f, arg);
  const shot = n => p.screenshot({ path: `${OUT}w-${n}.png` });
  const right = { button: 'right' };
  // Puts the runner in front of the first dummy, looking at its chest, holding something.
  const face = (id, away = 14, off = 0) => read(([id, away, off]) => {
    const g = editor.play, t = g.opponents[0];
    Object.assign(t, t.home); t.health.reset(); t.immuneUntil = t.steadyUntil = 0; t.time = 0; t.effects.reset(); g.effects.reset();
    t.platform.l = 140; // room to stand back
    g.pos = { x: t.x, y: t.y, z: t.z - away }; g.standing = t.platform; g.checkpoint = t.platform; g.motor.reset(); g.health.reset(); g.focus = null; g.falling = 0;
    if (id) g.give(id); else g.item = null;
    g.look.yaw = 0; g.look.pitch = 0.3;
    for (let i = 0; i < 5; i++) { // turn until the crosshair is on them
      const { eye } = g.aim.view(), to = { x: t.x - eye.x, y: t.y + 0.75 - eye.y, z: t.z - eye.z };
      g.look.yaw = Math.atan2(to.x, to.z) + off; g.look.pitch = 0.15 - Math.atan2(to.y, Math.hypot(to.x, to.z));
    }
  }, [id, away, off]);

  const part = process.argv[2]; // guns, rope or mouse, or nothing for all three
  await p.click('.map >> text="Wall Street"');
  await p.click('#play');
  check('the mouse is captured', await until(() => document.pointerLockElement && !editor.play.paused));
  if (!part || part === 'guns') {
  await face(null);
  await p.waitForTimeout(400);
  await shot('hip');

  // Turning. A captured mouse in a headless browser reports made-up movement, so send the movement itself.
  const turned = await read(() => { const was = { ...editor.play.look }; document.dispatchEvent(new MouseEvent('mousemove', { movementX: 100, movementY: -40 })); return [editor.play.look.yaw - was.yaw, editor.play.look.pitch - was.pitch]; });
  check('moving the mouse turns the view without a button', turned[0] > 0.2 && turned[1] < -0.05, turned.map(v => v.toFixed(3)).join(' '));

  // Pistol: right click zooms, slows and tightens; left click hurts; the bar shows.
  await face('pistol');
  await p.keyboard.down('KeyD');
  await p.waitForTimeout(500);
  const hip = await read(() => ({ fov: editor.stage.camera.fov, speed: Math.hypot(editor.play.motor.v.x, editor.play.motor.v.z), gap: parseFloat(document.querySelector('.cross').style.getPropertyValue('--gap')) }));
  await p.mouse.down(right);
  await until(() => editor.play.aim.blend === 1);
  await p.waitForTimeout(400);
  const up = await read(() => ({ fov: editor.stage.camera.fov, speed: Math.hypot(editor.play.motor.v.x, editor.play.motor.v.z), gap: parseFloat(document.querySelector('.cross').style.getPropertyValue('--gap')), facing: editor.play.motor.facing.z }));
  await p.keyboard.up('KeyD');
  check('right click zooms, slows and steadies', up.fov < hip.fov - 10 && up.speed < hip.speed * 0.75 && up.gap < hip.gap / 2 && up.facing > 0.9, JSON.stringify({ hip, up }));
  await face('pistol');
  await p.waitForTimeout(300);
  await face('pistol');
  await p.mouse.down(); await p.waitForTimeout(60); await shot('pistol'); await p.mouse.up();
  check('left click shoots and hurts', await until(() => editor.play.opponents[0].health.current === 88 && editor.play.item.uses === 7), await read(() => editor.play.opponents[0].health.current));
  await p.waitForTimeout(150);
  await shot('pistol-hit');
  await p.mouse.up(right);
  check('letting go goes back', await until(() => editor.play.aim.blend === 0 && Math.abs(editor.stage.camera.fov - 60) < 0.1));

  // Raising the sights keeps the crosshair on the same runner.
  await face('sniper', 40);
  await p.waitForTimeout(100);
  await face('sniper', 40);
  await p.waitForTimeout(100);
  await p.mouse.down(right);
  await until(() => editor.play.aim.blend === 1);
  await p.waitForTimeout(200);
  await shot('scope');
  const beam = await read(() => { const g = editor.play, { eye, way } = g.aim.view(), t = g.opponents[0], k = (t.z - eye.z) / way.z; return [eye.x + way.x * k - t.x, eye.y + way.y * k - t.y - 0.75, !document.querySelector('.scope').hidden, g.runner.visible]; });
  check('the scope opens on the same target', Math.abs(beam[0]) < 0.4 && Math.abs(beam[1]) < 0.7 && beam[2] && !beam[3], JSON.stringify(beam));
  await p.mouse.click(680, 410);
  check('a scoped shot takes 60', await until(() => editor.play.opponents[0].health.current === 40));
  await p.waitForTimeout(120);
  await shot('sniper-hit');
  await p.mouse.up(right);
  await until(() => editor.play.aim.blend === 0);

  // A wall in the way stops it.
  const wall = await read(() => {
    const g = editor.play, t = g.opponents[0];
    Object.assign(t, t.home); t.health.reset(); t.immuneUntil = 0; t.effects.reset();
    const wall = { kind: 'solid', x: t.x, y: t.y + 1.3, z: t.z - 5, w: 6, l: 1, gone: 0 };
    g.platforms.push(wall);
    const before = t.health.current;
    g.shots.fire(g.shots.me, 'sniper', { x: t.x, y: t.y + 0.75, z: t.z }, {});
    const stopped = t.health.current === before;
    g.platforms.pop();
    g.shots.fire(g.shots.me, 'sniper', { x: t.x, y: t.y + 0.75, z: t.z }, {});
    return { ok: stopped && t.health.current === 40, stopped, health: t.health.current, from: g.pos, to: { x: t.x, y: t.y, z: t.z } };
  });
  check('platforms stop shots', wall.ok, JSON.stringify(wall));

  }
  if (!part || part === 'rope') {
  // Rope spear.
  await face('rope_spear', 18);
  await p.waitForTimeout(100);
  await face('rope_spear', 18);
  await p.mouse.click(680, 410);
  await p.waitForTimeout(100);
  check('no lock, no throw', await read(() => editor.play.item.uses === 2 && !editor.play.shots.ropes.length));
  await p.mouse.down(right);
  check('right click locks on', await until(() => editor.play.gear.rope_spear.lock === editor.play.opponents[0] && !document.querySelector('.lock').hidden));
  await p.waitForTimeout(250);
  await shot('lock');
  await p.mouse.click(680, 410);
  check('it sticks', await until(() => editor.play.shots.ropes[0]?.rope.state === 'Pulling'));
  await shot('rope');
  check('and drags them back', await until(() => !editor.play.shots.ropes.length));
  const gap = await read(() => { const g = editor.play, t = g.opponents[0]; return [t.z - g.pos.z, t.x - g.pos.x, t.health.current]; });
  check('to just in front', gap[0] > 0.8 && gap[0] < 4 && Math.abs(gap[1]) < 1.2 && gap[2] === 92, JSON.stringify(gap));
  await shot('rope-end');
  await p.mouse.up(right);

  // The same thing done to the player.
  await face(null, 16);
  await read(() => { const g = editor.play; g.me.immuneUntil = 0; g.effects.reset(); g.shots.fire(g.opponents[0], 'rope_spear', null, { target: g.shots.me }); });
  check('a rival can spear the player', await until(() => editor.play.shots.ropes[0]?.rope.state === 'Pulling'));
  await shot('pulled');
  await until(() => !editor.play.shots.ropes.length);
  const mine = await read(() => { const g = editor.play; return [g.opponents[0].z - g.pos.z, g.health.current]; });
  check('and drag them over', mine[0] > 0 && mine[0] < 4 && mine[1] === 92, JSON.stringify(mine));

  // A shield pops the spear, a wall snaps the rope, and nobody locks on to dogs.
  const odd = await read(() => {
    const g = editor.play, t = g.opponents[0], run = n => { for (let i = 0; i < n; i++) g.tick(); };
    g.motor.reset(); g.effects.reset(); g.effects.shielded = 5; g.me.immuneUntil = 0; g.health.reset();
    const z = g.pos.z = t.home.z - 16;
    g.shots.fire(t, 'rope_spear', null, { target: g.me });
    run(60);
    const shield = !g.effects.shielded && g.health.current === 100 && Math.abs(g.pos.z - z) < 0.1 && !g.shots.ropes.length;
    g.effects.reset(); g.me.immuneUntil = 0;
    g.shots.fire(t, 'rope_spear', null, { target: g.me });
    while (g.shots.ropes[0]?.rope.state === 'Flying') run(1);
    const stuck = !!g.shots.ropes.length, wall = { kind: 'solid', x: g.pos.x, y: g.pos.y + 3, z: g.pos.z + 5, w: 8, l: 1, gone: 0, mesh: g.platforms[1].mesh };
    wall.kind = 'wall'; wall.h = 3;
    g.platforms.push(wall);
    run(40);
    const snapped = !g.shots.ropes.length && g.pos.z < wall.z;
    g.platforms.pop();
    // A stand-in dog, right under the crosshair.
    g.motor.reset(); run(5);
    let hurt = 0;
    const dog = { x: g.pos.x, y: g.pos.y, z: g.pos.z + 6, open: true, hit(_, damage) { hurt += damage; } }, others = g.opponents;
    g.opponents = [];
    g.systems.push({ targets: [dog] });
    g.give('rope_spear'); g.aim.held = true; g.look.yaw = 0; g.look.pitch = 0.15;
    run(30);
    const locked = !!g.gear.rope_spear.lock;
    dog.pull = () => {};
    run(1);
    const could = !!g.gear.rope_spear.lock;
    g.aim.held = false;
    g.shots.fire(g.me, 'pistol', { x: dog.x, y: dog.y + 0.75, z: dog.z });
    run(10);
    g.opponents = others;
    g.systems.pop();
    return { shield, stuck, snapped, locked, could, hurt };
  });
  check('a shield pops it, a wall snaps it', odd.shield && odd.stuck && odd.snapped);
  check('dogs can be shot but not roped', !odd.locked && odd.could && odd.hurt === 12, JSON.stringify(odd));

  // Shove, once the dummy is back on its feet.
  await until(() => editor.play.opponents[0].open);
  await face(null, 1.4);
  await p.waitForTimeout(100);
  await p.keyboard.press('KeyF');
  check('F shoves', await until(() => editor.play.opponents[0].health.current <= 95));
  await shot('shove');

  }
  if (!part || part === 'mouse') {
  // Esc frees the mouse and waits, a click carries on, and a second Esc leaves.
  await p.keyboard.press('Escape');
  check('Esc frees the mouse', await until(() => !document.pointerLockElement && editor.play && !document.getElementById('grab').hidden));
  await shot('click-to-play');
  const held = await read(() => editor.play.time);
  await p.waitForTimeout(300);
  check('and the race waits', await read(t => editor.play.time === t, held));
  await p.waitForTimeout(1500);
  await p.click('#grab');
  check('a click carries on', await until(() => document.pointerLockElement && document.getElementById('grab').hidden));
  await p.keyboard.press('Escape');
  await until(() => !document.pointerLockElement);
  await p.click('#retry');
  check('Restart works', await until(() => document.pointerLockElement && editor.play.clock === 0));
  await read(() => { const g = editor.play, f = g.platforms.find(q => q.finish); g.pos = { x: f.x, y: f.y + 0.5, z: f.z }; g.standing = null; });
  check('finishing frees the mouse for the buttons', await until(() => editor.play.done && !document.pointerLockElement && document.getElementById('grab').hidden));
  await p.click('#again');
  check('Run it again works', await until(() => document.pointerLockElement && !editor.play.done));
  await p.keyboard.press('Escape');
  await until(() => !document.pointerLockElement);
  await p.waitForTimeout(400);
  await p.keyboard.press('Escape');
  check('a second Esc leaves', await until(() => !editor.play));
  }
  await b.close();

  if (!part || part === 'mouse') {
  // No capture allowed: dragging turns the view, a click still shoots, right click still aims.
  const second = await open(), q = second.p;
  await q.evaluate(() => { HTMLElement.prototype.requestPointerLock = () => { document.dispatchEvent(new Event('pointerlockerror')); return Promise.reject(new Error('no')); }; });
  await q.click('#play');
  await q.waitForTimeout(300);
  await q.evaluate(() => editor.play.give('pistol'));
  const yaw = () => q.evaluate(() => editor.play.look.yaw);
  const was = await yaw();
  await q.mouse.move(500, 400); await q.mouse.down(); await q.mouse.move(600, 420, { steps: 5 }); await q.mouse.up();
  check('dragging turns the view if the mouse can’t be captured', Math.abs(await yaw() - was - 0.55) < 0.05 && await q.evaluate(() => editor.play.item.uses === 8), (await yaw()).toFixed(2));
  await q.mouse.down(); await q.mouse.up();
  check('and a click still shoots', await q.evaluate(() => editor.play.item.uses === 7));
  await q.mouse.down(right);
  await q.waitForTimeout(700);
  check('and right click still aims', await q.evaluate(() => editor.play.aim.blend === 1));
  await q.mouse.up(right);
  await q.screenshot({ path: `${OUT}w-drag.png` });
  await second.b.close();
  }
  console.log(failed ? `${failed} failed` : 'All good');
  process.exit(failed ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
