// Checks that being hurt slows the runner, and that running out sends them back with full health.
const { open } = require('./lib.cjs');
const OUT = (process.env.OUT || require('os').tmpdir()) + '/';
(async () => {
  const { b, p } = await open();
  await p.click('#play');
  await p.waitForTimeout(300);
  console.log(await p.evaluate(() => {
    const g = editor.play, o = [];
    const speed = () => { g.pos.z = -11; g.keys.clear(); g.keys.add('up'); for (let i = 0; i < 40; i++) g.tick(); return +Math.hypot(g.motor.v.x, g.motor.v.z).toFixed(2); };
    o.push('full ' + speed());
    g.hurt(70);
    o.push('at 30: ' + speed());
    g.hurt(40);
    o.push('falling ' + !!g.falling);
    for (let i = 0; i < 60; i++) g.tick();
    o.push('back with ' + g.health.current);
    g.keys.clear();
    g.hurt(68);
    return o.join(', ');
  }));
  await p.waitForTimeout(200);
  await p.screenshot({ path: OUT + 'health.png' });
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });
