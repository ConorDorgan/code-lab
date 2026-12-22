// Runs the course with the game's movement, so jumps can be felt before the Unity version exists.
import { checkpointAt, CHECKPOINT, HAZARD, hammerSwing, LEDGE, Motor, slideOffset } from './rules.js';
import { animateHazard, at, decor, model, platform, runnerModel, THREE } from './view.js';

const TICK = 1 / 60, RADIUS = 0.3, HEIGHT = 1.5, STEP = 0.3;
const THICK = { solid: 1.4, hammer: 1.4, fan: 1.4, crumbling: 0.6, sliding: 0.5 };
const LOOPS = ['Idle', 'Run', 'Fall', 'Victory', 'BellySlide', 'LedgeHang'];

export class Play {
  constructor(stage, maps, stats, hooks) {
    Object.assign(this, { stage, hooks, group: new THREE.Group(), keys: new Set(), stick: { x: 0, y: 0 }, pressed: {}, time: 0, clock: 0, left: 0 });
    this.motor = new Motor(stats);
    this.look = { yaw: 0, pitch: 0.32 };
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
    this.respawn(this.platforms[0]);
    this.animate('Idle');
  }

  build(maps) {
    const o = { x: 0, y: 0, z: 0 }, list = [checkpointAt({ x: 0, y: 0, z: -CHECKPOINT.l })];
    maps.forEach((map, i) => {
      const move = p => ({ ...p, x: p.x + o.x, y: p.y + o.y, z: p.z + o.z });
      list.push(...map.pieces.map(move));
      map.decor.forEach(d => this.group.add(decor(move(d))));
      const end = move(map.exit);
      list.push({ ...checkpointAt(end), finish: i === maps.length - 1 });
      Object.assign(o, { x: end.x, y: end.y, z: end.z + CHECKPOINT.l });
    });
    this.platforms = list.map((p, phase) => ({ ...p, phase, homeX: p.x, gone: 0, stood: 0, itemBack: 0, dx: 0, mesh: platform(p) }));
    for (const p of this.platforms) {
      this.group.add(p.mesh);
      const extra = p.finish ? 'finish_arch' : p === this.platforms[0] ? 'start_arch' : p.checkpoint ? 'checkpoint_flag' : null;
      if (!extra) continue;
      const m = model(extra);
      m.position.copy(at(p));
      if (extra === 'checkpoint_flag') m.position.x += 4.2;
      this.group.add(m);
      if (extra === 'start_arch') this.arch = m;
    }
    this.floor = Math.min(...list.map(p => p.y)) - 9;
  }

  dispose() {
    this.mixer.stopAllAction();
    this.group.removeFromParent();
  }

  respawn(p) {
    this.checkpoint = p;
    this.pos = { x: p.x, y: p.y, z: p.z };
    this.standing = p;
    this.held = null;
    this.falling = 0;
    this.motor.reset();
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
    if (this.falling) {
      this.falling -= TICK;
      if (this.falling <= 0) { this.respawn(this.checkpoint); this.hooks.sound('respawn'); }
      return;
    }

    // Directions are relative to the camera.
    const k = this.keys, sx = (k.has('right') - k.has('left')) + this.stick.x, sy = (k.has('up') - k.has('down')) + this.stick.y;
    const len = Math.max(1, Math.hypot(sx, sy)), c = Math.cos(this.look.yaw), s = Math.sin(this.look.yaw);
    const mx = this.done ? 0 : (sx * c + sy * s) / len, mz = this.done ? 0 : (sy * c - sx * s) / len;
    if (mx || mz) this.started = true;

    const carrier = this.standing || this.held;
    if (carrier) { pos.x += carrier.dx; if (carrier.gone) this.standing = null; }
    const grounded = !!this.standing, before = motor.state, wasFalling = motor.v.y;
    const ledge = grounded ? null : this.findLedge(mx, mz);
    const d = motor.step({ mx, mz, jump: !!this.pressed.jump && !this.done, dive: !!this.pressed.dive && !this.done, held: k.has('jump'), grounded, ledge }, TICK);
    this.pressed = {};
    if (motor.jumped) { this.hooks.sound('jump'); motor.jumped = false; }
    if (motor.state !== before) {
      if (motor.state === 'Hanging') { this.held = ledge.platform; this.standing = null; this.hooks.sound('ledge_grab'); }
      if (motor.state === 'Diving' && before === 'Normal') this.hooks.sound('dive');
      if (motor.state === 'Sliding') this.hooks.sound('belly_slide');
      if (motor.state === 'Normal') this.held = null;
    }

    if (motor.state === 'Hanging' || motor.state === 'Climbing') { pos.x += d.x; pos.y += d.y; pos.z += d.z; this.standing = null; }
    else { this.collide(d); if (!grounded && this.standing && wasFalling < -4 && motor.state === 'Normal') this.hooks.sound('land'); }
    this.hazards();
    if (pos.y < this.floor && !this.falling) { this.falling = 0.8; this.hooks.sound('fall'); }
  }

  movePlatforms() {
    for (const p of this.platforms) {
      if (p.kind === 'sliding') {
        const x = p.homeX + slideOffset(this.time, p.phase);
        p.dx = x - p.x;
        p.x = x;
        p.mesh.position.x = -x;
      }
      if (p.kind === 'crumbling') {
        if (p.gone) {
          p.gone += TICK;
          p.mesh.position.y = p.y - 12 * (p.gone - TICK) ** 2;
          p.mesh.visible = p.gone < 1.2;
          if (p.gone > HAZARD.crumbleReturn) { p.gone = 0; p.stood = 0; p.mesh.visible = true; p.mesh.position.y = p.y; }
        } else if (this.standing === p || p.stood) {
          p.stood += TICK;
          p.mesh.position.y = p.y + Math.sin(p.stood * 70) * 0.03;
          if (p.stood > HAZARD.crumbleDelay) { p.gone = TICK; this.hooks.sound('platform_crumble'); }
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
        if (p.gone || p.y - pos.y <= STEP || pos.y + HEIGHT <= p.y - THICK[p.kind] || !this.over(p, RADIUS)) continue;
        const half = (axis === 'x' ? p.w : p.l) / 2 + RADIUS;
        pos[axis] = p[axis] + (pos[axis] < p[axis] ? -half : half) * 1.0001;
        motor.v[axis] = 0;
      }
    }
    const from = pos.y, snap = this.standing && motor.v.y <= 0 ? STEP : 0;
    pos.y += d.y;
    let floor = null;
    for (const p of this.platforms) {
      if (p.gone || !this.over(p, 0.1)) continue;
      if (motor.v.y <= 0 && from >= p.y - Math.max(snap, 0.05) && pos.y <= p.y + snap && (!floor || p.y > floor.y)) floor = p;
      const under = p.y - THICK[p.kind];
      if (motor.v.y > 0 && from + HEIGHT <= under && pos.y + HEIGHT > under) { pos.y = under - HEIGHT; motor.v.y = 0; }
    }
    this.standing = floor;
    if (!floor) return;
    pos.y = floor.y;
    if (floor.checkpoint && floor !== this.checkpoint && !this.done) {
      this.checkpoint = floor;
      if (floor.finish) { this.done = true; this.hooks.sound('finish'); this.hooks.finish(this.clock); } else this.hooks.sound('checkpoint');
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

  hazards() {
    const { pos, motor } = this;
    this.safe = Math.max(0, (this.safe || 0) - TICK);
    for (const p of this.platforms) {
      if (p.kind === 'fan' && this.over(p) && pos.y >= p.y - 0.1 && pos.y < p.y + HAZARD.fanHeight && motor.state !== 'Hanging') pos.x += HAZARD.fanSpeed * TICK;
      if (p.kind === 'hammer' && !this.safe) {
        const a = hammerSwing(this.time, p.phase);
        const x = p.x + Math.sin(a) * HAZARD.hammerLength, y = p.y + HAZARD.hammerPivot - Math.cos(a) * HAZARD.hammerLength;
        if (Math.hypot(pos.x - x, pos.y + HEIGHT / 2 - y, pos.z - p.z) < HAZARD.hammerRadius + RADIUS) {
          const way = hammerSwing(this.time + 0.01, p.phase) >= a ? 1 : -1;
          motor.knockback({ x: way * HAZARD.hammerForce, y: HAZARD.hammerForce / 2, z: 0 });
          this.standing = this.held = null;
          this.safe = 1;
          this.hooks.sound('shove_hit');
        }
      }
      if (p.item && !p.itemBack && Math.hypot(pos.x - p.x, pos.y - p.y, pos.z - p.z) < 1) {
        p.itemBack = 5;
        p.mesh.userData.item.visible = false;
        this.hooks.sound('pickup');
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
    if (motor.stun > 0) return 'Stumble';
    if (!this.standing) return motor.v.y > 0 ? 'Jump' : 'Fall';
    return speed > 0.5 ? 'Run' : 'Idle';
  }

  draw(dt) {
    const { pos, motor, look, stage } = this;
    for (const p of this.platforms) animateHazard(p.mesh, p.kind === 'hammer' ? hammerSwing(this.time, p.phase) : 0, dt);
    this.runner.position.copy(at(pos));
    // Turn the short way round towards the way we're facing.
    const want = Math.atan2(-motor.facing.x, motor.facing.z), turn = want - this.runner.rotation.y;
    this.runner.rotation.y += Math.atan2(Math.sin(turn), Math.cos(turn)) * Math.min(1, dt * 16);
    this.animate(this.pickAnimation());
    this.clips.Run.timeScale = Math.max(0.5, Math.hypot(motor.v.x, motor.v.z) / 8);
    this.mixer.update(dt);
    const focus = at(pos, 1.2), away = 7.5, flat = Math.cos(look.pitch) * away;
    const eye = focus.clone().add(new THREE.Vector3(Math.sin(look.yaw) * flat, Math.sin(look.pitch) * away, -Math.cos(look.yaw) * flat));
    const ease = this.eased ? 1 - Math.exp(-dt * 12) : 1;
    this.eased = true;
    stage.camera.position.lerp(eye, ease);
    (this.focus ||= focus.clone()).lerp(focus, ease);
    stage.camera.lookAt(this.focus);
    this.arch.visible = Math.abs(stage.camera.position.z - this.arch.position.z) > 7.5; // don't block the view at the start
    stage.light(this.focus);
    this.hooks.clock(this.clock);
  }
}
