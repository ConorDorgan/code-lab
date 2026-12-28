// Run with: node editor/test.mjs
import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { check, GLIDE, Health, isIsland, Motor, parse, REEL, SPRING, stats, write } from './rules.js';
import { findHook, HOOK, launch, LAUNCH, Match, RARITIES, statsFrom, upgrade, UPGRADES, useIsFree } from './rules-match.js';
import * as W from './rules-weapons.js';
import { DogPack } from './rules-dogs.js';
import { Effects, freezeTarget, inEarshot, lift, PICKUP, PICKUPS, punch, rollItem, slip, smokeHides, swapTarget, trips, weightFor } from './rules-pickups.js';
import { GoblinRules, isMoving } from './rules-goblin.js';
import { Rng } from './rules-rng.js';
import { aimError, pickTarget, RESCUE_AFTER, SKILLS, wantsItem } from './rules-rivals.js';
import { RaceEvents, Storm } from './rules-storm.js';
import { SOUNDS } from './sound.js';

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

// The dogs do exactly what they do in C#.
const pack = new DogPack({ x: 3, y: 2, z: 20, w: 30, l: 40 }, new Rng(2024));
let bitten = 0;
read('dogs-recording.txt').trim().split('\n').forEach((line, i) => {
  const w = line.split(' '), a = { id: 'a', x: +w[0], y: +w[1], z: +w[2] }, b = { id: 'b', x: +w[3], y: +w[4], z: +w[5] };
  if (w[6] === 'bang') pack.scareNear(a, 9);
  const bites = pack.tick(1 / 60, [a, b]), want = w[7] === '-' ? [] : w[7].split(',').map(t => t.split(':'));
  assert.deepEqual(bites.map(t => [t.id, pack.dogs.indexOf(t.dog)]), want.map(t => [t[0], +t[1]]), `dogs tick ${i}: bites`);
  bites.forEach((t, k) => assert.ok(Math.abs(t.knockback.x - want[k][2]) < 0.002 && Math.abs(t.knockback.z - want[k][3]) < 0.002, `dogs tick ${i}: knockback`));
  bitten += bites.length;
  w.slice(8).forEach((text, k) => {
    const [state, ...at] = text.split(':'), d = pack.dogs[k];
    assert.equal(d.state, state, `dogs tick ${i}: dog ${k}`);
    ['x', 'y', 'z'].forEach((axis, n) => assert.ok(Math.abs(d[axis] - at[n]) < 0.002, `dogs tick ${i}: dog ${k} ${axis} is ${d[axis]}, expected ${at[n]}`));
  });
});
assert.ok(bitten > 10, 'the recording has bites in it');
const kennels = parse('section kennels 3 Kennels\npiece dogs 0 0 23 30 40\nexit 0 0 46')[0];
assert.ok(check(kennels).ok && !isIsland(kennels.pieces[0]));
assert.deepEqual(parse(write(kennels))[0], kennels);

// Upgrades, whole matches and the special abilities match the C# ones.
const recorded = read('match-recording.txt').trim().split('\n'), startsWith = word => recorded.filter(l => l.startsWith(word + ' ')).map(l => l.slice(word.length + 1));
const lower = s => s[0].toLowerCase() + s.slice(1);
assert.deepEqual(UPGRADES.map(u => [u.id, u.name, u.about, RARITIES[u.rarity], u.max, u.ability || 'None', Object.entries(u.effects).join()].join('|')),
  startsWith('upgrade').map(l => { const w = l.split('|'); return [...w.slice(0, 6), w[6] && w[6].split(',').map(e => lower(e).replace(':', ',')).join()].join('|'); }));
for (const line of startsWith('stats')) {
  const [ids, numbers, abilities] = line.split('|'), s = statsFrom(ids.split(',').map(upgrade));
  const mine = [s.moveSpeed, s.jumpHeight, s.airAcceleration, s.airJumps, s.shoveForce, s.shoveRange, s.shoveCooldown, s.shoveResist, s.respawnTime, s.itemSlots, s.maxHealth, s.healRate, s.hurtSlowdown, s.biteDamage, s.freeUse];
  numbers.split(' ').forEach((n, i) => assert.ok(Math.abs(mine[i] - n) < 2e-4, `${ids}: number ${i} is ${mine[i]}, expected ${n}`));
  assert.deepEqual([...s.abilities].sort(), abilities === 'None' ? [] : abilities.split(', ').sort());
}
const played = [], library = Array.from({ length: 9 }, (_, i) => ({ id: `s${i}`, difficulty: i % 3 + 1 }));
for (let seed = 1; seed <= 12; seed++) {
  const luck = new Rng(seed + 1000), ids = [...'abcdefgh'.slice(0, 1 + seed % 8)], m = new Match(ids, seed, library);
  played.push(`match ${seed} ${ids.join('')}`);
  while (m.phase !== 'Finished') {
    played.push(`race ${m.startRace().map(s => s.id).join(' ')}`);
    const times = Object.fromEntries(ids.map(id => [id, luck.nextInt(5) === 0 ? 0 : 60 + luck.nextInt(45)])), far = Object.fromEntries(ids.map(id => [id, luck.nextInt(900)]));
    for (const id of ids.filter(id => times[id]).sort((a, b) => times[a] - times[b])) m.finish(id, times[id], luck.nextInt(4) === 0 ? 5 : 0);
    m.endRace(id => far[id]);
    played.push(`scores ${m.players.map(p => [p.id, p.lastPlace, p.lastPoints, p.points, p.lastMove, p.wins].join(':')).join(' ')}`, `table ${m.standings().map(p => p.id).join('')}`);
    if (m.phase !== 'Drafting') continue;
    for (const p of m.players) played.push(`offer ${p.id} ${p.offer.map(u => u.id).join(' ')}`);
    for (const id of ids) {
      const how = luck.nextInt(3);
      if (how === 0) m.pickForRival(id); else if (how === 1) m.pick(id, luck.nextInt(m.player(id).offer.length));
    }
    if (m.phase === 'Drafting') m.pickForStragglers();
    played.push(`owned ${m.players.map(p => `${p.id}:${p.upgrades.map(u => u.id).join()}`).join(' ')}`);
  }
}
assert.deepEqual(played, recorded.slice(recorded.findIndex(l => l.startsWith('match '))));

const able = new Motor(statsFrom(['umbrella', 'trampoline_butt', 'grappling_hook', 'racing_shoes'].map(upgrade)));
const p2 = { x: 0, y: 0, z: 0 };
let hooked = { ...p2 };
const abilityLines = read('abilities-recording.txt').trim().split('\n');
abilityLines.filter(l => !l.startsWith('hook')).forEach((line, i) => {
  const w = line.split(' '), on = k => w[k] === '1';
  if (i === 1500) able.stats = statsFrom(['trampoline_butt', 'spring_socks'].map(upgrade));
  if (on(5)) able.knockback({ x: 4, y: 19, z: -3 });
  if (on(6)) { hooked = { x: p2.x + 4, y: p2.y + 6, z: p2.z + 12 }; able.startReel(); }
  const d = able.step({ mx: +w[0], mz: +w[1], jump: on(2), held: on(3), dive: on(4), grounded: p2.y <= 0, ledge: null, wall: null, hook: { x: hooked.x - p2.x, y: hooked.y - p2.y, z: hooked.z - p2.z } }, 1 / 60);
  p2.x += d.x; p2.y = Math.max(0, p2.y + d.y); p2.z += d.z;
  assert.deepEqual([able.state, able.gliding, able.bounced], [w[10], on(11), on(12)], `abilities tick ${i}`);
  able.bounced = false;
  ['x', 'y', 'z'].forEach((a, k) => assert.ok(Math.abs(p2[a] - w[7 + k]) < 0.03, `abilities tick ${i}: ${a} is ${p2[a]}, expected ${w[7 + k]}`));
});
for (const line of abilityLines.filter(l => l.startsWith('hook'))) {
  const [before, after] = line.slice(5).split(' = '), [x, ...tops] = before.split(' ');
  const found = findHook({ x: 0, y: 0, z: 0 }, { x: +x, z: 3 }, tops.map(t => { const [x, y, z, w, l, wall] = t.split(',').map(Number); return { x, y, z, w, l, kind: wall ? 'wall' : 'solid' }; }), (a, b) => Math.floor(b.x + 100) % 4 !== 0);
  if (after === 'none') { assert.equal(found, null, line); continue; }
  const [index, ...at] = after.split(' ').map(Number);
  assert.equal(found?.index, index, line);
  ['x', 'y', 'z'].forEach((a, k) => assert.ok(Math.abs(found[a] - at[k]) < 0.002, line));
}
const abilities = read('../core/Runtime/Abilities.cs'), abilityNumber = name => +abilities.match(new RegExp(`const float ${name} = ([\\d.]+)f;`))[1];
for (const [name, value] of Object.entries({ FallSpeed: GLIDE.fall, Brake: GLIDE.brake, MinFallSpeed: SPRING.minFall, BounceShare: SPRING.share, MaxBounce: SPRING.max, PullSpeed: REEL.speed, MaxTime: REEL.time, Hop: REEL.hop,
  LaunchRadius: LAUNCH.radius, LaunchHeight: LAUNCH.height, LaunchUp: LAUNCH.up, LaunchOut: LAUNCH.out,
  Range: HOOK.range, MinRange: HOOK.minRange, MaxRise: HOOK.maxRise, MaxDrop: HOOK.maxDrop, Cooldown: HOOK.cooldown, Short: HOOK.short, Above: HOOK.above })) assert.equal(value, abilityNumber(name), name);
const thrown = launch({ x: 0, y: 0, z: 0 }, [{ x: 3, y: 0, z: 0, open: true }, { x: 0, y: 0, z: 2, open: true, stats: { shoveResist: 0.3 } }, { x: 5, y: 0, z: 0, open: true }, { x: 1, y: 0, z: 0, open: false }]);
assert.deepEqual(thrown.map(t => +t.knockback.y.toFixed(3)), [11, 7.7]);
const strong = { x: 0, y: 0, z: 0, stats: statsFrom(['gym_membership', 'long_arms', 'shockwave'].map(upgrade)) }, shoved = W.shove(strong, { x: 0, z: 1 }, [{ x: 0, y: 0, z: -2.7 }, { x: 0, y: 0, z: 1, stats: statsFrom([upgrade('heavy_boots')]) }, { x: 0, y: 0, z: 2.9 }], 0);
assert.deepEqual(shoved.map(h => +h.knockback.z.toFixed(3)), [-13.2, 9.24]);
const booted = { x: 1, y: 0, z: 0, open: true, stats: statsFrom([upgrade('heavy_boots')]) };
assert.ok(Math.abs(W.hitBy(W.WEAPONS.bow, booted, { x: 1, y: 0, z: 0 }, 0).knockback.x - 7.7) < 1e-9 && Math.abs(punch({ x: 0, y: 0, z: 0 }, { x: 1, z: 0 }, [booted])[0].knockback.x - 18.2) < 1e-9);
assert.equal(W.shove({ x: 0, y: 0, z: 0 }, { x: 0, z: 1 }, [{ x: 0, y: 0, z: -1 }, { x: 0, y: 0, z: 2.5 }], 0).length, 0);
const tough = new Health(statsFrom(['second_breakfast', 'second_breakfast', 'stiff_upper_lip'].map(upgrade)));
tough.hurt(120);
assert.ok(Math.abs(tough.speedFactor - 0.86) < 1e-9 && tough.current === 30 && tough.max === 150);
const healing = new Health(statsFrom([upgrade('fast_healer')]));
healing.hurt(90);
for (let i = 0; i < 360; i++) healing.tick(1 / 60);
assert.ok(Math.abs(healing.current - 40) < 0.5);
const coin = new Rng(3), lucky = statsFrom([upgrade('lucky_clover')]);
assert.ok(Math.abs(Array.from({ length: 1000 }, () => useIsFree(coin, lucky)).filter(Boolean).length - 330) < 50 && !useIsFree(coin, stats()));
// Weapons match the C# ones: their numbers, where shots go and what they hit, and a whole rope pull.
const near = (a, b, why, by = 0.02) => assert.ok(Math.abs(a - b) <= by, `${why}: ${a}, expected ${b}`);
const points = (w, i) => ({ x: +w[i], y: +w[i + 1], z: +w[i + 2] });
const closeTo = (p, w, i, why) => { const q = points(w, i); for (const k of 'xyz') near(p[k], q[k], `${why} ${k}`); };
const thrower = { x: 0, y: 0, z: 0 }, dragged = { x: -6, y: 3, z: 24 }, spear = new W.RopeSpear(thrower, dragged), clear = () => true;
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
    thrower.x += 0.06; thrower.z += 0.08;
    spear.step(1 / 60, tick++ / 60, { x: 0.6, z: 0.8 }, clear);
    if (spear.pull) for (const k of 'xyz') dragged[k] += spear.pull[k] / 60;
    closeTo(dragged, w, 4, why);
    closeTo(spear.at, w, 7, why);
    assert.equal(spear.state, w[10], why);
  }
});
assert.equal(listed, Object.keys(W.WEAPONS).length);
assert.ok(spear.over);

// So do the storm and the random events.
const events = new RaceEvents(2033, 5), storm = new Storm([0, 40, 90, 130, 200], 5);
const ground = [['solid', 0, 0, 0, 40, 30], ['crumbling', 4, 2, 30, 8, 8], ['solid', -6, 5, 0, 10, 12], ['solid', 0, -3, 60, 30, 34], ['wall', 0, 9, 20, 1, 20]].map(([kind, x, y, z, w, l]) => ({ kind, x, y, z, w, l }));
let struck = 0;
read('events-recording.txt').trim().split('\n').forEach((line, i) => {
  const w = line.split(' '), who = (id, k) => ({ id, x: +w[k], y: +w[k + 1], z: +w[k + 2] }), at = `events tick ${i}`;
  const list = text => text === '-' ? [] : text.split(',').map(t => t.split(':'));
  const tick = events.tick(1 / 60, [who('a', 0), who('b', 3), { ...who('c', 6), bystander: i > 5000 }], ground);
  assert.equal(events.current || '-', w[9], at);
  [events.gravityFactor, events.traction, events.windPush(false, false)].forEach((v, k) => near(v, w[10].split(':')[k], at, 0.002));
  if (w[11] !== '-') [storm.front(i / 60), storm.damageRate(+w[2], i / 60), storm.respawnAt(40, i / 60)].forEach((v, k) => near(v, w[11].split(':')[k], `${at}: storm`, 0.002));
  const marks = list(w[12]), hits = list(w[13]);
  assert.deepEqual([tick.marked.length, tick.hits.length], [marks.length, hits.length], at);
  tick.marked.forEach((m, k) => [m.x, m.y, m.z, m.radius].forEach((v, n) => near(v, marks[k][n], `${at}: circle`, 0.002)));
  tick.hits.forEach((h, k) => { assert.equal(h.id, hits[k][0], at); [h.damage, h.knockback.x, h.knockback.z].forEach((v, n) => near(v, hits[k][n + 1], `${at}: hit`, 0.002)); });
  struck += tick.hits.length;
});
assert.ok(struck > 5, 'the recording has hits in it');

// And the goblin.
const goblins = new GoblinRules(1, 9, -60, 500), seenGoblins = new Set();
const meadow = [['solid', 0, 0, 0, 60, 80], ['solid', 0, 0.25, 60, 60, 40], ['crumbling', 8, 0, 10, 8, 8], ['solid', -20, 1, -10, 10, 10], ['wall', -6, 4, 30, 1, 14, 5]].map(([kind, x, y, z, w, l, h]) => ({ kind, x, y, z, w, l, h }));
read('goblin-recording.txt').trim().split('\n').forEach((line, i) => {
  const w = line.split(' '), at = `goblin tick ${i}`, list = text => text === '-' || !text ? [] : text.split(',').map(t => t.split(':'));
  const runners = w.slice(0, 3).map((text, k) => {
    const [x, y, z, flags] = text.split(':');
    return { id: 'abc'[k], x: x / 64, y: y / 64, z: z / 64, grounded: flags[0] > 0, open: flags[1] > 0, shielded: flags[2] > 0, bystander: flags[3] > 0 };
  });
  if (w[3] !== '-') goblins.hit(goblins.goblins.find(g => `hit${g.id}` === w[3]));
  const happened = goblins.tick(1 / 30, runners, meadow);
  assert.equal(happened.map(e => `${e.kind}:${e.goblin ? e.goblin.id : -1}:${e.id}`).join(',') || '-', w[5], at);
  happened.forEach(e => seenGoblins.add(e.kind));
  if (i % 5) return;
  const shown = list(w[4]);
  assert.equal(goblins.goblins.length, shown.length, at);
  goblins.goblins.forEach((g, k) => {
    const [id, state, ...rest] = shown[k];
    assert.deepEqual([g.id, g.state], [+id, state], at);
    [g.x, g.y, g.z, g.fx, g.fz, g.mood, isMoving(g) ? 1 : 0].forEach((v, n) => near(v, rest[n], `${at}: goblin`));
  });
});
assert.equal(seenGoblins.size, 5, 'the recording has everything he does in it');

// A slightly wide shot at a far-off runner still hits, and one well to the side doesn't.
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
// Pick-ups have the same names, words, weights and numbers as the C# ones, and boxes roll the same things.
const items = Object.fromEntries([...read('../core/Runtime/Items.cs').matchAll(/new ItemDef\("(\w+)", "(.+?)", "(.+?)", ([\d.]+), ([\d.]+)\)/g)].map(([, id, name, about, a, b]) => [id, { name, about, weight: [+a, +b] }]));
for (const id in PICKUPS) assert.deepEqual(PICKUPS[id], items[id], id);
for (const { id, name, about, weight } of Object.values(W.WEAPONS)) assert.deepEqual({ name, about, weight }, items[id], id);
const cs = read('../core/Runtime/Pickups.cs'), number = name => +cs.match(new RegExp(`const \\w+ ${name} = ([\\d.]+)f?;`))[1];
const { banana, freeze, swap, boost, fist, shield, smoke, float, horn } = PICKUP;
for (const [name, value] of Object.entries({
  BananaRadius: banana.radius, BananaOwnerDelay: banana.ownerDelay, BananaTime: banana.time, BananaBehind: banana.behind, SlipSpeed: banana.speed, SlipLift: banana.lift, SlipStun: banana.stun, SlipDamage: banana.damage,
  FreezeTime: freeze.time, FreezeRange: freeze.range, FreezeDegrees: freeze.degrees, SwapRange: swap.range, BoostTime: boost.time, BoostSpeed: boost.speed,
  FistForce: fist.force, FistRange: fist.range, FistHalfAngle: fist.halfAngle, FistHeight: fist.height, FistForwards: fist.forwards, FistStun: fist.stun, FistDamage: fist.damage, HealAmount: PICKUP.heal,
  ShieldTime: shield.time, ShieldCover: shield.cover, SmokeTime: smoke.time, SmokeRadius: smoke.radius, SmokeHeight: smoke.height,
  FloatTime: float.time, FloatRise: float.rise, FloatAcceleration: float.acceleration, HornRange: horn.range, HornHeight: horn.height, HornLift: horn.lift, HornStun: horn.stun,
})) assert.equal(value, number(name), name);
const rng = new Rng(42);
assert.equal([1, 2, 3, 4, 5, 6, 7, 8].map(place => rollItem(rng, place, 8, 50, PICKUPS)).join(' '), read('../tests/PickupsTests.cs').match(/Assert.Equal\("([a-z_ ]+)", string.Join/)[1]);
assert.equal(weightFor('new', undefined, 3, 8, 100), 10);

const someone = (x, y, z, more) => ({ x, y, z, open: true, grounded: true, effects: new Effects(), ...more });
const me = someone(0, 0, 0), ahead = { x: 0, y: 0, z: 1 }, see = () => true;
const peel = { x: 0, y: 0, z: 0, owner: me, time: 10 };
assert.ok(trips(peel, someone(0.5, 0, 0), 10) && !trips(peel, me, 11) && trips(peel, me, 11.6) && !trips(peel, someone(0, 0, 0, { open: false }), 12) && !trips(peel, someone(1, 0, 0), 12));
assert.equal(slip({ x: 0, y: 0, z: 8 }).z, 2.8);
const centre = someone(0.2, 0, 30), close = someone(1.5, 0, 20);
assert.equal(freezeTarget(me, ahead, [close, centre], see), centre);
assert.ok(freezeTarget(me, ahead, [someone(0.4, 0, 1.5)], see) && !freezeTarget(me, ahead, [someone(0, 0, 36), someone(5, 0, 20), someone(0, 0, -3)], see) && !freezeTarget(me, ahead, [centre], () => false));
assert.equal(swapTarget(me, [centre, close, someone(0, 0, -5)]), close);
assert.ok(!swapTarget(someone(0, 3, 0, { grounded: false }), [close]) && !swapTarget(centre, [close]) && !swapTarget(me, [someone(0, 0, 151)]));
assert.equal(punch(me, ahead, [someone(0, 0, 4), someone(0, 0, -1), someone(0, 0, 5)]).length, 1);
assert.equal(inEarshot(me, [someone(0, 0, 11), someone(0, 2, -8), someone(13, 0, 0)]).length, 2);
const cloud = { x: 0, y: 0, z: 10 }, eye = { x: 0, y: 1, z: -10 };
assert.ok(smokeHides(cloud, eye, { x: 0, y: 1, z: 30 }) && !smokeHides(cloud, eye, { x: 0, y: 1, z: 0 }) && !smokeHides(cloud, eye, { x: 20, y: 1, z: 10 }));
assert.ok(lift(-20, 1 / 60) === -19 && lift(3.9, 1 / 60) === 4 && lift(7, 1 / 60) === 7);
const bubble = new Effects();
bubble.shielded = shield.time;
assert.ok(!bubble.takeHit() && !bubble.takeHit());
bubble.tick(shield.cover + 0.1);
assert.ok(bubble.takeHit());

// Computer rivals have the same skills as in C#, and choose the same things.
const rivals = read('../core/Runtime/Rivals.cs');
for (const [name, skill] of Object.entries(SKILLS)) {
  const line = rivals.match(new RegExp(`RivalSkill ${name} = new RivalSkill \\{ (.+) \\}`, 'i'))[1];
  assert.deepEqual(skill, Object.fromEntries(line.split(', ').map(p => p.split(' = ')).map(([k, v]) => [k.toLowerCase(), +v])), name);
}
assert.equal(RESCUE_AFTER, +rivals.match(/RescueAfter = (\d+)/)[1]);
const CHOICES = ['banana', 'swap', 'energy_drink', 'giant_fist', 'first_aid_kit', 'shield_bubble', 'smoke_bomb', 'balloons', 'air_horn', 'anything_else'];
const choose = new Rng(31), number0 = t => t === '-' ? Infinity : +t;
read('rivals-recording.txt').trim().split('\n').forEach((line, i) => {
  const [health, ahead, behind, inFront, near, grounded, clear, falling, danger, held, wanted, others, pick, speed, off] = line.split(' '), skill = Object.values(SKILLS)[i % 3];
  const s = { health: +health, ahead: number0(ahead), behind: number0(behind), inFront: number0(inFront), near: +near, grounded: grounded === '1', clear: clear === '1', falling: falling === '1', danger: danger === '1', held: +held };
  assert.equal(CHOICES.filter(id => wantsItem(id, s)).join(','), wanted, `rivals line ${i}: pick-ups`);
  const list = others.split(',').map(t => t.split(':').map(Number)).map(([distance, sinceHit, a, last]) => ({ distance, sinceHit, ahead: !!a, last: !!last }));
  assert.equal(pickTarget(skill, list, 45, choose), +pick, `rivals line ${i}: target`);
  assert.ok(Math.abs(aimError(skill, +speed, choose) - off) < 1e-5, `rivals line ${i}: aim`);
});

// Maps survive a round trip and can all be finished.
const maps = parse(read('../core/Runtime/Resources/sections.txt'));
assert.deepEqual(parse(maps.map(write).join('\n\n')), maps);
for (const map of maps) assert.ok(check(map).ok, `${map.id} can't be finished`);

// Same limits as SectionValidator's tests.
const exit = (x, y, z) => ({ id: 't', name: 't', difficulty: 1, pieces: [], decor: [], exit: { x, y, z } });
for (const [e, ok] of [[[0, 0, 5], 1], [[0, 0, 5.5], 0], [[0, 1.5, 1], 1], [[0, 1.6, 1], 0], [[30, 0, 1], 0]]) assert.equal(check(exit(...e)).ok, !!ok, String(e));
assert.throws(() => parse('section a 1 A\npiece solid 0 0'), /Line 2/);
assert.deepEqual([...SOUNDS].sort(), readdirSync(new URL('../art/sounds', import.meta.url)).filter(f => f.endsWith('.wav')).map(f => f.slice(0, -4)).sort(), 'sound.js lists every sound');
console.log(`OK: movement and ${listed} weapons match the game, ${maps.length} maps finishable, ${cases.length} random maps agree, ${Object.keys(PICKUPS).length} pick-ups match, 12 whole matches and ${UPGRADES.length} upgrades agree`);
