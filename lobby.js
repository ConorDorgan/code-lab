// The front page and the waiting room: hosting, joining by code or link, and leaving. app.js builds the match itself,
// through begin(room, seed) when the host starts, and end() when the match is over or left.
import { BUILD } from './build.js';
import { cleanCode, peerTransport, Room } from './net.js';
import { TOUCH } from './touch.js';

const $ = id => document.getElementById(id);
const NAME_KEY = 'footrace-name';
const make = (tag, props = {}, ...kids) => {
  const e = Object.assign(document.createElement(tag), props);
  e.append(...kids);
  return e;
};

/** Builds the front page and the lobby. The test page can give a transport as window.footraceTransport. */
export function createLobby({ begin, end, cpu, tapped = () => {} }) {
  const transport = window.footraceTransport || peerTransport();
  const front = $('front'), lobby = $('lobby');
  let room = null, hooks = [], inMatch = false, loading = true, connecting = false;

  // ---------- Names ----------

  const savedName = () => { try { return localStorage.getItem(NAME_KEY) || ''; } catch { return ''; } };
  const myName = () => $('name').value.trim();
  $('name').value = savedName();
  $('name').oninput = () => { try { localStorage.setItem(NAME_KEY, $('name').value); } catch { /* saving is optional */ } };

  // ---------- Screens ----------

  /** The buttons wait for the course to load, and for a connection to be made. */
  function busy() {
    const off = loading || connecting;
    for (const b of front.querySelectorAll('button')) b.disabled = off;
    if (loading) $('front-note').textContent = 'Loading the course…';
    else if ($('front-note').textContent === 'Loading the course…') $('front-note').textContent = '';
  }
  const note = text => { $('front-note').textContent = text; };

  function showFront(focus = $('host-go')) {
    front.hidden = false;
    lobby.hidden = true;
    busy();
    focus.focus();
  }

  /** The full front page, with the code editable, and ?join taken out of the address. */
  function fullFront(text = '', code = '') {
    front.classList.remove('joining');
    $('join-form').hidden = false;
    $('code').readOnly = false;
    $('code').value = code;
    const url = new URL(location.href);
    url.searchParams.delete('join');
    history.replaceState(null, '', url.pathname + url.search + url.hash);
    showFront($('join-open'));
    note(text);
  }

  function showLobby() {
    front.hidden = true;
    lobby.hidden = false;
    renderRoom();
    $('lobby-title').focus();
  }

  function renderRoom() {
    if (!room) return;
    $('room-code').textContent = room.code;
    const list = $('players');
    list.replaceChildren(...room.players.map(p => {
      const dot = make('i', { className: 'dot' });
      dot.style.setProperty('--shirt', p.colour);
      return make('li', {}, dot, make('span', { textContent: `${p.name}${p.id === room.me ? ' (you)' : ''}${p.id === 'p1' ? ' · host' : ''}` }));
    }));
    $('start-match').hidden = !room.isHost;
    $('start-match').disabled = room.players.length < 2;
    $('lobby-note').textContent = !room.isHost ? 'Waiting for the host to start' : room.players.length < 2 ? 'Waiting for friends. Send them the link.' : 'Ready when you are.';
    $('lobby-error').textContent = '';
  }

  const plain = e => e.code ? e.message : 'Online play only works on the website';

  // ---------- Rooms ----------

  function watch(r) {
    hooks = [
      r.on('room', () => { if (inMatch) finish(); renderRoom(); }),
      r.on('left', () => renderRoom()),
      r.on('start', m => { inMatch = true; lobby.hidden = true; begin(r, m.seed); }),
      r.on('closed', () => { if (!inMatch) gone('The host left the room.'); }),
    ];
  }

  function unwatch() {
    hooks.forEach(off => off());
    hooks = [];
  }

  /** Back to the lobby after a match, with the same room. */
  function finish() {
    inMatch = false;
    end();
    lobby.hidden = false;
  }

  /** The room is gone before a match: the full front page, with the code editable. */
  function gone(text) {
    unwatch();
    room = null;
    inMatch = false;
    lobby.hidden = true;
    fullFront(text, $('code').value);
  }

  async function enter(promise, { joining = false, code = '' } = {}) {
    connecting = true;
    busy();
    note('');
    let entered;
    try { entered = await promise; } catch (e) {
      connecting = false;
      busy();
      if (joining) fullFront(plain(e), code);
      else note(plain(e));
      return;
    }
    connecting = false;
    busy();
    room = entered;
    watch(room);
    showLobby();
  }

  /** Typing a name comes first: the name is what the others see. */
  function needName() {
    $('name').focus();
    note('Type your name first.');
    return !myName();
  }

  function host() {
    if (needName()) return;
    tapped();
    enter(Room.host(transport, { name: myName(), build: BUILD }));
  }

  function join(code, from = {}) {
    if (needName()) return;
    const clean = cleanCode(code);
    if (!clean) return note('That is not a room code. Codes have five letters.');
    tapped();
    enter(Room.join(transport, clean, { name: myName(), build: BUILD }), { ...from, code: clean });
  }

  const joinLink = () => `${location.origin}${location.pathname}?join=${room.code}`;

  if (TOUCH && navigator.share) $('copy-link').textContent = 'Share link';
  $('copy-link').onclick = async () => {
    const link = joinLink();
    // A phone offers its messaging apps.
    if (TOUCH && navigator.share) { try { await navigator.share({ title: 'Rigger Run', text: `Race me! Room code ${room.code}`, url: link }); return; } catch (e) { if (e.name === 'AbortError') return; } }
    try {
      await navigator.clipboard.writeText(link);
      $('lobby-note').textContent = 'Link copied. Send it to your friends.';
    } catch {
      const field = $('link-field');
      field.value = link;
      field.hidden = false;
      field.select();
      $('lobby-note').textContent = 'Press Ctrl+C or Cmd+C to copy the link.';
    }
  };

  $('start-match').onclick = () => {
    try { room.start(String(Math.floor(Math.random() * 2 ** 48))); } catch (e) { $('lobby-error').textContent = plain(e); }
  };

  /** Leaves the room and any match, and shows the full front page. */
  function leave() {
    const r = room;
    room = null;
    unwatch();
    inMatch = false;
    r?.leave();
    end();
    lobby.hidden = true;
    fullFront();
  }

  $('leave-room').onclick = leave;
  addEventListener('popstate', () => { if (room) leave(); });
  addEventListener('pagehide', () => room?.leave());

  // ---------- The front page ----------

  $('host-go').onclick = host;
  $('join-open').onclick = () => {
    $('join-form').hidden = false;
    $('code').focus();
  };
  $('cpu-go').onclick = () => { tapped(); front.hidden = true; cpu(); };
  $('editor-go').onclick = () => { front.hidden = true; };
  $('join-form').onsubmit = e => {
    e.preventDefault();
    join($('code').value, front.classList.contains('joining') ? { joining: true } : {});
  };

  /** Opens with the front page, or with the join form when a link brought a code. The editor opens with ?editor. */
  function init() {
    const params = new URLSearchParams(location.search);
    if (params.has('editor')) { front.hidden = true; return; }
    const code = cleanCode(params.get('join'));
    if (params.has('join')) {
      front.hidden = false;
      front.classList.add('joining');
      $('join-form').hidden = false;
      $('code').value = code || params.get('join') || '';
      $('code').readOnly = true;
      busy();
      if (!code) note('That is not a room code. Codes have five letters.');
      else $('name').focus();
      return;
    }
    showFront();
  }

  /** The course has loaded: the buttons work now. */
  function loaded() {
    loading = false;
    busy();
    if (!front.hidden) $('host-go').focus({ preventScroll: true });
  }

  // Joining from a link: the name comes first, then Join.
  $('name').addEventListener('keydown', e => { if (e.key === 'Enter' && front.classList.contains('joining')) { e.preventDefault(); $('join-go').click(); } });

  return { init, loaded, host, join, leave, again: () => { if (room?.isHost) room.reopen(); } };
}
