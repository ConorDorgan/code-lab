// Plays whole matches without a browser, with a player who mashes keys and everyone handed random pick-ups, events and
// goblins, and checks after every tick that nothing impossible has happened. node soak.mjs [matches] [first seed] [seconds a race]
import { hooks, load, maps, Play, rules, stage, THREE } from './headless.mjs';
const { Match, statsFrom } = await load('rules-match.js'), { Brain } = await load('rivals.js'), { SKILLS } = await load('rules-rivals.js'), { Rng } = await load('rules-rng.js');
const { ITEMS } = await load('items.js'), { EVENT_KINDS, STORM } = await load('rules-storm.js'), { PICKUP } = await load('rules-pickups.js'), { bottomOf } = rules;
const [MATCHES = 4, FIRST = 1, SECONDS = 240] = process.argv.slice(2).map(Number), TICK = 1 / 60;
const LONGEST = { frozen: PICKUP.freeze.time, boosted: PICKUP.boost.time, floating: PICKUP.float.time, shielded: PICKUP.shield.time, covered: PICKUP.shield.cover, immune: PICKUP.freeze.time + 1.5 };
const STATES = { Grappling: 1.3, Climbing: 0.5, WallRunning: 1.9 }; // seconds they can last
const wrong = new Map();
const count = {};
const did = (what, n = 1) => { count[what] = (count[what] || 0) + n; };

/** A player who mostly heads for the finish, with bursts of mashing. */
function drive(g, rng) {
  const brain = new Brain(SKILLS.normal, new Rng(rng.nextInt(2 ** 31))), chance = p => rng.nextDouble() < p;
  const real = g.controls.bind(g);
  let mash = 0;
  g.brain = brain;
  g.controls = () => {
    const pressed = real();
    if (g.done) return pressed;
    const go = brain.think(g, g.race);
    if (mash) return pressed;
    if (go.shove) g.shove(go.shove);
    return { ...go, hook: pressed.hook };
  };
  return () => {
    if (!mash && chance(0.003)) mash = 30 + rng.nextInt(150);
    if (mash) {
      mash--;
      for (const k of ['up', 'down', 'left', 'right', 'jump']) if (chance(0.05)) g.keys.has(k) ? g.keys.delete(k) : g.keys.add(k);
      for (const k of ['jump', 'dive', 'shove', 'hook']) if (chance(0.05)) g.press(k);
      g.aim.turn((rng.nextDouble() - 0.5) * 0.3, (rng.nextDouble() - 0.5) * 0.2);
    } else {
      g.look.yaw = Math.atan2(g.facing.x, g.facing.z);
      if (chance(0.02)) g.press('hook');
    }
    if (chance(0.02)) g.aim.held = !g.aim.held;
    if (chance(0.05)) g.use();
    if (chance(0.02)) g.switchItem();
  };
}

function race(match, seed, limit) {
  const course = match.startRace(), rng = new Rng(seed * 7919 + match.race), said = {}, chance = p => rng.nextDouble() < p, names = Object.keys(ITEMS);
  const rivals = match.players.slice(1).map(p => ({ name: p.id, shirt: '#fff', hair: '#000', stats: statsFrom(p.upgrades) }));
  const s = stage(), before = s.scene.children.length;
  const g = new Play(s, course, statsFrom(match.players[0].upgrades), hooks(said), { storm: true, seed: rng.nextInt(2 ** 31), race: match.race, rivals, skill: ['easy', 'normal', 'hard'][seed % 3], realRespawn: true });
  const act = drive(g, rng), where = () => `seed ${seed} race ${match.race} at ${g.clock.toFixed(2)} s`;
  const bad = (what, extra = '') => { const w = wrong.get(what) || { n: 0, first: `${where()} ${extra}` }; w.n++; wrong.set(what, w); };
  const was = new Map(g.racers.map(r => [r, {}]));
  // Anything that takes health or moves someone somewhere else.
  for (const r of g.racers) {
    const w = was.get(r), { place, respawn } = r, blown = r.blown;
    r.place = p => { w.moved = true; did('swapped'); place.call(r, p); };
    r.respawn = p => { w.moved = true; w.respawned = g.time; respawn.call(r, p); };
    r.blown = n => { w.carried = (w.carried || 0) + n; did('blown ahead'); blown?.call(r, n); };
  }
  let most = 0;
  for (let i = 0; i < limit * 60; i++) {
    if (g.started) {
      act();
      for (const r of g.racers) if (chance(0.002) && !r.gone) r.give(names[rng.nextInt(names.length)]);
      if (chance(0.0008)) g.weather.trigger(EVENT_KINDS[rng.nextInt(5)]);
    }
    g.tick();
    if (i % 5 === 0) g.draw(5 * TICK);
    for (const r of g.racers) {
      const w = was.get(r), { pos, motor, health, effects } = r, who = r === g ? 'player' : 'rival';
      if (![pos.x, pos.y, pos.z, motor.v.x, motor.v.y, motor.v.z, motor.facing.x, motor.facing.z, health.current, r.penalty].every(Number.isFinite)) { bad(`${who}: a number that isn't one`, JSON.stringify([pos, motor.v, motor.facing])); return null; }
      if (health.current < 0 || health.current > health.max + 1e-9) bad(`${who}: health out of range`, `${health.current}/${health.max}`);
      if (health.gone && !r.falling && !r.done) bad(`${who}: up and about with no health`);
      for (const k in LONGEST) if (!(effects[k] >= 0 && effects[k] <= LONGEST[k] + 1e-6)) bad(`${who}: ${k} for too long`, effects[k]);
      if (r.falling > r.downTime + 1e-6) bad(`${who}: away for too long`);
      w.state = motor.state === w.name ? w.state + TICK : 0;
      w.name = motor.state;
      if (r.falling || effects.frozen) w.state = 0;
      if (w.state > (STATES[motor.state] ?? 999) + 0.1) bad(`${who}: stuck ${motor.state}`);
      if (motor.stun > 1.21) bad(`${who}: stunned for too long`, motor.stun);
      w.unhooked = !r.falling && !!r.hook !== (motor.state === 'Grappling') ? (w.unhooked || 0) + 1 : 0;
      if (w.unhooked > 1) bad(`${who}: hook and motor disagree`, motor.state);
      if (!r.falling && !!r.held !== ['Hanging', 'Climbing'].includes(motor.state)) bad(`${who}: holding a ledge and motor disagree`, `${motor.state} ${!!r.held}`);
      if (r.item && !(r.item.uses > 0) || r.pocket.length >= r.stats.itemSlots || r.pocket.length && !r.item) bad(`${who}: item or pocket wrong`);
      if (r.standing && !r.falling && (r.standing.gone > TICK * 2 || Math.abs(pos.y - r.standing.y) > 0.01)) bad(`${who}: standing on nothing`, `${r.standing.kind} ${pos.y - r.standing.y}`);
      const step = w.pos ? Math.hypot(pos.x - w.pos.x, pos.y - w.pos.y, pos.z - w.pos.z) : 0;
      // A crumbling tile that comes back where someone is pushes them out.
      if (step > 0.9 && !w.moved && !g.platforms.some(p => p.kind === 'crumbling' && r.over(p, 2))) bad(`${who}: jumped ${step > 3 ? 'far' : 'a bit'}`, `${step.toFixed(2)} m, ${motor.state}`);
      if (!r.falling && !['Hanging', 'Climbing', 'Grappling'].includes(motor.state)) for (const p of g.platforms) {
        const deep = Math.min(p.w / 2 - Math.abs(pos.x - p.x), p.l / 2 - Math.abs(pos.z - p.z), p.y - pos.y - 0.31, pos.y + 1.5 - bottomOf(p));
        if (!p.gone && deep > 0.25) { bad(`${who}: inside a ${p.kind}`, `${deep.toFixed(2)} m, ${motor.state}, ${g.time - w.respawned < 0.1 ? 'just respawned' : ''}`); break; }
      }
      if (r.penalty !== (w.carried || 0)) bad(`${who}: penalty wrong`);
      if (w.done && !r.done) bad(`${who}: finished, then not`);
      if (w.done && r.took !== w.took) bad(`${who}: finish time changed`);
      if (w.respawned === g.time && !r.falling && g.started && r.checkpoint.z < g.weather.front && r.checkpoint !== g.platforms.at(-2) && !r.checkpoint.finish && r.penalty) bad(`${who}: respawned in the storm`, `${(r.checkpoint.z - g.weather.front).toFixed(1)} m`);
      if (r.falling && !w.fell) did('falls');
      Object.assign(w, { pos: { ...pos }, moved: false, done: r.done, took: r.took, fell: !!r.falling });
    }
    const { order } = g.race, places = g.racers.map(r => g.race.placeOf(r));
    if (order.length !== g.racers.filter(r => r.done).length || new Set(order).size !== order.length) bad('the finishing order and who has finished disagree');
    if (order.some((r, i) => i && r.took < order[i - 1].took)) bad('the finishing order is wrong');
    if (places.some(p => p < 1 || p > g.racers.length)) bad('a place out of range');
    if (g.goblins.rules.goblins.length > 3) bad('too many goblins');
    if (g.shots.ropes.length > 8 || g.shots.flying.length > 150 || g.pickups.bananas.length > 60 || g.pickups.clouds.length > 30) bad('a list keeps growing');
    most = Math.max(most, g.group.children.length);
    if (!Number.isFinite(g.stage.camera.position.length())) { bad('the camera is nowhere'); return null; }
    if (g.racers.every(r => r.done) || (order.length && g.clock > order[0].took + 32)) break;
  }
  did('races');
  did('finished', g.racers.filter(r => r.done).length);
  did('rescued', g.opponents.reduce((n, r) => n + r.rescues, 0));
  // As match.js scores it.
  for (const r of [...g.racers].sort((a, b) => (a.took ?? 1e9) - a.penalty - (b.took ?? 1e9) + b.penalty)) if (r.done) match.finish(match.players[g.racers.indexOf(r)].id, r.took - r.penalty, r.penalty);
  const points = match.players.reduce((n, p) => n + p.points, 0), upgrades = match.players.map(p => p.upgrades.length), front = g.platforms[0].z, end = g.platforms.at(-1).z;
  match.endRace(id => { const r = g.racers[match.players.findIndex(p => p.id === id)]; return (Math.max(r.checkpoint.z, r.z) - front) / (end - front); });
  if (match.players.reduce((n, p) => n + p.points, 0) - points !== match.players.reduce((n, p) => n + p.lastPoints, 0)) bad('points don’t add up');
  if ([...match.players].map(p => p.lastPlace).sort().join() !== match.players.map((_, i) => i + 1).join()) bad('places aren’t 1 to the number of runners');
  const placed = g.race.order.filter(r => match.finished.has(match.players[g.racers.indexOf(r)].id));
  placed.forEach((r, i) => { if (match.players[g.racers.indexOf(r)].lastPlace !== i + 1) bad('the place on screen isn’t the one in the results', `${i + 1}, ${match.players[g.racers.indexOf(r)].lastPlace}`); });
  if (match.phase === 'Drafting') for (const p of match.players) match.pickForRival(p.id);
  if (match.phase !== 'Finished' && match.players.some((p, i) => p.upgrades.length !== upgrades[i] + 1)) bad('upgrades lost or doubled');
  g.dispose();
  if (s.scene.children.length !== before) bad('something is left in the scene');
  if ((said.loop || []).at(-1)?.[1]) bad('the wind keeps blowing');
  for (const k in said) did(`told ${k}`, said[k].length);
  return most;
}

const began = performance.now();
let ticks = 0;
for (let seed = FIRST; seed < FIRST + MATCHES; seed++) {
  const match = new Match(['you', ...Array.from({ length: 1 + seed % 7 }, (_, i) => `r${i}`)], seed, maps);
  while (match.phase !== 'Finished') { if (race(match, seed, SECONDS) === null) break; ticks++; }
}
console.log(JSON.stringify(count), `${((performance.now() - began) / 1000).toFixed(0)} s`);
for (const [what, { n, first }] of wrong) console.log('FAIL', what, `${n} times, first: ${first}`);
console.log(wrong.size ? `${wrong.size} kinds of thing went wrong` : 'All good');
process.exitCode = wrong.size ? 1 : 0;
