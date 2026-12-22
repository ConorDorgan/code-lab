// The game's rules in JavaScript: map files, the finishable check, hazards and movement.
// This mirrors core/Runtime (C#), which is the real thing. test.mjs checks the two agree.

const f = Math.fround; // timers use 32-bit floats, as in C#, so both flip on the same tick

// ---------- Maps ----------

export const KINDS = ['solid', 'crumbling', 'sliding', 'hammer', 'fan'];
export const DECOR = ['tree_round', 'tree_pine', 'rocks', 'cloud', 'checkpoint_flag'];
export const CHECKPOINT = { w: 10, l: 6 };

export function parse(text) {
  const maps = [];
  text.split('\n').forEach((raw, i) => {
    const line = raw.trim();
    if (!line || line[0] === '#') return;
    const w = line.split(/\s+/), map = maps[maps.length - 1];
    const bad = why => { throw new Error(`Line ${i + 1}: ${why}`); };
    const num = k => { const n = Number(w[k]); return w[k] !== undefined && Number.isFinite(n) ? n : bad('expected a number'); };
    if (w[0] === 'section') {
      if (!/^[a-z0-9_]+$/.test(w[1] || '')) bad('the id can only use a-z, 0-9 and _');
      if (maps.some(m => m.id === w[1])) bad(`duplicate section "${w[1]}"`);
      const difficulty = num(2);
      if (![1, 2, 3].includes(difficulty)) bad('difficulty must be 1, 2 or 3');
      maps.push({ id: w[1], difficulty, name: w.slice(3).join(' '), pieces: [], decor: [], exit: { x: 0, y: 0, z: 4 } });
    } else if (!map) bad('expected a section first');
    else if (w[0] === 'piece') {
      if (!KINDS.includes(w[1])) bad(`unknown platform "${w[1]}"`);
      map.pieces.push({ kind: w[1], x: num(2), y: num(3), z: num(4), w: num(5), l: num(6), item: w[7] === 'item' });
    } else if (w[0] === 'decor') {
      if (!DECOR.includes(w[1])) bad(`unknown scenery "${w[1]}"`);
      map.decor.push({ model: w[1], x: num(2), y: num(3), z: num(4), turn: num(5), scale: num(6) });
    } else if (w[0] === 'exit') map.exit = { x: num(1), y: num(2), z: num(3) };
    else bad(`unknown word "${w[0]}"`);
  });
  return maps;
}

const n = v => String(Math.round(v * 1000) / 1000 || 0);

export function write(map) {
  return [
    `section ${map.id} ${map.difficulty} ${map.name.replace(/\s+/g, ' ').trim() || 'Untitled'}`,
    ...map.pieces.map(p => `piece ${p.kind} ${n(p.x)} ${n(p.y)} ${n(p.z)} ${n(p.w)} ${n(p.l)}${p.item ? ' item' : ''}`),
    ...map.decor.map(d => `decor ${d.model} ${n(d.x)} ${n(d.y)} ${n(d.z)} ${n(d.turn)} ${n(d.scale)}`),
    `exit ${n(map.exit.x)} ${n(map.exit.y)} ${n(map.exit.z)}`,
  ].join('\n');
}

export const checkpointAt = e => ({ kind: 'solid', x: e.x, y: e.y, z: e.z + CHECKPOINT.l / 2, w: CHECKPOINT.w, l: CHECKPOINT.l, checkpoint: true });

// ---------- Runner numbers ----------

export const GRAVITY = 25;
export function stats(o = {}) {
  const s = { moveSpeed: 8, jumpHeight: 1.8, airAcceleration: 25, airJumps: 0, ...o };
  s.jumpVelocity = Math.sqrt(2 * GRAVITY * s.jumpHeight);
  return s;
}
export const BASE = stats();
// Two Quick Feet, a Racing Shoes, two Spring Socks and a Double Jump.
export const LATE_GAME = stats({ moveSpeed: 8 * 1.24, jumpHeight: 1.8 * 1.2, airJumps: 1 });

export function maxGap(s, rise) {
  const inside = s.jumpVelocity ** 2 - 2 * GRAVITY * rise;
  return inside < 0 ? -1 : s.moveSpeed * (s.jumpVelocity + Math.sqrt(inside)) / GRAVITY;
}

// ---------- Can it be finished? ----------

const MARGIN = 0.85, STEP_UP = 0.3;

/** How far short a comfortable jump falls: { far, high } in metres. Both 0 means it can be made. */
export function shortfall(a, b) {
  const gx = Math.max(0, Math.abs(b.x - a.x) - (a.w + b.w) / 2), gz = Math.max(0, Math.abs(b.z - a.z) - (a.l + b.l) / 2);
  const distance = Math.hypot(gx, gz), rise = b.y - a.y, limit = BASE.jumpHeight * MARGIN;
  if (distance < 0.01 && rise <= STEP_UP) return { far: 0, high: 0 };
  if (rise > limit + 1e-6) return { far: Math.max(0, distance - maxGap(BASE, limit) * MARGIN), high: rise - limit };
  return { far: Math.max(0, distance - maxGap(BASE, rise) * MARGIN - 1e-6), high: 0 };
}

/** Which platforms can be reached, one route to the exit, and if there is none, the closest miss. */
export function check(map) {
  const nodes = [checkpointAt({ x: 0, y: 0, z: -CHECKPOINT.l }), ...map.pieces, checkpointAt(map.exit)];
  const from = new Map([[0, null]]), queue = [0];
  while (queue.length) {
    const a = queue.shift();
    nodes.forEach((node, b) => {
      if (from.has(b)) return;
      const s = shortfall(nodes[a], node);
      if (!s.far && !s.high) { from.set(b, a); queue.push(b); }
    });
  }
  const last = nodes.length - 1, route = [];
  for (let i = from.has(last) ? last : null; i !== null; i = from.get(i)) route.unshift(i);
  let miss = null;
  if (!from.has(last)) for (const a of from.keys()) nodes.forEach((node, b) => {
    if (from.has(b)) return;
    // Prefer misses that lead towards the exit over bonus platforms behind you.
    const s = shortfall(nodes[a], node), cost = s.far + s.high * 3 + Math.hypot(node.x - map.exit.x, node.z - map.exit.z) * 0.05;
    if (!miss || cost < miss.cost) miss = { a, b, ...s, cost };
  });
  return { nodes, ok: from.has(last), route, miss, unreachable: map.pieces.map((_, i) => i).filter(i => !from.has(i + 1)) };
}

// ---------- Hazards ----------

export const HAZARD = {
  slideDistance: 2, slidePeriod: 4, hammerPeriod: 2.6, hammerAngle: 55, hammerPivot: 4, hammerLength: 2.9, hammerRadius: 1, hammerForce: 10,
  crumbleDelay: 0.6, crumbleReturn: 3, fanSpeed: 3, fanHeight: 2.5,
};
const wave = (time, period, phase) => Math.sin(2 * Math.PI * time / period + phase * 1.7);
export const slideOffset = (time, phase) => HAZARD.slideDistance * wave(time, HAZARD.slidePeriod, phase);
export const hammerSwing = (time, phase) => HAZARD.hammerAngle * Math.PI / 180 * wave(time, HAZARD.hammerPeriod, phase);

// ---------- Movement: a copy of RunnerMotor ----------

export const LEDGE = { maxDistance: 0.6, minHeight: 0.5, maxHeight: 1.6 };
const M = {
  groundAcceleration: 60, coyote: f(0.1), buffer: f(0.12), jumpCut: 0.45, stun: f(0.35), maxFall: 30,
  diveSpeed: 1.35, diveGroundLift: 5, diveAirLift: 3.5, slideTime: f(0.7), slideFriction: 2,
  hangHeight: 1.3, autoClimb: f(0.15), climbTime: f(0.45), climbForward: 0.6, regrab: f(0.4),
};

export class Motor {
  constructor(s) { this.stats = s; this.reset(); }

  reset() {
    this.v = { x: 0, y: 0, z: 0 };
    this.coyote = this.buffer = this.stun = this.regrab = 0;
    this.airJumps = 0;
    this.canCut = this.diveUsed = false;
    this.facing = { x: 0, z: 1 };
    this.enter('Normal');
  }

  enter(state) { this.state = state; this.time = 0; }

  /** input: { mx, mz, jump, held, dive, grounded, ledge: null | { height, x, z } }. Returns how far to move. */
  step(input, step) {
    const dt = f(step), s = this.stats;
    this.stun = Math.max(0, f(this.stun - dt));
    this.regrab = Math.max(0, f(this.regrab - dt));
    this.time = f(this.time + dt);
    if (this.state === 'Hanging') return this.hang(input);
    if (this.state === 'Climbing') return this.climb(dt);

    let grounded = input.grounded && this.v.y <= 0;
    if (input.ledge && !grounded && this.stun <= 0 && this.regrab <= 0 && this.v.y <= 1) return this.grab(input.ledge);
    if (this.state === 'Normal' && input.dive && !this.diveUsed && this.stun <= 0) { this.startDive(input, grounded); grounded = false; }
    if (this.state === 'Diving' || this.state === 'Sliding') return this.diveOrSlide(grounded, dt);

    const start = { ...this.v }, v = { ...this.v };
    this.buffer = input.jump ? M.buffer : Math.max(0, f(this.buffer - dt));
    if (grounded) {
      this.coyote = M.coyote;
      this.airJumps = s.airJumps;
      this.canCut = this.diveUsed = false;
      v.y = start.y = 0;
    } else this.coyote = Math.max(0, f(this.coyote - dt));

    if (this.stun <= 0) {
      let mx = input.mx, mz = input.mz;
      const len = Math.hypot(mx, mz);
      if (len > 1) { mx /= len; mz /= len; }
      if (len > 0.1) this.facing = { x: mx / Math.hypot(mx, mz), z: mz / Math.hypot(mx, mz) };
      const dx = mx * s.moveSpeed - v.x, dz = mz * s.moveSpeed - v.z, d = Math.hypot(dx, dz);
      const max = (grounded ? M.groundAcceleration : s.airAcceleration) * dt;
      const k = d <= max ? 1 : max / d;
      v.x += dx * k;
      v.z += dz * k;
      if (this.buffer > 0 && (this.coyote > 0 || this.airJumps > 0)) {
        if (this.coyote <= 0) this.airJumps--;
        v.y = start.y = s.jumpVelocity;
        this.buffer = this.coyote = 0;
        this.canCut = true;
        grounded = false;
        this.jumped = true;
      } else if (this.canCut && !input.held && v.y > 0) {
        v.y = start.y = v.y * M.jumpCut;
        this.canCut = false;
      }
    }
    if (!grounded) v.y = Math.max(-M.maxFall, v.y - GRAVITY * dt);
    this.v = v;
    return average(start, v, dt);
  }

  startDive(input, grounded) {
    const len = Math.hypot(input.mx, input.mz);
    if (len > 0.1) this.facing = { x: input.mx / len, z: input.mz / len };
    const speed = this.stats.moveSpeed * M.diveSpeed;
    this.v = { x: this.facing.x * speed, y: grounded ? M.diveGroundLift : Math.max(this.v.y, M.diveAirLift), z: this.facing.z * speed };
    this.diveUsed = true;
    this.coyote = this.buffer = 0;
    this.canCut = false;
    this.enter('Diving');
  }

  diveOrSlide(grounded, dt) {
    const start = { ...this.v }, v = { ...this.v };
    if (grounded) {
      if (this.state === 'Diving') this.enter('Sliding');
      start.y = v.y = 0;
      const speed = Math.hypot(v.x, v.z), k = speed > 0 ? Math.max(0, speed - M.slideFriction * this.stats.moveSpeed * dt) / speed : 1;
      v.x *= k;
      v.z *= k;
      if (this.time >= M.slideTime) this.enter('Normal');
    } else {
      if (this.state === 'Sliding') this.enter('Diving');
      v.y = Math.max(-M.maxFall, v.y - GRAVITY * dt);
    }
    this.v = v;
    return average(start, v, dt);
  }

  grab(ledge) {
    this.v = { x: 0, y: 0, z: 0 };
    this.ledge = { x: ledge.x, z: ledge.z };
    this.facing = { x: ledge.x, z: ledge.z };
    this.buffer = this.coyote = 0;
    this.canCut = false;
    this.enter('Hanging');
    return { x: 0, y: ledge.height - M.hangHeight, z: 0 };
  }

  hang(input) {
    const towards = input.mx * this.ledge.x + input.mz * this.ledge.z;
    if (input.jump || (towards > 0.3 && this.time >= M.autoClimb)) this.enter('Climbing');
    else if (towards < -0.3) this.letGo();
    return { x: 0, y: 0, z: 0 };
  }

  climb(dt) {
    const now = Math.min(1, this.time / M.climbTime), before = Math.max(0, (this.time - dt) / M.climbTime);
    const up = t => M.hangHeight * Math.min(1, t / 0.65), along = t => M.climbForward * Math.max(0, (t - 0.65) / 0.35);
    const forward = along(now) - along(before);
    if (now >= 1) { this.enter('Normal'); this.diveUsed = false; }
    return { x: this.ledge.x * forward, y: up(now) - up(before), z: this.ledge.z * forward };
  }

  letGo() { this.regrab = M.regrab; this.enter('Normal'); }

  knockback(v) {
    if (this.state !== 'Normal') this.letGo();
    this.v = { ...v };
    this.stun = M.stun;
    this.coyote = this.buffer = 0;
    this.canCut = false;
  }
}

const average = (a, b, dt) => ({ x: (a.x + b.x) / 2 * dt, y: (a.y + b.y) / 2 * dt, z: (a.z + b.z) / 2 * dt });
