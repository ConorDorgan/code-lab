// A full match in the playtest: six races from one seed, with results, a choice of upgrades between races and a podium.
// The rules are in rules-match.js. This runs the races, shows the screens and passes on what was chosen.
// app.js gives it a `host`: { stage, root, sound(name), startPlay(maps, options), endPlay(), quit(), capture(), release() }.
import { Podium } from './podium.js';
import { DRAFT_TIME, Match, OVERTIME, RARITIES, statsFrom } from './rules-match.js';

const YOU = 'you';
const SETTLE = 600; // milliseconds before a screen takes keys, so a jump at the finish can't skip it
const CHEER = 2.5; // seconds to enjoy the finish before the results
const make = (tag, props = {}, ...kids) => {
  const { data, css, ...rest } = props, e = Object.assign(document.createElement(tag), rest);
  for (const k in data) e.dataset[k] = data[k];
  for (const k in css) e.style.setProperty(k, css[k]);
  e.append(...kids.filter(k => k !== null && k !== undefined));
  return e;
};
export const nth = n => n + (['th', 'st', 'nd', 'rd'][n % 10 > 3 || Math.floor(n % 100 / 10) === 1 ? 0 : n % 10]);
export const clockText = s => s < 60 ? `${s.toFixed(1)} s` : `${Math.floor(s / 60)}:${(Math.floor(s % 60 * 10) / 10).toFixed(1).padStart(4, '0')}`;
const icon = u => make('img', { src: `icons/upgrades/${u.id}.png`, alt: '', draggable: false });

/** Upgrades someone has, with a count for stacks. */
const stacks = upgrades => [...new Set(upgrades)].map(u => [u, upgrades.filter(o => o === u).length]);

/** Watches one race: who has finished, how long is left, and when it's over. Runs as one of the Play's systems. */
class RaceWatch {
  /** entries: [{ id, runner }]. A runner has done, z and maybe checkpoint. */
  constructor(play, match, entries, tell) {
    Object.assign(this, { play, match, entries, tell, clock: 0, last: null });
    this.start = play.platforms[0].z;
    this.end = play.platforms.find(p => p.finish);
  }

  /** How far through the course someone is, 0 to 1. */
  far({ runner }) { return runner.done ? 1 : Math.min(0.99, Math.max(0, (Math.max(runner.checkpoint?.z ?? this.start, runner.z) - this.start) / (this.end.z - this.start))); }

  tick() {
    const { match, play } = this;
    if (this.over || !play.started) return;
    this.clock = play.clock;
    for (const e of this.entries) {
      if (!e.runner.done || match.finished.has(e.id)) continue;
      match.finish(e.id, e.runner.took - e.runner.penalty, e.runner.penalty);
      const time = match.finished.get(e.id);
      if (time !== undefined) this.tell.finished(e.id, [...match.finished.values()].filter(t => t < time).length + 1, e.runner.penalty);
    }
    const left = match.endsAt === null ? null : Math.max(0, Math.ceil(match.endsAt - this.clock));
    if (left !== this.last) { this.last = left; this.tell.left(left); }
    if (!match.isRaceOver(this.clock)) return;
    this.over = true;
    this.tell.over(Object.fromEntries(this.entries.map(e => [e.id, this.far(e)])), left === 0);
  }
}

export class MatchGame {
  /** cast: the rivals, [{ name, shirt, hair }]. online: { room, sync } for a match played with other computers, where the
   *  room's players are the cast and the races come from the sync. */
  constructor(host, library, { seed, cast, skill, online }) {
    this.host = host;
    this.skill = skill;
    this.online = online ?? null;
    if (online) {
      Object.assign(this, { room: online.room, sync: online.sync, match: online.sync.match, you: online.room.me, picksSeen: [], shownOffer: null, progress: {}, timers: new Set() });
      this.cast = Object.fromEntries(online.room.players.filter(p => p.id !== online.room.me).map(p => [p.id, { name: p.name, shirt: p.colour, hair: '#3b2a00' }]));
    } else {
      this.you = YOU;
      this.cast = Object.fromEntries(cast.map(c => [c.name, c]));
      this.match = new Match([YOU, ...cast.map(c => c.name)], seed, library);
    }
    this.waits = [];
    this.keys = e => this.key(e);
    addEventListener('keydown', this.keys, true);
    if (!online) this.race();
  }

  get ready() { return performance.now() >= this.readyAt; }
  get me() { return this.match.player(this.you); }
  name(id) { return id === this.you ? 'You' : this.online ? this.room.players.find(p => p.id === id)?.name ?? id : id; }

  // ---------- Online: the sync decides when things happen, and tells the page ----------

  onSync(event, ...args) {
    switch (event) {
      case 'raceStarts': return this.loadRace(args[0]);
      case 'go': return this.play?.race?.begin?.();
      case 'finished': return this.finished(...args);
      case 'left': return this.clockLeft(args[0]);
      case 'over': return this.raceOver(args[0]);
      case 'picked': return args[0] === this.you ? this.pickedHere(args[1]) : this.rivalPicked(args[0], args[1]);
      case 'allPicked': return this.waiting();
      case 'playerLeft': return this.playerLeft(args[0]);
      case 'closed': return this.closedScreen();
    }
  }

  loadRace(list) {
    const { match, sync, room } = this;
    this.podium?.dispose();
    this.podium = null;
    this.show(null);
    this.play = this.host.startPlay(list, { stats: statsFrom(this.me.upgrades), skill: this.skill, seed: Number(match.rng.state % 4294967296n), race: match.race, realRespawn: true,
      finish: t => sync.finishedHere(t - this.play.penalty, this.play.penalty),
      online: { room, players: room.players.map(p => ({ id: p.id, name: p.name, colour: p.colour })), stats: Object.fromEntries(match.players.map(p => [p.id, statsFrom(p.upgrades)])) } });
    this.hud();
    sync.loaded();
  }

  /** How far through the course a player is, 0 to 1, for those who haven't finished. */
  progressOf(id) {
    const runner = id === this.you ? this.play : this.play?.opponents?.find(g => g.id === id);
    if (!runner) return 0;
    if (runner.done) return 1;
    const start = this.play.platforms[0].z, end = this.play.platforms.find(p => p.finish);
    return Math.min(0.99, Math.max(0, (Math.max(runner.checkpoint?.z ?? start, runner.z) - start) / (end.z - start)));
  }

  finished(id, place, penalty) {
    if (id === this.you) this.banner(penalty ? `You’re ${nth(place)} so far` : `You came ${nth(place)}!`, penalty ? `The storm added ${penalty} seconds` : 'Waiting for the others');
    else if (place === 1) this.banner(`${this.name(id)} is over the line!`, `Finish in ${OVERTIME} seconds or score nothing`);
  }

  clockLeft(n) {
    if (!this.ends) return;
    this.ends.hidden = n === null;
    if (n === null) return;
    this.ends.replaceChildren(make('span', { textContent: 'Race ends in' }), make('b', { textContent: n }));
    this.ends.classList.toggle('soon', n <= 10);
    if (n && n <= 5) this.host.sound('countdown');
  }

  /** Online screens change on the clock, not on frames, so they still change when the tab is hidden. */
  later(seconds, run) {
    const t = setTimeout(() => { this.timers.delete(t); run(); }, seconds * 1000);
    this.timers.add(t);
  }

  raceOver({ ranOut, progress }) {
    this.picksSeen = [];
    this.progress = progress;
    if (ranOut && !this.play?.done) this.banner('Time’s up!', '');
    this.host.stopRace?.();  // the course stops: no more hits or positions while the results are up
    this.play = null;
    this.later(CHEER, () => this.results());
  }

  /** Online: the draft pick is sent, and the screen changes when the pick comes back. */
  pickOnline(index) {
    if (index === null || !this.me.offer?.[index] || !this.cards) return;
    const cards = this.cards;
    this.sync.pickHere(index);  // the host's own pick comes back at once, so cards is taken first
    cards.forEach(c => { c.disabled = true; });
  }

  pickedHere(upgrade) {
    const cards = this.cards;
    this.cards = null;
    if (!this.shownOffer || !this.pickTitle) return;
    this.screen?.classList.add('done');
    this.pickTitle.textContent = `You picked ${upgrade.name}`;
    this.shownOffer.forEach((u, i) => { const c = cards?.[i]; if (c) { c.disabled = true; c.classList.add(u === upgrade ? 'picked' : 'not'); } });
    this.timeText.parentElement.hidden = true;
    this.hint.hidden = true;
    this.below.querySelector('.mine')?.replaceWith(this.owned(this.me.upgrades));
    this.below.append(make('div', { className: 'row end' }, make('button', { type: 'button', className: 'leave', textContent: 'Leave match', onclick: () => this.host.quit() })));
    this.waiting();
  }

  rivalItem(id, u) {
    return make('li', { title: u.about }, icon(u), make('span', {}, make('b', { textContent: this.name(id) }), make('br'), u.name));
  }

  rivalPicked(id, upgrade) {
    this.picksSeen.push([id, upgrade]);
    if (!this.rivalList) return;
    this.rivalList.append(this.rivalItem(id, upgrade));
    this.rivalBox.hidden = false;
  }

  /** Who is still picking, once I have picked. */
  waiting() {
    if (!this.waitText) return;
    const still = this.match.players.filter(p => p.offer && p.id !== this.you).map(p => this.name(p.id));
    const joined = list => list.length < 2 ? list.join('') : `${list.slice(0, -1).join(', ')} and ${list.at(-1)}`;
    this.waitText.hidden = !!this.me.offer;
    this.waitText.textContent = still.length ? `Waiting for ${joined(still)}` : 'Everyone has picked. The next race starts soon.';
  }

  playerLeft(id) {
    if (this.told) this.banner(`${this.name(id)} left`, 'The match goes on without them');
    this.waiting();
  }

  closedScreen() {
    this.show(make('section', { className: 'card-box results' }, make('p', { className: 'kicker', textContent: 'Connection lost' }), this.title('The host has gone, so the match is over'),
      make('div', { className: 'row end' }, make('button', { type: 'button', className: 'go big', textContent: 'Back to the front page', onclick: () => this.host.quit() }))));
  }

  onlineAgain() {
    const isHost = this.room.isHost;
    this.next = make('button', { type: 'button', className: 'go big', textContent: isHost ? 'Play again' : 'Waiting for the host', disabled: !isHost, onclick: () => { if (isHost && this.ready) this.host.again(); } });
    return make('div', { className: 'row end' }, make('button', { type: 'button', className: 'leave', textContent: 'Leave match', onclick: () => this.host.quit() }), this.next);
  }

  // ---------- Racing ----------

  race() {
    const { match, host } = this, list = match.startRace();
    this.podium?.dispose();
    this.podium = null;
    this.show(null);
    this.play = host.startPlay(list, { stats: statsFrom(this.me.upgrades), rivals: match.players.slice(1).map(p => ({ ...this.cast[p.id], stats: statsFrom(p.upgrades) })), skill: this.skill,
      seed: Number(match.rng.state % 4294967296n), race: match.race, realRespawn: true, finish: () => {} });
    const entries = match.players.map((p, i) => ({ id: p.id, runner: i ? this.play.opponents[i - 1] : this.play }));
    this.watch = new RaceWatch(this.play, match, entries, {
      finished: (id, place, penalty) => {
        const first = match.finished.size === 1, all = match.finished.size === match.players.length;
        // The storm's extra seconds mean someone behind can still take the place.
        if (id === YOU) this.banner(penalty && !all ? `You’re ${nth(place)} so far` : `You came ${nth(place)}!`, penalty ? `The storm added ${penalty} seconds` : all ? '' : 'Waiting for the others');
        else if (first) this.banner(`${id} is over the line!`, `Finish in ${OVERTIME} seconds or score nothing`);
      },
      left: n => {
        this.ends.hidden = n === null;
        if (n === null) return;
        this.ends.replaceChildren(make('span', { textContent: 'Race ends in' }), make('b', { textContent: n }));
        this.ends.classList.toggle('soon', n <= 10);
        if (n && n <= 5) host.sound('countdown');
      },
      over: (progress, ranOut) => {
        match.endRace(id => progress[id]);
        this.progress = progress;
        if (ranOut && !this.play.done) this.banner('Time’s up!', '');
        this.after(CHEER, () => this.results());
      },
    });
    this.play.systems.push(this.watch);
    this.hud();
  }

  hud() {
    const { match } = this;
    this.ends = make('div', { className: 'ends', hidden: true });
    this.told = make('div', { className: 'told', hidden: true });
    this.told.setAttribute('role', 'status');
    this.host.root.replaceChildren(make('div', { className: 'race-no' }, make('b', { textContent: match.isFinal ? 'Final race' : `Race ${match.race} of ${match.races}` }), match.isFinal ? ' Double points' : ''), this.ends, this.told);
    if (match.isFinal) this.banner('Final race', 'This one is worth double points');
  }

  banner(title, text) {
    this.told.replaceChildren(make('strong', { textContent: title }), text);
    this.told.hidden = false;
    const mine = this.bannerNo = (this.bannerNo || 0) + 1;
    this.after(3.5, () => { if (mine === this.bannerNo) this.told.hidden = true; });
  }

  // ---------- Time ----------

  after(seconds, run) { this.waits.push({ left: seconds, run }); }

  /** Called every frame with real seconds. Returns true while the race itself should stand still. */
  frame(dt) {
    for (const w of [...this.waits]) if ((w.left -= dt) <= 0) { this.waits.splice(this.waits.indexOf(w), 1); w.run(); }
    if (this.online) this.showDraftTime();
    else if (this.timer > 0 && this.me.offer) {
      this.timer -= dt;
      const n = Math.max(0, Math.ceil(this.timer));
      if (n !== this.shownTime) { this.shownTime = n; this.timeText.textContent = n; if (n && n <= 5) this.host.sound('countdown'); }
      this.timeBar.style.scale = `${Math.max(0, this.timer / DRAFT_TIME)} 1`;
      if (this.timer <= 0) this.chosen(null);
    }
    this.podium?.draw(dt);
    return !!this.screen;
  }

  showDraftTime() {
    const left = this.sync.draftLeft();
    if (left === null || !this.timeText || !this.me.offer) return;
    const n = Math.ceil(left);
    if (n !== this.shownTime) { this.shownTime = n; this.timeText.textContent = n; if (n && n <= 5) this.host.sound('countdown'); }
    this.timeBar.style.scale = `${Math.max(0, left / DRAFT_TIME)} 1`;
  }

  // ---------- Screens ----------

  show(screen, focus) {
    this.screen = screen;
    this.waits = [];
    this.timer = 0;
    const { root } = this.host;
    root.classList.toggle('open', !!screen);
    if (!screen) return;
    screen.setAttribute('role', 'dialog');
    screen.setAttribute('aria-modal', 'true');
    screen.setAttribute('aria-labelledby', 'match-title');
    root.replaceChildren(screen);
    this.play?.keys.clear();
    this.play?.aim.lower();
    this.readyAt = performance.now() + SETTLE;
    this.host.release();
    screen.tabIndex = -1;
    (focus || screen).focus({ preventScroll: true });
  }

  title(text) { return make('h2', { id: 'match-title', textContent: text }); }

  key(e) {
    if (!this.screen) return;
    if (['Enter', 'Space', 'Digit1', 'Digit2', 'Digit3', 'Numpad1', 'Numpad2', 'Numpad3'].includes(e.code) && (!this.ready || e.repeat)) { e.preventDefault(); e.stopImmediatePropagation(); return; }
    const n = /^(?:Digit|Numpad)([123])$/.exec(e.code);
    if (n && this.me.offer && this.cards) { e.preventDefault(); this.chosen(n[1] - 1); }
    if (e.code === 'Tab') this.trap(e);
    const step = { ArrowRight: 1, ArrowLeft: -1 }[e.code], at = this.cards?.indexOf(document.activeElement);
    if (step && this.cards) { e.preventDefault(); this.cards[at < 0 ? step > 0 ? 0 : this.cards.length - 1 : (at + step + this.cards.length) % this.cards.length].focus(); }
    e.stopImmediatePropagation(); // nothing behind the screen should hear it
  }

  /** Tab stays inside the screen. */
  trap(e) {
    const all = [...this.screen.querySelectorAll('button:not(:disabled)')], first = all[0], last = all[all.length - 1], on = document.activeElement;
    if (!all.length) return;
    if (!this.screen.contains(on) || (e.shiftKey ? on === first : on === last)) { e.preventDefault(); (e.shiftKey ? last : first).focus(); }
  }

  /** Two buttons: the way on, and out. */
  buttons(text, run) {
    this.next = make('button', { type: 'button', className: 'go big', textContent: text, onclick: () => { if (this.ready) run(); } });
    return make('div', { className: 'row end' }, make('button', { type: 'button', className: 'leave', textContent: 'Leave match', onclick: () => this.host.quit() }), this.next);
  }

  /** The table of everyone, best first. `race` adds the last race. */
  table(race) {
    const { match } = this, order = match.standings();
    const head = make('div', { className: 'line head' }, ...(race ? ['', '', 'Runner', 'This race', 'Points', 'Total'] : ['', 'Runner', 'Wins', 'Total']).map(t => make('span', { textContent: t })));
    head.setAttribute('role', 'row');
    [...head.children].forEach(c => c.setAttribute('role', 'columnheader'));
    const rows = order.map((p, i) => {
      const move = p.lastMove, moved = make('span', { className: `move ${move > 0 ? 'up' : move < 0 ? 'down' : ''}`, textContent: move ? `${move > 0 ? '▲' : '▼'} ${Math.abs(move)}` : '–' });
      moved.setAttribute('aria-label', move ? `${move > 0 ? 'up' : 'down'} ${Math.abs(move)}` : 'no change');
      const name = make('span', { className: 'who' }, make('i', { css: { '--shirt': p.id === this.you ? '#ff5a4f' : this.cast[p.id].shirt } }), make('span', { textContent: this.name(p.id) }));
      const did = make('span', { className: 'did' }, make('b', { textContent: nth(p.lastPlace) }), p.time === null ? `${Math.round((this.progress[p.id] || 0) * 100)}% of the way` : clockText(p.time), p.time !== null && p.penalty ? make('span', { className: 'extra', textContent: `+${p.penalty} s storm` }) : null);
      const cells = race ? [make('span', { className: 'rank', textContent: i + 1 }), moved, name, did, make('span', { className: 'gain', textContent: p.lastPoints ? `+${p.lastPoints}` : '0' }), make('span', { className: 'total', textContent: p.points })]
        : [make('span', { className: 'rank', textContent: i + 1 }), name, make('span', { className: 'gain', textContent: p.wins }), make('span', { className: 'total', textContent: p.points })];
      cells.forEach(c => c.setAttribute('role', 'cell'));
      const row = make('div', { className: `line${p.id === this.you ? ' you' : ''}` }, ...cells);
      row.setAttribute('role', 'row');
      return row;
    });
    const table = make('div', { className: `table${race ? ' race' : ''}` }, head, ...rows);
    table.setAttribute('role', 'table');
    // Slide everyone from where they were in the table to where they are now.
    this.slide = () => {
      if (!race || matchMedia('(prefers-reduced-motion:reduce)').matches) return;
      const step = rows.length > 1 ? rows[1].offsetTop - rows[0].offsetTop : 0;
      order.forEach((p, i) => {
        if (p.lastMove) rows[i].animate([{ translate: `0 ${p.lastMove * step}px` }, { translate: `0 ${p.lastMove * step}px`, offset: 0.4, easing: 'cubic-bezier(.3,0,.2,1)' }, { translate: '0 0' }], 1300);
      });
    };
    return table;
  }

  results() {
    const { match, me } = this, final = match.phase === 'Finished', text = final ? 'Final race' : `Race ${match.race} of ${match.races}`;
    if (this.online) {
      this.show(make('section', { className: 'card-box results' }, make('p', { className: 'kicker', textContent: text }),
        this.title(me.time === null ? `Time ran out. You came ${nth(me.lastPlace)}` : me.lastPlace === 1 ? 'You won the race!' : `You came ${nth(me.lastPlace)}`),
        this.table(true), make('p', { className: 'aside', textContent: final ? 'The podium is next.' : 'Upgrades are next.' })));
      this.slide();
      this.later(8, () => final ? this.finale() : this.draft());
      return;
    }
    const buttons = this.buttons(final ? 'To the podium' : 'Pick an upgrade', () => final ? this.finale() : this.draft());
    this.show(make('section', { className: 'card-box results' }, make('p', { className: 'kicker', textContent: text }),
      this.title(me.time === null ? `Time ran out. You came ${nth(me.lastPlace)}` : me.lastPlace === 1 ? 'You won the race!' : `You came ${nth(me.lastPlace)}`),
      this.table(true), final || match.race + 1 < match.races ? null : make('p', { className: 'aside', textContent: 'Next is the final, worth double points.' }), buttons), this.next);
    this.slide();
  }

  draft() {
    const { match, me } = this;
    this.gifts = null;
    this.cards = me.offer.map((u, i) => {
      const have = me.upgrades.filter(o => o === u).length, pips = make('span', { className: 'pips' }, ...RARITIES.map((_, r) => make('i', { className: r <= u.rarity ? 'on' : '' })));
      pips.setAttribute('aria-hidden', 'true');
      return make('button', { type: 'button', className: `card r${u.rarity}`, onclick: () => { if (this.ready) this.chosen(i); } },
        make('kbd', { textContent: i + 1 }), icon(u), make('strong', { textContent: u.name }), make('span', { className: 'about', textContent: u.about }),
        make('span', { className: 'have', textContent: have ? `You have ${have} already` : '' }), make('span', { className: 'rarity' }, pips, RARITIES[u.rarity]));
    });
    this.timeText = make('b', { textContent: DRAFT_TIME });
    this.timeBar = make('i');
    this.pickTitle = this.title('Pick an upgrade');
    this.hint = make('p', { className: 'aside' }, me.lastPlace > 1 && match.players.length > 1 ? `You came ${nth(me.lastPlace)}, so rarer upgrades were more likely. ` : '', 'Press 1, 2 or 3, or click one.');
    this.below = make('div', { className: 'below' }, this.hint, this.online ? this.onlineDraft() : null, this.owned(me.upgrades));
    this.shownOffer = me.offer;
    this.show(make('section', { className: 'card-box draft' },
      make('div', { className: 'top' }, make('div', {}, make('p', { className: 'kicker', textContent: match.race + 1 === match.races ? 'Before the final' : `Before race ${match.race + 1} of ${match.races}` }), this.pickTitle), make('div', { className: 'time' }, this.timeText, make('div', { className: 'bar' }, this.timeBar))),
      make('div', { className: 'cards' }, ...this.cards), this.below));
    this.timer = this.online ? 0 : DRAFT_TIME;
    this.shownTime = null;
  }

  /** Online: the rivals' picks as they come in, and who is still picking. */
  onlineDraft() {
    this.rivalList = make('ul', { className: 'owned' }, ...this.picksSeen.map(([id, u]) => this.rivalItem(id, u)));
    this.rivalBox = make('div', { className: 'theirs', hidden: !this.picksSeen.length }, make('h3', { textContent: 'Your rivals picked' }), this.rivalList);
    this.waitText = make('p', { className: 'aside', hidden: true });
    const box = make('div', { className: 'below-online' }, this.rivalBox, this.waitText);
    this.waiting();
    return box;
  }

  owned(upgrades) {
    const list = make('ul', { className: 'owned' }, ...stacks(upgrades).map(([u, n]) => make('li', { title: u.about }, icon(u), u.name, n > 1 ? make('b', { textContent: ` ×${n}` }) : null)));
    return make('div', { className: 'mine' }, make('h3', { textContent: this.match.phase === 'Finished' ? 'Your upgrades' : 'You have' }), upgrades.length ? list : make('p', { textContent: 'Nothing yet. Upgrades last for the whole match.' }));
  }

  /** index is null when time ran out. Rivals pick at the same moment. */
  chosen(index) {
    if (this.online) return this.pickOnline(index);
    const { match, me, host } = this, before = new Map(match.players.map(p => [p.id, p.upgrades.length]));
    if (!me.offer) return;
    if (index !== null && !me.offer[index]) return;
    const offer = me.offer;
    if (index !== null) match.pick(this.you, index);
    for (const p of match.players.slice(1)) if (p.offer) match.pickForRival(p.id);
    if (match.phase === 'Drafting') match.pickForStragglers();
    this.timer = 0;
    const got = me.upgrades[me.upgrades.length - 1];
    host.sound('upgrade_pick');
    this.screen.classList.add('done');
    this.pickTitle.textContent = index === null ? `Time’s up, so you got ${got.name}` : `You picked ${got.name}`;
    this.cards.forEach((c, i) => { c.disabled = true; c.classList.add(offer[i] === got ? 'picked' : 'not'); });
    this.cards = null;
    this.timeText.parentElement.hidden = true;
    const rivals = match.players.slice(1).map(p => [p, p.upgrades[before.get(p.id)]]).filter(([, u]) => u);
    this.below.replaceChildren(...[
      rivals.length ? make('div', { className: 'theirs' }, make('h3', { textContent: 'Your rivals picked' }), make('ul', { className: 'owned' }, ...rivals.map(([p, u]) => make('li', { title: u.about }, icon(u), make('span', {}, make('b', { textContent: p.id }), make('br'), u.name))))) : null,
      this.owned(me.upgrades), this.buttons(match.isFinal ? 'Start the final' : `Start race ${match.race}`, () => this.race())].filter(Boolean));
    this.readyAt = performance.now() + 250;
    this.next.focus({ preventScroll: true });
  }

  finale() {
    const { match, host } = this, order = match.standings(), place = order.indexOf(this.me) + 1;
    host.endPlay();
    this.play = null;
    this.podium = new Podium(host.stage, order.slice(0, 3).map(p => ({ name: this.name(p.id), points: p.points, ...(p.id === this.you ? {} : this.cast[p.id]) })));
    host.sound('finish');
    const again = this.online ? this.onlineAgain() : this.buttons('Play again', () => host.again());
    this.show(make('section', { className: 'podium' }, this.podium.labels, make('div', { className: 'card-box' }, make('p', { className: 'kicker', textContent: 'The match is over' }),
      this.title(place === 1 ? 'You won the match!' : `${this.name(order[0].id)} won. You came ${nth(place)}`), this.table(false), this.owned(this.me.upgrades), again)), this.next);
  }

  dispose() {
    removeEventListener('keydown', this.keys, true);
    for (const t of this.timers ?? []) clearTimeout(t);
    this.podium?.dispose();
    this.podium = null;
    this.show(null);
    this.host.root.replaceChildren();
  }
}
