// Everyone else on the course. Each one has x, y, z (feet), `open`, hit(knockback, damage), tick(), draw(dt, near) and dispose().
import { GRAVITY } from './rules.js';
import { at, runnerModel, THREE } from './view.js';

const TICK = 1 / 60;

/** Someone to shoot at: stands on an island, gets knocked away, then comes back. */
export class Dummy {
  constructor(p, group) {
    const { scene, animations } = runnerModel();
    // In the clear middle of the island (hills are at the sides), facing the runner.
    this.home = { x: p.x - 3, y: p.y, z: p.z };
    Object.assign(this, { platform: p, mesh: scene, time: 0 }, this.home);
    scene.rotation.y = Math.PI;
    scene.traverse(o => { if (o.isMesh && o.material.name === 'Shirt') { o.material = o.material.clone(); o.material.color.set('#3fa7f5'); } });
    scene.position.copy(at(this));
    group.add(scene);
    this.mixer = new THREE.AnimationMixer(scene);
    this.clips = Object.fromEntries(['Idle', 'Stumble'].map(n => [n, this.mixer.clipAction(animations.find(c => c.name === n))]));
    this.clips.Idle.play();
  }

  /** Can it be aimed at and hit right now? */
  get open() { return !this.time; }

  hit(knockback, damage) {
    this.v = { ...knockback };
    this.time = 3;
    this.clips.Idle.stop();
    this.clips.Stumble.reset().play();
  }

  draw(dt, near) { if (this.mesh.visible = near) this.mixer.update(dt); }

  dispose() { this.mixer.stopAllAction(); }

  tick() {
    if (!this.time) return;
    this.time = Math.max(0, this.time - TICK);
    if (!this.time) {
      Object.assign(this, this.home);
      this.clips.Stumble.stop();
      this.clips.Idle.play();
    } else {
      const { v, platform: p } = this, over = Math.abs(this.x - p.x) < p.w / 2 && Math.abs(this.z - p.z) < p.l / 2, was = this.y;
      for (const axis of ['x', 'y', 'z']) this[axis] += v[axis] * TICK;
      v.y -= GRAVITY * TICK;
      if (over && was >= p.y && this.y <= p.y) { this.y = p.y; v.y = 0; v.x *= 0.88; v.z *= 0.88; }
    }
    this.mesh.position.copy(at(this));
  }
}
