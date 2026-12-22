// Run with: node editor/online-test.mjs
// Three computers play a whole match over loopback with a fake clock. Each computer has its own clock offset and the
// Match is compared after every step. Math.random is seeded so the runs can be compared too.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { loopback, Room } from './net.js';
import { MatchSync } from './online-match.js';
import { check, parse } from './rules.js';

const library = parse(readFileSync(new URL('../core/Runtime/Resources/sections.txt', import.meta.url), 'utf8')).filter(m => check(m).ok);
const SEED = '123456789012';
const seeded = seed => { let s = seed; return () => (s = (s * 16807) % 2147483647) / 2147483647; };
const realRandom = Math.random;

const snapshot = s => JSON.stringify({
  race: s.match.race, phase: s.match.phase, rng: String(s.match.rng.state), finished: [...s.match.finished],
  players: s.match.players.map(p => ({ id: p.id, points: p.points, wins: p.wins, last: p.lastPlace, time: p.time, upgrades: p.upgrades.map(u => u.id), offer: p.offer?.map(u => u.id) ?? null })),
});

/** One match. Returns what happened for checking. */
async function match({ delay = 0, seed = SEED, skipDraftFor = 3, names = ['Host', 'Ann', 'Ben'] } = {}) {
  Math.random = seeded(7);
  let T = 0;
  const net = loopback({ delay });
  const wait = () => new Promise(r => setTimeout(r, 40 + 4 * delay));
  const host = await Room.host(net, { name: names[0] });
  const a = await Room.join(net, host.code, { name: names[1] });
  const b = await Room.join(net, host.code, { name: names[2] });
  await wait();
  const rooms = [host, a, b], offsets = [0, 3, -2], logs = [[], [], []], alive = [true, true, true];
  const far = {};
  host.start(seed);
  await wait();
  const syncs = rooms.map((r, i) => new MatchSync(r, library, {
    seed, now: () => T + offsets[i], fire: (...args) => logs[i].push(args), progress: id => far[id] ?? 0, manual: true,
  }));
  const tick = async (skip = []) => {
    for (const i of [0, 1, 2]) if (alive[i] && !skip.includes(i)) syncs[i].tick();
    await wait();
  };
  const advance = async (seconds, skip = []) => { for (let t = 0; t < seconds; t += 0.25) { T += 0.25; await tick(skip); } };
  const same = label => {
    const live = syncs.filter((_, i) => alive[i]).map(snapshot);
    for (const s of live.slice(1)) assert.equal(s, live[0], `${label}: the computers agree`);
  };
  const events = (i, name) => logs[i].filter(([n]) => n === name);

  syncs[0].begin();
  await wait();
  same('start');
  for (let race = 1; race <= 6; race++) {
    // Loading: everyone still here is ready, so the host says go at once.
    assert.equal(events(0, 'raceStarts').at(-1)[2], race, 'race loads');
    const present = events(0, 'raceStarts').at(-1)[3];
    if (race === 2) assert.ok(present.includes('p3'), 'Ben still has a runner in race 2, when he leaves during it');
    if (race >= 3) assert.ok(!present.includes('p3') && present.includes('p2'), `no runner for Ben once he has left (race ${race})`);
    for (let i = 0; i < 3; i++) if (alive[i]) syncs[i].loaded();
    await wait();
    assert.ok(events(0, 'go').some(([, r]) => r === race), `race ${race} is told to go`);
    same(`race ${race} go`);

    // The race. In race 2 Ben leaves while it runs. Ann never finishes in race 1.
    if (race === 2) { rooms[2].leave(); alive[2] = false; await wait(); }
    far.p2 = 0.6; far.p3 = 0.3;
    if (race !== 1) syncs[0].finishedHere(38 + race);
    if (race === 4) { syncs[1].finishedHere(45); syncs[1].finishedHere(46); } // a repeated done
    if (race >= 3 && race !== 2) syncs[1].finishedHere(44 + race);
    await wait();
    same(`race ${race} finishes`);
    if (race === 1) syncs[0].finishedHere(40);
    const overs = events(0, 'over').length;
    for (let i = 0; events(0, 'over').length === overs && i < 400; i++) await advance(0.25);
    assert.ok(events(0, 'over').length === overs + 1 && events(0, 'over').at(-1)[1].race === race, 'the race ends');
    same(`race ${race} over`);

    // A late done after the race is over is ignored.
    if (race === 1) { syncs[1].finishedHere(70); await wait(); same('late done'); }

    // The results come up 2.5 s after the race, the cards 8 s after them. The draft clock starts with the cards.
    const results = events(0, 'results').length, drafts = events(0, 'draft').length;
    for (let i = 0; events(0, 'results').length === results && i < 200; i++) await advance(0.25);
    assert.equal(events(0, 'results').length, results + 1, 'the results come up 2.5 s after the race');
    if (race === 6) { await advance(8); assert.equal(events(0, 'podium').length, 1, 'the podium comes up after the final'); break; }
    for (let i = 0; events(0, 'draft').length === drafts && i < 200; i++) await advance(0.25);
    assert.equal(events(0, 'draft').length, drafts + 1, 'the cards come up 8 s after the results');
    assert.ok(syncs[0].draftLeft() >= 19.5 && syncs[0].draftLeft() <= 20, 'the draft clock starts with the cards, so everyone has all 20 s');
    same(`race ${race} cards`);
    // The draft: each computer picks for itself after 20 s, the host picks index 0 for anyone left after 25 s. In race 3 Ann's
    // computer is not ticked, so she never picks and the host decides for her.
    await advance(31, race === skipDraftFor ? [1] : []);
    same(`race ${race} draft`);
    assert.ok(events(0, 'allPicked').length >= race, 'the draft ends');
    assert.equal(syncs[0].match.race, race + 1, 'the next race is loaded');
  }

  const finalHost = syncs[0].match;
  assert.equal(finalHost.phase, 'Finished');
  assert.equal(host.ended, true, 'the room knows the match is over');
  assert.equal(events(1, 'over').at(-1)[1].final, true);
  for (const i of [0, 1]) assert.equal(syncs[i].match.phase, 'Finished');
  // Ben left in race 2 and was given index 0 straight away in every draft after that: 5 upgrades in all.
  assert.equal(syncs[0].match.player('p3').upgrades.length, 5, 'Ben is given an upgrade in every draft after he left');
  assert.equal(syncs[0].match.player('p2').upgrades.length, 5, 'Ann has 5 upgrades, the one in race 3 forced by the host');
  const out = { snapshots: syncs.map(snapshot), ranOut: events(0, 'over').map(([, o]) => o.ranOut), points: syncs[0].match.players.map(p => p.points) };
  syncs.forEach(s => s.dispose());
  return { ...out, syncs, host, a, b, rooms, logs, alive };
}

// Same match over different message delays and seeded picks: the same result every time.
Math.random = realRandom;
const first = await match({ delay: 0 });
const second = await match({ delay: 3 });
assert.deepEqual(second.snapshots, first.snapshots, 'message delays change nothing');
assert.equal(first.ranOut[0], true, 'race 1 ended on the clock');
assert.equal(first.ranOut[2], false, 'race 3 ended when everyone was in');
Math.random = realRandom;

// Reopen the room and play a second match with the players who are still here.
{
  Math.random = seeded(11);
  const r = first;
  const { host, a } = r;
  host.reopen();
  await new Promise(res => setTimeout(res, 10));
  assert.deepEqual(host.players.map(p => p.id), ['p1', 'p2'], 'Ben is dropped');
  assert.equal(a.started, false);
  host.start('42');
  await new Promise(res => setTimeout(res, 10));
  const T2 = { now: 0 };
  const syncs = [host, a].map((room, i) => new MatchSync(room, library, { seed: '42', now: () => T2.now + [0, 1][i], fire: (...args) => {}, manual: true }));
  syncs[0].begin();
  await new Promise(res => setTimeout(res, 10));
  assert.equal(syncs[1].match.race, 1);
  assert.equal(syncs[1].match.players.length, 2);
  syncs.forEach(s => s.dispose());
  host.leave();
  Math.random = realRandom;
}

// A player who leaves while the race loads doesn't hold it up. Nobody is loaded in time, so the host waits 25 s.
{
  Math.random = seeded(3);
  let T = 0;
  const net = loopback();
  const host = await Room.host(net, { name: 'Host' });
  const a = await Room.join(net, host.code, { name: 'Ann' });
  const b = await Room.join(net, host.code, { name: 'Ben' });
  const logs = [[], [], []];
  host.start('5');
  const syncs = [host, a, b].map((r, i) => new MatchSync(r, library, { seed: '5', now: () => T, fire: (...args) => logs[i].push(args), manual: true }));
  syncs[0].begin();
  await new Promise(res => setTimeout(res, 10));
  b.leave();
  await new Promise(res => setTimeout(res, 10));
  syncs[0].tick();
  assert.ok(!logs[0].some(([n]) => n === 'go'), 'the host waits while Ann is loading');
  syncs[0].loaded();
  syncs[1].loaded();
  await new Promise(res => setTimeout(res, 10));
  assert.ok(logs[0].some(([n]) => n === 'go'), 'go as soon as everyone still here is ready');
  syncs.forEach(s => s.dispose());
  host.leave();
  Math.random = realRandom;
}
{
  Math.random = seeded(4);
  let T = 0;
  const net = loopback();
  const host = await Room.host(net, { name: 'Host' });
  const a = await Room.join(net, host.code, { name: 'Ann' });
  const b = await Room.join(net, host.code, { name: 'Ben' });
  const logs = [[], [], []];
  host.start('6');
  const syncs = [host, a, b].map((r, i) => new MatchSync(r, library, { seed: '6', now: () => T, fire: (...args) => logs[i].push(args), manual: true }));
  syncs[0].begin();
  await new Promise(res => setTimeout(res, 10));
  host.send('pick', { index: 0 }); // not a draft yet: ignored everywhere
  syncs[0].loaded(); syncs[1].loaded();
  await new Promise(res => setTimeout(res, 10));
  assert.ok(!logs[0].some(([n]) => n === 'go'), 'Ben is still loading');
  T = 25;
  syncs[0].tick();
  await new Promise(res => setTimeout(res, 10));
  assert.ok(logs[0].some(([n]) => n === 'go'), 'after 25 s the host says go anyway');
  syncs.forEach(s => s.dispose());
  host.leave();
  Math.random = realRandom;
}

// The host leaves: the joiners are told the match is over.
{
  const net = loopback();
  const host = await Room.host(net, { name: 'Host' });
  const a = await Room.join(net, host.code, { name: 'Ann' });
  const logs = [];
  host.start('7');
  await new Promise(res => setTimeout(res, 10));
  const sync = new MatchSync(a, library, { seed: '7', fire: (...args) => logs.push(args), manual: true });
  host.leave();
  await new Promise(res => setTimeout(res, 10));
  assert.deepEqual(logs.filter(([n]) => n === 'closed'), [['closed', 'host-gone']]);
  sync.dispose();
}

// dispose() clears the timer and the room listeners.
{
  const net = loopback();
  const host = await Room.host(net, { name: 'Host' });
  host.start('9');
  const sync = new MatchSync(host, library, { seed: '9', manual: false });
  sync.dispose();
  assert.equal(sync.offs.length, 0, 'room listeners are removed');
  host.leave();
}

console.log(`OK: three players through a six-race match (one leaves in race 2, one is picked for by the host), the same with message delays, a late and a repeated done, the host leaving, a player leaving while loading, reopen and a second match`);
