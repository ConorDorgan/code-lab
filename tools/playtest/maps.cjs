// Pictures of every map for checking by eye: the whole map from above, and the dog yards from the near edge.
// node maps.cjs [part parts]. Writes map-<id>.png and dogs-<id>.png (dogs-<id>-2.png for a second yard) to OUT.
const { open } = require('./lib.cjs');
const fs = require('fs'), path = require('path');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
const [part, parts] = process.argv.slice(2).map(Number);
const ids = Object.fromEntries(fs.readFileSync(path.join(__dirname, '../../core/Runtime/Resources/sections.txt'), 'utf8').split('\n')
  .filter(l => l.startsWith('section ')).map(l => { const [, id, , ...name] = l.split(' '); return [name.join(' '), id]; }));

(async () => {
  const { b, p } = await open();
  const names = (await p.locator('.map span').allTextContents()).filter((_, i) => i % (parts || 1) === (part || 0));
  for (const n of names) {
    const id = ids[n];
    if (!id) throw new Error(`no section id for "${n}"`);
    await p.click(`.map >> text="${n}"`);
    await p.click('#fit');
    await p.waitForTimeout(500);
    await p.screenshot({ path: OUT + `map-${id}.png` });
    const yards = await p.evaluate(() => editor.map.pieces.filter(q => q.kind === 'dogs').length);
    if (yards) {
      await p.click('#play');
      await p.evaluate(() => {
        const g = editor.play, yards = g.platforms.filter(q => q.kind === 'dogs');
        window.setup = yard => {
          g.respawn(g.platforms[0]);
          g.pos.x = yard.x; g.pos.z = yard.z - 20.3;
          g.look = { yaw: 0, pitch: 0.3 }; g.eased = false; g.focus = null;
          g.keys.clear();
        };
        window.yards = yards;
      });
      for (let k = 0; k < yards; k++) {
        await p.evaluate(k => setup(yards[k]), k);
        await p.waitForTimeout(800);
        await p.screenshot({ path: OUT + (k ? `dogs-${id}-${k + 1}.png` : `dogs-${id}.png`) });
      }
      await p.evaluate(() => document.getElementById('stop').click());
    }
    console.log(n.padEnd(16), id.padEnd(16), `${yards} dog yard${yards === 1 ? '' : 's'}`);
  }
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });
