// A whole online match with two pages of one browser: both join, start, both finish each race, the results and the picks
// match on both, six races to the podium, then Play again brings both back to the lobby. Rooms go over BroadcastChannel.
// Run with the editor served on PORT (default 4510): node tools/playtest/online.cjs. Pictures go in OUT.
const { chromium } = require('playwright');
const path = require('path');
const { channelTransport } = require('./rooms.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
const PORT = process.env.PORT || 4510;
const THREE = process.env.THREE_DIR || path.join(__dirname, 'node_modules/three');
let failed = 0;
const check = (ok, what) => { if (!ok) failed++; console.log(ok ? 'ok  ' : 'FAIL', what); };

(async () => {
  const b = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const c = await b.newContext({ viewport: { width: 1280, height: 720 } });
  await c.addInitScript(channelTransport);
  await c.route('https://cdn.jsdelivr.net/npm/three@0.180.0/**', r => r.fulfill({ path: path.join(THREE, r.request().url().split('three@0.180.0/')[1]), contentType: 'text/javascript' }));
  await c.route('https://fonts.g*/**', r => r.abort());
  const open = async (url, name) => {
    const p = await c.newPage();
    p.on('pageerror', e => { failed++; console.log('PAGEERROR', name, e.message.slice(0, 300)); });
    p.on('console', m => { if (['error', 'warning'].includes(m.type()) && !/GPU|GL Driver|fonts|ERR_FAILED/.test(m.text())) { failed++; console.log('CONSOLE', m.type(), name, m.text().slice(0, 200)); } });
    await p.goto(`http://localhost:${PORT}/${url}`);
    await p.waitForFunction(() => document.body.classList.contains('ready'), null, { timeout: 60000 });
    return p;
  };
  // The draft clock at the moment the cards are put on the screen.
const cardsLeft = p => p.evaluate(() => new Promise(res => {
  const ready = () => { const d = document.querySelector('#match .draft'); if (d) { res(editor.match.sync.draftLeft()); return true; } return false; };
  if (ready()) return;
  const mo = new MutationObserver(() => { if (ready()) mo.disconnect(); });
  mo.observe(document.getElementById('match'), { childList: true, subtree: true });
}));
const table = p => p.evaluate(() => editor.match.match.players.map(q => [q.id, q.points, q.lastPlace, q.time]));
  const visible = (p, sel) => p.evaluate(s => { const e = document.querySelector(s); return !!e && !e.hidden && e.getClientRects().length > 0; }, sel);

  const host = await open('', 'host');
  await host.fill('#name', 'Sam');
  await host.click('#host-go');
  await host.waitForSelector('#lobby:not([hidden])', { timeout: 10000 });
  const code = await host.textContent('#room-code');
  const guest = await open(`?join=${code}`, 'guest');
  await guest.fill('#name', 'Alex');
  await guest.click('#join-go');
  await guest.waitForSelector('#lobby:not([hidden])', { timeout: 10000 });
  await host.click('#start-match');
  for (const p of [host, guest]) await p.waitForFunction(() => /Race 1 of 6/.test(document.querySelector('#match .race-no')?.textContent || ''), null, { timeout: 60000 }).catch(async e => {
    console.log('DEBUG', JSON.stringify(await p.evaluate(() => ({ lobby: document.getElementById('lobby').hidden, front: document.getElementById('front').hidden, match: document.getElementById('match').textContent.slice(0, 120), game: !!editor.match, phase: editor.match?.match?.phase, race: editor.match?.match?.race, loading: !!editor.match?.sync?.loading, play: !!editor.play, note: document.getElementById('lobby-error').textContent, err: window.__err || null }))));
    throw e;
  });
  check(true, 'both are in race 1');

  for (let race = 1; race <= 6; race++) {
    for (const p of [host, guest]) await p.waitForFunction(() => editor.play?.started === true, null, { timeout: 60000 });
    if (race === 1) await host.screenshot({ path: `${OUT}online-race1.png` });
    // Both runners reach the line: each computer reports its own finish.
    await host.evaluate(() => editor.play.finish());
    await guest.evaluate(() => editor.play.finish());
    const pendingCards = race < 6 ? cardsLeft(host) : null;  // watching from here, so the reading is taken as the cards come up
    for (const p of [host, guest]) await p.waitForSelector('#match .results', { timeout: 60000 });
    const [h, g] = [await table(host), await table(guest)];
    check(JSON.stringify(h) === JSON.stringify(g), `race ${race}: the same results on both ${JSON.stringify(h)}`);
    if (race === 6) {
      for (const p of [host, guest]) await p.waitForSelector('#match .podium', { timeout: 90000 });
      check(await visible(host, '#match .podium'), 'the podium comes up after the final race');
      await host.screenshot({ path: `${OUT}podium.png` });
      break;
    }
    await host.waitForSelector('#match .draft', { timeout: 90000 });
    const left = await pendingCards;
    check(left >= 19.5 && left <= 20, `race ${race}: the cards show with all 20 s (${left.toFixed(2)})`);
    await guest.waitForSelector('#match .draft', { timeout: 90000 });
    await host.keyboard.press('Digit1');
    await guest.keyboard.press('Digit2');
    for (const p of [host, guest]) await p.waitForFunction(() => /Race \d of 6|Final race/.test(document.querySelector('#match .race-no')?.textContent || '') && document.querySelectorAll('#match .draft').length === 0, null, { timeout: 90000 }).catch(async e => {
      console.log('DEBUG picks', race, JSON.stringify(await p.evaluate(() => ({ race: editor.match.match.race, phase: editor.match.match.phase, picks: editor.match.match.players.map(q => [q.id, !!q.offer, q.upgrades.length]), due: editor.match.sync.due.length, draft: document.querySelectorAll('#match .draft').length, text: document.querySelector('#match .race-no')?.textContent, state: editor.match.sync.draftAt }))));
      throw e;
    });
    const next = race + 1;
    for (const p of [host, guest]) await p.waitForFunction(n => new RegExp(n === 6 ? 'Final race' : `Race ${n} of 6`).test(document.querySelector('#match .race-no')?.textContent || ''), next, { timeout: 90000 }).catch(async e => {
      console.log('DEBUG race', race, JSON.stringify(await p.evaluate(() => ({ race: editor.match.match.race, phase: editor.match.match.phase, picks: editor.match.match.players.map(q => [q.id, !!q.offer, q.upgrades.length]), due: editor.match.sync.due.length, left: editor.match.sync.gone.size, draft: document.querySelectorAll('#match .draft').length, text: document.querySelector('#match .race-no')?.textContent }))));
      throw e;
    });
    check(true, `race ${next} is loaded on both`);
  }

  // Play again: the host reopens the room, and both are back in the lobby.
  await host.click('#match button:not([disabled]).go');
  await host.waitForSelector('#lobby:not([hidden])', { timeout: 20000 });
  await guest.waitForSelector('#lobby:not([hidden])', { timeout: 20000 });
  check(await visible(guest, '#lobby') && await visible(host, '#lobby'), 'Play again brings both back to the lobby');
  check((await host.textContent('#room-code')) === code, 'with the same room code');
  await host.screenshot({ path: `${OUT}play-again.png` });

  console.log(failed ? `${failed} failed` : 'OK: a whole online match, six races to the podium on two pages, and Play again');
  await b.close();
  process.exit(failed ? 1 : 0);
})().catch(e => { console.log('FAIL', e.stack.slice(0, 600)); process.exit(1); });
