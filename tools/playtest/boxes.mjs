// How many of each section's boxes runners run into without going out of their way: node boxes.mjs [races each] [ids, or all]
// A box counts if anyone comes within reach of it, full hands or not. SECTIONS and THREE_DIR as in sim.mjs.
import { library, race } from './sim.mjs';

const RACES = Number(process.argv[2]) || 10, only = process.argv[3] && process.argv[3] !== 'all' ? process.argv[3].split(',') : null, REACH = 1.6; // as in Race.cs
for (const map of library.filter(m => !only || only.includes(m.id))) {
  const met = {};
  let boxes = [];
  for (let i = 0; i < RACES; i++) {
    const mine = new Set();
    race([map], { seed: i + 1, skill: 'normal', storm: false, watch(r, p) {
      boxes = p.platforms.filter(q => q.item);
      for (const b of boxes) if (Math.hypot(r.pos.x - b.x, r.pos.z - b.z, r.pos.y - b.y) < REACH) mine.add(b.phase);
    } });
    for (const b of mine) met[b] = (met[b] || 0) + 1;
  }
  const shares = boxes.map(b => (met[b.phase] || 0) / RACES);
  console.log(`${Math.round(100 * shares.reduce((a, b) => a + b, 0) / (boxes.length || 1))}% ${map.id.padEnd(22)} ${boxes.map((b, i) => `${b.kind} at ${Math.round(b.z)}: ${Math.round(100 * shares[i])}%`).join(', ')}`);
}
