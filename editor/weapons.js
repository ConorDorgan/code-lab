// Weapons in the playtest. Weapon puts one in the player's hands. Shots runs everything in the air, whoever fired it,
// so computer rivals can call play.shots.fire() and play.shots.shove() too. The numbers are in rules-weapons.js.
import { add, dot, findLock, fire, flight, hitBy, middle, muzzle, ROPE, RopeSpear, SHOVE, shotAt, shove, size, sub, touched, unit, WEAPONS } from './rules-weapons.js';
import { block } from './aim.js';
import { at, hasModel, model, THREE } from './view.js';

const TICK = 1 / 60;
const spot = v => [v.x, v.y, v.z];
const YELLOW = '#ffc93c', WHITE = '#fff4e0', ROPE_COLOR = '#e8c48a';

/** For items.js: every weapon as a pick-up. */
export const WEAPON_ITEMS = Object.fromEntries(Object.values(WEAPONS).map(w => [w.id, { name: w.name, about: w.about, weight: w.weight, uses: w.ammo, left: w.left, make: play => new Weapon(play, w),
  help: w.lockDegrees ? 'Hold right click to lock on, left click to throw.' : 'Left click to shoot, right click to aim.' }]));

// ---------- In the player's hands ----------

export class Weapon {
  constructor(play, w) {
    Object.assign(this, { play, w, reload: 0, lock: null, raised: 0 });
    this.hang(play.animations);
  }

  /** Poses the runner aiming, then hangs the weapon on their hand so it points forwards in that pose. */
  hang(clips) {
    const { play, w } = this, own = clips.some(c => c.name === w.aimClip);
    // Only the upper body shoots, so the legs keep running.
    const upper = name => {
      const clip = (clips.find(c => c.name === name) || clips.find(c => c.name === 'BowShoot')).clone();
      clip.name += ` ${w.id}`;
      clip.tracks = clip.tracks.filter(t => /^(Spine|Chest|Head|Shoulder|UpperArm|LowerArm|Hand)/.test(t.name));
      return play.mixer.clipAction(clip);
    };
    this.aimClip = upper(w.aimClip);
    this.shootClip = upper(w.shootClip).setLoop(THREE.LoopOnce).setEffectiveWeight(1000);
    // A clip that shoots or throws is held where it's drawn back.
    this.held = w.aimClip === w.shootClip || !own ? this.aimClip.getClip().duration * 0.4 : null;
    this.aimClip.setEffectiveWeight(1000).play();
    play.mixer.setTime(this.held ?? 0.01);
    play.runner.updateMatrixWorld(true);
    let hand;
    const side = own && w.aimClip !== 'BowShoot' ? 'R' : 'L'; // the bow pose reaches out with the left
    play.runner.traverse(o => { if (o.isBone && new RegExp(`^Hand[._]?${side}$`).test(o.name)) hand = o; });
    this.mesh = weaponModel(w);
    this.tip = new THREE.Box3().setFromObject(this.mesh).max.z;
    this.mesh.position.copy(new THREE.Vector3(0, 0.09, 0).applyMatrix4(hand.matrixWorld));
    play.group.add(this.mesh);
    this.mesh.updateMatrixWorld(true);
    hand.attach(this.mesh);
    this.mesh.visible = false;
    play.mixer.stopAllAction();
  }

  /** Returns true if a shot was fired. */
  use() {
    const { play, w } = this, { shots, aim, look } = play;
    if (this.reload > 0) return false;
    if (w.lockDegrees && !this.lock) { play.hooks.sound('empty_click'); return false; }
    this.reload = w.cooldown;
    play.motor.facing = { x: Math.sin(look.yaw), z: Math.cos(look.yaw) };
    shots.fire(shots.me, w.id, this.lock ? middle(this.lock) : aim.point(), { aimed: aim.steady, target: this.lock, barrel: () => this.barrel() });
    this.kick();
    return true;
  }

  /** Plays the shot. */
  kick() {
    const { play, w } = this;
    // Skip the wind-up, so the click and the shot happen together.
    this.shootClip.reset().play().time = this.shootClip.getClip().duration * (w.shootClip === 'BowShoot' || !play.clips[w.shootClip] ? 0.35 : w.shootClip === 'SpearThrow' ? 0.4 : 0);
  }

  /** Where the end of the barrel is drawn. */
  barrel() {
    this.mesh.updateWorldMatrix(true, false);
    return this.mesh.localToWorld(new THREE.Vector3(0, this.w.lockDegrees ? 0 : 0.12, this.w.lockDegrees ? 0 : this.tip));
  }

  tick() {
    const { play, w } = this;
    this.reload = Math.max(0, this.reload - TICK);
    if (!w.lockDegrees) return;
    const { eye, way } = play.aim.view(), { shots } = play;
    this.lock = play.item?.id === w.id && play.aim.active ? findLock(w, shots.me, eye, way, shots.seen(shots.me).filter(r => r.pull), this.lock, play.time, shots.clear) : null;
  }

  draw(dt, holding) {
    const { w } = this, shooting = this.shootClip.isRunning();
    // Guns and spears are carried ready. The bow hangs at the runner's side, and everything does while the arms are busy.
    const { motor, aim } = this.play, ready = holding && this.held === null && ['Normal', 'WallRunning'].includes(motor.state) && motor.stun <= 0;
    this.raised += ((ready ? 1 : 0) - this.raised) * Math.min(1, dt * 14);
    const up = holding ? Math.max(aim.blend, this.raised > 0.01 ? this.raised : 0) : 0;
    this.mesh.visible = w.lockDegrees ? holding && !this.reload && !this.play.shots?.ropes.some(r => r.rope.owner === this.play.me) : holding || shooting; // a thrown spear has left the hand
    if (!up || shooting) this.aimClip.stop();
    else {
      if (!this.aimClip.isRunning() && !this.aimClip.paused) this.aimClip.reset().play();
      if (this.held !== null) { this.aimClip.time = this.held; this.aimClip.paused = true; }
      this.aimClip.setEffectiveWeight(Math.min(1000, up / (1.001 - up)));
    }
  }
}

// ---------- Everything in the air ----------

export class Shots {
  constructor(play) {
    Object.assign(this, { play, me: play.me, flying: [], ropes: [], effects: [], lines: new Map(), glimpses: [] });
    play.shots = this;
    this.clear = (a, b) => block(play.platforms, a, sub(b, a)).t >= 1;
  }

  /** Everyone a shot could hit. */
  others(owner) { return [this.me, ...this.play.everyone].filter(r => r !== owner && r.open); }
  /** Everyone who could be aimed at, so not through smoke. */
  seen(owner) { return owner === this.me ? this.play.targets(owner) : this.others(owner).filter(r => this.play.systems.every(s => s.sees?.(owner, r) ?? true)); }

  /**
   * Fires for anyone with x, y, z. `aimAt` is a point. A rope spear needs `target`. `barrel` returns where to draw the flash.
   * The caller looks after cooldown and ammo.
   */
  fire(owner, id, aimAt, { aimed = true, target, barrel, random = Math.random } = {}) {
    const { play } = this, w = WEAPONS[id], now = play.time;
    play.pickups.sound(w.shootSound, owner, 70);
    if (w.lockDegrees) {
      const rope = new RopeSpear(owner, target, w);
      this.ropes.push({ rope, mesh: this.show(projectile(w)), line: new Line(play.group), barrel });
      if (owner === this.me && play.net) play.net.show('shot', { w: id, p: spot(muzzle(w, owner)), v: [0, 0, 0], to: target?.remote ? target.id : undefined });
      return;
    }
    const shot = fire(owner, w, aimAt, aimed, this.seen(owner), random, now), from = barrel ? barrel() : at(shot.from);
    if (owner === this.me && play.net) play.net.show('shot', { w: id, p: spot(shot.from), v: spot(shot.v) });
    if (w.projectile) return void this.flying.push(Object.assign(shot, { at: shot.from, mesh: this.show(projectile(w)) }));
    this.flash(from, shot.v);
    if (w.speed) return void this.flying.push(Object.assign(shot, { at: shot.from, mesh: this.show(streak()), bullet: true }));
    const end = this.travel(shot, shot.from, shotAt(shot, now)).at;
    // From the scope the line would fill the view, so start it a little way out.
    const line = this.show(streak(0.05)), to = at(end), start = this.me === owner && play.aim.scoped ? from.clone().lerp(to, 0.15).add(new THREE.Vector3(0, -0.05, 0)) : from;
    stretch(line, start, to);
    this.effect(line, 0.3, (m, k) => { m.scale.x = m.scale.y = 1 - k; });
  }

  /** Moves a shot from a to b. Returns { at, target, platform }: where it stopped, and what stopped it. */
  travel(shot, a, b) {
    const { play } = this, step = sub(b, a), { t: reach, platform } = block(play.platforms, a, step);
    const found = touched(shot, a, b, this.others(shot.owner), play.time, reach);
    if (found) { this.land(shot.owner, shot.w, found.target, hitBy(shot.w, found.target, shot.v, play.time)); return { at: add(a, step, found.t), target: found.target }; }
    const end = add(a, step, reach);
    if (platform && !shot.w.projectile) this.puff(at(end));
    return { at: end, platform };
  }

  /** `immune` is how long the target is safe afterwards. */
  land(owner, w, target, { knockback, damage, blocked }, immune = w.immunity) {
    target.hit(knockback, damage, undefined, immune);
    this.play.pickups.sound(w.hitSound, owner === this.me ? this.me : target);
    if (owner === this.me && !blocked) this.play.hooks.marker?.(!!target.health?.gone);
  }

  /** F, or a rival's shove. `facing` is which way they push. */
  shove(owner, facing) {
    const { play } = this;
    play.pickups.sound('shove_whoosh', owner, 25);
    if (owner === this.me && play.net) play.net.show('shove');
    for (const h of shove(owner, facing, this.others(owner), play.time)) this.land(owner, { hitSound: 'shove_hit', immunity: SHOVE.immunity }, h.target, h);
  }

  tick() {
    const { play } = this, now = play.time;
    this.tickRopes(now);
    this.tickLines();
    this.glimpses = this.glimpses.filter(s => this.tickGlimpse(s, now));
    for (const s of this.flying) {
      if (s.stuck) { if (s.stuck.gone || now > s.until) s.over = true; else s.mesh.position.x = s.stickX - (s.stuck.x - s.stuck.homeX); continue; }
      const next = shotAt(s, now), end = this.travel(s, s.at, next);
      point(s.mesh, end.at, sub(next, s.at));
      s.at = next;
      if (end.target) s.over = true;
      else if (end.platform && s.w.projectile) { this.stick(s, end.platform); play.pickups.sound(s.w.hitSound, s.at); }
      else if (end.platform || now - s.firedAt > flight(s.w)) s.over = true;
    }
    this.flying = this.flying.filter(s => { if (s.over) s.mesh.removeFromParent(); return !s.over; });
  }

  stick(s, platform) { Object.assign(s, { stuck: platform, stickX: s.mesh.position.x + (platform.x - platform.homeX), until: this.play.time + 6 }); }

  tickRopes(now) {
    const { play } = this;
    for (const r of this.ropes) {
      const { rope } = r, { owner, target } = rope, was = rope.state, from = rope.at;
      if (target.gone || owner.gone) rope.snap();
      const hit = rope.step(TICK, now, owner.facing || sub(target, owner), this.clear);
      if (hit) this.land(owner, rope.w, target, hit, ROPE.time);
      if (hit && !rope.over) play.pickups.sound('rope_pull', target);
      if (rope.pull) target.pull(rope.pull);
      if (rope.over && was === 'Pulling' && target.effects) target.effects.immune = SHOVE.immunity;
      point(r.mesh, rope.at, rope.state === 'Flying' || was === 'Flying' ? sub(middle(target), from) : sub(middle(target), owner));
      if (!rope.over) continue;
      if (owner === this.me && play.net) play.net.show('rope', { over: true });
      const wall = was === 'Flying' && block(play.platforms, from, sub(middle(target), from));
      if (wall?.platform && size(sub(middle(target), from)) * wall.t < 2) { // it hit something on the way
        point(r.mesh, add(from, sub(middle(target), from), wall.t), sub(middle(target), from));
        const s = { mesh: r.mesh, w: rope.w };
        this.stick(s, wall.platform);
        this.flying.push(s);
        play.pickups.sound(rope.w.hitSound, target);
      } else r.mesh.removeFromParent();
      r.line.drop();
    }
    const done = this.ropes.filter(r => r.rope.over);
    for (const r of done) this.effects.push({ mesh: r.line.group, age: 0, life: 0.5, change: (_, k) => r.line.fall(k) });
    this.ropes = this.ropes.filter(r => !r.rope.over);
  }

  // ---------- What friends show us: looks only, nothing is hit or pulled ----------

  /** A friend's shot. A hitscan one is a tracer up to the platform it stops at. A bullet or arrow flies on until it stops. A rope spear is a line to its target. */
  seenShot(g, id, p, v, to) {
    const w = WEAPONS[id];
    if (!w) return;
    const { play } = this;
    play.pickups.sound(w.shootSound, g, 70);
    if (w.lockDegrees) { if (to) this.lines.set(g.id, { g, to, line: new Line(play.group), age: 0 }); return; }
    if (!w.speed && !w.projectile) {
      const { t } = block(play.platforms, p, v), from = at(p);
      this.flash(from);
      const line = this.show(streak(0.05));
      stretch(line, from, at(add(p, v, Math.min(1, t))));
      this.effect(line, 0.3, (m, k) => { m.scale.x = m.scale.y = 1 - k; });
      return;
    }
    this.glimpses.push({ w, from: p, v, firedAt: play.time, at: p, mesh: this.show(w.projectile ? projectile(w) : streak()) });
  }

  /** Moves a friend's bullet or arrow on. Returns true while it's still flying. */
  tickGlimpse(s, now) {
    const next = shotAt(s, now), step = sub(next, s.at), { t, platform } = block(this.play.platforms, s.at, step), end = add(s.at, step, Math.min(1, t));
    point(s.mesh, end, step);
    s.at = end;
    const over = !!platform || now - s.firedAt > flight(s.w);
    if (over) s.mesh.removeFromParent();
    return !over;
  }

  /** A friend's rope spear lasts as long as the rope can, or until they say it's over. */
  tickLines() {
    for (const [id, r] of [...this.lines]) if ((r.age += TICK) > ROPE.time) this.endLine(id);
  }

  endLine(id) {
    const r = this.lines.get(id);
    if (!r) return;
    this.lines.delete(id);
    r.line.drop();
    this.effects.push({ mesh: r.line.group, age: 0, life: 0.5, change: (_, k) => r.line.fall(k) });
  }

  seenRope(g, over) { if (over) this.endLine(g.id); }
  seenShove(g) { this.play.pickups.sound('shove_whoosh', g, 25); }

  // ---------- Effects ----------

  show(mesh) { this.play.group.add(mesh); return mesh; }
  effect(mesh, life, change) { this.effects.push({ mesh, life, age: 0, change }); }

  flash(where, v) {
    const m = this.show(new THREE.Mesh(STAR, glow(YELLOW)));
    m.position.copy(where);
    m.rotation.z = Math.random() * 3;
    this.effect(m, 0.07, (_, k) => m.scale.setScalar(0.6 + k));
  }

  puff(where) {
    for (let i = 0; i < 5; i++) {
      const m = this.show(new THREE.Mesh(BALL, glow(WHITE))), way = new THREE.Vector3(Math.random() - 0.5, Math.random() * 0.8, Math.random() - 0.5);
      this.effect(m, 0.35, (_, k) => { m.position.copy(where).addScaledVector(way, k * 1.6); m.scale.setScalar(0.12 * (1 - k)); });
    }
  }

  draw(dt) {
    for (const r of this.ropes) r.line.draw(r.barrel ? r.barrel() : at(muzzle(r.rope.w, r.rope.owner)), r.mesh.position, r.rope.state === 'Flying' ? 0.6 : 0.05);
    for (const r of this.lines.values()) r.line.draw(at(muzzle(WEAPONS.rope_spear, r.g)), at(middle(r.to)), 0.05);
    for (const e of this.effects) {
      e.age += dt;
      if (e.age >= e.life) e.mesh.removeFromParent(); else e.change(e.mesh, e.age / e.life);
    }
    this.effects = this.effects.filter(e => e.age < e.life);
  }
}

// ---------- Drawing ----------

const glows = {};
const glow = color => glows[color] ||= new THREE.MeshBasicMaterial({ color });
const matte = {};
const paint = color => matte[color] ||= new THREE.MeshStandardMaterial({ color, roughness: 0.7 });
const BALL = new THREE.SphereGeometry(1, 8, 6), STAR = new THREE.OctahedronGeometry(0.16), BOX = new THREE.BoxGeometry(1, 1, 1);
const ROPE_PIECE = new THREE.CylinderGeometry(0.03, 0.03, 1, 6).rotateX(Math.PI / 2);

const streak = (thick = 0.06) => {
  const g = new THREE.Group(), m = new THREE.Mesh(BOX, glow(YELLOW));
  m.scale.set(thick, thick, 1.8);
  m.position.z = -0.9;
  g.add(m);
  return g;
};
const stretch = (mesh, from, to) => { mesh.position.copy(to); mesh.lookAt(to.clone().multiplyScalar(2).sub(from)); mesh.children[0].scale.z = from.distanceTo(to); mesh.children[0].position.z = -from.distanceTo(to) / 2; };
const point = (mesh, p, way) => { mesh.position.copy(at(p)); mesh.lookAt(at(add(p, unit(way, { x: 0, y: 0, z: 1 })))); };

class Line {
  constructor(group) {
    this.group = new THREE.Group();
    this.pieces = Array.from({ length: 14 }, () => new THREE.Mesh(ROPE_PIECE, paint(ROPE_COLOR)));
    this.group.add(...this.pieces);
    group.add(this.group);
  }
  draw(from, to, sag) {
    const n = this.pieces.length, spot = k => from.clone().lerp(to, k).add(new THREE.Vector3(0, -Math.sin(k * Math.PI) * sag, 0));
    this.pieces.forEach((m, i) => {
      const a = spot(i / n), b = spot((i + 1) / n);
      m.position.copy(a).lerp(b, 0.5);
      m.lookAt(b);
      m.scale.z = a.distanceTo(b) * 1.05;
    });
  }
  drop() { this.tops = this.pieces.map(m => m.position.y); }
  fall(k) { this.pieces.forEach((m, i) => { m.position.y = this.tops[i] - k * k * 2; m.scale.x = m.scale.y = 1 - k; }); }
}

const projectile = w => w.projectile === w.model ? weaponModel(w) : model(w.projectile);
/** The weapon's model, or boxes in roughly its shape if it hasn't been made yet. Points along +z with the grip at the origin. */
export function weaponModel(w) {
  if (hasModel(w.model)) return model(w.model);
  const g = new THREE.Group(), box = (color, x, y, z, sx, sy, sz) => { const m = new THREE.Mesh(BOX, paint(color)); m.position.set(x, y, z); m.scale.set(sx, sy, sz); m.castShadow = true; g.add(m); };
  if (w.lockDegrees) { box('#b9794a', 0, 0, 0, 0.05, 0.05, 1.3); box('#c9d2dc', 0, 0, 0.75, 0.12, 0.05, 0.24); box(ROPE_COLOR, 0, 0, -0.55, 0.12, 0.12, 0.1); }
  else if (w.scope) { box('#3fa7f5', 0, 0.1, 0.1, 0.09, 0.12, 0.6); box('#6e7b8b', 0, 0.13, 0.75, 0.05, 0.05, 0.8); box('#ff8a3d', 0, 0.02, -0.3, 0.09, 0.16, 0.3); box('#14304a', 0, 0.23, 0.1, 0.08, 0.08, 0.3); box('#ff8a3d', 0, -0.03, 0, 0.07, 0.16, 0.08); }
  else { box('#ff8a3d', 0, 0.12, 0.14, 0.1, 0.12, 0.4); box('#6e7b8b', 0, 0.13, 0.37, 0.06, 0.06, 0.08); box('#14304a', 0, -0.02, 0, 0.08, 0.2, 0.1); }
  return g;
}
