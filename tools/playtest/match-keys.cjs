// A match by keyboard only, with the real mouse capture: it's let go for every screen and taken back for every race.
const { open } = require('./lib.cjs');
let failed = 0;
const check = (name, ok, extra = '') => { if (!ok) failed++; console.log(ok ? 'ok  ' : 'FAIL', name, extra); };
(async () => {
  const { b, p } = await open({ rivals: true, viewport: { width: 700, height: 420 } });
  const until = (f, ms = 20000) => p.waitForFunction(f, null, { timeout: ms, polling: 50 }).then(() => true, () => false);
  const held = () => !!document.pointerLockElement, free = () => !document.pointerLockElement;
  // Puts everyone over the line, then plays on until the results show.
  const endRace = () => p.evaluate(() => { const g = editor.play; g.started = true; g.race.left = 0; [g, ...g.race.rivals].forEach(r => { r.respawn(g.platforms.at(-1)); r.done = true; g.race.finished(r); }); while (!editor.match.watch.over) g.tick(); while (!editor.match.screen) editor.match.frame(0.1); });
  await p.selectOption('#rivals', '3');
  await p.focus('#full-match');
  await p.keyboard.press('Enter');
  check('a race starts from the keyboard with the mouse captured', await until(held) && await p.evaluate(() => !!editor.match && editor.play.racers.length === 4));
  await p.keyboard.press('KeyR');
  check('R doesn’t restart a match race', await p.evaluate(() => editor.match.play === editor.play));
  await p.evaluate(() => document.exitPointerLock()); // what the browser does with Esc
  check('Esc lets go of the mouse', await until(() => document.pointerLockElement === null && !document.querySelector('#grab').hidden));
  const was = await p.evaluate(() => editor.play.time);
  await p.waitForTimeout(500);
  check('the race waits', await p.evaluate(t => editor.play.time === t, was));
  await p.keyboard.press('Escape');
  await p.keyboard.press('Escape');
  check('Esc never leaves the match', await p.evaluate(() => !!editor.match));
  await p.waitForTimeout(1300);
  await p.focus('#grab');
  await p.keyboard.press('Enter');
  check('Enter carries on', await until(held) && await until(() => document.querySelector('#grab').hidden));
  for (let race = 1; race <= 6; race++) {
    await endRace();
    check(`race ${race}: the mouse is free for the results`, await until(free) && await p.evaluate(() => document.querySelector('#grab').hidden && document.activeElement === editor.match.next));
    await p.waitForTimeout(700);
    await p.keyboard.press('Enter');
    if (race === 6) break;
    check('the cards show', await until(() => document.querySelectorAll('.card').length === 3));
    await p.waitForTimeout(700);
    if (race % 2) await p.keyboard.press(`Digit${race % 3 + 1}`);
    else { await p.keyboard.press('Tab'); await p.keyboard.press('ArrowRight'); await p.keyboard.press('Enter'); }
    check('an upgrade was picked', await until(() => editor.match.match.phase === 'ReadyToRace') && await p.evaluate(n => editor.match.me.upgrades.length === n, race));
    await p.waitForTimeout(400);
    await p.keyboard.press('Enter');
    check('the next race has the mouse again', await until(held) && await p.evaluate(n => editor.match.match.race === n + 1 && !editor.match.screen, race));
  }
  check('the podium shows with the mouse free', await until(() => !!document.querySelector('.podium')) && await p.evaluate(() => !editor.play && !document.pointerLockElement));
  await p.waitForTimeout(700);
  await p.keyboard.press('Enter');
  check('play again starts afresh', await until(held) && await p.evaluate(() => editor.match.match.race === 1 && !editor.match.me.upgrades.length));
  await p.evaluate(() => document.querySelector('#stop').click());
  check('leaving goes back to the editor', await until(free) && await p.evaluate(() => !editor.match && !editor.play && !document.body.classList.contains('playing')));
  await b.close();
  console.log(failed ? `${failed} failed` : 'All good');
  process.exitCode = failed ? 1 : 0;
})().catch(e => { console.error(e); process.exit(1); });
