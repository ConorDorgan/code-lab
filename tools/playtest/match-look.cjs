// Pictures of a match at two sizes, light and dark: the race with its extra display, the results, the upgrade cards and the podium.
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
const looks = [['light', 1360, 820], ['dark', 1920, 1080], ['dark', 1360, 820]];
const [only] = process.argv.slice(2);
(async () => {
  for (const [colorScheme, width, height] of looks.filter((_, i) => only === undefined || i === +only)) {
    const { b, p } = await open({ rivals: true, colorScheme, viewport: { width, height } });
    const shot = async name => { await p.waitForTimeout(1800); await p.screenshot({ path: `${OUT}${name}-${colorScheme}-${width}.png` }); };
    await p.selectOption('#rivals', '7'); // the fullest screens
    await p.evaluate(() => {
      editor.startMatch(5);
      const { match } = editor.match;
      // Skip ahead: everyone has some upgrades, and this is the last race but one.
      const all = ['grappling_hook', 'umbrella', 'trampoline_butt', 'quick_feet'], load = id => import(new URL('./rules-match.js', location.href)).then(m => m.upgrade(id));
      return Promise.all(all.map(load)).then(list => {
        match.players.forEach((q, i) => { q.upgrades = i ? [list[i % 4]] : [...list, list[3]]; q.points = (i * 7) % 23; q.lastPlace = i + 1; });
        match.race = 5;
        match.phase = 'ReadyToRace';
        editor.match.race();
      });
    });
    // Everyone runs by themselves for a while, then the first few finish.
    await p.evaluate(() => {
      const g = editor.play, race = g.race;
      for (let i = 0; i < 60 * 4; i++) g.tick();
      const island = g.platforms.filter(q => q.checkpoint)[2];
      g.respawn(island);
      g.effects.immune = 0;
      g.pos.y += 9; g.pos.z += island.l / 2 - 1; g.standing = null; g.keys.add('jump'); g.keys.add('up');
      for (const r of race.rivals.slice(0, 2)) { r.respawn(g.platforms.at(-1)); r.done = true; race.finished(r); }
      for (let i = 0; i < 40; i++) g.tick();
    });
    await p.evaluate(() => { const { frame } = editor.play; editor.play.eased = false; editor.play.focus = null; editor.play.frame = d => frame.call(editor.play, d && 0); }); // hold still for the picture
    await shot('race');
    await p.evaluate(() => { const g = editor.play; for (const r of g.race.rivals.slice(2, 6)) { r.penalty = 5; r.respawn(g.platforms.at(-1)); r.done = true; g.race.finished(r); } while (!editor.match.watch.over) g.tick(); while (!editor.match.screen) editor.match.frame(0.1); });
    await shot('results');
    await p.keyboard.press('Enter');
    await shot('draft');
    await p.keyboard.press('ArrowRight');
    await p.keyboard.press('ArrowRight');
    await p.keyboard.press('Enter');
    await shot('picked');
    await p.keyboard.press('Enter');
    await p.waitForFunction(() => editor.match.match.isFinal && editor.play);
    await p.evaluate(() => { const g = editor.play; g.started = true; [g, ...g.race.rivals].forEach((r, i) => { r.respawn(g.platforms.at(-1)); r.done = true; g.race.finished(r); }); g.race.left = 0; while (!editor.match.watch.over) g.tick(); while (!editor.match.screen) editor.match.frame(0.1); });
    await p.waitForTimeout(700);
    await p.keyboard.press('Enter');
    await shot('podium');
    await b.close();
  }
})().catch(e => { console.error(e); process.exit(1); });
