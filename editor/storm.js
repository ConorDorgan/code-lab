// The storm that chases the runners, and the random events: applies rules-storm.js to the playtest and draws it.
// Scripts can set anything off with editor.play.weather.trigger('Lightning'), or any other name in EVENT_KINDS.
import { EVENTS, RaceEvents, Storm, STORM } from './rules-storm.js';
import { at, hasModel, model, THREE } from './view.js';

const TICK = 1 / 60, CLOUDS = 46, STREAKS = 110;
const HOLDING = ['WallRunning', 'Hanging', 'Climbing'];
// What the sky fades to. The storm itself is darker still.
const SKY = { Lightning: '#64708f', Meteors: '#e79a74', Gust: '#a9c6cf', MoonGravity: '#6f6cc4', ButterRain: '#f3d873' };
const DARK = new THREE.Color('#3b4058'), calm = matchMedia('(prefers-reduced-motion: reduce)');
const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));

const glow = (color, opacity) => new THREE.MeshBasicMaterial({ color, transparent: true, opacity, depthWrite: false, side: THREE.DoubleSide, fog: false });
const LOOKS = Object.fromEntries([['Lightning', '#6a1bff', '#ffffff'], ['Meteors', '#ff3d14', '#ffd23c']].map(([kind, main, edge]) => [kind,
  { floor: glow(main, 0.35), fill: glow(main, 0.55), edge: glow(edge, 1), wall: glow(main, 0.3), beam: glow(edge, 0.55) }]));
const FLAT = new THREE.CircleGeometry(1, 40).rotateX(-Math.PI / 2), EDGE = new THREE.RingGeometry(0.9, 1, 48).rotateX(-Math.PI / 2);
const WALL = new THREE.CylinderGeometry(1, 1, 1, 40, 1, true).translate(0, 0.5, 0);

/** A circle on the ground that fills up, with a low wall and a thin beam so it shows from far off and over hills. */
function circle(m) {
  const group = new THREE.Group(), look = LOOKS[m.kind], r = m.radius;
  const put = (geo, material, y, h = 1) => { const p = new THREE.Mesh(geo, material); p.position.y = y; p.scale.set(r, h, r); group.add(p); return p; };
  put(FLAT, look.floor, 0.04);
  group.userData.fill = put(FLAT, look.fill, 0.06);
  put(EDGE, look.edge, 0.08);
  put(WALL, look.wall, 0, 0.9);
  // Thin, so it doesn't colour everything for someone standing in it.
  if (m.kind === 'Lightning') put(WALL, look.beam, 0, 26).scale.set(0.09, 26, 0.09);
  group.position.copy(at(m));
  return group;
}

const solid = (geo, color, extra) => new THREE.Mesh(geo, new THREE.MeshStandardMaterial({ color, roughness: 0.9, ...extra }));

function boltModel() {
  if (hasModel('lightning_bolt')) return model('lightning_bolt');
  const g = new THREE.Group(), points = [[0, 0], [0.7, 3], [-0.5, 5], [0.8, 8.5], [0, 12]];
  for (let i = 0; i + 1 < points.length; i++) {
    const [ax, ay] = points[i], [bx, by] = points[i + 1], m = new THREE.Mesh(new THREE.BoxGeometry(0.4, Math.hypot(bx - ax, by - ay) + 0.3, 0.4), new THREE.MeshBasicMaterial({ color: '#fff6b0' }));
    m.position.set((ax + bx) / 2, (ay + by) / 2, 0);
    m.rotation.z = Math.atan2(ax - bx, by - ay);
    g.add(m);
  }
  return g;
}

function meteorModel() {
  if (hasModel('meteor')) return model('meteor');
  const flame = new THREE.Mesh(new THREE.ConeGeometry(0.7, 3, 10).translate(0, 1.6, 0), new THREE.MeshBasicMaterial({ color: '#ff9a2f' })), g = new THREE.Group();
  g.add(solid(new THREE.IcosahedronGeometry(0.8, 0), '#5a4038'), flame);
  return g;
}

/** Many copies of the storm cloud, drawn cheaply. */
function cloudBank() {
  const source = hasModel('storm_cloud') ? model('storm_cloud') : new THREE.Group(), group = new THREE.Group();
  if (!source.children.length) for (const [x, y, s, color] of [[0, 0, 3, '#4b5170'], [3.4, -0.6, 2.2, '#3f4562'], [-3.4, -0.5, 2.3, '#3f4562'], [1.4, 1.6, 2.2, '#5a6080']]) {
    const m = solid(new THREE.IcosahedronGeometry(s, 2), color);
    m.position.set(x, y, 0);
    source.add(m);
  }
  source.updateMatrixWorld(true);
  source.traverse(o => {
    if (!o.isMesh) return;
    const m = new THREE.InstancedMesh(o.geometry.clone().applyMatrix4(o.matrixWorld), o.material, CLOUDS);
    m.frustumCulled = false;
    group.add(m);
  });
  return group;
}

export class Weather {
  /** play.options: { storm } turns it all on, { seed, race } pick the events. */
  constructor(play) {
    const { storm = false, seed = Math.floor(Math.random() * 2 ** 32), race = 1 } = play.options;
    Object.assign(this, { play, on: storm, seed, race, falling: [], shake: 0, dim: 0, thunder: 6, passed: 0, gust: 0 });
    this.storm = storm ? new Storm(play.platforms.filter(p => p.checkpoint).map(p => p.z), race) : null;
    this.events = new RaceEvents(seed, race, storm);
    play.weather = this;
    this.clouds = cloudBank();
    this.clouds.visible = false;
    const lines = new THREE.BufferGeometry();
    lines.setAttribute('position', new THREE.BufferAttribute(new Float32Array(STREAKS * 6), 3));
    this.streaks = new THREE.LineSegments(lines, new THREE.LineBasicMaterial({ transparent: true, fog: false, depthWrite: false }));
    this.streaks.frustumCulled = false;
    this.spots = Array.from({ length: STREAKS }, () => [Math.random(), Math.random(), Math.random(), 0.6 + Math.random() * 0.8]);
    this.butter = new THREE.InstancedMesh(new THREE.BoxGeometry(0.5, 0.22, 0.32), new THREE.MeshStandardMaterial({ color: '#ffd84a', roughness: 0.4 }), STREAKS);
    this.butter.frustumCulled = false;
    this.butter.visible = false;
    play.group.add(this.clouds, this.streaks, this.butter);
  }

  /** Seconds added to someone's finish time each time the storm moves them on. */
  get penalty() { return STORM.carryPenalty; }

  get front() { return this.storm ? this.storm.front(this.play.clock) : -Infinity; }
  /** How fast the wind moves a runner. */
  push(r) { return this.events.windPush(!!r.standing, HOLDING.includes(r.motor.state)); }
  trigger(kind) { this.events.trigger(kind); }

  /** The checkpoint to use instead, if the storm has passed this one. Works for anyone on the course. */
  respawnAt(checkpoint) {
    if (!this.storm) return checkpoint;
    const z = this.storm.respawnAt(checkpoint.z, this.play.clock);
    return z === checkpoint.z ? checkpoint : this.play.platforms.find(p => p.checkpoint && p.z === z);
  }

  tick() {
    const { play, events, storm } = this, racing = play.racers.filter(r => r.motor && !r.falling && !r.done && !r.remote); // not dummies, or friends' runners
    if (play.started || events.current || events.marks.length) {
      const others = play.opponents.filter(o => !o.remote && (o.open !== false || o.effects?.immune));
      const runners = others.map(o => ({ id: o, x: o.x, y: o.y, z: o.z, bystander: o.bystander }));
      if (racing.includes(play)) runners.unshift({ id: play, ...play.pos });
      const { marked, landed, hits } = events.tick(TICK, runners, play.platforms.filter(p => !p.gone));
      if (events.current === 'Lightning' && this.last !== 'Lightning') play.hooks.sound('thunder');
      this.last = events.current;
      marked.forEach(m => this.mark(m));
      landed.forEach(m => this.land(m));
      // A shield bubble stops these inside hurt() and hit().
      for (const h of hits) if (h.id.hurt) h.id.hurt(h.damage, h.knockback); else h.id.hit(h.knockback, h.damage);
    }
    for (const { motor } of racing) { motor.gravityFactor = events.gravityFactor; motor.traction = events.traction; }
    for (const r of racing) if (!r.effects.frozen) r.pos.x += this.push(r) * TICK;
    if (!storm || !play.started) return;
    for (const o of play.racers) o.drain?.(storm.damageRate(o.z, play.clock) * TICK);
  }

  near(p) { return Math.hypot(p.x - this.play.pos.x, p.z - this.play.pos.z); }

  mark(m) {
    const mesh = circle(m);
    this.play.group.add(mesh);
    const rock = m.kind === 'Meteors' ? meteorModel() : null;
    if (rock) { this.play.group.add(rock); rock.rotation.z = -0.35; if (this.near(m) < 45) this.play.hooks.sound('meteor_fall'); }
    this.falling.push({ m, mesh, rock });
  }

  land(m) {
    const { play } = this, away = this.near(m), lightning = m.kind === 'Lightning', shown = this.falling.find(f => f.m === m);
    this.falling = this.falling.filter(f => f !== shown);
    shown?.mesh.removeFromParent();
    if (away < 80) play.hooks.sound(lightning ? 'lightning_strike' : 'meteor_hit');
    this.shake = Math.max(this.shake, clamp(1 - away / 50, 0, 1) * (lightning ? 1 : 0.6));
    for (const s of play.systems) s.packs?.forEach(({ pack }) => pack.scareNear(m, lightning ? 14 : 8));
    const ring = new THREE.Mesh(EDGE, glow(lightning ? '#ffffff' : '#ffb04a', 1));
    ring.position.copy(at(m, 0.15));
    play.pickups.show(ring, 0.5, (r, t) => { r.scale.setScalar(m.radius * (1 + t * 1.6)); r.material.opacity = 1 - t; });
    play.pickups.puff(m, lightning ? '#fff3a8' : '#8a5a3c', lightning ? 1.6 : 1.3);
    if (lightning) {
      if (away < 60) play.hooks.flash();
      const bolt = boltModel();
      bolt.position.copy(at(m));
      bolt.scale.set(1.7, 3, 1.7);
      // Turned to face the camera, since it's nearly flat.
      bolt.rotation.y = Math.atan2(play.stage.camera.position.x - bolt.position.x, play.stage.camera.position.z - bolt.position.z);
      play.pickups.show(bolt, 0.4, (b, t) => b.scale.set(1.7 * (1 - t * t), 3, 1.7 * (1 - t * t)));
    } else if (shown?.rock) {
      const { rock } = shown;
      rock.traverse(o => { if (o.isMesh && /^Flame/.test(o.material.name)) o.visible = false; });
      rock.position.copy(at(m));
      play.pickups.show(rock, 1.4, (r, t) => { r.position.y = m.y + 0.1 - Math.max(0, t - 0.6) * 3; });
    }
  }

  draw(dt) {
    const { play, events } = this, behind = play.pos.z - this.front;
    this.time = (this.time || 0) + dt;
    for (const { m, mesh, rock } of this.falling) {
      const done = clamp(1 - m.timeLeft / (m.kind === 'Lightning' ? EVENTS.lightningWarning : EVENTS.meteorWarning), 0, 1);
      mesh.userData.fill.scale.set(m.radius * done, 1, m.radius * done);
      // Falls in along the way its flames point.
      if (rock) { const left = Math.max(0, m.timeLeft) * 32; rock.position.copy(at(m, 0.5)); rock.position.x += left * 0.34; rock.position.y += left * 0.94; }
    }
    this.drawSky(dt, behind);
    this.drawClouds(behind);
    this.drawStreaks(dt, behind);
    this.drawText(behind);
    const loud = Math.max(clamp(1 - behind / 70, 0, 1), events.current === 'Gust' ? 0.9 : 0);
    this.gust += (loud - this.gust) * Math.min(1, dt * 3);
    play.hooks.loop('wind', play.done ? 0 : this.gust * 0.6);
    if (behind < 90 && !play.done && (this.thunder -= dt) < 0) { play.hooks.sound('thunder'); this.thunder = 9 + Math.random() * 8; }
  }

  drawSky(dt, behind) {
    const { scene } = this.play.stage;
    // Kept from the first frame, because the stage is set up just after the play is.
    const usual = this.usual ||= { sky: scene.background.clone(), fog: scene.fog.color.clone(), near: scene.fog.near, far: scene.fog.far, lights: scene.children.filter(o => o.isLight).map(l => [l, l.intensity]) };
    const kind = this.play.done ? null : this.events.current, dark = this.play.done ? 0 : clamp(1 - (behind + 5) / 95, 0, 1), inside = clamp(-behind / 12, 0, 1);
    this.tint ||= usual.sky.clone();
    this.tint.lerp(kind ? new THREE.Color(SKY[kind]) : usual.sky, Math.min(1, dt * 2.5));
    this.dim += (dark - this.dim) * Math.min(1, dt * 2.5);
    this.deep = (this.deep || 0) + (inside - (this.deep || 0)) * Math.min(1, dt * 3);
    const sky = this.tint.clone().lerp(DARK, this.dim * 0.85), light = 1 - 0.45 * this.dim - (kind === 'Lightning' ? 0.15 : 0);
    scene.background.copy(sky);
    scene.fog.color.copy(sky);
    scene.fog.near = usual.near + (12 - usual.near) * this.deep;
    scene.fog.far = usual.far + (75 - usual.far) * this.deep;
    for (const [l, was] of usual.lights) l.intensity += (was * light - l.intensity) * Math.min(1, dt * 3);
  }

  drawClouds(behind) {
    const { play, clouds, time } = this;
    clouds.visible = behind < 320;
    if (!clouds.visible) return;
    const { camera } = play.stage, matrix = new THREE.Matrix4(), turn = new THREE.Quaternion(), hidden = new THREE.Matrix4().makeScale(0, 0, 0);
    // Never between the camera and the runner, or right in front of a camera that's inside it.
    const wall = Math.min(this.front, play.pos.z - 4, camera.position.z < play.pos.z ? camera.position.z - 2 : Infinity);
    // Usually it's all behind the camera, and then there's nothing to draw.
    const way = camera.getWorldDirection(new THREE.Vector3()), reach = (a, lo, hi) => Math.max(way[a] * (lo - camera.position[a]), way[a] * (hi - camera.position[a]));
    clouds.visible = reach('x', -play.pos.x - 145, -play.pos.x + 145) + reach('y', play.pos.y - 45, play.pos.y + 75) + reach('z', wall - 60, wall + 15) > 0;
    if (!clouds.visible) return;
    for (let i = 0; i < CLOUDS; i++) {
      const row = i % 5, size = 2.6 + (i * 0.618 % 1) * 2.4, deep = 4 + size * 2 + (i * 0.37 % 1) * 22, lane = (Math.floor(i / 5) - 4.5) * 24 + (row % 2) * 12;
      const place = new THREE.Vector3(-play.pos.x + lane + Math.sin(time * 0.5 + i) * 3, play.pos.y - 24 + row * 19 + Math.sin(time * 0.9 + i * 2) * 2, wall - deep);
      turn.setFromEuler(new THREE.Euler(0.12, Math.sin(time * 0.4 + i) * 0.2, Math.sin(time * 0.7 + i) * 0.08));
      matrix.compose(place, turn, new THREE.Vector3(size, size, size));
      for (const m of clouds.children) m.setMatrixAt(i, place.distanceTo(camera.position) < size * 5 ? hidden : matrix);
    }
    for (const m of clouds.children) m.instanceMatrix.needsUpdate = true;
  }

  /** Lines rushing past for the storm's wind and gusts, and pats of butter. */
  drawStreaks(dt, behind) {
    const { play, streaks, events } = this, kind = events.current, { material, geometry } = streaks;
    const way = kind === 'Gust' ? [-events.wind * 30, -1, 0] : kind === 'ButterRain' ? [0, -11, 0] : [2, -1, 26];
    const thick = play.done ? 0 : kind === 'Gust' ? (events.time < events.warning ? 0.45 : 0.9) : kind === 'ButterRain' ? 1 : clamp(1 - behind / 45, 0, 1) * 0.6;
    material.opacity += (thick - material.opacity) * Math.min(1, dt * 4);
    const butter = this.butter.visible = kind === 'ButterRain' && !play.done, tumble = new THREE.Object3D();
    streaks.visible = !butter && material.opacity > 0.02;
    if (!streaks.visible && !butter) return;
    const p = geometry.attributes.position, size = [44, 18, 44], middle = [-play.pos.x, play.pos.y + 6, play.pos.z + 8];
    this.spots.forEach((s, i) => {
      for (let a = 0; a < 3; a++) {
        s[a] = (s[a] + way[a] * s[3] * dt / size[a] + 1) % 1;
        const from = middle[a] + (s[a] - 0.5) * size[a];
        p.array[i * 6 + a] = from;
        p.array[i * 6 + 3 + a] = from - way[a] * s[3] * 0.07;
        tumble.position.setComponent(a, from);
      }
      if (!butter) return;
      tumble.rotation.set(this.time * 3 * s[3] + i, i, this.time * 2);
      tumble.updateMatrix();
      this.butter.setMatrixAt(i, tumble.matrix);
    });
    p.needsUpdate = this.butter.instanceMatrix.needsUpdate = true;
  }

  drawText(behind) {
    const { play, events } = this, kind = play.done ? null : events.current, left = Math.max(1, Math.ceil(events.duration - events.time)), soon = events.time < events.warning;
    // Right on screen, whichever way the camera points.
    const right = events.wind * Math.cos(play.look.yaw) > 0;
    play.hooks.event(!kind ? null : {
      Lightning: ['Lightning!', 'Get out of the circle.'],
      Meteors: ['Meteors!', 'Dodge the circles.'],
      Gust: [right ? 'Wind blowing right \u2192' : '\u2190 Wind blowing left', soon ? 'Hold on.' : 'It’s strongest in the air.'],
      MoonGravity: ['Moon gravity!', soon ? 'Get ready to float.' : `You jump much further. ${left}`],
      ButterRain: ['Butter rain!', soon ? 'It’s about to get slippery.' : `The ground is slippery. ${left}`],
    }[kind]);
    if (!this.storm || !play.started || play.done) return play.hooks.storm(null);
    const wait = STORM.startDelay - play.clock;
    play.hooks.storm(wait > 0 ? `Storm in ${Math.ceil(wait)} s` : behind < 0 ? 'In the storm! Run!' : `Storm ${Math.round(behind)} m behind`, wait <= 0 && behind < 25);
  }

  /** After the camera has been placed. Only tilts it, so aiming and following aren't thrown off. */
  camera(dt, camera) {
    this.shake = Math.max(0, this.shake - dt * 2.2);
    const amount = calm.matches ? 0 : (this.shake ** 2 * 0.03 + this.deep * 0.003) / this.play.aim.zoom; // no wilder through a scope
    camera.rotateZ(Math.sin(this.time * 47) * amount);
    camera.rotateX(Math.sin(this.time * 39 + 1) * amount * 0.6);
  }

  dispose() {
    const { scene } = this.play.stage, { usual } = this;
    this.play.hooks.loop('wind', 0);
    this.play.hooks.storm(null);
    this.play.hooks.event(null);
    if (!usual) return;
    scene.background.copy(usual.sky);
    scene.fog.color.copy(usual.fog);
    scene.fog.near = usual.near;
    scene.fog.far = usual.far;
    for (const [l, was] of usual.lights) l.intensity = was;
  }
}
