// Every pick-up except weapons: what's in the runner's hand, what it does to anyone on the course, and how that looks.
// PickupEffects.use(id, user, direction) works for any runner, so opponents can use them too (see opponents.js).
import { bottomOf } from './rules.js';
import { freezeTarget, IMMUNE, inEarshot, PICKUP, punch, slip, smokeHides, swapTarget, trips } from './rules-pickups.js';
import { muzzle, sub, unit, WEAPONS } from './rules-weapons.js';
import { at, free, hasModel, model, THREE } from './view.js';

const TICK = 1 / 60, STILL = { x: 0, y: 0, z: 0 }, FORWARD = { x: 0, z: 1 };

// ---------- Models, with simple shapes until the real files exist ----------

const material = (color, extra) => new THREE.MeshStandardMaterial({ color, roughness: 0.6, ...extra });
const ball = (r, color, x = 0, y = 0, z = 0) => part(new THREE.SphereGeometry(r, 16, 12), color, x, y, z);
const box = (w, h, l, color, x = 0, y = 0, z = 0) => part(new THREE.BoxGeometry(w, h, l), color, x, y, z);
const tube = (top, bottom, h, color, x = 0, y = 0, z = 0) => part(new THREE.CylinderGeometry(top, bottom, h, 16), color, x, y, z);
const part = (geo, color, x, y, z) => {
  const m = new THREE.Mesh(geo, material(color));
  m.position.set(x, y, z);
  m.castShadow = true;
  return m;
};
const lying = m => { m.rotation.x = Math.PI / 2; return m; }; // along z, pointing forwards
const FILES = { swap: 'swapper' };
const HELD_SIZE = { air_horn: 1, freeze_ray: 0.75, giant_fist: 0.8, balloons: 0.8 }; // the rest are 0.6, as the models are made big
const STAND_INS = {
  banana: () => [0, 1, 2].map(i => { const m = ball(0.1, '#ffd23c', Math.sin(i * 2.1) * 0.13, 0.05, Math.cos(i * 2.1) * 0.13); m.scale.set(1.5, 0.5, 1.5); return m; }),
  freeze_ray: () => [box(0.08, 0.2, 0.1, '#35506b', 0, -0.08, -0.05), lying(tube(0.07, 0.1, 0.4, '#8fe3ff', 0, 0.06, 0.1)), ball(0.1, '#ffffff', 0, 0.06, 0.32)],
  swap: () => [tube(0.16, 0.16, 0.06, '#8a5cf0', 0, 0.1), box(0.2, 0.06, 0.06, '#ffd23c', 0, 0.15)],
  energy_drink: () => [tube(0.09, 0.09, 0.28, '#ff7a2f', 0, 0.1), tube(0.08, 0.09, 0.03, '#dfe6ee', 0, 0.26)],
  giant_fist: () => [ball(0.26, '#ff4d4d', 0, 0.1, 0.2), box(0.4, 0.12, 0.2, '#ff4d4d', 0, 0.12, 0.42), lying(tube(0.13, 0.13, 0.16, '#fff4e0', 0, 0.1, -0.05))],
  first_aid_kit: () => [box(0.42, 0.3, 0.18, '#ffffff', 0, 0.05), box(0.2, 0.06, 0.2, '#e23b3b', 0, 0.05), box(0.06, 0.2, 0.2, '#e23b3b', 0, 0.05)],
  shield_bubble: () => [ball(0.2, '#6fd4ff', 0, 0.12)],
  smoke_bomb: () => [ball(0.17, '#3a4654', 0, 0.1), tube(0.03, 0.03, 0.12, '#ffd23c', 0, 0.3)],
  balloons: () => [['#f2483f', -0.2, 0], ['#ffc93c', 0.2, 0.05], ['#3fa7f5', 0, 0.28]].flatMap(([c, x, up]) => [ball(0.2, c, x, 0.65 + up), tube(0.008, 0.008, 0.5 + up, '#ffffff', x / 2, (0.5 + up) / 2)]),
  air_horn: () => [tube(0.08, 0.08, 0.22, '#e23b3b'), lying(tube(0.14, 0.04, 0.26, '#ffc93c', 0, 0.15, 0.1))],
};
function look(id) {
  const file = FILES[id] || id;
  if (hasModel(file)) return model(file);
  const g = new THREE.Group();
  g.add(...STAND_INS[id]());
  return g;
}

// ---------- In the hand ----------

export class Pickup {
  constructor(play, id) {
    Object.assign(this, { play, id, mesh: look(id) });
    this.mesh.scale.setScalar(HELD_SIZE[id] || 0.6);
    play.runner.traverse(o => { if (o.isBone && /^HandR$|^Hand[._]R$/.test(o.name)) this.hand = o; });
    this.mesh.visible = false;
    play.group.add(this.mesh);
  }

  /** Towards whatever is under the crosshair. */
  use() {
    const { play } = this, { me } = play;
    return play.pickups.use(this.id, me, unit(sub(play.aim.point(), muzzle(WEAPONS.bow, me))));
  }

  draw(dt, holding) {
    this.mesh.visible = holding;
    if (!holding) return;
    this.play.group.worldToLocal(this.hand.getWorldPosition(this.mesh.position));
    this.mesh.rotation.y = this.play.runner.rotation.y;
  }
}

// ---------- What they do ----------

export class PickupEffects {
  constructor(play) {
    Object.assign(this, { play, bananas: [], clouds: [], passing: [], worn: new Map(), bananaCount: 0, aimed: null });
    play.pickups = this;
  }

  everyone() { return this.play.racers; }
  isMe(runner) { return runner === this.play.me; }
  /** Things far away from the player are silent. */
  sound(name, where, range = 50) { if (Math.hypot(where.x - this.play.pos.x, where.z - this.play.pos.z) < range) this.play.hooks.sound(name); }
  tell(runner, title, text) { if (this.isMe(runner)) this.play.hooks.note(title, text); return false; }

  /** For the rivals to step round. */
  get dangers() { return this.bananas; }

  /** Smoke in the way? */
  sees(a, b) {
    const eye = p => ({ x: p.x, y: p.y + 0.75, z: p.z });
    return !this.clouds.some(c => smokeHides(c, eye(a), eye(b)));
  }

  /** Neither smoke nor a platform between two points. */
  clear(a, b) { return !this.clouds.some(c => smokeHides(c, a, b)) && !this.play.platforms.some(p => !p.gone && crosses(p, a, b)); }

  /** Returns true if it was used up. direction is where the user is looking, if they aren't just facing that way. */
  use(id, user, direction = { y: 0, ...(user.facing || FORWARD) }) {
    this.aimed = null;
    const used = this[id](user, this.everyone().filter(r => r !== user), direction) !== false;
    // Friends see it: the same pick-up, from our side. Bananas send their own message.
    if (used && id !== 'banana' && this.isMe(user) && this.play.net) this.play.net.show('use', { item: id, p: [user.x, user.y, user.z], d: [direction.x || 0, direction.y || 0, direction.z || 0], to: this.aimed?.remote ? this.aimed.id : undefined });
    return used;
  }

  /** Something unpleasant that doesn't knock them about. False if their shield took it. */
  touch(target, immune = IMMUNE.hit) {
    const { effects } = target;
    if (!effects.takeHit()) return false;
    effects.immune = immune;
    return true;
  }

  banana(user) {
    const f = user.facing || FORWARD, { behind } = PICKUP.banana, spot = { x: user.x - f.x * behind, y: user.y + 0.3, z: user.z - f.z * behind };
    const n = ++this.bananaCount, by = this.isMe(user) && this.play.net ? this.play.net.room.me : user.id;
    this.dropBanana(spot, user, by, n);
    if (this.isMe(user) && this.play.net) this.play.net.show('banana', { n, p: [spot.x, spot.y, spot.z] });
    this.sound('shove_whoosh', user);
  }

  /** A banana on the course. `by` and `n` name it on every computer. */
  dropBanana(spot, owner, by, n) {
    const mesh = look('banana');
    this.play.group.add(mesh);
    this.bananas.push({ x: spot.x, y: spot.y, z: spot.z, fall: 0, on: null, owner, by, n, time: this.play.time, mesh });
  }

  freeze_ray(user, others, direction) {
    const target = freezeTarget(user, direction, others, (a, b) => this.clear(a, b)), from = at(user, 0.95);
    const end = target ? at(target, 0.75) : from.clone().add(at(direction).multiplyScalar(PICKUP.freeze.range));
    this.beam(from, end);
    this.sound('freeze', user);
    this.aimed = target;
    if (!target) return;
    if (target.remote) { // their computer applies the freeze, their shield and their immunity
      target.freeze(PICKUP.freeze.time);
      if (!target.effects.shielded) this.tell(user, 'Frozen!', 'Your ray got them.');
      return;
    }
    if (!this.touch(target, PICKUP.freeze.time + IMMUNE.hit)) return;
    target.effects.frozen = PICKUP.freeze.time;
    this.tell(target, 'Frozen!');
  }

  /** The freeze ray's beam, which fades. */
  beam(from, end) {
    const beam = new THREE.Mesh(new THREE.CylinderGeometry(0.07, 0.07, from.distanceTo(end), 8), new THREE.MeshBasicMaterial({ color: '#a8f0ff', transparent: true }));
    beam.position.copy(from).lerp(end, 0.5);
    beam.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), end.sub(from).normalize());
    this.show(beam, 0.3, (m, t) => { m.material.opacity = 1 - t; });
  }

  swap(user, others) {
    const target = swapTarget(user, others);
    if (!target) return this.tell(user, user.grounded === false ? 'Land first' : 'Nobody to swap with', user.grounded === false ? 'You can’t swap in mid-air.' : 'The next runner ahead has to be within 150 metres.');
    this.aimed = target;
    this.sound('swap', user);
    if (!this.touch(target)) return this.tell(user, 'Their shield blocked it') || true;
    const spot = r => ({ x: r.x, y: r.y, z: r.z, v: { ...(r.v || STILL) } }), a = spot(user), b = spot(target);
    for (const s of [a, b]) this.puff(s, '#b48cff');
    for (const [r, s] of [[user, b], [target, a]]) r.place ? r.place(s) : Object.assign(r, { x: s.x, y: s.y, z: s.z });
    user.effects.immune = Math.max(user.effects.immune, IMMUNE.hit);
    this.tell(target, 'Swapped!', 'Someone behind you took your place.');
  }

  energy_drink(user) {
    user.effects.boosted = PICKUP.boost.time;
    this.sound('drink', user);
  }

  giant_fist(user, others, direction) {
    // Turn to where you're looking first.
    const l = Math.hypot(direction.x, direction.z) || 1, facing = { x: direction.x / l, z: direction.z / l };
    if (user.motor) user.motor.facing = facing;
    const hits = punch(user, facing, [...others, ...this.play.systems.flatMap(s => s.targets || [])]);
    if (!hits.length) return this.tell(user, 'Nobody in reach', 'Get within 4.5 metres.');
    this.fistLook(user, facing);
    this.sound('shove_whoosh', user);
    this.sound('shove_hit', user);
    for (const { target, knockback } of hits) target.hit(knockback, PICKUP.fist.damage, PICKUP.fist.stun);
  }

  first_aid_kit(user) {
    const { health } = user;
    if (!health || health.gone || health.current >= health.max) return this.tell(user, 'You’re not hurt', 'Keep the kit until you are.');
    health.heal(PICKUP.heal);
    this.puff(user, '#6be27a');
    this.sound('heal', user);
  }

  shield_bubble(user) {
    user.effects.shielded = PICKUP.shield.time;
    this.sound('shield_up', user);
  }

  smoke_bomb(user) {
    this.cloud(user, this.isMe(user));
    this.sound('smoke', user);
  }

  /** A smoke cloud. Nobody can aim through it, wherever it was made. */
  cloud(where, mine) {
    const group = new THREE.Group(), smoke = material('#e9edf2', { transparent: true });
    for (let i = 0; i < 26; i++) {
      // Spread evenly over a dome.
      const up = i / 25, turn = i * 2.4, out = Math.sqrt(1 - up * up) * 3.4;
      const m = new THREE.Mesh(new THREE.SphereGeometry(1.5 + (i % 3) * 0.35, 10, 8), smoke);
      m.position.set(Math.cos(turn) * out, 0.8 + up * 3, Math.sin(turn) * out);
      group.add(m);
    }
    group.position.copy(at(where));
    this.play.group.add(group);
    this.clouds.push({ x: where.x, y: where.y, z: where.z, time: this.play.time, mesh: group, smoke, mine });
  }

  balloons(user) {
    user.effects.floating = PICKUP.float.time;
    this.sound('balloon_up', user);
  }

  air_horn(user, others) {
    const heard = inEarshot(user, others);
    if (!heard.length) return this.tell(user, 'Nobody can hear you', 'Get within 12 metres.');
    this.sound('air_horn', user);
    this.horn(user);
    for (const o of heard) {
      const shielded = o.effects.shielded || o.effects.covered;
      if (o.grounded === false) this.touch(o); else o.hit({ x: 0, y: PICKUP.horn.lift, z: 0 }, 0, PICKUP.horn.stun);
      if (!shielded) { o.drop?.(); this.tell(o, 'Honk!', 'You dropped what you were holding.'); }
    }
  }

  /** The giant fist swinging out in front of someone. */
  fistLook(p, facing) {
    const fist = look('giant_fist'), from = at(p, 0.7), way = at({ ...facing, y: 0 });
    fist.rotation.y = Math.atan2(way.x, way.z);
    this.show(fist, 0.4, (m, t) => {
      const out = Math.sin(Math.min(1, t * 1.6) * Math.PI / 2);
      m.position.copy(from).addScaledVector(way, out * PICKUP.fist.range * 0.7);
      m.scale.setScalar(1 + out * 1.2);
    });
  }

  /** The ring an air horn sends out. */
  horn(p) {
    const ring = new THREE.Mesh(new THREE.TorusGeometry(1, 0.04, 8, 48), new THREE.MeshBasicMaterial({ color: '#ffc93c', transparent: true }));
    ring.rotation.x = Math.PI / 2;
    ring.position.copy(at(p, 0.8));
    this.show(ring, 0.5, (m, t) => { m.scale.set(1 + t * 11, 1 + t * 11, 1); m.material.opacity = 1 - t; });
  }

  // ---------- What friends show us: looks and sounds only, nobody is hit or changed ----------

  /** A friend used a pick-up. `to` is who it was used on, if anyone. */
  seenUse(g, item, p, d, to) {
    const aim = d && Math.abs(d.x) + Math.abs(d.z) > 1e-6 ? { x: d.x, y: 0, z: d.z } : null;
    switch (item) {
      case 'freeze_ray': {
        const from = at(p, 0.95), end = to ? at(to, 0.75) : from.clone().add(at(aim || { x: 0, y: 0, z: 1 }).multiplyScalar(PICKUP.freeze.range));
        this.beam(from, end);
        this.sound('freeze', g);
        break;
      }
      case 'swap': this.sound('swap', g); this.puff(p, '#b48cff'); if (to) this.puff(to, '#b48cff'); break;
      case 'giant_fist': this.sound('shove_whoosh', g); this.sound('shove_hit', g); this.fistLook(p, aim || { x: 0, z: 1 }); break;
      case 'air_horn': this.sound('air_horn', g); this.horn(p); break;
      case 'first_aid_kit': this.sound('heal', g); this.puff(p, '#6be27a'); break;
      case 'smoke_bomb': this.cloud(p, false); this.sound('smoke', g); break;
      case 'energy_drink': this.sound('drink', g); break;
      case 'shield_bubble': this.sound('shield_up', g); break;
      case 'balloons': this.sound('balloon_up', g); break;
    }
  }

  /** A friend dropped a banana. Each computer trips only its own runner on it. */
  seenBanana(by, n, p) {
    if (this.bananas.some(b => b.by === by && b.n === n)) return;
    this.dropBanana(p, this.play.net.who(by), by, n);
  }

  /** Someone tripped on a banana, so it's gone everywhere. */
  seenSlip(by, n) {
    const b = this.bananas.find(b => b.by === by && b.n === n);
    if (b) b.slipped = true;
  }

  // ---------- Every tick ----------

  tick() {
    const { play } = this;
    for (const r of this.everyone()) {
      const e = r.effects;
      e.tick(TICK);
      // Whatever else moves a dummy, being frozen wins. Runners see to it themselves.
      if (r.motor) continue;
      if (e.frozen) Object.assign(r, e.pin ||= { x: r.x, y: r.y, z: r.z }); else e.pin = null;
    }
    for (const b of this.bananas) {
      if (b.on) { b.x += b.on.dx; if (b.on.gone) b.on = null; }
      if (!b.on) {
        const was = b.y;
        b.fall += 25 * TICK;
        b.y -= b.fall * TICK;
        b.on = play.platforms.find(p => !p.gone && was >= p.y - 0.05 && b.y <= p.y && Math.abs(b.x - p.x) < p.w / 2 && Math.abs(b.z - p.z) < p.l / 2) || null;
        if (b.on) { b.y = b.on.y; b.fall = 0; }
      }
      // Online, each computer trips only its own runner, and says so when it does; then the banana goes everywhere.
      const victim = !b.slipped && (play.net ? [play.me] : this.everyone()).find(r => trips(b, r, play.time));
      if (victim) {
        this.sound('banana_slip', b);
        victim.hit(slip(victim.v || STILL), PICKUP.banana.damage, PICKUP.banana.stun);
        if (play.net) play.net.show('slip', { owner: b.by, n: b.n });
      }
      b.over = b.slipped || victim || b.fall > 25 || play.time > b.time + PICKUP.banana.time;
      if (b.over) this.remove(b.mesh); else b.mesh.position.copy(at(b));
    }
    this.bananas = this.bananas.filter(b => !b.over);
    this.clouds = this.clouds.filter(c => {
      const left = c.time + PICKUP.smoke.time > play.time;
      if (!left) { this.remove(c.mesh); c.smoke.dispose(); }
      return left;
    });
  }

  // ---------- How it looks ----------

  /** Shows a mesh for a while. update gets it and how far through it is, 0 to 1. */
  show(mesh, life, update) {
    this.play.group.add(mesh);
    update(mesh, 0);
    this.passing.push({ mesh, life, update, t: 0 });
  }

  remove(mesh) { mesh.removeFromParent(); free(mesh); }

  puff(where, color, size = 1) {
    const g = new THREE.Group(), m = material(color, { transparent: true });
    for (let i = 0; i < 9; i++) {
      const b = new THREE.Mesh(new THREE.SphereGeometry(0.22, 8, 6), m);
      b.userData.way = new THREE.Vector3(Math.sin(i * 0.7), (i % 3) * 0.5, Math.cos(i * 0.7));
      g.add(b);
    }
    g.position.copy(at(where, 0.6));
    this.show(g, 0.6, (_, t) => { g.children.forEach(b => b.position.copy(b.userData.way).multiplyScalar(0.4 + t * 1.6 * size)); m.opacity = 1 - t; });
  }

  /** Ice, bubble and balloons on a runner. */
  wear(r) {
    if (this.worn.has(r)) return this.worn.get(r);
    const ice = new THREE.Mesh(new THREE.BoxGeometry(1.1, 1.75, 1), material('#a8ecff', { transparent: true, opacity: 0.55, roughness: 0.1 }));
    const bubble = new THREE.Mesh(new THREE.SphereGeometry(1.15, 24, 16), material('#6fd4ff', { transparent: true, opacity: 0.4, roughness: 0.05, depthWrite: false, emissive: '#1a7fd0' }));
    const balloons = look('balloons');
    balloons.scale.setScalar(1.2);
    for (const m of [ice, bubble, balloons]) this.play.group.add(m);
    const set = { ice, bubble, balloons, was: {} };
    this.worn.set(r, set);
    return set;
  }

  draw(dt) {
    const { play } = this;
    for (const r of this.everyone()) {
      const { frozen, shielded, covered, floating, boosted } = r.effects;
      if (!this.worn.has(r) && !(frozen || shielded || floating || boosted)) continue;
      const w = this.wear(r), { was } = w;
      w.ice.visible = frozen > 0;
      w.ice.position.copy(at(r, 0.85));
      w.bubble.visible = shielded > 1.5 || Math.sin(shielded * 25) > 0; // flickers just before it runs out
      w.bubble.position.copy(at(r, 0.8));
      w.balloons.visible = floating > 0;
      w.balloons.position.copy(at(r, 1.5));
      if (was.shielded && !shielded && covered) { this.sound('shield_break', r); this.puff(r, '#6fd4ff', 1.5); }
      if (was.floating && !floating) { this.sound('balloon_pop', r); this.puff({ ...spot(r), y: r.y + 1.6 }, '#f2483f'); }
      if (boosted && (w.trail = (w.trail || 0) - dt) <= 0) {
        w.trail = 0.05;
        const m = new THREE.Mesh(new THREE.SphereGeometry(0.24, 8, 6), new THREE.MeshBasicMaterial({ color: '#ff7a1f', transparent: true }));
        m.position.copy(at(r, 0.3 + (play.time * 7 % 1) * 0.8));
        this.show(m, 0.6, (_, t) => { m.material.opacity = 0.8 * (1 - t); m.scale.setScalar(1 - t * 0.6); });
      }
      Object.assign(was, { shielded, floating });
    }
    for (const c of this.clouds) {
      const age = play.time - c.time, camera = play.stage.camera.position, away = c.mesh.position.distanceTo(camera);
      c.mesh.scale.setScalar(Math.min(1, 0.25 + age * 3));
      // Your own smoke mustn't blind you while the camera follows you out of it.
      const thin = c.mine && away < 15 ? 0.09 : 0.96;
      c.shown = c.shown === undefined ? thin : c.shown + (thin - c.shown) * Math.min(1, dt * 6);
      c.smoke.opacity = c.shown * Math.min(1, PICKUP.smoke.time - age);
      c.smoke.depthWrite = c.shown > 0.8;
    }
    for (const p of this.passing) {
      p.t += dt / p.life;
      if (p.t >= 1) this.remove(p.mesh); else p.update(p.mesh, p.t);
    }
    this.passing = this.passing.filter(p => p.t < 1);
  }
}

const spot = r => ({ x: r.x, y: r.y, z: r.z });

/** Does the line from a to b go through a platform? */
function crosses(p, a, b) {
  let near = 0, far = 1;
  for (const [axis, lo, hi] of [['x', p.x - p.w / 2, p.x + p.w / 2], ['y', bottomOf(p), p.y], ['z', p.z - p.l / 2, p.z + p.l / 2]]) {
    const step = b[axis] - a[axis];
    if (Math.abs(step) < 1e-6) { if (a[axis] < lo || a[axis] > hi) return false; continue; }
    const t = [(lo - a[axis]) / step, (hi - a[axis]) / step].sort((x, y) => x - y);
    near = Math.max(near, t[0]);
    far = Math.min(far, t[1]);
  }
  return near < far;
}
