// Run with: node editor/test.mjs
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { aimBow, arrowHits, BOW, check, Motor, parse, stats, write } from './rules.js';

const read = p => readFileSync(new URL(p, import.meta.url), 'utf8');

// Movement matches the recording made by the C# tests.
const m = new Motor(stats({ moveSpeed: 8 * 1.06, airJumps: 1 }));
const pos = { x: 0, y: 0, z: 0 };
read('motor-recording.txt').trim().split('\n').forEach((line, i) => {
  const w = line.split(' '), on = k => w[k] === '1';
  const grounded = pos.y <= 0;
  if (on(6)) m.knockback({ x: 6, y: 5, z: -4 });
  const d = m.step({ mx: +w[0], mz: +w[1], jump: on(2), held: on(3), dive: on(4), grounded, ledge: on(5) ? { height: 1, x: 0, z: 1 } : null, wall: +w[7] ? { x: +w[7], z: 0 } : null }, 1 / 60);
  pos.x += d.x; pos.y = Math.max(0, pos.y + d.y); pos.z += d.z;
  assert.equal(m.state, w[11], `tick ${i}: state`);
  ['x', 'y', 'z'].forEach((a, k) => assert.ok(Math.abs(pos[a] - w[8 + k]) < 0.03, `tick ${i}: ${a} is ${pos[a]}, expected ${w[8 + k]}`));
});

// The finish check matches the C# one on random maps.
const cases = read('reach-recording.txt').trim().split(/\n(?=section)/);
for (const text of cases) assert.equal([...check(parse(text)[0]).reached].sort((a, b) => a - b).join(' '), text.split('# reach ')[1].trim(), text);

// A slightly wide shot at a far-off runner still hits, and one well to the side doesn't.
const shoot = target => {
  const from = { x: 0, y: BOW.shootHeight, z: 0 }, v = aimBow(from, { x: 0, y: target.y * 0.8, z: target.z }, [target]);
  const at = t => ({ x: v.x * t, y: from.y + v.y * t - BOW.gravity * t * t / 2, z: v.z * t });
  for (let i = 0; i < BOW.flightTime * 60; i++) if (arrowHits(at(i / 60), at((i + 1) / 60), target)) return true;
  return false;
};
assert.ok(shoot({ x: 2, y: 3, z: 40 }) && shoot({ x: -1, y: -6, z: 30 }));
assert.ok(!shoot({ x: 8, y: 0, z: 20 }) && !shoot({ x: 0, y: 0, z: 90 }));

// Maps survive a round trip and can all be finished.
const maps = parse(read('../core/Runtime/Resources/sections.txt'));
assert.deepEqual(parse(maps.map(write).join('\n\n')), maps);
for (const map of maps) assert.ok(check(map).ok, `${map.id} can't be finished`);

// Same limits as SectionValidator's tests.
const exit = (x, y, z) => ({ id: 't', name: 't', difficulty: 1, pieces: [], decor: [], exit: { x, y, z } });
for (const [e, ok] of [[[0, 0, 5], 1], [[0, 0, 5.5], 0], [[0, 1.5, 1], 1], [[0, 1.6, 1], 0], [[22, 0, 1], 0]]) assert.equal(check(exit(...e)).ok, !!ok, String(e));
assert.throws(() => parse('section a 1 A\npiece solid 0 0'), /Line 2/);
console.log(`OK: movement matches the game, ${maps.length} maps finishable, ${cases.length} random maps agree`);
