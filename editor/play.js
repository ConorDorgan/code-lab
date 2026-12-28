// Runs the course with the game's movement, so jumps can be felt before the Unity version exists.
import { checkpointAt, CHECKPOINT, crumbleDelay, HAZARD, hammerSwing, isIsland, slideOffset } from './rules.js';
import { animateHazard, ARCH_SCALE, at, decor, free, model, platform, playerModel, THREE } from './view.js';
import { ITEMS } from './items.js';
import { Aim } from './aim.js';
import { Shots } from './weapons.js';
import { Dummy } from './opponents.js';
import { Race } from './race.js';
import { Online } from './ghost.js';
import { Dogs } from './dogs.js';
import { Goblins } from './goblin.js';
import { PickupEffects } from './pickups.js';
import { Abilities } from './abilities.js';
import { Weather } from './storm.js';
import { Rng } from './rules-rng.js';
import { Runner, TICK } from './runner.js';

// Things that run alongside the race, such as a storm. Each is a class taking the Play, with any of
// tick() (60 times a second), draw(dt), camera(dt, camera), respawnAt(checkpoint) and dispose(). Built after the course and the opponents.
// `targets` lists anything in it that weapons can hit.
const SYSTEMS = [Dogs, PickupEffects, Abilities, Shots, Weather, Goblins];

const LOOPS = ['WallRunLeft', 'WallRunRight', 'Idle', 'Run', 'Fall', 'Victory', 'BellySlide', 'LedgeHang'];

/** How many ticks a frame of dt seconds is meant to be, or 0 if it isn't close to a whole number. Safari rounds its times, which without this gives
 * some frames no tick and others two, and running looks jerky. */
const evenly = dt => { const n = Math.round(dt / TICK); return Math.abs(dt - n * TICK) < 0.003 ? n : 0; };

/** The course, and the player running it. */
export class Play extends Runner {
  /** options: { storm, seed, race }, for storm.js and goblin.js, { goblins: false } to do without him, and { rivals, skill, realRespawn }. rivals is how many, or a list of
   * { name, shirt, hair, stats }. Without any there are dummies to shoot at instead, and no countdown. online: { room, players, stats } makes everyone else Ghosts (see ghost.js). */
  constructor(stage, maps, stats, hooks, options = {}) {
    super(stats);
    const { rivals = 0, skill = 'normal', seed = Date.now(), realRespawn = false, online } = options;
    this.realRespawn = realRespawn;
    this.world = this.me = this;
    this.net = this.sync = null;
    Object.assign(this, { stage, hooks, options, maps, group: new THREE.Group(), keys: new Set(), stick: { x: 0, y: 0 }, pressed: {}, time: 0, clock: 0, left: 0 });
    this.look = { yaw: 0, pitch: 0.3 };
    this.build(maps);
    stage.scene.add(this.group);
    const gltf = playerModel();
    this.runner = gltf.scene;
    this.group.add(this.runner);
    this.mixer = new THREE.AnimationMixer(this.runner);
    this.clips = Object.fromEntries(gltf.animations.map(c => {
      const a = this.mixer.clipAction(c);
      if (!LOOPS.includes(c.name)) { a.setLoop(THREE.LoopOnce); a.clampWhenFinished = true; }
      return [c.name, a];
    }));
    this.animations = gltf.animations;
    this.rng = new Rng(seed);
    this.aim = new Aim(this);
    this.gear = Object.fromEntries(Object.entries(ITEMS).map(([id, item]) => [id, item.make(this)]));
    this.race = online || rivals.length || rivals > 0 ? new Race(this, rivals, skill, online) : null;
    this.opponents = this.race?.rivals || this.platforms.filter(p => p.checkpoint && p !== this.platforms[0]).map(p => new Dummy(p, this.group));
    if (this.race) this.race.lineUp(); else this.respawn(this.platforms[0]);
    this.animate('Idle');
    this.systems = SYSTEMS.map(S => new S(this));
    this.sync = online ? { now: online.now || (() => performance.now()), began: null, ticks: 0 } : null; // online: the clock starts at begin()
    if (online) this.systems.push(this.net = new Online(this, online.room, this.opponents));
    this.abilities = this.systems.find(s => s instanceof Abilities);
  }

  build(maps) {
    this.scenery = [];
    const o = { x: 0, y: 0, z: 0 }, list = [{ ...checkpointAt({ x: 0, y: 0, z: -CHECKPOINT.l }), gate: true }];
    maps.forEach((map, i) => {
      const move = p => ({ ...p, x: p.x + o.x, y: p.y + o.y, z: p.z + o.z });
      list.push(...map.pieces.map(move));
      map.decor.forEach(d => { const m = decor(move(d)); this.group.add(m); this.scenery.push(m); });
      const end = move(map.exit);
      list.push({ ...checkpointAt(end), gate: true, finish: i === maps.length - 1 });
      Object.assign(o, { x: end.x, y: end.y, z: end.z + CHECKPOINT.l });
    });
    this.platforms = list.map((p, phase) => ({ ...p, phase, homeX: p.x, checkpoint: isIsland(p), gone: 0, stood: 0, itemBack: 0, dx: 0, mesh: platform(p) }));
    for (const p of this.platforms) {
      this.group.add(p.mesh);
      const extra = p.finish ? 'finish_arch' : p === this.platforms[0] ? 'start_arch' : null;
      if (!extra) continue;
      const m = model(extra);
      m.position.copy(at(p));
      m.scale.setScalar(ARCH_SCALE);
      this.group.add(m);
      if (extra === 'start_arch') this.arch = m;
    }
  }

  /** Everyone in the race. */
  get racers() { return [this, ...this.opponents]; }

  /** Everything that can be hit: { x, y, z, open, hit(knockback, damage) }. Only opponents are racers. */
  get everyone() { return [...this.opponents, ...this.systems.flatMap(s => s.targets || [])]; }

  showItem() {
    const { item } = this;
    this.hooks.item(item && ITEMS[item.id], item?.uses || 0, this.pocket.map(i => ITEMS[i.id].name));
  }

  /** What can be aimed at from here. Smoke hides things. */
  targets(from) { return this.everyone.filter(o => o.open && this.systems.every(s => s.sees?.(from, o) ?? true)); }

  /** Left click. */
  use() {
    const { motor, item } = this;
    if (!item && this.spent) this.hooks.sound('empty_click');
    if (!item || this.done || this.falling || this.race?.waiting || !['Normal', 'WallRunning'].includes(motor.state) || motor.stun > 0 || this.effects.frozen) return;
    if (!this.gear[item.id].use()) return;
    this.spend();
    this.spent = !this.item;
  }

  /** Neither a platform nor smoke between two points. */
  clear(a, b) { return this.pickups.clear(a, b); }
  lucky() { this.hooks.note('Lucky!', 'Your clover made that one free.'); }
  /** Where someone whose last checkpoint is p comes back. The storm can move them on. */
  respawnFrom(p) { return this.systems.reduce((q, s) => s.respawnAt?.(q) || q, p); }

  /** The race stops where it is: nothing is sent or heard, the course stands still and is still drawn, until it's disposed. */
  halt() {
    this.halted = true;
    this.net?.dispose();
  }

  dispose() {
    this.systems.forEach(s => s.dispose?.());
    this.opponents.forEach(o => o.dispose());
    this.mixer.stopAllAction();
    this.group.removeFromParent();
    free(this.group);
  }

  press(name) { this.pressed[name] = true; }

  frame(dt) {
    if (this.sync) this.catchUp(dt);
    else { this.left = Math.min(this.left + (evenly(dt) * TICK || dt), 0.1); while (this.left >= TICK - 1e-6) { this.tick(); this.left -= TICK; } }
    this.draw(dt);
  }

  /** Online: the course's clock is the real time since begin, so a slow or hidden computer catches up rather than falling behind. 30 ticks a frame at most. */
  catchUp(dt = 0) {
    const { sync } = this;
    if (sync.began === null || this.halted) return;
    const exact = (sync.now() - sync.began) / 1000 / TICK, even = sync.ticks + evenly(dt);
    const due = evenly(dt) && Math.abs(even - exact) < 1 ? even : Math.floor(exact + 1e-6);
    for (let n = 0; n < 30 && sync.ticks < due; n++) { sync.ticks++; this.tick(); }
  }

  /** Online: the countdown and the course clock start from here. */
  startClock() {
    this.time = 0;
    if (this.sync) Object.assign(this.sync, { began: this.sync.now(), ticks: 0 });
  }

  tick() {
    if (this.sync?.began === null || this.halted) return; // online, before begin(): the course stands still at time 0
    this.time += TICK;
    if (this.started && (!this.done || this.race)) this.clock += TICK; // goes on for the others
    this.movePlatforms();
    this.race?.tick();
    if (this.race?.waiting) { this.pressed = {}; return; }
    this.aim.tick();
    Object.values(this.gear).forEach(g => g.tick?.());
    this.opponents.forEach(o => o.tick());
    this.systems.forEach(s => s.tick?.());
    this.move();
  }

  /** What the player is pressing, relative to the camera. */
  controls() {
    if (this.pressed.shove) this.shove(this.ahead);
    const { keys: k, pressed, done } = this, sx = (k.has('right') - k.has('left')) + this.stick.x, sy = (k.has('up') - k.has('down')) + this.stick.y;
    const len = Math.max(1, Math.hypot(sx, sy)), c = Math.cos(this.look.yaw), s = Math.sin(this.look.yaw);
    const mx = done ? 0 : (sx * c + sy * s) / len, mz = done ? 0 : (sy * c - sx * s) / len;
    if (mx || mz) this.started = true;
    return { mx, mz, jump: !!pressed.jump && !done, dive: !!pressed.dive && !done, held: k.has('jump'), hook: pressed.hook && !done ? this.ahead : null };
  }

  /** Where the camera points, along the ground. */
  get ahead() { return { x: Math.sin(this.look.yaw), z: Math.cos(this.look.yaw) }; }
  get sight() { return this.aim.active ? this.ahead : null; }
  get aimSpeed() { return this.aim.speed; }
  sound(name) { this.hooks.sound(name); }
  hurting(amount) { this.hooks.hurt(amount); }
  finish() { this.race?.finished(this); this.hooks.finish(this.clock + this.penalty); }
  blown(seconds) { this.hooks.note(`Blown ahead: +${seconds} seconds`, 'The storm reached your checkpoint, so you’re at the next one.'); }
  got(id, pocketed) { this.spent = false; this.hooks.note(ITEMS[id].name, ITEMS[id].about + (pocketed ? ' Press Q to switch to it.' : '')); }
  place(spot) { super.place(spot); this.focus = null; }

  movePlatforms() {
    for (const p of this.platforms) {
      if (p.kind === 'sliding') {
        const x = p.homeX + slideOffset(this.time, p.phase, p.w);
        p.dx = x - p.x;
        p.x = x;
        p.mesh.position.x = -x;
      }
      if (p.kind === 'crumbling') {
        if (p.gone) {
          p.gone += TICK;
          p.mesh.position.y = p.y - 12 * (p.gone - TICK) ** 2;
          if (p.gone > HAZARD.crumbleReturn) { p.gone = 0; p.stood = 0; p.mesh.position.y = p.y; }
        } else if (p.stood || this.racers.some(r => r.standing === p)) {
          p.stood += TICK;
          p.mesh.position.y = p.y + Math.sin(p.stood * 70) * 0.03;
          if (p.stood > crumbleDelay(p.l)) { p.gone = TICK; this.hooks.sound('platform_crumble'); }
        }
      }
      if (p.itemBack) { p.itemBack = Math.max(0, p.itemBack - TICK); if (!p.itemBack) p.mesh.userData.item.visible = true; }
    }
  }

  animate(name) {
    if (this.playing === name) return;
    const next = this.clips[name];
    next.reset().play();
    if (this.playing) next.crossFadeFrom(this.clips[this.playing], name === 'BellySlide' ? 0.04 : 0.1, false);
    this.playing = name;
  }

  draw(dt) {
    const { pos, motor, stage } = this;
    // Don't draw what the fog hides.
    for (const p of this.platforms) p.mesh.visible = Math.abs(p.z - pos.z) < 390 && p.gone < 1.2;
    for (const m of this.scenery) m.visible = Math.abs(m.position.z - pos.z) < 390;
    for (const p of this.platforms) animateHazard(p.mesh, p.kind === 'hammer' ? hammerSwing(this.time, p.phase, p.w) : 0, dt);
    this.runner.position.copy(at(pos));
    // Turn the short way round towards the way we're facing.
    const want = Math.atan2(-motor.facing.x, motor.facing.z), turn = want - this.runner.rotation.y;
    this.runner.rotation.y += Math.atan2(Math.sin(turn), Math.cos(turn)) * Math.min(1, dt * 16);
    this.animate(this.pickAnimation());
    this.clips.Run.timeScale = Math.max(0.5, Math.hypot(motor.v.x, motor.v.z) / 8) * (motor.v.x * motor.facing.x + motor.v.z * motor.facing.z < -0.5 ? -1 : 1); // backwards when backing away
    for (const [id, g] of Object.entries(this.gear)) g.draw?.(dt, this.item?.id === id);
    this.mixer.update(this.effects.frozen ? 0 : dt);
    for (const o of this.opponents) o.draw(dt, Math.abs(o.z - pos.z) < 110);
    this.systems.forEach(s => s.draw?.(dt));
    this.aim.draw(dt, stage.camera);
    this.systems.forEach(s => s.camera?.(dt, stage.camera));
    this.arch.visible = Math.abs(stage.camera.position.z - this.arch.position.z) > 10; // don't block the view at the start
    stage.light(at(this.focus, 1.2));
    this.hooks.clock(this.took ?? this.clock + this.penalty);
    this.hooks.health(this.health.current, this.health.max);
    this.hooks.hook?.(this.motor.has('GrapplingHook') ? this.hookBack : null);
    if (this.race) this.hooks.place(this.race.placeOf(this), this.racers.length);
  }
}
