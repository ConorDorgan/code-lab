// Uses every pick-up once, then has an opponent use each one on the player, and checks what happens. Fails loudly.
const assert = require('node:assert/strict'), fs = require('fs'), path = require('path');
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
(async () => {
  const { b, p } = await open();
  await p.selectOption('#stats', 'late'); // has Big Pockets
  await p.click('.map >> text="Wall Street"');
  await p.click('#play');
  await p.evaluate(() => {
    const g = window.g = editor.play;
    editor.stage.renderer.setAnimationLoop(null);
    window.run = n => { for (let i = 0; i < n; i++) g.tick(); };
    window.show = () => { for (let i = 0; i < 6; i++) g.draw(1 / 60); g.eased = false; g.focus = null; g.draw(0.001); editor.stage.renderer.render(editor.stage.scene, editor.stage.camera); };
    // On an island, with somebody `away` metres in front.
    window.meet = away => {
      const p = g.platforms.filter(q => q.checkpoint)[1], o = g.opponents[0];
      g.respawn(p); g.effects.reset(); g.item = null; g.pocket = [];
      g.pickups.bananas.concat(g.pickups.clouds).forEach(t => t.mesh.removeFromParent());
      g.pickups.bananas = []; g.pickups.clouds = [];
      Object.assign(o, o.home, { time: 0.001 }); o.tick(); o.effects.reset();
      g.pos = { x: o.x, y: o.y, z: o.z - away }; g.look = { yaw: 0, pitch: 0.3 }; g.keys.clear();
      g.motor.v = { x: 0, y: 0, z: 0 }; g.motor.facing = { x: 0, z: 1 }; run(1);
      return o;
    };
    window.note = () => document.getElementById('note').textContent;
  });
  const shot = async name => { await p.evaluate(() => show()); await p.screenshot({ path: `${OUT}${name}.png` }); };
  const check = async (name, fn, picture) => {
    const r = await p.evaluate(fn);
    if (picture !== false) await shot(name.replace(/\W+/g, '_'));
    const { ok, ...rest } = r;
    console.log(ok ? 'ok  ' : 'FAIL', name.padEnd(28), JSON.stringify(rest));
    if (!ok) process.exitCode = 1;
  };

  // Every item in the game's list works here, with the same words.
  const items = [...fs.readFileSync(path.join(__dirname, '../../core/Runtime/Items.cs'), 'utf8').matchAll(/new ItemDef\("(\w+)", "(.+?)", "(.+?)"/g)].map(m => m.slice(1, 4));
  const here = await p.evaluate(() => import(new URL('./items.js', location.href)).then(m => Object.entries(m.ITEMS).map(([id, i]) => [id, i.name, i.about])));
  assert.deepEqual([...here].sort(), items.sort());

  await check('box', () => {
    meet(8); const box = g.platforms.find(q => q.item); g.pos = { x: box.x, y: box.y, z: box.z }; run(1);
    return { ok: !!g.item && note().length > 15 && !document.getElementById('note').hidden, got: g.item?.id, note: note() };
  });
  await check('pockets', () => {
    meet(8); g.give('banana'); g.give('air_horn'); const first = g.item.id; g.switchItem(); const second = g.item.id; g.give('swap'); const third = g.item.id;
    return { ok: first === 'banana' && second === 'air_horn' && third === 'swap' && g.pocket.length === 1, hud: document.getElementById('item').textContent };
  });
  await check('banana', () => {
    const o = meet(6); g.give('banana'); g.use(); run(40); const peel = g.pickups.bananas[0], mine = !g.motor.stun;
    g.motor.facing = { x: 0.6, z: 0.8 };
    return { ok: !g.item && !!peel?.on && Math.abs(peel.z - (g.pos.z - 1.2)) < 0.01 && mine, z: peel?.z - g.pos.z };
  });
  await check('banana trips owner later', () => {
    run(60); const peel = g.pickups.bananas[0], health = g.health.current; g.pos.x = peel.x; g.pos.z = peel.z; g.motor.v.z = 8; run(2);
    return { ok: g.motor.stun > 1 && g.health.current < health && !g.pickups.bananas.length, stun: g.motor.stun, v: g.motor.v.z };
  });
  await check('banana trips opponent', () => {
    const o = meet(6); g.give('banana'); g.use(); run(20); const peel = g.pickups.bananas[0]; Object.assign(o, { x: peel.x, y: peel.y, z: peel.z }); run(1);
    return { ok: o.time > 0 && !g.pickups.bananas.length };
  }, false);
  await check('freeze ray', () => {
    const o = meet(12); g.look.yaw = 0.05; g.give('freeze_ray'); g.use(); run(2); return { ok: o.effects.frozen > 1.4 && !o.open && !g.item, left: o.effects.frozen };
  });
  await check('frozen in mid-air', () => {
    const o = meet(5); g.pos.y += 3; g.standing = null; g.motor.v = { x: 0, y: 2, z: 5 }; g.pickups.use('freeze_ray', o, { x: 0, y: 0.51, z: -0.86 });
    const y = g.pos.y; run(80); const held = g.pos.y === y && g.effects.frozen > 0; show(); run(12);
    return { ok: held && !g.effects.frozen && g.pos.z > o.z - 5 && g.motor.v.z > 1, note: note() };
  });
  await check('frozen player', () => { const o = meet(6); g.pickups.use('freeze_ray', o, { x: 0, y: 0, z: -1 }); run(10); g.keys.add('up'); const z = g.pos.z; run(20); g.use(); return { ok: g.effects.frozen > 0.9 && g.pos.z === z, left: g.effects.frozen }; });
  await check('swap', () => {
    const o = meet(20), was = { ...g.pos }, there = o.z; g.give('swap'); g.use(); const swapped = g.pos.z === there && Math.abs(o.z - was.z) < 0.01; run(30);
    return { ok: swapped && !g.item && !!g.standing, z: g.pos.z - was.z };
  });
  await check('swapped by opponent', () => {
    const o = meet(5), next = g.platforms.filter(q => q.checkpoint)[2]; g.respawn(next); g.effects.reset(); run(1);
    const used = g.pickups.use('swap', o), at = g.checkpoint; run(5);
    return { ok: used && g.pos.z < next.z - 20 && at.z < next.z && !!g.standing && o.z === next.z, note: note() };
  });
  await check('swap with nobody ahead', () => {
    meet(5); g.pos.z = g.opponents.at(-1).z + 3; g.standing = g.platforms.at(-1); g.give('swap'); g.use(); return { ok: !!g.item, note: note() };
  }, false);
  await check('energy drink', () => {
    meet(-3); g.keys.add('up'); run(30); const before = g.motor.v.z; g.give('energy_drink'); g.use(); for (let i = 0; i < 40; i++) { g.tick(); g.draw(1 / 60); } const fast = g.motor.v.z;
    return { ok: Math.abs(fast / before - 1.5) < 0.02, before, fast };
  });
  await check('energy drink wears off', () => { run(180); const v = Math.hypot(g.motor.v.x, g.motor.v.z); return { ok: v < 10 && !g.effects.boosted, v }; }, false);
  await check('giant fist', () => {
    const o = meet(3); g.give('giant_fist'); g.use(); const v = { ...o.v }; for (let i = 0; i < 9; i++) { g.tick(); g.draw(1 / 60); }
    return { ok: v.y > 11 && v.z === 5 && !g.item, v };
  });
  await check('giant fist on player', () => {
    const o = meet(3), was = g.pos.z; g.pickups.use('giant_fist', o, { x: 0, y: 0, z: -1 }); run(20);
    return { ok: g.health.current === 80 && g.pos.z < was - 7 && !g.me.open, health: g.health.current, moved: g.pos.z - was };
  });
  await check('first aid kit', () => {
    meet(8); g.give('first_aid_kit'); g.use(); const kept = !!g.item, said = note(); g.hurt(75); g.use();
    return { ok: kept && g.health.current === 85 && !g.item, said };
  });
  await check('shield bubble', () => {
    const o = meet(4); g.give('shield_bubble'); g.use(); show(); g.hurt(30, { x: 9, y: 3, z: 0 }); const kept = g.health.current === 100 && g.motor.v.x === 0; g.hurt(30); const covered = g.health.current === 100;
    run(100); g.hurt(30); const over = g.health.current === 70; meet(4); g.give('shield_bubble'); g.use(); run(30);
    return { ok: kept && covered && over && g.effects.shielded > 7 };
  });
  await check('smoke bomb', () => {
    const o = meet(18), aim = () => g.targets(g.pos).includes(o); const before = aim(); g.give('smoke_bomb'); g.use(); run(5);
    g.pos.z -= 9; const hidden = !aim(); g.give('freeze_ray'); g.use(); run(20);
    return { ok: before && hidden && !o.effects.frozen, before, hidden };
  });
  await check('smoke clears', () => { run(400); return { ok: g.targets(g.pos).includes(g.opponents[0]) && !g.pickups.clouds.length }; }, false);
  await check('smoke from an opponent', () => { const o = meet(9); g.pickups.use('smoke_bomb', o); run(40); return { ok: !g.targets(g.pos).includes(o) }; });
  await check('balloons save a fall', () => {
    meet(8); g.pos.x += 30; g.pos.y -= 4; g.standing = null; g.motor.v = { x: 0, y: -14, z: 0 }; const y = g.pos.y; g.give('balloons'); g.use(); let low = y; for (let i = 0; i < 145; i++) { g.tick(); low = Math.min(low, g.pos.y); }
    return { ok: !g.falling && g.pos.y > y + 4 && low > y - 4, rose: g.pos.y - y, low: low - y };
  });
  await check('air horn', () => {
    const o = meet(7); g.give('air_horn'); g.use(); for (let i = 0; i < 9; i++) { g.tick(); g.draw(1 / 60); } return { ok: o.time > 0 && o.y > o.home.y + 0.5 && !g.item, up: o.y - o.home.y };
  });
  await check('air horn on player', () => {
    const o = meet(7); g.give('banana'); g.give('smoke_bomb'); g.pickups.use('air_horn', o); run(6);
    return { ok: g.item?.id === 'smoke_bomb' && !g.pocket.length && g.pos.y > o.home.y + 0.3 && g.health.current === 100, note: note() };
  });
  await check('immune after a hit', () => {
    const o = meet(3); g.me.hit({ x: 0, y: 0, z: 0 }, 5); const first = g.health.current;
    const used = ['giant_fist', 'air_horn'].map(id => g.pickups.use(id, o, { x: 0, y: 0, z: -1 })); run(92);
    return { ok: first === 95 && !used.includes(true) && g.health.current === 95 && g.me.open };
  }, false);
  await check('respawn clears effects', () => { meet(5); g.effects.boosted = 3; g.effects.shielded = 0; g.pos = { x: 200, y: -200, z: g.pos.z }; g.standing = null; run(60); return { ok: !g.effects.boosted && g.effects.immune > 0.5 && !g.falling, immune: g.effects.immune }; }, false);
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });
