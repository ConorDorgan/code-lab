// Checks the dog packs in the real playtest and measures how hard a 30x40 m platform of them is.
// node dogs.cjs [runs per kind of runner]. Writes screenshots to OUT.
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/', RUNS = Number(process.argv[2]) || 100;
const MAP = 'section kennels 3 Kennels\npiece solid 0 0 18 36 30\npiece dogs 0 0 56 30 40\nexit 0 0 79';

(async () => {
  const { b, p } = await open();
  // In through the front door: paste the map, load it and pick it from the list.
  await p.click('#open-share');
  await p.fill('#text', MAP);
  await p.click('#import');
  await p.click('.map >> text="Kennels"');
  await p.click('#fit');
  await p.waitForTimeout(500);
  await p.screenshot({ path: OUT + 'dogs-editor.png' });
  console.log(await p.textContent('#status'), '|', await p.evaluate(() => editor.stage.renderer.info.render.calls), 'draw calls in the editor');

  // The add bar makes a big one, with its own note in the panel.
  await p.click('#new');
  await p.click('#add >> text="Dogs"');
  await p.waitForTimeout(300);
  await p.screenshot({ path: OUT + 'dogs-add.png' });
  console.log('added', await p.evaluate(() => { const q = editor.map.pieces.at(-1); return `${q.kind} ${q.w}x${q.l}`; }), '|', (await p.textContent('#inspector')).match(/\d+ dogs/)[0], '|', await p.textContent('#status'));
  await p.click('.map >> text="Kennels"');

  await p.click('#play');
  await p.evaluate(async () => {
    const { DogPack } = await import(new URL('./rules-dogs.js', location.href)), { Rng } = await import(new URL('./rules-rng.js', location.href));
    editor.stage.renderer.setAnimationLoop(null);
    const g = editor.play, dogs = g.systems.find(s => s.packs), yard = dogs.packs[0], island = g.platforms[1], sounds = {};
    g.hooks.sound = n => { sounds[n] = (sounds[n] || 0) + 1; };
    window.D = { g, dogs, yard, sounds };
    window.view = (yaw = 0, pitch = 0.3) => { g.look = { yaw, pitch }; g.eased = false; g.focus = null; g.draw(0.05); editor.stage.renderer.render(editor.stage.scene, editor.stage.camera); };
    // Puts the runner at the start of the platform at full speed, with the dogs at home.
    window.enter = (x, seed) => {
      const fresh = new DogPack(yard.platform, new Rng(seed));
      yard.pack.tracks = [];
      yard.pack.dogs.forEach((d, i) => Object.assign(d, fresh.dogs[i]));
      g.respawn(island);
      Object.assign(g.pos, { x, z: yard.platform.z - 20.3 });
      g.motor.v.z = 8;
      g.look.yaw = 0;
      g.stick = { x: 0, y: 1 };
      g.keys.clear();
    };
    window.sprint = (kind, seed) => {
      const rng = new Rng(seed * 31 + 7), lane = rng.nextDouble() * 20 - 10, front = yard.platform.z - 20, stops = 10 + rng.nextDouble() * 20;
      enter(lane, seed);
      if (kind === 'arrives hurt') g.health.hurt(50);
      let taken = 0, ticks = 0, stopped = 0, hopped = 0;
      const hurt = g.hurt;
      g.hurt = (n, k) => { taken += n; hurt.call(g, n, k); };
      for (; ticks < 60 * 25 && !g.falling && g.pos.z < front + 40; ticks++) {
        g.stick = { x: Math.max(-0.4, Math.min(0.4, (lane - g.pos.x) * 0.3)), y: 1 };
        if (kind === 'stops for 2 s' && g.pos.z > front + stops && stopped < 120) { stopped++; g.stick = { x: 0, y: 0 }; }
        if (kind === 'stands still' && g.pos.z > front + 10) g.stick = { x: 0, y: 0 };
        // Weaves about, never faster than a jog.
        if (kind === 'wanders') g.stick = { x: Math.sin(ticks / 40) * 0.6 - g.pos.x * 0.04, y: 0.5 };
        g.keys.add('jump');
        if (kind === 'hops all the way' && g.standing) g.press('jump');
        // A good player sees a dog duck nearby, takes about 0.15 s to react, then jumps.
        if (kind === 'jumps the lunges') {
          if (yard.pack.dogs.some(d => d.state === 'Crouch' && d.timer < 0.08 && Math.hypot(d.x - g.pos.x, d.z - g.pos.z) < 3.5) && g.standing && g.motor.stun <= 0) { g.press('jump'); hopped++; }
        }
        g.tick();
      }
      g.hurt = hurt;
      return { taken, died: g.health.gone, fell: !!g.falling && !g.health.gone, seconds: ticks / 60 };
    };
  });

  for (const kind of ['straight sprint', 'jumps the lunges', 'hops all the way', 'wanders', 'stops for 2 s', 'arrives hurt', 'stands still']) {
    console.log(kind.padEnd(18), await p.evaluate(([kind, runs]) => {
      const all = Array.from({ length: runs }, (_, i) => sprint(kind, i + 1)), sorted = all.map(r => r.taken).sort((a, b) => a - b);
      const mean = k => (all.reduce((s, r) => s + r[k], 0) / runs).toFixed(1), at = q => sorted[Math.floor(q * (runs - 1))];
      const fell = all.filter(r => r.fell).length;
      return `loses ${mean('taken')} on average (middle ${at(0.5)}, 10-90%: ${at(0.1)}-${at(0.9)}), dies ${Math.round(all.filter(r => r.died).length / runs * 100)}%, ${mean('seconds')} s${fell ? `, ${fell} fell off` : ''}`;
    }, [kind, RUNS]));
  }

  // Pictures: the way in, being chased, and an arrow hitting a dog.
  await p.evaluate(() => { enter(0, 1); D.g.pos.z -= 3; for (let i = 0; i < 2; i++) D.g.tick(); view(); });
  await p.screenshot({ path: OUT + 'dogs-entry.png' });
  await p.evaluate(() => { enter(0, 1); while (!D.yard.pack.dogs.some(d => d.state === 'Lunge')) { D.g.tick(); D.g.draw(1 / 60); } for (let i = 0; i < 6; i++) { D.g.tick(); D.g.draw(1 / 60); } view(0.5, 0.45); });
  await p.screenshot({ path: OUT + 'dogs-chase.png' });
  await p.evaluate(() => { for (let i = 0; i < 70; i++) { D.g.tick(); D.g.draw(1 / 60); } view(Math.PI, 0.35); });
  await p.screenshot({ path: OUT + 'dogs-behind.png' });
  console.log(await p.evaluate(async () => {
    const { Effects } = await import(new URL('./rules-pickups.js', location.href)), { g, dogs, yard } = D, d = yard.pack.dogs[1];
    enter(d.x, 1);
    g.pos.x = d.x; // off the platform, so they're all still
    g.pos.z -= 2;
    g.stick = { x: 0, y: 0 };
    g.motor.v.z = 0;
    g.give('bow');
    g.use();
    let hit = 0;
    for (let i = 0; i < 90 && !hit; i++) { g.tick(); if (yard.pack.dogs.some(d => d.state === 'Scared')) hit = i + 1; }
    const extra = g.opponents.length, out = [`arrow scares a dog after ${hit} ticks`, `${dogs.targets.length} dogs to aim at, ${extra} opponents`];
    // Someone else standing on the platform gets bitten too.
    const rival = { x: 0, y: 0, z: yard.platform.z, open: true, effects: new Effects(), hits: 0, hit(k, n) { this.hits += n; }, tick() {}, draw() {}, dispose() {} };
    g.opponents.push(rival);
    for (let i = 0; i < 300; i++) g.tick();
    g.opponents.pop();
    out.push(`a rival standing there 5 s loses ${rival.hits}`);
    for (let i = 0; i < 900; i++) g.tick();
    out.push(`idle again: ${yard.pack.dogs.every(d => d.state === 'Idle')}`, `sounds ${JSON.stringify(D.sounds)}`);
    // Cost of the dogs, all chasing.
    enter(0, 1);
    for (let i = 0; i < 60; i++) g.tick();
    let t = performance.now();
    for (let i = 0; i < 600; i++) dogs.tick();
    const tick = (performance.now() - t) / 600;
    t = performance.now();
    for (let i = 0; i < 600; i++) dogs.draw(1 / 60);
    out.push(`${tick.toFixed(3)} ms a tick, ${((performance.now() - t) / 600).toFixed(3)} ms to pose`);
    return out.join('\n');
  }));
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });
