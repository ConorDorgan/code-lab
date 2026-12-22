// How often runners fall or run out of health, and why: node difficulty.mjs [races each] [which: all, solo, field, sections]
// "decent" is a computer that gets 7% of jumps wrong and misjudges a fifth of hammers and dogs, which stands in for a decent
// player. "perfect" reacts at once. solo has nobody else about; field is 8 runners at once, so includes rivals. WHO=decent,hard does just those. THREE_DIR as in sim.mjs.
import { library, M, PERFECT, race, Rng } from './sim.mjs';

const RACES = Number(process.argv[2]) || 40, which = process.argv[3] || 'all', only = process.argv[4]?.split(',');
const EVERYONE = { perfect: PERFECT, hard: 'hard', decent: 'normal', easy: 'easy' }, SKILLS = Object.fromEntries(Object.entries(EVERYONE).filter(([k]) => !process.env.WHO || process.env.WHO.split(',').includes(k)));
const sorted = a => [...a].sort((x, y) => x - y), at = (a, q) => sorted(a)[Math.min(a.length - 1, Math.floor(q * a.length))], mean = a => a.reduce((s, x) => s + x, 0) / (a.length || 1);
const tally = (fails, key) => Object.entries(fails.reduce((t, f) => { t[key(f)] = (t[key(f)] || 0) + 1; return t; }, {})).sort((a, b) => b[1] - a[1]);
const seen = {}; // section: { runs, fails }

export function batch(number, skill, count, races = RACES) {
  const all = [];
  for (let seed = 1; seed <= races; seed++) {
    const maps = M.buildCourse(new Rng(seed * 31 + number).nextULong(), number, 6, library);
    for (const r of race(maps, { seed, race: number, skill: EVERYONE[skill], count })) all.push({ ...r, maps });
  }
  return all;
}
const line = (name, all) => {
  const n = all.map(r => r.fails.length), fails = all.flatMap(r => r.fails), done = all.filter(r => r.done);
  console.log(name.padEnd(16), `median ${at(n, 0.5)}  middle half ${at(n, 0.25)}-${at(n, 0.75)}  mean ${mean(n).toFixed(1)}  (fell ${(fails.filter(f => f.way === 'fell').length / all.length).toFixed(1)}, died ${(fails.filter(f => f.way === 'died').length / all.length).toFixed(1)})`,
    `| 3 to 5: ${Math.round(100 * n.filter(x => x >= 3 && x <= 5).length / n.length)}%, none: ${Math.round(100 * n.filter(x => !x).length / n.length)}% | ${done.length ? Math.round(at(done.map(r => r.took), 0.5)) : '-'} s, ${done.length}/${all.length} finished, blown ahead ${(all.reduce((s, r) => s + r.blown, 0) / all.length).toFixed(2)}, stuck ${all.reduce((s, r) => s + r.rescues, 0)}`);
  console.log(' '.repeat(17) + tally(fails, f => f.cause).map(([k, v]) => `${k} ${(v / all.length).toFixed(2)}`).join(', '));
};
if (which !== 'sections') for (const [mode, count] of [['solo', 1], ['field', 8]]) {
  if (which !== 'all' && which !== mode) continue;
  for (const number of [1, 3, 6]) {
    console.log(`\n${mode === 'solo' ? 'On their own' : 'Eight at once'}, race ${number}`);
    for (const skill of Object.keys(SKILLS)) {
      if (mode === 'field' && skill === 'perfect') continue;
      const all = batch(number, skill, count, count > 1 ? Math.ceil(RACES / 4) : RACES);
      line(skill, all);
      if (skill !== 'decent') continue;
      for (const r of all) for (const m of r.maps) { const s = seen[`${m.id}`] ||= { runs: 0, fails: [] }; s.runs++; s.fails.push(...r.fails.filter(f => f.section === m.id)); }
    }
  }
}
// Every section alone, twice through, with no upgrades and no storm.
if (which === 'all' || which === 'sections') console.log('\nEach section alone, without the storm: fails a run for decent, hard and perfect, and decent\'s causes');
if (which === 'all' || which === 'sections') for (const map of library.filter(m => !only || only.includes(m.id))) {
  const run = skill => Array.from({ length: RACES }, (_, i) => race([map], { seed: i + 1, skill: EVERYONE[skill], storm: false, upgrades: false })[0]);
  const all = run('decent'), fails = all.flatMap(r => r.fails);
  console.log(`${map.difficulty} ${map.id.padEnd(16)} ${['hard', 'perfect'].reduce((t, s) => `${t}  ${mean(run(s).map(r => r.fails.length)).toFixed(2)}`, mean(all.map(r => r.fails.length)).toFixed(2))}  ${Math.round(at(all.map(r => r.took ?? 999), 0.5))} s, ${Math.round(all[0].metres)} m, back ${Math.round(at(fails.map(f => f.back), 0.5) || 0)} m, stuck ${all.reduce((s, r) => s + r.rescues, 0)}, unfinished ${all.filter(r => !r.done).length} | ${tally(fails, f => f.cause).map(([k, v]) => `${k} ${(v / all.length).toFixed(2)}`).join(', ')} | at ${tally(fails, f => f.piece).slice(0, 4).map(([k, v]) => `${k}: ${v}`).join(', ')}`);
}
if (Object.keys(seen).length) { console.log('\nIn those races, fails a run for decent, storm and events included'); for (const [id, s] of Object.entries(seen).sort((a, b) => b[1].fails.length / b[1].runs - a[1].fails.length / a[1].runs)) console.log(id.padEnd(16), (s.fails.length / s.runs).toFixed(2), tally(s.fails, f => f.cause).map(([k, v]) => `${k} ${(v / s.runs).toFixed(2)}`).join(', ')); }
