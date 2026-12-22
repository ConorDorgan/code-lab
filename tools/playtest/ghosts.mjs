// Three computers in one online race, on the real rooms from net.js (host and joiners, over loopback) with a fake clock, so
// every message goes through valid(). Each scenario runs with no network delay and with 80 ms. node ghosts.mjs
import { hooks, load, rules, stage, Play } from './headless.mjs';
const { Room, loopback } = await load('net.js'), { Ghost } = await load('ghost.js');
const { WEAPONS, ROPE, middle } = await load('rules-weapons.js'), { PICKUP, IMMUNE } = await load('rules-pickups.js');
const { BASE } = rules;
const TICK_MS = 1000 / 60, P = ['p1', 'p2', 'p3'];
let failed = 0;
const check = (name, ok, extra = '') => { if (!ok) failed++; console.log(ok ? 'ok  ' : 'FAIL', name, extra); };
const flat = (...pieces) => ({ id: 'a', name: 'a', difficulty: 1, decor: [], exit: { x: 0, y: 0, z: 60 }, pieces: pieces.map(p => ({ item: false, ...p })) });
const ISLAND = { kind: 'solid', x: 0, y: 0, z: 25, w: 46, l: 40 }, DOGS = { kind: 'dogs', x: 34, y: 0, z: 25, w: 12, l: 12 };
const dist = (a, b) => Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);
const put = (r, x, y, z) => { r.standing = null; r.pos = { x, y, z }; Object.assign(r.motor.v, { x: 0, y: 0, z: 0 }); };
const ghostOf = (play, id) => play.opponents.find(g => g.id === id);

// ---------- A fake clock: timers fire in order as advance() moves time on ----------
let now = 0, serial = 0;
const timers = [];
globalThis.setTimeout = (fn, ms = 0) => { const t = { fn, at: now + Math.max(0, ms), id: ++serial, unref() {} }; timers.push(t); return t; };
globalThis.setInterval = (fn, ms = 0) => { const t = { fn, at: now + ms, every: ms, id: ++serial, unref() {} }; timers.push(t); return t; };
globalThis.clearTimeout = globalThis.clearInterval = t => { if (t) t.dead = true; };
function advance(ms) {
  const end = now + ms;
  for (;;) {
    let next = null;
    for (const t of timers) if (!t.dead && t.at <= end && (!next || t.at < next.at || (t.at === next.at && t.id < next.id))) next = t;
    if (!next) break;
    now = next.at;
    if (next.every) next.at += next.every; else next.dead = true;
    next.fn();
  }
  now = end;
  for (let i = timers.length - 1; i >= 0; i--) if (timers[i].dead) timers.splice(i, 1);
}
/** Lets a promise settle, moving the fake clock on while it waits. */
async function settle(promise) {
  let state = 'wait', value;
  promise.then(v => { state = 'ok'; value = v; }, e => { state = 'err'; value = e; });
  for (let i = 0; i < 500 && state === 'wait'; i++) { await new Promise(r => setImmediate(r)); advance(1); }
  if (state !== 'ok') throw value ?? new Error('did not settle');
  return value;
}
const sleep = ms => settle(new Promise(r => setTimeout(r, ms)));

// Anything the wire refuses is reported with console.warn. A scenario fails if there was any.
const refused = [];
console.warn = (...a) => refused.push(a.join(' '));

/** Host, Ben and Cy in one race, over loopback with the given delay. Each Play has the other two as Ghosts. */
async function table({ delay = 0, pieces = [ISLAND, DOGS], stats = {}, goblins = false } = {}) {
  const net = loopback({ delay }), clock = () => now, opts = { clock, pingMs: 1e9, deadMs: 1e12 };
  const host = await settle(Room.host(net, { name: 'Ann', ...opts }));
  const ben = await settle(Room.join(net, host.code, { name: 'Ben', ...opts }));
  await sleep(delay + 50);
  const cy = await settle(Room.join(net, host.code, { name: 'Cy', ...opts }));
  await sleep(delay + 50);
  host.start('12345');
  await sleep(delay + 50);
  const rooms = [host, ben, cy], players = host.players.map(p => ({ ...p })), log = [];
  for (const room of rooms) {
    const send = room.send.bind(room);
    room.send = (type, fields = {}) => { log.push({ from: room.me, type, ...fields }); return send(type, fields); };
  }
  const map = flat(...pieces), statsMap = Object.fromEntries(players.map(p => [p.id, stats[p.id] || BASE]));
  const saids = rooms.map(() => ({}));
  const plays = rooms.map((room, i) => new Play(stage(), [map], statsMap[room.me], hooks(saids[i]), {
    goblins, seed: 12345, online: { room, players: players.map(p => ({ ...p })), stats: statsMap, now: () => now },
  }));
  return { rooms, plays, log, saids, ids: rooms.map(r => r.me) };
}
const beat = (plays, n, each) => { for (let i = 0; i < n; i++) { advance(TICK_MS); each?.(i); for (const p of plays) p.tick(); } };
/** The countdown waits for begin(), then runs. Returns whether anybody moved before it. */
function begin(w) {
  beat(w.plays, 300);
  const waiting = w.plays[0].race.waiting;
  w.plays.forEach(p => p.race.begin());
  for (let i = 0; i < 400 && w.plays[0].race.waiting; i++) beat(w.plays, 1);
  beat(w.plays, 150); // the respawn immunity at the start runs out
  return waiting;
}
const sent = (w, from, type, to) => w.log.filter(m => m.from === from && m.type === type && (to === undefined || m.to === to)).length;
const sounds = (w, i) => (w.saids[i].sound || []).map(a => a[0]);

async function scenario(name, delay, body) {
  const before = failed;
  refused.length = 0;
  await body(delay);
  check(`${name}: no message was refused`, refused.length === 0, refused.slice(0, 2).join(' | '));
  console.log(`      (${name}, ${delay} ms: ${failed === before ? 'done' : 'failures above'})`);
}

const scenarios = {
  async spots(delay) {
    const w = await table({ delay }), waiting = begin(w);
    check('the countdown waits for begin()', waiting === true);
    const own = w.plays.map(p => p.x);
    const agree = w.plays.every((p, i) => w.plays.every((q, j) => i === j || Math.abs(ghostOf(q, P[i]).x - own[i]) < 0.01)); // positions go out to 2 decimals
    check('everyone starts on the same spot on every computer', agree, own.map(x => x.toFixed(2)).join(' '));
    check('three players start on three different spots', new Set(own.map(x => x.toFixed(3))).size === 3);
  },

  async running(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(a, -6, 0, 20); put(b, 6, 0, 20); put(c, 0, 0, 30); beat(w.plays, 30);
    a.keys.add('up'); b.keys.add('left');
    const hist = w.plays.map(() => []);
    // Joiners only reach each other through the host, so two hops; anything from the host is one.
    const lag = (i, k) => (100 + (i === 0 || k === 0 ? 1 : 2) * delay) / TICK_MS;
    let worst = 0;
    for (let i = 0; i < 120; i++) {
      beat(w.plays, 1);
      w.plays.forEach((p, k) => hist[k].push({ x: p.x, y: p.y, z: p.z }));
      if (i < 30) continue;
      // What each computer shows of each other one is where it was `lag` ticks ago (100 ms, plus the network).
      const was = (k, t) => { const f = t - Math.floor(t), lo = hist[k][Math.floor(t)], hi = hist[k][Math.floor(t) + 1]; return { x: lo.x + (hi.x - lo.x) * f, y: lo.y + (hi.y - lo.y) * f, z: lo.z + (hi.z - lo.z) * f }; };
      w.plays.forEach((q, j) => w.plays.forEach((p, k) => { if (j !== k) worst = Math.max(worst, dist(ghostOf(q, P[k]), was(k, i - lag(j, k)))); }));
    }
    check(`each sees the others where they were 100 ms + the network ago, within 0.3 m`, worst < 0.3, `${worst.toFixed(3)} m`);
    check('the runners really moved', dist(hist[0][0], hist[0].at(-1)) > 5 && dist(hist[1][0], hist[1].at(-1)) > 5);
  },

  async shoves(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(a, 0, 0, 20); put(b, 1.2, 0, 20); put(c, -20, 0, 30); beat(w.plays, 60);
    a.shove({ x: 1, z: 0 }); beat(w.plays, 60);
    check('a shove sends one hit, to the one in front, and moves them once', sent(w, 'p1', 'hit', 'p2') === 1 && sent(w, 'p1', 'hit', 'p3') === 0 && b.x > 3, `${sent(w, 'p1', 'hit', 'p2')} hits, x ${b.x.toFixed(2)}`);
    check('the one shoved loses the shove damage once', b.health.current === 95, `${b.health.current}`);
  },

  async shield(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b] = w.plays;
    put(a, 0, 0, 20); put(b, 1.2, 0, 20); b.effects.shielded = 8; beat(w.plays, 60);
    check('a friend’s shield shows steady, not flickering', ghostOf(w.plays[2], 'p2').effects.shielded > 1.5 && ghostOf(a, 'p2').effects.shielded > 1.5);
    const hp = b.health.current, x = b.x;
    a.shove({ x: 1, z: 0 }); beat(w.plays, 60);
    check('a shield on the victim blocks a shove and pops', b.effects.covered > 0 && b.health.current === hp && Math.abs(b.x - x) < 0.01, `covered ${b.effects.covered.toFixed(2)}`);
  },

  async rope(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(a, 0, 0, 20); put(b, 8, 0, 20); put(c, 4, 0, 40); beat(w.plays, 60);
    const gap = dist(a, b);
    a.shots.fire(a, 'rope_spear', null, { target: ghostOf(a, 'p2') });
    beat(w.plays, 20);
    check('a friend sees the rope as a line to its target', c.shots.lines.size === 1 && [...c.shots.lines.values()][0].to === ghostOf(c, 'p2'), `${c.shots.lines.size} lines`);
    beat(w.plays, 150);
    check('a rope pulls the friend towards the thrower', dist(a, b) < gap - 2, `${gap.toFixed(1)} m to ${dist(a, b).toFixed(1)} m`);
    check('the rope is only hit once; the rest are pulls', sent(w, 'p1', 'hit', 'p2') === 1 && sent(w, 'p1', 'pull', 'p2') > 0);
    check('the friend’s rope line is gone once the rope is over', c.shots.lines.size === 0);
  },

  async swap(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(a, 0, 0, 20); put(b, 0, 0, 26); put(c, 10, 0, 30); beat(w.plays, 60);
    a.pickups.use('swap', a); beat(w.plays, 30);
    check('the swapper swaps: both ends move', Math.abs(a.z - 26) < 0.3 && Math.abs(b.z - 20) < 0.3, `A ${a.z.toFixed(2)}, B ${b.z.toFixed(2)}`);
    check('a friend sees the swap', sounds(w, 2).includes('swap'));
  },

  async freeze(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(a, 0, 0, 20); put(b, 0, 0, 26); put(c, 10, 0, 30); beat(w.plays, 60);
    a.pickups.use('freeze_ray', a, { x: 0, y: 0, z: 1 }); beat(w.plays, 10);
    check('a freeze ray freezes the friend, and only the friend', b.effects.frozen > 1 && c.effects.frozen === 0, `${b.effects.frozen.toFixed(2)} s`);
    check('the freeze is one message, and no touch first', sent(w, 'p1', 'effect', 'p2') === 1 && w.log.filter(m => m.type === 'effect' && m.name === 'touch' && m.to === 'p2').length === 0);
    check('a friend sees the freeze beam and hears it', sounds(w, 2).includes('freeze'));
    // Shielded: the victim's shield pops, and there is no freeze and no immunity from it.
    b.effects.frozen = 0; b.effects.shielded = 8; beat(w.plays, 200); // the first freeze's immunity runs out
    const before = sent(w, 'p1', 'effect', 'p2');
    a.pickups.use('freeze_ray', a, { x: 0, y: 0, z: 1 }); beat(w.plays, 10);
    check('a shield on the victim takes the freeze and pops', b.effects.frozen === 0 && b.effects.covered > 0 && sent(w, 'p1', 'effect', 'p2') === before + 1);
  },

  async smoke(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(a, 0, 0, 20); put(b, 5, 0, 24); put(c, -5, 0, 28); beat(w.plays, 60);
    a.pickups.use('smoke_bomb', a); beat(w.plays, 30);
    check('a smoke cloud is made on every computer, and is not mine on the others', a.pickups.clouds.length === 1 && a.pickups.clouds[0].mine && b.pickups.clouds.length === 1 && !b.pickups.clouds[0].mine && c.pickups.clouds.length === 1);
    check('the friends’ clouds are where it was made', Math.abs(b.pickups.clouds[0].x - a.x) < 0.01 && Math.abs(b.pickups.clouds[0].z - a.z) < 0.01 && Math.abs(c.pickups.clouds[0].z - a.z) < 0.01);
  },

  async random(delay) {
    const w = await table({ delay, goblins: true }); begin(w);
    const [a, b, c] = w.plays;
    put(a, -6, 0, 20); put(b, 6, 0, 20); put(c, 0, 0, 30); beat(w.plays, 60);
    const seen = { storm: [], goblin: [], dogs: [] }, ghost = ghostOf(a, 'p2');
    const ev = a.weather.events, stormTick = ev.tick.bind(ev);
    ev.tick = (dt, runners, ...rest) => { seen.storm.push(...runners.map(r => r.id)); return stormTick(dt, runners, ...rest); };
    const gob = a.goblins.rules, goblinTick = gob.tick.bind(gob);
    gob.tick = (dt, runners, ...rest) => { seen.goblin.push(...runners.map(r => r.id)); return goblinTick(dt, runners, ...rest); };
    for (const { pack } of a.systems.find(s => s.packs).packs) { const real = pack.tick.bind(pack); pack.tick = (dt, runners) => { seen.dogs.push(...runners.map(r => r.id)); return real(dt, runners); }; }
    const hp = ghost.health.current, hits = sent(w, 'p1', 'hit'), effects = sent(w, 'p1', 'effect');
    a.weather.trigger('Lightning'); a.weather.trigger('Meteors');
    beat(w.plays, 600);
    check('the storm, goblin and dogs see the local runner, not the friend', seen.storm.includes(a) && !seen.storm.includes(ghost) && seen.goblin.includes(a) && !seen.goblin.includes(ghost) && seen.dogs.includes(a) && !seen.dogs.includes(ghost));
    check('nothing from them hurts or trips a friend', ghost.health.current === hp && sent(w, 'p1', 'hit') === hits && sent(w, 'p1', 'effect') === effects);
  },

  async crumble(delay) {
    const w = await table({ delay, pieces: [ISLAND, { kind: 'crumbling', x: 0, y: 3, z: 30, w: 8, l: 8 }] }); begin(w);
    const [a, b] = w.plays;
    put(a, 0, 3, 30); put(b, -10, 0, 15); beat(w.plays, 30);
    const tileA = a.platforms.find(p => p.kind === 'crumbling'), tileB = b.platforms.find(p => p.kind === 'crumbling');
    let fellA = false, fellB = false;
    for (let i = 0; i < 900 && !(fellA && fellB); i++) { beat(w.plays, 1); fellA ||= tileA.gone > 0; fellB ||= tileB.gone > 0; }
    check('a crumbling tile under a friend falls on both computers', fellA && fellB, `A ${fellA}, B ${fellB}`);
  },

  async finish(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    beat(w.plays, 30);
    b.penalty = 2; b.done = true; b.finish();
    const took = b.clock + 2;
    w.rooms[0].send('finish', { id: 'p2', time: b.clock, penalty: 2 });
    beat(w.plays, 10);
    const g = ghostOf(a, 'p2');
    check('a finish shows on the others, with its penalty in the time', g.done && Math.abs(g.took - took) < 1e-9 && !g.open && ghostOf(c, 'p2').done, `took ${g.took?.toFixed(3)}`);
  },

  async tie(delay) {
    const w = await table({ delay }); begin(w);
    const [a] = w.plays;
    w.rooms[0].send('finish', { id: 'p3', time: 5, penalty: 0 });
    w.rooms[0].send('finish', { id: 'p2', time: 5, penalty: 0 });
    beat(w.plays, 10);
    check('a tie goes by the order of players, whichever arrives first', a.race.order.map(r => r.id).join(',') === 'p2,p3', a.race.order.map(r => r.id).join(','));
  },

  async leaving(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(c, 0, 0, 20); beat(w.plays, 60);
    const g = ghostOf(a, 'p3'), was = { x: g.x, y: g.y, z: g.z };
    w.rooms[2].leave();
    await sleep(delay + 50);
    beat(w.plays, 60); g.draw(TICK_MS / 1000);
    check('one who leaves is hidden, not open, and stands still', !g.open && g.look.scene.visible === false && dist(was, g) < 1e-9);
  },

  async junk(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b] = w.plays, g = ghostOf(b, 'p1'), seq = g.seq, was = { x: g.x, y: g.y, z: g.z }, hp = g.health.current;
    g.receive({ s: seq, p: [50, 0, 50], v: [0, 0, 0], f: 0, a: 'Idle', h: 0, o: 2, i: null });
    g.receive({ s: seq - 3, p: [50, 0, 50], v: [0, 0, 0], f: 0, a: 'Idle', h: 0, o: 2, i: null });
    check('late and repeated at messages are ignored', g.seq === seq && dist(was, g) < 1e-9 && g.health.current === hp);
    for (const fn of [...w.rooms[1].handlers.get('hit') || []]) fn({ t: 'hit', to: 'p2', from: 'p9', k: [0, 0, 0], d: 50, s: 1, m: 1 });
    check('a hit from someone not in the race is ignored', b.health.current === b.health.max);
    for (const fn of [...w.rooms[1].handlers.get('show') || []]) fn({ t: 'show', from: 'p1', kind: 'use', item: 'nothing', p: 'oops' });
    for (const fn of [...w.rooms[1].handlers.get('show') || []]) fn({ t: 'show', from: 'p1', kind: 'shot', w: 'bogus' });
  },

  async banana(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(a, 0, 0, 20); put(c, -20, 0, 30); beat(w.plays, 30);
    a.pickups.use('banana', a); beat(w.plays, 30);
    const seen = b.pickups.bananas.find(x => x.by === 'p1');
    check('a friend sees the banana', !!seen && c.pickups.bananas.some(x => x.by === 'p1'), `${!!seen}`);
    put(b, seen.x, 0, seen.z); beat(w.plays, 30);
    check('the one who trips is tripped, once, and says so', b.health.current === b.health.max - PICKUP.banana.damage && sent(w, 'p2', 'show') >= 1 && w.log.some(m => m.type === 'show' && m.kind === 'slip' && m.from === 'p2'));
    check('the banana is gone everywhere', a.pickups.bananas.length === 0 && c.pickups.bananas.length === 0 && b.pickups.bananas.length === 0);
    check('nobody else is hit by it', sent(w, 'p1', 'hit') === 0 && sent(w, 'p3', 'hit') === 0 && sent(w, 'p2', 'hit', 'p1') === 0);
  },

  async fist(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(a, 0, 0, 20); put(b, 0, 0, 22); put(c, 10, 0, 30); beat(w.plays, 60);
    a.pickups.use('giant_fist', a, { x: 0, y: 0, z: 1 }); beat(w.plays, 30);
    check('a giant fist hits the friend once, for its damage', sent(w, 'p1', 'hit', 'p2') === 1 && sent(w, 'p1', 'hit', 'p3') === 0 && b.health.current === b.health.max - PICKUP.fist.damage, `${b.health.current}`);
    check('a friend sees the fist', sounds(w, 2).includes('shove_whoosh'));
  },

  async horn(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b] = w.plays;
    put(a, 0, 0, 20); put(b, 3, 0, 22); beat(w.plays, 60);
    b.give('banana'); beat(w.plays, 5);
    let peak = 0;
    a.pickups.use('air_horn', a); beat(w.plays, 30, () => { peak = Math.max(peak, b.pos.y); });
    check('an air horn knocks the friend up, once, and out of their hands', sent(w, 'p1', 'hit', 'p2') === 1 && b.item === null && peak > 0.5, `peak ${peak.toFixed(2)}`);
  },

  async trampoline(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b] = w.plays;
    put(a, 0, 0, 20); put(b, 1.5, 0, 20); beat(w.plays, 60);
    a.bounce(); beat(w.plays, 30);
    check('a trampoline throws a friend near it, once', sent(w, 'p1', 'hit', 'p2') === 1 && b.pos.y > 0.5, `${sent(w, 'p1', 'hit', 'p2')} hits`);
  },

  async weapons(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    put(a, 0, 0, 20); put(c, 10, 0, 30); beat(w.plays, 60);
    const at = () => middle(ghostOf(a, 'p2'));
    for (const id of ['pistol', 'bow', 'sniper']) { put(b, 0, 0, 25); beat(w.plays, 150); a.shots.fire(a, id, at(), { aimed: true }); beat(w.plays, 100); }
    check('a pistol, a bow and a sniper each hit the friend once', sent(w, 'p1', 'hit', 'p2') === 3 && sent(w, 'p1', 'hit', 'p3') === 0, `${sent(w, 'p1', 'hit', 'p2')} hits`);
    check('and each does its damage, from the three of them', b.health.current === b.health.max - WEAPONS.pistol.damage - WEAPONS.bow.damage - WEAPONS.sniper.damage, `${b.health.current}`);
  },

  async health(delay) {
    const w = await table({ delay, stats: { p2: { ...BASE, maxHealth: 150 } } }); begin(w);
    const [a, b] = w.plays;
    b.health.hurt(30); beat(w.plays, 30);
    const g = ghostOf(a, 'p2');
    check('a friend with a different max health shows their own', g.health.max === 150 && Math.abs(g.health.current - 120) < 0.5, `${g.health.current}/${g.health.max}`);
  },

  async clockStops(delay) {
    const w = await table({ delay }); begin(w);
    const [a, b, c] = w.plays;
    for (let i = 0; i < 60; i++) { advance(TICK_MS); w.plays.forEach(p => p.frame(1 / 60)); }
    for (let i = 0; i < 180; i++) { advance(TICK_MS); a.frame(1 / 60); b.frame(1 / 60); }
    const behind = a.sync.ticks - c.sync.ticks;
    let worst = 0, frames = 0;
    while (frames < 20 && Math.abs(a.sync.ticks - c.sync.ticks) > 1) {
      const before = c.sync.ticks;
      advance(TICK_MS); a.frame(1 / 60); b.frame(1 / 60); c.frame(1 / 60);
      worst = Math.max(worst, c.sync.ticks - before); frames++;
    }
    check('a player whose frames stop for 3 seconds is 3 seconds behind', behind > 170, `${behind} ticks`);
    check('it catches up within a few frames, 30 ticks a frame at most', Math.abs(a.sync.ticks - c.sync.ticks) <= 1 && worst <= 30, `${frames} frames, ${Math.abs(a.sync.ticks - c.sync.ticks)} apart`);
  },

  async dispose(delay) {
    const w = await table({ delay }); begin(w);
    w.plays.forEach(p => p.dispose());
    check('after dispose() no listeners remain in any room', w.rooms.every(r => [...r.handlers.values()].every(set => set.size === 0)));
  },
};

// Runs each scenario with no delay and with 80 ms, on fresh rooms.
for (const delay of [0, 80]) {
  for (const [name, body] of Object.entries(scenarios)) await scenario(name, delay, body);
}
console.log(failed ? `${failed} failed` : 'All good');
process.exitCode = failed ? 1 : 0;
