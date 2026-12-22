// Run with: node editor/test.mjs
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { check, Motor, parse, stats, write } from './rules.js';
import * as W from './rules-weapons.js';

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

// Weapons match the C# ones: their numbers, where shots go and what they hit, and a whole rope pull.
const near = (a, b, why, by = 0.02) => assert.ok(Math.abs(a - b) <= by, `${why}: ${a}, expected ${b}`);
const points = (w, i) => ({ x: +w[i], y: +w[i + 1], z: +w[i + 2] });
const closeTo = (p, w, i, why) => { const q = points(w, i); for (const k of 'xyz') near(p[k], q[k], `${why} ${k}`); };
const me = { x: 0, y: 0, z: 0 }, dragged = { x: -6, y: 3, z: 24 }, spear = new W.RopeSpear(me, dragged), clear = () => true;
let listed = 0, tick = 0;
read('weapons-recording.txt').trim().split('\n').forEach((line, i) => {
  const w = line.split(' '), why = `weapons-recording.txt line ${i + 1}`;
  if (w[0] === 'weapon') {
    listed++;
    const fields = Object.fromEntries(w.slice(1).map(f => f.split('=')));
    for (const [k, v] of Object.entries(fields)) assert.equal(String(W.WEAPONS[fields.id]?.[k]), v, `${fields.id} ${k}`);
  } else if (w[0] === 'shot') {
    const rolls = [+w[9], +w[10]], target = points(w, 2);
    const s = W.fire({ x: 0, y: 0, z: 0 }, W.WEAPONS[w[1]], points(w, 5), w[8] === '1', [target], () => rolls.shift(), 0);
    closeTo(s.v, w, 11, why);
    let hit = null;
    for (let t = 0; !hit && t <= W.flight(s.w); t += 1 / 60) if (W.touched(s, s.w.speed ? W.shotAt(s, t) : s.from, W.shotAt(s, t + 1 / 60), [target], t + 1 / 60)) hit = W.hitBy(s.w, target, s.v, t);
    assert.equal(!hit, w[14] === 'miss', why);
    if (hit) { assert.equal(hit.damage, +w[14]); closeTo(hit.knockback, w, 15, why); }
  } else {
    me.x += 0.06; me.z += 0.08;
    spear.step(1 / 60, tick++ / 60, { x: 0.6, z: 0.8 }, clear);
    if (spear.pull) for (const k of 'xyz') dragged[k] += spear.pull[k] / 60;
    closeTo(dragged, w, 4, why);
    closeTo(spear.at, w, 7, why);
    assert.equal(spear.state, w[10], why);
  }
});
assert.equal(listed, Object.keys(W.WEAPONS).length);
assert.ok(spear.over);

// A slightly wide arrow at a far-off runner still hits, and one well to the side doesn't.
const shoot = target => {
  const bow = W.WEAPONS.bow, from = { x: 0, y: bow.shootHeight, z: 0 }, s = W.fire({ x: 0, y: 0, z: 0 }, bow, { x: 0, y: from.y + target.y * 0.8, z: target.z }, false, [target], null, 0);
  for (let i = 0; i < W.flight(bow) * 60; i++) if (W.touched(s, W.shotAt(s, i / 60), W.shotAt(s, (i + 1) / 60), [target], 0)) return true;
  return false;
};
assert.ok(shoot({ x: 2, y: 3, z: 40 }) && shoot({ x: -1, y: -6, z: 30 }));
assert.ok(!shoot({ x: 8, y: 0, z: 20 }) && !shoot({ x: 0, y: 0, z: 90 }));

// Shoves reach in front but not behind, and not twice in a row.
{
  const front = { x: 0.5, y: 0, z: 1 }, behind = { x: 0, y: 0, z: -1 }, far = { x: 0, y: 0, z: 5 }, all = [front, behind, far], self = { x: 0, y: 0, z: 0 };
  assert.deepEqual(W.shove(self, { x: 0, z: 1 }, all, 10).map(h => h.target), [front]);
  assert.equal(W.shove(self, { x: 0, z: 1 }, all, 11).length, 0);
  assert.equal(W.cover({ x: 0, y: 1, z: 0 }, { x: 0, y: 0, z: 20 }, { x: -3, y: -5, z: 5 }, { x: 3, y: 3, z: 6 }), 0.25);
}

// Maps survive a round trip and can all be finished.
const maps = parse(read('../core/Runtime/Resources/sections.txt'));
assert.deepEqual(parse(maps.map(write).join('\n\n')), maps);
for (const map of maps) assert.ok(check(map).ok, `${map.id} can't be finished`);

// Same limits as SectionValidator's tests.
const exit = (x, y, z) => ({ id: 't', name: 't', difficulty: 1, pieces: [], decor: [], exit: { x, y, z } });
for (const [e, ok] of [[[0, 0, 5], 1], [[0, 0, 5.5], 0], [[0, 1.5, 1], 1], [[0, 1.6, 1], 0], [[30, 0, 1], 0]]) assert.equal(check(exit(...e)).ok, !!ok, String(e));
assert.throws(() => parse('section a 1 A\npiece solid 0 0'), /Line 2/);
console.log(`OK: movement and ${listed} weapons match the game, ${maps.length} maps finishable, ${cases.length} random maps agree`);
