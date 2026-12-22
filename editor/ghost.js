// Another person's runner, on this computer. Their own computer runs it: it sends where it is (`at`) and what it does to us.
// This draws it from those, and sends what we do to them. Nothing here changes its health, position or falling: its
// own computer does that. Online is the glue for one race: it sends our `at` and applies what's sent to us.
import { Health } from './rules.js';
import { Effects, IMMUNE } from './rules-pickups.js';
import { RivalLook } from './rival-look.js';

const TICK = 1 / 60, DELAY = 0.1, EXTRAPOLATE = 0.25, SNAP = 8, SILENT = 5, PULL_GAP = 0.05;
const BITS = { open: 1, gone: 2, grounded: 4, frozen: 8, shielded: 16 };
const round = n => Math.round(n * 100) / 100;
const vec = v => [v?.x || 0, v?.y || 0, v?.z || 0].map(round);
const unvec = a => ({ x: a?.[0] || 0, y: a?.[1] || 0, z: a?.[2] || 0 });
const spin = d => ((d + Math.PI) % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI) - Math.PI; // the short way round

/** A touch sends `touch` to the friend, whose computer decides. It's blocked here only if their shield showed in their last `at`. */
class GhostEffects extends Effects {
  constructor(ghost) { super(); this.ghost = ghost; }
  takeHit() { this.ghost.send('effect', { name: 'touch' }); return !this.shielded; }
}

export class Ghost {
  /** play is this computer's Play; player is { id, name, colour }; stats are the runner's. */
  constructor(play, player, stats) {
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

  /** An `at` from them. Old or repeated ones are ignored. */
  receive(msg) {
    if (!(msg.s > this.seq)) return;
    Object.assign(this, { seq: msg.s, heard: this.clock, bits: msg.o, anim: msg.a, grounded: !!(msg.o & BITS.grounded), item: msg.i ? { id: msg.i, uses: 1 } : null });
    this.health.current = msg.h * this.health.max;
    this.effects.frozen = msg.o & BITS.frozen ? 1 : 0;
    this.effects.shielded = msg.o & BITS.shielded ? 1 : 0;
    this.buffer.push({ t: this.clock, p: unvec(msg.p), v: unvec(msg.v), f: msg.f });
    if (this.buffer.length > 20) this.buffer.shift();
  }

  /** They've finished. Only the first one counts. */
  finished(time, penalty = 0) {
    if (this.done) return;
    Object.assign(this, { done: true, took: time, penalty });
    this.world.race.finished(this, time);
  }

  /** They've left the race: stand still, and hide. */
  leave() {
    Object.assign(this, { hidden: true, grounded: false, standing: null });
    Object.assign(this.motor.v, { x: 0, y: 0, z: 0 });
    Object.assign(this.effects, { frozen: 0, shielded: 0 });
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

  send(type, fields) { this.world.options.online.room.send(type, { to: this.id, ...fields }); }

  /** A shot, shove or banana. Not sent twice: they're not open for its immunity. */
  hit(knockback, damage, stun, immune = IMMUNE.hit) {
    if (!this.open) return;
    this.effects.immune = immune;
    this.send('hit', { k: vec(knockback), d: damage, s: stun, m: immune });
  }

  /** A rope. At most 20 a second, but a stop (the rope has them in) always goes, or they'd carry on past it. */
  pull(v) {
    const stop = !v.x && !v.y && !v.z;
    if (!stop && this.clock - this.lastPull < PULL_GAP - 1e-9) return;
    this.lastPull = this.clock;
    this.send('pull', { v: vec(v) });
  }

  /** The swapper: where we're putting them. */
  place({ x, y, z, v }) { this.send('place', { p: vec({ x, y, z }), v: vec(v) }); }

  freeze(time) { this.send('effect', { name: 'frozen', time }); }

  /** The air horn knocked what they were holding out of their hands. */
  drop() { this.send('effect', { name: 'drop' }); }

  draw(dt) {
    const { look } = this;
    if (!this.hidden) return look.draw(dt, this, this.world.stage.camera);
    look.scene.visible = look.plain.visible = look.tag.visible = false;
  }

  dispose() { this.look.dispose(); }
}

/** One race's glue: sends this player's runner to everyone, and applies what's sent to us. Give it the ghosts for everyone else. */
export class Online {
  constructor(play, room, ghosts) {
    Object.assign(this, { play, room, ticks: 0, seq: 0, ghosts: new Map(ghosts.map(g => [g.id, g])) });
    const { me } = room, ghost = m => this.ghosts.get(m.from), mine = m => m.to === me && ghost(m);
    this.off = [
      room.on('at', m => ghost(m)?.receive(m)),
      room.on('hit', m => mine(m) && play.hit(unvec(m.k), m.d, m.s, m.m)),
      room.on('pull', m => mine(m) && play.pull(unvec(m.v))),
      room.on('place', m => mine(m) && play.effects.takeHit() && play.place({ ...unvec(m.p), v: unvec(m.v) })),
      room.on('effect', m => mine(m) && this.effect(m)),
      room.on('left', m => this.ghosts.get(m.id)?.leave()),
      room.on('finish', m => this.ghosts.get(m.id)?.finished(m.time, m.penalty)),
    ];
  }

  /** Every third tick, which is 20 a second. */
  tick() {
    if (++this.ticks % 3) return;
    const { play } = this, { effects, health, motor } = play;
    this.room.send('at', {
      s: ++this.seq, p: vec(play.pos), v: vec(motor.v), f: round(Math.atan2(motor.facing.x, motor.facing.z)), a: play.playing,
      h: round(health.current / health.max),
      o: (play.open ? BITS.open : 0) | (play.gone ? BITS.gone : 0) | (play.grounded ? BITS.grounded : 0) | (effects.frozen > 0 ? BITS.frozen : 0) | (effects.shielded > 0 || effects.covered > 0 ? BITS.shielded : 0),
      i: play.item?.id ?? null,
    });
  }

  /** Same as a touch, a freeze or a drop on this computer. A shield here blocks it, as it would from anyone. */
  effect({ name, time }) {
    const { effects } = this.play;
    if (name === 'touch') { if (effects.takeHit()) effects.immune = IMMUNE.hit; }
    else if (name === 'frozen') { if (effects.takeHit()) Object.assign(effects, { frozen: time, immune: time + IMMUNE.hit }); }
    else if (name === 'drop') { if (effects.takeHit()) this.play.drop(); }
  }

  dispose() { this.off.forEach(off => off()); }
}
