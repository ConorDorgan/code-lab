// The game's rules in JavaScript: map files, the finishable check, hazards and movement.
// This mirrors core/Runtime (C#), which is the real thing. test.mjs checks the two agree.

const f = Math.fround; // timers use 32-bit floats, as in C#, so both flip on the same tick

// ---------- Maps ----------

export const KINDS = ['solid', 'crumbling', 'sliding', 'hammer', 'fan', 'wall', 'dogs'];
export const DECOR = ['tree_round', 'tree_pine', 'rocks', 'cloud', 'checkpoint_flag'];
export const CHECKPOINT = { w: 24, l: 12 };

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
      if (w[1] === 'wall') bad('walls start with the word wall, not piece');
      if (!KINDS.includes(w[1])) bad(`unknown platform "${w[1]}"`);
      map.pieces.push({ kind: w[1], x: num(2), y: num(3), z: num(4), w: num(5), l: num(6), item: w[7] === 'item' });
    } else if (w[0] === 'wall') {
      map.pieces.push({ kind: 'wall', x: num(1), y: num(2), z: num(3), w: num(4), l: num(5), h: num(6), item: false });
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
    ...map.pieces.map(p => p.kind === 'wall' ? `wall ${n(p.x)} ${n(p.y)} ${n(p.z)} ${n(p.w)} ${n(p.l)} ${n(p.h)}` : `piece ${p.kind} ${n(p.x)} ${n(p.y)} ${n(p.z)} ${n(p.w)} ${n(p.l)}${p.item ? ' item' : ''}`),
    ...map.decor.map(d => `decor ${d.model} ${n(d.x)} ${n(d.y)} ${n(d.z)} ${n(d.turn)} ${n(d.scale)}`),
    `exit ${n(map.exit.x)} ${n(map.exit.y)} ${n(map.exit.z)}`,
  ].join('\n');
}

/** Big grass islands count as checkpoints too. */
export const isIsland = p => p.kind === 'solid' && p.w * p.l >= 140;

/** Height of a platform's underside. */
const THICK = { solid: 1.4, hammer: 1.4, fan: 1.4, dogs: 1.4, crumbling: 0.6, sliding: 0.5 };
export const bottomOf = p => p.y - (p.kind === 'wall' ? p.h : THICK[p.kind]);

export const checkpointAt = e => ({ kind: 'solid', x: e.x, y: e.y, z: e.z + CHECKPOINT.l / 2, w: CHECKPOINT.w, l: CHECKPOINT.l, checkpoint: true });

// ---------- Runner numbers ----------

export const GRAVITY = 25;
export function stats(o = {}) {
  const s = { moveSpeed: 8, jumpHeight: 1.8, airAcceleration: 25, airJumps: 0, itemSlots: 1, shoveForce: 11, shoveRange: 2, shoveCooldown: 2.5, shoveResist: 0, respawnTime: 2.5,
    maxHealth: 100, healRate: 1, hurtSlowdown: 1, biteDamage: 1, freeUse: 0, abilities: [], ...o };
  s.jumpVelocity = Math.sqrt(2 * GRAVITY * s.jumpHeight);
  return s;
}
export const BASE = stats();
// Two Quick Feet, a Racing Shoes, two Spring Socks, a Double Jump and Big Pockets.
export const LATE_GAME = stats({ moveSpeed: 8 * 1.24, jumpHeight: 1.8 * 1.2, airJumps: 1, itemSlots: 2 });

export function maxGap(s, rise) {
  const inside = s.jumpVelocity ** 2 - 2 * GRAVITY * rise;
  return inside < 0 ? -1 : s.moveSpeed * (s.jumpVelocity + Math.sqrt(inside)) / GRAVITY;
}

// ---------- Can it be finished? A copy of SectionValidator ----------

const MARGIN = 0.85, STEP_UP = 0.3, TINY = 1e-4;
export const WALL = { maxDistance: 0.6, belowTop: 0.5, aboveBottom: -0.2, runTime: 1.8, runSpeed: 1.15, lift: 3, gravity: 4, maxRise: 4, jumpUp: 1, jumpPush: 9 };
const RUN = BASE.moveSpeed * WALL.runSpeed * WALL.runTime * MARGIN;
const JUMP_ALONG = 7, JUMP_ACROSS = 7, ENTER_ABOVE = 0.5, ENTER_RISE = 1.2, ENTER_RISE_FROM_WALL = 1, JUMP_ROOM = 5, RUN_OFF = 1.5;
const NEVER = { far: Infinity, high: Infinity };

// A spot is somewhere to jump from: a platform's top, or a stretch of a wall's face.
export const floorSpot = (p, piece) => ({ piece, y: p.y, x: [p.x - p.w / 2, p.x + p.w / 2], z: [p.z - p.l / 2, p.z + p.l / 2] });
const gapOf = (a, b) => Math.max(0, b[0] - a[1], a[0] - b[1]);
const wallAirTime = rise => { const up = BASE.jumpVelocity * WALL.jumpUp; return (up + Math.sqrt(Math.max(0, up * up - 2 * GRAVITY * rise))) / GRAVITY; };
const other = axis => axis === 'z' ? 'x' : 'z';
export const runAxis = p => p.l >= p.w ? 'z' : 'x';

/** How far short a comfortable jump falls: { far, high } in metres. Both 0 means it can be made. */
export function toFloor(from, to) {
  const gx = gapOf(from.x, to.x), gz = gapOf(from.z, to.z), rise = to.y - from.y;
  if (!from.axis) {
    const distance = Math.hypot(gx, gz), limit = BASE.jumpHeight * MARGIN;
    if (distance < 0.01 && rise <= STEP_UP) return { far: 0, high: 0 };
    return over(distance - maxGap(BASE, Math.min(rise, limit)) * MARGIN, rise - limit);
  }
  const limit = (BASE.jumpVelocity * WALL.jumpUp) ** 2 / (2 * GRAVITY) * MARGIN, time = wallAirTime(Math.min(rise, limit)) * MARGIN;
  const across = other(from.axis), acrossGap = across === 'x' ? gx : gz, along = across === 'x' ? gz : gx;
  if (acrossGap > 0 && (from[across][0] < to[across][0] ? 1 : -1) !== from.side) return NEVER; // behind the wall
  // A wall jump throws you sideways, so there must be room to land. Otherwise you can only run off the end.
  const room = from.side > 0 ? to[across][1] - from[across][0] : from[across][0] - to[across][0];
  if (room < JUMP_ROOM) return over(acrossGap > 0 ? acrossGap : along - RUN_OFF, rise);
  return over(Math.max(along - JUMP_ALONG * time, acrossGap - JUMP_ACROSS * time), rise - limit);
}
const over = (far, high) => ({ far: far > TINY ? far : 0, high: high > TINY ? high : 0 });

/** The same for one side of a wall. When it can be reached, spot is the stretch you could jump off from. */
export function toWall(from, wall, piece, side) {
  const axis = runAxis(wall), across = other(axis);
  if (from.axis === axis && from.side === side) return NEVER; // same facing: must land first
  const face = wall[across] + side * (across === 'x' ? wall.w : wall.l) / 2, [near, far] = from[across];
  if ((side > 0 ? far - face : face - near) < 0.3) return NEVER;
  const acrossGap = Math.max(0, side > 0 ? near - face : face - far);
  const bottom = wall.y - wall.h, highest = wall.y - WALL.belowTop;
  if (highest < bottom) return NEVER;
  const y = Math.min(highest, Math.max(bottom, from.y + ENTER_ABOVE)), limit = from.axis ? ENTER_RISE_FROM_WALL : ENTER_RISE;
  const rise = Math.min(y - from.y, limit);
  let reach, spread;
  if (from.axis) {
    const time = wallAirTime(rise) * MARGIN;
    reach = JUMP_ACROSS * time;
    spread = (from.axis === axis ? JUMP_ALONG : JUMP_ACROSS) * time;
  } else {
    reach = maxGap(BASE, rise) * MARGIN;
    spread = Math.sqrt(Math.max(0, reach * reach - acrossGap * acrossGap));
  }
  const half = (axis === 'z' ? wall.l : wall.w) / 2, ends = [wall[axis] - half, wall[axis] + half];
  const lo = Math.max(ends[0], from[axis][0] - spread), hi = Math.min(ends[1], from[axis][1] + spread);
  const miss = over(Math.max(acrossGap - reach, lo - hi), y - from.y - limit);
  if (!miss.far && !miss.high) miss.spot = { piece, y, axis, side, [across]: [face, face], [axis]: [Math.max(ends[0], lo - RUN), Math.min(ends[1], hi + RUN)] };
  return miss;
}

/** Which platforms can be reached, one route to the exit, and if there is none, the closest miss. */
export function check(map) {
  const pieces = [...map.pieces, checkpointAt(map.exit)], last = pieces.length - 1;
  const spots = [{ ...floorSpot(checkpointAt({ x: 0, y: 0, z: -CHECKPOINT.l }), -1), from: null }];
  const reached = new Set();
  const attempts = (from, i) => pieces[i].kind === 'wall' ? [-1, 1].map(side => toWall(from, pieces[i], i, side)) : [toFloor(from, floorSpot(pieces[i], i))];
  const within = (a, b) => a[0] <= b[0] + 0.5 && a[1] >= b[1] - 0.5;
  for (let k = 0; k < spots.length; k++) pieces.forEach((p, i) => {
    if (p.kind !== 'wall' && reached.has(i)) return;
    for (const a of attempts(spots[k], i)) {
      if (a.far || a.high) continue;
      if (a.spot && spots.some(s => s.piece === i && s.side === a.spot.side && s.y >= a.spot.y - 0.25 && within(s.x, a.spot.x) && within(s.z, a.spot.z))) continue;
      reached.add(i);
      spots.push({ ...(a.spot || floorSpot(p, i)), from: spots[k] });
    }
  });
  const route = [];
  for (let s = spots.find(s => s.piece === last); s; s = s.from) route.unshift(s);
  let miss = null;
  if (!reached.has(last)) for (const from of spots) pieces.forEach((p, i) => {
    if (reached.has(i)) return;
    // Prefer misses that lead towards the exit over bonus platforms behind you.
    for (const a of attempts(from, i)) {
      const cost = a.far + a.high * 3 + Math.hypot(p.x - map.exit.x, p.z - map.exit.z) * 0.05;
      if (cost < Infinity && (!miss || cost < miss.cost)) miss = { from, to: i, far: a.far, high: a.high, cost };
    }
  });
  return { pieces, reached, ok: reached.has(last), route, miss, unreachable: map.pieces.map((_, i) => i).filter(i => !reached.has(i)) };
}

// ---------- Hazards: a copy of Hazards.cs ----------

export const HAZARD = { hammerDamage: 30, hammerAngle: 55, hammerPivot: 4, hammerLength: 2.9, hammerRadius: 1, crumbleReturn: 3, fanSpeed: 3, fanHeight: 2.5 };
const wave = (time, period, phase) => Math.sin(2 * Math.PI * time / period + phase * 1.7);
export const slideOffset = (time, phase, width) => width / 2 * wave(time, 4 * Math.sqrt(width / 4), phase);
export const crumbleDelay = length => 0.2 + 0.12 * length;
export const fanScale = length => Math.min(3, Math.max(1, length / 9));
export const hammerScale = width => Math.max(1, width / 5.5);
export const hammerSwing = (time, phase, width) => HAZARD.hammerAngle * Math.PI / 180 * wave(time, 2.6 * Math.sqrt(hammerScale(width)), phase);

// ---------- The bow: a copy of BowRules ----------

export const BOW = { arrows: 3, cooldown: 0.6, damage: 10, speed: 38, gravity: 9, flightTime: 2, shootHeight: 0.95, force: 11, upward: 0.45, hitRadius: 0.55, height: 1.5, assist: 8, range: 45 };
const dot = (a, b) => a.x * b.x + a.y * b.y + a.z * b.z;
const unit = v => { const l = Math.sqrt(dot(v, v)); return { x: v.x / l, y: v.y / l, z: v.z / l }; };

/** Looks along direction, bending towards the runner nearest the middle of the view. Returns the arrow's velocity. */
export function aimBow(origin, direction, targets) {
  direction = unit(direction);
  let best = Math.cos(BOW.assist * Math.PI / 180), aim = direction;
  for (const t of targets) {
    const to = { x: t.x - origin.x, y: t.y + BOW.height / 2 - origin.y, z: t.z - origin.z }, distance = Math.sqrt(dot(to, to));
    if (distance > BOW.range || distance < 0.5 || dot(to, direction) / distance < best) continue;
    best = dot(to, direction) / distance;
    aim = unit({ ...to, y: to.y + BOW.gravity * (distance / BOW.speed) ** 2 / 2 }); // allow for the drop
  }
  return { x: aim.x * BOW.speed, y: aim.y * BOW.speed, z: aim.z * BOW.speed };
}

/** Does an arrow moving from a to b this tick touch a runner standing at r? */
export function arrowHits(a, b, r) {
  const step = { x: b.x - a.x, y: b.y - a.y, z: b.z - a.z }, mid = { x: r.x, y: r.y + BOW.height / 2, z: r.z };
  const t = Math.min(1, Math.max(0, dot({ x: mid.x - a.x, y: mid.y - a.y, z: mid.z - a.z }, step) / dot(step, step)));
  const miss = { x: a.x + step.x * t - mid.x, y: a.y + step.y * t - mid.y, z: a.z + step.z * t - mid.z };
  return Math.abs(miss.y) <= BOW.height / 2 + 0.15 && Math.hypot(miss.x, miss.z) <= BOW.hitRadius;
}

// ---------- Health: a copy of Health ----------

export const HEALTH = { max: 100, slowest: 0.65, regenDelay: 6, regenRate: 5 };

export class Health {
  constructor(s = BASE) { this.stats = s; this.reset(); }
  get max() { return this.stats.maxHealth; }
  reset() { this.current = this.max; this.sinceHurt = 0; }
  get gone() { return this.current <= 0; }
  get speedFactor() { return 1 - (1 - HEALTH.slowest) * this.stats.hurtSlowdown * (1 - this.current / this.max); }
  /** Returns true if this used up the last of it. */
  hurt(amount) {
    if (this.gone || amount <= 0) return false;
    this.current = Math.max(0, this.current - amount);
    this.sinceHurt = 0;
    return this.gone;
  }
  heal(amount) { if (!this.gone) this.current = Math.min(this.max, this.current + amount); }
  tick(dt) {
    const rate = this.stats.healRate;
    this.sinceHurt += dt;
    if (this.sinceHurt > HEALTH.regenDelay / rate) this.heal(HEALTH.regenRate * rate * dt);
  }
}

// ---------- Movement: a copy of RunnerMotor ----------

export const LEDGE = { maxDistance: 0.6, minHeight: 0.5, maxHeight: 1.6 };
/** The umbrella, Trampoline Butt and grappling hook: copies of GlideRules, SpringRules and GrappleRules. */
export const GLIDE = { fall: 3, brake: 70 }, SPRING = { minFall: 12, share: 0.75, max: 16 }, REEL = { speed: 24, time: 1.2, hop: 4 };
const M = {
  groundAcceleration: 60, coyote: f(0.1), buffer: f(0.12), jumpCut: 0.45, stun: f(0.35), maxFall: 30,
  diveSpeed: 1.35, diveGroundLift: 5, diveAirLift: 3.5, slideTime: f(0.7), slideFriction: 2,
  hangHeight: 1.3, autoClimb: f(0.15), climbTime: f(0.45), climbForward: 0.6, regrab: f(0.4),
  wallRunTime: f(1.8), noSteer: f(0.35), wallCoyote: f(0.15), reelTime: f(REEL.time),
};

export class Motor {
  constructor(s) { this.stats = s; this.speedFactor = this.gravityFactor = this.traction = 1; this.reset(); }

  has(ability) { return this.stats.abilities.includes(ability); }
  get speed() { return this.stats.moveSpeed * this.speedFactor; }

  reset() {
    this.v = { x: 0, y: 0, z: 0 };
    this.coyote = this.buffer = this.stun = this.regrab = this.wallCoyote = this.noSteer = 0;
    this.wall = this.along = this.lastWall = { x: 0, z: 0 };
    this.airJumps = 0;
    this.canCut = this.diveUsed = this.gliding = this.bounced = false;
    this.facing = { x: 0, z: 1 };
    this.enter('Normal');
  }

  enter(state) { this.state = state; this.time = 0; }

  /** input: { mx, mz, jump, held, dive, grounded, ledge: null | { height, x, z }, wall: null | { x, z } (out of the wall), hook: from the feet to where it's hooked, while Grappling }. Returns how far to move. */
  step(input, step) {
    const dt = f(step), s = this.stats;
    this.stun = Math.max(0, f(this.stun - dt));
    this.regrab = Math.max(0, f(this.regrab - dt));
    this.time = f(this.time + dt);
    this.wallCoyote = Math.max(0, f(this.wallCoyote - dt));
    this.noSteer = Math.max(0, f(this.noSteer - dt));
    this.gliding = false;
    if (this.state === 'Grappling') return this.reel(input, dt);
    if (this.state === 'Hanging') return this.hang(input);
    if (this.state === 'Climbing') return this.climb(dt);

    let grounded = input.grounded && this.v.y <= 0;
    if (this.state === 'WallRunning') {
      if (!grounded && input.jump) return this.wallJump(dt);
      if (!grounded && input.wall && this.time < M.wallRunTime && input.mx * this.along.x + input.mz * this.along.z >= 0.1) return this.alongWall(dt);
      this.wallCoyote = M.wallCoyote;
      this.enter('Normal');
    }
    if (input.ledge && !grounded && this.stun <= 0 && this.regrab <= 0 && this.v.y <= 1) return this.grab(input.ledge);
    const along = input.wall && !grounded && this.wallRunDirection(input);
    if (along) return this.startWallRun(input.wall, along, dt);
    if (this.state === 'Normal' && input.dive && !this.diveUsed && this.stun <= 0) { this.startDive(input, grounded); grounded = false; }
    if (this.state === 'Diving' || this.state === 'Sliding') return this.diveOrSlide(grounded, dt);

    if (grounded && this.stun <= 0 && this.v.y <= -SPRING.minFall && this.has('SpringLanding')) { this.bounce(); grounded = false; }
    const start = { ...this.v }, v = { ...this.v };
    this.buffer = input.jump ? M.buffer : Math.max(0, f(this.buffer - dt));
    if (grounded) {
      this.coyote = M.coyote;
      this.airJumps = s.airJumps;
      this.canCut = this.diveUsed = false;
      v.y = start.y = 0;
      this.lastWall = { x: 0, z: 0 };
      this.wallCoyote = this.noSteer = 0;
    } else this.coyote = Math.max(0, f(this.coyote - dt));

    if (this.buffer > 0 && this.wallCoyote > 0 && this.stun <= 0) return this.wallJump(dt);
    if (this.stun <= 0) {
      let mx = input.mx, mz = input.mz;
      const len = Math.hypot(mx, mz);
      if (len > 1) { mx /= len; mz /= len; }
      if (len > 0.1 && this.noSteer <= 0) this.facing = { x: mx / Math.hypot(mx, mz), z: mz / Math.hypot(mx, mz) };
      const dx = mx * this.speed - v.x, dz = mz * this.speed - v.z, d = Math.hypot(dx, dz);
      const max = (grounded ? M.groundAcceleration * this.traction : s.airAcceleration) * dt;
      const k = this.noSteer > 0 ? 0 : d <= max ? 1 : max / d;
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
    if (!grounded) v.y = Math.max(-M.maxFall, v.y - GRAVITY * this.gravityFactor * dt);
    this.gliding = !grounded && this.stun <= 0 && !!input.held && v.y < -GLIDE.fall && this.has('Glide');
    if (this.gliding) v.y = Math.min(-GLIDE.fall, v.y + GLIDE.brake * dt);
    this.v = v;
    return average(start, v, dt);
  }

  /** Sets bounced, for the caller to clear once it has launched whoever is nearby. */
  bounce() {
    this.v.y = Math.min(SPRING.max, -this.v.y * SPRING.share);
    this.airJumps = this.stats.airJumps;
    this.canCut = this.diveUsed = false;
    this.lastWall = { x: 0, z: 0 };
    this.bounced = true;
  }

  /** The hook has caught something: see findHook in rules-match.js. */
  startReel() {
    if (this.state !== 'Normal') this.letGo();
    this.coyote = this.buffer = this.wallCoyote = this.noSteer = 0;
    this.canCut = this.diveUsed = false;
    this.lastWall = { x: 0, z: 0 };
    this.airJumps = this.stats.airJumps;
    this.enter('Grappling');
  }

  /** Reeled in until just short of the ledge, then hops onto it. Jumping lets go early. */
  reel({ hook, jump }, dt) {
    const left = Math.hypot(hook.x, hook.y, hook.z), flat = Math.hypot(hook.x, hook.z), there = left <= REEL.speed * dt, move = v => ({ x: v.x * dt, y: v.y * dt, z: v.z * dt });
    if (flat > 0.1) this.facing = { x: hook.x / flat, z: hook.z / flat };
    if (!there && !jump && this.time < M.reelTime) {
      const k = REEL.speed / left;
      this.v = { x: hook.x * k, y: hook.y * k, z: hook.z * k };
      return move(this.v);
    }
    this.v = { x: this.facing.x * this.speed, y: REEL.hop, z: this.facing.z * this.speed };
    this.enter('Normal');
    return there ? { ...hook } : move(this.v);
  }

  startDive(input, grounded) {
    const len = Math.hypot(input.mx, input.mz);
    if (len > 0.1) this.facing = { x: input.mx / len, z: input.mz / len };
    const speed = this.speed * M.diveSpeed;
    this.v = { x: this.facing.x * speed, y: grounded ? M.diveGroundLift : Math.max(this.v.y, M.diveAirLift), z: this.facing.z * speed };
    this.diveUsed = true;
    this.coyote = this.buffer = 0;
    this.canCut = false;
    this.wallCoyote = this.noSteer = 0;
    this.enter('Diving');
  }

  diveOrSlide(grounded, dt) {
    const start = { ...this.v }, v = { ...this.v };
    if (grounded) {
      if (this.state === 'Diving') this.enter('Sliding');
      start.y = v.y = 0;
      this.lastWall = { x: 0, z: 0 };
      const speed = Math.hypot(v.x, v.z), k = speed > 0 ? Math.max(0, speed - M.slideFriction * this.speed * dt) / speed : 1;
      v.x *= k;
      v.z *= k;
      if (this.time >= M.slideTime) this.enter('Normal');
    } else {
      if (this.state === 'Sliding') this.enter('Diving');
      v.y = Math.max(-M.maxFall, v.y - GRAVITY * this.gravityFactor * dt);
    }
    this.v = v;
    return average(start, v, dt);
  }

  grab(ledge) {
    this.v = { x: 0, y: 0, z: 0 };
    this.lastWall = { x: 0, z: 0 };
    this.wallCoyote = this.noSteer = 0;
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

  wallRunDirection({ wall, mx, mz }) {
    if (this.state !== 'Normal' || this.stun > 0 || this.v.y > WALL.maxRise || wall.x * this.lastWall.x + wall.z * this.lastWall.z > 0.5) return null;
    let along = { x: -wall.z, z: wall.x };
    const speed = this.v.x * along.x + this.v.z * along.z;
    if (speed < 0) along = { x: -along.x, z: -along.z };
    return Math.abs(speed) >= 0.4 * this.speed && mx * along.x + mz * along.z > 0.3 && mx * wall.x + mz * wall.z < 0.3 ? along : null;
  }

  startWallRun(wall, along, dt) {
    this.wall = this.lastWall = { x: wall.x, z: wall.z };
    this.along = this.facing = along;
    this.coyote = this.buffer = this.wallCoyote = this.noSteer = 0;
    this.canCut = this.diveUsed = false;
    this.airJumps = this.stats.airJumps;
    this.enter('WallRunning');
    this.v = { x: 0, y: WALL.lift, z: 0 };
    return this.alongWall(dt);
  }

  alongWall(dt) {
    const speed = this.speed * WALL.runSpeed, start = { x: this.along.x * speed, y: this.v.y, z: this.along.z * speed };
    this.v = { ...start, y: start.y - WALL.gravity * dt };
    return average(start, this.v, dt);
  }

  wallJump(dt) {
    const speed = this.speed * WALL.runSpeed, { along, wall } = this;
    const start = { x: along.x * speed + wall.x * WALL.jumpPush, y: this.stats.jumpVelocity * WALL.jumpUp, z: along.z * speed + wall.z * WALL.jumpPush };
    this.v = { ...start, y: start.y - GRAVITY * this.gravityFactor * dt };
    this.buffer = this.coyote = this.wallCoyote = 0;
    this.canCut = false;
    this.noSteer = M.noSteer;
    this.facing = { x: start.x / Math.hypot(start.x, start.z), z: start.z / Math.hypot(start.x, start.z) };
    this.enter('Normal');
    this.jumped = true;
    return average(start, this.v, dt);
  }

  letGo() { this.regrab = M.regrab; this.enter('Normal'); }

  knockback(v, stun = M.stun) {
    if (this.state !== 'Normal') this.letGo();
    this.v = { ...v };
    this.stun = f(stun);
    this.wallCoyote = this.noSteer = 0;
    this.coyote = this.buffer = 0;
    this.canCut = false;
  }
}

const average = (a, b, dt) => ({ x: (a.x + b.x) / 2 * dt, y: (a.y + b.y) / 2 * dt, z: (a.z + b.z) / 2 * dt });
