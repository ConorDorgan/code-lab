// Two computers in one online race, joined by a fake room with no network: each one's ghost of the other is what it sees. node ghosts.mjs
import { hooks, load, Play, rules, stage } from './headless.mjs';
const { Ghost } = await load('ghost.js');
const TICK = 1 / 60;
let failed = 0;
const check = (name, ok, extra = '') => { if (!ok) failed++; console.log(ok ? 'ok  ' : 'FAIL', name, extra); };
const flat = (id, ...pieces) => ({ id, name: id, difficulty: 1, decor: [], exit: { x: 0, y: 0, z: 60 }, pieces: pieces.map(p => ({ item: false, ...p })) });
const ISLAND = { kind: 'solid', x: 0, y: 0, z: 25, w: 46, l: 40 };
const PLAYERS = [{ id: 'ann', name: 'Ann', colour: '#ff5a5a' }, { id: 'ben', name: 'Ben', colour: '#5ab4ff' }];
const pos = r => ({ x: r.x, y: r.y, z: r.z }), dist = (a, b) => Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);

/** A fake room for each player. send() reaches the other players' handlers with `from` set. `log` keeps every message. */
function network(ids) {
  const rooms = new Map(), log = [];
  for (const me of ids) {
    const handlers = {};
    rooms.set(me, {
      me, players: PLAYERS, handlers,
      on(type, fn) { (handlers[type] ||= new Set()).add(fn); return () => handlers[type].delete(fn); },
      send(type, fields) {
        log.push({ from: me, type, ...fields });
        for (const [id, room] of rooms) if (id !== me) for (const fn of [...(room.handlers[type] || [])]) fn({ ...fields, from: me });
      },
    });
  }
  return { rooms, log, listeners: () => [...rooms.values()].reduce((n, r) => n + Object.values(r.handlers).reduce((m, s) => m + s.size, 0), 0) };
}

/** Ann and Ben on the same course with the same seed. Each one's Play has the other as a Ghost. */
function duo(pieces = [ISLAND], options = {}) {
  const net = network(PLAYERS.map(p => p.id)), map = flat('a', ...pieces);
  const make = id => new Play(stage(), [map], rules.BASE, hooks(), { goblins: false, seed: 1, ...options, online: { room: net.rooms.get(id), players: PLAYERS, stats: rules.BASE } });
  const A = make('ann'), B = make('ben');
  return { net, A, B, ghostOf: (g, id) => g.opponents.find(o => o.id === id) };
}
const step = (g, n, each) => { for (let i = 0; i < n; i++) { each?.(i); g.A.tick(); g.B.tick(); } };
/** Waits out the countdown, which only starts once both have called begin(). */
function start(g) {
  step(g, 300);
  const before = g.A.race.waiting;
  g.A.race.begin(); g.B.race.begin();
  for (let i = 0; i < 400 && g.A.race.waiting; i++) step(g, 1);
  step(g, 150); // the respawn immunity at the start runs out
  return before;
}
const put = (r, x, y, z) => { r.standing = null; r.pos = { x, y, z }; Object.assign(r.motor.v, { x: 0, y: 0, z: 0 }); };
const sent = (g, from, type, to) => g.net.log.filter(m => m.from === from && m.type === type && (!to || m.to === to)).length;

{ // Same spots on both computers, and they're different.
  const g = duo(), before = start(g);
  const a = [g.A.x, g.ghostOf(g.B, 'ann').x], b = [g.ghostOf(g.A, 'ben').x, g.B.x];
  check('the countdown waits for begin()', before === true);
  check('everyone starts on the same spot on both computers', Math.abs(a[0] - a[1]) < 1e-9 && Math.abs(b[0] - b[1]) < 1e-9, `${a} ${b}`);
  check('two players start on different spots', Math.abs(a[0] - b[0]) > 1, `${a[0].toFixed(2)} ${b[0].toFixed(2)}`);
}
{ // Running: each sees the other where it was 100 ms ago.
  const g = duo(); start(g);
  put(g.A, -6, 0, 20); put(g.B, 6, 0, 20);
  step(g, 30);
  g.A.keys.add('up'); g.B.keys.add('left');
  const hA = [], hB = []; let worst = 0;
  for (let i = 0; i < 120; i++) {
    step(g, 1);
    hA.push(pos(g.A)); hB.push(pos(g.B));
    if (i >= 6) worst = Math.max(worst, dist(pos(g.ghostOf(g.B, 'ann')), hA[i - 6]), dist(pos(g.ghostOf(g.A, 'ben')), hB[i - 6]));
  }
  check('both see each other within 0.3 m while running, 100 ms behind', worst < 0.3, `${worst.toFixed(3)} m`);
  check('the runners really moved', dist(hA[0], hA.at(-1)) > 5 && dist(hB[0], hB.at(-1)) > 5);
}
{ // Shoves: one hit, the friend moves, and a shield on their computer takes it and pops.
  const g = duo(); start(g);
  put(g.A, 0, 0, 20); put(g.B, 1.2, 0, 20); step(g, 60);
  g.A.shove({ x: 1, z: 0 }); step(g, 30);
  check('a shove sends one hit and moves the friend once', sent(g, 'ann', 'hit', 'ben') === 1 && g.B.pos.x > 1.5, `${sent(g, 'ann', 'hit', 'ben')} hits, x ${g.B.pos.x.toFixed(2)}`);
  step(g, 120);
  put(g.A, 0, 0, 20); put(g.B, 1.2, 0, 20); g.B.effects.immune = 0; step(g, 60);
  g.B.effects.shielded = 8; step(g, 60);
  const hp = g.B.health.current, x = g.B.pos.x;
  g.A.shove({ x: 1, z: 0 }); step(g, 60);
  check('a shield on the victim blocks a shove and pops', g.B.effects.shielded === 0 && g.B.effects.covered > 0 && g.B.health.current === hp && Math.abs(g.B.pos.x - x) < 0.5, `${g.B.effects.covered} covered`);
}
{ // A rope pulls the friend towards the thrower.
  const g = duo(); start(g);
  put(g.A, 0, 0, 20); put(g.B, 8, 0, 20); step(g, 60);
  const gap = dist(g.A, g.B);
  g.A.shots.fire(g.A, 'rope_spear', null, { target: g.ghostOf(g.A, 'ben') }); step(g, 150);
  check('a rope pulls the friend towards the thrower', dist(g.A, g.B) < gap - 2, `${gap.toFixed(1)} m to ${dist(g.A, g.B).toFixed(1)} m`);
}
{ // The swapper: both ends move.
  const g = duo(); start(g);
  put(g.A, 0, 0, 20); put(g.B, 0, 0, 26); step(g, 60);
  g.A.pickups.use('swap', g.A); step(g, 30);
  check('the swapper swaps: both ends move', Math.abs(g.A.z - 26) < 0.3 && Math.abs(g.B.z - 20) < 0.3, `A ${g.A.z.toFixed(2)}, B ${g.B.z.toFixed(2)}`);
}
{ // Freezing works on the friend.
  const g = duo(); start(g);
  put(g.A, 0, 0, 20); put(g.B, 0, 0, 26); step(g, 60);
  g.A.pickups.use('freeze_ray', g.A, { x: 0, y: 0, z: 1 }); step(g, 10);
  check('a freeze ray freezes the friend', g.B.effects.frozen > 1 && sent(g, 'ann', 'effect', 'ben') > 0, `${g.B.effects.frozen.toFixed(2)} s`);
}
{ // Storm, dogs and goblin act only here: spy on what they're given.
  const g = duo([ISLAND, { kind: 'dogs', x: 34, y: 0, z: 25, w: 12, l: 12 }], { goblins: true }); start(g);
  put(g.A, -6, 0, 20); put(g.B, 6, 0, 20); step(g, 60);
  const ghost = g.ghostOf(g.A, 'ben'), seen = { storm: [], goblin: [], dogs: [] };
  const ev = g.A.weather.events, stormTick = ev.tick.bind(ev);
  ev.tick = (dt, runners, ...rest) => { seen.storm.push(...runners.map(r => r.id)); return stormTick(dt, runners, ...rest); };
  const rules2 = g.A.goblins.rules, goblinTick = rules2.tick.bind(rules2);
  rules2.tick = (dt, runners, ...rest) => { seen.goblin.push(...runners.map(r => r.id)); return goblinTick(dt, runners, ...rest); };
  for (const { pack } of g.A.systems.find(s => s.packs).packs) { const real = pack.tick.bind(pack); pack.tick = (dt, runners) => { seen.dogs.push(...runners.map(r => r.id)); return real(dt, runners); }; }
  const hp = ghost.health.current, hitsBefore = sent(g, 'ann', 'hit'), effectsBefore = sent(g, 'ann', 'effect');
  g.A.weather.trigger('Lightning');
  g.A.weather.trigger('Meteors');
  step(g, 600);
  check('the storm sees the local runner, but not the friend', seen.storm.includes(g.A) && !seen.storm.includes(ghost), `${seen.storm.length} looks`);
  check('the goblin sees the local runner, but not the friend', seen.goblin.includes(g.A) && !seen.goblin.includes(ghost), `${seen.goblin.length} looks`);
  check('dogs see the local runner, but not the friend', seen.dogs.length > 0 && !seen.dogs.includes(ghost), `${seen.dogs.length} looks`);
  check('nothing here hurts or trips the friend', ghost.health.current === hp && sent(g, 'ann', 'hit') === hitsBefore && sent(g, 'ann', 'effect') === effectsBefore);
}
{ // A crumbling tile under a friend falls on both computers.
  const g = duo([ISLAND, { kind: 'crumbling', x: 0, y: 3, z: 30, w: 8, l: 8 }]); start(g);
  put(g.A, -10, 0, 15); put(g.B, 0, 3, 30); step(g, 30);
  const tileA = g.A.platforms.find(p => p.kind === 'crumbling'), tileB = g.B.platforms.find(p => p.kind === 'crumbling');
  let fellA = false, fellB = false;
  for (let i = 0; i < 900 && !(fellA && fellB); i++) { step(g, 1); fellA ||= tileA.gone > 0; fellB ||= tileB.gone > 0; }
  check('a crumbling tile under a friend falls on both', fellA && fellB, `A ${fellA}, B ${fellB}`);
}
{ // Finishing shows on the other computer.
  const g = duo(); start(g); step(g, 30);
  g.A.done = true; g.A.finish();
  g.net.rooms.get('ann').send('finish', { id: 'ann', time: g.A.took, penalty: 0 });
  const ghost = g.ghostOf(g.B, 'ann');
  check('a finish shows on the others', ghost.done && ghost.took === g.A.took && !ghost.open && g.B.race.order.includes(ghost), `${ghost.took}`);
  g.net.rooms.get('ann').send('finish', { id: 'ann', time: 99, penalty: 0 }); // a repeat
  check('a finish is only counted once', g.B.race.order.length === 1 && ghost.took === g.A.took);
}
{ // Someone who leaves stands still, can't be hit, and is hidden.
  const g = duo(); start(g);
  put(g.B, 0, 0, 20); step(g, 60);
  const ghost = g.ghostOf(g.A, 'ben'), was = pos(ghost);
  g.net.rooms.get('ben').send('left', { id: 'ben' });
  step(g, 60); ghost.draw(TICK);
  check('a player who leaves is hidden, not open and still', !ghost.open && ghost.look.scene.visible === false && ghost.look.plain.visible === false && dist(was, pos(ghost)) < 1e-9);
}
{ // Late and repeated messages do nothing; messages from outside the race are ignored.
  const g = duo(); start(g); put(g.B, 0, 0, 20); step(g, 60);
  const ghost = g.ghostOf(g.A, 'ben'), seq = ghost.seq, was = pos(ghost), hp = ghost.health.current;
  const bad = { p: [50, 0, 50], v: [0, 0, 0], f: 0, a: 'Idle', h: 0, o: 2, i: null };
  ghost.receive({ ...bad, s: seq });
  ghost.receive({ ...bad, s: seq - 3 });
  check('late and repeated at messages are ignored', ghost.seq === seq && dist(was, pos(ghost)) < 1e-9 && ghost.health.current === hp);
  const me = g.net.rooms.get('ann');
  for (const fn of me.handlers.hit) fn({ to: 'ann', from: 'zed', k: [0, 0, 0], d: 50, s: 1, m: 1 });
  check('a hit from someone not in the race is ignored', g.A.health.current === g.A.health.max);
}
{ // A ghost with no news after a message keeps going on its velocity for a quarter second, then stands still.
  const g = duo(); start(g);
  const ghost = new Ghost(g.B, { id: 'zed', name: 'Zed', colour: '#ffffff' }, rules.BASE);
  ghost.receive({ s: 0, p: [0, 0, 0], v: [8, 0, 0], f: 0, a: 'Run', h: 1, o: 1, i: null });
  for (let i = 0; i < 90; i++) ghost.tick();
  check('a ghost goes on for 250 ms, then stands still', Math.abs(ghost.x - 2) < 0.01 && ghost.v.x === 0, `${ghost.x.toFixed(3)} m`);
  ghost.dispose();
}
{ // Stopping the game removes every listener.
  const g = duo(); start(g);
  const before = g.net.listeners();
  g.A.dispose(); g.B.dispose();
  check('after dispose() no listeners remain in the room', before === 14 && g.net.listeners() === 0, `${before} before, ${g.net.listeners()} after`);
}

console.log(failed ? `${failed} failed` : 'All good');
process.exitCode = failed ? 1 : 0;
