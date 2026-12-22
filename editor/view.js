// Draws maps with three.js. Game space has +x on the runner's right, as in Unity; three.js is mirrored,
// so every x is flipped on the way in and out (see at() and fromThree()).
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { HAZARD } from './rules.js';

export { THREE };
export const at = (p, up = 0) => new THREE.Vector3(-p.x, p.y + up, p.z);
export const fromThree = v => ({ x: -v.x, y: v.y, z: v.z });

const COLORS = { grass: '#7ccb4b', grassDark: '#5dae3c', dirt: '#b9794a', dirtDark: '#96603b', stone: '#e8c48a', stoneDark: '#c79a5e',
  blue: '#3fa7f5', metal: '#c9d2dc', metalDark: '#6e7b8b', yellow: '#ffc93c', ice: '#a8e8ff' };
const materials = {};
const paint = name => materials[name] ||= new THREE.MeshStandardMaterial({ color: COLORS[name], roughness: 0.75 });

// ---------- Models ----------

const NAMES = ['hammer', 'hammer_frame', 'fan_body', 'fan_blades', 'item_box', 'checkpoint_flag', 'tree_round', 'tree_pine', 'rocks',
  'cloud', 'start_arch', 'finish_arch', 'runner'];
const models = {};

export async function loadModels(progress) {
  const loader = new GLTFLoader();
  let done = 0;
  await Promise.all(NAMES.map(async name => {
    const gltf = await loader.loadAsync(`models/${name}.glb`);
    gltf.scene.traverse(o => { if (o.isMesh) o.castShadow = o.receiveShadow = true; });
    models[name] = gltf;
    progress(++done / NAMES.length);
  }));
}
export const model = name => models[name].scene.clone();
export const runnerModel = () => models.runner; // skinned, so it is used once and never cloned

// ---------- Platforms ----------

function random(seed) {
  return () => { seed = (seed * 16807 + 11) % 2147483647; return seed / 2147483647; };
}

const cache = new Map();

/** Builds a platform with its origin at the centre of the walkable top. */
function platformParts(kind, w, l) {
  const key = `${kind} ${w} ${l}`;
  if (cache.has(key)) return cache.get(key);
  const rnd = random(w * 100 + l), byColor = {};
  const add = (color, geo, x, y, z) => { geo.translate(x, y, z); (byColor[color] ||= []).push(geo.index ? geo.toNonIndexed() : geo); };
  const box = (sx, sy, sz, r, taper = 1) => {
    const g = new RoundedBoxGeometry(sx, sy, sz, 3, Math.min(r, sx / 2.1, sy / 2.1, sz / 2.1)), p = g.attributes.position;
    if (taper !== 1) for (let i = 0; i < p.count; i++) {
      const k = 1 + (taper - 1) * (0.5 - p.getY(i) / sy);
      p.setX(i, p.getX(i) * k);
      p.setZ(i, p.getZ(i) * k);
    }
    return g;
  };
  const ball = (rx, ry, rz) => new THREE.SphereGeometry(1, 12, 8).scale(rx, ry, rz);
  if (kind === 'grass') {
    add('grass', box(w, 0.32, l, 0.13), 0, -0.16, 0);
    add('dirt', box(w - 0.3, 0.95, l - 0.3, 0.14, 0.86), 0, -0.7, 0);
    add('dirtDark', box(w * 0.72, 0.5, l * 0.78, 0.14, 0.72), 0, -1.25, 0);
    for (const [span, edge, side] of [[w, l / 2, false], [l, w / 2, true]]) for (const s of [1, -1]) {
      const count = Math.max(2, Math.round(span / 0.55));
      for (let i = 0; i < count; i++) {
        const t = (i + 0.5) / count * (span - 0.3) - (span - 0.3) / 2, r = span / count * 0.54, drop = 0.18 + rnd() * 0.09, e = s * (edge - 0.1);
        side ? add('grass', ball(0.085, drop, r), e, -drop - 0.02, t) : add('grass', ball(r, drop, 0.085), t, -drop - 0.02, e);
      }
    }
    for (let i = 0; i < Math.round(w * l / 5); i++) {
      const r = 0.16 + rnd() * 0.18;
      add('grassDark', ball(r, 0.012, r * 0.8), (rnd() - 0.5) * (w - 1), -0.002, (rnd() - 0.5) * (l - 1));
    }
  } else if (kind === 'crumbling') {
    const cuts = [-l / 2];
    while (cuts[cuts.length - 1] < l / 2 - 1.2) cuts.push(cuts[cuts.length - 1] + 0.75 + rnd() * 0.4);
    cuts.push(l / 2);
    for (let i = 0; i + 1 < cuts.length; i++) {
      const split = (rnd() - 0.5) * 0.5 * w;
      for (const [a, b] of [[-w / 2, split], [split, w / 2]]) {
        const deep = 0.38 + rnd() * 0.24;
        add(rnd() < 0.3 ? 'stoneDark' : 'stone', box(b - a - 0.06, deep, cuts[i + 1] - cuts[i] - 0.06, 0.07, 0.9), (a + b) / 2, -deep / 2, (cuts[i] + cuts[i + 1]) / 2);
      }
    }
    add('dirtDark', box(w - 0.3, 0.3, l - 0.3, 0.05, 0.8), 0, -0.3, 0);
  } else {
    add('blue', box(w, 0.28, l, 0.09), 0, -0.14, 0);
    add('metal', box(w - 0.5, 0.1, l - 0.5, 0.03), 0, -0.045, 0);
    add('metalDark', box(w - 0.7, 0.3, l - 0.7, 0.1, 0.85), 0, -0.38, 0);
    const arrow = new THREE.Shape([[0, 0.34], [0.42, 0], [0, -0.34], [0, -0.14], [-0.34, -0.14], [-0.34, 0.14], [0, 0.14]].map(p => new THREE.Vector2(...p)));
    for (const s of [1, -1]) {
      const g = new THREE.ExtrudeGeometry(arrow, { depth: 0.02, bevelEnabled: false }).rotateX(-Math.PI / 2);
      if (s < 0) g.rotateY(Math.PI);
      add('yellow', g, s * w * 0.22, 0.005, 0);
      add('ice', new THREE.CylinderGeometry(0.28, 0.18, 0.2, 18), s * w * 0.28, -0.6, 0);
    }
  }
  const parts = Object.entries(byColor).map(([color, list]) => {
    for (const g of list) for (const name of Object.keys(g.attributes)) if (name !== 'position' && name !== 'normal') g.deleteAttribute(name);
    return [color, mergeGeometries(list)];
  });
  cache.set(key, parts);
  return parts;
}

/** A platform with its hazard and pick-up. userData holds the moving parts. */
export function platform(p) {
  const group = new THREE.Group();
  const look = p.kind === 'crumbling' || p.kind === 'sliding' ? p.kind : 'grass';
  for (const [color, geo] of platformParts(look, p.w, p.l)) {
    const mesh = new THREE.Mesh(geo, paint(color));
    mesh.castShadow = mesh.receiveShadow = true;
    group.add(mesh);
  }
  const put = (name, x, y, z, turn = 0) => {
    const m = model(name);
    m.position.set(x, y, z);
    m.rotation.y = turn;
    group.add(m);
    return m;
  };
  if (p.kind === 'hammer') {
    put('hammer_frame', 0, 0, 0);
    group.userData.hammer = put('hammer', 0, HAZARD.hammerPivot, 0);
  }
  if (p.kind === 'fan') {
    const x = p.w / 2 + 0.7; // three.js +x is the runner's left, so it blows to the right
    put('fan_body', x, -0.2, 0, -Math.PI / 2);
    group.userData.blades = put('fan_blades', x, 1.05, 0, -Math.PI / 2);
  }
  if (p.item) group.userData.item = put('item_box', 0, 0.35, 0);
  group.position.copy(at(p));
  return group;
}

export function decor(d) {
  const m = model(d.model);
  m.position.copy(at(d));
  m.rotation.y = -d.turn * Math.PI / 180;
  m.scale.setScalar(d.scale);
  return m;
}

export function animateHazard(group, swing, dt) {
  const { hammer, blades, item } = group.userData;
  if (hammer) hammer.rotation.z = -swing;
  if (blades) blades.rotateZ(dt * 14);
  if (item) item.rotation.y += dt * 1.5;
}

// ---------- Scene ----------

export function createStage(canvas) {
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true });
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  const scene = new THREE.Scene();
  scene.background = new THREE.Color('#9fd8ff');
  scene.fog = new THREE.Fog('#9fd8ff', 70, 190);
  scene.add(new THREE.HemisphereLight('#e4f5ff', '#8fae7a', 2.1));
  const sun = new THREE.DirectionalLight('#fff2dc', 2.6);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  Object.assign(sun.shadow.camera, { left: -32, right: 32, top: 32, bottom: -32, near: 1, far: 120 });
  sun.shadow.bias = -0.0004;
  sun.shadow.normalBias = 0.04;
  scene.add(sun, sun.target);
  const camera = new THREE.PerspectiveCamera(50, 1, 0.1, 400);
  const stage = {
    renderer, scene, camera,
    light(p) { sun.target.position.copy(p); sun.position.copy(p).add(new THREE.Vector3(14, 34, -16)); },
    resize() {
      const { clientWidth: w, clientHeight: h } = canvas.parentElement;
      if (!w || !h) return;
      renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
      renderer.setSize(w, h, false);
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
    },
    clouds() {
      const rnd = random(77);
      for (let i = 0; i < 16; i++) {
        const c = model('cloud');
        c.traverse(o => { o.castShadow = o.receiveShadow = false; });
        c.position.set((i % 2 ? 1 : -1) * (24 + rnd() * 45), -14 + rnd() * 26, -20 + i * 13);
        c.scale.setScalar(1.6 + rnd() * 2.4);
        scene.add(c);
      }
    },
  };
  stage.light(new THREE.Vector3());
  return stage;
}
