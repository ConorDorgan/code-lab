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
    p.on('console', m => { if (['error', 'warning'].includes(m.type()) && !/GPU|GL Driver|fonts|ERR_FAILED/.test(m.text())) { failed++; console.log('CONSOLE', m.type(), name || '', m.text().slice(0, 200)); } });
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

  // The race. Each sees the other's runner move, one shoves the other, both finish, and the results and picks match.
  await host.waitForFunction(() => editor.play?.started, null, { timeout: 60000 });
  await guest.waitForFunction(() => editor.play?.opponents?.some(g => g.id === 'p1'), null, { timeout: 30000 }).catch(async e => {
    console.log('DEBUG', await guest.evaluate(() => ({ play: !!editor.play, opp: editor.play?.opponents?.map(g => [g.constructor.name, g.id ?? null]), race: !!editor.play?.race, online: !!editor.play?.net, match: editor.match?.match?.race, phase: editor.match?.match?.phase, sync: !!editor.match?.sync, loading: !!editor.match?.sync?.loading })));
    throw e;
  });
  check(true, 'the joiner sees the host as a friend on the course');
  const zOf = (p, id) => p.evaluate(i => editor.play.opponents.find(g => g.id === i)?.z ?? null, id);
  const z0 = await zOf(guest, 'p1');
  await host.keyboard.down('KeyW');
  await host.waitForTimeout(2000);
  await host.keyboard.up('KeyW');
  await guest.waitForTimeout(1200);
  const z1 = await zOf(guest, 'p1');
  check(z0 !== null && z1 !== null && Math.abs(z1 - z0) > 0.2, `the host's runner moves on the joiner's computer (${z0?.toFixed(1)} to ${z1?.toFixed(1)})`);
  // The friend, in view: both runners on the same island, 5 m apart, the host's camera turned to the joiner's runner.
  await host.evaluate(() => { const s = editor.play.platforms[0]; editor.play.place({ x: s.x + 3, y: s.y, z: s.z + 2, v: { x: 0, y: 0, z: 0 } }); });
  await guest.evaluate(() => { const s = editor.play.platforms[0]; editor.play.place({ x: s.x + 8, y: s.y, z: s.z + 2, v: { x: 0, y: 0, z: 0 } }); });
  for (const p of [host, guest]) check(await p.evaluate(() => [editor.play.x, editor.play.y, editor.play.z].every(Number.isFinite)), 'both runners have finite positions');
  await host.waitForTimeout(1500);
  await host.evaluate(() => { const p = editor.play, g = p.opponents.find(x => x.id === 'p2'); p.look.yaw = Math.atan2(p.x - g.x, p.z - g.z); }); // the camera looks ahead, so the joiner must be behind the runner
  await host.waitForTimeout(500);
  const seen = await host.evaluate(() => {
    const p = editor.play, g = p.opponents.find(x => x.id === 'p2'), cam = editor.stage.camera;
    const v = [g.x, g.y + 1, g.z, 1], e = cam.matrixWorldInverse.elements, P = cam.projectionMatrix.elements;
    const mul = (M, u) => [0, 1, 2, 3].map(r => M[r] * u[0] + M[4 + r] * u[1] + M[8 + r] * u[2] + M[12 + r] * u[3]);
    const c = mul(P, mul(e, v));
    return { drawn: !g.hidden && g.look.scene.visible, name: g.look.tag?.visible ?? null, onScreen: c[3] > 0 && Math.abs(c[0] / c[3]) < 1 && Math.abs(c[1] / c[3]) < 1, distance: Math.hypot(g.x - p.x, g.z - p.z) };
  });
  check(seen.drawn, 'the joiner\'s runner is drawn on the host\'s computer');
  if (!seen.onScreen) console.log('DEBUG seen', JSON.stringify(seen), await host.evaluate(() => { const g = editor.play.opponents.find(x => x.id === 'p2'); return { g: [g.x, g.y, g.z], me: [editor.play.x, editor.play.y, editor.play.z], yaw: editor.play.look.yaw, cam: editor.stage.camera.position.toArray(), tgt: editor.stage.camera.getWorldDirection ? 'ok' : 'no' }; }));
  check(seen.onScreen, 'the joiner\'s runner is on the screen');
  check(seen.distance > 3 && seen.distance < 8, `they are 4 to 6 m apart (${seen.distance.toFixed(1)} m)`);
  await host.screenshot({ path: `${OUT}friend.png` });
  await guest.waitForFunction(() => editor.play.health.current > 50, null, { timeout: 30000 }).catch(() => {});
  const hp0 = await guest.evaluate(() => editor.play.health.current);
  await host.waitForFunction(() => editor.play.opponents.find(g => g.id === 'p2')?.open, null, { timeout: 20000 });
  await host.evaluate(() => editor.play.opponents.find(g => g.id === 'p2').hit({ x: 0, y: 6, z: 2 }, 10, 1));
  await guest.waitForTimeout(1000);
  const hp1 = await guest.evaluate(() => editor.play.health.current);
  if (!(hp1 < hp0)) console.log('DEBUG shove', JSON.stringify(await host.evaluate(() => { const g = editor.play.opponents.find(x => x.id === 'p2'); return { open: g.open, gone: g.gone, immune: g.effects.immune, clock: g.clock, heard: g.heard, hidden: g.hidden }; })), JSON.stringify(await guest.evaluate(() => ({ immune: editor.play.effects.immune, shielded: editor.play.effects.shielded, cur: editor.play.health.current, max: editor.play.health.max }))));
  check(hp1 < hp0, `a shove from the host reaches the joiner (health ${hp0.toFixed(0)} to ${hp1.toFixed(0)})`);
  await host.evaluate(() => editor.play.finish());
  await guest.evaluate(() => editor.play.finish());
  await host.waitForSelector('#match .results', { timeout: 60000 });
  await guest.waitForSelector('#match .results', { timeout: 60000 });
  check((await host.locator('#match .results button').count()) === 0, 'the results have no button to go on');
  const table = p => p.evaluate(() => editor.match.match.players.map(q => [q.id, q.points, q.lastPlace, q.time]));
  const [h1, g1] = [await table(host), await table(guest)];
  check(JSON.stringify(h1) === JSON.stringify(g1), `the same results on both (${JSON.stringify(h1)})`);
  await host.screenshot({ path: `${OUT}results.png` });
  await host.waitForSelector('#match .draft', { timeout: 60000 });
  await guest.waitForSelector('#match .draft', { timeout: 60000 });
  await host.keyboard.press('Digit1');
  await guest.keyboard.press('Digit2');
  await host.waitForFunction(() => /You picked/.test(document.getElementById('match').textContent), null, { timeout: 15000 });
  await host.screenshot({ path: `${OUT}picked.png` });
  check(true, 'both picked');
  for (const p of [host, guest]) await p.waitForFunction(() => /Race 2 of 6/.test(document.querySelector('#match .race-no')?.textContent || ''), null, { timeout: 90000 });
  check(true, 'race 2 is loaded and shown on both');

  // The host leaves: the joiner is told the match is over, and can go back to the front page.
  await host.click('#stop', { timeout: 15000, force: true }).catch(async e => {
    console.log('DEBUG top', await host.evaluate(() => { const b = document.getElementById('stop').getBoundingClientRect(); const el = document.elementFromPoint(b.x + b.width / 2, b.y + b.height / 2); return [el?.tagName, el?.id, el?.className, el?.parentElement?.id]; }));
    throw e;
  });
  await guest.waitForFunction(() => document.getElementById('match').textContent.includes('The host has gone'), null, { timeout: 20000 });
  check(true, 'the joiner is told the host has gone');
  await guest.click('#match button');
  await guest.waitForSelector('#front:not([hidden])', { timeout: 10000 });
  check(await visible(guest, '#front'), 'then the joiner is back on the front page');

  console.log(failed ? `${failed} failed` : 'OK: front page, hosting, joining by link, names, an unknown code, starting and leaving');
  await b.close();
  process.exit(failed ? 1 : 0);
})().catch(e => { console.log('FAIL', e.stack.slice(0, 600)); process.exit(1); });
