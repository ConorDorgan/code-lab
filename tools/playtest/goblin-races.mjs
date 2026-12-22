// How often the goblin comes and trips people over many random races, without a browser. node goblin-races.mjs [races] [runners]
// Runners follow the validator's route at a steady pace, never dodge, and go up in the air over gaps. The storm and events are on, for where he mustn't be.
import { readFileSync } from 'node:fs';
import { check, CHECKPOINT, checkpointAt, isIsland, parse, slideOffset } from '../../editor/rules.js';
import { GoblinRules } from '../../editor/rules-goblin.js';
import { Rng } from '../../editor/rules-rng.js';
import { RaceEvents, Storm } from '../../editor/rules-storm.js';

const RACES = Number(process.argv[2]) || 300, RUNNERS = (process.argv[3] || '1,8').split(',').map(Number), TICK = 1 / 60;
const maps = parse(readFileSync(new URL('../../core/Runtime/Resources/sections.txt', import.meta.url), 'utf8')), routes = new Map(maps.map(m => [m, check(m).route]));
const over = (p, r, grow = 0) => Math.abs(r.x - p.x) <= p.w / 2 + grow && Math.abs(r.z - p.z) <= p.l / 2 + grow;

function course(seed) {
  const rng = new Rng(seed), pool = [...maps], pick = [], o = { x: 0, y: 0, z: 0 };
  while (pick.length < 4) pick.push(...pool.splice(rng.nextInt(pool.length), 1));
  const list = [{ ...checkpointAt({ x: 0, y: 0, z: -CHECKPOINT.l }) }], way = [];
  for (const m of pick.sort((a, b) => a.difficulty - b.difficulty)) {
    list.push(...m.pieces.map(p => ({ ...p, x: p.x + o.x, y: p.y + o.y, z: p.z + o.z, checkpoint: isIsland(p) })));
    for (const s of routes.get(m)) if (!s.axis) way.push({ x: s.x.map(v => v + o.x), z: s.z.map(v => v + o.z), y: s.y + o.y });
    Object.assign(o, { x: o.x + m.exit.x, y: o.y + m.exit.y, z: o.z + m.exit.z });
    list.push(checkpointAt(o));
    o.z += CHECKPOINT.l;
  }
  list.forEach((p, i) => Object.assign(p, { phase: i, homeX: p.x }));
  return { list, way };
}

for (const count of RUNNERS) for (const race of [1, 3, 6]) {
  const sum = { came: 0, tripped: 0, dodged: 0, bad: 0, seconds: 0 }, spread = {}, places = Array(count).fill(0);
  for (let seed = 1; seed <= RACES; seed++) {
    const { list, way } = course(seed), rng = new Rng(seed + 1e6), finish = list[list.length - 1].z;
    const goblins = new GoblinRules(seed + 7919, race, list[0].z, finish), events = new RaceEvents(seed, race), storm = new Storm(list.filter(p => p.checkpoint).map(p => p.z));
    const all = Array.from({ length: count }, (_, i) => ({ id: i, x: (i - (count - 1) / 2) * 2, y: 0, z: -6, step: 0, pace: 7.2 + 0.8 * rng.nextDouble(), down: 0, safe: 0, came: 0 }));
    for (let t = 0; t < 400 && all.some(r => r.z < finish); t += TICK) {
      for (const p of list) if (p.kind === 'sliding') p.x = p.homeX + slideOffset(t, p.phase, p.w);
      for (const r of all) {
        r.down = Math.max(0, r.down - TICK);
        r.safe = Math.max(0, r.safe - TICK);
        while (r.step < way.length - 1 && r.z > way[r.step].z[1]) r.step++;
        const s = way[r.step], m = Math.min(3, (s.x[1] - s.x[0]) / 2.5), want = Math.min(s.x[1] - m, Math.max(s.x[0] + m, r.x)) - r.x, speed = r.down ? 2.8 : r.pace;
        const vx = Math.max(-0.7, Math.min(0.7, want * 2)) * speed;
        r.x += vx * TICK;
        r.z += Math.sqrt(speed * speed - vx * vx) * TICK;
        const floor = list.filter(p => p.kind !== 'wall' && over(p, r)).sort((a, b) => Math.abs(a.y - s.y) - Math.abs(b.y - s.y))[0];
        // Never far in one tick, or it would look like a respawn.
        const y = floor ? floor.y : s.y + 1;
        r.y = Math.abs(y - r.y) < 0.3 ? y : r.y + Math.sign(y - r.y) * 0.3;
        r.grounded = !!floor && r.y === y && r.down < 0.8;
      }
      const racing = all.filter(r => r.z < finish);
      events.tick(TICK, racing, list);
      const place = [...racing].sort((a, b) => b.z - a.z);
      for (const e of goblins.tick(TICK, racing.map(r => ({ ...r, open: !r.safe, shielded: false })), list, events.marks, storm.front(t))) {
        const r = all[e.id];
        if (e.kind === 'Appeared') { sum.came++; r.came++; places[place.indexOf(r)]++; }
        if (e.kind === 'Tripped') { sum.tripped++; r.down = 1.1; r.safe = 1.5; }
        if (e.kind === 'Dodged') sum.dodged++;
      }
      for (const g of goblins.goblins) if (!list.some(p => p.kind === 'solid' && Math.abs(p.y - g.y) < 0.01 && over(p, g, 0.001)) || list.some(p => !['solid', 'wall'].includes(p.kind) && Math.abs(p.y - g.y) < 0.31 && over(p, g))) sum.bad++;
      sum.seconds += racing.length * TICK;
    }
    for (const r of all) spread[r.came] = (spread[r.came] || 0) + 1;
  }
  const each = v => +(v / RACES / count).toFixed(2);
  console.log(`race ${race} of 6, ${count} running, ${RACES} races. Per runner: came ${each(sum.came)}, tripped ${each(sum.tripped)}, missed ${each(sum.dodged)}, ${each(sum.seconds)} s.`,
    `Visits per runner: ${Object.entries(spread).map(([n, k]) => `${n}: ${Math.round(k / RACES / count * 100)}%`).join(', ')}.${count > 1 ? ` By place: ${places.map(n => +(n / RACES).toFixed(1)).join(' ')}.` : ''} Bad places: ${sum.bad}.`);
}
