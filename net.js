// Online rooms: codes, the message rules and the links between players. No DOM, so Node can run it.
// Everything is checked on arrival: malformed, unknown or oversized messages are dropped.
export const VERSION = 1, MOST = 8;

const LETTERS = 'BCDFGHJKLMNPQRSTVWXZ';
const COLOURS = ['#e6194b', '#3cb44b', '#ffe119', '#4363d8', '#f58231', '#911eb4', '#46f0f0', '#f032e6'];
const LIMIT = 4096, FLOOD = 120, WAIT = 15000, RECONNECT = 2000;
const PEER_URL = 'https://cdn.jsdelivr.net/npm/peerjs@1.5.4/+esm';
const PREFIX = 'footrace-';

export function newCode(random = Math.random) {
  let code = '';
  for (let i = 0; i < 5; i++) code += LETTERS[Math.floor(random() * LETTERS.length)];
  return code;
}

export function cleanCode(text) {
  const code = String(text ?? '').toUpperCase().replace(/[^A-Z]/g, '');
  return code.length === 5 && [...code].every(c => LETTERS.includes(c)) ? code : null;
}

const cleanName = text => Array.from(String(text ?? '').replace(/[\u0000-\u001f\u007f]/g, '').trim()).slice(0, 16).join('').trimEnd() || 'Player';

const fail = (code, text) => Object.assign(new Error(text), { code });

// Field checks. Each returns the cleaned value, or undefined when it is not allowed.
const num = (min = -20000, max = 20000) => v => typeof v === 'number' && Number.isFinite(v) && v >= min && v <= max ? v : undefined;
const int = (min, max) => v => Number.isInteger(v) && v >= min && v <= max ? v : undefined;
const text = (max = 40) => v => typeof v === 'string' && v.length <= max ? v : undefined;
const pid = v => typeof v === 'string' && /^p\d{1,6}$/.test(v) ? v : undefined;
const vec = (limit = 20000) => v => Array.isArray(v) && v.length === 3 && v.every(n => num(-limit, limit)(n) !== undefined) ? [...v] : undefined;
const list = (item, max) => v => {
  if (!Array.isArray(v) || v.length > max) return;
  const out = v.map(item);
  return out.includes(undefined) ? undefined : out;
};
const colour = v => COLOURS.includes(v) ? v : undefined;
const digits = v => typeof v === 'string' && /^\d{1,40}$/.test(v) ? v : undefined;
const race = int(0, 999);
const player = p => {
  if (!p || typeof p !== 'object') return;
  const out = { id: pid(p.id), name: text()(p.name), colour: colour(p.colour) };
  return Object.values(out).includes(undefined) ? undefined : out;
};
const progress = v => {
  if (!v || typeof v !== 'object' || Array.isArray(v) || Object.keys(v).length > MOST) return;
  const out = {};
  for (const k of Object.keys(v)) {
    const id = pid(k), n = num(0, 1)(v[k]);
    if (id === undefined || n === undefined) return;
    out[id] = n;
  }
  return out;
};
// Anything a show message carries beyond its kind: plain JSON, small.
const free = (v, depth = 0) => {
  if (v === null || typeof v === 'boolean') return v;
  if (typeof v === 'number') return num()(v);
  if (typeof v === 'string') return text()(v);
  if (depth > 3) return;
  if (Array.isArray(v)) {
    if (v.length > 32) return;
    const out = v.map(x => free(x, depth + 1));
    return out.includes(undefined) ? undefined : out;
  }
  if (typeof v !== 'object') return;
  const keys = Object.keys(v).filter(k => !['__proto__', 'constructor', 'prototype'].includes(k));
  if (keys.length > 16) return;
  const out = {};
  for (const k of keys) {
    const x = free(v[k], depth + 1);
    if (x === undefined) return;
    out[k] = x;
  }
  return out;
};

const RULES = {
  ping: {},
  hello: { name: text(), v: int(0, 1e6), b: text(64) },
  no: { why: v => ['full', 'started', 'version'].includes(v) ? v : undefined },
  room: { players: list(player, MOST), you: pid },
  start: { seed: digits, players: list(pid, MOST) },
  ready: { race },
  go: { race },
  next: { race },
  at: { s: int(0, 1e9), p: vec(), v: vec(500), f: num(), a: text(), h: num(0, 1), o: int(0, 127), i: v => v === null ? null : text()(v) },
  hit: { to: pid, k: vec(200), d: num(0, 200), s: num(0, 10), m: num(0, 30) },
  pull: { to: pid, v: vec(200) },
  place: { to: pid, p: vec(), v: vec(200) },
  effect: { to: pid, name: text(), time: num(0, 10) },
  show: { kind: text(16) },
  done: { race, time: num(0, 7200), penalty: num(0, 600) },
  finish: { id: pid, time: num(0, 7200), penalty: num(0, 600) },
  end: { race, progress },
  pick: { index: int(0, 99) },
  left: { id: pid },
};
const OPTIONAL = { pick: ['id'], hello: ['b'] };

// The clean copy of a message, or null. Only the fields the type allows are copied.
export function valid(message) {
  if (!message || typeof message !== 'object' || Array.isArray(message) || typeof message.t !== 'string') return null;
  if (!Object.hasOwn(RULES, message.t)) return null;
  try { if (JSON.stringify(message).length > LIMIT) return null; } catch { return null; }
  const clean = { t: message.t };
  const from = pid(message.from);
  if (from !== undefined) clean.from = from;
  for (const k of Object.keys(RULES[message.t])) {
    if (message[k] === undefined && OPTIONAL[message.t]?.includes(k)) continue;
    const out = RULES[message.t][k](message[k]);
    if (out === undefined) return null;
    clean[k] = out;
  }
  if (message.t === 'pick' && pid(message.id) !== undefined) clean.id = message.id;
  if (message.t === 'show') {
    for (const k of Object.keys(message)) {
      if (['t', 'kind', 'from'].includes(k) || ['__proto__', 'constructor', 'prototype'].includes(k)) continue;
      const out = free(message[k]);
      if (out === undefined) return null;
      clean[k] = out;
    }
  }
  return clean;
}

const PEER_ERRORS = {
  'unavailable-id': ['taken', 'That room code is in use.'],
  'peer-unavailable': ['missing', 'There is no room with that code.'],
  network: ['broker', 'Could not reach the connection broker.'],
  'server-error': ['broker', 'Could not reach the connection broker.'],
  'socket-error': ['broker', 'Could not reach the connection broker.'],
  'socket-closed': ['broker', 'Could not reach the connection broker.'],
};
const peerError = e => fail(...(PEER_ERRORS[e?.type] || ['connect', 'Could not connect to the other player.']));

const within = (promise, ms) => {
  let timer;
  const late = new Promise((_, bad) => { timer = setTimeout(() => bad(fail('timeout', 'No answer from the room.')), ms); });
  return Promise.race([promise, late]).finally(() => clearTimeout(timer));
};

// Wraps one connection: `deliver` and `ended` are called by the transport, the link is what Room uses.
function channel(send, shut) {
  let onMsg = null, onEnd = null, done = false;
  const queue = [];
  const ch = {
    deliver(m) { if (done) return; if (onMsg) onMsg(m); else queue.push(m); },
    ended() { if (done) return; done = true; onEnd?.(); },
  };
  ch.link = {
    send(o) { if (!done) send(o); },
    close() { if (done) return; ch.ended(); shut(); },
    onMessage(fn) { onMsg = fn; for (const m of queue.splice(0)) fn(m); },
    onClose(fn) { onEnd = fn; },
  };
  return ch;
}

// PeerJS: one peer per player. The host's peer id is `footrace-CODE`. The host keeps its peer on the broker,
// and reconnects after a while if the broker drops it. A joiner's peer goes when its link does.
export function peerTransport(loadPeer = async () => (await import(PEER_URL)).Peer, { reconnectMs = RECONNECT } = {}) {
  const reliable = { reliable: true, serialization: 'json' };
  const opened = peer => new Promise((ok, bad) => {
    peer.on('open', () => ok());
    peer.on('error', e => bad(peerError(e)));
  });
  return {
    async host(code) {
      const Peer = await loadPeer();
      const peer = new Peer(PREFIX + code);
      try { await opened(peer); } catch (e) { peer.destroy(); throw e; }
      const fns = [];
      let gone = false;
      peer.on('connection', conn => {
        const go = () => {
          const ch = channel(o => conn.send(o), () => conn.close());
          conn.on('data', d => ch.deliver(d));
          conn.on('close', () => ch.ended());
          fns.forEach(fn => fn(ch.link));
        };
        if (conn.open) go(); else conn.on('open', go);
      });
      peer.on('disconnected', () => {
        setTimeout(() => { if (!gone) peer.reconnect(); }, reconnectMs);
      });
      return { onPeer: fn => fns.push(fn), close: () => { gone = true; peer.destroy(); } };
    },
    async join(code) {
      const Peer = await loadPeer();
      const peer = new Peer();
      const connected = new Promise((ok, bad) => {
        peer.on('error', e => bad(peerError(e)));
        peer.on('open', () => {
          const conn = peer.connect(PREFIX + code, reliable);
          conn.on('open', () => {
            const ch = channel(o => conn.send(o), () => { conn.close(); peer.destroy(); });
            conn.on('data', d => ch.deliver(d));
            conn.on('close', () => { ch.ended(); peer.destroy(); });
            ok(ch.link);
          });
        });
      });
      try { return await within(connected, WAIT); } catch (e) { peer.destroy(); throw e; }
    },
  };
}

// The same interface in memory. Messages go through JSON and arrive later, in order.
export function loopback({ delay = 0 } = {}) {
  const sessions = new Map();
  const later = fn => setTimeout(fn, delay);
  const pipe = () => {
    let b;
    const a = channel(
      o => { const t = JSON.stringify(o); later(() => b.deliver(JSON.parse(t))); },
      () => later(() => b.ended()),
    );
    b = channel(
      o => { const t = JSON.stringify(o); later(() => a.deliver(JSON.parse(t))); },
      () => later(() => a.ended()),
    );
    return [a.link, b.link];
  };
  return {
    async host(code) {
      if (sessions.has(code)) throw fail('taken', 'That room code is in use.');
      const session = { peers: [], links: [] };
      sessions.set(code, session);
      return {
        onPeer: fn => session.peers.push(fn),
        close: () => { sessions.delete(code); session.links.forEach(l => l.close()); },
      };
    },
    async join(code) {
      const session = sessions.get(code);
      if (!session) throw fail('missing', 'There is no room with that code.');
      const [mine, theirs] = pipe();
      session.links.push(theirs);
      session.peers.forEach(fn => fn(theirs));
      return mine;
    },
  };
}

const ALL = ['start', 'go', 'next', 'finish', 'end', 'pick'];  // host sends to every joiner and to its own listeners
const NOT_SENDER = ['at', 'show'];  // everyone but the sender
const TARGETED = ['hit', 'pull', 'place', 'effect'];  // only the player in `to`
const FROM_HOST = ['room', 'start', 'go', 'next', 'finish', 'end', 'left'];  // joiners accept these only from the host
const HOST_SENDS = [...ALL, ...NOT_SENDER, 'ready', 'done', ...TARGETED];
const PLAYER_SENDS = ['ready', 'done', 'at', 'show', 'pick', ...TARGETED];  // joiners' play; the host takes these only after the start
const REASONS = { full: 'The room is full.', started: 'The race has already started.', version: 'This page is out of date. Reload it.' };

export class Room {
  static async host(transport, { name = '', clock = Date.now, pingMs = 2000, deadMs = 15000, refuseMs = 500, build = 'dev' } = {}) {
    let session = null, code = '';
    for (let tries = 0; tries < 3 && !session; tries++) {
      code = newCode();
      try { session = await transport.host(code); } catch (e) { if (e.code !== 'taken') throw e; }
    }
    if (!session) throw fail('taken', 'Could not find a free room code. Try again.');
    const room = new Room(code, true, { session, clock, pingMs, deadMs, refuseMs, build });
    room.players.push({ id: 'p1', name: room.uniqueName(name), colour: COLOURS[0] });
    session.onPeer(link => room.accept(link));
    return room;
  }

  static async join(transport, code, { name = '', timeout = WAIT, clock = Date.now, pingMs = 2000, deadMs = 15000, build = 'dev' } = {}) {
    const clean = cleanCode(code);
    if (!clean) throw fail('code', 'That is not a room code.');
    const link = await transport.join(clean);
    const room = new Room(clean, false, { link, clock, pingMs, deadMs, build });
    room.beat = room.keepAlive(link, () => link.close());
    link.onMessage(raw => { room.beat.touch(); room.fromHost(raw); });
    link.onClose(() => room.lost());
    const joined = new Promise((ok, bad) => { room.joining = { ok, bad }; });
    link.send({ t: 'hello', name: cleanName(name), v: VERSION, b: build });
    try { await within(joined, timeout); } catch (e) { room.leave(); throw e; }
    return room;
  }

  constructor(code, isHost, { session = null, link = null, clock = Date.now, pingMs = 2000, deadMs = 15000, refuseMs = 500, build = 'dev' } = {}) {
    this.code = code;
    this.isHost = isHost;
    this.me = isHost ? 'p1' : null;
    this.players = [];
    this.started = false;
    this.ended = false;  // set by the page once the whole match is over
    this.closed = false;
    this.session = session;
    this.link = link;
    this.clock = clock;
    this.pingMs = pingMs;
    this.deadMs = deadMs;
    this.refuseMs = refuseMs;
    this.build = build;  // rooms only join the same build: a different site version would give different courses
    this.links = new Map();  // host only: joiner id -> link
    this.nextId = 2;
    this.handlers = new Map();
    this.joining = null;
    this.timers = new Set();
    this.beat = null;
  }

  on(type, fn) {
    if (!this.handlers.has(type)) this.handlers.set(type, new Set());
    this.handlers.get(type).add(fn);
    return () => this.handlers.get(type).delete(fn);
  }

  emit(type, message) {
    const set = this.handlers.get(type);
    if (set) for (const fn of [...set]) fn(message);
  }

  send(type, fields = {}) {
    const allowed = this.isHost ? HOST_SENDS : PLAYER_SENDS;
    if (!allowed.includes(type)) throw new Error(`Cannot send ${type} from here`);
    const m = valid({ ...fields, t: type });
    if (!m) throw new Error(`Bad ${type} message`);
    if (this.isHost) this.relay('p1', m);
    else this.link.send(m);
  }

  start(seed) {
    if (!this.isHost) throw new Error('Only the host can start');
    if (this.started) throw new Error('Already started');
    const m = valid({ t: 'start', seed: String(seed), players: this.players.map(p => p.id) });
    if (!m) throw new Error('Bad seed');
    this.started = true;
    this.relay('p1', m);
  }

  leave() {
    this.stopAll();
    if (this.closed) return;
    this.closed = true;
    if (!this.isHost) { this.link.close(); return; }
    for (const link of this.links.values()) link.close();
    this.links.clear();
    this.session.close();
  }

  // Timers are tracked so that leave() and close can clear them, and unref'd so an idle Node process can exit.
  later(fn, ms) {
    const t = setTimeout(() => { this.timers.delete(t); fn(); }, ms);
    t.unref?.();
    this.timers.add(t);
    return t;
  }

  stopAll() {
    for (const t of this.timers) { clearTimeout(t); clearInterval(t); }
    this.timers.clear();
  }

  // A ping every pingMs. A link that has heard nothing for deadMs counts as closed.
  keepAlive(link, onDead) {
    let heard = this.clock();
    const timer = setInterval(() => {
      link.send({ t: 'ping' });
      if (this.clock() - heard > this.deadMs) onDead();
    }, this.pingMs);
    timer.unref?.();
    this.timers.add(timer);
    const stop = () => { clearInterval(timer); this.timers.delete(timer); };
    return { touch: () => { heard = this.clock(); }, stop };
  }

  // Host: a new link, which must say hello first. A refused link is closed refuseMs later, so `no` arrives.
  accept(link) {
    let id = null, refused = false, bucket = { at: this.clock(), n: 0 };
    const beat = this.keepAlive(link, () => link.close());
    link.onMessage(raw => {
      beat.touch();
      if (refused) return;
      const now = this.clock();
      if (now - bucket.at >= 1000) bucket = { at: now, n: 0 };
      if (++bucket.n > FLOOD) return;
      const m = valid(raw);
      if (!m || m.t === 'ping') return;
      if (id === null) {
        if (m.t !== 'hello') return;
        const why = m.v !== VERSION || (m.b ?? '') !== this.build ? 'version' : this.started ? 'started' : this.players.length >= MOST ? 'full' : null;
        if (why) { refused = true; link.send({ t: 'no', why }); this.later(() => link.close(), this.refuseMs); return; }
        id = `p${this.nextId++}`;
        this.players.push({ id, name: this.uniqueName(m.name), colour: this.colour() });
        this.links.set(id, link);
        this.roomUpdate();
        return;
      }
      if (PLAYER_SENDS.includes(m.t) && this.started) this.relay(id, m);
    });
    link.onClose(() => { beat.stop(); if (id !== null) this.leaving(id); });
  }

  // Host: a message from `from` (a player id, or 'p1' for the host's own sends).
  relay(from, m) {
    const t = m.t;
    m.from = from;
    if (t === 'pick') m.id = from === 'p1' && this.players.some(p => p.id === m.id) ? m.id : from;  // the host may pick for a player
    if (ALL.includes(t)) { this.toJoiners(m); this.emit(t, m); }
    else if (NOT_SENDER.includes(t)) { this.toJoiners(m, from); if (from !== 'p1') this.emit(t, m); }
    else if (t === 'ready' || t === 'done') this.emit(t, m);
    else if (TARGETED.includes(t)) {
      if (m.to === 'p1') this.emit(t, m);
      else this.links.get(m.to)?.send(m);
    }
  }

  toJoiners(m, except = null) {
    for (const [id, link] of this.links) if (id !== except) link.send(m);
  }

  roomUpdate() {
    for (const [id, link] of this.links) link.send({ t: 'room', from: 'p1', players: this.copyPlayers(), you: id });
    this.emit('room', { t: 'room', from: 'p1', players: this.copyPlayers(), you: 'p1' });
  }

  /** Host: the same group can play again. Players who have left are dropped, and everyone gets the room again. */
  reopen() {
    if (!this.isHost) throw new Error('Only the host can reopen');
    this.started = false;
    this.ended = false;
    this.players = this.players.filter(p => p.id === 'p1' || this.links.has(p.id));
    this.roomUpdate();
  }

  leaving(id) {
    if (this.closed || !this.links.delete(id)) return;
    if (!this.started) {
      this.players = this.players.filter(p => p.id !== id);
      this.roomUpdate();
    } else {
      const m = { t: 'left', from: 'p1', id };
      this.toJoiners(m);
      this.emit('left', m);
    }
  }

  // Joiner: messages from the host.
  fromHost(raw) {
    const m = valid(raw);
    if (!m || m.t === 'ping') return;
    if (m.t === 'no') {
      if (!this.joining) return;
      const { bad } = this.joining;
      this.joining = null;
      this.closed = true;
      this.stopAll();
      this.link.close();
      bad(fail(m.why, REASONS[m.why]));
      return;
    }
    if (!m.from || (FROM_HOST.includes(m.t) && m.from !== 'p1')) return;
    if (TARGETED.includes(m.t) && m.to !== this.me) return;
    if (m.t === 'room') {
      this.players = m.players;
      this.me = m.you;
      this.started = false;
      if (this.joining) { this.joining.ok(); this.joining = null; }
    }
    if (m.t === 'start') this.started = true;
    this.emit(m.t, m);
  }

  // Joiner: the connection ended. Before we are in, that is a failed join; after, the host has gone.
  lost() {
    if (this.closed) return;
    this.closed = true;
    this.stopAll();
    if (this.joining) { this.joining.bad(fail('lost', 'Lost the connection to the room.')); this.joining = null; return; }
    this.emit('closed', { reason: 'host-gone' });
  }

  colour() {
    return COLOURS.find(c => !this.players.some(p => p.colour === c));
  }

  uniqueName(raw) {
    const base = cleanName(raw), taken = new Set(this.players.map(p => p.name));
    if (!taken.has(base)) return base;
    for (let n = 2; ; n++) {
      const name = Array.from(base).slice(0, 16 - ` ${n}`.length).join('').trimEnd() + ` ${n}`;
      if (!taken.has(name)) return name;
    }
  }

  copyPlayers() {
    return this.players.map(p => ({ ...p }));
  }
}
