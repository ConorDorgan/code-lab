// Run with: node editor/net-test.mjs
import assert from 'node:assert/strict';
import { cleanCode, loopback, MOST, newCode, peerTransport, Room, valid, VERSION } from './net.js';

const settle = (ms = 20) => new Promise(r => setTimeout(r, ms));
const listen = (room, ...types) => {
  const got = Object.fromEntries(types.map(t => [t, []]));
  for (const t of types) room.on(t, m => got[t].push(m));
  return got;
};
const watchAll = room => {
  const seen = [], emit = room.emit.bind(room);
  room.emit = (t, m) => { seen.push(t); emit(t, m); };
  return seen;
};
const rejects = (promise, code) => assert.rejects(promise, e => e.code === code, `expected ${code}`);
const AT = { s: 1, p: [1, 2, 3], v: [0, 0, 0], f: 0, a: 'run', h: 1, o: 1, i: null };
const VEC = [0, 0, 0];

async function lobby(n, net = loopback(), name = 'Host') {
  const host = await Room.host(net, { name });
  const joiners = [];
  for (let i = 0; i < n; i++) joiners.push(await Room.join(net, host.code, { name: `J${i + 1}` }));
  await settle();
  return { net, host, joiners };
}

// Codes and names.
assert.equal(newCode(() => 0), 'BBBBB');
assert.equal(newCode(() => 0.9999), 'ZZZZZ');
assert.match(newCode(), /^[BCDFGHJKLMNPQRSTVWXZ]{5}$/);
assert.equal(cleanCode(' bcd-fg '), 'BCDFG');
for (const bad of ['BCDF', 'BCDFGH', 'BCDFA', 'BCDFGI', 'BCDFGY', '', null]) assert.equal(cleanCode(bad), null, String(bad));

// The validator: clean copies, field limits, no prototype tricks.
assert.ok(valid({ ...AT, t: 'at' }));
assert.equal(valid({ t: 'at', ...AT, p: [NaN, 0, 0] }), null);
assert.equal(valid({ t: 'at', ...AT, p: [20001, 0, 0] }), null);
assert.ok(valid({ t: 'at', ...AT, p: [20000, -20000, 0] }));
assert.equal(valid({ t: 'at', ...AT, v: [501, 0, 0] }), null, 'velocity is limited to 500');
assert.ok(valid({ t: 'at', ...AT, v: [500, -500, 0] }));
assert.equal(valid({ t: 'at', ...AT, a: 'x'.repeat(41) }), null);
assert.equal(valid({ t: 'at', ...AT, h: 1.5 }), null);
assert.equal(valid({ t: 'at', ...AT, o: 128 }), null);
assert.ok(valid({ t: 'at', ...AT, o: 127 }));
assert.equal(valid({ t: 'at', ...AT, s: 1.5 }), null);
assert.equal(valid({ t: 'at', ...AT, i: undefined }), null);
assert.equal(valid({ t: 'at', ...AT, extra: 'x' }).extra, undefined);
assert.equal(valid({ t: 'at', ...AT, from: 'p3' }).from, 'p3');
assert.equal(valid({ t: 'at', ...AT, from: '../x' }).from, undefined);
assert.equal(valid({ t: 'hit', to: 'p3', k: [1, 2], d: 1, s: 1, m: 1 }), null, 'vector needs 3');
assert.equal(valid({ t: 'hit', to: 'x', k: VEC, d: 1, s: 1, m: 1 }), null, 'bad id');
assert.ok(valid({ t: 'hit', to: 'p3', k: [200, -200, 0], d: 200, s: 10, m: 30 }));
for (const bad of [{ k: [201, 0, 0] }, { d: 201 }, { d: -1 }, { s: 11 }, { m: 31 }]) {
  assert.equal(valid({ t: 'hit', to: 'p3', k: VEC, d: 1, s: 1, m: 1, ...bad }), null, JSON.stringify(bad));
}
assert.equal(valid({ t: 'pull', to: 'p3', v: [201, 0, 0] }), null);
assert.ok(valid({ t: 'pull', to: 'p3', v: [200, 0, 0] }));
assert.equal(valid({ t: 'place', to: 'p3', p: VEC, v: [0, 0, -201] }), null);
assert.ok(valid({ t: 'place', to: 'p3', p: [20000, 0, 0], v: VEC }));
assert.equal(valid({ t: 'effect', to: 'p3', name: 'x', time: 11 }), null);
assert.equal(valid({ t: 'done', race: 0, time: 7201, penalty: 0 }), null);
assert.equal(valid({ t: 'done', race: 0, time: 7200, penalty: 601 }), null);
assert.equal(valid({ t: 'finish', id: 'p1', time: 1, penalty: 601 }), null);
assert.ok(valid({ t: 'finish', id: 'p1', time: 7200, penalty: 600 }));
assert.equal(valid({ t: 'end', race: 0, progress: { p1: 0.5, p2: 1 } }).progress.p2, 1);
assert.equal(valid({ t: 'end', race: 0, progress: { p1: 2 } }), null);
assert.equal(valid(JSON.parse('{"t":"end","race":0,"progress":{"__proto__":1}}')), null);
assert.equal(valid({ t: 'end', race: 0, progress: Object.fromEntries(Array.from({ length: 9 }, (_, i) => [`p${i + 1}`, 0])) }), null);
assert.equal(valid({ t: 'room', you: 'p2', players: [{ id: 'p1', name: 'A', colour: '#000000' }] }), null, 'unknown colour');
assert.equal(valid({ t: 'start', seed: '12a', players: ['p1'] }), null);
assert.equal(valid({ t: 'start', seed: '123', players: ['p1', 'p2'] }).seed, '123');
assert.equal(valid({ t: 'hello', name: 'A', v: 'x' }), null);
assert.equal(valid({ t: 'show', kind: 'k'.repeat(17) }), null);
assert.equal(valid({ t: 'show', kind: 'shot', blob: 'x'.repeat(5000) }), null, 'oversized');
assert.deepEqual(valid({ t: 'show', kind: 'shot', dir: [1, 0, 0], hit: { a: null } }), { t: 'show', kind: 'shot', dir: [1, 0, 0], hit: { a: null } });
assert.deepEqual(valid({ t: 'ping', junk: 1 }), { t: 'ping' });
const hostile = JSON.parse('{"t":"pick","index":1,"__proto__":{"polluted":true},"id":"p9"}');
const picked = valid(hostile);
assert.equal(picked.polluted, undefined);
assert.equal({}.polluted, undefined);
assert.equal(picked.id, 'p9', 'id is copied only as a player id');
for (const bad of [{ t: 'constructor' }, { t: '__proto__' }, { t: 'toString' }, { t: 'nope' }, null, [], 'at', { t: 'pick', index: 1.5 }]) assert.equal(valid(bad), null, JSON.stringify(bad));

// Names and the roster.
{
  const net = loopback();
  const host = await Room.host(net, { name: '  \u0001Ann Lee with a very long name  ' });
  assert.equal(host.players[0].name, 'Ann Lee with a v');
  assert.equal((await Room.host(net, { name: '' })).players[0].name, 'Player');
  const a = await Room.join(net, host.code, { name: 'Ann Lee with a very long name' });
  assert.equal(a.players[1].name, 'Ann Lee with a 2', 'duplicate takes a suffix within 16');
  const b = await Room.join(net, host.code, { name: 'Ann Lee with a v 2' });
  assert.equal(b.players[2].name, 'Ann Lee with a 3');
  await settle();
  assert.deepEqual(host.players.map(p => p.id), ['p1', 'p2', 'p3']);
  host.leave(); a.leave(); b.leave();
}

// Eight players, the ninth is refused, colours are distinct.
{
  const { net, host, joiners } = await lobby(MOST - 1);
  assert.equal(host.players.length, MOST);
  assert.equal(new Set(host.players.map(p => p.colour)).size, MOST);
  assert.deepEqual(joiners[3].players.map(p => p.id), host.players.map(p => p.id), 'same order for everyone');
  assert.equal(joiners[3].me, 'p5');
  await rejects(Room.join(net, host.code), 'full');
  host.leave();
}

// Someone leaves before the start: the room is sent again and the colour is free.
{
  const { net, host, joiners: [a, b] } = await lobby(2);
  const seen = listen(a, 'room');
  b.leave();
  await settle();
  assert.deepEqual(host.players.map(p => p.id), ['p1', 'p2']);
  assert.deepEqual(a.players.map(p => p.id), ['p1', 'p2']);
  assert.equal(seen.room.at(-1).players.length, 2);
  const c = await Room.join(net, host.code, { name: 'C' });
  assert.equal(c.me, 'p4', 'ids are not reused');
  assert.equal(new Set(host.players.map(p => p.colour)).size, 3);
  host.leave();
}

// Routing. Play from joiners is ignored until the start, then it goes where the plan says.
{
  const { host, joiners: [a, b] } = await lobby(2);
  const h = listen(host, 'at', 'show', 'hit', 'pull', 'place', 'effect', 'ready', 'done', 'pick');
  const ga = listen(a, 'at', 'show', 'hit', 'pull', 'place', 'effect', 'pick', 'start', 'go', 'end', 'finish');
  const gb = listen(b, 'at', 'show', 'hit', 'pull', 'place', 'effect', 'pick', 'start', 'go', 'end', 'finish', 'ready', 'done');
  const started = listen(host, 'start', 'go', 'finish', 'end');

  a.send('at', AT);
  a.send('hit', { to: 'p3', k: VEC, d: 1, s: 1, m: 1 });
  a.send('ready', { race: 0 });
  a.send('pick', { index: 1 });
  await settle();
  assert.equal(h.at.length + h.hit.length + h.ready.length + h.pick.length + gb.hit.length + gb.pick.length + ga.pick.length, 0, 'play before the start is ignored');

  host.start(42); await settle();
  assert.equal(started.start.length, 1, 'host hears its own start');
  assert.equal(ga.start[0].seed, '42');
  assert.deepEqual(gb.start[0].players, ['p1', 'p2', 'p3']);
  assert.equal(gb.start[0].from, 'p1');

  a.send('at', AT); await settle();
  assert.equal(h.at[0].from, 'p2');
  assert.equal(gb.at[0].from, 'p2');
  assert.equal(ga.at.length, 0, 'at skips the sender');

  host.send('at', AT); await settle();
  assert.equal(ga.at[0].from, 'p1');
  assert.equal(gb.at[1].from, 'p1');
  assert.equal(h.at.length, 1, 'host sends at to others only');

  a.send('show', { kind: 'shot', dir: VEC }); await settle();
  assert.equal(h.show[0].from, 'p2');
  assert.equal(gb.show[0].kind, 'shot');
  assert.equal(ga.show.length, 0);

  a.send('hit', { to: 'p3', k: [1, 0, 0], d: 1, s: 1, m: 1 }); await settle();
  assert.equal(gb.hit[0].from, 'p2');
  assert.equal(h.hit.length, 0, 'hit goes only to the target');
  assert.equal(ga.hit.length, 0);

  a.send('hit', { to: 'p1', k: VEC, d: 1, s: 1, m: 1 }); await settle();
  assert.equal(h.hit.length, 1, 'hit to the host reaches the host');

  host.send('hit', { to: 'p2', k: VEC, d: 2, s: 1, m: 1 }); await settle();
  assert.equal(ga.hit[0].from, 'p1');

  b.send('pull', { to: 'p2', v: VEC }); await settle();
  assert.equal(ga.pull[0].from, 'p3');
  a.send('place', { to: 'p3', p: VEC, v: VEC }); await settle();
  assert.equal(gb.place[0].from, 'p2');
  a.send('effect', { to: 'p3', name: 'frozen', time: 2 }); await settle();
  assert.equal(gb.effect[0].name, 'frozen');

  a.send('ready', { race: 0 }); await settle();
  assert.equal(h.ready[0].from, 'p2');
  assert.equal(gb.ready.length, 0, 'ready is not relayed');
  b.send('done', { race: 0, time: 12.5, penalty: 0 }); await settle();
  assert.equal(h.done[0].time, 12.5);
  assert.equal(gb.done.length, 0, 'done is not relayed');

  host.send('ready', { race: 0 }); await settle();
  assert.equal(h.ready.length, 2, 'host hears its own ready');
  assert.equal(gb.ready.length, 0, 'the host ready goes nowhere but the host');

  a.send('pick', { index: 3 }); await settle();
  for (const g of [h, ga, gb]) {
    assert.equal(g.pick.length, 1);
    assert.equal(g.pick[0].from, 'p2');
    assert.equal(g.pick[0].id, 'p2');
    assert.equal(g.pick[0].index, 3);
  }

  host.send('go', { race: 0 }); await settle();
  host.send('finish', { id: 'p2', time: 10, penalty: 0 }); await settle();
  host.send('end', { race: 0, progress: { p1: 1, p2: 0.5, p3: 0.2 } }); await settle();
  assert.equal(ga.go.length, 1);
  assert.equal(gb.finish[0].id, 'p2');
  assert.equal(gb.end[0].progress.p3, 0.2);
  assert.equal(started.end.length, 1);
  assert.throws(() => a.send('start', { seed: '1', players: ['p1'] }), /cannot send start/i);
  assert.throws(() => a.send('end', { race: 0, progress: {} }), /cannot send end/i);
  assert.throws(() => host.send('room', {}), /cannot send room/i);
  assert.throws(() => host.send('hit', { to: 'p2', k: [1], d: 1, s: 1, m: 1 }), /bad hit/i);
  assert.throws(() => host.start(1), /already started/i);
  assert.throws(() => a.start(1), /only the host/i);
  host.leave();
}

// Wire rules: what a joiner may send, what the joiner accepts, and what gets dropped.
{
  const { host, joiners: [a, b] } = await lobby(2);
  const hostSeen = watchAll(host), bSeen = watchAll(b);
  const bGot = listen(b, 'start', 'hit', 'at');
  await settle();
  hostSeen.length = 0; bSeen.length = 0;

  // Before the start, play from a joiner (and a ping) does nothing.
  a.link.send({ t: 'at', ...AT });
  a.link.send({ t: 'hit', to: 'p3', k: VEC, d: 1, s: 1, m: 1 });
  a.link.send({ t: 'ping' });
  await settle();
  assert.deepEqual(hostSeen, [], 'nothing before the start');
  assert.deepEqual(bSeen, []);

  host.start(1); await settle();
  hostSeen.length = 0; bSeen.length = 0; bGot.start.length = 0;

  // Host-only types from a joiner are ignored.
  a.link.send({ t: 'start', seed: '9', players: ['p1', 'p2'] });
  a.link.send({ t: 'go', race: 0 });
  a.link.send({ t: 'end', race: 0, progress: { p1: 1 } });
  a.link.send({ t: 'finish', id: 'p1', time: 1, penalty: 0 });
  a.link.send({ t: 'room', players: [], you: 'p2' });
  a.link.send({ t: 'left', id: 'p3' });
  a.link.send({ t: 'hello', name: 'Again', v: VERSION });
  await settle();
  assert.deepEqual(hostSeen, [], 'nothing from a joiner reaches the host listeners');
  assert.deepEqual(bSeen, []);
  assert.equal(host.players.length, 3);

  // Forged `from` is replaced by the real sender.
  a.link.send({ t: 'hit', from: 'p3', to: 'p3', k: VEC, d: 1, s: 1, m: 1 });
  await settle();
  assert.equal(bGot.hit[0].from, 'p2');
  bSeen.length = 0;

  // Bad messages are dropped, not delivered.
  const bad = [
    { t: 'at', ...AT, p: [NaN, 0, 0] },
    { t: 'at', ...AT, p: [30000, 0, 0] },
    { t: 'at', ...AT, v: [900, 0, 0] },
    { t: 'at', ...AT, a: 'x'.repeat(41) },
    { t: 'nope' },
    { t: 'hit', to: 'p3' },
    { t: 'hit', to: 'p3', k: VEC, d: 999, s: 1, m: 1 },
    { t: 'show', kind: 'k', blob: 'x'.repeat(5000) },
    { t: '__proto__' },
    null,
    [],
    'at',
  ];
  for (const m of bad) a.link.send(m);
  await settle();
  assert.deepEqual(hostSeen, [], 'bad messages are dropped');
  assert.deepEqual(bSeen, []);

  // The joiner accepts host-only types only from the host, and targeted types only for itself.
  b.fromHost({ t: 'start', seed: '9', players: ['p1'], from: 'p2' });
  assert.equal(bGot.start.length, 0);
  b.fromHost({ t: 'hit', from: 'p1', to: 'p9', k: VEC, d: 1, s: 1, m: 1 });
  assert.equal(bGot.hit.length, 1, 'hit for someone else is dropped');
  b.fromHost({ t: 'hit', from: 'p1', to: 'p3', k: VEC, d: 1, s: 1, m: 1 });
  assert.equal(bGot.hit.length, 2);
  host.leave();
}

// The flood guard: the 121st message in a second is dropped, the joiner stays connected.
{
  let now = 0;
  const net = loopback();
  const host = await Room.host(net, { clock: () => now });
  const raw = await net.join(host.code);
  const at = listen(host, 'at');
  raw.send({ t: 'hello', name: 'Flood', v: VERSION, b: 'dev' });
  await settle();
  host.start(1); await settle();
  for (let i = 0; i < 150; i++) raw.send({ t: 'at', ...AT });
  await settle();
  assert.equal(at.at.length, 119, 'hello is the first of the 120');
  assert.equal(host.players.length, 2);
  now += 1000;
  raw.send({ t: 'at', ...AT });
  await settle();
  assert.equal(at.at.length, 120);
  host.leave();
}

// Joining: the host's answers, and the errors.
{
  const net = loopback();
  const host = await Room.host(net, { name: 'Host', refuseMs: 50 });
  const raw = await net.join(host.code);
  const replies = [];
  raw.onMessage(m => replies.push(m));
  let ended = 0;
  raw.onClose(() => ended++);
  raw.send({ t: 'hello', name: 'Old', v: VERSION + 1 });
  await settle();
  assert.deepEqual(replies, [{ t: 'no', why: 'version' }]);
  raw.send({ t: 'hello', name: 'Again', v: VERSION + 1 });
  await settle();
  assert.equal(replies.length, 1, 'nothing more is answered');
  assert.equal(ended, 0, 'the link stays open for refuseMs so `no` arrives');
  await settle(80);
  assert.equal(ended, 1, 'then it is closed');
  assert.equal(host.players.length, 1);

  const raw2 = await net.join(host.code);
  const replies2 = [];
  raw2.onMessage(m => replies2.push(m));
  raw2.send({ t: 'hello', name: 5, v: VERSION });
  await settle();
  assert.deepEqual(replies2, [], 'malformed hello gets no reply');
  await rejects(Room.join(net, 'BCDFG'), 'missing');
  await rejects(Room.join(net, 'AAAAA'), 'code');

  // A started room: the joiner closes its own link as soon as it reads `no`.
  const late = await Room.host(net);
  late.start(7);
  let joinerClosed = false;
  const spy = { join: async c => { const l = await net.join(c); const close = l.close; l.close = () => { joinerClosed = true; close(); }; return l; } };
  await rejects(Room.join(spy, late.code), 'started');
  assert.equal(joinerClosed, true);
  late.leave();

  // A code in use: three tries, then give up. Other errors stop at once.
  let refusals = 2;
  const flaky = { host: async code => { if (refusals-- > 0) throw Object.assign(new Error('taken'), { code: 'taken' }); return net.host(code); }, join: c => net.join(c) };
  const retried = await Room.host(flaky);
  assert.match(retried.code, /^[BCDFGHJKLMNPQRSTVWXZ]{5}$/);
  refusals = 3;
  await rejects(Room.host(flaky), 'taken');
  await rejects(Room.host({ host: async () => { throw Object.assign(new Error('x'), { code: 'broker' }); } }), 'broker');

  // No answer from the room.
  const silent = { join: async () => ({ send() {}, onMessage() {}, onClose() {}, close() {} }) };
  await rejects(Room.join(silent, 'BCDFG', { timeout: 30 }), 'timeout');
  host.leave(); retried.leave();
}

// Silence: a link that hears nothing for deadMs counts as closed, on either side.
{
  const net = loopback();
  const host = await Room.host(net, { name: 'Host', pingMs: 10, deadMs: 60 });
  const quiet = await net.join(host.code);
  quiet.send({ t: 'hello', name: 'Quiet', v: VERSION, b: 'dev' });
  await settle(20);
  assert.equal(host.players.length, 2);
  await settle(150);
  assert.equal(host.players.length, 1, 'a silent joiner is dropped');

  const deaf = await Room.host(net, { pingMs: 1e6, deadMs: 1e6 });
  const j = await Room.join(net, deaf.code, { pingMs: 10, deadMs: 60 });
  const closed = listen(j, 'closed');
  await settle(150);
  assert.deepEqual(closed.closed, [{ reason: 'host-gone' }]);
  assert.equal(j.closed, true);
  assert.equal(j.timers.size, 0, 'timers are cleared when the link closes');

  // Pings are never emitted to listeners or relayed.
  const busy = await Room.host(net, { pingMs: 5, deadMs: 1e6 });
  const seenHost = watchAll(busy);
  const k = await Room.join(net, busy.code, { pingMs: 5, deadMs: 1e6 });
  const seenJoiner = watchAll(k);
  await settle(60);
  assert.equal(seenHost.includes('ping'), false);
  assert.equal(seenJoiner.includes('ping'), false);
  k.leave();
  busy.leave();
  deaf.leave();
  host.leave();
  assert.equal(host.timers.size, 0);
  assert.equal(busy.timers.size, 0);
}

// Leaving after the start: the rest hear `left`, and the leaver keeps its place in the order.
{
  const { host, joiners: [a, b] } = await lobby(2);
  const aLeft = listen(a, 'left'), hLeft = listen(host, 'left');
  host.start(3); await settle();
  b.leave(); await settle();
  assert.equal(hLeft.left[0].id, 'p3');
  assert.equal(aLeft.left[0].from, 'p1');
  assert.deepEqual(host.players.map(p => p.id), ['p1', 'p2', 'p3']);
  assert.equal(b.closed, true);
  host.leave();
}

// The host leaves: each joiner gets a closed event.
{
  const { host, joiners: [a, b] } = await lobby(2);
  const closedA = listen(a, 'closed'), closedB = listen(b, 'closed');
  host.leave(); host.leave();
  await settle();
  assert.deepEqual(closedA.closed, [{ reason: 'host-gone' }]);
  assert.deepEqual(closedB.closed, [{ reason: 'host-gone' }]);
  assert.equal(a.closed, true);
}

// The host may pick for a player; a joiner's pick is always its own. next goes to everyone, from the host only.
{
  const { host, joiners: [a, b] } = await lobby(2);
  const ga = listen(a, 'pick', 'next'), gb = listen(b, 'pick', 'next'), h = listen(host, 'pick');
  host.start(1); await settle();
  host.send('pick', { id: 'p2', index: 1 }); await settle();
  assert.equal(ga.pick[0].id, 'p2');
  assert.equal(gb.pick[0].id, 'p2');
  assert.equal(ga.pick[0].from, 'p1');
  host.send('pick', { id: 'p9', index: 0 }); await settle();
  assert.equal(gb.pick[1].id, 'p1', 'an id that is not a player is the host');
  host.send('pick', { index: 2 }); await settle();
  assert.equal(gb.pick[2].id, 'p1');
  b.send('pick', { index: 0 }); await settle();
  assert.equal(h.pick.at(-1).id, 'p3');
  a.link.send({ t: 'pick', id: 'p3', index: 0 }); await settle();
  assert.equal(h.pick.at(-1).id, 'p2', 'a forged id from a joiner is replaced');
  host.send('next', { race: 2 }); await settle();
  assert.equal(ga.next[0].race, 2);
  assert.equal(gb.next[0].from, 'p1');
  assert.throws(() => a.send('next', { race: 2 }), /cannot send next/i);
  const hostNext = listen(host, 'next');
  a.link.send({ t: 'next', race: 3 }); await settle();
  assert.equal(hostNext.next.length, 0, 'a joiner cannot load a race');
  assert.equal(gb.next.length, 1);
  host.leave();
}

// reopen: the same group plays again. Players who left are dropped, and joiners see the room start again.
{
  const { net, host, joiners: [a, b] } = await lobby(2);
  host.start(5); await settle();
  assert.equal(a.started, true);
  b.leave(); await settle();
  host.ended = true;
  host.reopen(); await settle();
  assert.deepEqual(host.players.map(p => p.id), ['p1', 'p2']);
  assert.equal(host.started, false);
  assert.equal(host.ended, false);
  assert.equal(a.started, false, 'joiners see a room message and are not started');
  assert.deepEqual(a.players.map(p => p.id), ['p1', 'p2']);
  const c = await Room.join(net, host.code, { name: 'C' });
  assert.equal(c.me, 'p4');
  const seeds = listen(c, 'start');
  host.start(6); await settle();
  assert.equal(seeds.start[0].seed, '6', 'a second match starts');
  assert.throws(() => a.reopen(), /only the host/i);
  host.leave();
}

// A different build is refused with `version`, the same build joins.
{
  const net = loopback();
  const host = await Room.host(net, { name: 'Host', build: 'abc123' });
  await rejects(Room.join(net, host.code, { build: 'def456' }), 'version');
  await rejects(Room.join(net, host.code), 'version');
  const same = await Room.join(net, host.code, { name: 'Same', build: 'abc123' });
  assert.equal(same.me, 'p2');
  host.leave();
}

// Through PeerJS's API, with a fake Peer that works in memory. The real broker is not used.
function fakePeer() {
  const ids = new Map(), made = [];
  const fire = (obj, ev, arg) => obj.ev[ev]?.(arg);
  const conn = () => ({
    open: false, closed: false, ev: {},
    on(e, fn) { this.ev[e] = fn; },
    send(o) { const t = JSON.stringify(o); setTimeout(() => fire(this.peer, 'data', JSON.parse(t)), 0); },
    close() {
      if (this.closed) return;
      this.closed = true;
      fire(this, 'close');
      const p = this.peer;
      setTimeout(() => { if (!p.closed) { p.closed = true; fire(p, 'close'); } }, 0);
    },
  });
  class Peer {
    constructor(id) {
      this.id = id ?? `guest${made.length}`;
      this.ev = {};
      this.destroyed = false;
      this.reconnects = 0;
      made.push(this);
      setTimeout(() => {
        if (this.destroyed) return;
        if (ids.has(this.id)) return fire(this, 'error', { type: 'unavailable-id' });
        ids.set(this.id, this);
        fire(this, 'open');
      }, 0);
    }
    on(e, fn) { this.ev[e] = fn; }
    connect(id) {
      const host = ids.get(id), mine = conn(), theirs = conn();
      mine.peer = theirs; theirs.peer = mine;
      setTimeout(() => {
        if (!host) return fire(this, 'error', { type: 'peer-unavailable' });
        fire(host, 'connection', theirs);
        theirs.open = true; fire(theirs, 'open');
        mine.open = true; fire(mine, 'open');
      }, 0);
      return mine;
    }
    destroy() { if (ids.get(this.id) === this) ids.delete(this.id); this.destroyed = true; }
    reconnect() { this.reconnects++; ids.set(this.id, this); }
    drop() { ids.delete(this.id); fire(this, 'disconnected'); }
  }
  return { Peer, made };
}
{
  let loads = 0;
  const { Peer, made } = fakePeer();
  const transport = peerTransport(async () => Peer, { reconnectMs: 20 });
  peerTransport(async () => { loads++; return Peer; });
  assert.equal(loads, 0, 'PeerJS is not loaded until a room is hosted or joined');

  const host = await Room.host(transport, { name: 'Host' });
  assert.match(host.code, /^[BCDFGHJKLMNPQRSTVWXZ]{5}$/);
  const guest = await Room.join(transport, host.code, { name: 'Guest' });
  assert.equal(guest.me, 'p2');
  const got = listen(guest, 'start');
  host.start(5); await settle(50);
  assert.equal(got.start[0].seed, '5');
  await rejects(Room.join(transport, 'BCDFG'), 'missing');
  await rejects(transport.host(host.code), 'taken');

  // The joiner's peer goes with its link.
  guest.leave(); await settle(50);
  assert.equal(made[1].destroyed, true);
  host.leave();

  // The host reconnects to the broker after it drops, so late joiners can get in.
  const n = made.length;
  const host2 = await Room.host(transport);
  const hostPeer = made[n];
  hostPeer.drop(); await settle(60);
  assert.equal(hostPeer.reconnects, 1);
  const late = await Room.join(transport, host2.code, { name: 'Late' });
  assert.equal(late.me, 'p2');
  host2.leave();
  hostPeer.drop(); await settle(60);
  assert.equal(hostPeer.reconnects, 1, 'no reconnect after leaving');
}

console.log(`OK: ${MOST} players with the ninth refused, all routing rules, play after the start only, limits, validation, names, flood guard, refusal timing, silence and ping, joining, leaving, PeerJS wiring and reconnect with a fake Peer`);
