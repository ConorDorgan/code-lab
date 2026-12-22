// Runs the course with the game's movement, so jumps can be felt before the Unity version exists.
import { bottomOf, checkpointAt, CHECKPOINT, crumbleDelay, fanScale, HAZARD, Health, hammerScale, hammerSwing, isIsland, LEDGE, Motor, runAxis, slideOffset, WALL } from './rules.js';
import { animateHazard, ARCH_SCALE, at, decor, model, platform, runnerModel, THREE } from './view.js';
import { ITEMS } from './items.js';
import { Aim } from './aim.js';
import { Shots } from './weapons.js';
import { SHOVE } from './rules-weapons.js';
import { Dummy } from './opponents.js';
import { Dogs } from './dogs.js';
import { Goblins } from './goblin.js';
import { Me, PickupEffects } from './pickups.js';
import { Weather } from './storm.js';
import { Effects, IMMUNE, lift, rollItem } from './rules-pickups.js';
import { Rng } from './rules-rng.js';

// Things that run alongside the race, such as a storm. Each is a class taking the Play, with any of
// tick() (60 times a second), draw(dt), camera(dt, camera), respawnAt(checkpoint) and dispose(). Built after the course and the opponents.
// `targets` lists anything in it that weapons can hit.
const SYSTEMS = [Dogs, PickupEffects, Shots, Weather, Goblins];

const TICK = 1 / 60, RADIUS = 0.3, HEIGHT = 1.5, STEP = 0.3;
const LOOPS = ['WallRunLeft', 'WallRunRight', 'Idle', 'Run', 'Fall', 'Victory', 'BellySlide', 'LedgeHang'];

export class Play {
  /** options: { storm, seed, race, goblins }, for storm.js and goblin.js. */
  constructor(stage, maps, stats, hooks, options = {}) {
    Object.assign(this, { stage, hooks, options, maps, group: new THREE.Group(), keys: new Set(), stick: { x: 0, y: 0 }, pressed: {}, time: 0, clock: 0, penalty: 0, left: 0 });
    this.motor = new Motor(stats);
    this.look = { yaw: 0, pitch: 0.3 };
    this.build(maps);
    stage.scene.add(this.group);
    const gltf = runnerModel();
    this.runner = gltf.scene;
    this.group.add(this.runner);
    this.mixer = new THREE.AnimationMixer(this.runner);
    this.clips = Object.fromEntries(gltf.animations.map(c => {
      const a = this.mixer.clipAction(c);
      if (!LOOPS.includes(c.name)) { a.setLoop(THREE.LoopOnce); a.clampWhenFinished = true; }
      return [c.name, a];
    }));
    this.animations = gltf.animations;
    this.health = new Health();
    this.effects = new Effects();
    this.me = new Me(this); // the runner, as pick-ups and opponents see them
    this.rng = new Rng(Date.now());
    this.item = null; // { id, uses }
    this.aim = new Aim(this);
    this.shoveBack = 0;
    this.pocket = []; // more of them, with Big Pockets
    this.gear = Object.fromEntries(Object.entries(ITEMS).map(([id, item]) => [id, item.make(this)]));
    this.opponents = this.platforms.filter(p => p.checkpoint && p !== this.platforms[0]).map(p => new Dummy(p, this.group));
    this.respawn(this.platforms[0]);
    this.animate('Idle');
    this.systems = SYSTEMS.map(S => new S(this));
  }

  build(maps) {
    this.scenery = [];
    const o = { x: 0, y: 0, z: 0 }, list = [checkpointAt({ x: 0, y: 0, z: -CHECKPOINT.l })];
    maps.forEach((map, i) => {
      const move = p => ({ ...p, x: p.x + o.x, y: p.y + o.y, z: p.z + o.z });
      list.push(...map.pieces.map(move));
      map.decor.forEach(d => { const m = decor(move(d)); this.group.add(m); this.scenery.push(m); });
      const end = move(map.exit);
      list.push({ ...checkpointAt(end), finish: i === maps.length - 1 });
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

  /** Everything that can be hit: { x, y, z, open, hit(knockback, damage) }. Only opponents are racers. */
  get everyone() { return [...this.opponents, ...this.systems.flatMap(s => s.targets || [])]; }

  give(id) {
    const got = { id, uses: ITEMS[id].uses }, room = this.item && this.pocket.length + 1 < this.motor.stats.itemSlots;
    if (room) this.pocket.push(got); else this.item = got;
    this.spent = false;
    this.showItem();
    this.hooks.note(ITEMS[id].name, ITEMS[id].about + (room ? ' Press Q to switch to it.' : ''));
  }

  /** Q: swaps what's in hand with what's in the pocket. */
  switchItem() {
    if (!this.pocket.length) return;
    this.pocket.push(this.item);
    this.item = this.pocket.shift();
    this.showItem();
  }

  /** Used up or dropped, so the next one comes out of the pocket. */
  loseItem() { this.item = this.pocket.shift() || null; this.showItem(); }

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
    if (!item || this.done || this.falling || !['Normal', 'WallRunning'].includes(motor.state) || motor.stun > 0 || this.effects.frozen) return;
    if (!this.gear[item.id].use()) return;
    if (--item.uses) this.showItem(); else { this.loseItem(); this.spent = !this.item; }
  }

  /** F. */
  shove() {
    const { motor, look } = this;
    if (this.shoveBack || this.done || motor.state !== 'Normal' || motor.stun > 0) return;
    this.shoveBack = SHOVE.cooldown;
    motor.facing = { x: Math.sin(look.yaw), z: Math.cos(look.yaw) };
    this.shots.shove(this.me, motor.facing);
  }

  /** Takes health, and pushes the runner if there's a knockback. No health left means back to the checkpoint. */
  hurt(amount, knockback, stun) {
    if (this.done || this.falling || !this.effects.takeHit()) return;
    if (knockback) { this.motor.knockback(knockback, stun); this.standing = this.held = null; }
    if (amount) this.hooks.hurt(amount);
    this.drain(amount);
  }

  /** Takes health without it being a hit: no flash, and shields don't stop it or pop. */
  drain(amount) {
    if (this.done || this.falling || !this.health.hurt(amount)) return;
    this.falling = 0.8;
    this.hooks.sound('fall');
  }

  /** Where someone whose last checkpoint is p comes back. The storm can move them on. */
  respawnFrom(p) { return this.systems.reduce((q, s) => s.respawnAt?.(q) || q, p); }

  dispose() {
    this.systems.forEach(s => s.dispose?.());
    this.opponents.forEach(o => o.dispose());
    this.mixer.stopAllAction();
    this.group.removeFromParent();
  }

  /** How far down counts as fallen: a bit below the lowest thing nearby, since courses can drop a long way. */
  floor() {
    const near = this.platforms.filter(p => Math.abs(p.z - this.pos.z) < p.l / 2 + 30);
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
  }

  press(name) { this.pressed[name] = true; }

  frame(dt) {
    this.left = Math.min(this.left + dt, 0.1);
    while (this.left >= TICK) { this.tick(); this.left -= TICK; }
    this.draw(dt);
  }

  tick() {
    const { motor, pos } = this;
    this.time += TICK;
    if (!this.done && this.started) this.clock += TICK;
    this.movePlatforms();
    this.aim.tick();
    Object.values(this.gear).forEach(g => g.tick?.());
    this.opponents.forEach(o => o.tick());
    this.systems.forEach(s => s.tick?.());
    if (this.falling) {
      this.falling -= TICK;
      if (this.falling <= 0) {
        const from = this.checkpoint;
        this.respawn(this.respawnFrom(from));
        this.hooks.sound('respawn');
        if (this.checkpoint !== from) {
          this.penalty += this.weather.penalty;
          this.hooks.note(`Blown ahead: +${this.weather.penalty} seconds`, 'The storm reached your checkpoint, so you’re at the next one.');
        }
      }
      return;
    }
    this.health.tick(TICK);
    motor.speedFactor = this.health.speedFactor * this.effects.speedFactor * this.aim.speed;
    if (this.effects.frozen) {
      pos.x += (this.standing || this.held)?.dx || 0;
      if (this.standing?.gone) this.standing = null;
      this.pressed = {};
      return this.hazards();
    }
    if (this.effects.floating) motor.v.y = lift(motor.v.y, TICK);
    this.shoveBack = Math.max(0, this.shoveBack - TICK);
    if (this.pressed.shove) this.shove();

    // Directions are relative to the camera.
    const k = this.keys, sx = (k.has('right') - k.has('left')) + this.stick.x, sy = (k.has('up') - k.has('down')) + this.stick.y;
    const len = Math.max(1, Math.hypot(sx, sy)), c = Math.cos(this.look.yaw), s = Math.sin(this.look.yaw);
    const mx = this.done ? 0 : (sx * c + sy * s) / len, mz = this.done ? 0 : (sy * c - sx * s) / len;
    if (mx || mz) this.started = true;

    const carrier = this.standing || this.held;
    if (carrier) { pos.x += carrier.dx; if (carrier.gone) this.standing = null; }
    const grounded = !!this.standing, before = motor.state, wasFalling = motor.v.y;
    const ledge = grounded ? null : this.findLedge(mx, mz);
    const d = motor.step({ mx, mz, jump: !!this.pressed.jump && !this.done, dive: !!this.pressed.dive && !this.done, held: k.has('jump'), grounded, ledge, wall: grounded ? null : this.findWall() }, TICK);
    this.pressed = {};
    if (this.aim.active && motor.state === 'Normal') motor.facing = { x: Math.sin(this.look.yaw), z: Math.cos(this.look.yaw) };
    if (motor.jumped) { this.hooks.sound('jump'); motor.jumped = false; }
    if (motor.state !== before) {
      if (motor.state === 'Hanging') { this.held = ledge.platform; this.standing = null; this.hooks.sound('ledge_grab'); }
      if (motor.state === 'WallRunning') this.hooks.sound('land');
      if (motor.state === 'Diving' && before === 'Normal') this.hooks.sound('dive');
      if (motor.state === 'Sliding') this.hooks.sound('belly_slide');
      if (motor.state === 'Normal') this.held = null;
    }

    if (motor.state === 'Hanging' || motor.state === 'Climbing') { pos.x += d.x; pos.y += d.y; pos.z += d.z; this.standing = null; }
    else { this.collide(d); if (!grounded && this.standing && wasFalling < -4 && motor.state === 'Normal') this.hooks.sound('land'); }
    this.hazards();
    if (pos.y < this.floor() && !this.falling) { this.falling = 0.8; this.hooks.sound('fall'); }
  }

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
        } else if (this.standing === p || p.stood) {
          p.stood += TICK;
          p.mesh.position.y = p.y + Math.sin(p.stood * 70) * 0.03;
          if (p.stood > crumbleDelay(p.l)) { p.gone = TICK; this.hooks.sound('platform_crumble'); }
        }
      }
      if (p.itemBack) { p.itemBack = Math.max(0, p.itemBack - TICK); if (!p.itemBack) p.mesh.userData.item.visible = true; }
    }
  }

  over(p, grow = 0) { return Math.abs(this.pos.x - p.x) <= p.w / 2 + grow && Math.abs(this.pos.z - p.z) <= p.l / 2 + grow; }

  collide(d) {
    const { pos, motor } = this;
    for (const axis of ['x', 'z']) {
      pos[axis] += d[axis];
      for (const p of this.platforms) {
        if (p.gone || p.y - pos.y <= STEP || pos.y + HEIGHT <= bottomOf(p) || !this.over(p, RADIUS)) continue;
        // Push out through the nearest side, which is short even when clipping the edge of a big island.
        const deep = { x: p.w / 2 + RADIUS - Math.abs(pos.x - p.x), z: p.l / 2 + RADIUS - Math.abs(pos.z - p.z) }, out = deep.x < deep.z ? 'x' : 'z';
        pos[out] += (pos[out] < p[out] ? -1 : 1) * (deep[out] + 0.0001);
        motor.v[out] = 0;
      }
    }
    const from = pos.y, snap = this.standing && motor.v.y <= 0 ? STEP : 0;
    pos.y += d.y;
    let floor = null;
    for (const p of this.platforms) {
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
      if (floor.finish) { this.done = true; this.hooks.sound('finish'); this.hooks.finish(this.clock + this.penalty); } else this.hooks.sound('checkpoint');
    }
  }

  findLedge(mx, mz) {
    const { pos, motor } = this;
    let best = null;
    for (const p of this.platforms) {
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
    for (const p of this.platforms) {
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
    for (const p of this.platforms) {
      if (p.kind === 'fan' && !this.effects.frozen && this.over(p) && pos.y >= p.y - 0.1 && pos.y < p.y + HAZARD.fanHeight * fanScale(p.l) && motor.state !== 'Hanging') pos.x += HAZARD.fanSpeed * TICK;
      if (p.kind === 'hammer' && !this.safe) {
        const a = hammerSwing(this.time, p.phase, p.w), size = hammerScale(p.w), length = HAZARD.hammerLength * size, force = 10 * Math.sqrt(size);
        const x = p.x + Math.sin(a) * length, y = p.y + HAZARD.hammerPivot * size - Math.cos(a) * length;
        if (Math.hypot(pos.x - x, pos.y + HEIGHT / 2 - y, pos.z - p.z) < HAZARD.hammerRadius * size + RADIUS) {
          const way = hammerSwing(this.time + 0.01, p.phase, p.w) >= a ? 1 : -1;
          this.hurt(HAZARD.hammerDamage, { x: way * force, y: force / 2, z: 0 });
          this.safe = 1;
          this.hooks.sound('shove_hit');
        }
      }
      if (p.item && !p.itemBack && Math.hypot(pos.x - p.x, pos.y - p.y, pos.z - p.z) < 1) {
        p.itemBack = 5;
        p.mesh.userData.item.visible = false;
        this.hooks.sound('pickup');
        const ahead = this.opponents.filter(o => o.z > pos.z).length;
        this.give(rollItem(this.rng, ahead + 1, this.opponents.length + 1, this.health.current, ITEMS));
      }
    }
  }

  animate(name) {
    if (this.playing === name) return;
    const next = this.clips[name];
    next.reset().play();
    if (this.playing) next.crossFadeFrom(this.clips[this.playing], name === 'BellySlide' ? 0.04 : 0.1, false);
    this.playing = name;
  }

  pickAnimation() {
    const { motor } = this, speed = Math.hypot(motor.v.x, motor.v.z);
    if (this.done && this.standing) return 'Victory';
    if (motor.state === 'Diving') return 'Dive';
    if (motor.state === 'Sliding') return 'BellySlide';
    if (motor.state === 'Hanging') return 'LedgeHang';
    if (motor.state === 'Climbing') return 'LedgeClimb';
    if (motor.state === 'WallRunning') return motor.wall.x * motor.facing.z - motor.wall.z * motor.facing.x > 0 ? 'WallRunLeft' : 'WallRunRight';
    if (motor.stun > 0) return 'Stumble';
    if (this.shoveBack > SHOVE.cooldown - 0.35) return 'Shove';
    if (!this.standing) return motor.v.y > 0 ? 'Jump' : 'Fall';
    return speed > 0.5 ? 'Run' : 'Idle';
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
    this.hooks.clock(this.clock + this.penalty);
    this.hooks.health(this.health.current);
  }
}
