// How often the storm and events get a runner, over random races picked as the editor does.
// node storm-races.cjs [races] [race number, 1 to 6] [storm speed to try]
// node storm-races.cjs maps: which maps the bot can finish with one event the whole way. Not all of them with wind, which it's bad at.
const { open } = require('./lib.cjs');
const RACES = Number(process.argv[2]) || 12, RACE = Number(process.argv[3]) || 1, SPEED = Number(process.argv[4]);
const RUNNERS = {
  'storm off': { storm: false }, 'never dodges': {}, dodges: { dodge: true },
  ...Object.fromEntries([3, 5, 8].map(n => [`dodges, ${n} falls`, { dodge: true, falls: n }])), 'slow, 3 falls': { dodge: true, falls: 3, pace: 0.93 }, 'stands still': { idle: true },
};
(async () => {
  const { b, p } = await open();
  await p.evaluate(async speed => {
    window.R = await import(new URL('./rules.js', location.href));
    const { STORM } = await import(new URL('./rules-storm.js', location.href)), { Rng } = await import(new URL('./rules-rng.js', location.href));
    if (speed) STORM.speed = speed;
    const maps = R.parse(await (await fetch('sections.txt')).text());
    window.MAPS = maps.map(m => m.id);
    window.picks = seed => { const rng = new Rng(seed), pool = [...maps], pick = []; while (pick.length < 4) pick.push(...pool.splice(rng.nextInt(pool.length), 1)); return pick.sort((a, b) => a.difficulty - b.difficulty).map(m => m.id); };
  }, SPEED);
  for (const f of ['bot.js', 'storm.js']) await p.addScriptTag({ path: `${__dirname}/${f}` });
  if (process.argv[2] === 'maps') {
    for (const only of ['MoonGravity', 'ButterRain', 'Gust']) for (const id of await p.evaluate(() => MAPS)) {
      const r = await p.evaluate(([id, only]) => race([id], { storm: false, only, limit: 150 }), [id, only]);
      console.log(r.done ? 'ok  ' : 'FAIL', only.padEnd(12), id.padEnd(16), `${r.t} s, ${r.falls} falls`);
    }
    return b.close();
  }
  console.log(`${RACES} races as race ${RACE} of 6. Everything is per race, on average.`);
  for (const [name, how] of Object.entries(RUNNERS)) {
    const all = [];
    for (let i = 0; i < RACES; i++) all.push(await p.evaluate(([seed, how]) => race(picks(seed), how), [i + 1, { seed: i + 1, race: RACE, ...how }]));
    const mean = f => +(all.reduce((s, r) => s + f(r), 0) / RACES).toFixed(1), kinds = ['Lightning', 'Meteors', 'Gust', 'MoonGravity', 'ButterRain'];
    console.log(name.padEnd(16), JSON.stringify({
      done: all.filter(r => r.done).length, seconds: mean(r => r.t), bolts: mean(r => r.bolts), struck: mean(r => r.struck), rocks: mean(r => r.rocks), rockHits: mean(r => r.rockHits),
      stormDeaths: mean(r => r.stormDeaths), otherDeaths: mean(r => r.otherDeaths), falls: mean(r => r.falls), blownAhead: mean(r => r.blown), secondsInStorm: mean(r => r.inStorm),
      racesCaught: all.filter(r => r.inStorm > 0).length, closest: all.map(r => Math.round(r.closest)).sort((a, b) => a - b).join(' '),
    }), kinds.map(k => `${k} ${mean(r => r.events[k] || 0)}${all.some(r => r.fellDuring?.[k]) ? ` (${mean(r => r.fellDuring?.[k] || 0)} fell)` : ''}`).join(', '));
    all.filter(r => !r.done).forEach(r => console.log('  NOT DONE', JSON.stringify(r)));
  }
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });
