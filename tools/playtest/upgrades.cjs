// Tries every upgrade in the real playtest, with and without it, and takes pictures of the hook, umbrella and trampoline.
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
(async () => {
  const { b, p } = await open();
  await p.evaluate(() => editor.stage.renderer.setAnimationLoop(null));
  const results = await p.evaluate(async () => {
    const load = f => import(new URL(f, location.href)), { Play } = await load('./play.js'), { statsFrom, upgrade, UPGRADES } = await load('./rules-match.js'), { parse } = await load('./rules.js');
    const map = parse('section t 1 T\npiece solid 0 0 25 30 50\npiece solid 0 4 70 12 12\npiece dogs 0 -6 100 30 30\nexit 0 -6 130'), quiet = new Proxy({}, { get: () => () => {} });
    let play;
    window.make = (...ids) => {
      play?.dispose();
      play = window.P = new Play(editor.stage, map, statsFrom(ids.map(upgrade)), quiet, { seed: 5, realRespawn: true });
      play.opponents.forEach(o => { o.z = -500; }); // out of the way
      play.pos.z = 10;
      play.standing = play.platforms[1];
      play.effects.immune = 0;
      for (let i = 0; i < 3; i++) play.tick();
      return play;
    };
    const ticks = (g, n, each) => { for (let i = 0; i < n; i++) { g.tick(); each?.(i); } };
    const jump = g => { let top = 0; g.keys.add('jump'); g.press('jump'); ticks(g, 60, () => { top = Math.max(top, g.pos.y); }); return top; };
    const near = (g, x, z) => { const o = g.opponents[0]; o.home = null; Object.assign(o, { x, y: g.pos.y, z, time: 0, platform: g.platforms[1] }); o.effects.immune = 0; return o; };
    const drop = (g, height, hold) => { g.pos.y += height; g.standing = null; if (hold) g.keys.add('jump'); };
    const tries = {
      quick_feet: g => { g.keys.add('up'); ticks(g, 60); return g.motor.v.z; },
      spring_socks: jump, moon_boots: jump,
      air_legs: g => { g.press('jump'); g.keys.add('jump'); ticks(g, 5); g.keys.add('right'); ticks(g, 10); return g.motor.v.x; },
      quick_recovery: g => { g.pos.y = -50; g.standing = null; ticks(g, 2); let n = 0; while (g.falling) { g.tick(); n++; } return n / 60; },
      second_breakfast: g => g.health.current,
      iron_pants: g => { const dogs = g.platforms[3]; g.respawn(dogs); g.effects.immune = 0; const full = g.health.current; for (let i = 0; i < 900 && g.health.current === full; i++) g.tick(); return full - g.health.current; },
      big_pockets: g => { ['banana', 'swap', 'smoke_bomb'].forEach(i => g.give(i)); return (g.item ? 1 : 0) + g.pocket.length; },
      fast_healer: g => { g.hurt(60); ticks(g, 360); return g.health.current; },
      stiff_upper_lip: g => { g.hurt(80); g.keys.add('up'); ticks(g, 60); return g.motor.v.z; },
      lucky_clover: g => { let free = 0; for (let i = 0; i < 300; i++) { g.item = { id: 'energy_drink', uses: 1 }; g.use(); if (g.item) free++; g.item = null; } return free / 3; },
      double_jump: g => { g.keys.add('jump'); g.press('jump'); ticks(g, 20); g.press('jump'); let top = 0; ticks(g, 60, () => { top = Math.max(top, g.pos.y); }); return top; },
      umbrella: g => { drop(g, 12, true); let n = 0; while (!g.standing && n < 900) { g.tick(); n++; } return n / 60; },
      trampoline_butt: g => { const o = near(g, 2, 10); drop(g, 6); let up = 0; ticks(g, 90, () => { up = Math.max(up, o.y); }); return up; },
      grappling_hook: g => { g.pos.z = 48; g.keys.clear(); g.press('hook'); ticks(g, 75); return g.pos.y; },
      rocket_legs: g => { g.keys.add('up'); ticks(g, 60); return g.motor.v.z; },
    };
    tries.racing_shoes = tries.quick_feet;
    // Shoving needs two people.
    if (make().shots) {
      const shoved = (x, z) => g => { const o = near(g, x, g.pos.z + z), at = { x: o.x, z: o.z }; g.look.yaw = 0; g.press('shove'); let far = 0; ticks(g, 40, () => { far = Math.max(far, Math.hypot(o.x - at.x, o.z - at.z)); }); return far; };
      Object.assign(tries, { gym_membership: shoved(0, 1.2), long_arms: shoved(0, 2.5), shockwave: shoved(0, -1.2),
        itchy_palms: g => { g.press('shove'); g.tick(); return g.shoveBack; },
        heavy_boots: g => { const o = near(g, 0, g.pos.z - 1.2); g.shots.shove(o, { x: 0, z: 1 }); const from = g.pos.z; ticks(g, 30); return g.pos.z - from; } });
    }
    return UPGRADES.map(u => [u.name, tries[u.id] ? +tries[u.id](make()).toFixed(2) : null, tries[u.id] ? +tries[u.id](make(u.id)).toFixed(2) : null]);
  });
  let bad = 0;
  for (const [name, without, having] of results) {
    const ok = without !== null && without !== having;
    if (!ok) bad++;
    console.log(name.padEnd(18), String(without).padStart(7), '->', String(having).padStart(7), ok ? '' : without === null ? ' NOT TRIED' : ' NO EFFECT');
  }
  const picture = async (name, ids, script) => {
    await p.evaluate(({ ids, script }) => { const g = make(...ids); new Function('g', script)(g); editor.stage.wide(false); g.eased = false; g.focus = null; document.body.classList.add('playing'); editor.stage.resize(); g.draw(0.016); editor.stage.renderer.render(editor.stage.scene, editor.stage.camera); }, { ids, script });
    await p.screenshot({ path: `${OUT}${name}.png` });
  };
  await picture('hook-aim', ['grappling_hook'], 'g.pos.z=48;for(let i=0;i<3;i++)g.tick();g.draw(0.2)');
  await picture('hook-pull', ['grappling_hook'], 'g.pos.z=48;g.press("hook");for(let i=0;i<14;i++)g.tick();g.look.yaw=0.7');
  await picture('umbrella', ['umbrella'], 'g.pos.y+=8;g.standing=null;g.keys.add("jump");for(let i=0;i<50;i++)g.tick();g.look.yaw=0.5');
  await picture('trampoline', ['trampoline_butt'], 'const o=g.opponents[0];Object.assign(o,{home:null,x:2.5,y:g.pos.y,z:g.pos.z+1});g.pos.y+=6;g.standing=null;for(let i=0;i<52;i++){g.tick();if(i>30)g.draw(0.016)}');
  await b.close();
  console.log(bad ? `${bad} upgrades do nothing or weren't tried` : 'OK');
  process.exitCode = bad ? 1 : 0;
})().catch(e => { console.error(e); process.exit(1); });
