// What pick-ups do: a copy of Pickups.cs. A runner is anything with x, y, z, `open` (can be hit now), `grounded` and `effects`.
import { HEIGHT, WEAPONS } from './rules-weapons.js';

export const PICKUP = {
  banana: { radius: 0.75, ownerDelay: 1.5, time: 60, behind: 1.2, speed: 0.35, lift: 4, stun: 1.1, damage: 5 },
  freeze: { time: 1.5, range: 35, degrees: 8 },
  swap: { range: 150 },
  boost: { time: 3, speed: 1.5 },
  fist: { force: 26, range: 4.5, halfAngle: 70, height: 2.5, forwards: 5, stun: 1.2, damage: 20 },
  heal: 60,
  shield: { time: 8, cover: 1.5 },
  smoke: { time: 6, radius: 5, height: 1.5 },
  float: { time: 2.5, rise: 4, acceleration: 60 },
  horn: { range: 12, height: 5, lift: 5.5, stun: 0.6 },
};
export const IMMUNE = { hit: 1.5, respawn: 2 };
const UPWARD = 0.45, KIT_BELOW = 80;

/** What pick-ups are doing to a runner right now, in seconds left. */
export class Effects {
  constructor() { this.reset(); }
  reset() { this.frozen = this.boosted = this.floating = this.shielded = this.covered = this.immune = 0; }
  get speedFactor() { return this.boosted > 0 ? PICKUP.boost.speed : 1; }
  tick(dt) { for (const k of ['frozen', 'boosted', 'floating', 'shielded', 'covered', 'immune']) this[k] = Math.max(0, this[k] - dt); }
  /** Call before doing anything unpleasant to them. False means the shield bubble took it. */
  takeHit() {
    if (this.covered > 0) return false;
    if (this.shielded > 0) { this.shielded = 0; this.covered = PICKUP.shield.cover; return false; }
    this.frozen = this.floating = 0;
    return true;
  }
}

const dot = (a, b) => a.x * b.x + a.y * b.y + a.z * b.z;
const minus = (a, b) => ({ x: a.x - b.x, y: a.y - b.y, z: a.z - b.z });
const middle = r => ({ x: r.x, y: r.y + HEIGHT / 2, z: r.z });
const flat = (x, z, fallback) => { const l = Math.hypot(x, z); return l < 1e-3 ? fallback : { x: x / l, z: z / l }; };
const flatDistance = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);

export const trips = (banana, r, time) => r.grounded !== false && r.open && time >= banana.time + (r === banana.owner ? PICKUP.banana.ownerDelay : 0)
  && Math.abs(r.y - banana.y) < 0.6 && flatDistance(r, banana) < PICKUP.banana.radius;
export const slip = v => ({ x: v.x * PICKUP.banana.speed, y: PICKUP.banana.lift, z: v.z * PICKUP.banana.speed });

/** Does the straight line from a to b go through the cloud? */
export function smokeHides(cloud, a, b) {
  const step = minus(b, a), mid = { x: cloud.x, y: cloud.y + PICKUP.smoke.height, z: cloud.z }, length = dot(step, step);
  const t = length < 1e-9 ? 0 : Math.min(1, Math.max(0, dot(minus(mid, a), step) / length));
  const miss = { x: a.x + step.x * t - mid.x, y: a.y + step.y * t - mid.y, z: a.z + step.z * t - mid.z };
  return Math.sqrt(dot(miss, miss)) < PICKUP.smoke.radius;
}

/** The runner nearest the middle of the view, or null. direction has length 1. */
export function freezeTarget(user, direction, others, canSee) {
  const from = { x: user.x, y: user.y + WEAPONS.bow.shootHeight, z: user.z };
  let best = null, closest = Math.cos(PICKUP.freeze.degrees * Math.PI / 180);
  for (const o of others) {
    const to = minus(middle(o), from), distance = Math.sqrt(dot(to, to)), along = dot(to, direction);
    if (!o.open || distance > PICKUP.freeze.range || distance < 0.01) continue;
    let closeness = along / distance;
    if (closeness > 0 && Math.sqrt(Math.max(0, distance ** 2 - along ** 2)) < WEAPONS.bow.hitRadius) closeness = Math.max(closeness, closest);
    if (closeness < closest || !canSee(from, middle(o))) continue;
    closest = closeness;
    best = o;
  }
  return best;
}

export function swapTarget(user, others) {
  if (user.grounded === false) return null;
  const ahead = others.filter(o => o.open && o.z > user.z + 1 && o.z < user.z + PICKUP.swap.range);
  return ahead.reduce((a, b) => !a || b.z < a.z ? b : a, null);
}

/** Everyone the giant fist reaches, with their knockback. */
export function punch(user, facing, others) {
  const { force, range, halfAngle, height, forwards } = PICKUP.fist, least = Math.cos(halfAngle * Math.PI / 180);
  return others.flatMap(o => {
    const d = flat(o.x - user.x, o.z - user.z, facing);
    if (!o.open || Math.abs(o.y - user.y) > height || flatDistance(o, user) > range || d.x * facing.x + d.z * facing.z < least) return [];
    const push = force * (1 - (o.stats?.shoveResist || 0));
    return [{ target: o, knockback: { x: d.x * push, y: push * UPWARD, z: Math.min(d.z * push, forwards) } }];
  });
}

/** Everyone who hears the horn. */
export const inEarshot = (user, others) => others.filter(o => o.open && Math.abs(o.y - user.y) <= PICKUP.horn.height && flatDistance(o, user) <= PICKUP.horn.range);

/** Upwards speed for the next step while holding balloons. */
export const lift = (speed, dt) => speed < PICKUP.float.rise ? Math.min(PICKUP.float.rise, speed + PICKUP.float.acceleration * dt) : speed;

// The same names, words and weights as Items.cs. weight is [in first place, in last place].
export const PICKUPS = {
  banana: { name: 'Banana Peel', about: 'Drop it behind you. Whoever steps on it slips.', weight: [22, 6] },
  freeze_ray: { name: 'Freeze Ray', about: 'Freezes the runner you hit for 1.5 seconds.', weight: [8, 12] },
  swap: { name: 'Swapper', about: 'Trade places with the runner ahead of you.', weight: [0, 12] },
  energy_drink: { name: 'Energy Drink', about: 'Run much faster for 3 seconds.', weight: [8, 16] },
  giant_fist: { name: 'Giant Fist', about: 'Your next shove is enormous.', weight: [6, 12] },
  first_aid_kit: { name: 'First Aid Kit', about: 'Gives back 60 health.', weight: [14, 12] },
  shield_bubble: { name: 'Shield Bubble', about: 'Blocks the next hit. Lasts 8 seconds.', weight: [14, 10] },
  smoke_bomb: { name: 'Smoke Bomb', about: 'Leaves a cloud nobody can aim through.', weight: [14, 5] },
  balloons: { name: 'Party Balloons', about: 'Float up for 2.5 seconds, even out of a fall.', weight: [6, 12] },
  air_horn: { name: 'Air Horn', about: 'Everyone near you jumps and drops their pick-up.', weight: [10, 8] },
};

// ---------- What boxes give: a copy of ItemBox ----------

export function weightFor(id, weight = [10, 10], place, count, health) {
  if (id === 'first_aid_kit' && health > KIT_BELOW) return 0;
  return weight[0] + (weight[1] - weight[0]) * (count <= 1 ? 0 : (place - 1) / (count - 1));
}

/** items: { id: { weight } }. Returns an id. */
export function rollItem(rng, place, count, health, items) {
  const all = Object.entries(items).map(([id, item]) => [id, weightFor(id, item.weight, place, count, health)]);
  let roll = rng.nextDouble() * all.reduce((sum, [, w]) => sum + w, 0);
  for (const [id, w] of all) { if (roll < w) return id; roll -= w; }
  return all.filter(([, w]) => w > 0).pop()[0];
}
