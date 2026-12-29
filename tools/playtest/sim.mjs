// Runs races in Node with no browser and nothing drawn, using the playtest's own code. For difficulty.mjs and finish.mjs.
// Set THREE_DIR to a copy of the three 0.180.0 package.
import { readFileSync } from 'node:fs';
import { registerHooks } from 'node:module';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import vm from 'node:vm';

const here = new URL('.', import.meta.url), three = pathToFileURL(join(process.env.THREE_DIR || join(here.pathname, 'node_modules/three'), 'build/three.module.js')).href;
// Stand-ins for the two files that need models.
const VIEW = `import * as THREE from 'three'; export { THREE }; const g = () => new THREE.Group();
export const ARCH_SCALE = 1, at = (p, up = 0) => new THREE.Vector3(-p.x, p.y + up, p.z), fromThree = v => ({ x: -v.x, y: v.y, z: v.z }), hasModel = () => false, model = g, decor = g, dogModel = () => null, goblinModel = () => null,
  runnerModel = () => { const scene = g(); for (const n of 'LR') scene.add(Object.assign(new THREE.Bone(), { name: 'Hand' + n })); return { scene, animations: ['Idle', 'Run', 'Jump', 'Fall', 'Stumble', 'BowShoot'].map(n => new THREE.AnimationClip(n, 1, [])) }; }, playerModel = runnerModel, platform = () => { const m = g(); m.userData.item = g(); return m; }, animateHazard = () => {}, free = () => {};`;
const LOOK = `export class RivalLook { kick() {} draw() {} dispose() {} }`;
const js = source => 'data:text/javascript,' + encodeURIComponent(source);
registerHooks({
  resolve(name, context, next) {
    if (name === 'three') return { url: three, shortCircuit: true };
    if (name.startsWith('three/addons/')) return { url: js('export const mergeGeometries = 0, RoundedBoxGeometry = 0, GLTFLoader = 0, clone = 0;'), shortCircuit: true };
    if (/\/(view|rival-look)\.js$/.test(name)) return { url: `sim:${name.match(/([\w-]+)\.js$/)[1]}`, shortCircuit: true };
    return next(name, context);
  },
  load(url, context, next) {
    if (url.startsWith('sim:')) return { format: 'module', source: url === 'sim:view' ? VIEW : LOOK, shortCircuit: true };
    return next(url, context);
  },
});
globalThis.matchMedia = () => ({ matches: false });
globalThis.window = globalThis;

const load = f => import(new URL(`../../editor/${f}.js`, here));
export const [R, { Play }, { Race, Rival }, { Brain }, { SKILLS }, M, { Rng }, { EVENTS, STORM }, { DOGS }] =
  await Promise.all(['rules', 'play', 'race', 'rivals', 'rules-rivals', 'rules-match', 'rules-rng', 'rules-storm', 'rules-dogs'].map(load));
const THREE = await import('three');
// Reacts at once and never gets anything wrong on purpose.
export const PERFECT = { reaction: 0.03, pace: 1, mistake: 0, judge: 1, aim: 0, aggression: 0, mercy: 5, greed: 0.3 };
export const library = R.parse(readFileSync(process.env.SECTIONS || new URL('../../core/Runtime/Resources/sections.txt', here), 'utf8'));

const nothing = () => {}, hooks = new Proxy({}, { get: () => nothing });
const stage = () => ({ scene: new THREE.Scene(), camera: new THREE.PerspectiveCamera(), light: nothing, renderer: { setAnimationLoop: nothing } });
export function play(maps, stats = R.BASE, options = {}) {
  const p = new Play(stage(), maps, stats, hooks, options);
  p.pickups.show = p.pickups.puff = nothing;
  return p;
}

/** Runs tools/playtest/bot.js, the careful bot that follows the shortest route, over one map. */
export function bot(map, limit = 200, options = {}) {
  const g = play([map], R.BASE, options), code = readFileSync(new URL('bot.js', here), 'utf8');
  globalThis.R = R;
  globalThis.editor = { play: g, result: R.check(map), stage: { renderer: { setAnimationLoop: nothing } } };
  if (!globalThis.bot) vm.runInThisContext(code);
  return globalThis.bot(limit);
}

/** What someone's upgrades would be by this race, finishing in the middle each time. */
export function upgradesBy(race, rng) {
  const owned = [];
  for (let i = 1; i < race; i++) { const offer = M.rollOffer(rng, 4, 8, owned); owned.push(offer[M.chooseFor(rng, offer)]); }
  return owned;
}

/**
 * One race between `count` computers, 1 for nobody to get in the way.  builds is a list of stats, one each. Returns a list of runners: { took, done, metres, fails: [{ cause, way, section, platform, z }], ... }.
 * way is 'fell' or 'died'. Causes: gap, crumbling, sliding, wall run, hammer, dogs, fan, wind, storm, lightning, meteor, goblin, rival.
 */
export function race(maps, { seed = 1, race: number = 1, skill = 'normal', count = 1, storm = true, goblins = storm, limit = 400, upgrades = true, stats, builds, watch } = {}) {
  const rng = new Rng(seed * 7919 + number), who = i => ({ name: `r${i}`, stats: builds?.[i] || stats || (upgrades ? M.statsFrom(upgradesBy(number, rng)) : R.BASE) });
  const kind = typeof skill === 'string' ? SKILLS[skill] : skill, cast = [...Array(count).keys()].map(who);
  SKILLS.sim = kind;
  const p = play(maps, R.BASE, { rivals: cast, skill: 'sim', seed: seed + 100, storm, goblins, race: number, realRespawn: true }), runners = p.opponents;
  Object.defineProperty(p, 'racers', { get: () => runners });
  Object.defineProperty(p, 'everyone', { get: () => [...runners, ...p.systems.flatMap(s => s.targets || [])] });
  p.move = nothing;
  p.pos = { x: 0, y: 0, z: -9999 };
  let source = null;
  const as = (o, name, cause) => { const was = o[name]; o[name] = function (...a) { const before = source; source = cause; try { return was.apply(this, a); } finally { source = before; } }; };
  for (const s of p.systems) if (s.tick) as(s, 'tick', { Dogs: 'dogs', Weather: 'storm', Goblins: 'goblin' }[s.constructor.name] || 'rival');
  const gates = p.platforms.filter(q => q.gate);
  const out = runners.map((r, i) => {
    const o = { index: i, fails: [], hits: {}, blown: 0, inStorm: 0, closest: 999, items: 0, runner: r }, sectionOf = z => Math.max(0, gates.findLastIndex(g => g.z - g.l / 2 <= z));
    let last = null; // { cause, at }
    const { hurt, drain, tick, hazards, respawn, give } = r;
    r.hazards = function () { const was = source; source = 'hammer'; hazards.call(r); source = was; };
    r.hurt = function (n, k, s) {
      const cause = n === R.HEALTH.max && source === 'storm' ? 'lightning' : source === 'storm' ? 'meteor' : source || 'rival', was = r.health.current;
      o.by = cause;
      hurt.call(r, n, k, s);
      if (r.health.current < was) { o.hits[cause] = (o.hits[cause] || 0) + 1; last = { cause, at: p.time }; }
      o.by = null;
    };
    r.drain = function (n) {
      const was = r.falling;
      drain.call(r, n);
      if (!o.by && n) o.inStorm += 1 / 60;
      if (r.falling && !was) fail(o.by || 'storm', 'died');
    };
    r.give = id => { o.items++; give.call(r, id); };
    r.respawn = function (q) { if (q !== r.checkpoint && r.falling <= 0 && p.started) o.blown++; respawn.call(r, q); };
    const fail = (cause, way) => o.fails.push({ cause, way, section: maps[sectionOf(r.pos.z)]?.id, piece: r.lastOn, z: Math.round(r.pos.z), back: Math.round(r.pos.z - r.checkpoint.z), at: +p.clock.toFixed(1), late: r.brain.slip });
    r.lastOn = null;
    r.tick = function () {
      const was = r.falling;
      if (r.standing) { r.lastOn = r.standing.phase; r.lastState = null; if (last && p.time - last.at > 1) last = null; } else if (r.motor.state === 'WallRunning') r.lastState = 'wall';
      tick.call(r);
      if (r.falling && !was && !r.health.gone) {
        const on = p.platforms[r.lastOn], next = r.brain.route?.[r.brain.k + 1], to = next && p.platforms[next.piece];
        fail(last && p.time - last.at < 5 ? last.cause : p.weather.events.biting('Gust') ? 'wind' : r.lastState === 'wall' || next?.axis ? 'wall run' : on?.kind === 'crumbling' || to?.kind === 'crumbling' ? 'crumbling'
          : on?.kind === 'sliding' || to?.kind === 'sliding' ? 'sliding' : on?.kind === 'fan' ? 'fan' : 'gap', 'fell');
      }
      if (p.started && p.clock > 8 && !r.gone) o.closest = Math.min(o.closest, r.pos.z - p.weather.front);
      watch?.(r, p, o);
    };
    return o;
  });
  let ticks = 0;
  while (runners.some(r => !r.done) && p.clock < limit) { p.tick(); ticks++; }
  const metres = p.platforms.at(-1).z;
  return out.map(({ runner, ...o }) => ({ ...o, done: !!runner.done, took: runner.done ? runner.took : null, clock: runner.done ? runner.took - runner.penalty : limit, rescues: runner.rescues, metres, z: runner.z, place: p.race.placeOf(runner), ticks }));
}
