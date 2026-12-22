// The goblin: ticks rules-goblin.js, trips people through the same hit() as the banana, and draws him.
import { ITEMS } from './items.js';
import { PICKUP, rollItem, slip } from './rules-pickups.js';
import { GOBLIN, GoblinRules, isMoving, isOpen } from './rules-goblin.js';
import { at, free, goblinModel, model, THREE } from './view.js';

const TICK = 1 / 60, STILL = { x: 0, y: 0, z: 0 };
const CLIPS = { Appear: 'PopUp', Trip: 'Trip', Laugh: 'Laugh', ShakeFist: 'ShakeFist', FallOver: 'FallOver', HurtFoot: 'HurtFoot', Squeal: 'Squeal', Vanish: 'Vanish' };
const LOOPS = ['Idle', 'Run', 'Laugh', 'ShakeFist', 'HurtFoot'];
// Clips that have to fit a time in the rules.
const FIT = { PopUp: GOBLIN.popUpTime, Trip: GOBLIN.strike, FallOver: GOBLIN.sulkTime, Squeal: GOBLIN.squealTime, Vanish: GOBLIN.vanishTime };
// Bigger than the model, so he shows up from behind a runner.
const SIZE = 1.3;
const TAUNTS = [
  ['Goblined!', 'He thinks that was hilarious.'],
  ['Mind your step!', 'Oops. Too late.'],
  ['Tripped by a goblin', 'Everybody saw that.'],
  ['Have a nice trip?', 'He’ll be telling this one for years.'],
  ['Hee hee hee!', 'Next time, jump over him.'],
  ['Face, meet floor', 'You’ve made a goblin very happy.'],
];

/** Draws one goblin. Uses models/goblin.glb, or a plain one made of simple shapes if there isn't one. */
class GoblinMesh {
  constructor(g) {
    const gltf = goblinModel();
    this.goblin = g;
    this.mesh = new THREE.Group();
    this.mesh.scale.setScalar(SIZE);
    this.time = 0;
    if (gltf) {
      this.mesh.add(gltf.scene);
      this.mixer = new THREE.AnimationMixer(gltf.scene);
      this.clips = Object.fromEntries(gltf.animations.map(c => {
        const a = this.mixer.clipAction(c);
        if (!LOOPS.includes(c.name)) { a.setLoop(THREE.LoopOnce); a.clampWhenFinished = true; }
        if (FIT[c.name]) a.timeScale = c.duration / FIT[c.name];
        return [c.name, a];
      }));
      this.clips.Run.timeScale = 1.6;
    } else this.plain();
    this.mesh.traverse(o => { o.raycast = () => {}; o.frustumCulled = false; });
    this.mesh.rotation.y = Math.atan2(-g.fx, g.fz);
  }

  plain() {
    const put = (geo, color, x, y, z) => { const m = new THREE.Mesh(geo, new THREE.MeshStandardMaterial({ color, roughness: 0.8 })); m.position.set(x, y, z); m.castShadow = true; this.mesh.add(m); };
    put(new THREE.CylinderGeometry(0.06, 0.12, 0.26, 10), '#8a4fc7', 0, 0.2, 0);
    put(new THREE.SphereGeometry(0.15, 14, 10), '#4e9f4a', 0, 0.44, 0);
    for (const s of [1, -1]) {
      put(new THREE.ConeGeometry(0.06, 0.24, 8).rotateZ(-s * Math.PI / 2), '#4e9f4a', s * 0.24, 0.47, 0);
      put(new THREE.SphereGeometry(0.035, 8, 6), '#fff19a', s * 0.055, 0.48, 0.12);
    }
    put(new THREE.ConeGeometry(0.13, 0.2, 12), '#f2483f', 0, 0.62, 0);
  }

  draw(dt) {
    const { goblin: g, mesh } = this, turn = Math.atan2(-g.fx, g.fz) - mesh.rotation.y;
    this.time += dt;
    mesh.position.copy(at(g));
    mesh.rotation.y += Math.atan2(Math.sin(turn), Math.cos(turn)) * Math.min(1, dt * 14);
    if (!this.mixer) {
      mesh.position.y += Math.abs(Math.sin(this.time * 12)) * (g.state === 'Laugh' ? 0.2 : 0.05);
      mesh.rotation.x = g.state === 'FallOver' ? 1.4 : 0;
      return;
    }
    const name = isMoving(g) ? 'Run' : CLIPS[g.state];
    if (name !== this.playing) {
      const next = this.clips[name].reset().play();
      if (this.playing) next.crossFadeFrom(this.clips[this.playing], name === 'Trip' ? 0.05 : 0.1, false);
      this.playing = name;
    }
    this.mixer.update(dt);
  }

  dispose() { this.mixer?.stopAllAction(); this.mesh.removeFromParent(); free(this.mesh); }
}

export class Goblins {
  /** play.options: { goblins: false } turns him off, { seed, race } decide when he comes. */
  constructor(play) {
    const { goblins = true, seed = Math.floor(Math.random() * 2 ** 32), race = 1 } = play.options, { platforms } = play;
    this.play = play;
    this.on = goblins;
    // Not the storm's numbers all over again.
    this.rules = new GoblinRules(seed + 7919, race, platforms[0].z, platforms[platforms.length - 1].z);
    this.shown = new Map(); // goblin: { mesh, target }
    this.drops = new Map();
    play.goblins = this;
  }

  /** What weapons see. There's no pull(), so a rope spear only pricks him. */
  get targets() { return [...this.shown.values()].map(s => s.target); }

  /** For rivals to step round. They only see a third of them coming, or they'd hardly ever be tripped. */
  get dangers() { return this.rules.goblins.filter(g => (g.state === 'Appear' || g.state === 'Trip') && g.mood % 3 === 0); }

  tick() {
    const { play, rules } = this;
    if (!this.on || !play.started) return;
    const runners = play.racers.filter(r => !r.gone && !r.remote)
      .map(r => ({ id: r, x: r.x, y: r.y, z: r.z, grounded: r.grounded !== false, open: r.open !== false, shielded: r.effects.shielded > 0 || r.effects.covered > 0, bystander: r.bystander }));
    for (const e of rules.tick(TICK, runners, play.platforms.filter(p => !p.gone), play.weather.events.marks, play.weather.front)) this[e.kind](e.goblin, e.id);
    for (const g of rules.goblins) {
      const s = this.shown.get(g);
      if (g.state === 'Laugh' && !isMoving(g) && !s.laughed) { s.laughed = true; play.pickups.sound(['goblin_laugh', 'goblin_laugh_2', 'goblin_laugh_3'][g.mood % 3], g); }
    }
    for (const [g, s] of this.shown) if (!rules.goblins.includes(g)) {
      play.pickups.puff({ ...g, y: g.y - 0.35 }, '#a6d98c', 0.8);
      s.mesh.dispose();
      this.shown.delete(g);
    }
    for (const [d, mesh] of this.drops) if (!rules.drops.includes(d)) { mesh.removeFromParent(); this.drops.delete(d); }
  }

  Appeared(g) {
    const { play, rules } = this, mesh = new GoblinMesh(g);
    play.group.add(mesh.mesh);
    this.shown.set(g, { mesh, target: {
      goblin: g,
      get x() { return g.x; }, get y() { return g.y; }, get z() { return g.z; },
      get open() { return isOpen(g); }, get gone() { return !isOpen(g); },
      hit: () => { if (rules.hit(g)) { play.pickups.sound('goblin_squeal', g); this.showDrops(); } },
    } });
    play.pickups.sound('goblin_appear', g);
    if (!g.fromSide) play.pickups.puff({ ...g, y: g.y - 0.5 }, '#b98350', 0.6);
  }

  Tripped(g, runner) {
    const { play } = this;
    play.pickups.sound('goblin_trip', g);
    runner.hit(slip(runner.v || STILL), GOBLIN.damage, PICKUP.banana.stun);
    if (runner === play.me) play.hooks.note(...TAUNTS[g.mood % TAUNTS.length]);
  }

  // The hit does nothing but pop the bubble.
  Blocked(g, runner) { runner.hit(STILL, 0); this.play.pickups.sound('goblin_angry', g); }
  Dodged(g) { this.play.pickups.sound('goblin_angry', g); }

  Collected(_, runner) {
    const { play } = this, { racers } = play;
    play.pickups.sound('pickup', runner);
    runner.give?.(rollItem(play.rng, racers.filter(r => r.z > runner.z).length + 1, racers.length, runner.health.current, ITEMS));
  }

  showDrops() {
    for (const d of this.rules.drops) {
      if (this.drops.has(d)) continue;
      const mesh = model('item_box');
      mesh.scale.setScalar(0.8);
      mesh.position.copy(at(d, 0.1));
      this.play.group.add(mesh);
      this.drops.set(d, mesh);
    }
  }

  draw(dt) {
    for (const { mesh } of this.shown.values()) if (mesh.mesh.visible = Math.abs(mesh.goblin.z - this.play.pos.z) < 110) mesh.draw(dt);
    // Bobs about, and flickers just before it goes.
    for (const [d, mesh] of this.drops) {
      mesh.rotation.y += dt * 2;
      mesh.position.y = d.y + 0.15 + Math.sin(d.timeLeft * 4) * 0.08;
      mesh.visible = d.timeLeft > 3 || Math.sin(d.timeLeft * 25) > 0;
    }
  }

  dispose() { this.shown.forEach(s => s.mesh.dispose()); }
}
