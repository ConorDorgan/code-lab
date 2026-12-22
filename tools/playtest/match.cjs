// Plays a whole match much faster than real time, with a computer running for the player, and checks the scores, that
// every upgrade picked reaches the runner, and the screens: node match.cjs [seed] [rivals] [skill]. Pictures go in OUT.
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
const [seed = 7, rivals = 5, skill = 'normal'] = process.argv.slice(2);
const POINTS = [10, 8, 6, 5, 4, 3, 2, 2];
let failed = 0;
const check = (ok, what) => { if (!ok) { failed++; console.log('  FAIL', what); } };

(async () => {
  const { b, p } = await open({ rivals: true });
  const shot = async name => { await p.waitForTimeout(1500); await p.screenshot({ path: `${OUT}${name}.png` }); };
  await p.evaluate(async () => {
    const load = f => import(new URL(f, location.href));
    window.T = { ...await load('./rivals.js'), ...await load('./rules-rivals.js'), ...await load('./rules-rng.js'), ...await load('./rules-match.js') };
  });
  await p.selectOption('#rivals', String(rivals));
  await p.selectOption('#skill', skill);
  await p.evaluate(s => editor.startMatch(s), +seed);
  const totals = {};
  for (let race = 1; race <= 6; race++) {
    const r = await p.evaluate(run, { skill, limit: 420 });
    const s = r.stats;
    console.log(`race ${race} [${r.course}] over after ${r.clock.toFixed(0)} s, you ${r.me.lastPlace}${r.me.time === null ? ' (unfinished)' : ` in ${r.me.time.toFixed(1)}`}, fell ${r.falls}, run ${s.moveSpeed.toFixed(1)} m/s, jump ${s.jumpHeight.toFixed(2)} m, ${r.ms.toFixed(2)} ms/tick`);
    console.log('  ' + r.players.map(q => `${q.id} ${q.lastPlace}. ${q.time === null ? '-' : q.time.toFixed(0)} +${q.lastPoints} =${q.points}`).join(' | '));
    check(r.over, 'the race ended');
    check(r.sameStats, 'everyone runs with the stats their upgrades give');
    const firstTime = Math.min(...r.players.map(q => q.time ?? Infinity));
    check(r.clock <= firstTime + 45.1, 'it ended 45 seconds after the first finisher');
    for (const q of r.players) {
      totals[q.id] = (totals[q.id] || 0) + (q.time === null ? 0 : POINTS[q.lastPlace - 1]) * (race === 6 ? 2 : 1);
      check(totals[q.id] === q.points, `${q.id} has ${q.points} points, expected ${totals[q.id]}`);
    }
    if (race === 2) await shot('results');
    else await p.waitForTimeout(700);
    await p.keyboard.press('Enter');
    if (race === 6) break;
    if (race === 3) await shot('draft'); else await p.waitForTimeout(700);
    const offer = await p.evaluate(() => editor.match.me.offer.map(u => u.id));
    const pick = race % 3;
    if (race === 5) await p.evaluate(() => { editor.match.timer = 0.01; }); // let the clock pick
    else await p.keyboard.press(String(pick + 1));
    await p.waitForTimeout(300);
    const got = await p.evaluate(() => editor.match.match.players.map(q => q.upgrades.map(u => u.id)));
    console.log(`  offered ${offer.join(', ')}; took ${got[0][race - 1]}`);
    check(race === 5 ? offer.includes(got[0][4]) : got[0][race - 1] === offer[pick], 'the chosen upgrade was given');
    check(got.every(g => g.length === race), 'every rival picked too');
    if (race === 3) await shot('picked');
    await p.waitForTimeout(400);
    await p.keyboard.press('Enter');
    await p.waitForFunction(n => editor.match.match.phase === 'Racing' && editor.match.match.race === n, race + 1);
  }
  await p.waitForFunction(() => editor.match.podium);
  await shot('podium');
  const end = await p.evaluate(() => ({ table: [...document.querySelectorAll('#match .line .who')].map(e => e.textContent), names: [...document.querySelectorAll('#match .names span')].map(e => e.textContent), title: document.getElementById('match-title').textContent }));
  const order = Object.entries(totals).sort((x, y) => y[1] - x[1]);
  console.log('podium:', end.names.join(', '), '-', end.title);
  check(end.names.length === Math.min(3, order.length) && (order[0][0] === 'you' ? 'You' : order[0][0]) === end.names[0] || order[0][1] === order[1]?.[1], 'the winner is on top of the podium');
  await p.keyboard.press('Enter');
  await p.waitForFunction(() => editor.match.match.race === 1 && editor.play);
  check(await p.evaluate(() => editor.play.motor.stats.moveSpeed === 8 && !editor.match.me.upgrades.length && !editor.match.me.points), 'playing again starts afresh');
  await p.evaluate(() => document.getElementById('stop').click());
  check(await p.evaluate(() => !editor.play && !editor.match && !document.querySelector('#match *')), 'leaving cleans up');
  await b.close();
  console.log(failed ? `${failed} checks failed` : 'OK');
  process.exitCode = failed ? 1 : 0;
})().catch(e => { console.error(e); process.exit(1); });

/** Runs in the page: one race, up to the results screen. */
function run({ skill, limit }) {
  const game = editor.match, g = editor.play, { match } = game, began = performance.now();
  const brain = g.brain = new T.Brain(T.SKILLS[skill], new T.Rng(match.race * 97));
  let falls = 0, ticks = 0;
  const { sound } = g.hooks;
  g.hooks.sound = n => { if (n === 'fall') falls++; };
  g.controls = () => {
    if (g.done) return { mx: 0, mz: 0 };
    const go = brain.think(g, g.race);
    if (go.use) { g.look.yaw = Math.atan2(g.facing.x, g.facing.z); g.use(); }
    return go;
  };
  const sameStats = match.players.every((p, i) => JSON.stringify((i ? g.opponents[i - 1] : g).motor.stats) === JSON.stringify(T.statsFrom(p.upgrades)));
  while (!game.watch.over && ticks < limit * 60) { g.tick(); ticks++; }
  const ms = (performance.now() - began) / ticks;
  while (!game.screen && game.watch.over) game.frame(0.1);
  g.hooks.sound = sound;
  const plain = ({ id, lastPlace, lastPoints, points, time }) => ({ id, lastPlace, lastPoints, points, time });
  return { course: match.course.map(c => c.id).join(' '), over: game.watch.over, clock: game.watch.clock, falls, ms, sameStats, stats: g.motor.stats, me: plain(game.me), players: match.players.map(plain) };
}
