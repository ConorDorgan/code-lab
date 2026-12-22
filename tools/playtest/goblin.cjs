// Checks the goblin in the real playtest: turns up, trips, laughs, goes, and every way to get away from him. Pictures go to OUT.
// node goblin.cjs [races] [race number, 1 to 6]: then runs that many random races with the bot, dodging, not dodging and without him, and counts.
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/', RACES = Number(process.argv[2] ?? 3), RACE = Number(process.argv[3]) || 1;
const fails = [], ok = (what, good, detail = '') => { console.log(good ? 'ok  ' : 'FAIL', what, detail); if (!good) fails.push(what); };

(async () => {
  const { b, p } = await open();
  await p.evaluate(async () => {
    window.R = await import(new URL('./rules.js', location.href));
    const { Rng } = await import(new URL('./rules-rng.js', location.href)), maps = R.parse(await (await fetch('sections.txt')).text());
    window.picks = seed => { const rng = new Rng(seed), pool = [...maps], pick = []; while (pick.length < 4) pick.push(...pool.splice(rng.nextInt(pool.length), 1)); return pick.sort((a, b) => a.difficulty - b.difficulty).map(m => m.id); };
    window.T = {
      // Runs across a big empty island until he turns up.
      meet(seed = 1, side = null) {
        for (;; seed++) {
          editor.run(['meadow_mile'], { storm: false, seed, race: 1 });
          editor.stage.renderer.setAnimationLoop(null);
          const g = T.g = editor.play, island = g.platforms.filter(q => R.isIsland(q)).sort((a, b) => b.l - a.l)[0];
          Object.assign(T, { island, sounds: {}, notes: [], hits: [] });
          g.hooks.sound = s => { T.sounds[s] = (T.sounds[s] || 0) + 1; };
          const { note } = g.hooks;
          g.hooks.note = (...n) => { T.notes.push(n); note(...n); };
          const hurt = g.hurt;
          g.hurt = function (...a) { T.hits.push(a); hurt.apply(g, a); };
          const long = island.l;
          Object.assign(island, { l: 400, w: 40 });
          island.z += 190;
          island.mesh.scale.z = 400 / long;
          island.mesh.position.z = island.z;
          g.platforms.forEach(q => { if (q !== island) { q.y -= 500; q.mesh.position.y -= 500; } });
          g.opponents.forEach(o => { o.home.y -= 500; o.y -= 500; o.time = 0.01; });
          g.checkpoint = island;
          g.pos = { x: island.x, y: island.y, z: island.z - 180 };
          g.standing = island;
          g.started = true;
          g.keys.add('up');
          // A finish line far away, so all of it counts.
          g.goblins.rules.finish = 1e6;
          for (let i = 0; i < 60 * 42; i++) { g.tick(); if (g.goblins.rules.goblins.length) break; }
          const [goblin] = g.goblins.rules.goblins;
          if (!goblin || (side !== null && goblin.fromSide !== side)) continue;
          T.goblin = goblin;
          g.eased = false; g.focus = null;
          g.draw(0.001);
          return goblin;
        }
      },
      go(seconds, each) { for (let i = 0; i < Math.round(seconds * 60); i++) { each?.(i / 60); T.g.tick(); T.g.draw(1 / 60); } },
      until(test, limit = 5) { for (let i = 0; i < limit * 60 && !test(); i++) { T.g.tick(); T.g.draw(1 / 60); } },
      show() { editor.stage.renderer.render(editor.stage.scene, editor.stage.camera); },
      // Where he is in the picture: -1 to 1 across and up, if he's in it.
      seen() { const { at } = T.view, v = at(T.goblin, 0.4).project(editor.stage.camera); return [v.x, v.y, v.z].map(n => +n.toFixed(2)); },
    };
    T.view = await import(new URL('./view.js', location.href));
  });
  await p.addScriptTag({ path: `${__dirname}/bot.js` });
  const shot = async name => { await p.evaluate(() => T.show()); await p.screenshot({ path: `${OUT}goblin-${name}.png` }); };
  const act = (what, arg) => p.evaluate(what, arg);

  // Pops up, trips, laughs, goes.
  let r = await act(() => { T.meet(1, false); T.go(0.3); return [T.goblin.state, T.sounds, T.seen()]; });
  ok('pops up ahead with a giggle', r[0] === 'Appear' && r[1].goblin_appear === 1 && Math.abs(r[2][0]) < 0.9, JSON.stringify(r));
  await shot('appear');
  r = await act(() => { const { g } = T; T.until(() => T.goblin.state === 'Trip'); T.go(0.08); const before = g.look.yaw; T.until(() => T.goblin.state !== 'Trip'); T.before = before; return [T.goblin.state, g.health.current, +g.motor.stun.toFixed(2), +g.motor.v.y.toFixed(1), T.notes, T.sounds]; });
  ok('trips the runner like a banana would', r[0] === 'Laugh' && r[1] === 95 && r[2] > 1 && r[3] > 3, JSON.stringify(r));
  ok('one taunt', r[4].length === 1, r[4].join());
  await shot('trip');
  r = await act(() => { const { g } = T; T.go(0.95); return [T.goblin.state, T.seen(), g.motor.stun > 0, g.look.yaw === T.before, T.sounds, T.goblin.fz < 0, +(T.goblin.z - g.pos.z).toFixed(1)]; });
  ok('laughs in view while they are still down', r[0] === 'Laugh' && Math.abs(r[1][0]) < 0.8 && Math.abs(r[1][1]) < 0.9 && r[2] && r[5] && r[6] > 1, JSON.stringify(r));
  ok('the camera stays where it was', r[3]);
  await shot('laugh');
  await act(() => { T.g.keys.clear(); T.go(0.75); });
  await shot('laugh-rolling');
  r = await act(() => { T.until(() => T.goblin.state === 'Vanish'); T.go(0.25); return T.goblin.state; });
  await shot('vanish');
  r = await act(() => { T.go(0.4); return [T.g.goblins.shown.size, T.g.goblins.targets.length, T.g.motor.stun]; });
  ok('gone again, and the runner is up', !r[0] && !r[1] && !r[2], r.join(' '));

  // Runs in from the side.
  r = await act(() => { T.meet(1, true); const x = T.goblin.x; T.go(0.3); return [Math.abs(T.goblin.x - x) > 1.5, T.seen()]; });
  ok('scurries in from the side', r[0], JSON.stringify(r[1]));
  await shot('side');

  // Getting away.
  const sulks = s => s === 'ShakeFist' || s === 'FallOver';
  const dodge = async (name, how) => {
    r = await act(how => { const moves = { jump: t => { if (t > 0.58 && !T.up) { T.up = true; T.g.press('jump'); T.g.keys.add('jump'); } }, swerve: t => { if (t > 0.3) T.g.keys.add('right'); }, stop: t => { if (t > 0.3) T.g.keys.delete('up'); } };
      T.up = false; T.meet(3); T.go(1.5, moves[how]); return [T.goblin.state, T.g.health.current, T.sounds]; }, how);
    ok(`${name} works`, sulks(r[0]) && r[1] === 100 && !r[2].goblin_laugh, JSON.stringify(r));
  };
  await dodge('jumping over him', 'jump');
  await dodge('swerving', 'swerve');
  await dodge('stopping', 'stop');
  for (const state of ['ShakeFist', 'FallOver']) {
    await act(state => { for (let seed = 1; ; seed++) { T.meet(seed); T.g.keys.delete('up'); T.g.motor.v.z = 0; T.until(() => !['Appear', 'Trip'].includes(T.goblin.state)); if (T.goblin.state === state) break; } T.go(0.8); }, state);
    await shot(state.toLowerCase());
  }

  // Shields, immunity, and being on the receiving end.
  r = await act(() => { T.meet(2); T.g.effects.shielded = 8; T.until(() => !['Appear', 'Trip'].includes(T.goblin.state)); const s = T.goblin.state; T.go(0.3); return [s, T.g.health.current, T.g.effects.shielded, T.g.motor.stun, T.notes.length, T.sounds.shield_break]; });
  ok('a shield bubble pops and he hurts his foot', r[0] === 'HurtFoot' && r[1] === 100 && !r[2] && !r[3] && !r[4] && r[5] === 1, r.join(' '));
  await shot('shield');
  r = await act(() => { T.meet(2); T.go(1.5, () => { T.g.effects.immune = 1; }); return [T.goblin.state, T.g.health.current]; });
  ok('leaves someone immune alone', sulks(r[0]) && r[1] === 100, r.join(' '));
  r = await act(() => { const g = (T.meet(4), T.g); T.go(0.12); g.give('bow'); g.look.pitch = 0.3; const o = T.goblin, d = Math.atan2(o.x - g.pos.x, o.z - g.pos.z); g.look.yaw = d; g.use(); T.until(() => T.goblin.state === 'Squeal', 0.6); return [T.goblin.state, T.sounds.arrow_hit, T.sounds.goblin_squeal, T.g.health.current]; });
  ok('an arrow makes him squeal', r[0] === 'Squeal' && r[2] === 1, r.join(' '));
  await act(() => T.go(0.15));
  await shot('squeal');
  r = await act(() => { T.go(0.5); return [T.goblin.state, T.g.goblins.shown.size, T.sounds.goblin_trip || 0]; });
  ok('and he goes without tripping anyone', r[1] === 0 && r[2] === 0, r.join(' '));
  r = await act(() => { T.meet(2, false); T.go(0.6); T.g.give('giant_fist'); T.g.look.yaw = 0; T.g.use(); return T.goblin.state; });
  ok('the giant fist gets him too', r === 'Squeal', r);
  r = await act(() => { T.meet(2, false); T.until(() => Math.hypot(T.goblin.x - T.g.pos.x, T.goblin.z - T.g.pos.z) < 1.7); T.g.shots.shove(T.g.me, { x: 0, z: 1 }); return [T.goblin.state, T.sounds.shove_hit]; });
  ok('so does a shove', r[0] === 'Squeal', r.join(' '));
  r = await act(() => { T.meet(2, false); const { g } = T, [target] = g.goblins.targets; g.shots.fire(g.me, 'rope_spear', null, { target }); T.go(0.6); return [T.sounds.goblin_squeal, g.shots.ropes.length, g.goblins.shown.size]; });
  ok('a rope spear pricks him and lets go', r[0] === 1 && r[1] === 0, r.join(' '));
  r = await act(() => {
    let n = 0;
    for (let seed = 1; seed < 40; seed++) {
      T.meet(seed);
      T.g.goblins.targets[0].hit({ x: 0, y: 0, z: 0 }, 5);
      if (!T.g.goblins.rules.drops.length) continue;
      n = seed;
      break;
    }
    T.go(0.35);
    return n;
  });
  await shot('drop');
  r = await act(() => { const d = T.g.goblins.rules.drops[0]; T.g.pos.x = d.x; T.go(1.5); return [T.g.item?.id, T.g.goblins.drops.size, T.sounds.pickup]; });
  ok('sometimes he drops a pick-up', r[0] && r[1] === 0 && r[2] === 1, r.join(' '));

  // Everyone else gets it too.
  r = await act(() => {
    T.meet(5);
    const { g } = T, me = g.me, hits = [];
    const o = { x: g.pos.x + 9, y: g.pos.y, z: g.pos.z, v: { x: 0, y: 0, z: 8 }, grounded: true, open: true, effects: { shielded: 0, covered: 0, tick() {} }, hit(...a) { hits.push(a); this.open = false; }, tick() { this.z += this.v.z / 60; }, draw() {}, dispose() {}, gone: false, health: { current: 100 } };
    g.opponents.push(o);
    g.keys.clear();
    // Straight on to the next visit, with nobody else worth tripping.
    Object.assign(g.goblins.rules, { wait: 0, goblins: [] });
    me.effects.immune = 60;
    T.notes.length = 0;
    for (let i = 0; i < 60 * 40 && !hits.length; i++) { g.tick(); g.draw(1 / 60); }
    return [hits.length, hits[0], T.notes.length, g.goblins.rules.goblins.some(k => k.victim === o && k.state === 'Laugh')];
  });
  ok('trips opponents through hit(), without a message', r[0] === 1 && r[1][1] === 5 && r[1][2] === 1.1 && Math.abs(r[1][0].z - 2.8) < 0.01 && r[2] === 0 && r[3], JSON.stringify(r));

  // Real rivals, from start to finish, while the player stands about. Harder ones see him coming more often.
  for (const skill of ['easy', 'normal', 'hard']) {
    r = await act(skill => {
      const n = { came: 0, tripped: 0, dodged: 0, blocked: 0, atMe: 0, wrongHurt: 0 };
      for (let seed = 1; seed <= 2; seed++) {
        editor.run(picks(seed), { storm: false, seed, race: 3, rivals: 7, skill });
        editor.stage.renderer.setAnimationLoop(null);
        const g = editor.play, { goblins } = g;
        g.hooks.sound = g.hooks.item = () => {};
        g.hooks.note = title => { if (title === 'Goblined!') n.atMe++; };
        for (const [kind, key] of [['Appeared', 'came'], ['Dodged', 'dodged'], ['Blocked', 'blocked']]) { const was = goblins[kind]; goblins[kind] = function (...a) { n[key]++; was.apply(goblins, a); }; }
        const { Tripped } = goblins;
        goblins.Tripped = function (k, who) { n.tripped++; const h = who.health.current; Tripped.call(goblins, k, who); if (Math.abs(h - who.health.current - 5) > 0.01 || who.motor.stun < 1) n.wrongHurt++; };
        for (let i = 0; i < 60 * 150; i++) g.tick();
      }
      return n;
    }, skill);
    ok(`trips ${skill} rivals`, r.came > 10 && r.tripped > 3 && !r.atMe && !r.wrongHurt, JSON.stringify(r));
  }

  // Whole races.
  if (RACES) {
    const race = (seed, how) => act(([seed, how, RACE]) => {
      editor.run(picks(seed), { storm: false, seed, race: RACE, goblins: how !== 'without him' });
      const g = editor.play, { goblins } = g, out = { came: 0, tripped: 0, falls: 0, fellAfter: 0, bad: 0 };
      g.hooks.sound = g.hooks.note = g.hooks.item = () => {};
      g.give = () => {};
      let base = 0, o = { x: 0, y: 0, z: 0 }, last = -99;
      window.ROUTE = [];
      for (const map of g.maps) {
        for (const s of R.check(map).route) if (s.piece >= 0 || !base) ROUTE.push({ ...s, piece: s.piece + base, x: s.x.map(v => v + o.x), z: s.z.map(v => v + o.z), y: s.y + o.y });
        base += map.pieces.length + 1;
        o = { x: o.x + map.exit.x, y: o.y + map.exit.y, z: o.z + map.exit.z + R.CHECKPOINT.l };
      }
      const { Appeared, Tripped } = goblins, tick = g.tick;
      goblins.Appeared = function (k, who) { out.came++; Appeared.call(goblins, k, who); };
      goblins.Tripped = function (k, who) { out.tripped++; last = g.time; Tripped.call(goblins, k, who); };
      g.tick = () => {
        const near = goblins.rules.goblins.find(k => k.state === 'Appear' && k.time > 0.4);
        if (how === 'jumps at him' && near && g.standing && (near.z - g.pos.z) < 2.6) g.press('jump');
        const was = g.falling;
        tick.call(g);
        if (g.falling && !was) { out.falls++; if (g.time - last < 2) out.fellAfter++; }
        for (const k of goblins.rules.goblins) if (!g.platforms.some(q => q.kind === 'solid' && Math.abs(q.y - k.y) < 0.01 && Math.abs(q.x - k.x) <= q.w / 2 && Math.abs(q.z - k.z) <= q.l / 2)
          || g.platforms.some(q => q.kind !== 'solid' && q.kind !== 'wall' && Math.abs(q.y - k.y) < 0.31 && Math.abs(q.x - k.x) <= q.w / 2 && Math.abs(q.z - k.z) <= q.l / 2)) out.bad++;
      };
      const done = bot(300);
      window.ROUTE = null;
      return { ...out, done: done.done, t: done.t };
    }, [seed, how, RACE]);
    for (const how of ['without him', 'never dodges', 'jumps at him']) {
      const all = [];
      for (let i = 0; i < RACES; i++) all.push(await race(i + 1, how));
      const mean = k => +(all.reduce((s, r) => s + r[k], 0) / RACES).toFixed(2);
      console.log(how.padEnd(13), `race ${RACE} of 6, ${RACES} races:`, JSON.stringify({ done: all.filter(r => r.done).length, seconds: mean('t'), came: mean('came'), each: all.map(r => r.came).join(' '), tripped: mean('tripped'), falls: mean('falls'), fellAfterTrip: mean('fellAfter') }));
      ok('never on a bad platform', all.every(r => !r.bad));
    }
  }
  await b.close();
  console.log(fails.length ? `${fails.length} FAILED: ${fails.join('; ')}` : 'All good.');
  process.exit(fails.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
