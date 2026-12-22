// Runs the bot through a whole race with the storm and events on. For storm.cjs, with bot.js loaded too.
// race(ids, { seed, race, dodge, falls, storm }): dodge gets out of circles 0.3 s after they show and leans into gusts, falls trips it that many
// times, spread evenly, and idle stands still and lets the storm throw it all the way to the last checkpoint. Returns what got it.
window.race = async (ids, { seed = 1, race = 1, limit = 420, dodge = false, falls = 0, storm = true, only, idle = false, pace = 1 } = {}) => {
  const { check, CHECKPOINT } = R;
  editor.run(ids, { storm, seed, race, goblins: false });
  const g = editor.play, w = g.weather, o = { x: 0, y: 0, z: 0 }, tripped = [];
  let base = 0;
  g.motor.stats = { ...g.motor.stats, moveSpeed: g.motor.stats.moveSpeed * pace };
  // One route through every section.
  window.ROUTE = [];
  for (const map of g.maps) {
    for (const s of check(map).route) if (s.piece >= 0 || !base) ROUTE.push({ ...s, piece: s.piece + base, x: s.x.map(v => v + o.x), z: s.z.map(v => v + o.z), y: s.y + o.y });
    base += map.pieces.length + 1;
    o.x += map.exit.x; o.y += map.exit.y; o.z += map.exit.z + CHECKPOINT.l;
  }
  const out = { bolts: 0, struck: 0, rocks: 0, rockHits: 0, stormDeaths: 0, otherDeaths: 0, falls: 0, blown: 0, closest: 999, inStorm: 0, events: {} };
  if (only) { const at = w.events; at.scheduled = false; w.always = only; }
  g.hooks.sound = g.hooks.loop = g.hooks.note = g.hooks.item = () => {};
  g.give = () => {}; // no pick-ups, so only the course and the weather count
  const land = w.land, hurt = g.hurt, drain = g.drain, tick = g.tick, respawn = g.respawn;
  let source = null, last = null;
  w.land = m => { if (m.kind === 'Lightning') out.bolts++; else out.rocks++; for (const f of w.falling) if (f.m === m) f.mesh.removeFromParent(), f.rock?.removeFromParent(); w.falling = w.falling.filter(f => f.m !== m); };
  g.hurt = function (n, k, s) { if (n === 100) { out.struck++; source = 'bolt'; } else if (n === 25) { out.rockHits++; source = 'rock'; } else source = 'course'; hurt.call(g, n, k, s); source = null; };
  g.drain = function (n) { const was = g.falling; drain.call(g, n); if (!source && n) out.inStorm += 1 / 60; if (g.falling && !was && source !== 'bolt') source ? out.otherDeaths++ : out.stormDeaths++; };
  g.respawn = function (p) { if (p !== g.checkpoint) out.blown++; respawn.call(g, p); };
  const every = 150 / (falls + 1);
  g.tick = () => {
    if (only) { w.events.current = only; w.events.warning = 0; w.events.duration = 1e9; w.events.time = 1; }
    if (falls > tripped.length && g.clock > every * (tripped.length + 1) && !g.falling) { tripped.push(g.clock); g.falling = 0.8; }
    if (idle && g.platforms.filter(p => p.checkpoint).at(-2) !== g.checkpoint) { g.stick = { x: 0, y: g.started ? 0 : 0.01 }; g.pressed = {}; }
    if ((dodge || only) && !g.falling) {
      const push = w.events.windPush(!!g.standing, g.motor.state !== 'Normal') / 8;
      window.WIND = push * 8;
      if (push && g.motor.noSteer <= 0) { const x = Math.max(-1, Math.min(1, g.stick.x - push)); g.stick = { x, y: Math.max(-Math.sqrt(1 - x * x), Math.min(Math.sqrt(1 - x * x), g.stick.y)) }; }
    }
    if (dodge && !g.falling) {
      const { pos, motor } = g, warn = m => m.kind === 'Lightning' ? 1.25 : 1.15;
      const m = w.events.marks.filter(m => warn(m) - m.timeLeft > 0.3 && Math.hypot(pos.x + motor.v.x * m.timeLeft - m.x, pos.z + motor.v.z * m.timeLeft - m.z) < m.radius + 0.7 || (Math.hypot(pos.x - m.x, pos.z - m.z) < m.radius + 0.5 && warn(m) - m.timeLeft > 0.3))[0];
      if (m && g.standing) {
        const p = g.standing, ahead = m.z - pos.z;
        // Stop short if it's in front, otherwise run out of it, sideways if there's room.
        const side = pos.x >= m.x ? 1 : -1, room = side > 0 ? p.x + p.w / 2 - (m.x + m.radius) : m.x - m.radius - (p.x - p.w / 2);
        g.stick = ahead > m.radius + 0.6 ? { x: 0, y: -motor.v.z / 8 } : ahead < -0.5 && p.z + p.l / 2 - m.z > m.radius + 1 ? { x: 0, y: 1 } : { x: room > 1 ? side : -side, y: 0 };
        g.pressed.jump = false;
      }
    }
    const was = g.falling, { current } = w.events;
    tick.call(g);
    if (w.events.current && w.events.current !== last) out.events[w.events.current] = (out.events[w.events.current] || 0) + 1;
    last = w.events.current;
    if (g.falling && !was && !g.health.gone && !(falls && tripped[tripped.length - 1] === g.clock)) { out.falls++; if (current) (out.fellDuring ||= {})[current] = (out.fellDuring[current] || 0) + 1; }
    if (g.started && g.clock > 8 && !g.falling) out.closest = Math.min(out.closest, g.pos.z - w.front);
  };
  const r = bot(limit);
  window.ROUTE = null;
  window.WIND = 0;
  return { ...out, tripped: tripped.length, done: r.done, t: +(r.t + g.penalty).toFixed(1), k: r.k, length: Math.round(o.z) };
};
