// Small checks of what happens where parts of the game meet, without a browser. Each one was once a bug.
import { hooks, load, maps, Play, rules, stage } from './headless.mjs';
const { WEAPONS } = await load('rules-weapons.js'), { statsFrom, upgrade } = await load('rules-match.js');
const TICK = 1 / 60;
let failed = 0;
const check = (name, ok, extra = '') => { if (!ok) failed++; console.log(ok ? 'ok  ' : 'FAIL', name, extra); };
const flat = (id, ...pieces) => ({ id, name: id, difficulty: 1, decor: [], exit: { x: 0, y: 0, z: 60 }, pieces: pieces.map(p => ({ item: false, ...p })) });
const start = (map, options = {}, said = {}, stats = rules.BASE) => new Play(stage(), [map], stats, hooks(said), { goblins: false, seed: 1, ...options });
const run = (g, seconds, each) => { for (let i = 0; i < Math.round(seconds * 60); i++) { each?.(i); g.tick(); } };
const put = (r, x, y, z, v = {}) => { r.standing = null; r.pos = { x, y, z }; Object.assign(r.motor.v, { x: 0, y: 0, z: 0 }, v); };

{ // A hill 1.2 m high on a big island. Hanging from it puts the feet below the grass.
  const g = start(flat('a', { kind: 'solid', x: 0, y: 0, z: 25, w: 46, l: 40 }, { kind: 'solid', x: 0, y: 1.2, z: 25, w: 10, l: 10 }));
  put(g, 0, 0.3, 19.6, { y: -1 });
  g.keys.add('up');
  g.tick();
  const hung = g.motor.state === 'Hanging', low = g.pos.y;
  g.keys.clear();
  g.keys.add('down');
  run(g, 0.5);
  check('letting go of a low hill leaves you beside it', hung && low >= 0 && g.standing && Math.abs(g.pos.z - 19) < 4, JSON.stringify(g.pos));
}
{ // Diving at an island and arriving 0.2 m too low.
  const g = start(flat('a', { kind: 'solid', x: 0, y: 0, z: 25, w: 46, l: 40 }));
  put(g, 0, -0.06, 4.6, { y: -1, z: 10.8 });
  g.motor.enter('Diving');
  g.motor.diveUsed = true;
  let back = 0, was = g.pos.z;
  run(g, 0.3, () => { back = Math.min(back, g.pos.z - was); was = g.pos.z; });
  check('coming up a bit short never throws you backwards', back > -0.35, `${back.toFixed(2)} m`);
}
{ // Mashing keys while waiting to come back.
  const g = start(flat('a', { kind: 'solid', x: 0, y: 0, z: 25, w: 46, l: 40 }));
  g.drain(999);
  g.press('dive');
  g.press('jump');
  let dived = false;
  run(g, 1.5, () => { dived ||= !g.falling && g.motor.state !== 'Normal'; });
  check('keys pressed while out of the race do nothing at the checkpoint', !dived && !g.falling);
}

console.log(failed ? `${failed} failed` : 'All good');
process.exitCode = failed ? 1 : 0;
