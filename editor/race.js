// The computer rivals in a playtest: who they are, the countdown, everyone's place, and getting anyone who's stuck moving again.
import { Brain } from './rivals.js';
import { RivalLook } from './rival-look.js';
import { RESCUE_AFTER, SKILLS } from './rules-rivals.js';
import { canLock, WEAPONS } from './rules-weapons.js';
import { Rng } from './rules-rng.js';
import { Runner, TICK } from './runner.js';

export const RIVALS = [['Waffles', '#3fa7f5', '#ffd23c'], ['Noodle', '#6cc644', '#2b2b2b'], ['Big Dave', '#ff8a3d', '#6e7b8b'], ['Pickle', '#b27cff', '#4fbf5a'],
  ['Turbo Gran', '#ff7ac0', '#f4f1ea'], ['Beans', '#ffc93c', '#8b4a26'], ['Sir Trips', '#2ec4b6', '#c2402e'], ['Biscuit', '#e8edf2', '#f08a24']]
  .map(([name, shirt, hair]) => ({ name, shirt, hair }));
const COUNT = 3; // seconds

/** One computer runner. The Brain decides, and Runner does the rest as it does for the player. */
export class Rival extends Runner {
  constructor(play, who, brain) {
    super(who.stats || play.motor.stats);
    Object.assign(this, { world: play, who, brain, look: new RivalLook(play.group, who), best: 0, bestAt: 0, rescues: 0 });
  }

  sound(name) { this.world.pickups.sound(name, this, 25); }
  finish() { this.world.race.finished(this); }

  respawn(p) {
    super.respawn(p);
    this.pos.x += this.brain.lane * 2; // not all on the same spot
    this.brain.respawned();
  }

  tick() {
    const { world } = this;
    this.move();
    const got = Math.max(this.checkpoint.z, this.standing ? this.pos.z : -99);
    if (got > this.best + 1) { this.best = got; this.bestAt = world.time; }
    if (!this.done && !this.falling && world.time - this.bestAt > RESCUE_AFTER) this.rescue();
  }

  /** The last resort: on to the next checkpoint. */
  rescue() {
    const { platforms, time } = this.world, next = platforms.filter(p => p.checkpoint && !p.finish && p.z > this.checkpoint.z).sort((a, b) => a.z - b.z)[0];
    this.rescues++;
    this.bestAt = time;
    this.respawn(next || this.checkpoint);
  }

  controls() {
    if (this.done) return { mx: 0, mz: 0 };
    const { world } = this, go = this.brain.think(this, world.race);
    if (go.use && this.item && (world.race.weapon(this.item.id) ? this.fire(go.use) : world.pickups.use(this.item.id, this, go.use.way))) this.spend();
    return this.special(go);
  }

  /** Shoots or throws what's in hand. False if a rope spear can't reach. */
  fire({ target, point }) {
    const { world } = this, { shots } = world, { id } = this.item, w = WEAPONS[id];
    if (w.lockDegrees && !canLock(w, this, target, world.time, shots.clear)) return false;
    shots.fire(this, id, point, { target });
    return true;
  }

  /** The umbrella and the hook, which are for when there's nothing below. */
  special(go) {
    const { motor, pos, world } = this, falling = !this.standing && motor.state === 'Normal' && motor.v.y < -3;
    if (!falling || !(motor.has('Glide') || motor.has('GrapplingHook'))) return go;
    const below = world.platforms.some(p => !p.gone && p.kind !== 'wall' && this.over(p) && p.y <= pos.y + 0.1 && p.y > pos.y - 15);
    if (below) go.held = false; else if (!this.hookBack) go.hook = this.facing;
    return go;
  }

  draw(dt) { this.look.draw(dt, this, this.world.stage.camera); }
  dispose() { this.look.dispose(); }
}

export class Race {
  /** rivals is how many, or a list of { name, shirt, hair, stats }. */
  constructor(play, rivals, skill) {
    Object.assign(this, { play, order: [], left: COUNT, shown: COUNT + 1 });
    const { rng, platforms } = play, start = platforms[0], cast = Array.isArray(rivals) ? rivals : shuffle(RIVALS, rng).slice(0, rivals), count = cast.length, spots = shuffle([...Array(count + 1).keys()], rng);
    this.rivals = cast.map(who => new Rival(play, who, new Brain(SKILLS[skill], new Rng(rng.nextInt(2 ** 31)))));
    this.line = [play, ...this.rivals].map((runner, i) => ({ runner, x: start.x + ((spots[i] + 0.5) / (count + 1) - 0.5) * (start.w - 2) }));
  }

  /** Everyone in a row across the start. */
  lineUp() {
    const start = this.play.platforms[0];
    for (const { runner, x } of this.line) { runner.respawn(start); runner.pos.x = x; runner.brain?.fails.clear(); }
  }

  /** Nobody moves until this is false. */
  get waiting() { return this.left > 0; }

  tick() {
    const { play } = this;
    if (!this.waiting) return;
    this.left -= TICK;
    const n = Math.ceil(this.left - 1e-6);
    if (n === this.shown) return;
    this.shown = n;
    play.hooks.sound(n > 0 ? 'countdown' : 'go');
    play.hooks.count?.(n);
    if (n <= 0) { this.left = 0; play.started = true; }
  }

  /** Time added by the storm counts, so the first over the line can still be overtaken. */
  finished(runner) {
    runner.took = this.play.clock + runner.penalty;
    this.order.push(runner);
    this.order.sort((a, b) => a.took - b.took);
  }

  /** 1 for first. */
  placeOf(runner) {
    const done = this.order.indexOf(runner);
    return 1 + (done >= 0 ? done : this.order.length + this.racers.filter(r => r !== runner && !r.done && r.z > runner.z).length);
  }

  // ---------- What a Brain can see ----------

  get platforms() { return this.play.platforms; }
  get time() { return this.play.time; }
  get racers() { return this.play.racers; }
  get dogs() { return this.play.systems.flatMap(s => s.packs?.flatMap(p => p.pack.dogs) || []); }
  /** Things to step round: { x, y, z, radius }. */
  get dangers() { return this.play.systems.flatMap(s => s.dangers || []); }
  /** Circles on the ground that are about to be hit: { x, y, z, radius, timeLeft }. */
  get marks() { return this.play.weather.events.marks; }
  /** How fast the wind pushes a runner to the right. */
  wind(runner) { return this.play.weather.push(runner); }
  /** How far behind someone the storm is. */
  storm(runner) { return runner.z - this.play.weather.front; }
  sees(a, b) { return this.play.systems.every(s => s.sees?.(a, b) ?? true); }
  /** How a weapon shoots, or null if it isn't one. */
  weapon(id) { return WEAPONS[id] || null; }
}

function shuffle(list, rng) {
  const all = [...list];
  for (let i = all.length - 1; i > 0; i--) { const j = rng.nextInt(i + 1); [all[i], all[j]] = [all[j], all[i]]; }
  return all;
}
