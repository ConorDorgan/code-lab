// Run with: node editor/test.mjs
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { check, Motor, parse, stats, write } from './rules.js';

const read = p => readFileSync(new URL(p, import.meta.url), 'utf8');

// Movement matches the recording made by the C# tests.
const m = new Motor(stats({ moveSpeed: 8 * 1.06, airJumps: 1 }));
const pos = { x: 0, y: 0, z: 0 };
read('motor-recording.txt').trim().split('\n').forEach((line, i) => {
  const w = line.split(' '), on = k => w[k] === '1';
  const grounded = pos.y <= 0;
  if (on(6)) m.knockback({ x: 6, y: 5, z: -4 });
  const d = m.step({ mx: +w[0], mz: +w[1], jump: on(2), held: on(3), dive: on(4), grounded, ledge: on(5) ? { height: 1, x: 0, z: 1 } : null }, 1 / 60);
  pos.x += d.x; pos.y = Math.max(0, pos.y + d.y); pos.z += d.z;
  assert.equal(m.state, w[10], `tick ${i}: state`);
  ['x', 'y', 'z'].forEach((a, k) => assert.ok(Math.abs(pos[a] - w[7 + k]) < 0.02, `tick ${i}: ${a} is ${pos[a]}, expected ${w[7 + k]}`));
});

// Maps survive a round trip and can all be finished.
const maps = parse(read('../core/Runtime/Resources/sections.txt'));
assert.deepEqual(parse(maps.map(write).join('\n\n')), maps);
for (const map of maps) assert.ok(check(map).ok, `${map.id} can't be finished`);

// Same limits as SectionValidator's tests.
const exit = (x, y, z) => ({ id: 't', name: 't', difficulty: 1, pieces: [], decor: [], exit: { x, y, z } });
for (const [e, ok] of [[[0, 0, 5], 1], [[0, 0, 5.5], 0], [[0, 1.5, 1], 1], [[0, 1.6, 1], 0], [[16, 0, 1], 0]]) assert.equal(check(exit(...e)).ok, !!ok, String(e));
assert.throws(() => parse('section a 1 A\npiece solid 0 0'), /Line 2/);
console.log(`OK: movement matches the game, ${maps.length} maps finishable`);
