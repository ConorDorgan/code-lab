// An online match in step on every computer. No DOM, so Node can run it. The Match changes only on messages from the
// room, which reach everyone in the same order. The host sends the orders (next, go, end, and any picks it has to make).
// Times here are seconds on `now()`, which the page or a test gives. Nothing here reads match.rng: the Match does that.
import { DRAFT_TIME, Match, OVERTIME } from './rules-match.js';

const TICK = 250, LOAD_WAIT = 25, NEXT_WAIT = 4, STRAGGLER = 5, CHEER = 2.5, RESULTS = 8;  // seconds: the results come up after the race, the cards after them

export class MatchSync {
  /**
   * room: a Room that has started. library: the sections that pass check(), in file order. seed: digits, as sent in start.
   * now(): seconds. fire(name, ...args): told what happened, for the page. progress(id): 0 to 1, how far a runner got.
   * manual: no timer, so a test calls tick() itself.
   */
  constructor(room, library, { seed, now = () => performance.now() / 1000, fire = () => {}, progress = () => 0, manual = false } = {}) {
    Object.assign(this, { room, library, now, fire, progress, isHost: room.isHost });
    this.match = new Match(room.players.map(p => p.id), Number(seed), library);
    Object.assign(this, { loading: null, racing: false, overAt: null, draftAt: null, sentPick: null, forcedFor: null, lastLeft: undefined, course: null, due: [], gone: new Set() });
    this.offs = [
      room.on('next', m => this.onNext(m)),
      room.on('go', m => this.onGo(m)),
      room.on('ready', m => this.onReady(m.from, m)),
      room.on('finish', m => this.onFinish(m)),
      room.on('done', m => this.onDone(m.from, m)),
      room.on('end', m => this.onEnd(m)),
      room.on('pick', m => this.onPick(m)),
      room.on('left', m => this.onLeft(m.id)),
      room.on('closed', e => this.fire('closed', e.reason)),
    ];
    this.timer = manual ? null : setInterval(() => this.tick(), TICK);
    this.timer?.unref?.();
  }

  get present() { return this.match.players.filter(p => !this.gone.has(p.id)); }

  /** Host: the first race is loaded. Everyone else waits for it. */
  begin() {
    if (this.isHost) this.room.send('next', { race: this.match.race });
  }

  /** The page's Play for this race is loaded and waiting at the start. */
  loaded() {
    if (!this.loading) return;
    const race = this.loading.race;
    if (this.isHost) this.onReady(this.room.me, { race });
    else this.room.send('ready', { race });
  }

  /** This computer's player crossed the line, or the storm added seconds. time is the race clock. */
  finishedHere(time, penalty = 0) {
    const data = { race: this.match.race, time, penalty };
    if (this.isHost) this.onDone(this.room.me, data);
    else this.room.send('done', data);
  }

  /** This computer's player takes upgrade index from their offer. Returns false if there is nothing to take. */
  pickHere(index) {
    const me = this.match.players.find(p => p.id === this.room.me);
    if (!me?.offer?.[index]) return false;
    this.room.send('pick', { index });
    return true;
  }

  /** Seconds left in this draft, or null when there is no draft. */
  draftLeft() { return this.draftAt === null ? null : Math.max(0, DRAFT_TIME - (this.now() - this.draftAt)); }

  /** Runs the timers. The page calls this every 250 ms unless manual is set. */
  tick() {
    const real = this.now(), m = this.match;
    this.runDue(real);
    if (this.isHost) {
      if (this.loading && real - this.loading.at >= LOAD_WAIT) this.checkGo(true);
      if (this.racing) {
        const over = this.overAt !== null && real - this.overAt >= OVERTIME;
        if (over || this.present.every(p => m.finished.has(p.id))) this.endRace();
      }
    }
    if (m.phase === 'Drafting' && this.draftAt !== null) this.draft(real);
    const left = this.racing && this.overAt !== null ? Math.max(0, Math.ceil(OVERTIME - (real - this.overAt))) : null;
    if (left !== this.lastLeft) { this.lastLeft = left; this.fire('left', left); }
  }

  dispose() {
    clearInterval(this.timer);
    this.offs.forEach(off => off());
    this.offs = [];
    this.due = [];
  }

  after(seconds, run) { this.due.push({ at: this.now() + seconds, run }); }

  runDue(real) {
    for (const d of this.due.filter(d => d.at <= real)) { this.due.splice(this.due.indexOf(d), 1); d.run(); }
  }

  // ---------- Loading and the countdown ----------

  onNext({ race }) {
    const m = this.match;
    if (race !== m.race || m.phase !== 'ReadyToRace') return;
    this.course = m.startRace();
    this.loading = { race, ready: new Set(), at: this.now(), sent: false };
    this.racing = false;
    this.overAt = null;
    this.lastLeft = undefined;
    this.fire('raceStarts', this.course, race, this.present.map(p => p.id));  // only those still here get a runner
  }

  onReady(from, { race }) {
    if (!this.isHost || !this.loading || race !== this.loading.race) return;
    this.loading.ready.add(from);
    this.checkGo(false);
  }

  /** Host: go once everyone still here is ready, or when the wait runs out. */
  checkGo(force) {
    const L = this.loading;
    if (!this.isHost || !L || L.sent) return;
    if (force || this.present.every(p => L.ready.has(p.id))) {
      L.sent = true;
      this.room.send('go', { race: L.race });
    }
  }

  onGo({ race }) {
    if (!this.loading || race !== this.loading.race) return;
    this.loading = null;
    this.racing = true;
    this.fire('go', race);
  }

  // ---------- The race ----------

  onFinish({ id, time, penalty }) {
    const m = this.match;
    if (!this.racing || m.phase !== 'Racing' || m.finished.has(id)) return;
    m.finish(id, time, penalty);
    if (!m.finished.has(id)) return;  // too late for the race
    this.overAt ??= this.now();
    const mine = m.finished.get(id), place = [...m.finished.values()].filter(t => t < mine).length + 1;
    this.fire('finished', id, place, penalty);
  }

  /** Host: a player's own finish. Accepted only while the race runs, and within OVERTIME of the first finish. */
  onDone(from, { race, time, penalty }) {
    if (!this.isHost || !this.racing || race !== this.match.race || this.match.finished.has(from)) return;
    if (this.overAt !== null && this.now() - this.overAt > OVERTIME) return;
    const endsAt = this.match.endsAt;
    this.room.send('finish', { id: from, time: endsAt === null ? time : Math.min(time, endsAt), penalty });
  }

  /** Host: the race is over. Everyone who is still racing gets their progress. */
  endRace() {
    if (!this.racing) return;
    const race = this.match.race;
    const progress = Object.fromEntries(this.match.players.map(p => [p.id, Math.min(1, Math.max(0, Number(this.progress(p.id)) || 0))]));
    this.room.send('end', { race, progress });
  }

  onEnd({ race, progress }) {
    const m = this.match;
    if (!this.racing || race !== m.race || m.phase !== 'Racing') return;
    this.racing = false;
    const ranOut = this.present.some(p => !m.finished.has(p.id));
    m.endRace(id => progress[id] ?? 0);
    const final = m.phase === 'Finished';
    if (final) this.room.ended = true;
    this.fire('over', { ranOut, race, final, progress });
    this.after(CHEER, () => this.fire('results', { race, final }));
    this.after(CHEER + RESULTS, () => this.nextScreen(final));
  }

  /** The cards (or the podium) come up. The draft clock starts here, so everyone gets the full DRAFT_TIME. */
  nextScreen(final) {
    if (final) { this.fire('podium'); return; }
    this.sentPick = null;
    this.forcedFor = null;
    this.autoPicks();
    this.fire('draft');  // the cards are on the screen when this returns
    this.draftAt = this.now();
  }

  // ---------- Draft ----------

  /** After DRAFT_TIME each computer picks at random for its own player. The host picks index 0 for anyone left after DRAFT_TIME + STRAGGLER. */
  draft(real) {
    const m = this.match, elapsed = real - this.draftAt, me = m.players.find(p => p.id === this.room.me);
    if (elapsed >= DRAFT_TIME && me?.offer && this.sentPick !== m.race) {
      this.sentPick = m.race;
      this.pickHere(Math.floor(Math.random() * me.offer.length));
    }
    if (this.isHost && elapsed >= DRAFT_TIME + STRAGGLER && this.forcedFor !== m.race) {
      this.forcedFor = m.race;
      for (const p of m.players) if (p.offer) this.room.send('pick', { id: p.id, index: 0 });
    }
  }

  /** Host: a player who has left gets index 0 straight away. */
  autoPicks() {
    if (!this.isHost) return;
    for (const p of this.match.players) if (p.offer && this.gone.has(p.id)) this.room.send('pick', { id: p.id, index: 0 });
  }

  onPick({ id, index }) {
    const m = this.match, p = m.players.find(x => x.id === id);
    if (m.phase !== 'Drafting' || !p?.offer?.[index]) return;
    m.pick(id, index);
    this.fire('picked', id, p.upgrades.at(-1));
    if (m.phase === 'ReadyToRace') {
      this.draftAt = null;
      this.fire('allPicked');
      if (this.isHost) { const race = m.race; this.after(NEXT_WAIT, () => this.room.send('next', { race })); }
    }
  }

  // ---------- Players who leave ----------

  onLeft(id) {
    this.gone.add(id);
    this.fire('playerLeft', id);
    if (this.isHost) {
      this.autoPicks();
      if (this.loading) this.checkGo(false);
    }
  }
}
