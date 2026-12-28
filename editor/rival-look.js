// Draws a computer rival: the runner model in their colours, their name, and a plain figure when they're far away.
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { HealthBar } from './healthbar.js';
import { WEAPONS } from './rules-weapons.js';
import { Weapon } from './weapons.js';
import { TOUCH } from './touch.js';
import { at, coloured, runnerModel, THREE } from './view.js';

const NEAR = TOUCH ? 34 : 45, FAR = 300, NAMED = 45, SHADOWS = TOUCH ? 16 : 35; // metres from the camera
const LOOPS = ['WallRunLeft', 'WallRunRight', 'Idle', 'Run', 'Fall', 'Victory', 'BellySlide', 'LedgeHang'];
const material = coloured;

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
    this.bar = new HealthBar(scene);
    this.arms = {};
    // For Weapon, which puts things in a runner's hand.
    Object.assign(this, { group, runner: scene, aim: { blend: 0 } });
  }

  /** What they're holding, if it's a weapon. */
  hold(dt, r) {
    const id = WEAPONS[r.item?.id] ? r.item.id : null;
    if (id && !this.arms[id]) {
      // Weapons are fitted to someone standing at the start of the world, facing forwards.
      const { scene } = this, { position, rotation } = scene.clone(false);
      Object.assign(this, { me: r, motor: r.motor, shots: r.world.shots });
      scene.position.set(0, 0, 0);
      scene.rotation.set(0, 0, 0);
      this.arms[id] = new Weapon(this, WEAPONS[id]);
      scene.position.copy(position);
      scene.rotation.copy(rotation);
      this.playing = null; // fitting it stops everything
    }
    this.aim.blend += ((r.aiming ? 1 : 0) - this.aim.blend) * Math.min(1, dt * 10);
    for (const [k, w] of Object.entries(this.arms)) w.draw(dt, k === id);
  }

  /** Plays a shot. Returns where to draw the flash, if they're near enough to see. */
  kick(id) {
    const arm = this.near && this.arms[id];
    if (!arm) return undefined;
    arm.kick();
    return () => arm.barrel();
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
      this.tag.position.copy(here).y += (r.health.current < r.health.max ? 1.95 : 1.75) + size / 2;
    }
    if (!near) {
      const speed = Math.hypot(motor.v.x, motor.v.z);
      this.plain.position.copy(here).y += r.standing && speed > 1 ? Math.abs(Math.sin(r.world.time * 9)) * 0.12 : 0;
      this.plain.rotation.set(speed > 1 ? 0.2 : 0, this.scene.rotation.y, 0, 'YXZ');
      return;
    }
    this.scene.position.copy(here);
    this.body.castShadow = away < SHADOWS;
    this.bar.show(r.health.current, r.health.max);
    this.hold(dt, r);
    this.animate(r.pickAnimation());
    this.clips.Run.timeScale = Math.max(0.5, Math.hypot(motor.v.x, motor.v.z) / 8) * (motor.v.x * motor.facing.x + motor.v.z * motor.facing.z < -0.5 ? -1 : 1);
    // Further away, move the arms and legs less often.
    this.late += r.effects.frozen ? 0 : dt;
    if (this.late < (away < 20 ? 0 : 1 / 25)) return;
    this.mixer.update(this.late);
    this.late = 0;
  }

  dispose() {
    this.mixer.stopAllAction();
    this.bar.dispose();
    this.body.geometry.dispose();
    this.plain.geometry.dispose();
    this.tag.material.map.dispose();
    this.tag.material.dispose();
  }
}
