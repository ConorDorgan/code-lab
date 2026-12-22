// How a computer rival thinks. It sees the same course and runners as everyone else and answers with what a player would press.
// Nothing here draws or touches the browser: decisions come from the game's state and an Rng, so it can move to C#.
import { crumbleDelay, floorSpot, GRAVITY, HAZARD, hammerScale, hammerSwing, maxGap, isIsland, slideOffset, toFloor, toWall } from './rules.js';
import { aimError, pickTarget, wantsItem } from './rules-rivals.js';

const TICK = 1 / 60, HEIGHT = 1.5;
const clamp = (v, lo, hi) => lo > hi ? (lo + hi) / 2 : Math.min(hi, Math.max(lo, v));
const far = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const other = a => a === 'z' ? 'x' : 'z';
const inside = (r, p, grow = 0) => p.x > r.x[0] - grow && p.x < r.x[1] + grow && p.z > r.z[0] - grow && p.z < r.z[1] + grow;
const into = (r, p, edge = 0) => ({ x: clamp(p.x, r.x[0] + edge, r.x[1] - edge), z: clamp(p.z, r.z[0] + edge, r.z[1] - edge) });
const rect = p => ({ x: [p.x - p.w / 2, p.x + p.w / 2], z: [p.z - p.l / 2, p.z + p.l / 2] });
/** How much of the way from a to b is over neither rectangle. */
function overNothing(a, b, from, to) {
  const long = far(a, b);
  if (long < 0.01) return 0;
  const cut = (r, start) => {
    let lo = 0, hi = 1;
    for (const k of ['x', 'z']) {
      const d = b[k] - a[k];
      if (Math.abs(d) < 1e-6) { if (a[k] < r[k][0] || a[k] > r[k][1]) return start ? 0 : 1; continue; }
      const t = [(r[k][0] - a[k]) / d, (r[k][1] - a[k]) / d].sort((m, n) => m - n);
      lo = Math.max(lo, t[0]);
      hi = Math.min(hi, t[1]);
    }
    return lo > hi ? (start ? 0 : 1) : start ? hi : lo;
  };
  return Math.max(0, cut(to, false) - cut(from, true)) * long;
}
/** Seconds until something at height y with upwards speed v is falling through `to`. */
const fallTime = (y, v, to, factor) => { const g = GRAVITY * factor, inside = v * v + 2 * g * (y - to); return inside < 0 ? 0 : (v + Math.sqrt(inside)) / g; };

// ---------- Finding a way ----------

/** The cheapest way from one platform to another, as a list of spots (see check in rules.js). price(i, seconds) adds to platform i's cost. */
export function findWay(platforms, from, to, first, last, price) {
  const home = i => { const p = platforms[i]; return p.kind === 'sliding' ? { ...p, x: p.homeX } : p; };
  const open = [{ ...floorSpot(home(from), from), at: platforms[from], cost: 0, from: null }], done = [], floors = new Set();
  const covers = (a, b) => a[0] <= b[0] + 0.5 && a[1] >= b[1] - 0.5;
  while (open.length) {
    let i = 0;
    for (let k = 1; k < open.length; k++) if (open[k].cost < open[i].cost) i = k;
    const s = open[i];
    open[i] = open[open.length - 1];
    open.pop();
    if (s.axis ? done.some(d => d.piece === s.piece && d.side === s.side && covers(d.x, s.x) && covers(d.z, s.z)) : floors.has(s.piece)) continue;
    done.push(s);
    if (!s.axis) floors.add(s.piece);
    if (s.piece === to) { const way = []; for (let w = s; w; w = w.from) way.unshift(w); return way; }
    for (let j = first; j <= last; j++) {
      const p = home(j), wall = p.kind === 'wall';
      if (j === s.piece && !wall || floors.has(j)) continue;
      for (const a of wall ? [toWall(s, p, j, -1), toWall(s, p, j, 1)] : [toFloor(s, floorSpot(p, j))]) {
        if (a.far || a.high) continue;
        const spot = a.spot || floorSpot(p, j), at = into(spot, s.at, wall ? 0 : 1), time = s.cost + far(s.at, at) / 8 + 0.1;
        open.push({ ...spot, at, cost: time + price(j, time), from: s });
      }
    }
  }
  return null;
}

// ---------- The brain ----------

export class Brain {
  constructor(skill, rng) {
    Object.assign(this, { skill, rng, taste: new Map(), fails: new Map(), route: null, k: 0, wait: 0, held: 0, streak: 0 });
    this.lane = this.between(-1, 1);          // which side they like
    this.hops = rng.nextDouble() < 0.5;       // over hills, or round them
    this.pace = Math.min(1, skill.pace + this.between(-0.05, 0.05));
    this.start = this.between(0.3, 1.2) * skill.reaction;
    this.act = this.between(1, 3);            // seconds until they next look for something to do to someone
  }

  between(a, b) { return a + (b - a) * this.rng.nextDouble(); }
  chance(p) { return this.rng.nextDouble() < p; }

  /** After a fall or running out of health. They take more care each time, so nobody fails the same jump forever. */
  respawned() {
    const next = this.route?.[this.k + 1];
    if (next) this.fails.set(next.piece, (this.fails.get(next.piece) || 0) + 1);
    this.streak++;
    this.route = this.shot = null;
    this.wait = this.between(0, this.skill.reaction);
  }

  /** What to press this tick: { mx, mz, jump, held, dive, shove, use }. use is { way } or { target, point } for the pick-up in hand. */
  think(me, world) {
    const go = { mx: 0, mz: 0, jump: false, held: true, dive: false, shove: null, use: null }, { motor } = me;
    this.me = me;
    this.world = world;
    this.held = me.item ? this.held + TICK : 0;
    if (this.start > 0) { this.start -= TICK; return go; }
    if (motor.state === 'Hanging') { go.mx = motor.ledge.x; go.mz = motor.ledge.z; return go; }
    if (motor.state === 'Climbing') return go;
    this.follow();
    const next = this.route?.[this.k + 1];
    if (motor.state === 'WallRunning') this.onWall(go, next);
    else if (me.standing) this.onGround(go, next);
    else this.inAir(go, next);
    if (me.standing) this.circles(go);
    this.meddle(go);
    return go;
  }

  // ---------- Which way ----------

  /** Keeps track of where on the route they are, and finds a new one when they're off it. */
  follow() {
    const { me, route } = this;
    if (me.standing) {
      const here = me.standing.phase;
      if (route && this.on === here && route[this.k + 1]) return;
      const i = route ? route.findIndex((s, i) => i >= this.k && !s.axis && s.piece === here) : -1;
      this.on = here;
      if (i >= 0 && i < route.length - 1 && (me.item || !isIsland(me.standing))) this.moveOn(i); else this.plan(); // islands have boxes to look for
      if (me.standing.checkpoint) this.streak = 0;
    } else if (me.motor.state === 'WallRunning' && this.last !== 'WallRunning' && route) {
      const i = route.findIndex((s, i) => i >= this.k && s.axis && Math.abs(s[other(s.axis)][0] - me[other(s.axis)]) < 0.7 && me[s.axis] > s[s.axis][0] - 1 && me[s.axis] < s[s.axis][1] + 1);
      if (i >= 0) this.moveOn(i);
      this.on = null;
    } else if (!me.standing) this.on = null;
    this.last = me.motor.state;
  }

  moveOn(k) {
    const { skill, me } = this;
    this.k = k;
    this.decided = false;
    this.line = me.x + clamp(this.lane * 3 + this.between(-3, 3), -5, 5) * Math.min(1, (this.world.platforms[this.route?.[k + 1]?.piece]?.w || 0) / 20);
    this.stall = 0;
    // Everyone gets a jump a bit wrong. A mistake is a lot wrong. They concentrate after failing a few times in a row.
    this.early = this.between(0, 0.5);
    const mistake = skill.mistake / (1 + this.streak);
    this.slip = this.chance(mistake) ? me.standing ? ['early', 'late', 'short', 'wide'][this.rng.nextInt(4)] : 'late' : null;
    if (this.slip === 'early') this.early = this.between(1.5, 3);
    this.wide = this.slip === 'wide' ? (this.chance(0.5) ? 1 : -1) * this.between(2, 4) : 0;
    if (me.standing && isIsland(me.standing) && this.chance(skill.reaction * 0.5)) this.wait = this.between(0.1, 1) * skill.reaction;
  }

  plan() {
    const { me, world, skill } = this, { platforms } = world, from = me.standing.phase;
    let first = from, last = from + 1;
    while (first > 0 && !platforms[first].gate) first--;
    while (last < platforms.length - 1 && !platforms[last].gate) last++;
    this.route = null;
    if (from >= platforms.length - 1) return;
    const price = (i, seconds) => this.price(platforms[i], seconds);
    let way = findWay(platforms, from, last, first, last, price);
    // Is there a box worth going out of the way for?
    if (way && !me.item && world.storm(me) > 25 && this.chance(skill.greed)) {
      const cost = way[way.length - 1].cost, boxes = platforms.slice(first, last).filter(p => p.item && !p.itemBack && p.phase !== from && p.z > me.z - 3 && far(p, me) < 45 && Math.abs(p.y - me.y) < 4 && !way.some(s => s.piece === p.phase));
      if (boxes.length) {
        const box = boxes[this.rng.nextInt(boxes.length)], there = findWay(platforms, from, box.phase, first, last, price);
        const back = there && findWay(platforms, box.phase, last, first, last, price);
        if (back && there[there.length - 1].cost + back[back.length - 1].cost < cost + 7) way = [...there, ...back.slice(1)];
      }
    }
    this.route = way;
    this.moveOn(0);
  }

  /** Extra seconds a platform is worth avoiding by: what's dangerous, what they dislike, where they fell, and what's missing. */
  price(p, seconds) {
    if (!this.taste.has(p.phase)) this.taste.set(p.phase, this.between(0, 1.6));
    const risk = { solid: 0, crumbling: 0.2, sliding: 0.5, fan: 0.4, hammer: 1, dogs: 2, wall: 0.4 }[p.kind] ?? 0.5;
    const back = p.gone ? HAZARD.crumbleReturn - p.gone : p.stood ? HAZARD.crumbleReturn + 1 : 0;
    return risk + this.taste.get(p.phase) + 1.5 * (this.fails.get(p.phase) || 0) + (back > seconds ? 3 + back - seconds : 0);
  }

  // ---------- Running ----------

  /** Where a spot will be `seconds` from now. */
  live(spot, seconds = 0) {
    const p = this.world.platforms[spot.piece];
    if (p.kind !== 'sliding') return { y: p.y, x: spot.x, z: spot.z };
    const off = slideOffset(this.world.time + seconds, p.phase, p.w);
    return { y: p.y, x: spot.x.map(v => v + off), z: spot.z };
  }

  /** Where to head when they're over the next platform already, coming down a hill for example: whatever comes after it. */
  beyond() {
    const { me } = this, after = this.route.slice(this.k + 2).find(q => !inside(this.live(q), me)) || this.route[this.k + 2];
    const p = this.world.platforms[this.route[this.k + 1].piece];
    if (!after || p.item && !p.itemBack && !me.item) return null; // land on the box first
    const to = into(this.live(after), me, 0.3);
    if (after.axis) to[after.axis] = me[after.axis] + this.along(after) * 6;
    return to;
  }

  /** Where on the next platform to land. */
  landing(next, seconds) {
    const { me } = this, p = this.world.platforms[next.piece], r = this.live(next, seconds), edge = Math.min(1.2, p.w * 0.3, p.l * 0.3);
    if (p.item && !p.itemBack && !me.item) return { x: (r.x[0] + r.x[1]) / 2, z: (r.z[0] + r.z[1]) / 2 };
    const to = into(r, { x: this.line, z: me.z }, edge);
    if (p.kind === 'fan') to.x = Math.min(to.x, p.x); // stay upwind
    return { x: to.x + this.wide, z: to.z };
  }

  steer(go, x, z, most = 1) {
    const { motor, standing } = this.me;
    if (standing?.kind === 'fan') x -= HAZARD.fanSpeed / motor.speed;
    x -= this.world.wind(this.me) / motor.speed; // lean into it
    const l = Math.max(1, Math.hypot(x, z) / most);
    go.mx = x / l;
    go.mz = z / l;
  }

  onGround(go, next) {
    const { me, world } = this, { motor, standing: p } = me;
    this.landed = null;
    if (!next) return this.steer(go, 0, 1);
    if (this.world.storm(me) < 20) { this.wait = 0; this.pace = 1; } // run!
    if (this.wait > 0 && !p.stood && p.kind !== 'dogs') { this.wait -= TICK; return; }
    if (next.axis) return this.toWall(go, next);
    const here = rect(p), to = world.platforms[next.piece], rise = to.y - me.y, speed = motor.speed;
    const flight = fallTime(0, motor.stats.jumpVelocity, Math.min(rise, motor.stats.jumpHeight), motor.gravityFactor), there = this.live(next, flight), goal = this.landing(next, flight);
    const gap = Math.hypot(Math.max(0, there.x[0] - here.x[1], here.x[0] - there.x[1]), Math.max(0, there.z[0] - here.z[1], here.z[0] - there.z[1]));
    const dx = goal.x - me.x, dz = goal.z - me.z, l = Math.hypot(dx, dz) || 1;
    const nextStep = { x: me.x + motor.v.x * 0.05, z: me.z + motor.v.z * 0.05 };
    let way = { x: dx / l, z: dz / l }, most = this.pace, waiting = false;

    if (gap < 0.05 && !to.gone) {
      // Right next to it: walk on, or hop up.
      if (rise > 0.3 && far(me, into(rect(to), me)) < Math.min(1.9, 0.6 + rise) + this.early * 0.5) go.jump = this.slip !== 'late' || this.stall > 0.5;
      // Already over it, on a hill for example: head for whatever comes after.
      const q = rise <= 0.3 && inside(rect(to), me) && this.beyond();
      if (q) { const d = far(q, me) || 1; way = { x: (q.x - me.x) / d, z: (q.z - me.z) / d }; }
      else if (l < 0.3) way = { x: 0, z: 0 };
    } else {
      const reach = maxGap({ ...motor.stats, moveSpeed: speed }, rise), open = overNothing(me, goal, here, there);
      const going = q => q.gone || q.stood && q.stood > crumbleDelay(q.l) - flight - 0.15; // it won't be there in time
      // Hurt runners are slow, so some gaps need a dive at the end. Better that than waiting, above all with dogs about.
      const dare = p.kind === 'dogs' || me.health.current < me.health.max * 0.75 ? 1.25 : 0.92, ready = !going(to) && open < reach * dare;
      const edge = into(here, goal, 0.35), toEdge = far(me, edge);
      const near = toEdge < 3 || !inside({ x: [here.x[0] + 1, here.x[1] - 1], z: [here.z[0] + 1, here.z[1] - 1] }, me);
      if (near) most = 1;
      // Off the nearest point to it, unless going straight there is short enough.
      const cutting = ready && open > gap + 0.8, jumpable = far(me, into(there, me, 0.2)) < reach * Math.max(1, dare);
      if (!ready || cutting) way = toEdge < 0.4 ? cutting ? way : { x: 0, z: 0 } : { x: (edge.x - me.x) / Math.max(cutting ? 0.01 : 1, toEdge), z: (edge.z - me.z) / Math.max(cutting ? 0.01 : 1, toEdge) };
      if (!ready && near) {
        waiting = true;
        this.waited = (this.waited || 0) + TICK;
        // The ground's going, or it's been too long: find another way, or just go for it.
        if (p.stood && going(to) || p.stood > 0.3 || this.waited > 2.5) { this.waited = 0; this.fails.set(next.piece, (this.fails.get(next.piece) || 0) + 1); this.on = null; this.route = null; }
      } else this.waited = 0;
      const fast = Math.hypot(motor.v.x, motor.v.z) || 1, leaving = !inside(here, { x: nextStep.x + motor.v.x / fast * this.early, z: nextStep.z + motor.v.z / fast * this.early });
      const towards = motor.v.x * dx + motor.v.z * dz > 0;
      if (leaving && towards && (ready && jumpable || p.stood > 0.8 && open < reach * 1.1) && this.slip !== 'late') go.jump = true;
      // No time to run to the edge of something that's about to drop.
      if (p.stood > crumbleDelay(p.l) * 0.4 && ready && far(me, into(there, me, 0.3)) < reach * 0.85 && this.slip !== 'late') go.jump = true;
      if (leaving && !inside(here, nextStep) && !(ready && jumpable) && !go.jump && towards) way = { x: -motor.v.x / speed, z: -motor.v.z / speed };
    }
    if (p.kind === 'hammer') way = this.hammer(p, way, go) || way;
    this.steer(go, way.x, way.z, most);
    this.avoid(go, p, goal);
    if (go.jump) this.landed = null;
    if (!waiting) this.unstick(go, way);
  }

  /** Pushing against something, or going nowhere. */
  unstick(go, way) {
    const { motor } = this.me;
    if (Math.hypot(way.x, way.z) > 0.3 && Math.hypot(motor.v.x, motor.v.z) < 2) this.stall += TICK; else this.stall = 0;
    if (this.stall > 0.2 && Math.floor(this.stall / TICK) % 14 === 0) go.jump = true;
    this.idle = Math.hypot(motor.v.x, motor.v.z) < 0.5 ? (this.idle || 0) + TICK : 0;
    if (this.stall > 3 || this.idle > 4) { this.stall = this.idle = 0; this.route = this.on = null; this.taste.clear(); }
  }

  /** Runs up to a wall and jumps at it. */
  toWall(go, next) {
    const { me } = this, { motor } = me, here = rect(me.standing), a = next.axis, c = other(a), way = this.along(next);
    const line = clamp(next[c][0] + next.side * 0.35, here[c][0] + 0.8, here[c][1] - 0.8);
    const across = line - me[c], front = way > 0 ? here[a][1] - me[a] : me[a] - here[a][0];
    const go1 = { [c]: clamp(across, -1, 1), [a]: way * (Math.abs(across) > 0.6 && front < Math.abs(across) + 3 ? (front < 1.5 ? -0.5 : 0) : 1) };
    this.steer(go, go1.x, go1.z);
    this.avoid(go, me.standing, { ...me, [a]: me[a] + way * 5 });
    if (front < 0.1 + Math.abs(motor.v[a]) * 0.05 + Math.min(this.early, 1) && Math.abs(across) < 0.8 && motor.v[a] * way > 2 && this.slip !== 'late') go.jump = true;
    this.unstick(go, go1);
  }

  /** Which way along a wall. */
  along(wall) {
    const i = this.route.indexOf(wall), after = this.route[i + 1], a = wall.axis, middle = s => (s[a][0] + s[a][1]) / 2;
    return after && middle(after) < middle(wall) - 1 && !(middle(wall) > this.me[a] && after.axis) ? -1 : 1;
  }

  onWall(go, next) {
    const { me } = this, { motor } = me, cur = this.route?.[this.k];
    go.mx = motor.along.x;
    go.mz = motor.along.z;
    if (!cur?.axis || !next) { if (motor.time > 1.2) go.jump = true; return; }
    const a = cur.axis, c = other(a), way = motor.along[a];
    const left = way > 0 ? cur[a][1] - me[a] : me[a] - cur[a][0], ahead = way > 0 ? next[a][0] - me[a] : me[a] - next[a][1];
    if (this.slip === 'late') return; // slides off the end
    if (!((next.axis ? ahead < 0.5 : ahead < 4) && motor.time > 0.25 + this.early * 0.1 || motor.time > 1.7 || left < 0.7)) return;
    const room = next.axis ? 9 : cur.side > 0 ? next[c][1] - cur[c][0] : cur[c][0] - next[c][0];
    if (room >= 5) go.jump = true;
  }

  inAir(go, next) {
    const { me, world } = this, { motor } = me, { v } = motor;
    if (motor.state !== 'Normal' || motor.stun > 0) return;
    if (this.slip === 'short' && v.y > 0 && v.y < 6) go.held = false;
    if (next?.axis) {
      const a = next.axis, c = other(a), line = next[c][0] + next.side * 0.3, way = this.route[this.k].axis ? Math.sign(v[a]) || 1 : this.along(next);
      go[`m${c}`] = clamp((line - me[c]) * 1.2, -0.7, 0.7);
      go[`m${a}`] = 0.7 * way;
      if ((next[a][way > 0 ? 1 : 0] - me[a]) * way > 0 && me.y > next.y - 9) return;
    }
    let to = next && !next.axis ? world.platforms[next.piece] : null, time = to ? fallTime(me.y, v.y, to.y, motor.gravityFactor) : 0, goal = to && (inside(rect(to), me) && !to.gone && this.beyond() || this.landing(next, time));
    const short = (p, spot, t) => far(me, into(spot, me)) - motor.speed * t;
    if (!to || to.gone || !time || short(to, this.live(next, time), time) > 0.5) {
      // Off course: head for whatever can still be reached.
      let best = null;
      for (const p of world.platforms) {
        if (p.gone || p.kind === 'wall' || Math.abs(p.z - me.z) > p.l / 2 + 20) continue;
        const t = fallTime(me.y, v.y, p.y, motor.gravityFactor), miss = t ? short(p, rect(p), t) + (p === to ? -0.5 : 0) + (p.y < me.y - 12 ? 1 : 0) : 99;
        if (!best || miss < best.miss) best = { p, t, miss };
      }
      this.lost = !best || best.miss > 1;
      if (best && best.miss < 3) { to = best.p; time = best.t; goal = into(rect(to), next && inside(rect(to), me) ? into(this.live(next), me, 1) : me, Math.min(0.8, to.w / 4)); }
    } else this.lost = false;
    if (!to) { if (!go.mx && !go.mz) go.mz = 1; return; }
    const still = Math.max(0.12, time), wind = me.standing?.kind === 'fan' ? HAZARD.fanSpeed : 0;
    this.steer(go, ((goal.x - me.x) / still - wind) / motor.speed, (goal.z - me.z) / still / motor.speed);
    // About to come up short: throw yourself at it.
    const side = into(this.near(to, next, time), me, 0.2), edge = far(me, side), reach = Math.hypot(v.x, v.z) * time;
    if (this.landed === null && v.y < 0) this.landed = this.chance(this.skill.judge);
    if (this.landed && v.y < -2 && edge > reach + 0.2 && edge < reach * 1.35 + 3.5 && !motor.diveUsed) { go.dive = true; this.steer(go, (side.x - me.x) / edge, (side.z - me.z) / edge); }
  }

  near(p, next, time) { return next && next.piece === p.phase ? this.live(next, time) : rect(p); }

  // ---------- Dodging ----------

  /** Waits for a hammer, or slips past on the side it isn't. Returns the direction to go in, or null to carry on. */
  hammer(p, way, go) {
    const { me, world } = this, { motor } = me, size = hammerScale(p.w), wide = HAZARD.hammerRadius * size + 0.3, dir = Math.sign(way.z) || 1;
    const until = (p.z - me.z) * dir;
    if (until < -wide || until > wide + 9) return null;
    if (this.judged !== p.phase) { this.judged = p.phase; this.sees = this.chance(this.skill.judge); this.look = 0; }
    if (!this.sees) return null;
    this.look -= TICK;
    if (this.look <= 0) {
      this.look = this.skill.reaction / 2;
      const hits = (x, delay) => {
        for (let t = 0; t < 2.6; t += 0.04) {
          const z = me.z + dir * motor.speed * 0.95 * Math.max(0, t - delay), px = me.x + clamp(x - me.x, -motor.speed * t * 0.6, motor.speed * t * 0.6);
          if ((z - p.z) * dir > wide + 0.3) return false;
          const a = hammerSwing(world.time + t, p.phase, p.w), h = HAZARD.hammerLength * size;
          if (Math.hypot(px - p.x - Math.sin(a) * h, me.y + HEIGHT / 2 - p.y - HAZARD.hammerPivot * size + Math.cos(a) * h, z - p.z) < wide + 0.25) return true;
        }
        return false;
      };
      this.pass = null;
      const lanes = [me.x, clamp(me.x - 3, p.x - p.w / 2 + 1, p.x + p.w / 2 - 1), clamp(me.x + 3, p.x - p.w / 2 + 1, p.x + p.w / 2 - 1)];
      for (let delay = 0; delay < 2 && !this.pass; delay += 0.15) { const x = lanes.find(x => !hits(x, delay)); if (x !== undefined) this.pass = { x, delay }; }
    }
    const { pass } = this;
    if (!pass) return null;
    const x = clamp((pass.x - me.x) / 1.5, -0.7, 0.7);
    if (pass.delay < 0.05 || until < wide * 0.6) return { x: Math.abs(pass.x - me.x) > 0.3 ? x : way.x, z: dir };
    go.jump = false;
    const stop = until - wide - 1; // stand just short of it
    return { x, z: dir * clamp(stop, -0.6, 1) };
  }

  /** Goes round hills, bananas, dogs and other runners. */
  avoid(go, p, goal) {
    const { me, world } = this, { motor } = me, l = Math.hypot(go.mx, go.mz);
    if (l < 0.2) return;
    const f = { x: go.mx / l, z: go.mz / l }, side = { x: f.z, z: -f.x };
    const ahead = q => ({ f: (q.x - me.x) * f.x + (q.z - me.z) * f.z, s: (q.x - me.x) * side.x + (q.z - me.z) * side.z });
    const next = this.route?.[this.k + 1];
    let turn = 0;
    // A hill in the way: over it or round it.
    for (const q of world.platforms) {
      const up = q.y - me.y;
      if (up <= 0.3 || up > 2 || q.kind === 'wall' || q.phase === next?.piece || q.gone || Math.abs(q.x - me.x) > q.w / 2 + 6 || Math.abs(q.z - me.z) > q.l / 2 + 6) continue;
      const r = rect(q), step = { x: me.x + f.x * 1.4, z: me.z + f.z * 1.4 }, look = { x: me.x + f.x * 4.5, z: me.z + f.z * 4.5 };
      if (inside(r, goal) || far(me, goal) < 2) continue;
      if (!inside(r, step, 0.4) && !inside(r, look, 0.4)) continue;
      if (!this.hops) { const s = ahead(q).s; turn += (s > 0 ? -1 : 1) * (inside(r, step, 0.4) ? 1.6 : 0.9); }
      if (inside(r, step, 0.4) && up < 1.6) go.jump = true;
    }
    for (const b of world.dangers || []) {
      const at = ahead(b), wide = (b.radius || 0.75) + 0.6;
      if (at.f < 0 || at.f > 4 + wide || Math.abs(at.s) > wide || Math.abs(b.y - me.y) > 3) continue;
      if (this.noticed !== b) { this.noticed = b; this.sidestep = this.chance(this.skill.judge); }
      if (this.sidestep) turn += at.s > 0 ? -0.8 : 0.8;
    }
    // Leave each other some room.
    for (const r of world.racers) {
      if (r === me || Math.abs(r.y - me.y) > 1 || far(r, me) > 1.3) continue;
      const s = ahead(r).s;
      turn += (s > 0 || s === 0 && this.lane > 0 ? -1 : 1) * 0.35;
    }
    if (p.kind === 'dogs') turn += this.dogs(go, ahead);
    if (!turn) return;
    // Not off the edge.
    const x = go.mx + side.x * turn * l, z = go.mz + side.z * turn * l, k = l / Math.hypot(x, z), here = rect(p);
    if (!inside(here, { x: me.x + x * k * 1.2, z: me.z + z * k * 1.2 }) && inside(here, { x: me.x + go.mx * 1.2, z: me.z + go.mz * 1.2 })) return;
    go.mx = x * k;
    go.mz = z * k;
  }

  /** Gets out of, or stops short of, a circle that lightning or a meteor is about to hit. */
  circles(go) {
    const { me, world, skill } = this, { motor, standing: p } = me;
    this.marks = (this.marks || []).filter(k => world.marks.includes(k.m));
    for (const m of world.marks) {
      let seen = this.marks.find(k => k.m === m);
      if (!seen) this.marks.push(seen = { m, wait: skill.reaction * this.between(0.7, 1.3), dodge: this.chance(skill.judge) });
      if ((seen.wait -= TICK) > 0 || !seen.dodge || Math.abs(m.y - me.y) > 4) continue;
      const wide = m.radius + 0.6, v = { x: go.mx * motor.speed, z: go.mz * motor.speed };
      const will = { x: me.x + v.x * m.timeLeft, z: me.z + v.z * m.timeLeft }; // where they're heading
      if (far(will, m) > wide) continue;
      const dx = me.x - m.x, dz = me.z - m.z, l = Math.hypot(dx, dz), here = rect(p);
      // The quickest of the ways out that still leaves ground to stand on.
      const ways = [{ x: me.x, z: me.z }, ...[...Array(8).keys()].map(i => ({ x: me.x + Math.sin(i * Math.PI / 4) * motor.speed * m.timeLeft, z: me.z + Math.cos(i * Math.PI / 4) * motor.speed * m.timeLeft, dir: { x: Math.sin(i * Math.PI / 4), z: Math.cos(i * Math.PI / 4) } }))]
        .filter(w => far(w, m) > wide && inside(here, w, -0.3));
      if (ways.length) {
        const to = ways.sort((a, b) => far(a, will) - far(b, will))[0];
        go.mx = to.dir?.x || 0;
        go.mz = to.dir?.z || 0;
      } else if (l > 0.01 && l < wide) { go.mx = dx / l; go.mz = dz / l; } // off the edge if need be
      else continue;
      go.jump = false;
      return;
    }
  }

  /** Jumps over a dog that's ducking to lunge, if they see it in time. */
  dogs(go, ahead) {
    const { me, world } = this;
    let turn = 0;
    for (const d of world.dogs || []) {
      const away = far(d, me);
      if (away > 5 || d.state === 'Scared') continue;
      if ((d.state === 'Crouch' || d.state === 'Lunge') && away < 3.6) {
        if (this.dog !== d) { this.dog = d; this.duck = this.chance(this.skill.judge) ? this.skill.reaction * this.between(0.3, 1) : 9; }
        this.duck -= TICK;
        if (this.duck <= 0) { go.jump = true; this.dog = null; }
      } else if (this.dog === d) this.dog = null;
      const at = ahead(d);
      if (at.f > 0 && Math.abs(at.s) < 1.5) turn += at.s > 0 ? -0.4 : 0.4;
    }
    return clamp(turn, -0.8, 0.8);
  }

  // ---------- Getting at each other ----------

  meddle(go) {
    const { me, world, skill } = this, { motor } = me;
    if (this.shot) return this.aim(go);
    this.act -= TICK;
    const lost = !me.standing && this.lost && motor.v.y < -4;
    if (this.act > 0 && !lost) return;
    this.act = skill.reaction * this.between(0.5, 1.2);
    if (motor.stun > 0 || motor.state !== 'Normal' || me.effects.frozen) return;
    const others = world.racers.filter(r => r !== me && r.open), seen = others.filter(r => world.sees(me, r));
    const past = r => (r.x - me.x) * motor.facing.x + (r.z - me.z) * motor.facing.z;
    const candidates = list => list.map(r => ({ distance: Math.hypot(far(r, me), r.y - me.y), ahead: r.z > me.z, sinceHit: world.time - (r.hitAt ?? -99), last: r === this.mark }));
    // A shove: someone just in front, and a reason to.
    if (me.canShove && me.standing) {
      const close = others.filter(r => far(r, me) < 1.9 && Math.abs(r.y - me.y) < 1.2 && past(r) > 0.3), i = pickTarget(skill, candidates(close), 3, this.rng);
      if (i >= 0 && this.chance(skill.aggression)) { const r = close[i], l = far(r, me) || 1; go.shove = { x: (r.x - me.x) / l, z: (r.z - me.z) / l }; this.mark = r; this.act += 1; return; }
    }
    if (!me.item) return;
    const weapon = world.weapon(me.item.id);
    if (weapon) {
      if (!me.standing || !this.clearRun() || !this.chance(skill.aggression)) return;
      const inSight = others.filter(r => far(r, me) < Math.min(weapon.range, 70) && world.inSight(weapon, me, r)), i = pickTarget(skill, candidates(inSight), Math.min(weapon.range, 70), this.rng);
      if (i < 0) return;
      this.mark = inSight[i];
      this.shot = { target: inSight[i], time: skill.reaction + this.between(0.3, 0.9), id: me.item.id };
      return;
    }
    const s = this.situation(others, past, lost);
    if (wantsItem(me.item.id, s)) go.use = { way: this.facing(seen) };
  }

  situation(others, past, falling) {
    const { me } = this, near = (list) => list.reduce((least, r) => Math.min(least, far(r, me)), Infinity);
    return {
      health: me.health.current, ahead: near(others.filter(r => r.z > me.z + 1)), behind: near(others.filter(r => r.z < me.z - 0.5 && r.z > me.z - 60)),
      inFront: near(others.filter(r => past(r) > 0.35 * far(r, me) && Math.abs(r.y - me.y) < 2)), near: others.filter(r => far(r, me) < 11 && Math.abs(r.y - me.y) < 4).length,
      grounded: !!me.standing, clear: this.clearRun(), falling, held: this.held,
      danger: ['dogs', 'hammer'].includes(me.standing?.kind) || me.health.sinceHurt < 1.5,
    };
  }

  /** At the nearest runner in front, or straight on. */
  facing(seen) {
    const { me } = this, f = me.motor.facing;
    const to = seen.filter(r => (r.x - me.x) * f.x + (r.z - me.z) * f.z > 0 && far(r, me) < 6).sort((a, b) => far(a, me) - far(b, me))[0];
    return to ? unit({ x: to.x - me.x, y: to.y - me.y, z: to.z - me.z }) : { x: f.x, y: 0, z: f.z };
  }

  /** Is there ground to run on for the next second or so? */
  clearRun() {
    const { me } = this, p = me.standing, f = me.motor.facing;
    return !!p && ['solid', 'fan'].includes(p.kind) && inside(rect(p), { x: me.x + f.x * 7, z: me.z + f.z * 7 });
  }

  /** Will they still be on this platform in so many seconds? Not the time to be aiming otherwise. */
  safeStep(seconds) {
    const { me } = this, { v } = me.motor;
    return !me.standing || me.standing.kind !== 'crumbling' && inside(rect(me.standing), { x: me.x + v.x * seconds, z: me.z + v.z * seconds });
  }

  /** Lines up a shot for a moment, then takes it, a bit off. */
  aim(go) {
    const { shot, me, world, skill } = this, { target } = shot;
    if (me.item?.id !== shot.id || !target.open || me.motor.state !== 'Normal' || me.motor.stun > 0 || !this.safeStep(0.5)) { this.shot = null; return; }
    if ((shot.time -= TICK) > 0) return;
    const w = world.weapon(shot.id);
    if (!world.inSight(w, me, target)) { this.shot = null; return; }
    const from = { x: me.x, y: me.y + 1, z: me.z }, v = target.v || { x: 0, y: 0, z: 0 };
    const distance = Math.hypot(target.x - from.x, target.y - from.y, target.z - from.z), lead = w.speed ? distance / w.speed * this.between(0.6, 1.1) : 0;
    const to = { x: target.x + v.x * lead - from.x, y: target.y + HEIGHT / 2 - from.y, z: target.z + v.z * lead - from.z };
    const speed = Math.hypot(v.x, v.z), turn = aimError(skill, speed, this.rng) * Math.PI / 180, up = aimError(skill, speed, this.rng) * Math.PI / 360;
    const way = { x: to.x * Math.cos(turn) + to.z * Math.sin(turn), y: to.y + Math.hypot(to.x, to.z) * Math.tan(up), z: to.z * Math.cos(turn) - to.x * Math.sin(turn) };
    go.use = { target, way: unit(way), point: { x: from.x + way.x, y: from.y + way.y, z: from.z + way.z } };
    // Another at the same target, or have a rest.
    if (me.item.uses > 1 && this.chance(skill.aggression)) shot.time = Math.max(w.cooldown, skill.reaction) + this.between(0.1, 0.5);
    else { this.shot = null; this.act = this.between(1, 3) / skill.aggression; }
  }
}

const unit = v => { const l = Math.hypot(v.x, v.y, v.z) || 1; return { x: v.x / l, y: v.y / l, z: v.z / l }; };
