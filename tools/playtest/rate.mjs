// How hard each section is, for its hidden rating: node rate.mjs [races each] [ids, or all]
// Counts how often a decent and a strong runner are knocked off or run out of health on it alone, with no upgrades, with two and with five, and
// without the storm, goblin or rivals. SECTIONS and THREE_DIR as in sim.mjs.
import { library, M, race, Rng, upgradesBy } from './sim.mjs';

const RACES = Number(process.argv[2]) || 24, only = process.argv[3] && process.argv[3] !== 'all' ? process.argv[3].split(',') : null;
const mean = a => a.reduce((s, x) => s + x, 0) / (a.length || 1);
const tally = (fails, key) => Object.entries(fails.reduce((t, f) => { t[key(f)] = (t[key(f)] || 0) + 1; return t; }, {})).sort((a, b) => b[1] - a[1]);
for (const map of library.filter(m => !only || only.includes(m.id))) {
  const run = (skill, owned) => Array.from({ length: RACES }, (_, i) => race([map], { seed: i + 1, skill, storm: false, stats: M.statsFrom(upgradesBy(owned + 1, new Rng(i * 97 + 5))) })[0]);
  const rows = ['normal', 'hard'].flatMap(s => [0, 2, 5].map(n => run(s, n))), fails = rows.slice(0, 3).flat().flatMap(r => r.fails), n = RACES * 3;
  const each = rows.map(a => mean(a.map(r => r.fails.length))), took = rows[0].filter(r => r.done).map(r => r.took).sort((a, b) => a - b);
  // Late upgrades count most, as that's when the hardest are played.
  const rating = (each[0] + each[1] + 2 * each[2] + each[3] + each[4] + 2 * each[5]) / 8;
  console.log(`${rating.toFixed(2)} ${map.id.padEnd(18)} decent ${each.slice(0, 3).map(x => x.toFixed(1)).join(' ')}  strong ${each.slice(3).map(x => x.toFixed(1)).join(' ')}  ${Math.round(took[took.length >> 1] ?? 0)} s, ${Math.round(rows[0][0].metres)} m, unfinished ${rows.flat().filter(r => !r.done).length}, stuck ${rows.flat().reduce((s, r) => s + r.rescues, 0)}, boxes ${mean(rows[0].map(r => r.items)).toFixed(1)}/${map.pieces.filter(p => p.item).length} | ${tally(fails, f => f.cause).map(([k, v]) => `${k} ${(v / n).toFixed(2)}`).join(', ')} | at ${tally(fails, f => f.piece).slice(0, 5).map(([k, v]) => `${k}: ${(v / n).toFixed(2)}`).join(', ')}`);
}
