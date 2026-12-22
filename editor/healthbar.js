// A small bar over someone's head, shown while they're hurt.
import { THREE } from './view.js';

const WIDE = 0.9, TALL = 0.13;

export class HealthBar {
  /** `up` is how far above the mesh's origin it floats. */
  constructor(mesh, up = 1.75) {
    const strip = (color, order) => {
      const s = new THREE.Sprite(new THREE.SpriteMaterial({ color, fog: false }));
      s.position.y = up;
      s.renderOrder = order;
      s.visible = false;
      mesh.add(s);
      return s;
    };
    this.back = strip('#14304a', 1);
    this.back.scale.set(WIDE + 0.07, TALL + 0.07, 1);
    this.front = strip('#5fd04a', 2);
    this.front.material.depthTest = false;
  }

  show(health, max = 100) {
    const k = Math.max(0.001, health / max);
    this.back.visible = this.front.visible = health < max;
    this.front.scale.set(WIDE * k, TALL, 1);
    this.front.center.set(0.5 / k, 0.5); // shrinks towards its left end
    this.front.material.color.set(k > 0.5 ? '#5fd04a' : k > 0.25 ? '#ffc93c' : '#e23b32');
  }

  dispose() { this.back.material.dispose(); this.front.material.dispose(); }
}
