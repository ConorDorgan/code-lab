// Someone running the course: movement, collisions, health, hazards, checkpoints and pick-ups. The player and the
// computer rivals are both one of these, so they play by the same rules. A subclass has controls(), which says what it
// wants to do this tick, and may have sound(name), finish(), blown(seconds), hurting(amount), got(id, pocketed) and showItem(). `sight` is the direction
// they're aiming in, if they are, and `aimSpeed` how much that slows them.
import { bottomOf, fanScale, HAZARD, Health, hammerScale, hammerSwing, isIsland, LEDGE, Motor, runAxis, WALL } from './rules.js';
import { size } from './rules-weapons.js';
import { ITEMS } from './items.js';
import { Effects, IMMUNE, lift, rollItem } from './rules-pickups.js';
import { findHook, HOOK, launch, useIsFree } from './rules-match.js';

export const TICK = 1 / 60;
const RADIUS = 0.3, HEIGHT = 1.5, STEP = 0.3;

export class Runner {
  /** `world` is the Play. */
  constructor(stats) {
    this.motor = new Motor(stats);
    this.health = new Health(stats);
    this.effects = new Effects();
    this.item = null; // { id, uses }
    this.pocket = []; // more of them, with Big Pockets
    this.hook = null; // where the grappling hook is pulling to: { platform, x, y, z, was }
    this.hookBack = 0; // seconds until it can be fired again
    this.shoveBack = 0; // and until they can shove
    this.penalty = 0; // seconds added to their time
  }

  // ---------- As pick-ups, weapons, dogs and rivals see them ----------

  get x() { return this.pos.x; }
  get y() { return this.pos.y; }
  get z() { return this.pos.z; }
  get v() { return this.motor.v; }
  get facing() { return this.motor.facing; }
  get stats() { return this.motor.stats; }
  get grounded() { return !!this.standing; }
  get open() { return !this.done && !this.falling && !this.effects.immune; }

  /** Out of the race for the moment, not just safe from hits. */
  get gone() { return !!this.done || !!this.falling; }

  hit(knockback, damage, stun, immune = IMMUNE.hit) {
    if (!this.open) return;
    this.hurt(damage, knockback && size(knockback) ? knockback : null, stun);
    this.hitAt = this.world.time;
    this.effects.immune = immune;
  }

  /** Called every tick while a rope drags them. */
  pull(v) { this.motor.knockback(v); this.held = null; }

  get canShove() { return !this.shoveBack && !this.gone && !this.effects.frozen && this.motor.state === 'Normal' && this.motor.stun <= 0; }

  /** Pushes whoever is close in the direction { x, z }. */
  shove(facing) {
    if (!this.canShove) return;
    this.shoveBack = this.stats.shoveCooldown;
    this.motor.facing = facing;
    this.world.shots.shove(this, facing);
  }

  drop() { if (this.item) this.loseItem(); }

  /** For the swapper. */
  place({ x, y, z, v }) {
    const { facing, motor } = this, { platforms } = this.world, islands = platforms.filter(p => isIsland(p) || p.checkpoint);
    this.pos = { x, y, z };
    this.standing = this.held = null;
    motor.reset();
    Object.assign(motor, { v: { ...v }, facing });
    this.checkpoint = islands.filter(p => !p.finish && p.z - p.l / 2 <= z).reduce((a, b) => b.z > a.z ? b : a, platforms[0]);
    this.safe = 1;
  }

  // ---------- Pick-ups ----------

  give(id) {
    const got = { id, uses: ITEMS[id].uses }, room = this.item && this.pocket.length + 1 < this.motor.stats.itemSlots;
    if (room) this.pocket.push(got); else this.item = got;
    this.showItem?.();
    this.got?.(id, room);
  }

  /** Q: swaps what's in hand with what's in the pocket. */
  switchItem() {
    if (!this.pocket.length) return;
    this.pocket.push(this.item);
    this.item = this.pocket.shift();
    this.showItem?.();
  }

  /** Used up or dropped, so the next one comes out of the pocket. */
  loseItem() { this.item = this.pocket.shift() || null; this.showItem?.(); }

  /** One use of what's in hand, unless a Lucky Clover makes it free. */
  spend() {
    if (useIsFree(this.world.rng, this.stats)) { this.lucky?.(); this.showItem?.(); }
    else if (--this.item.uses) this.showItem?.();
    else this.loseItem();
  }

  // ---------- The grappling hook ----------

  /** Fires it the way { x, z } points. Returns false if there's nothing to hook. */
  throwHook(way) {
    const { motor, pos } = this, { platforms } = this.world;
    if (!motor.has('GrapplingHook') || this.hookBack || this.hook || motor.stun > 0 || this.done) return false;
    const found = findHook(pos, way, platforms, (a, b) => this.world.clear(a, b));
    if (!found) return false;
    const platform = platforms[found.index];
    this.hook = { ...found, platform, was: platform.x };
    this.hookBack = HOOK.cooldown;
    this.standing = this.held = null;
    motor.startReel();
    this.sound('rope_pull');
    return true;
  }

  /** Where it's hooked now, since platforms can slide. */
  hookSpot() { const { x, y, z, platform, was } = this.hook; return { x: x + platform.x - was, y, z }; }

  // ---------- Health and checkpoints ----------

  /** Seconds from falling to being back. The playtest is quicker than the game's 2.5, except in a match. */
  get downTime() { return this.stats.respawnTime * (this.world.realRespawn ? 1 : 0.32); }


  /** Takes health, and pushes the runner if there's a knockback. No health left means back to the checkpoint. */
  hurt(amount, knockback, stun) {
    if (this.done || this.falling || !this.effects.takeHit()) return;
    if (knockback) { this.motor.knockback(knockback, stun); this.standing = this.held = null; }
    if (amount) this.hurting?.(amount);
    this.drain(amount);
  }

  /** Takes health without it being a hit: no flash, and shields don't stop it or pop. */
  drain(amount) {
    if (this.done || this.falling || !this.health.hurt(amount)) return;
    this.falling = this.downTime;
    this.sound('fall');
  }

  /** How far down counts as fallen: a bit below the lowest thing nearby, since courses can drop a long way. */
  floor() {
    const near = this.world.platforms.filter(p => Math.abs(p.z - this.pos.z) < p.l / 2 + 30);
    return Math.min(this.checkpoint.y, ...near.map(p => p.y)) - 10;
  }

  respawn(p) {
    this.checkpoint = p;
    this.pos = { x: p.x, y: p.y, z: p.z };
    this.standing = p;
    this.held = null;
    this.falling = 0;
    this.motor.reset();
    this.health.reset();
    this.effects.reset();
    this.effects.immune = IMMUNE.respawn;
    this.hook = null;
  }

  // ---------- Moving ----------

  move() {
    const { motor, pos } = this;
    this.hookBack = Math.max(0, this.hookBack - TICK);
    this.shoveBack = Math.max(0, this.shoveBack - TICK);
    if (this.falling) {
      this.falling -= TICK;
      if (this.falling <= 0) {
        const from = this.checkpoint, { world } = this;
        this.respawn(world.respawnFrom(from));
        this.sound('respawn');
        if (this.checkpoint !== from) { this.penalty += world.weather.penalty; this.blown?.(world.weather.penalty); }
      }
      this.pressed = {}; // or a dive pressed on the way down happens at the checkpoint
      return;
    }
    this.health.tick(TICK);
    motor.speedFactor = this.health.speedFactor * this.effects.speedFactor * (this.aimSpeed ?? 1);
    if (this.effects.frozen) {
      pos.x += (this.standing || this.held)?.dx || 0;
      if (this.standing?.gone) this.standing = null;
      this.pressed = {};
      return this.hazards();
    }
    if (this.effects.floating) motor.v.y = lift(motor.v.y, TICK);

    const { mx, mz, jump, dive, held, hook } = this.controls();
    if (hook) this.throwHook(hook);
    const carrier = this.standing || this.held;
    if (carrier) { pos.x += carrier.dx; if (carrier.gone) this.standing = null; }
    if (this.held?.gone) { motor.letGo(); this.held = null; } // it crumbled away
    const grounded = !!this.standing, before = motor.state, wasFalling = motor.v.y;
    const ledge = grounded ? null : this.findLedge(mx, mz);
    const spot = this.hook && this.hookSpot(), pull = spot && { x: spot.x - pos.x, y: spot.y - pos.y, z: spot.z - pos.z };
    const d = motor.step({ mx, mz, jump, dive, held, grounded, ledge, wall: grounded ? null : this.findWall(), hook: pull }, TICK);
    this.pressed = {};
    if (this.sight && motor.state === 'Normal') motor.facing = this.sight;
    if (motor.jumped) { this.sound('jump'); motor.jumped = false; }
    if (motor.state !== 'Grappling') this.hook = null;
    if (motor.bounced) this.bounce();
    if (motor.state !== before) {
      if (motor.state === 'Hanging') { this.held = ledge.platform; this.standing = null; this.sound('ledge_grab'); }
      if (motor.state === 'WallRunning') this.sound('land');
      if (motor.state === 'Diving' && before === 'Normal') this.sound('dive');
      if (motor.state === 'Sliding') this.sound('belly_slide');
      if (motor.state === 'Normal') this.held = null;
    }

    if (motor.state === 'Hanging' || motor.state === 'Climbing') this.climb(d);
    else { this.collide(d); if (!grounded && this.standing && wasFalling < -4 && motor.state === 'Normal') this.sound('land'); }
    this.hazards();
    if (pos.y < this.floor() && !this.falling) { this.falling = this.downTime; this.sound('fall'); }
  }

  /** Hanging from a ledge or climbing it. Low ones would put their feet through the ground, and climbing would then take them too high. */
  climb(d) {
    const { pos, held } = this, ground = this.world.platforms.filter(p => !p.gone && p !== held && p.y <= pos.y + 0.05 && this.over(p, 0.1)).reduce((y, p) => Math.max(y, p.y), -Infinity);
    pos.x += d.x;
    pos.y = Math.min(Math.max(pos.y + d.y, ground), held ? held.y : Infinity);
    pos.z += d.z;
    this.standing = null;
  }

  /** Trampoline Butt: throws whoever is close by. */
  bounce() {
    this.motor.bounced = false;
    this.sound('balloon_up');
    this.world.abilities?.bounced(this);
    for (const { target, knockback } of launch(this, [...this.world.racers, ...this.world.everyone].filter((r, i, all) => r !== this && all.indexOf(r) === i))) target.hit(knockback, 0);
  }

  over(p, grow = 0) { return Math.abs(this.pos.x - p.x) <= p.w / 2 + grow && Math.abs(this.pos.z - p.z) <= p.l / 2 + grow; }

  collide(d) {
    const { pos, motor } = this, step = this.standing ? STEP : 0.05; // in the air there's no stepping up: a bit too low means the ledge
    for (const axis of ['x', 'z']) {
      pos[axis] += d[axis];
      for (const p of this.world.platforms) {
        if (p.gone || p.y - pos.y <= step || pos.y + HEIGHT <= bottomOf(p) || !this.over(p, RADIUS)) continue;
        // Push out through the nearest side, which is short even when clipping the edge of a big island.
        const deep = { x: p.w / 2 + RADIUS - Math.abs(pos.x - p.x), z: p.l / 2 + RADIUS - Math.abs(pos.z - p.z) }, out = deep.x < deep.z ? 'x' : 'z';
        pos[out] += (pos[out] < p[out] ? -1 : 1) * (deep[out] + 0.0001);
        motor.v[out] = 0;
      }
    }
    const from = pos.y, snap = this.standing && motor.v.y <= 0 ? STEP : 0;
    pos.y += d.y;
    let floor = null;
    for (const p of this.world.platforms) {
      if (p.gone || !this.over(p, 0.1)) continue;
      if (motor.v.y <= 0 && from >= p.y - Math.max(snap, 0.05) && pos.y <= p.y + snap && (!floor || p.y > floor.y)) floor = p;
      const under = bottomOf(p);
      if (motor.v.y > 0 && from + HEIGHT <= under && pos.y + HEIGHT > under) { pos.y = under - HEIGHT; motor.v.y = 0; }
    }
    this.standing = floor;
    if (!floor) return;
    pos.y = floor.y;
    if (floor.checkpoint && floor.z > this.checkpoint.z && !this.done) {
      this.checkpoint = floor;
      if (floor.finish) { this.done = true; this.sound('finish'); this.finish?.(); } else this.sound('checkpoint');
    }
  }

  findLedge(mx, mz) {
    const { pos, motor } = this;
    let best = null;
    for (const p of this.world.platforms) {
      const height = p.y - pos.y;
      if (p.gone || height < LEDGE.minHeight || height > LEDGE.maxHeight) continue;
      const nx = Math.max(p.x - p.w / 2, Math.min(p.x + p.w / 2, pos.x)) - pos.x, nz = Math.max(p.z - p.l / 2, Math.min(p.z + p.l / 2, pos.z)) - pos.z;
      const distance = Math.hypot(nx, nz);
      if (distance < 0.01 || distance > LEDGE.maxDistance || (best && best.distance < distance)) continue;
      const x = nx / distance, z = nz / distance, moving = mx || mz;
      if ((moving ? mx * x + mz * z : motor.facing.x * x + motor.facing.z * z) < 0.3) continue;
      best = { height, x, z, distance, platform: p };
    }
    return best;
  }

  /** The direction out of a wall we could run along, or null. */
  findWall() {
    const { pos } = this;
    for (const p of this.world.platforms) {
      if (p.kind !== 'wall' || p.y - pos.y < WALL.belowTop || pos.y - (p.y - p.h) < WALL.aboveBottom) continue;
      const along = runAxis(p), across = along === 'z' ? 'x' : 'z', half = across === 'x' ? [p.w / 2, p.l / 2] : [p.l / 2, p.w / 2];
      if (Math.abs(pos[along] - p[along]) > half[1]) continue;
      const side = Math.sign(pos[across] - p[across]), distance = Math.abs(pos[across] - p[across]) - half[0];
      if (distance >= 0 && distance <= WALL.maxDistance) return { x: 0, z: 0, [across]: side };
    }
    return null;
  }

  hazards() {
    const { pos, motor } = this;
    this.safe = Math.max(0, (this.safe || 0) - TICK);
    for (const p of this.world.platforms) {
      if (p.kind === 'fan' && !this.effects.frozen && this.over(p) && pos.y >= p.y - 0.1 && pos.y < p.y + HAZARD.fanHeight * fanScale(p.l) && motor.state !== 'Hanging') pos.x += HAZARD.fanSpeed * TICK;
      if (p.kind === 'hammer' && !this.safe) {
        const a = hammerSwing(this.world.time, p.phase, p.w), size = hammerScale(p.w), length = HAZARD.hammerLength * size, force = 10 * Math.sqrt(size);
        const x = p.x + Math.sin(a) * length, y = p.y + HAZARD.hammerPivot * size - Math.cos(a) * length;
        if (Math.hypot(pos.x - x, pos.y + HEIGHT / 2 - y, pos.z - p.z) < HAZARD.hammerRadius * size + RADIUS) {
          const way = hammerSwing(this.world.time + 0.01, p.phase, p.w) >= a ? 1 : -1;
          this.hurt(HAZARD.hammerDamage, { x: way * force, y: force / 2, z: 0 });
          this.safe = 1;
          this.sound('shove_hit');
        }
      }
      if (p.item && !p.itemBack && Math.hypot(pos.x - p.x, pos.y - p.y, pos.z - p.z) < 1) {
        p.itemBack = 5;
        p.mesh.userData.item.visible = false;
        this.sound('pickup');
        const { racers, rng } = this.world;
        this.give(rollItem(rng, racers.filter(r => r !== this && r.z > pos.z).length + 1, racers.length, this.health.current, ITEMS));
      }
    }
  }

  pickAnimation() {
    const { motor } = this, speed = Math.hypot(motor.v.x, motor.v.z);
    if (this.done && this.standing) return 'Victory';
    if (motor.state === 'Grappling') return 'Fall';
    if (motor.state === 'Diving') return 'Dive';
    if (motor.state === 'Sliding') return 'BellySlide';
    if (motor.state === 'Hanging') return 'LedgeHang';
    if (motor.state === 'Climbing') return 'LedgeClimb';
    if (motor.state === 'WallRunning') return motor.wall.x * motor.facing.z - motor.wall.z * motor.facing.x > 0 ? 'WallRunLeft' : 'WallRunRight';
    if (motor.stun > 0) return 'Stumble';
    if (this.shoveBack > this.stats.shoveCooldown - 0.35) return 'Shove';
    if (!this.standing) return motor.v.y > 0 ? 'Jump' : 'Fall';
    return speed > 0.5 ? 'Run' : 'Idle';
  }
}
