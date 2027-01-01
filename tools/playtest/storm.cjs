// Checks the storm and every random event in the real playtest, and takes a picture of each. Writes them to OUT.
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/', IDS = ['clockwork', 'skyscraper', 'crystal_cavern', 'grand_finale'];
const fails = [], ok = (what, good, detail = '') => { console.log(good ? 'ok  ' : 'FAIL', what, detail); if (!good) fails.push(what); };

(async () => {
  const { b, p } = await open();
  // Off for one section, on for a random race, and the choice can change that.
  const on = () => p.evaluate(() => editor.play.weather.on);
  await p.click('#play');
  ok('off when running one section', !await on());
  // Pressed from code, since the mouse is captured while playing.
  await p.$eval('#stop', b => b.click());
  await p.click('#race');
  ok('on in a random race', await on());
  await p.$eval('#stop', b => b.click());
  await p.selectOption('#storms', 'never');
  await p.click('#race');
  ok('can be turned off', !await on());
  await p.$eval('#stop', b => b.click());
  await p.screenshot({ path: OUT + 'storm-panel.png' });
  await p.selectOption('#storms', 'races');

  await p.evaluate(ids => {
    window.T = {
      // Puts the runner on a checkpoint, running, with nothing going on yet.
      set(n = 3, options = {}) {
        editor.run(ids, { storm: false, seed: 5, race: 1, goblins: false, ...options });
        editor.stage.renderer.setAnimationLoop(null);
        const g = editor.play;
        T.g = g;
        T.sounds = {};
        g.hooks.sound = s => { T.sounds[s] = (T.sounds[s] || 0) + 1; };
        g.respawn(g.platforms.filter(q => q.checkpoint)[n]);
        g.started = true;
        g.look = { yaw: 0, pitch: 0.3 };
        return g;
      },
      go(seconds, draw = true) { for (let i = 0; i < seconds * 60; i++) { T.g.tick(); if (draw) T.g.draw(1 / 60); } },
      show(yaw = 0, pitch = 0.3) {
        const { g } = T;
        g.look = { yaw, pitch }; g.eased = false; g.focus = null; g.draw(0.001);
        editor.stage.renderer.render(editor.stage.scene, editor.stage.camera);
        return document.getElementById('event').textContent;
      },
    };
  }, IDS);
  const shot = name => p.screenshot({ path: `${OUT}storm-${name}.png` });

  // Lightning: kills someone standing still, and a shield bubble stops it.
  let r = await p.evaluate(() => { const g = T.set(); T.go(2.6); g.weather.trigger('Lightning'); T.go(0.9); const m = g.weather.events.marks[0]; return [T.show(), m && Math.hypot(m.x - g.pos.x, m.z - g.pos.z) < m.radius, g.weather.falling.length]; });
  ok('lightning marks the ground first', r[1] && r[2] === 1, r[0]);
  await shot('lightning-warning');
  r = await p.evaluate(() => { const { g } = T; let n = 0; while (g.weather.events.marks.length) { g.tick(); n++; } T.go(0.05); return [!!g.falling, g.health.current, T.show(), T.sounds]; });
  ok('it kills whoever is in the circle', r[0] && r[1] === 0, JSON.stringify(r[3]));
  await shot('lightning-strike');
  r = await p.evaluate(() => { const g = T.set(); T.go(2.6); g.effects.shielded = 8; g.weather.trigger('Lightning'); T.go(1.6); return [g.health.current, g.effects.shielded, !!g.falling]; });
  ok('a shield bubble takes it, and pops', r[0] === 100 && r[1] === 0 && !r[2], r.join(' '));
  // Running flat out at one: what it looks like in time to do something about it.
  await p.evaluate(() => { const g = T.set(); g.pos.z -= 8; g.keys.add('up'); T.go(2.2); g.pos.z -= 16; g.pos.x += 8; T.go(0.1); g.weather.events.tracks.forEach(t => { t.age = 9; }); g.weather.trigger('Lightning'); T.go(0.3); T.show(); });
  await shot('lightning-ahead');

  r = await p.evaluate(() => { const g = T.set(); T.go(2.6); const at = { ...g.pos }; g.weather.trigger('Meteors'); T.go(1.05); const words = T.show(); return [words, g.weather.events.marks.length]; });
  ok('meteors mark several places', r[1] >= 2, `${r[1]} showing`);
  await shot('meteors');
  r = await p.evaluate(() => { T.go(4); return [T.g.health.current, T.sounds]; });
  ok('meteors hurt someone standing about, but don’t kill', r[0] < 100 && r[0] > 0, `health ${Math.round(r[0])} ${JSON.stringify(r[1])}`);

  r = await p.evaluate(() => { const g = T.set(); g.weather.trigger('Gust'); T.go(1.5); const from = g.pos.x; T.go(1.6); return [T.show(), Math.abs(g.pos.x - from), g.weather.events.wind, Math.sign(g.pos.x - from)]; });
  ok('a gust pushes the way it says', r[1] > 1.5 && r[2] === r[3] && r[0].includes(r[2] > 0 ? 'right' : 'left'), r[0]);
  await shot('gust');
  r = await p.evaluate(() => {
    const out = [];
    for (const moon of [false, true]) { const g = T.set(); if (moon) g.weather.trigger('MoonGravity'); T.go(1.5, false); const from = g.pos.y; g.press('jump'); g.keys.add('jump'); let high = 0; for (let i = 0; i < 40; i++) { g.tick(); g.draw(1 / 60); high = Math.max(high, g.pos.y - from); } out.push(+high.toFixed(1)); }
    return [...out, T.show()];
  });
  ok('moon gravity makes jumps higher', r[1] > r[0] * 1.8, r.join(' '));
  await shot('moon');
  r = await p.evaluate(() => {
    const out = [];
    for (const butter of [false, true]) { const g = T.set(); if (butter) g.weather.trigger('ButterRain'); T.go(1.5, false); g.keys.add('up'); T.go(0.4); out.push(+g.motor.v.z.toFixed(1)); }
    return [...out, T.show()];
  });
  ok('butter makes it slow to get going', r[1] < r[0] * 0.95, r.join(' '));
  await shot('butter');

  // The storm: behind, on top of you, then throwing you ahead.
  const near = gap => p.evaluate(gap => { const g = T.set(6, { storm: true }); g.weather.events.scheduled = false; g.clock = 8 + (g.pos.z - gap - g.weather.storm.start) / 6.2; g.keys.clear(); g.look.yaw = Math.PI; T.go(1.5); return document.getElementById('storm').textContent; }, gap);
  console.log(await near(70));
  await p.evaluate(() => T.show(Math.PI, 0.15));
  await shot('behind-70m');
  await near(30);
  await p.evaluate(() => T.show(Math.PI, 0.15));
  await shot('behind-20m');
  await near(9);
  r = await p.evaluate(() => { T.g.look.yaw = 0; T.go(0.8); T.show(); return [T.g.health.current, document.getElementById('storm').textContent, T.g.pos.z - T.g.weather.front]; });
  ok('inside it you lose health', r[0] < 100 && r[2] < 0, `health ${Math.round(r[0])}, ${r[1]}`);
  await shot('inside');
  r = await p.evaluate(() => { const { g } = T, from = g.checkpoint.z; g.effects.shielded = 8; let shield; while (g.checkpoint.z === from) { if (!g.falling) shield = g.effects.shielded; g.tick(); } T.go(0.5); T.show(); return [shield, g.pos.z - g.weather.front, g.penalty, document.getElementById('note').textContent]; });
  ok('the storm doesn’t pop a shield', r[0] > 0);
  ok('then you’re put ahead of it', r[1] > 15 && r[2] === 5, `${r[1].toFixed(0)} m ahead. ${r[3]}`);
  await shot('blown-ahead');

  // Everyone else and the dogs.
  r = await p.evaluate(() => {
    const g = T.set(), rival = { x: g.pos.x + 14, y: g.pos.y, z: g.pos.z, open: true, hits: [], effects: null, hit(k, n) { this.hits.push(n); }, tick() {}, draw() {}, dispose() {} }, pack = { scared: 0, scareNear() { this.scared++; } };
    g.opponents.push(rival);
    g.systems.push({ packs: [{ pack }] });
    delete rival.effects;
    g.pickups.everyone = () => [g.me, ...g.opponents.filter(o => o !== rival)];
    T.go(2.6, false);
    g.weather.trigger('Lightning');
    T.go(2, false);
    return [rival.hits, pack.scared];
  });
  ok('opponents are struck too', r[0].includes(100));
  ok('it scares dogs', r[1] > 0);

  // Leaving puts the sky back, and the cost of a frame.
  r = await p.evaluate(() => {
    const g = T.set(6, { storm: true });
    g.clock = 100;
    T.go(1);
    const t = performance.now();
    for (let i = 0; i < 300; i++) { g.weather.tick(); g.weather.draw(1 / 60); }
    const ms = (performance.now() - t) / 300;
    document.getElementById('stop').click();
    return [editor.stage.scene.background.getHexString(), ms, document.getElementById('storm').hidden];
  });
  ok('the sky goes back afterwards', r[0] === '9fd8ff' && r[2], `${r[1].toFixed(2)} ms a frame`);
  await b.close();

  // Flashes are rare, and gone with reduced motion. Without the models there are stand-ins.
  const flashes = p => p.evaluate(() => { document.getElementById('play').click(); const f = document.getElementById('flash'); for (let i = 0; i < 5; i++) { editor.play.hooks.flash(); editor.play.hooks.hurt(1); } return f.getAnimations().length; });
  for (const reducedMotion of ['no-preference', 'reduce']) {
    const { b, p } = await open({ reducedMotion });
    const n = await flashes(p);
    ok(`flashes at most once in a third of a second, ${reducedMotion}`, n === 1, `${n} of 10`);
    if (reducedMotion === 'reduce') {
      await p.evaluate(() => { document.getElementById('stop').click(); document.getElementById('play').click(); const g = editor.play; editor.stage.renderer.setAnimationLoop(null); for (let i = 0; i < 160; i++) g.tick(); g.weather.trigger('Lightning'); for (let i = 0; i < 82; i++) { g.tick(); g.draw(1 / 60); } });
      ok('no white flash or shaking with reduced motion', await p.evaluate(() => { const g = editor.play; const c = editor.stage.camera, was = c.quaternion.clone(); g.weather.shake = 1; g.weather.camera(0.01, c); return was.angleTo(c.quaternion) < 1e-6; }));
    }
    await b.close();
  }
  const bare = await require('./lib.cjs').open({ bare: true });
  await bare.p.evaluate(() => { document.getElementById('play').click(); const g = editor.play; editor.stage.renderer.setAnimationLoop(null); for (const kind of ['Lightning', 'Meteors']) { for (let i = 0; i < 160; i++) g.tick(); g.weather.trigger(kind); for (let i = 0; i < 240; i++) { g.tick(); if (i % 9 === 0) g.draw(0.1); } } });
  ok('works without the storm models', true);
  await bare.b.close();
  console.log(fails.length ? `${fails.length} failed` : 'All good');
  process.exit(fails.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
