// What a race leaves behind on the screens after it: time runs out while the player is looking through the scope, in the storm.
const { open } = require('./lib.cjs');
let failed = 0;
const check = (name, ok, extra = '') => { if (!ok) failed++; console.log(ok ? 'ok  ' : 'FAIL', name, extra); };
(async () => {
  const { b, p } = await open({ rivals: true, viewport: { width: 700, height: 420 } });
  const frames = () => p.evaluate(() => new Promise(done => { let n = 3; const next = () => --n ? requestAnimationFrame(next) : done(); requestAnimationFrame(next); }));
  await p.evaluate(() => { const { play, pause } = HTMLMediaElement.prototype; HTMLMediaElement.prototype.play = function () { if (this.loop) window.blowing = true; return play.call(this); }; HTMLMediaElement.prototype.pause = function () { if (this.loop) window.blowing = false; return pause.call(this); }; });
  const look = () => p.evaluate(() => ({ scope: !document.querySelector('.scope').hidden, cross: getComputedStyle(document.querySelector('.cross')).display !== 'none', fov: Math.round(editor.stage.camera.fov), wind: !!window.blowing, textures: editor.stage.renderer.info.memory.textures, geometries: editor.stage.renderer.info.memory.geometries }));
  await p.selectOption('#rivals', '7');
  await p.click('#full-match');
  await p.waitForFunction(() => document.pointerLockElement);
  const start = [];
  for (let race = 1; race <= 6; race++) {
    await p.evaluate(() => { const g = editor.play; for (let i = 0; i < 200; i++) g.tick(); g.give('sniper'); g.aim.held = true; for (let i = 0; i < 30; i++) g.tick(); });
    await frames();
    start.push(await look());
    if (race === 1) check('looking through the scope', start[0].scope && start[0].fov < 20);
    // A rival wins, and the player sits in the storm until time runs out.
    await p.evaluate(() => {
      const g = editor.play, [rival] = g.opponents;
      rival.respawn(g.platforms.at(-1));
      rival.done = true;
      g.race.finished(rival);
      g.drain = () => {};
      while (!editor.match.watch.over) { g.aim.held = true; g.tick(); }
      g.weather.gust = 0.9;
    });
    await frames();
    const last = await look();
    await p.evaluate(() => { while (!editor.match.screen) editor.match.frame(0.1); });
    await frames();
    const now = await look();
    check(`race ${race}: the results put the scope away and stop the wind`, last.wind && !now.scope && !now.cross && now.fov === 60 && !now.wind, JSON.stringify([last, now]));
    await p.waitForTimeout(700);
    await p.keyboard.press('Enter');
    await p.waitForTimeout(700);
    if (race === 6) break;
    await p.keyboard.press('2');
    await p.waitForTimeout(400);
    await p.keyboard.press('Enter');
    await p.waitForFunction(() => !editor.match.screen);
  }
  const podium = await look();
  check('the podium is seen from the right place', podium.fov === 60 && !podium.scope && !podium.cross);
  check('races don’t fill up the graphics memory', start[5].textures < start[1].textures + 12, start.map(s => `${s.textures}/${s.geometries}`).join(' '));
  await p.keyboard.press('Enter');
  await p.waitForFunction(() => editor.play);
  check('a new match says how to play again', await p.evaluate(() => !document.querySelector('#hint').hidden));
  await b.close();
  console.log(failed ? `${failed} failed` : 'All good');
  process.exitCode = failed ? 1 : 0;
})().catch(e => { console.error(e); process.exit(1); });
