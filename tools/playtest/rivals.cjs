// Races with computer rivals only, much faster than real time: node rivals.cjs [skill] [part] [parts] [races] [map name].
// Prints how many finish, their times, what makes them fall or run out of health, and how often one had to be rescued.
const { open } = require('./lib.cjs');
const [skill = 'normal', part = 0, parts = 1, races = 2, only = ''] = process.argv.slice(2);
(async () => {
  const { b, p } = await open({ viewport: { width: 300, height: 200 }, rivals: true });
  await p.evaluate(() => editor.stage.renderer.setAnimationLoop(null));
  await p.selectOption('#rivals', '7');
  await p.selectOption('#skill', skill);
  const names = (await p.locator('.map span').allTextContents()).filter((n, i) => only ? n === only : i % parts == part);
  const all = {};
  let bad = 0;
  for (const n of names) {
    await p.click(`.map >> text="${n}"`);
    const r = await p.evaluate(race, { races: +races, limit: 240 });
    const s = r.times.sort((x, y) => x - y);
    if (r.finished < r.ran * 0.9) bad++;
    console.log(`${n.padEnd(16)} ${skill.padEnd(6)} finish ${r.finished}/${r.ran}  time ${[0, 0.5, 1].map(k => s.length ? s[Math.round(k * (s.length - 1))].toFixed(0) : '-').join('/')} s  each: falls ${(r.falls / r.ran).toFixed(1)} deaths ${(r.deaths / r.ran).toFixed(1)}  rescues ${r.rescues}  shoves ${r.shoves} shots ${r.shots} pick-ups ${r.used}/${r.got}  ${r.ms.toFixed(2)} ms/tick`);
    console.log('   ' + Object.entries(r.why).sort((x, y) => y[1] - x[1]).slice(0, 9).map(([k, v]) => `${k} ${v}`).join(', ') + `   hits ${JSON.stringify(r.hurts)}`);
    for (const [k, v] of Object.entries(r.why)) { const c = k.replace(/ \d+>\d+$/, ''); all[c] = (all[c] || 0) + v; }
  }
  console.log('overall', JSON.stringify(all));
  if (bad) { console.log(`FAIL: too few finished on ${bad} maps`); process.exitCode = 1; }
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });

/** Runs in the page. */
function race({ races, limit }) {
  const out = { ran: 0, finished: 0, times: [], falls: 0, deaths: 0, rescues: 0, shoves: 0, shots: 0, used: 0, why: {}, hurts: {}, got: 0, ms: 0 };
  const names = { 30: 'hammer', 12: 'dog or pistol', 20: 'fist', 10: 'bow', 5: 'shove or banana', 60: 'sniper', 8: 'rope' };
  let ticks = 0;
  const began = performance.now(), count = (o, k) => { o[k] = (o[k] || 0) + 1; };
  for (let n = 0; n < races; n++) {
    document.getElementById('play').click();
    const g = editor.play, go = 3;
    g.done = true; // the player sits this one out
    for (const r of g.race.rivals) {
      const hurt = r.hurt.bind(r), sound = r.sound.bind(r), use = r.loseItem.bind(r);
      let last = null;
      r.hurt = (amount, ...rest) => { if (amount && r.effects.shielded + r.effects.covered === 0) { const k = names[amount] || `${amount}`; out.hurts[k] = (out.hurts[k] || 0) + 1; }
        if (amount) last = { amount, on: r.standing?.kind, time: g.time }; hurt(amount, ...rest); };
      r.got = () => { out.got++; };
      r.loseItem = () => { out.used++; use(); };
      r.sound = name => {
        sound(name);
        if (name !== 'fall') return;
        const { route, k } = r.brain, edge = route?.[k + 1] ? ` ${route[k].piece}>${route[k + 1].piece}` : '';
        const by = last && g.time - last.time < 2.5 && (names[last.amount] || `hit for ${last.amount}`);
        if (r.health.gone) { out.deaths++; count(out.why, `died: ${by}`); }
        else { out.falls++; count(out.why, by ? `knocked off: ${by}` : `fell${edge}`); }
      };
      out.ran++;
    }
    if (g.shots) { const { fire, shove } = g.shots; g.shots.fire = function (...a) { out.shots++; return fire.apply(this, a); }; g.shots.shove = function (...a) { out.shoves++; return shove.apply(this, a); }; }
    for (let i = 0; i < 60 * (limit + go) && !g.race.rivals.every(r => r.done); i++) {
      g.tick();
      ticks++;
      for (const r of g.race.rivals) if (r.done && !r.at) { r.at = g.time - go; out.finished++; out.times.push(r.at); }
    }
    out.rescues += g.race.rivals.reduce((s, r) => s + r.rescues, 0);
    document.getElementById('stop').click();
  }
  out.ms = (performance.now() - began) / ticks;
  return out;
}
