// The goblin who trips people up: a copy of Goblin.cs. test.mjs checks it does exactly the same.
import { Rng } from './rules-rng.js';

export const GOBLIN = {
  quiet: 8, visits: 50, visitsPerRace: 3, fewestVisits: 35, leaderShare: 3, patience: 6, eagerness: 1.2, rest: 10, grace: 3, most: 3,
  warning: 0.7, popUpTime: 0.35, strike: 0.7, early: 0.12, reach: 1, jumpOver: 0.5, damage: 5, slowEnough: 4, topSpeed: 13,
  runout: 4, sideRoom: 1.2, sideRun: 4.5, popUpSide: 2, fromStart: 20, fromFinish: 25, apart: 6, markRoom: 2, stormRoom: 6,
  laughTime: 3, runToLaugh: 0.55, sulkTime: 1.4, hurtTime: 2, squealTime: 0.47, vanishTime: 0.47, laughSide: 1.5, laughAhead: [5.2, 4.2, 3.2],
  dropChance: 0.35, dropTime: 15, dropReach: 1.2,
};
const G = GOBLIN, square = v => v * v;
const covers = (p, x, z, grow) => Math.abs(x - p.x) <= p.w / 2 + grow && Math.abs(z - p.z) <= p.l / 2 + grow;

/** Solid ground, with nothing that moves, crumbles, blows or bites there and nothing to run into. */
export function solidAt(ground, y, x, z) {
  let solid = false;
  for (const p of ground) {
    const up = p.y - y;
    if (p.kind === 'wall') {
      if (up > 0.3 && up - p.h < 2 && covers(p, x, z, 0.4)) return false;
    } else if (up > 0.3 ? up < 4 && covers(p, x, z, 0.4) : up >= -0.3 && p.kind !== 'solid' && covers(p, x, z, 0.4)) return false;
    else if (up <= 0.3 && up >= -0.3 && covers(p, x, z, 0)) solid = true;
  }
  return solid;
}

function clear(ground, y, ax, az, bx, bz) {
  const steps = 24;
  for (let i = 0; i <= steps; i++) if (!solidAt(ground, y, ax + (bx - ax) * i / steps, az + (bz - az) * i / steps)) return false;
  return true;
}

function level(ground, y, x, z) {
  let best = y - 1;
  for (const p of ground) if (p.kind === 'solid' && covers(p, x, z, 0) && Math.abs(p.y - y) <= 0.3) best = Math.max(best, p.y);
  return best < y - 0.5 ? y : best;
}

const enter = (g, state) => Object.assign(g, { state, time: 0, moveStart: 0, moveEnd: 0 });
export const isMoving = g => g.time >= g.moveStart && g.time < g.moveEnd;
/** Can he be aimed at and hit? */
export const isOpen = g => g.state !== 'Squeal' && g.state !== 'Vanish';

function face(g, x, z) {
  const length = Math.sqrt(x * x + z * z);
  if (length < 0.01) return;
  g.fx = x / length;
  g.fz = z / length;
}

export class GoblinRules {
  /** race counts from 1. start and finish are the middles (z) of the first and last platforms. */
  constructor(seed, race, start, finish) {
    Object.assign(this, { rng: new Rng(seed), start, finish, tracks: [], goblins: [], drops: [], searches: [], time: 0, next: 0 });
    this.every = Math.max(G.fewestVisits, G.visits - G.visitsPerRace * (Math.max(1, race) - 1));
    this.wait = this.rng.nextDouble();
  }

  /** runners: [{ id, x, y, z, grounded, open, shielded, bystander }]. Returns [{ kind, goblin, id }], with the kinds in GoblinEventKind.
   * marks are RaceEvents.marks, and storm is how far along the storm is. */
  tick(dt, runners, ground, marks = [], storm = -Infinity) {
    Object.assign(this, { marks, storm });
    const events = [];
    this.time += dt;
    this.watch(dt, runners);
    for (const g of this.goblins) this.move(g, dt, ground, events);
    this.goblins = this.goblins.filter(g => g.state !== 'Vanish' || g.time < G.vanishTime);
    this.collect(dt, events);
    if (this.time >= G.quiet) this.hunt(dt, ground, events);
    return events;
  }

  hit(g) {
    if (!isOpen(g)) return false;
    enter(g, 'Squeal');
    if (this.rng.nextDouble() < G.dropChance) this.drops.push({ x: g.x, y: g.y, z: g.z, timeLeft: G.dropTime });
    return true;
  }

  watch(dt, runners) {
    for (const t of this.tracks) { t.seen = false; t.visited = Math.max(0, t.visited - dt); }
    for (const { id, x, y, z, grounded, open, shielded, bystander } of runners) {
      let t = this.tracks.find(k => k.id === id);
      const isNew = !t;
      if (isNew) this.tracks.push(t = { id, x, y, z, vx: 0, vz: 0, age: 0, visited: 0 });
      const dx = x - t.x, dy = y - t.y, dz = z - t.z, jumped = isNew || dx * dx + dy * dy + dz * dz > 1; // it respawned, so that wasn't running
      t.vx = jumped ? 0 : t.vx + (dx / dt - t.vx) * 0.2;
      t.vz = jumped ? 0 : t.vz + (dz / dt - t.vz) * 0.2;
      t.age = jumped ? 0 : t.age + dt;
      Object.assign(t, { x, y, z, grounded: !!grounded, open: !!open, shielded: !!shielded, bystander: !!bystander, seen: true });
    }
    this.tracks = this.tracks.filter(t => t.seen);
  }

  hunt(dt, ground, events) {
    const racers = this.tracks.filter(t => !t.bystander).length;
    if (!racers) return;
    this.wait -= dt * racers / this.every;
    if (this.wait <= 0 && this.searches.length < G.most) {
      this.wait = 0.2 + 1.6 * this.rng.nextDouble();
      this.searches.push({ prey: null, patience: 0 });
    }
    for (const s of [...this.searches]) {
      if (this.goblins.length >= G.most) break;
      let prey = s.prey === null ? null : this.tracks.find(t => t.id === s.prey);
      if (!prey || prey.bystander || (s.patience -= dt) <= 0) {
        s.patience = G.patience;
        s.prey = null;
        prey = this.pick();
        s.prey = prey ? prey.id : null;
      }
      if (prey && this.appear(prey, dt, ground, events)) this.searches.splice(this.searches.indexOf(s), 1);
    }
  }

  /** Leaders more often than stragglers, and nobody he's already after. */
  pick() {
    const racers = this.tracks.filter(t => !t.bystander && t.visited <= 0 && !this.searches.some(s => s.prey === t.id));
    if (!racers.length) return null;
    const weights = racers.map(t => 1 + (racers.length > 1 ? (G.leaderShare - 1) * racers.filter(o => o.z < t.z).length / (racers.length - 1) : 0));
    let roll = this.rng.nextDouble() * weights.reduce((a, b) => a + b, 0), i = 0;
    while (i < racers.length - 1 && roll >= weights[i]) roll -= weights[i++];
    return racers[i];
  }

  appear(t, dt, ground, events) {
    const speed = Math.sqrt(t.vx * t.vx + t.vz * t.vz), { y } = t;
    if (!t.open || !t.grounded || t.age < G.grace || t.visited > 0 || speed < G.slowEnough || speed > G.topSpeed) return false;
    const wx = t.vx / speed, wz = t.vz / speed, lead = speed * (G.warning + G.early) + G.reach, x = t.x + wx * lead, z = t.z + wz * lead;
    if (z < this.start + G.fromStart || z > this.finish - G.fromFinish || t.z < this.storm + G.stormRoom) return false;
    if (this.marked(x, z) || this.marked(x + wx * G.runout, z + wz * G.runout)) return false;
    if (this.goblins.some(g => square(g.x - x) + square(g.z - z) < G.apart * G.apart)) return false;
    if (!clear(ground, y, t.x, t.z, x + wx * G.runout, z + wz * G.runout)) return false;
    if (!clear(ground, y, x - wz * G.sideRoom, z + wx * G.sideRoom, x + wz * G.sideRoom, z - wx * G.sideRoom)) return false;
    if (this.rng.nextDouble() >= dt * G.eagerness) return false;

    const goblin = {
      id: this.next++, state: 'Appear', time: 0, moveStart: 0, moveEnd: 0, fromSide: false, x, y: level(ground, y, x, z), z, fx: -wx, fz: -wz, wayX: wx, wayZ: wz,
      fromX: x, fromZ: z, toX: x, toZ: z, victim: t.id, mood: this.rng.nextInt(12),
    };
    goblin.fromSide = this.rng.nextDouble() < 0.5;
    const hand = this.rng.nextDouble() < 0.5 ? -1 : 1;
    // Comes in from whichever side there's room, or pops up right there if there's none.
    if (!(goblin.fromSide && this.comeFrom(goblin, G.sideRun, hand, ground))) {
      goblin.fromSide = false;
      this.comeFrom(goblin, G.popUpSide, hand, ground);
    }
    t.visited = G.rest;
    this.goblins.push(goblin);
    events.push({ kind: 'Appeared', goblin, id: t.id });
    return true;
  }

  marked(x, z) {
    return this.marks.some(m => square(m.x - x) + square(m.z - z) < square(m.radius + G.markRoom));
  }

  comeFrom(g, away, hand, ground) {
    for (let i = 0; i < 2; i++, hand = -hand) {
      const x = g.toX - g.wayZ * away * hand, z = g.toZ + g.wayX * away * hand;
      if (this.marked(x, z) || !clear(ground, g.y, g.toX, g.toZ, x, z)) continue;
      Object.assign(g, { x, z, fromX: x, fromZ: z, moveStart: g.fromSide ? 0 : G.popUpTime, moveEnd: G.warning });
      return true;
    }
    return false;
  }

  move(g, dt, ground, events) {
    g.time += dt;
    const victim = this.tracks.find(t => t.id === g.victim), over = (time, next) => { if (g.time >= time) enter(g, next); };
    if (g.moveEnd > 0 && g.time >= g.moveStart) {
      const k = Math.min(1, (g.time - g.moveStart) / (g.moveEnd - g.moveStart));
      g.x = g.fromX + (g.toX - g.fromX) * k;
      g.z = g.fromZ + (g.toZ - g.fromZ) * k;
      if (k < 1) face(g, g.toX - g.fromX, g.toZ - g.fromZ);
    }
    if (!isMoving(g) && victim && isOpen(g) && g.state !== 'FallOver') face(g, victim.x - g.x, victim.z - g.z);
    if (g.state === 'Appear') over(G.warning, 'Trip');
    else if (g.state === 'Trip') this.trip(g, victim, ground, events);
    else if (g.state === 'Laugh') over(G.laughTime, 'Vanish');
    else if (g.state === 'HurtFoot') over(G.hurtTime, 'Vanish');
    else if (g.state === 'ShakeFist' || g.state === 'FallOver') over(G.sulkTime, 'Vanish');
    else if (g.state === 'Squeal' && g.time >= G.squealTime) { enter(g, 'Vanish'); g.time = G.vanishTime; }
  }

  trip(g, victim, ground, events) {
    for (const t of this.tracks) {
      if (!t.open || t.age < G.grace || Math.abs(t.y - g.y) >= G.jumpOver || square(t.x - g.x) + square(t.z - g.z) >= G.reach * G.reach) continue;
      g.victim = t.id;
      events.push({ kind: t.shielded ? 'Blocked' : 'Tripped', goblin: g, id: t.id });
      enter(g, t.shielded ? 'HurtFoot' : 'Laugh');
      if (!t.shielded) this.goAndLaugh(g, t, ground);
      return;
    }
    const past = !victim || (victim.x - g.x) * g.wayX + (victim.z - g.z) * g.wayZ > G.reach;
    if (g.time < G.strike && !past) return;
    events.push({ kind: 'Dodged', goblin: g, id: g.victim });
    enter(g, this.rng.nextDouble() < 0.5 ? 'ShakeFist' : 'FallOver');
  }

  /** Scurries round in front of them, a little to one side, so they get a good view of it. */
  goAndLaugh(g, t, ground) {
    let side = this.rng.nextDouble() < 0.5 ? -G.laughSide : G.laughSide;
    for (const ahead of G.laughAhead) for (let i = 0; i < 2; i++, side = -side) {
      const x = t.x + g.wayX * ahead - g.wayZ * side, z = t.z + g.wayZ * ahead + g.wayX * side;
      if (!clear(ground, g.y, g.x, g.z, x, z) || !solidAt(ground, g.y, x + g.wayX, z + g.wayZ)) continue;
      Object.assign(g, { fromX: g.x, fromZ: g.z, toX: x, toZ: z, moveEnd: G.runToLaugh });
      return;
    }
  }

  collect(dt, events) {
    for (const d of this.drops) {
      d.timeLeft -= dt;
      const taker = this.tracks.find(t => !t.bystander && Math.abs(t.y - d.y) < 1 && square(t.x - d.x) + square(t.z - d.z) < G.dropReach * G.dropReach);
      if (d.timeLeft <= 0 || !taker) continue;
      d.timeLeft = 0;
      events.push({ kind: 'Collected', goblin: null, id: taker.id });
    }
    this.drops = this.drops.filter(d => d.timeLeft > 0);
  }
}
