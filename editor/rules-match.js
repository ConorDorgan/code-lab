// The match in JavaScript: upgrades, the pick 1 of 3 draft, the course for each race, scores, and what the special
// upgrades do. A copy of Match.cs, Upgrades.cs, CourseBuilder and Abilities.cs. The same seed gives the same match.
import { BASE, stats } from './rules.js';
import { Rng } from './rules-rng.js';

// ---------- Upgrades ----------

export const RARITIES = ['Common', 'Uncommon', 'Rare', 'Legendary'];
const up = (id, name, about, rarity, max, effects, ability) => ({ id, name, about, rarity: RARITIES.indexOf(rarity), max, effects, ability });

export const UPGRADES = [
  up('quick_feet', 'Quick Feet', 'Run 6% faster.', 'Common', 5, { moveSpeed: 0.06 }),
  up('spring_socks', 'Spring Socks', 'Jump 10% higher.', 'Common', 5, { jumpHeight: 0.1 }),
  up('air_legs', 'Air Legs', 'Steer 30% better in the air.', 'Common', 3, { airControl: 0.3 }),
  up('gym_membership', 'Gym Membership', 'Shove 20% harder.', 'Common', 4, { shoveForce: 0.2 }),
  up('quick_recovery', 'Quick Recovery', 'Respawn 20% faster.', 'Common', 3, { respawnTime: -0.2 }),
  up('second_breakfast', 'Second Breakfast', 'Have 25% more health.', 'Common', 3, { maxHealth: 0.25 }),
  up('iron_pants', 'Iron Pants', 'Dog bites hurt 60% less.', 'Common', 1, { biteDamage: -0.6 }),

  up('racing_shoes', 'Racing Shoes', 'Run 12% faster.', 'Uncommon', 3, { moveSpeed: 0.12 }),
  up('long_arms', 'Long Arms', 'Shove from 40% further away.', 'Uncommon', 2, { shoveRange: 0.4 }),
  up('itchy_palms', 'Itchy Palms', 'Shove recharges 25% faster.', 'Uncommon', 2, { shoveCooldown: -0.25 }),
  up('heavy_boots', 'Heavy Boots', 'Shoves push you 30% less.', 'Uncommon', 2, { shoveResist: 0.3 }),
  up('big_pockets', 'Big Pockets', 'Carry one more pick-up.', 'Uncommon', 2, { itemSlots: 1 }),
  up('fast_healer', 'Fast Healer', 'Health comes back sooner, and twice as fast.', 'Uncommon', 2, { healRate: 1 }),
  up('stiff_upper_lip', 'Stiff Upper Lip', 'Being hurt slows you half as much.', 'Uncommon', 1, { hurtSlowdown: -0.5 }),

  up('lucky_clover', 'Lucky Clover', 'A third of the time, using a pick-up is free.', 'Rare', 2, { freeUse: 0.33 }),
  up('double_jump', 'Double Jump', 'Jump once more in mid-air.', 'Rare', 2, { airJumps: 1 }),
  up('shockwave', 'Shockwave', 'Your shove hits everyone around you.', 'Rare', 1, {}, 'FullCircleShove'),
  up('umbrella', 'Umbrella', 'Hold jump while falling to glide.', 'Rare', 1, {}, 'Glide'),
  up('moon_boots', 'Moon Boots', 'Jump 35% higher.', 'Rare', 1, { jumpHeight: 0.35 }),

  up('grappling_hook', 'Grappling Hook', 'Press G to pull yourself to a ledge.', 'Legendary', 1, {}, 'GrapplingHook'),
  up('rocket_legs', 'Rocket Legs', 'Run 25% faster and jump 25% higher.', 'Legendary', 1, { moveSpeed: 0.25, jumpHeight: 0.25 }),
  up('trampoline_butt', 'Trampoline Butt', 'Bounce after long falls and launch anyone nearby.', 'Legendary', 1, {}, 'SpringLanding'),
];
export const upgrade = id => UPGRADES.find(u => u.id === id);

/** A runner's numbers after upgrades. */
export function statsFrom(upgrades) {
  const sum = s => upgrades.reduce((t, u) => t + (u.effects[s] || 0), 0), scale = s => Math.max(0.4, 1 + sum(s));
  const times = s => BASE[s] * scale(s);
  return stats({
    moveSpeed: times('moveSpeed'), jumpHeight: times('jumpHeight'), airAcceleration: BASE.airAcceleration * scale('airControl'), airJumps: sum('airJumps'),
    shoveForce: times('shoveForce'), shoveRange: times('shoveRange'), shoveCooldown: times('shoveCooldown'), shoveResist: Math.min(0.8, sum('shoveResist')),
    respawnTime: times('respawnTime'), itemSlots: 1 + sum('itemSlots'),
    maxHealth: times('maxHealth'), healRate: scale('healRate'), hurtSlowdown: scale('hurtSlowdown'), biteDamage: scale('biteDamage'), freeUse: Math.min(0.8, sum('freeUse')),
    abilities: [...new Set(upgrades.flatMap(u => u.ability || []))],
  });
}

/** Rolled each time a pick-up is used. True means it isn't used up. */
export const useIsFree = (rng, s) => s.freeUse > 0 && rng.nextDouble() < s.freeUse;

// ---------- The draft ----------

const FIRST_ODDS = [70, 25, 5, 0], LAST_ODDS = [20, 35, 30, 15], RIVAL_TASTE = [1, 2, 4, 6], OFFER = 3;
export const oddsFor = (place, count) => FIRST_ODDS.map((first, i) => first + (LAST_ODDS[i] - first) * (count <= 1 ? 0 : (place - 1) / (count - 1)));

export function rollOffer(rng, place, count, owned) {
  const available = UPGRADES.filter(u => owned.filter(o => o === u).length < u.max), odds = oddsFor(place, count), offer = [];
  while (offer.length < OFFER && available.length) {
    const weights = odds.map((w, i) => available.some(u => u.rarity === i) ? w : 0), total = weights.reduce((a, b) => a + b, 0);
    let pool = available;
    if (total > 0) {
      let roll = rng.nextDouble() * total, rarity = weights.findLastIndex(w => w > 0);
      for (let i = 0; i < weights.length; i++) { if (roll < weights[i]) { rarity = i; break; } roll -= weights[i]; }
      pool = available.filter(u => u.rarity === rarity);
    }
    const pick = pool[rng.nextInt(pool.length)];
    offer.push(pick);
    available.splice(available.indexOf(pick), 1);
  }
  return offer;
}

/** Which of its offer a computer rival takes. */
export function chooseFor(rng, offer) {
  let roll = rng.nextDouble() * offer.reduce((t, u) => t + RIVAL_TASTE[u.rarity], 0);
  for (let i = 0; i < offer.length; i++) { if (roll < RIVAL_TASTE[offer[i].rarity]) return i; roll -= RIVAL_TASTE[offer[i].rarity]; }
  return offer.length - 1;
}

// ---------- The course ----------

const SECTIONS = 4;
/** The sections for a race, easier ones first. Later races use harder ones. */
export function buildCourse(seed, race, races, library) {
  const rng = new Rng(seed), pool = [...library], picked = [], target = 1 + 2 * (races <= 1 ? 0 : (race - 1) / (races - 1));
  while (picked.length < SECTIONS && pool.length) {
    const weights = pool.map(s => 1 / (0.25 + (s.difficulty - target) ** 2));
    let roll = rng.nextDouble() * weights.reduce((a, b) => a + b, 0), i = 0;
    while (i < pool.length - 1 && roll >= weights[i]) roll -= weights[i++];
    picked.push(...pool.splice(i, 1));
  }
  return picked.sort((a, b) => a.difficulty - b.difficulty);
}

// ---------- The match ----------

const POINTS = [10, 8, 6, 5, 4, 3, 2, 2], UNFINISHED = 1;
export const RACES = 6, OVERTIME = 30, DRAFT_TIME = 20;

/** race, draft, repeat, then a winner. phase is 'ReadyToRace', 'Racing', 'Drafting' or 'Finished'. */
export class Match {
  constructor(ids, seed, library, races = RACES) {
    if (ids.length < 1 || ids.length > 8 || new Set(ids).size !== ids.length) throw new Error('A match needs 1 to 8 different players.');
    this.players = ids.map(id => ({ id, points: 0, wins: 0, lastPlace: 0, lastPoints: 0, lastMove: 0, time: null, penalty: 0, upgrades: [], offer: null }));
    Object.assign(this, { races, library, rng: new Rng(seed), race: 1, phase: 'ReadyToRace', course: null, finished: new Map(), firstOver: null });
  }

  get isFinal() { return this.race === this.races; }
  /** When the race ends on the race clock, or null until someone finishes. */
  get endsAt() { return this.firstOver === null ? null : this.firstOver + OVERTIME; }
  need(phase) { if (this.phase !== phase) throw new Error(`Needs phase ${phase}, but the match is in ${this.phase}.`); }
  player(id) { return this.players.find(p => p.id === id) || (() => { throw new Error(`No player "${id}".`); })(); }

  startRace() {
    this.need('ReadyToRace');
    this.course = buildCourse(this.rng.nextULong(), this.race, this.races, this.library);
    this.finished.clear();
    this.firstOver = null;
    for (const p of this.players) p.penalty = 0;
    this.phase = 'Racing';
    return this.course;
  }

  /** Someone crossed the line. Only their first time counts, and not if it's too late. penalty is what the storm added: it counts for places, not for the time left. */
  finish(id, time, penalty = 0) {
    this.need('Racing');
    const p = this.player(id);
    if (this.finished.has(id) || (this.endsAt !== null && time > this.endsAt)) return;
    this.firstOver ??= time;
    p.penalty = penalty;
    this.finished.set(id, time + penalty);
  }

  isRaceOver(time) { return this.phase === 'Racing' && ((this.endsAt !== null && time >= this.endsAt) || this.players.every(p => this.finished.has(p.id))); }

  /** Scores the race. progress(id) is how far along those who didn't finish got. */
  endRace(progress) {
    this.need('Racing');
    const before = this.standings(), time = p => this.finished.get(p.id) ?? Infinity;
    const ranked = this.players.map(p => ({ p, far: progress(p.id) })).sort((a, b) => (time(a.p) === time(b.p) ? 0 : time(a.p) - time(b.p)) || b.far - a.far);
    ranked.forEach(({ p }, i) => {
      const done = this.finished.has(p.id);
      p.time = done ? time(p) : null;
      p.lastPlace = i + 1;
      if (!i && done) p.wins++;
      p.lastPoints = (done ? POINTS[i] : UNFINISHED) * (this.isFinal ? 2 : 1);
      p.points += p.lastPoints;
    });
    const after = this.standings();
    for (const p of this.players) p.lastMove = this.race === 1 ? 0 : before.indexOf(p) - after.indexOf(p);
    if (this.isFinal) { this.phase = 'Finished'; return; }
    this.phase = 'Drafting';
    for (const p of this.players) p.offer = rollOffer(this.rng, p.lastPlace, this.players.length, p.upgrades);
    this.advance();
  }

  pick(id, index) {
    this.need('Drafting');
    const p = this.player(id);
    if (!p.offer) throw new Error(`"${id}" has already picked.`);
    if (!p.offer[index]) throw new Error('No such upgrade.');
    p.upgrades.push(p.offer[index]);
    p.offer = null;
    this.advance();
  }

  pickForRival(id) { this.pick(id, chooseFor(this.rng, this.player(id).offer)); }

  /** When the draft timer runs out: picks at random for anyone still deciding. */
  pickForStragglers() {
    this.need('Drafting');
    for (const p of this.players.filter(p => p.offer)) this.pick(p.id, this.rng.nextInt(p.offer.length));
  }

  /** Best first. Ties go to most race wins, then the better place in the last race. */
  standings() { return [...this.players].sort((a, b) => b.points - a.points || b.wins - a.wins || a.lastPlace - b.lastPlace); }

  advance() {
    for (const p of this.players) if (p.offer && !p.offer.length) p.offer = null;
    if (this.players.some(p => p.offer)) return;
    this.race++;
    this.phase = 'ReadyToRace';
  }
}

// ---------- What the special upgrades do. Gliding, bouncing and being reeled in are in Motor ----------

export const LAUNCH = { radius: 4, height: 2, up: 11, out: 5 };
/** Everyone thrown by a bounce: [{ target, knockback }]. A target has x, y, z, open and maybe stats. */
export function launch(from, others) {
  return others.flatMap(target => {
    const x = target.x - from.x, z = target.z - from.z, distance = Math.hypot(x, z);
    if (!target.open || Math.abs(target.y - from.y) > LAUNCH.height || distance > LAUNCH.radius) return [];
    const away = distance < 1e-3 ? from.facing || { x: 0, z: 1 } : { x: x / distance, z: z / distance }, share = 1 - (target.stats?.shoveResist || 0);
    return [{ target, knockback: { x: away.x * LAUNCH.out * share, y: LAUNCH.up * share, z: away.z * LAUNCH.out * share } }];
  });
}

export const HOOK = { range: 22, minRange: 4, maxRise: 9, maxDrop: 5, cooldown: 10, short: 0.6, above: 0.1, chest: 0.9 };
const TURNS = [0, 4, -4, 8, -8, 12, -12];

/** Where the hook pulls to: { index, x, y, z }, the near edge of the furthest platform in reach, or null. look is { x, z }. */
export function findHook(feet, look, platforms, isClear) {
  const ahead = Math.atan2(look.x, look.z), chest = p => ({ x: p.x, y: p.y + HOOK.chest, z: p.z });
  for (const turn of TURNS) {
    const x = Math.sin(ahead + turn * Math.PI / 180), z = Math.cos(ahead + turn * Math.PI / 180);
    let best = null, furthest = 0;
    platforms.forEach((p, index) => {
      const rise = p.y - feet.y;
      if (p.kind === 'wall' || p.gone || rise > HOOK.maxRise || rise < -HOOK.maxDrop) return;
      const edge = enter(p, feet, x, z);
      if (edge < HOOK.minRange || edge > HOOK.range || edge < furthest) return;
      const point = { x: feet.x + x * (edge - HOOK.short), y: p.y + HOOK.above, z: feet.z + z * (edge - HOOK.short) };
      if (!isClear(chest(feet), chest(point))) return;
      furthest = edge;
      best = { index, ...point };
    });
    if (best) return best;
  }
  return null;
}

/** How far along a level line the platform starts, or -1 if it misses or starts inside. */
function enter(p, from, x, z) {
  let near = -Infinity, far = Infinity;
  for (const [way, offset, half] of [[x, p.x - from.x, p.w / 2], [z, p.z - from.z, p.l / 2]]) {
    if (Math.abs(way) < 1e-6) { if (Math.abs(offset) > half) return -1; continue; }
    const a = (offset - half) / way, b = (offset + half) / way;
    near = Math.max(near, Math.min(a, b));
    far = Math.min(far, Math.max(a, b));
  }
  return near <= far && near > 0 ? near : -1;
}
