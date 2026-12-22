// A copy of core/Runtime/Dogs.cs and Rng.cs. Both sides only use + - * / and square roots on doubles, so
// they match exactly. test.mjs checks them against dogs-recording.txt.

export const DOGS = {
  areaPerDog: 100, min: 2, max: 24, damage: 12, runSpeed: 7, homeSpeed: 4, scaredSpeed: 8, acceleration: 24, notice: 14, lose: 24,
  lungeRange: 3.2, lungeFrom: 2.2, crouchTime: 0.22, crouchSpeed: 0.7, lungeTime: 0.42, lungeSpeed: 11, lungeHop: 0.5, recoverTime: 1,
  biteReach: 0.7, biteHeight: 1, biteGap: 0.55, scareTime: 3, spacing: 1, edge: 0.6, keepSpeed: 0.5, push: 2.5,
};

/** SplitMix64, as in Rng.cs. */
export class Rng {
  constructor(seed) { this.state = BigInt.asUintN(64, BigInt(seed)); }
  next() {
    const mul = (a, b) => BigInt.asUintN(64, a * b);
    this.state = BigInt.asUintN(64, this.state + 0x9E3779B97F4A7C15n);
    let z = this.state;
    z = mul(z ^ (z >> 30n), 0xBF58476D1CE4E5B9n);
    z = mul(z ^ (z >> 27n), 0x94D049BB133111EBn);
    return Number((z ^ (z >> 31n)) >> 11n) / 2 ** 53;
  }
}

export const dogCount = (w, l) => Math.min(DOGS.max, Math.max(DOGS.min, Math.floor(w * l / DOGS.areaPerDog + 0.5)));

export class DogPack {
  /** p: the platform, { x, y, z, w, l }. */
  constructor(p, rng) {
    this.p = p;
    this.tracks = [];
    this.dogs = [];
    const count = dogCount(p.w, p.l), columns = Math.max(1, Math.floor(Math.sqrt(count * p.w / p.l) + 0.5)), rows = Math.ceil(count / columns);
    const w = Math.max(0, p.w - 2 * DOGS.edge), l = Math.max(0, p.l - 2 * DOGS.edge);
    for (let i = 0; i < count; i++) {
      const row = Math.floor(i / columns), inRow = Math.min(columns, count - row * columns);
      const x = p.x - w / 2 + (i % columns + 0.2 + rng.next() * 0.6) * w / inRow;
      const z = p.z - l / 2 + (row + 0.2 + rng.next() * 0.6) * l / rows;
      const speed = DOGS.runSpeed * (0.94 + rng.next() * 0.12), reaction = 0.15 + rng.next() * 0.35;
      this.dogs.push({ state: 'Idle', x, y: p.y, z, home: { x, z }, vx: 0, vz: 0, fx: 0, fz: rng.next() < 0.5 ? -1 : 1, timer: 0, speed, reaction, fear: { x: 0, z: 0 }, bitten: false });
    }
  }

  /** targets: [{ id, x, y, z }], where id can be anything. Returns bites: [{ id, dog, damage, knockback }]. */
  tick(dt, targets) {
    this.watch(dt, targets);
    const bites = [];
    for (const d of this.dogs) this.step(d, dt, bites);
    this.keepApart();
    return bites;
  }

  /** Sends a dog running the given way for a few seconds. */
  scare(d, away, seconds = DOGS.scareTime) {
    const length = Math.sqrt(away.x * away.x + away.z * away.z);
    d.fear = length < 1e-6 ? { x: -d.fx, z: -d.fz } : { x: away.x / length, z: away.z / length };
    enter(d, 'Scared', seconds);
  }

  /** Scares every dog within the radius away from a point, for bangs and blasts. */
  scareNear(point, radius, seconds = DOGS.scareTime) {
    for (const d of this.dogs) {
      const x = d.x - point.x, z = d.z - point.z;
      if (x * x + z * z <= radius * radius) this.scare(d, { x, z }, seconds);
    }
  }

  watch(dt, targets) {
    const { p } = this;
    for (const t of this.tracks) { t.seen = false; t.safe = Math.max(0, t.safe - dt); }
    for (const { id, x, y, z } of targets) {
      let t = this.tracks.find(k => k.id === id);
      if (!t) this.tracks.push(t = { id, x, y, z, safe: 0 });
      const dx = x - t.x, dy = y - t.y, dz = z - t.z, jumped = dx * dx + dy * dy + dz * dz > 1; // it respawned, so that wasn't running
      Object.assign(t, { x, y, z, vx: jumped ? 0 : dx / dt, vy: jumped ? 0 : dy / dt, vz: jumped ? 0 : dz / dt, seen: true });
      // Only runners over the platform count, so dogs never wait at the edge for someone to land.
      t.here = Math.abs(x - p.x) <= p.w / 2 && Math.abs(z - p.z) <= p.l / 2 && y >= p.y - 0.5 && y <= p.y + 6;
    }
    this.tracks = this.tracks.filter(t => t.seen);
  }

  nearest(d) {
    const range = d.state !== 'Idle' && d.state !== 'GoHome' ? DOGS.lose : DOGS.notice;
    let best = null, closest = range * range;
    for (const t of this.tracks) {
      const x = t.x - d.x, z = t.z - d.z, distance = x * x + z * z;
      if (!t.here || distance > closest) continue;
      closest = distance;
      best = t;
    }
    return best;
  }

  step(d, dt, bites) {
    const target = this.nearest(d);
    d.timer = Math.max(0, d.timer - dt);
    let want = { x: 0, z: 0 };
    const toX = target ? target.x - d.x : 0, toZ = target ? target.z - d.z : 0;
    if (d.state === 'Idle') {
      if (target) enter(d, 'Bark', d.reaction);
    } else if (d.state === 'Bark') {
      if (!target) enter(d, 'GoHome');
      else if (d.timer <= 0) enter(d, 'Chase');
      else face(d, toX, toZ);
    } else if (d.state === 'Chase') {
      if (!target) enter(d, 'GoHome');
      // Dogs don't jump at someone on the way up, so hopping all the way across doesn't work.
      else if (Math.sqrt(toX * toX + toZ * toZ) < DOGS.lungeRange && target.vy <= 0.5) enter(d, 'Crouch', DOGS.crouchTime);
      else want = head(target, d, d.speed, 0.7, d.speed);
    } else if (d.state === 'Crouch') {
      if (!target) enter(d, 'GoHome');
      else if (d.timer > 0 && Math.sqrt(toX * toX + toZ * toZ) < DOGS.lungeFrom) { /* a crouching dog creeps no closer, to leave time to react */ }
      else if (d.timer > 0) want = head(target, d, d.speed * DOGS.crouchSpeed, 0.3, d.speed);
      else {
        // The leap's direction is fixed from here on, so it can be dodged.
        const v = head(target, d, DOGS.lungeSpeed, DOGS.lungeTime, DOGS.lungeSpeed);
        d.vx = v.x;
        d.vz = v.z;
        d.bitten = false;
        enter(d, 'Lunge', DOGS.lungeTime);
      }
    } else if (d.state === 'Lunge') {
      if (d.timer <= 0) enter(d, 'Recover', DOGS.recoverTime);
    } else if (d.state === 'Recover') {
      if (d.timer <= 0) enter(d, target ? 'Chase' : 'GoHome');
    } else if (d.state === 'GoHome') {
      const x = d.home.x - d.x, z = d.home.z - d.z, far = Math.sqrt(x * x + z * z), speed = Math.min(DOGS.homeSpeed, far * 4);
      if (target) enter(d, 'Chase');
      else if (far < 0.3) enter(d, 'Idle');
      else want = { x: x / far * speed, z: z / far * speed };
    } else if (d.timer <= 0) enter(d, target ? 'Chase' : 'GoHome');
    else want = { x: d.fear.x * DOGS.scaredSpeed, z: d.fear.z * DOGS.scaredSpeed };

    if (d.state !== 'Lunge') {
      const dx = want.x - d.vx, dz = want.z - d.vz, change = Math.sqrt(dx * dx + dz * dz), most = DOGS.acceleration * dt, k = change <= most ? 1 : most / change;
      d.vx += dx * k;
      d.vz += dz * k;
    }
    if (d.vx * d.vx + d.vz * d.vz > 0.25) face(d, d.vx, d.vz);
    d.x += d.vx * dt;
    d.z += d.vz * dt;
    this.stayOn(d);
    const t = 1 - d.timer / DOGS.lungeTime;
    d.y = this.p.y + (d.state === 'Lunge' ? 4 * DOGS.lungeHop * t * (1 - t) : 0);
    if (d.state === 'Lunge' && !d.bitten) this.bite(d, bites);
  }

  bite(d, bites) {
    for (const t of this.tracks) {
      const x = t.x - d.x, z = t.z - d.z;
      if (!t.here || t.safe > 0 || t.y > this.p.y + DOGS.biteHeight || x * x + z * z > DOGS.biteReach * DOGS.biteReach) continue;
      t.safe = DOGS.biteGap;
      d.bitten = true;
      bites.push({ id: t.id, dog: d, damage: DOGS.damage, knockback: { x: t.vx * DOGS.keepSpeed + d.fx * DOGS.push, y: 0, z: t.vz * DOGS.keepSpeed + d.fz * DOGS.push } });
      return;
    }
  }

  keepApart() {
    const { dogs } = this;
    for (let i = 0; i < dogs.length; i++) for (let j = i + 1; j < dogs.length; j++) {
      const a = dogs[i], b = dogs[j];
      let x = b.x - a.x, z = b.z - a.z, distance = Math.sqrt(x * x + z * z);
      if (distance >= DOGS.spacing) continue;
      const push = (DOGS.spacing - distance) / 2;
      if (distance < 1e-6) { x = 1; z = 0; distance = 1; }
      a.x -= x / distance * push;
      a.z -= z / distance * push;
      b.x += x / distance * push;
      b.z += z / distance * push;
      this.stayOn(a);
      this.stayOn(b);
    }
  }

  stayOn(d) {
    const { p } = this, w = Math.max(0, p.w / 2 - DOGS.edge), l = Math.max(0, p.l / 2 - DOGS.edge);
    d.x = Math.min(p.x + w, Math.max(p.x - w, d.x));
    d.z = Math.min(p.z + l, Math.max(p.z - l, d.z));
  }
}

const enter = (d, state, seconds = 0) => { d.state = state; d.timer = seconds; };

function face(d, x, z) {
  const length = Math.sqrt(x * x + z * z);
  if (length < 1e-6) return;
  d.fx = x / length;
  d.fz = z / length;
}

/** Velocity towards where the target will be when something moving at closingSpeed gets there. */
function head(target, d, speed, mostAhead, closingSpeed) {
  let x = target.x - d.x, z = target.z - d.z;
  const ahead = Math.min(mostAhead, Math.sqrt(x * x + z * z) / closingSpeed);
  x += target.vx * ahead;
  z += target.vz * ahead;
  const length = Math.sqrt(x * x + z * z);
  return length < 1e-6 ? { x: d.fx * speed, z: d.fz * speed } : { x: x / length * speed, z: z / length * speed };
}
