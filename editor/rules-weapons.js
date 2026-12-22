// The weapons, and how shots are fired and resolved: a copy of Weapons.cs and Shove.cs. weapons.js draws them.
// Runners are anything with x, y, z (feet). A hit writes immuneUntil and steadyUntil on them.

export const SHOVE = { immunity: 1.5, damage: 5, halfAngle: 60, maxHeight: 1.5, upward: 0.45, force: 11, range: 2, cooldown: 2.5 };
export const HEIGHT = 1.5;

const DEFAULTS = { hipSpread: 0, aimedSpread: 0, force: 0, upwardShare: SHOVE.upward, speed: 0, gravity: 0, hitRadius: 0.45, shootHeight: 1.1, assistDegrees: 0,
  assistRange: 0, lockDegrees: 0, immunity: SHOVE.immunity, zoom: 1.5, aimSpeed: 0.6, scope: false, projectile: null };

// To add a weapon, add an entry here, in Weapons.cs, and in Items.cs. `left` is only for the screen.
export const WEAPONS = Object.fromEntries(Object.entries({
  bow: { name: 'Bow and Arrow', about: 'Three sucker arrows. Each one knocks a runner back.', weight: [12, 12], left: n => `${n} ${n === 1 ? 'arrow' : 'arrows'}`,
    ammo: 3, cooldown: 0.6, damage: 10, force: 11, range: 76, speed: 38, gravity: 9, hitRadius: 0.55, shootHeight: 0.95, assistDegrees: 8, assistRange: 45, zoom: 1.4, aimSpeed: 0.6,
    model: 'bow', projectile: 'arrow', aimClip: 'BowShoot', shootClip: 'BowShoot', shootSound: 'bow_shoot', hitSound: 'arrow_hit' },
  pistol: { name: 'Pistol', about: 'Eight quick shots. They sting, and slow a runner down.', weight: [10, 14], left: n => `Pistol, ${n} ${n === 1 ? 'shot' : 'shots'}`,
    ammo: 8, cooldown: 0.25, damage: 12, force: 4, hipSpread: 3, aimedSpread: 0.4, range: 60, speed: 120, immunity: 0.2, zoom: 1.5, aimSpeed: 0.65,
    model: 'pistol', aimClip: 'PistolAim', shootClip: 'PistolShoot', shootSound: 'pistol_shot', hitSound: 'shove_hit' },
  sniper: { name: 'Sniper Rifle', about: 'Two huge shots from any distance. Aim first, or you’ll miss.', weight: [4, 10], left: n => `Sniper, ${n} ${n === 1 ? 'shot' : 'shots'}`,
    ammo: 2, cooldown: 1.6, damage: 60, force: 16, hipSpread: 9, range: 220, hitRadius: 0.4, zoom: 5, aimSpeed: 0.3, scope: true,
    model: 'sniper', aimClip: 'RifleAim', shootClip: 'RifleShoot', shootSound: 'sniper_shot', hitSound: 'shove_hit' },
  rope_spear: { name: 'Rope Spear', about: 'Lock on to a runner, then reel them in to just in front of you.', weight: [3, 16], left: n => `${n} rope ${n === 1 ? 'spear' : 'spears'}`,
    ammo: 2, cooldown: 1, damage: 8, range: 30, speed: 45, lockDegrees: 9, zoom: 1.3, aimSpeed: 0.6,
    model: 'rope_spear', projectile: 'rope_spear', aimClip: 'SpearAim', shootClip: 'SpearThrow', shootSound: 'spear_throw', hitSound: 'spear_hit' },
}).map(([id, w]) => [id, { id, ...DEFAULTS, ...w }]));

// ---------- Vectors ----------

export const add = (a, b, k = 1) => ({ x: a.x + b.x * k, y: a.y + b.y * k, z: a.z + b.z * k });
export const sub = (a, b) => add(a, b, -1);
export const dot = (a, b) => a.x * b.x + a.y * b.y + a.z * b.z;
export const size = v => Math.sqrt(dot(v, v));
export const unit = (v, otherwise = { x: 0, y: 0, z: 0 }) => { const l = size(v); return l * l < 1e-9 ? otherwise : { x: v.x / l, y: v.y / l, z: v.z / l }; };
const cross = (a, b) => ({ x: a.y * b.z - a.z * b.y, y: a.z * b.x - a.x * b.z, z: a.x * b.y - a.y * b.x });
const cos = degrees => Math.cos(degrees * Math.PI / 180);
export const middle = r => ({ x: r.x, y: r.y + HEIGHT / 2, z: r.z });
export const muzzle = (w, r) => ({ x: r.x, y: r.y + w.shootHeight, z: r.z });
const safe = (r, now) => now < (r.immuneUntil || 0);

// ---------- Shots ----------

/** Fires at a point. `random` gives numbers from 0 to 1. */
export function fire(owner, w, aimAt, aimed, others, random, now) {
  const from = muzzle(w, owner), spread = aimed ? w.aimedSpread : w.hipSpread;
  let way = unit(sub(aimAt, from), { x: 0, y: 0, z: 1 });
  if (w.assistDegrees) way = assist(w, owner, from, way, others, now);
  if (spread) way = spreadOut(way, spread, random(), random());
  const k = w.speed || w.range;
  return { owner, w, from, v: { x: way.x * k, y: way.y * k, z: way.z * k }, firedAt: now };
}

function assist(w, owner, from, way, others, now) {
  let best = cos(w.assistDegrees), aim = way;
  for (const t of others) {
    if (t === owner || safe(t, now)) continue;
    const to = sub(middle(t), from), distance = size(to);
    if (distance > w.assistRange || distance < 0.5 || dot(to, way) / distance < best) continue;
    best = dot(to, way) / distance;
    aim = unit({ ...to, y: to.y + w.gravity * (distance / w.speed) ** 2 / 2 }); // allow for the drop
  }
  return aim;
}

export function spreadOut(way, degrees, howFar, whichWay) {
  const side = unit(cross(Math.abs(way.y) > 0.99 ? { x: 0, y: 0, z: 1 } : { x: 0, y: 1, z: 0 }, way)), up = cross(way, side);
  const off = Math.tan(degrees * Math.PI / 180 * Math.sqrt(howFar)), around = whichWay * 2 * Math.PI;
  return unit(add(add(way, side, off * Math.cos(around)), up, off * Math.sin(around)));
}

/** Seconds a shot can fly. */
export const flight = w => w.speed ? w.range / w.speed : 0;

export function shotAt(s, now) {
  if (!s.w.speed) return now < s.firedAt ? s.from : add(s.from, s.v);
  const t = now - s.firedAt, p = add(s.from, s.v, t);
  p.y -= s.w.gravity * t * t / 2;
  return p;
}

/** The first runner a shot touches going from a to b, and how far along (0 to 1), or null. */
export function touched(s, a, b, runners, now, reach = 1) {
  let best = null;
  for (const r of runners) {
    if (r === s.owner || safe(r, now)) continue;
    const t = touch(a, sub(b, a), middle(r), s.w.hitRadius);
    if (t >= 0 && t <= reach && (!best || t < best.t)) best = { target: r, t };
  }
  return best;
}

export function touch(from, step, mid, radius) {
  const long = dot(step, step), t = long < 1e-9 ? 0 : Math.min(1, Math.max(0, dot(sub(mid, from), step) / long));
  const miss = sub(add(from, step, t), mid);
  return Math.abs(miss.y) > HEIGHT / 2 + 0.15 || miss.x ** 2 + miss.z ** 2 > radius ** 2 ? -1 : t;
}

/** Would their shield take a hit? */
export const shielded = r => !!r.effects && (r.effects.shielded > 0 || r.effects.covered > 0);

/** Marks the target as hit and returns { damage, knockback }. Quick weapons only push now and then. */
export function hitBy(w, target, way, now) {
  if (shielded(target)) return { blocked: true, damage: 0, knockback: { x: 0, y: 0, z: 0 } };
  const push = w.immunity >= SHOVE.immunity || now >= (target.steadyUntil || 0), force = push ? w.force * (1 - (target.stats?.shoveResist || 0)) : 0, flat = unit({ ...way, y: 0 });
  target.immuneUntil = now + w.immunity;
  if (push) target.steadyUntil = now + SHOVE.immunity;
  return { damage: w.damage, knockback: { x: flat.x * force, y: force * w.upwardShare, z: flat.z * force } };
}

/** How far along a step, from 0 to 1, it enters a box. 1 if it never does. */
export function cover(from, step, min, max) {
  let enter = 0, leave = 1;
  for (const k of ['x', 'y', 'z']) {
    if (Math.abs(step[k]) < 1e-9) { if (from[k] <= min[k] || from[k] >= max[k]) return 1; continue; }
    const a = (min[k] - from[k]) / step[k], b = (max[k] - from[k]) / step[k];
    enter = Math.max(enter, Math.min(a, b));
    leave = Math.min(leave, Math.max(a, b));
  }
  return enter < leave ? enter : 1;
}

// ---------- The rope spear ----------

/** Who to lock on to: in range, in sight and nearest the crosshair. The current one is kept until it's well off it. */
export function findLock(w, owner, eye, way, others, current, now, clear) {
  let best = null, closest = 0;
  way = unit(way);
  for (const t of others) {
    const closeness = dot(unit(sub(middle(t), eye), { x: -way.x, y: -way.y, z: -way.z }), way);
    if (closeness < cos(w.lockDegrees * (t === current ? 1.8 : 1)) || !canLock(w, owner, t, now, clear)) continue;
    if (t === current) return t;
    if (closeness > closest) { closest = closeness; best = t; }
  }
  return best;
}

export function canLock(w, owner, target, now, clear) {
  const from = muzzle(w, owner), to = middle(target);
  return target !== owner && !safe(target, now) && size(sub(to, from)) <= w.range && clear(from, to);
}

export const ROPE = { speed: 18, time: 2.5, inFront: 1.6, wallAhead: 0.5 };

export class RopeSpear {
  constructor(owner, target, w = WEAPONS.rope_spear) {
    Object.assign(this, { owner, target, w, state: 'Flying', at: muzzle(w, owner), time: 0, pull: null });
  }

  get over() { return this.state === 'Arrived' || this.state === 'Snapped'; }

  snap() { this.state = 'Snapped'; this.pull = null; }

  /** `facing` is the thrower's. Returns the hit on the tick the spear lands. `pull` is the speed to give the target. */
  step(dt, now, facing, clear) {
    this.pull = null;
    if (this.over) return null;
    this.time += dt;
    const { owner, target, w } = this, mid = middle(target);
    if (this.state === 'Flying') {
      const way = sub(mid, this.at), far = size(way), step = w.speed * dt, next = far <= step ? mid : add(this.at, way, step / far);
      if (!clear(this.at, next) || safe(target, now) || this.time > w.range * 1.5 / w.speed) { this.snap(); return null; }
      this.at = next;
      if (far > step) return null;
      const hit = hitBy(w, target, way, now);
      if (hit.blocked) { this.snap(); return hit; }
      this.state = 'Pulling';
      this.time = 0;
      target.immuneUntil = now + ROPE.time; // nobody else can hit them while they're on the rope
      return hit;
    }
    this.at = mid;
    // Pull along the line the spear flew, which was clear.
    const pull = sub(add(muzzle(w, owner), unit({ ...facing, y: 0 }, { x: 0, y: 0, z: 1 }), ROPE.inFront), mid), left = size(pull);
    if (left <= ROPE.speed * dt * 1.5) { this.state = 'Arrived'; this.pull = { x: 0, y: 0, z: 0 }; }
    else if (this.time > ROPE.time || left > w.range * 1.5 || !clear(mid, add(mid, pull, Math.min(1, ROPE.wallAhead / left)))) this.snap();
    else this.pull = { x: pull.x / left * ROPE.speed, y: pull.y / left * ROPE.speed, z: pull.z / left * ROPE.speed };
    if (this.over) target.immuneUntil = now + SHOVE.immunity;
    return null;
  }
}

// ---------- Shoving ----------

/** Everyone a shove hits. The caller keeps the cooldown. Upgrades change how hard, how far and which way, if they have stats. */
export function shove(owner, facing, others, now) {
  const way = unit({ ...facing, y: 0 }, { x: 0, y: 0, z: 1 }), hits = [], { shoveRange: range = SHOVE.range, shoveForce = SHOVE.force, abilities = [] } = owner.stats || {};
  for (const target of others) {
    const to = sub(target, owner);
    if (target === owner || safe(target, now) || Math.abs(to.y) > SHOVE.maxHeight || Math.hypot(to.x, to.z) > range) continue;
    const flat = unit({ ...to, y: 0 }, way);
    if (!abilities.includes('FullCircleShove') && dot(flat, way) < cos(SHOVE.halfAngle)) continue;
    target.immuneUntil = now + SHOVE.immunity;
    const force = shoveForce * (1 - (target.stats?.shoveResist || 0));
    hits.push({ target, damage: SHOVE.damage, knockback: { x: flat.x * force, y: force * SHOVE.upward, z: flat.z * force } });
  }
  return hits;
}
