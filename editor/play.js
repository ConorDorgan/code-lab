// Runs the course with the game's movement, so jumps can be felt before the Unity version exists.
import { aimBow, arrowHits, BOW, checkpointAt, CHECKPOINT, crumbleDelay, fanScale, GRAVITY, HAZARD, hammerScale, hammerSwing, isIsland, LEDGE, Motor, runAxis, slideOffset, WALL } from './rules.js';
import { animateHazard, ARCH_SCALE, at, decor, model, platform, runnerModel, THREE } from './view.js';

const TICK = 1 / 60, RADIUS = 0.3, HEIGHT = 1.5, STEP = 0.3;
const THICK = { solid: 1.4, hammer: 1.4, fan: 1.4, crumbling: 0.6, sliding: 0.5 };
const bottomOf = p => p.y - (p.kind === 'wall' ? p.h : THICK[p.kind]);
const LOOPS = ['WallRunLeft', 'WallRunRight', 'Idle', 'Run', 'Fall', 'Victory', 'BellySlide', 'LedgeHang'];

export class Play {
  constructor(stage, maps, stats, hooks) {
    Object.assign(this, { stage, hooks, group: new THREE.Group(), keys: new Set(), stick: { x: 0, y: 0 }, pressed: {}, time: 0, clock: 0, left: 0 });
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
    this.arrows = [];
    this.ammo = this.reload = 0;
    this.setUpBow(gltf.animations);
    this.dummies = this.platforms.filter(p => p.checkpoint && p !== this.platforms[0]).map(p => new Dummy(p, this.group));
    this.respawn(this.platforms[0]);
    this.animate('Idle');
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

  setUpBow(clips) {
    // Only the upper body shoots, so the legs keep running.
    const clip = clips.find(c => c.name === 'BowShoot').clone();
    clip.tracks = clip.tracks.filter(t => /^(Spine|Chest|Head|UpperArm|LowerArm|Hand)/.test(t.name));
    this.shootClip = this.mixer.clipAction(clip).setLoop(THREE.LoopOnce).setEffectiveWeight(1000);
    // Pose the aim, then hang the bow on the left hand so it's upright and points forwards in that pose.
    this.shootClip.play();
    this.mixer.setTime(clip.duration * 0.4);
    this.runner.updateMatrixWorld(true);
    let hand;
    this.runner.traverse(o => { if (o.isBone && /^HandL$|^Hand\.L$|^Hand_L$/.test(o.name)) hand = o; });
    this.bow = model('bow');
    const grip = new THREE.Vector3(0, 0.09, 0).applyMatrix4(hand.matrixWorld);
    this.bow.position.copy(grip);
    this.group.add(this.bow);
    this.bow.updateMatrixWorld(true);
    hand.attach(this.bow);
    this.bow.visible = false;
    this.mixer.stopAllAction();
  }

  shoot() {
    const { pos, look, motor } = this;
    if (!this.ammo || this.reload > 0 || this.done || this.falling || !['Normal', 'WallRunning'].includes(motor.state) || motor.stun > 0) return;
    this.ammo--;
    this.reload = BOW.cooldown;
    const up = 0.3 - look.pitch + 0.05; // the usual camera angle shoots level
    const from = { x: pos.x, y: pos.y + BOW.shootHeight, z: pos.z };
    const v = aimBow(from, { x: Math.sin(look.yaw) * Math.cos(up), y: Math.sin(up), z: Math.cos(look.yaw) * Math.cos(up) }, this.dummies.filter(d => !d.time));
    const mesh = model('arrow');
    this.group.add(mesh);
    this.arrows.push({ from, v, t: 0, at: from, mesh });
    motor.facing = { x: Math.sin(look.yaw), z: Math.cos(look.yaw) };
    this.shootClip.reset().play().time = this.shootClip.getClip().duration * 0.35;
    this.hooks.sound('bow_shoot');
    this.hooks.ammo(this.ammo);
  }

  moveArrows() {
    this.reload = Math.max(0, this.reload - TICK);
    for (const a of this.arrows) {
      a.t += TICK;
      if (a.stuck) { if (a.stuck.gone || a.t > 6) a.over = true; else a.mesh.position.x = a.stickX - (a.stuck.x - a.stuck.homeX); continue; }
      const { from, v, t } = a, next = { x: from.x + v.x * t, y: from.y + v.y * t - BOW.gravity * t * t / 2, z: from.z + v.z * t };
      a.mesh.position.copy(at(next));
      a.mesh.lookAt(at({ x: next.x + v.x, y: next.y + v.y - BOW.gravity * t, z: next.z + v.z }).applyMatrix4(this.group.matrixWorld));
      const dummy = this.dummies.find(d => !d.time && arrowHits(a.at, next, d));
      a.at = next;
      if (dummy) { dummy.hit(v); a.over = true; this.hooks.sound('arrow_hit'); continue; }
      const p = this.platforms.find(p => !p.gone && next.y < p.y && next.y > bottomOf(p) && Math.abs(next.x - p.x) < p.w / 2 && Math.abs(next.z - p.z) < p.l / 2);
      if (p) { a.stuck = p; a.stickX = a.mesh.position.x + (p.x - p.homeX); a.t = 0; this.hooks.sound('arrow_hit'); }
      else if (t > BOW.flightTime) a.over = true;
    }
    this.arrows = this.arrows.filter(a => { if (a.over) a.mesh.removeFromParent(); return !a.over; });
  }

  dispose() {
    this.dummies.forEach(d => d.mixer.stopAllAction());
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
    this.moveArrows();
    this.dummies.forEach(d => d.tick());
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
    const d = motor.step({ mx, mz, jump: !!this.pressed.jump && !this.done, dive: !!this.pressed.dive && !this.done, held: k.has('jump'), grounded, ledge, wall: grounded ? null : this.findWall() }, TICK);
    this.pressed = {};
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
      if (p.kind === 'fan' && this.over(p) && pos.y >= p.y - 0.1 && pos.y < p.y + HAZARD.fanHeight * fanScale(p.l) && motor.state !== 'Hanging') pos.x += HAZARD.fanSpeed * TICK;
      if (p.kind === 'hammer' && !this.safe) {
        const a = hammerSwing(this.time, p.phase, p.w), size = hammerScale(p.w), length = HAZARD.hammerLength * size, force = 10 * Math.sqrt(size);
        const x = p.x + Math.sin(a) * length, y = p.y + HAZARD.hammerPivot * size - Math.cos(a) * length;
        if (Math.hypot(pos.x - x, pos.y + HEIGHT / 2 - y, pos.z - p.z) < HAZARD.hammerRadius * size + RADIUS) {
          const way = hammerSwing(this.time + 0.01, p.phase, p.w) >= a ? 1 : -1;
          motor.knockback({ x: way * force, y: force / 2, z: 0 });
          this.standing = this.held = null;
          this.safe = 1;
          this.hooks.sound('shove_hit');
        }
      }
      if (p.item && !p.itemBack && Math.hypot(pos.x - p.x, pos.y - p.y, pos.z - p.z) < 1) {
        p.itemBack = 5;
        p.mesh.userData.item.visible = false;
        this.hooks.sound('pickup');
        this.ammo = BOW.arrows;
        this.hooks.ammo(this.ammo);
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
    if (!this.standing) return motor.v.y > 0 ? 'Jump' : 'Fall';
    return speed > 0.5 ? 'Run' : 'Idle';
  }

  draw(dt) {
    const { pos, motor, look, stage } = this;
    // Don't draw what the fog hides.
    for (const p of this.platforms) p.mesh.visible = Math.abs(p.z - pos.z) < 390 && p.gone < 1.2;
    for (const m of this.scenery) m.visible = Math.abs(m.position.z - pos.z) < 390;
    for (const p of this.platforms) animateHazard(p.mesh, p.kind === 'hammer' ? hammerSwing(this.time, p.phase, p.w) : 0, dt);
    this.runner.position.copy(at(pos));
    // Turn the short way round towards the way we're facing.
    const want = Math.atan2(-motor.facing.x, motor.facing.z), turn = want - this.runner.rotation.y;
    this.runner.rotation.y += Math.atan2(Math.sin(turn), Math.cos(turn)) * Math.min(1, dt * 16);
    this.animate(this.pickAnimation());
    this.clips.Run.timeScale = Math.max(0.5, Math.hypot(motor.v.x, motor.v.z) / 8);
    this.bow.visible = this.ammo > 0 || this.shootClip.isRunning();
    this.mixer.update(dt);
    for (const d of this.dummies) if (d.mesh.visible = Math.abs(d.z - pos.z) < 110) d.mixer.update(dt);
    const focus = at(pos, 1.2), away = 10, flat = Math.cos(look.pitch) * away;
    const eye = focus.clone().add(new THREE.Vector3(Math.sin(look.yaw) * flat, Math.sin(look.pitch) * away, -Math.cos(look.yaw) * flat));
    const ease = this.eased ? 1 - Math.exp(-dt * 12) : 1;
    this.eased = true;
    stage.camera.position.lerp(eye, ease);
    (this.focus ||= focus.clone()).lerp(focus, ease);
    stage.camera.lookAt(this.focus);
    this.arch.visible = Math.abs(stage.camera.position.z - this.arch.position.z) > 10; // don't block the view at the start
    stage.light(this.focus);
    this.hooks.clock(this.clock);
  }
}

/** Someone to shoot at: stands on an island, gets knocked away, then comes back. */
class Dummy {
  constructor(p, group) {
    const { scene, animations } = runnerModel();
    // In the clear middle of the island (hills are at the sides), facing the runner.
    this.home = { x: p.x - 3, y: p.y, z: p.z };
    Object.assign(this, { platform: p, mesh: scene, time: 0 }, this.home);
    scene.rotation.y = Math.PI;
    scene.traverse(o => { if (o.isMesh && o.material.name === 'Shirt') { o.material = o.material.clone(); o.material.color.set('#3fa7f5'); } });
    scene.position.copy(at(this));
    group.add(scene);
    this.mixer = new THREE.AnimationMixer(scene);
    this.clips = Object.fromEntries(['Idle', 'Stumble'].map(n => [n, this.mixer.clipAction(animations.find(c => c.name === n))]));
    this.clips.Idle.play();
  }

  hit(v) {
    const speed = Math.hypot(v.x, v.z) || 1;
    this.v = { x: v.x / speed * BOW.force, y: BOW.force * BOW.upward, z: v.z / speed * BOW.force };
    this.time = 3;
    this.clips.Idle.stop();
    this.clips.Stumble.reset().play();
  }

  tick() {
    if (!this.time) return;
    this.time = Math.max(0, this.time - TICK);
    if (!this.time) {
      Object.assign(this, this.home);
      this.clips.Stumble.stop();
      this.clips.Idle.play();
    } else {
      const { v, platform: p } = this, over = Math.abs(this.x - p.x) < p.w / 2 && Math.abs(this.z - p.z) < p.l / 2, was = this.y;
      for (const axis of ['x', 'y', 'z']) this[axis] += v[axis] * TICK;
      v.y -= GRAVITY * TICK;
      if (over && was >= p.y && this.y <= p.y) { this.y = p.y; v.y = 0; v.x *= 0.88; v.z *= 0.88; }
    }
    this.mesh.position.copy(at(this));
  }
}
