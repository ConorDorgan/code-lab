// Another person's runner, on this computer. Their own computer runs it: it sends where it is (`at`) and what it does to us.
// This draws it from those, and sends what we do to them. Nothing here changes its health, position or falling: its
// own computer does that. Online is the glue for one race: it sends our `at` and `show`, and applies what's sent to us.
import { BASE, Health, STUN } from './rules.js';
import { Effects, IMMUNE } from './rules-pickups.js';
import { RivalLook } from './rival-look.js';

const TICK = 1 / 60, DELAY = 0.1, EXTRAPOLATE = 0.25, SNAP = 8, SILENT = 5, PULL_GAP = 0.05;
const BITS = { open: 1, gone: 2, grounded: 4, frozen: 8, shielded: 16, floating: 32, boosted: 64 };
const round = n => Math.round(n * 100) / 100;
// Anything the wire would refuse is clamped first. A missing or non-number value counts as 0.
const clamp = (n, lo, hi) => Number.isFinite(n) ? Math.min(hi, Math.max(lo, n)) : 0;
const vec = (v, limit) => [clamp(v?.x, -limit, limit), clamp(v?.y, -limit, limit), clamp(v?.z, -limit, limit)].map(round);
const unvec = a => ({ x: a?.[0] || 0, y: a?.[1] || 0, z: a?.[2] || 0 });
const spin = d => ((d + Math.PI) % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI) - Math.PI; // the short way round

// Sends with no undefined fields, which the wire refuses. A refused message is reported once per type and never throws.
const warned = new Set();
export function say(room, type, fields) {
  try { room.send(type, Object.fromEntries(Object.entries(fields).filter(([, v]) => v !== undefined))); }
  catch (e) { if (!warned.has(type)) { warned.add(type); console.warn(`Online: could not send ${type}: ${e.message}`); } }
}
/** Wraps a message handler so one bad message can't stop the game. */
const careful = fn => m => { try { fn(m); } catch (e) { console.warn(`Online: could not use a ${m?.t} message: ${e.message}`); } };

/** A touch sends `touch` to the friend, whose computer decides. It's blocked here only if their shield showed in their last `at`. */
class GhostEffects extends Effects {
  constructor(ghost) { super(); this.ghost = ghost; }
  takeHit() { this.ghost.send('effect', { name: 'touch', time: 0 }); return !this.shielded; }
}

export class Ghost {
  /** play is this computer's Play; player is { id, name, colour }; stats are the runner's. */
  constructor(play, player, stats = BASE) {
    const { id, name, colour } = player;
    Object.assign(this, { world: play, id, name, stats, remote: true, pos: { x: 0, y: 0, z: 0 }, clock: 0, heard: 0, seq: -1, buffer: [], lastPull: -Infinity });
    Object.assign(this, { done: false, hidden: false, grounded: false, bits: 0, anim: 'Idle', item: null, standing: null, aiming: null, hook: null, took: undefined, penalty: 0 });
    this.motor = { stats, v: { x: 0, y: 0, z: 0 }, facing: { x: 0, z: 1 }, state: 'Normal', stun: 0, gliding: false, has: () => false };
    this.health = new Health(stats);
    this.effects = new GhostEffects(this);
    this.look = new RivalLook(play.group, { name, shirt: colour, hair: '#5b3820' });
  }

  get x() { return this.pos.x; }
  get y() { return this.pos.y; }
  get z() { return this.pos.z; }
  get v() { return this.motor.v; }
  get facing() { return this.motor.facing; }
  get gone() { return this.done || this.hidden || !!(this.bits & BITS.gone); }
  /** Can be aimed at and hit here: not immune from a hit we sent, and not silent for too long. */
  get open() { return !this.gone && !this.effects.immune && this.clock - this.heard < SILENT; }
  pickAnimation() { return this.anim || 'Idle'; }

  // ---------- What they send ----------

  /** An `at` from them. Old or repeated ones are ignored. Shields show as 2, so the bubble doesn't flicker out. */
  receive(msg) {
    if (!(msg.s > this.seq)) return;
    const o = msg.o;
    Object.assign(this, { seq: msg.s, heard: this.clock, bits: o, anim: msg.a, grounded: !!(o & BITS.grounded), item: msg.i ? { id: msg.i, uses: 1 } : null });
    this.health.current = clamp(msg.h, 0, 1) * this.health.max;
    this.effects.frozen = o & BITS.frozen ? 1 : 0;
    this.effects.shielded = o & BITS.shielded ? 2 : 0;
    this.effects.floating = o & BITS.floating ? 2 : 0;
    this.effects.boosted = o & BITS.boosted ? 2 : 0;
    this.buffer.push({ t: this.clock, p: unvec(msg.p), v: unvec(msg.v), f: msg.f });
    if (this.buffer.length > 20) this.buffer.shift();
  }

  /** They've finished. `time` is without the penalty, so the time they're placed by is time + penalty. Only the first counts. */
  finished(time, penalty = 0) {
    if (this.done) return;
    Object.assign(this, { done: true, took: time + penalty, penalty });
    this.world.race.finished(this, time + penalty);
  }

  /** They've left the race: stand still, and hide. */
  leave() {
    Object.assign(this, { hidden: true, grounded: false, standing: null });
    Object.assign(this.motor.v, { x: 0, y: 0, z: 0 });
    Object.assign(this.effects, { frozen: 0, shielded: 0, floating: 0, boosted: 0 });
  }

  // ---------- Moving ----------

  /** Starts where a respawn puts them, before anything has been heard. */
  respawn(p) {
    Object.assign(this.pos, { x: p.x, y: p.y, z: p.z });
    this.standing = p;
    this.buffer = [];
  }

  tick() {
    this.clock += TICK;
    if (this.hidden) return;
    this.pose(this.clock - DELAY);
    this.standing = this.grounded ? this.platformUnder() : null;
  }

  /** Where they were at time t, between the two messages either side of it. Past the last one it goes on along the velocity for a moment. */
  pose(t) {
    const { buffer: b } = this;
    while (b.length > 1 && b[1].t <= t) b.shift();
    if (!b.length) return;
    const [a, c] = b;
    let p = a.p, v = a.v, f = a.f;
    if (c && t >= a.t) {
      const k = (t - a.t) / (c.t - a.t), far = Math.hypot(c.p.x - a.p.x, c.p.y - a.p.y, c.p.z - a.p.z) > SNAP;
      if (!far) p = { x: a.p.x + (c.p.x - a.p.x) * k, y: a.p.y + (c.p.y - a.p.y) * k, z: a.p.z + (c.p.z - a.p.z) * k };
      f = a.f + spin(c.f - a.f) * k;
    } else if (!c) {
      const ahead = Math.min(Math.max(0, t - a.t), EXTRAPOLATE);
      p = { x: a.p.x + a.v.x * ahead, y: a.p.y + a.v.y * ahead, z: a.p.z + a.v.z * ahead };
      if (ahead >= EXTRAPOLATE) v = { x: 0, y: 0, z: 0 };
    }
    Object.assign(this.pos, p);
    Object.assign(this.motor.v, v);
    this.motor.facing = { x: Math.sin(f), z: Math.cos(f) };
  }

  /** The platform under their feet, if they're on one. Crumbling tiles see friends standing on them through this. */
  platformUnder() {
    const { x, y, z } = this.pos;
    let best = null;
    for (const p of this.world.platforms) {
      if (p.gone || Math.abs(p.y - y) > 0.3 || Math.abs(x - p.x) > p.w / 2 + 0.2 || Math.abs(z - p.z) > p.l / 2 + 0.2) continue;
      if (!best || p.y > best.y) best = p;
    }
    return best;
  }

  // ---------- What we do to them: sent, not applied here ----------

  send(type, fields) { say(this.world.options.online.room, type, { to: this.id, ...fields }); }

  /** A shot, shove or banana. Sent with what Runner.hit uses when it's left out: the stun default and the hit immunity. */
  hit(knockback, damage, stun, immune = IMMUNE.hit) {
    if (!this.open) return;
    this.effects.immune = immune;
    this.send('hit', { k: vec(knockback, 200), d: clamp(damage, 0, 200), s: clamp(stun ?? STUN, 0, 10), m: clamp(immune, 0, 30) });
  }

  /** A rope. At most 20 a second, but a stop (the rope has them in) always goes, or they'd carry on past it. */
  pull(v) {
    const stop = !v.x && !v.y && !v.z;
    if (!stop && this.clock - this.lastPull < PULL_GAP - 1e-9) return;
    this.lastPull = this.clock;
    this.send('pull', { v: vec(v, 200) });
  }

  /** The swapper: where we're putting them. */
  place({ x, y, z, v }) { this.send('place', { p: vec({ x, y, z }, 20000), v: vec(v, 200) }); }

  /** One message, and they apply the freeze, their shield and their immunity. Not sent as a touch as well. */
  freeze(time) {
    this.effects.immune = time + IMMUNE.hit;
    this.send('effect', { name: 'frozen', time: clamp(time, 0, 10) });
  }

  /** The air horn knocked what they were holding out of their hands. */
  drop() { this.send('effect', { name: 'drop', time: 0 }); }

  draw(dt) {
    const { look } = this;
    if (!this.hidden) return look.draw(dt, this, this.world.stage.camera);
    look.scene.visible = look.plain.visible = look.tag.visible = false;
  }

  dispose() { this.look.dispose(); }
}

/** One race's glue: sends this player's runner and what they do to everyone, and applies what's sent to us. Give it the ghosts for everyone else. */
export class Online {
  constructor(play, room, ghosts) {
    Object.assign(this, { play, room, ticks: 0, seq: 0, ghosts: new Map(ghosts.map(g => [g.id, g])) });
    const { me } = room, ghost = m => this.ghosts.get(m.from), mine = m => m.to === me && ghost(m);
    this.off = [
      room.on('at', careful(m => ghost(m)?.receive(m))),
      room.on('hit', careful(m => mine(m) && play.hit(unvec(m.k), m.d, m.s, m.m))),
      room.on('pull', careful(m => mine(m) && play.pull(unvec(m.v)))),
      room.on('place', careful(m => mine(m) && play.effects.takeHit() && play.place({ ...unvec(m.p), v: unvec(m.v) }))),
      room.on('effect', careful(m => mine(m) && this.effect(m))),
      room.on('left', careful(m => this.ghosts.get(m.id)?.leave())),
      room.on('finish', careful(m => this.ghosts.get(m.id)?.finished(m.time, m.penalty))),
      room.on('show', careful(m => ghost(m) && this.seen(ghost(m), m))),
    ];
  }

  /** Every third tick, which is 20 a second. */
  tick() {
    if (++this.ticks % 3) return;
    const { play, room } = this, { effects, health, motor } = play;
    say(room, 'at', {
      s: ++this.seq, p: vec(play.pos, 20000), v: vec(motor.v, 500), f: round(Math.atan2(motor.facing.x, motor.facing.z)),
      a: play.playing || 'Idle', h: round(clamp(health.current / health.max, 0, 1)),
      o: (play.open ? BITS.open : 0) | (play.gone ? BITS.gone : 0) | (play.grounded ? BITS.grounded : 0) | (effects.frozen > 0 ? BITS.frozen : 0)
        | (effects.shielded > 0 || effects.covered > 0 ? BITS.shielded : 0) | (effects.floating > 0 ? BITS.floating : 0) | (effects.boosted > 0 ? BITS.boosted : 0),
      i: play.item?.id ?? null,
    });
  }

  /** Something to show the others: a pick-up, a shot, a shove, a banana. Kinds and fields are in ONLINE.md. */
  show(kind, fields = {}) { say(this.room, 'show', { kind, ...fields }); }

  /** A touch, a freeze or a drop on this computer. A shield here blocks it, as it would from anyone. */
  effect({ name, time }) {
    const { effects } = this.play;
    if (name === 'touch') { if (effects.takeHit()) effects.immune = IMMUNE.hit; }
    else if (name === 'frozen') { if (effects.takeHit()) Object.assign(effects, { frozen: time, immune: time + IMMUNE.hit }); }
    else if (name === 'drop') { if (effects.takeHit()) this.play.drop(); }
  }

  /** Who a message is about: us, one of the ghosts, or nobody. */
  who(id) { return id === this.room.me ? this.play : this.ghosts.get(id) || null; }

  /** What someone shows us. Anything unknown or missing is ignored. */
  seen(g, m) {
    const { play } = this;
    const at = a => Array.isArray(a) && a.length === 3 ? { x: a[0], y: a[1], z: a[2] } : null;
    const from = at(m.p), dir = at(m.d);
    switch (m.kind) {
      case 'use': if (from) play.pickups.seenUse(g, m.item, from, dir, this.who(m.to)); break;
      case 'banana': if (from && Number.isInteger(m.n)) play.pickups.seenBanana(g.id, m.n, from); break;
      case 'slip': if (typeof m.owner === 'string' && Number.isInteger(m.n)) play.pickups.seenSlip(m.owner, m.n); break;
      case 'shot': if (from && at(m.v)) play.shots.seenShot(g, m.w, from, at(m.v), this.who(m.to)); break;
      case 'rope': play.shots.seenRope(g, m.over === true); break;
      case 'shove': play.shots.seenShove(g); break;
    }
  }

  dispose() { this.off.forEach(off => off()); }
}
