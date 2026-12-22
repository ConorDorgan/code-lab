// Races against rivals with the player's own runner played by a rival's brain: node rivals-player.cjs [skill] [races].
// Checks the countdown holds everyone still, the places, and that rivals don't pick on the player.
const { open } = require('./lib.cjs');
const [skill = 'normal', races = 6] = process.argv.slice(2);
(async () => {
  const { b, p } = await open({ viewport: { width: 300, height: 200 }, rivals: true });
  const r = await p.evaluate(async ([skill, races]) => {
    editor.stage.renderer.setAnimationLoop(null);
    const load = f => import(new URL(f, location.href)), { Brain } = await load('./rivals.js'), { SKILLS } = await load('./rules-rivals.js'), { Rng } = await load('./rules-rng.js');
    const maps = (await load('./rules.js')).parse(await (await fetch('sections.txt')).text()), out = { moved: 0, me: 0, each: 0, places: [], wrong: 0, unfinished: 0 };
    for (let n = 0; n < races; n++) {
      const rng = new Rng(n + 50), pool = [...maps], pick = [];
      while (pick.length < 3) pick.push(...pool.splice(rng.nextInt(pool.length), 1));
      editor.run(pick.map(m => m.id), { storm: true, seed: n, rivals: 7, skill });
      const g = editor.play, brain = new Brain(SKILLS[skill], new Rng(n + 9)), hits = new Map(g.racers.map(r => [r, 0])), { land } = g.shots;
      let place = 0;
      g.hooks.place = n => { place = n; };
      g.controls = function () { if (this.done) return { mx: 0, mz: 0 }; const go = brain.think(this, this.race); if (go.shove) this.shove(go.shove); return go; };
      g.shots.land = function (owner, w, target, ...rest) { if (hits.has(target)) hits.set(target, hits.get(target) + 1); return land.call(this, owner, w, target, ...rest); };
      const line = g.racers.map(r => [r.x, r.z]);
      g.keys.add('up');
      for (let i = 0; i < 175; i++) { g.press('jump'); g.tick(); }
      g.keys.clear();
      out.moved += g.racers.filter((r, i) => Math.hypot(r.x - line[i][0], r.z - line[i][1]) > 0.01 || r.y !== g.platforms[0].y).length;
      for (let i = 0; i < 60 * 320 && !g.racers.every(r => r.done); i++) g.tick();
      g.draw(0.016);
      out.unfinished += g.racers.filter(r => !r.done).length;
      out.me += hits.get(g);
      out.each += [...hits.values()].reduce((a, b) => a + b, 0) / hits.size;
      out.places.push(place);
      if (g.done && place !== 1 + g.racers.filter(r => r !== g && r.done && r.took < g.took).length) out.wrong++;
    }
    return out;
  }, [skill, +races]);
  console.log(JSON.stringify(r));
  const ok = !r.moved && !r.unfinished && !r.wrong && r.me <= Math.max(4, r.each * 1.8);
  console.log(ok ? 'All good' : 'FAIL');
  process.exitCode = ok ? 0 : 1;
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });
