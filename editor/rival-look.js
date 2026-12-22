// Draws a computer rival: the runner model in their colours, their name, and a plain figure when they're far away.
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { at, runnerModel, THREE } from './view.js';

const NEAR = 45, FAR = 300, NAMED = 45, SHADOWS = 35; // metres from the camera
const LOOPS = ['WallRunLeft', 'WallRunRight', 'Idle', 'Run', 'Fall', 'Victory', 'BellySlide', 'LedgeHang'];
const material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.75 });

/** Lists of colours for the vertices of something made of several parts: [[name, count, usual colour]]. */
function colours(parts, own) {
  const list = new Float32Array(parts.reduce((n, [, count]) => n + count * 3, 0)), c = new THREE.Color();
  let i = 0;
  for (const [name, count, usual] of parts) {
    c.set(own[name] || usual);
    for (let k = 0; k < count; k++) { list[i++] = c.r; list[i++] = c.g; list[i++] = c.b; }
  }
  return new THREE.BufferAttribute(list, 3);
}
const painted = ({ geometry, parts }, own) => { const g = geometry.clone(); for (const k in geometry.attributes) g.attributes[k] = geometry.attributes[k]; return g.setAttribute('color', colours(parts, own)); };

let whole, plain;
/** All of the runner's parts as one mesh, so each rival is one thing to draw instead of eleven. */
function wholeRunner() {
  if (whole) return whole;
  const list = [], parts = [];
  runnerModel().scene.traverse(o => {
    if (!o.isSkinnedMesh) return;
    const g = new THREE.BufferGeometry(), a = o.geometry.attributes;
    for (const k of ['position', 'normal', 'skinIndex', 'skinWeight']) g.setAttribute(k, a[k]);
    g.setIndex(o.geometry.index);
    list.push(g);
    parts.push([o.material.name, a.position.count, o.material.color.clone()]);
  });
  return whole = { geometry: mergeGeometries(list), parts };
}
function plainRunner() {
  if (plain) return plain;
  const ball = (name, colour, rx, ry, rz, y) => [name, colour, new THREE.SphereGeometry(1, 8, 6).scale(rx, ry, rz).translate(0, y, 0)];
  const list = [ball('Shorts', '#35506b', 0.24, 0.35, 0.2, 0.35), ball('Shirt', '#ffffff', 0.3, 0.35, 0.24, 0.75), ball('Skin', '#ffc79a', 0.3, 0.3, 0.3, 1.2), ball('Hair', '#5b3820', 0.32, 0.2, 0.32, 1.42)];
  return plain = { geometry: mergeGeometries(list.map(l => l[2])), parts: list.map(([name, colour, g]) => [name, g.attributes.position.count, colour]) };
}

function nameTag(name, colour) {
  const canvas = Object.assign(document.createElement('canvas'), { width: 320, height: 80 }), c = canvas.getContext('2d');
  Object.assign(c, { font: '600 46px Fredoka, sans-serif', textAlign: 'center', textBaseline: 'middle', lineJoin: 'round', lineWidth: 12, strokeStyle: '#14304a', fillStyle: colour });
  c.strokeText(name, 160, 42, 300);
  c.fillText(name, 160, 42, 300);
  const map = new THREE.CanvasTexture(canvas);
  map.colorSpace = THREE.SRGBColorSpace;
  return new THREE.Sprite(new THREE.SpriteMaterial({ map, transparent: true, depthWrite: false, fog: false }));
}

export class RivalLook {
  constructor(group, { name, shirt, hair }) {
    const { scene, animations } = runnerModel(), own = { Shirt: shirt, Hair: hair }, meshes = [];
    scene.traverse(o => { if (o.isSkinnedMesh) meshes.push(o); });
    const [first] = meshes;
    this.body = new THREE.SkinnedMesh(painted(wholeRunner(), own), material);
    this.body.castShadow = this.body.receiveShadow = true;
    first.parent.add(this.body);
    this.body.bind(first.skeleton, first.bindMatrix);
    meshes.forEach(m => m.removeFromParent());
    this.scene = scene;
    this.animations = animations;
    this.plain = new THREE.Mesh(painted(plainRunner(), own), material);
    this.tag = nameTag(name, '#ffffff');
    group.add(scene, this.plain, this.tag);
    this.mixer = new THREE.AnimationMixer(scene);
    this.clips = Object.fromEntries(animations.map(c => {
      const a = this.mixer.clipAction(c);
      if (!LOOPS.includes(c.name)) { a.setLoop(THREE.LoopOnce); a.clampWhenFinished = true; }
      return [c.name, a];
    }));
    this.late = 0;
  }

  animate(name) {
    if (this.playing === name || !this.clips[name]) return;
    this.clips[name].reset().play();
    if (this.playing) this.clips[name].crossFadeFrom(this.clips[this.playing], 0.1, false);
    this.playing = name;
  }

  draw(dt, r, camera) {
    const here = at(r), away = here.distanceTo(camera.position), near = away < NEAR, { motor } = r;
    this.near = near && !r.falling;
    this.scene.visible = near;
    this.plain.visible = !near && away < FAR;
    this.tag.visible = away < NAMED && !r.falling;
    const want = Math.atan2(-motor.facing.x, motor.facing.z), turn = want - this.scene.rotation.y;
    this.scene.rotation.y += Math.atan2(Math.sin(turn), Math.cos(turn)) * Math.min(1, dt * 16);
    if (this.tag.visible) {
      const size = 0.5 * Math.sqrt(Math.max(0.3, away / 12)); // stays readable further off
      this.tag.scale.set(size * 4, size, 1);
      this.tag.position.copy(here).y += 1.75 + size / 2;
    }
    if (!near) {
      const speed = Math.hypot(motor.v.x, motor.v.z);
      this.plain.position.copy(here).y += r.standing && speed > 1 ? Math.abs(Math.sin(r.world.time * 9)) * 0.12 : 0;
      this.plain.rotation.set(speed > 1 ? 0.2 : 0, this.scene.rotation.y, 0, 'YXZ');
      return;
    }
    this.scene.position.copy(here);
    this.body.castShadow = away < SHADOWS;
    this.animate(r.pickAnimation());
    this.clips.Run.timeScale = Math.max(0.5, Math.hypot(motor.v.x, motor.v.z) / 8);
    // Further away, move the arms and legs less often.
    this.late += r.effects.frozen ? 0 : dt;
    if (this.late < (away < 20 ? 0 : 1 / 25)) return;
    this.mixer.update(this.late);
    this.late = 0;
  }

  dispose() {
    this.mixer.stopAllAction();
    this.body.geometry.dispose();
    this.plain.geometry.dispose();
    this.tag.material.map.dispose();
    this.tag.material.dispose();
  }
}
