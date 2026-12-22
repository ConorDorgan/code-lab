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
{ // Hanging from a crumbling tile as it drops.
  const g = start(flat('a', { kind: 'solid', x: 0, y: 0, z: 25, w: 46, l: 40 }, { kind: 'crumbling', x: 0, y: 3, z: 30, w: 8, l: 8 }));
  put(g, 0, 1.9, 25.6, { y: -1 });
  g.tick();
  const hung = g.motor.state === 'Hanging';
  g.platforms[2].gone = TICK;
  run(g, 1);
  check('nobody hangs from a tile that has gone', hung && !g.held && g.pos.y < 0.1, g.motor.state);
}
{ // Crossing the line on the same tick as a rival.
  const g = start(flat('a', { kind: 'solid', x: 0, y: 0, z: 25, w: 46, l: 40 }), { rivals: 2 }), end = g.platforms.at(-1), [rival] = g.opponents;
  g.race.left = TICK / 2;
  g.tick();
  put(g, -3, 0.02, end.z, { y: -1 });
  put(rival, 3, 0.02, end.z, { y: -1 });
  rival.brain.start = 9;
  g.tick();
  check('a tie shows the place the results will give', g.took === rival.took && g.race.placeOf(g) === 1, `${g.race.placeOf(g)}`);
}
{ // A long, very thin island is a checkpoint too.
  const g = start(flat('a', { kind: 'solid', x: 0, y: 0, z: 45, w: 2, l: 80 }), { rivals: 7 });
  g.opponents.forEach(r => r.respawn(g.platforms[1]));
  check('rivals come back on the island, however thin', g.opponents.every(r => Math.abs(r.x) < 1));
}

console.log(failed ? `${failed} failed` : 'All good');
process.exitCode = failed ? 1 : 0;
