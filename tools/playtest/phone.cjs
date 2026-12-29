// Plays on a pretend phone with real touches: the front page, running, looking, the buttons and the screens of a match.
const { chromium, devices } = require('playwright'), path = require('path');
const OUT = process.env.OUT || './', PORT = process.env.PORT || 4321, THREE = process.env.THREE_DIR || path.join(__dirname, 'node_modules/three');
const only = process.argv[2]; // a name, to run one
const sizes = { iphone: devices['iPhone 13 landscape'], small: { ...devices['iPhone SE landscape'], viewport: { width: 667, height: 331 } } };
let bad = 0;
const check = (ok, text) => { console.log(ok ? 'ok  ' : 'FAIL', text); if (!ok) bad++; };
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  for (const [name, device] of Object.entries(sizes)) {
    if (only && name !== only) continue;
    const c = await b.newContext({ ...device, defaultBrowserType: undefined }), p = await c.newPage(), shot = n => p.screenshot({ path: `${OUT}phone-${name}-${n}.png` });
    p.on('pageerror', e => check(false, `page error ${e.message}`));
    await p.route('https://cdn.jsdelivr.net/npm/three@0.180.0/**', r => r.fulfill({ path: path.join(THREE, r.request().url().split('three@0.180.0/')[1]), contentType: 'text/javascript' }));
    await p.route('https://fonts.g*/**', r => r.abort());
    await p.goto(`http://localhost:${PORT}/`);
    await p.waitForFunction(() => window.editor && !document.getElementById('cpu-go').disabled, null, { timeout: 60000 });
    await p.waitForTimeout(500);
    await shot('front');
    check(!(await p.isVisible('#editor-go')), `${name}: no map editor on a phone`);
    await p.tap('#cpu-go');
    await p.waitForFunction(() => editor.play?.started, null, { timeout: 90000 });
    const cdp = await c.newCDPSession(p), touch = (type, points) => cdp.send('Input.dispatchTouchEvent', { type, touchPoints: points.map(([x, y, id]) => ({ x, y, id })) });
    const { width: w, height: h } = device.viewport, at = () => p.evaluate(() => { const q = editor.play; return { x: q.pos.x, y: q.pos.y, z: q.pos.z, yaw: q.look.yaw, stick: { ...q.stick }, vz: q.motor.v.z }; });
    const mid = async s => { const r = await p.locator(s).boundingBox(); return [r.x + r.width / 2, r.y + r.height / 2]; };
    const a = await at();
    await touch('touchStart', [[120, h - 100, 1]]);
    await touch('touchMove', [[120, h - 160, 1]]);
    await p.waitForTimeout(700);
    const run = await at();
    check(run.stick.y > 0.95 && run.z > a.z + 0.3, `${name}: the stick runs forwards (${(run.z - a.z).toFixed(1)} m)`);
    const jump = await mid('.tap.jump');
    // The runner may be climbing a ledge, when jumps are ignored, so it gets three presses.
    await p.evaluate(() => { const q = editor.play, tick = q.tick.bind(q); window.jumps = 0; window.told = []; const press = q.press.bind(q); q.press = n => { told.push(`${n} y ${q.pos.y.toFixed(1)} ${q.motor.state} stun ${q.motor.stun.toFixed(1)} ${q.grounded ? 'on the ground' : 'in the air'}`); press(n); }; q.tick = () => { const was = q.motor.v.y; tick();  if (was < 5 && q.motor.v.y > 7) window.jumps++; }; });
    let presses = 0, jumped = false;
    while (!jumped && presses++ < 3) {
      await touch('touchStart', [[120, h - 160, 1], [...jump, 2]]);
      jumped = await p.waitForFunction(() => window.jumps > 0, null, { timeout: 2500 }).then(() => true, () => false);
      if (!jumped) { await touch('touchEnd', []); await touch('touchStart', [[120, h - 100, 1]]); await touch('touchMove', [[120, h - 160, 1]]); } // it can't lift just one
    }
    check(jumped, `${name}: Jump works while running (press ${presses})${jumped ? '' : JSON.stringify(await p.evaluate(() => [told, editor.play.time.toFixed(1), document.getElementById('match').className]))}`);
    await touch('touchMove', [[120, h - 160, 1]]); // lifts the other finger
    const before = await at();
    await touch('touchStart', [[120, h - 160, 1], [w * 0.55, h * 0.4, 3]]);
    await touch('touchMove', [[120, h - 160, 1], [w * 0.55 + 60, h * 0.4, 3]]);
    await p.waitForTimeout(200);
    const turned = await at();
    check(Math.abs(turned.yaw - before.yaw - 0.372) < 0.05, `${name}: dragging on the right looks round while running (${(turned.yaw - before.yaw).toFixed(2)})`);
    await touch('touchEnd', []);
    await p.waitForTimeout(100);
    check((await at()).stick.y === 0, `${name}: letting go stops`);
    await p.evaluate(() => { const q = editor.play; q.give('pistol'); });
    await p.waitForTimeout(500);
    await shot('race');
    await p.waitForTimeout(100);
    check(await p.evaluate(() => { const r = s => document.querySelector(s).getBoundingClientRect(), h = r('#hint'), a = r('.tap.aim'), n = r('#note'), i = r('#item'); return h.right <= a.left && n.right <= i.left; }), `${name}: the messages cover nothing`);
    const taps = await p.evaluate(() => [...document.querySelectorAll('.tap:not([hidden])')].map(e => { const r = e.getBoundingClientRect(); return [e.textContent, r.x + r.width / 2, r.y + r.height / 2, r.width / 2, r.top, r.right]; }));
    check(taps.every(t => t[4] >= 0 && t[5] <= w), `${name}: buttons are on the screen: ${taps.map(t => t[0]).join(', ')}`);
    check(taps.every((s, i) => taps.every((t, k) => k <= i || Math.hypot(s[1] - t[1], s[2] - t[2]) >= s[3] + t[3] - 1)), `${name}: no buttons overlap`);
    if (await p.isVisible('.tap.aim')) {
      await p.touchscreen.tap(...await mid('.tap.aim'));
      check(await p.evaluate(() => editor.play.aim.held), `${name}: Aim stays up after a tap`);
      const had = await p.evaluate(() => editor.play.item?.uses);
      await p.waitForTimeout(600);
      // Nobody can shoot while stunned, falling or climbing, and a rival may have just bumped into this one.
      const state = () => p.evaluate(() => { const q = editor.play; return { able: q.motor.state === 'Normal' && !(q.motor.stun > 0) && !q.falling && !q.effects.frozen, state: q.motor.state, stun: q.motor.stun, falling: q.falling, item: q.item, race: q.race?.waiting }; });
      let was;
      for (let tries = 0; tries < 3; tries++) {
        await p.waitForFunction(() => { const q = editor.play; return q.motor.state === 'Normal' && !(q.motor.stun > 0) && !q.falling && !q.effects.frozen; }, null, { timeout: 8000 }).catch(() => {});
        was = await state();
        await p.touchscreen.tap(...await mid('.tap.use'));
        await p.waitForTimeout(200);
        if (await p.evaluate(n => editor.play.item?.uses < n || !editor.play.item, had)) break;
        console.log('     not yet:', JSON.stringify([was, await state()]));
      }
      check(await p.evaluate(n => editor.play.item?.uses < n || !editor.play.item, had), `${name}: Use shoots`);
    } else check(false, `${name}: Aim shows with a pistol`);
    // Everyone to the finish.
    await p.evaluate(() => { const q = editor.play, f = q.platforms.find(o => o.finish); for (const r of q.racers) r.place({ x: f.x, y: f.y, z: f.z, v: { x: 0, y: 0, z: 0 } }); });
    await p.waitForSelector('.results', { timeout: 60000 });
    await p.waitForTimeout(1800);
    await shot('results');
    await p.tap('.results .go');
    await p.waitForTimeout(900);
    await shot('draft');
    check(await p.evaluate(() => { const r = document.querySelector('.cards').getBoundingClientRect(); return r.top >= 0 && r.bottom <= innerHeight; }), `${name}: all three upgrades fit`);
    await p.tap('.card');
    await p.waitForTimeout(500);
    check(await p.evaluate(() => editor.match.me.upgrades.length === 1), `${name}: tapping an upgrade picks it`);
    await p.tap('.draft .leave');
    check(await p.isVisible('#front'), `${name}: leaving goes back to the front page`);
    if (name === 'iphone') {
      await p.evaluate(() => document.exitFullscreen?.().catch(() => {}));
      await p.waitForTimeout(300);
      await p.setViewportSize({ width: 390, height: 664 });
      await p.waitForTimeout(300);
      await shot('upright');
      await p.tap('#cpu-go');
      await p.waitForTimeout(800);
      check(await p.isVisible('#turn'), 'held upright, it asks to be turned');
    }
    await c.close();
  }
  await b.close();
  console.log(bad ? `${bad} failed` : 'All good');
  process.exit(bad ? 1 : 0);
})();
