// A copy of core/Runtime/Storm.cs and Events.cs. Both sides only use + - * / and square roots on doubles,
// so they match exactly. test.mjs checks them against events-recording.txt.
import { HEALTH } from './rules.js';
import { Rng } from './rules-rng.js';

export const STORM = { startDelay: 8, startBehind: 35, speed: 5.2, speedPerRace: 0.12, tooClose: 4, headStart: 22, carryPenalty: 5, edgeDamage: 8, deepDamage: 1.5, mostDamage: 40 };

export class Storm {
  /** checkpoints: the middle (z) of each one, the start and the finish included. race counts from 1. */
  constructor(checkpoints, race = 1) {
    this.speed = STORM.speed + STORM.speedPerRace * (Math.max(1, race) - 1);
    this.checkpoints = [...checkpoints].sort((a, b) => a - b);
    this.start = this.checkpoints[0] - STORM.startBehind;
    this.stop = Math.max(this.start, this.checkpoints[this.checkpoints.length - 2] - STORM.headStart);
  }

  front(time) { return Math.min(this.stop, this.start + this.speed * Math.max(0, time - STORM.startDelay)); }

  /** Health lost a second. */
  damageRate(z, time) {
    const depth = this.front(time) - z;
    return depth <= 0 ? 0 : Math.min(STORM.mostDamage, STORM.edgeDamage + STORM.deepDamage * depth);
  }

  /** The z of the checkpoint to respawn at. Once the storm is on top of it, that's the first with a head start. */
  respawnAt(reached, time) {
    const front = this.front(time), safe = front + STORM.headStart, usable = this.checkpoints.slice(0, -1);
    if (reached >= front + STORM.tooClose) return reached;
    return usable.find(z => z >= safe && z >= reached) ?? Math.max(reached, usable[usable.length - 1]);
  }
}

export const EVENTS = {
  firstRest: 12, rest: 9, restPerRace: 0.7, grace: 2.5, lightningWarning: 1.25, lightningRadius: 3, radiusShare: 0.3, lightningGap: 1, between: 2.5,
  meteorWarning: 1.15, meteorRadius: 1.9, meteorGap: 0.4, meteorSpread: 6, meteorDamage: 25, meteorHeight: 2.5, meteorPush: 7, meteorLift: 5, meteorSafe: 1,
  gustWarning: 1.6, gustTime: 3.5, gustGround: 1.5, gustAir: 3.5, moonWarning: 1.2, moonTime: 8, moonGravity: 0.45, butterWarning: 1.2, butterTime: 7, butterTraction: 0.3,
  reach: 10, topSpeed: 12,
};
export const EVENT_KINDS = ['Lightning', 'Meteors', 'Gust', 'MoonGravity', 'ButterRain'];
const BAG = ['Lightning', 'Lightning', 'Meteors', 'Meteors', 'Gust', 'Gust', 'MoonGravity', 'ButterRain'];
const E = EVENTS;

export class RaceEvents {
  constructor(seed, race, scheduled = true) {
    Object.assign(this, { rng: new Rng(seed), race: Math.max(1, race), scheduled, bag: [], tracks: [], marks: [], current: null, time: 0, warning: 0, duration: 0, shot: 0, shots: 0, wind: 1 });
    this.rest = E.firstRest * (0.7 + 0.6 * this.rng.nextDouble());
  }

  biting(kind) { return this.current === kind && this.time >= this.warning; }
  get gravityFactor() { return this.biting('MoonGravity') ? E.moonGravity : 1; }
  get traction() { return this.biting('ButterRain') ? E.butterTraction : 1; }
  windPush(grounded, holdingOn) { return holdingOn || !this.biting('Gust') ? 0 : this.wind * (grounded ? E.gustGround : E.gustAir); }

  trigger(kind) {
    this.aim = new Rng(Math.floor(this.rng.nextDouble() * 2 ** 53));
    this.rest = Math.max(3, E.rest - E.restPerRace * (this.race - 1)) * (0.7 + 0.6 * this.rng.nextDouble());
    Object.assign(this, { current: kind, time: 0, shot: 0, shots: 0 });
    this.wind = this.aim.nextDouble() < 0.5 ? -1 : 1;
    const volley = (shots, gap, warning) => Object.assign(this, { shots, gap, warning, duration: (shots - 1) * gap + warning + 0.5 });
    const lasting = (warning, time) => Object.assign(this, { warning, duration: warning + time });
    if (kind === 'Lightning') volley(1 + Math.floor(this.race / 6), E.lightningGap, E.lightningWarning);
    else if (kind === 'Meteors') volley(7 + Math.floor(this.race / 2), E.meteorGap, E.meteorWarning);
    else if (kind === 'Gust') lasting(E.gustWarning, E.gustTime);
    else if (kind === 'MoonGravity') lasting(E.moonWarning, E.moonTime);
    else lasting(E.butterWarning, E.butterTime);
  }

  next() {
    if (!this.bag.length) this.bag.push(...BAG);
    return this.bag.splice(this.rng.nextInt(this.bag.length), 1)[0];
  }

  /** runners: [{ id, x, y, z, bystander }], where id can be anything. ground: platforms. Returns { marked, landed, hits: [{ id, kind, damage, knockback }] }. */
  tick(dt, runners, ground) {
    const tick = { marked: [], landed: [], hits: [] };
    this.watch(dt, runners);
    this.land(dt, tick);
    if (this.current) {
      this.time += dt;
      if (this.time >= this.duration) this.current = null;
    } else if (this.scheduled && (this.rest -= dt) <= 0) this.trigger(this.next());
    if (!this.current) return tick;
    for (; this.shot < this.shots && this.time >= this.shot * this.gap; this.shot++)
      for (const t of this.tracks) if (!t.bystander && t.age >= E.grace) this.aimAt(t, ground, tick);
    return tick;
  }

  watch(dt, runners) {
    for (const t of this.tracks) { t.seen = false; t.safe = Math.max(0, t.safe - dt); }
    for (const { id, x, y, z, bystander } of runners) {
      let t = this.tracks.find(k => k.id === id);
      const isNew = !t;
      if (isNew) this.tracks.push(t = { id, x, y, z, safe: 0 });
      const dx = x - t.x, dy = y - t.y, dz = z - t.z, jumped = dx * dx + dy * dy + dz * dz > 1; // it respawned, so that wasn't running
      const speed = Math.sqrt(dx * dx + dz * dz) / dt, most = speed > E.topSpeed ? E.topSpeed / speed : 1;
      Object.assign(t, { x, y, z, vx: jumped ? 0 : dx / dt * most, vz: jumped ? 0 : dz / dt * most, age: jumped || isNew ? 0 : t.age + dt, bystander: !!bystander, seen: true });
    }
    this.tracks = this.tracks.filter(t => t.seen);
  }

  aimAt(t, ground, tick) {
    const lightning = this.current === 'Lightning', spread = lightning || this.shot % 3 === 0 ? 1 : E.meteorSpread;
    const x = t.x + t.vx * this.warning + (this.aim.nextDouble() * 2 - 1) * spread;
    const z = t.z + t.vz * this.warning + (this.aim.nextDouble() * 2 - 1) * spread;
    let best = E.reach * E.reach, found = null;
    for (const p of ground) {
      if (p.kind === 'wall') continue;
      const px = Math.min(p.x + p.w / 2, Math.max(p.x - p.w / 2, x)), pz = Math.min(p.z + p.l / 2, Math.max(p.z - p.l / 2, z));
      const far = (px - x) * (px - x) + (pz - z) * (pz - z);
      // Of the platforms under it, the highest that isn't well overhead.
      if (p.y > t.y + 4 || far > best || (found && far === best && p.y <= found.y)) continue;
      best = far;
      found = { kind: this.current, x: px, y: p.y, z: pz, radius: lightning ? Math.min(E.lightningRadius, E.radiusShare * Math.min(p.w, p.l)) : E.meteorRadius, timeLeft: this.warning };
    }
    if (!found) return;
    for (const m of this.marks) {
      const dx = m.x - found.x, dz = m.z - found.z, room = m.radius + (lightning ? found.radius + E.between : 0);
      if (dx * dx + dz * dz < room * room) return;
    }
    this.marks.push(found);
    tick.marked.push(found);
  }

  land(dt, tick) {
    for (const m of this.marks) {
      m.timeLeft -= dt;
      if (m.timeLeft > 0) continue;
      tick.landed.push(m);
      for (const t of this.tracks) this.strike(m, t, tick);
    }
    this.marks = this.marks.filter(m => m.timeLeft > 0);
  }

  strike(m, t, tick) {
    const x = t.x - m.x, z = t.z - m.z, distance = Math.sqrt(x * x + z * z), lightning = m.kind === 'Lightning';
    // Jumping doesn't save you from lightning.
    if (distance > m.radius || t.age < E.grace || t.y < m.y - 1.5 || (!lightning && (t.safe > 0 || t.y > m.y + E.meteorHeight))) return;
    t.safe = E.meteorSafe;
    const push = lightning || distance < 1e-6 ? 0 : E.meteorPush / distance;
    tick.hits.push({ id: t.id, kind: m.kind, damage: lightning ? HEALTH.max : E.meteorDamage, knockback: { x: x * push, y: E.meteorLift, z: z * push } });
  }
}
