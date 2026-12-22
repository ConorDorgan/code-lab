// The end of a match: the best three on a podium, with confetti.
import { free, runnerModel, platform, THREE } from './view.js';

const SPOTS = [{ x: 0, h: 2.1, color: '#ffc93c' }, { x: 2.5, h: 1.4, color: '#c9d2dc' }, { x: -2.5, h: 0.9, color: '#ff8a3d' }];
const CONFETTI = ['#ff5a4f', '#ffc93c', '#3fa7f5', '#7ccb4b', '#9b5de5', '#ff7ac0'];
const PIECES = 220, FALL = 9;

export class Podium {
  /** people: up to three, best first: { name, points, shirt, hair }. */
  constructor(stage, people) {
    Object.assign(this, { stage, group: new THREE.Group(), time: 0, mixers: [], labels: document.createElement('div') });
    this.labels.className = 'names';
    this.group.position.set(0, 0, -300); // away from anything else in the scene
    this.group.add(platform({ kind: 'solid', x: 0, y: 0, z: 0, w: 24, l: 12 }));
    this.people = people.map((p, i) => this.stand(p, SPOTS[i], i));
    this.calm = matchMedia('(prefers-reduced-motion:reduce)').matches;
    if (!this.calm) this.throwConfetti();
    stage.scene.add(this.group);
  }

  stand({ name, points, shirt, hair }, { x, h, color }, i) {
    const block = new THREE.Mesh(new THREE.BoxGeometry(2.3, h, 2.3), new THREE.MeshStandardMaterial({ color, roughness: 0.6 }));
    block.position.set(-x, h / 2, 0);
    block.castShadow = block.receiveShadow = true;
    const { scene, animations } = runnerModel(), paint = { Shirt: shirt, Hair: hair };
    scene.traverse(o => { if (o.isMesh && paint[o.material.name]) { o.material = o.material.clone(); o.material.color.set(paint[o.material.name]); } });
    scene.position.set(-x, h, 0);
    scene.rotation.y = Math.PI;
    scene.scale.setScalar(i ? 1.15 : 1.35);
    this.group.add(block, scene);
    const mixer = new THREE.AnimationMixer(scene), clip = mixer.clipAction(animations.find(c => c.name === 'Victory'));
    clip.play();
    clip.time = i * 0.35; // not all in step
    clip.timeScale = i ? 0.8 : 1.1;
    this.mixers.push(mixer);
    const label = document.createElement('div');
    label.append(Object.assign(document.createElement('b'), { textContent: i + 1 }), Object.assign(document.createElement('span'), { textContent: name }), Object.assign(document.createElement('small'), { textContent: `${points} points` }));
    this.labels.append(label);
    return { label, at: new THREE.Vector3(-x, h * 0.5, -1.2) };
  }

  throwConfetti() {
    const paper = this.paper = new THREE.InstancedMesh(new THREE.PlaneGeometry(0.16, 0.24), new THREE.MeshBasicMaterial({ side: THREE.DoubleSide }), PIECES);
    this.bits = Array.from({ length: PIECES }, (_, i) => {
      paper.setColorAt(i, new THREE.Color(CONFETTI[i % CONFETTI.length]));
      return { x: (Math.random() - 0.5) * 16, z: (Math.random() - 0.6) * 7, from: Math.random() * FALL, speed: 1.3 + Math.random(), spin: Math.random() * 6 };
    });
    paper.frustumCulled = false;
    this.group.add(paper);
  }

  draw(dt) {
    const { stage, group } = this, { camera } = stage, box = this.labels.getBoundingClientRect();
    this.time += dt;
    this.mixers.forEach(m => m.update(this.calm ? 0 : dt));
    // The panel covers the right of the view, so look a little to the right of them.
    const wide = camera.aspect, back = 11.5;
    camera.position.set(-back * wide * 0.2, 3.4, -300 - back);
    camera.lookAt(-back * wide * 0.2, 2, -300);
    camera.updateMatrixWorld();
    stage.light(group.position);
    if (this.paper) {
      const m = new THREE.Object3D();
      this.bits.forEach((b, i) => {
        const y = FALL - (b.from + this.time * b.speed) % FALL;
        m.position.set(b.x + Math.sin(this.time * 1.4 + b.spin) * 0.5, y, b.z);
        m.rotation.set(this.time * 2 + b.spin, this.time * 3 + b.spin, 0);
        m.updateMatrix();
        this.paper.setMatrixAt(i, m.matrix);
      });
      this.paper.instanceMatrix.needsUpdate = true;
    }
    for (const { label, at } of this.people) {
      const p = group.localToWorld(at.clone()).project(camera);
      label.style.translate = `calc(${((p.x + 1) / 2 * box.width).toFixed(1)}px - 50%) calc(${((1 - p.y) / 2 * box.height).toFixed(1)}px - 50%)`;
    }
  }

  dispose() {
    this.mixers.forEach(m => m.stopAllAction());
    this.group.removeFromParent();
    free(this.group);
  }
}
