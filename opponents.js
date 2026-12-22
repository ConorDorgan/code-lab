// Everyone else on the course. Each one has x, y, z (feet), `open`, hit(knockback, damage, stun, immune), tick(), draw(dt, near) and dispose().
// A knockback of 0 only hurts, and `immune` is how long they're safe afterwards. pull(velocity) is called every tick while a rope
// drags them, and `gone` lets go of it. Leave pull out for anything ropes shouldn't grab.
// `effects` is what pick-ups are doing to them: hit() must do nothing when effects.takeHit() is false, `open` is false while
// effects.immune, and place({ x, y, z, v }) moves them for the swapper. Pick-ups hold anyone frozen still, but speedFactor
// and floating are for the runner to obey. `grounded`, `v`, `facing` ({ x, z }) and drop() (loses what's in hand) are optional.
// The storm calls drain(amount), also optional: health lost without being hit. A `bystander` can be struck by events but isn't aimed at.
// Runners should obey play.weather.events (gravityFactor, traction, windPush) and come back at play.respawnFrom(checkpoint).
import { GRAVITY, Health } from './rules.js';
import { Effects, IMMUNE } from './rules-pickups.js';
import { HealthBar } from './healthbar.js';
import { at, runnerModel, THREE } from './view.js';

const TICK = 1 / 60;

/** Someone to shoot at: stands on an island, gets knocked away, then comes back. */
export class Dummy {
  constructor(p, group) {
    const { scene, animations } = runnerModel();
    // In the clear middle of the island (hills are at the sides), facing the runner.
    this.home = { x: p.x - 3, y: p.y, z: p.z };
    Object.assign(this, { platform: p, mesh: scene, time: 0, health: new Health(), effects: new Effects(), bystander: true }, this.home);
    scene.rotation.y = Math.PI;
    scene.traverse(o => { if (o.isMesh && o.material.name === 'Shirt') { o.material = o.material.clone(); o.material.color.set('#3fa7f5'); } });
    scene.position.copy(at(this));
    group.add(scene);
    this.bar = new HealthBar(scene);
    this.mixer = new THREE.AnimationMixer(scene);
    this.clips = Object.fromEntries(['Idle', 'Stumble'].map(n => [n, this.mixer.clipAction(animations.find(c => c.name === n))]));
    this.clips.Idle.play();
  }

  /** Can it be aimed at and hit right now? */
  get open() { return !this.gone && !this.effects.immune; }
  get gone() { return this.health.gone; }

  hit(knockback, damage, stun, immune = IMMUNE.hit) {
    if (!this.effects.takeHit()) return;
    this.effects.immune = immune;
    this.health.hurt(damage);
    if (this.health.gone) knockback = { x: knockback.x, y: Math.max(8, knockback.y), z: knockback.z }; // off they go
    if (knockback.x || knockback.y || knockback.z) this.tumble(knockback);
  }

  tumble(v) {
    this.v = { ...v };
    if (!this.time) { this.clips.Idle.stop(); this.clips.Stumble.reset().play(); }
    this.time = 3;
  }

  pull(v) { this.tumble(v); this.pulled = true; }

  /** Stands where it's put for a while, then goes home. */
  place({ x, y, z }) { Object.assign(this, { x, y, z, v: null, time: 3 }); }

  draw(dt, near) {
    if (this.mesh.visible = near) this.mixer.update(dt);
    this.bar.show(this.health.current);
  }

  dispose() { this.mixer.stopAllAction(); this.bar.dispose(); }

  tick() {
    this.health.tick(TICK);
    if (!this.time) return;
    this.time = Math.max(0, this.time - TICK);
    if (!this.time) {
      if (this.gone || this.y < this.platform.y - 10) this.health.reset();
      Object.assign(this, this.home);
      this.clips.Stumble.stop();
      this.clips.Idle.play();
    } else if (this.v) {
      const { v, platform: p } = this, over = Math.abs(this.x - p.x) < p.w / 2 && Math.abs(this.z - p.z) < p.l / 2, was = this.y;
      for (const axis of ['x', 'y', 'z']) this[axis] += v[axis] * TICK;
      if (!this.pulled) v.y -= GRAVITY * TICK;
      if (over && was >= p.y && this.y <= p.y) { this.y = p.y; v.y = 0; v.x *= 0.88; v.z *= 0.88; }
      this.pulled = false;
    }
    this.mesh.position.copy(at(this));
  }
}
