// The front page and the lobby, with two pages of one browser. Their rooms go through a transport over BroadcastChannel,
// so nothing reaches the internet. Checks hosting, joining by link, names, starting, an unknown code and leaving.
// Run with the editor served on PORT (default 4510): node tools/playtest/lobby.cjs. Pictures go in OUT.
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
const PORT = process.env.PORT || 4510;
const THREE = process.env.THREE_DIR || path.join(__dirname, 'node_modules/three');
let failed = 0;
const check = (ok, what) => { if (!ok) failed++; console.log(ok ? 'ok  ' : 'FAIL', what); };

// Runs in each page before the editor: a room transport that two pages in one browser share.
function channelTransport() {
  const bc = new BroadcastChannel('footrace-rooms');
  const hosted = new Map(), ends = new Map(), waiting = new Map();
  const id = () => Math.random().toString(36).slice(2) + Date.now().toString(36);
  const endpoint = (link, side, other) => {
    const e = { onMsg: null, onEnd: null, queue: [], done: false };
    e.deliver = m => { if (e.done) return; e.onMsg ? e.onMsg(m) : e.queue.push(m); };
    e.ended = () => { if (e.done) return; e.done = true; ends.delete(link + side); e.onEnd?.(); };
    e.link = {
      send: o => { if (!e.done) bc.postMessage({ k: 'data', link, to: other, data: JSON.parse(JSON.stringify(o)) }); },
      close: () => { if (e.done) return; e.ended(); bc.postMessage({ k: 'end', link, to: other }); },
      onMessage: fn => { e.onMsg = fn; for (const m of e.queue.splice(0)) fn(m); },
      onClose: fn => { e.onEnd = fn; },
    };
    ends.set(link + side, e);
    return e;
  };
  bc.onmessage = ({ data }) => {
    if (data.k === 'data' || data.k === 'end') {
      const e = ends.get(data.link + data.to);
      if (!e) return;
      if (data.k === 'data') e.deliver(data.data); else e.ended();
    } else if (data.k === 'join' && hosted.has(data.code)) {
      const hostEnd = endpoint(data.link, 'host', 'joiner');
      bc.postMessage({ k: 'accept', link: data.link });
      for (const fn of hosted.get(data.code)) fn(hostEnd.link);
    } else if (data.k === 'probe' && hosted.has(data.code)) {
      bc.postMessage({ k: 'taken', code: data.code });
    } else if (data.k === 'accept' && waiting.has(data.link)) {
      waiting.get(data.link)();
    } else if (data.k === 'taken' && waiting.has('probe' + data.code)) {
      waiting.get('probe' + data.code)(true);
    }
  };
  window.footraceTransport = {
    host: code => new Promise((ok, bad) => {
      const key = 'probe' + code;
      waiting.set(key, taken => { waiting.delete(key); if (taken) bad(Object.assign(new Error('That room code is in use.'), { code: 'taken' })); });
      bc.postMessage({ k: 'probe', code });
      setTimeout(() => { if (waiting.has(key)) { waiting.delete(key); const subs = []; hosted.set(code, subs); ok({ onPeer: fn => subs.push(fn), close: () => hosted.delete(code) }); } }, 150);
    }),
    join: code => new Promise((ok, bad) => {
      const link = id();
      const timer = setTimeout(() => { waiting.delete(link); bad(Object.assign(new Error('There is no room with that code.'), { code: 'missing' })); }, 400);
      waiting.set(link, () => { clearTimeout(timer); waiting.delete(link); ok(endpoint(link, 'joiner', 'host').link); });
      bc.postMessage({ k: 'join', code, link });
    }),
  };
}

(async () => {
  const b = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const c = await b.newContext({ viewport: { width: 1280, height: 720 } });
  await c.addInitScript(channelTransport);
  await c.route('https://cdn.jsdelivr.net/npm/three@0.180.0/**', r => r.fulfill({ path: path.join(THREE, r.request().url().split('three@0.180.0/')[1]), contentType: 'text/javascript' }));
  await c.route('https://fonts.g*/**', r => r.abort());
  const pages = [];
  const open = async (url, name) => {
    const p = await c.newPage();
    p.on('pageerror', e => { failed++; console.log('PAGEERROR', name || '', e.message.slice(0, 300)); });
    p.on('console', m => { if (m.type() === 'error' && !/GPU|GL Driver|fonts|ERR_FAILED/.test(m.text())) console.log('CONSOLE', name || '', m.text().slice(0, 200)); });
    await p.goto(`http://localhost:${PORT}/${url}`);
    await p.waitForFunction(() => document.body.classList.contains('ready'), null, { timeout: 60000 });
    pages.push(p);
    return p;
  };
  const shot = async (p, name) => { await p.waitForTimeout(300); await p.screenshot({ path: `${OUT}${name}.png` }); };
  const visible = (p, sel) => p.evaluate(s => { const e = document.querySelector(s); return !!e && !e.hidden && e.getClientRects().length > 0; }, sel);

  // Front page.
  const host = await open('', 'host');
  check(await visible(host, '#front'), 'the front page opens first');
  check(await visible(host, '#host-go') && await visible(host, '#cpu-go') && await visible(host, '#editor-go') && await visible(host, '#join-open'), 'four buttons on the front page');
  check(await host.evaluate(() => document.activeElement?.id === 'host-go'), 'focus starts on Host a match');
  await shot(host, 'front');

  // Hosting.
  await host.fill('#name', 'Sam');
  await host.click('#host-go');
  await host.waitForSelector('#lobby:not([hidden])', { timeout: 10000 });
  const code = await host.textContent('#room-code');
  check(/^[BCDFGHJKLMNPQRSTVWXZ]{5}$/.test(code), `the room code is five letters (${code})`);
  check(await host.evaluate(() => localStorage.getItem('footrace-name') === 'Sam'), 'the name is saved');
  check((await host.textContent('#players')).includes('Sam (you) · host'), 'the host is in the list');
  check(await host.isDisabled('#start-match'), 'Start needs two players');
  await shot(host, 'lobby');

  // Joining by link.
  const guest = await open(`?join=${code}`, 'guest');
  check(await visible(guest, '#front') && await guest.evaluate(() => document.getElementById('front').classList.contains('joining')), 'a link opens the join page');
  check(await guest.inputValue('#code') === code, 'the code is filled in from the link');
  check(await guest.evaluate(() => document.activeElement?.id === 'name'), 'focus goes to the name');
  check(await guest.locator('#front-buttons, .front-buttons').first().isHidden(), 'only the join button is left');
  await shot(guest, 'join');
  await guest.fill('#name', 'Alex');
  await guest.click('#join-go');
  await guest.waitForSelector('#lobby:not([hidden])', { timeout: 10000 });
  check((await guest.textContent('#players')).includes('Alex (you)'), 'the joiner is in the list with the name typed');
  check((await host.textContent('#players')).includes('Alex'), 'the host sees the joiner');
  check(await guest.isHidden('#start-match'), 'a joiner has no Start button');
  check((await guest.textContent('#lobby-note')).includes('Waiting for the host to start'), 'a joiner waits for the host');
  await shot(guest, 'lobby-guest');
  check(!(await host.isDisabled('#start-match')), 'Start is on from two players');
  await host.waitForTimeout(200);

  // An unknown code.
  const stray = await open('', 'stray');
  await stray.fill('#name', 'Kim');
  await stray.click('#join-open');
  await stray.fill('#code', 'BCDFG');
  await stray.click('#join-go');
  await stray.waitForFunction(() => document.getElementById('front-note').textContent.length > 0, null, { timeout: 5000 });
  check((await stray.textContent('#front-note')).includes('no room'), 'an unknown code says so in plain words');
  check(!(await stray.isDisabled('#host-go')), 'the buttons work again after an error');
  await stray.close();

  // Starting.
  await host.click('#start-match');
  await host.waitForFunction(() => document.getElementById('match')?.querySelector('.race-no'), null, { timeout: 15000 });
  await guest.waitForFunction(() => document.getElementById('match')?.querySelector('.race-no'), null, { timeout: 15000 });
  check((await host.textContent('#match .race-no')).includes('Race 1 of 6'), 'the host is in race 1');
  check((await guest.textContent('#match .race-no')).includes('Race 1 of 6'), 'the joiner is in race 1');
  await shot(host, 'match');
  check(await visible(host, '#lobby') === false, 'the lobby is closed when the match starts');

  // The race: the host is over the line, the clock runs out, and the results come up without a button.
  await host.evaluate(() => editor.match.sync.finishedHere(20));
  await host.waitForSelector('#match .results', { timeout: 60000 });
  check((await host.locator('#match .results button').count()) === 0, 'the results have no button to go on');
  await shot(host, 'results');
  await host.waitForSelector('#match .draft', { timeout: 60000 });
  check((await host.textContent('#match .draft h2')).includes('Pick an upgrade'), 'the upgrade screen comes up on its own');
  await shot(host, 'draft');
  await host.keyboard.press('Digit1');
  await host.waitForFunction(() => /picked|Waiting/.test(document.getElementById('match').textContent), null, { timeout: 5000 });
  check((await host.textContent('#match .draft h2')).includes('You picked'), 'picking shows what was picked');
  await shot(host, 'picked');

  // Leaving: the joiner leaves the match and is back on the front page.
  await guest.click('#stop');
  await guest.waitForSelector('#front:not([hidden])', { timeout: 10000 });
  check(await visible(guest, '#front'), 'leaving brings back the front page');

  console.log(failed ? `${failed} failed` : 'OK: front page, hosting, joining by link, names, an unknown code, starting and leaving');
  await b.close();
  process.exit(failed ? 1 : 0);
})().catch(e => { console.log('FAIL', e.stack.slice(0, 600)); process.exit(1); });
