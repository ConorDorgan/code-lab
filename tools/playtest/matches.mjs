// Whole matches between 8 computers, in Node: who wins how much, how far apart they finish, and what each upgrade is worth.
// node matches.mjs [matches] [skill], or node matches.mjs upgrades [races] [ids]: the seconds one upgrade saves someone running alone in race 3.
import { library, M, race, Rng } from './sim.mjs';

const mean = a => a.reduce((s, x) => s + x, 0) / (a.length || 1), pct = v => `${Math.round(100 * v)}%`;
if (process.argv[2] === 'upgrades') {
  const RACES = Number(process.argv[3]) || 40, only = process.argv[4]?.split(',');
  const runs = owned => Array.from({ length: RACES }, (_, i) => race(M.buildCourse(new Rng(i + 500).nextULong(), 3, 6, library), { seed: i + 1, race: 3, stats: M.statsFrom(owned) })[0]);
  const base = runs([]);
  console.log('none', `${mean(base.map(r => r.took)).toFixed(0)} s, ${mean(base.map(r => r.fails.length)).toFixed(1)} fails`);
  for (const u of M.UPGRADES.filter(u => !only || only.includes(u.id))) {
    const all = runs([u]), saved = all.map((r, i) => base[i].took - r.took), sd = Math.sqrt(mean(saved.map(s => (s - mean(saved)) ** 2)) / RACES);
    console.log(u.name.padEnd(18), M.RARITIES[u.rarity].padEnd(10), `saves ${mean(saved).toFixed(1)} s, give or take ${sd.toFixed(1)}, ${mean(all.map(r => r.fails.length)).toFixed(1)} fails`);
  }
} else {
  const MATCHES = Number(process.argv[2]) || 6, skill = process.argv[3] || 'normal', ids = [...'abcdefgh'], byRace = {}, most = [], unfinished = {}, winners = [];
  for (let seed = 1; seed <= MATCHES; seed++) {
    const m = new M.Match(ids, seed, library);
    while (m.phase !== 'Finished') {
      const number = m.race, course = m.startRace();
      const all = race(course, { seed: seed * 10 + number, race: number, skill, count: 8, builds: m.players.map(p => M.statsFrom(p.upgrades)) });
      const over = [...all].map((r, i) => ({ ...r, id: ids[i] })).sort((a, b) => a.clock - b.clock), first = over[0].clock;
      for (const wait of [30, 45, 60]) (unfinished[wait] ||= {})[number] = ((unfinished[wait][number]) || 0) + all.filter(r => r.clock > first + wait).length / 8 / MATCHES;
      const row = byRace[number] ||= { first: [], gap: [], fails: [], speed: [] }, places = [...all].map(r => r.took ?? 999).sort((a, b) => a - b);
      row.first.push(first); row.gap.push(places[1] - places[0]); row.fails.push(mean(all.map(r => r.fails.length)));
      for (const r of over) m.finish(r.id, r.clock, (r.took ?? r.clock) - r.clock);
      const win = m.players.find(p => p.id === [...over].sort((a, b) => (a.took ?? 999) - (b.took ?? 999))[0].id);
      row.speed.push([M.statsFrom(win.upgrades).moveSpeed, mean(m.players.map(p => M.statsFrom(p.upgrades).moveSpeed))]);
      winners.push(win.upgrades.map(u => u.id));
      m.endRace(id => (r => r.done ? 0 : r.z)(all[ids.indexOf(id)]));
      if (m.phase === 'Drafting') for (const id of ids) m.pickForRival(id);
    }
    most.push(Math.max(...m.players.map(p => p.wins)));
    const top = m.standings();
    console.log(`match ${seed}: wins ${m.players.map(p => p.wins).join(' ')}, points ${top.map(p => p.points).join(' ')}, winner had ${top[0].upgrades.map(u => u.id).join(', ')}`);
  }
  for (const [n, r] of Object.entries(byRace)) console.log(`race ${n}: first after ${mean(r.first).toFixed(0)} s, ${mean(r.gap).toFixed(0)} s ahead of second, ${mean(r.fails).toFixed(1)} fails each, unfinished after 30/45/60 s: ${[30, 45, 60].map(w => pct(unfinished[w][n])).join(' ')}, winner runs ${mean(r.speed.map(s => s[0])).toFixed(1)} m/s against ${mean(r.speed.map(s => s[1])).toFixed(1)}`);
  console.log(`most races won by one runner in a match: ${most.sort().join(' ')}`);
}
