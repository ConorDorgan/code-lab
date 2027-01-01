// Draws maps with three.js. Game space has +x on the runner's right, as in Unity; three.js is mirrored,
// so every x is flipped on the way in and out (see at() and fromThree()).
import { TOUCH } from './touch.js';
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { clone as cloneSkinned } from 'three/addons/utils/SkeletonUtils.js';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { join, lighten, tint } from './lighten.js';
import { CHECKPOINT, fanScale, HAZARD, hammerScale, isIsland } from './rules.js';

export { THREE };
export const ARCH_SCALE = CHECKPOINT.w / 10; // the arch model is made for a 10 m platform
export const at = (p, up = 0) => new THREE.Vector3(-p.x, p.y + up, p.z);
export const fromThree = v => ({ x: -v.x, y: v.y, z: v.z });

const COLORS = { grass: '#7ccb4b', grassDark: '#5dae3c', dirt: '#b9794a', dirtDark: '#96603b', stone: '#e8c48a', stoneDark: '#c79a5e',
  blue: '#3fa7f5', metal: '#c9d2dc', metalDark: '#6e7b8b', yellow: '#ffc93c', ice: '#a8e8ff', track: '#ff8a3d', trim: '#fff4e0', kennel: '#e2574c', wood: '#d9a066', dark: '#4a3527' };
const materials = {};
// Phones get the cheaper kind of lighting, which looks much the same on these matt colours.
const matt = props => TOUCH ? new THREE.MeshLambertMaterial(props) : new THREE.MeshStandardMaterial({ roughness: 0.75, ...props });
const paint = name => materials[name] ||= matt({ color: COLORS[name] });
/** For anything with its colours in its vertices. */
export const coloured = matt({ vertexColors: true });

// ---------- Models ----------

const NAMES = ['hammer', 'hammer_frame', 'fan_body', 'fan_blades', 'item_box', 'bow', 'arrow', 'checkpoint_flag', 'tree_round', 'tree_pine', 'rocks',
  'cloud', 'start_arch', 'finish_arch', 'runner'];
// The game still works without these.
const OPTIONAL = ['dog', 'kennel', 'banana', 'freeze_ray', 'swapper', 'energy_drink', 'giant_fist', 'first_aid_kit', 'shield_bubble', 'smoke_bomb', 'balloons',
  'air_horn', 'pistol', 'sniper', 'rope_spear', 'storm_cloud', 'lightning_bolt', 'meteor', 'goblin',
  'crystals', 'crystal_pink', 'mushroom', 'mushrooms', 'stalagmite', 'lantern', 'mine_cart', 'bones'];
// Drawn as one mesh each on phones, because nothing changes the colour of their parts or hides one.
const JOINED = ['hammer', 'hammer_frame', 'fan_body', 'fan_blades', 'item_box', 'checkpoint_flag', 'tree_round', 'tree_pine', 'rocks', 'cloud', 'start_arch', 'finish_arch', 'dog', 'goblin', 'storm_cloud', 'crystals', 'crystal_pink', 'mushroom', 'mushrooms', 'stalagmite', 'lantern', 'mine_cart', 'bones'];
const CELLS = { cloud: 20, storm_cloud: 40 }; // how much detail phones keep, where it isn't the usual
const models = {};

export async function loadModels(progress) {
  const loader = new GLTFLoader();
  let done = 0;
  const all = [...NAMES, ...OPTIONAL];
  await Promise.all(all.map(async name => {
    const gltf = await loader.loadAsync(`models/${name}.glb`).catch(e => { if (NAMES.includes(name)) throw e; });
    if (!gltf) return progress(++done / all.length);
    gltf.scene.traverse(o => { if (o.isMesh) o.castShadow = o.receiveShadow = true; });
    if (TOUCH) lighten(gltf.scene, JOINED.includes(name), matt, CELLS[name]);
    models[name] = gltf;
    progress(++done / all.length);
  }));
}
export const hasModel = name => !!models[name];
export const model = name => models[name].scene.clone();
/** Null if there's no model yet. */
const animated = name => models[name] ? { scene: cloneSkinned(models[name].scene), animations: models[name].animations } : null;
export const dogModel = () => animated('dog');
export const goblinModel = () => animated('goblin');
export const runnerModel = () => animated('runner');
let joined;
/** The player's own runner. */
export function playerModel() {
  if (!TOUCH) return runnerModel();
  if (!joined) join((joined = runnerModel()).scene, coloured);
  return { scene: cloneSkinned(joined.scene), animations: joined.animations };
}

/** Gives back the graphics memory of something that's no longer shown. Anything still in use elsewhere is simply sent again. */
export function free(object) {
  object.traverse(o => { o.geometry?.dispose(); o.skeleton?.dispose(); if (o.isInstancedMesh) o.dispose(); });
}

// ---------- Platforms ----------

function random(seed) {
  return () => { seed = (seed * 16807 + 11) % 2147483647; return seed / 2147483647; };
}

const cache = new Map();

/** Builds a platform with its origin at the centre of the walkable top. */
function platformParts(kind, w, l, h) {
  const key = `${kind} ${w} ${l} ${h}`;
  if (cache.has(key)) return cache.get(key);
  const rnd = random(w * 100 + l), byColor = {};
  const add = (color, geo, x, y, z) => { geo.translate(x, y, z); (byColor[color] ||= []).push(geo.index ? geo.toNonIndexed() : geo); };
  const box = (sx, sy, sz, r, taper = 1) => {
    const g = new RoundedBoxGeometry(sx, sy, sz, TOUCH ? 1 : 3, Math.min(r, sx / 2.1, sy / 2.1, sz / 2.1)), p = g.attributes.position;
    if (taper !== 1) for (let i = 0; i < p.count; i++) {
      const k = 1 + (taper - 1) * (0.5 - p.getY(i) / sy);
      p.setX(i, p.getX(i) * k);
      p.setZ(i, p.getZ(i) * k);
    }
    return g;
  };
  const ball = (rx, ry, rz) => new THREE.SphereGeometry(1, TOUCH ? 7 : 12, TOUCH ? 4 : 8).scale(rx, ry, rz);
  if (kind === 'grass' || kind === 'dogs') {
    add('grass', box(w, 0.32, l, 0.13), 0, -0.16, 0);
    add('dirt', box(w - 0.3, 0.95, l - 0.3, 0.14, 0.86), 0, -0.7, 0);
    add('dirtDark', box(w * 0.72, 0.5, l * 0.78, 0.14, 0.72), 0, -1.25, 0);
    if (w * l >= 140) {
      const deep = Math.min(w, l) * 0.22;
      add('dirtDark', box(w * 0.58, deep, l * 0.62, 0.4, 0.55), 0, -1.4 - deep / 2, 0);
    }
    for (const [span, edge, side] of [[w, l / 2, false], [l, w / 2, true]]) for (const s of [1, -1]) {
      const count = Math.max(2, Math.round(span / (span <= 10 ? 0.55 : span <= 30 ? 0.9 : 1.4)));
      for (let i = 0; i < count; i++) {
        const t = (i + 0.5) / count * (span - 0.3) - (span - 0.3) / 2, r = span / count * 0.54, drop = 0.18 + rnd() * 0.09, e = s * (edge - 0.1);
        side ? add('grass', ball(0.085, drop, r), e, -drop - 0.02, t) : add('grass', ball(r, drop, 0.085), t, -drop - 0.02, e);
      }
    }
    const grow = Math.max(1, Math.sqrt(w * l / 60));
    if (kind === 'dogs') dogYard(add, box, ball, rnd, w, l);
    else for (let i = 0; i < Math.min(24, Math.round(w * l / 5)); i++) {
      const r = (0.16 + rnd() * 0.18) * grow;
      add('grassDark', ball(r, 0.012, r * 0.8), (rnd() - 0.5) * (w - 2 * r - 0.4), -0.002, (rnd() - 0.5) * (l - 2 * r - 0.4));
    }
  } else if (kind === 'wall') {
    const deep = l >= w, thick = deep ? w : l, long = deep ? l : w;
    const slab = (color, a, y, sizeA, sizeY, extra, r) => add(color, deep ? box(thick + extra, sizeY, sizeA, r) : box(sizeA, sizeY, thick + extra, r), deep ? 0 : a, y, deep ? a : 0);
    slab('track', 0, -h / 2, long - 0.1, h - 0.1, -0.1, 0.06);
    slab('trim', 0, -0.17, long, 0.34, 0, 0.1);
    slab('trim', 0, 0.17 - h, long, 0.34, 0, 0.1);
    for (const s of [1, -1]) slab('trim', s * (long / 2 - 0.17), -h / 2, 0.34, h, 0, 0.1);
    const lanes = Math.max(2, Math.round(h / 1.6));
    for (let i = 1; i < lanes; i++) slab('trim', 0, -h * i / lanes, long - 0.5, 0.1, -0.06, 0.02);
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
  let parts = Object.entries(byColor).map(([color, list]) => {
    for (const g of list) for (const name of Object.keys(g.attributes)) if (name !== 'position' && name !== 'normal') g.deleteAttribute(name);
    return [paint(color), mergeGeometries(list)];
  });
  if (TOUCH) parts = [[coloured, mergeGeometries(parts.map(([{ color }, g]) => tint(g, color)))]]; // one thing to draw rather than five
  cache.set(key, parts);
  return parts;
}

/** Trampled dirt, bones, kennels and a low fence down the long sides. None of it blocks runners. */
function dogYard(add, box, ball, rnd, w, l) {
  for (let i = 0; i < Math.min(60, Math.round(w * l / 14)); i++) {
    const r = Math.min(w / 5, 0.8 + rnd() * 1.8), x = (rnd() + rnd() - 1) * (w / 2 - r - 0.3), z = (rnd() - 0.5) * (l - 2 * r - 0.6);
    add(i % 4 ? 'dirt' : 'dirtDark', ball(r, 0.012 + i * 0.0004, r * 0.75), x, -0.002, z);
  }
  for (let i = 0; i < Math.min(8, w * l / 120); i++) {
    const x = (rnd() - 0.5) * (w - 3), z = (rnd() - 0.5) * (l - 3);
    add('trim', box(0.09, 0.07, 0.4, 0.03), x, 0.05, z);
    for (const a of [-1, 1]) for (const b of [-1, 1]) add('trim', ball(0.065, 0.05, 0.065), x + a * 0.05, 0.05, z + b * 0.2);
  }
  // The fence stops short of both ends, so it never looks like it's in the way there.
  const long = l - 6, posts = Math.round(long / 2.5);
  for (const s of [1, -1]) {
    if (long < 4) break;
    const x = s * (w / 2 - 0.2);
    for (const y of [0.3, 0.55]) add('wood', box(0.07, 0.12, long, 0.03), x, y, 0);
    for (let i = 0; i <= posts; i++) add('wood', box(0.16, 0.75, 0.16, 0.04), x, 0.37, (i / posts - 0.5) * long);
    if (w < 12) continue;
    const kennels = Math.max(1, Math.floor(l / 12));
    for (let i = 0; i < kennels; i++) {
      const z = ((i + 0.5) / kennels - 0.5) * (l - 6) + s, kx = x - s * 1.3;
      add('wood', box(1.5, 0.95, 1.4, 0.05), kx, 0.47, z);
      add('dark', box(0.1, 0.65, 0.6, 0.04), kx - s * 0.73, 0.36, z);
      for (const side of [1, -1]) add('kennel', box(1.8, 0.12, 1.05, 0.04).rotateX(side * 0.62), kx, 1.2, z + side * 0.4);
      for (const end of [1, -1]) add('wood', new THREE.CylinderGeometry(0.66, 0.66, 0.12, 3).rotateX(-Math.PI / 2).rotateY(Math.PI / 2).scale(1, 0.62, 1), kx + end * 0.66, 1.08, z);
    }
  }
}

/** A platform with its hazard and pick-up. userData holds the moving parts. */
export function platform(p) {
  const group = new THREE.Group();
  const look = ['crumbling', 'sliding', 'wall', 'dogs'].includes(p.kind) ? p.kind : 'grass';
  for (const [material, geo] of platformParts(look, p.w, p.l, p.h)) {
    const mesh = new THREE.Mesh(geo, material);
    mesh.castShadow = mesh.receiveShadow = true;
    group.add(mesh);
  }
  const put = (name, x, y, z, turn = 0, size = 1) => {
    const m = model(name);
    m.position.set(x, y, z);
    m.rotation.y = turn;
    m.scale.setScalar(size);
    group.add(m);
    return m;
  };
  if (p.kind === 'hammer') {
    const size = hammerScale(p.w);
    put('hammer_frame', 0, 0, 0, 0, size);
    group.userData.hammer = put('hammer', 0, HAZARD.hammerPivot * size, 0, 0, size);
  }
  if (isIsland(p)) put('checkpoint_flag', p.w / 2 - 1, 0, 0, 0, 2);
  if (p.kind === 'fan') {
    const size = fanScale(p.l), x = p.w / 2 + 0.7 * size; // three.js +x is the runner's left, so it blows to the right
    put('fan_body', x, -0.2, 0, -Math.PI / 2, size);
    group.userData.blades = put('fan_blades', x, 1.25 * size - 0.2, 0, -Math.PI / 2, size);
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

const SHARPNESS = [1.5, 1.25, 1]; // pixels across for each one the page counts, on phones

export function createStage(canvas) {
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = TOUCH ? THREE.PCFShadowMap : THREE.PCFSoftShadowMap;
  const scene = new THREE.Scene();
  scene.background = new THREE.Color('#9fd8ff');
  scene.fog = new THREE.Fog('#9fd8ff', 90, 280);
  scene.add(new THREE.HemisphereLight('#e4f5ff', '#8fae7a', 2.1));
  const sun = new THREE.DirectionalLight('#fff2dc', 2.6);
  sun.castShadow = true;
  sun.shadow.mapSize.setScalar(TOUCH ? 1024 : 2048);
  Object.assign(sun.shadow.camera, { left: -32, right: 32, top: 32, bottom: -32, near: 1, far: 120 });
  sun.shadow.bias = -0.0004;
  sun.shadow.normalBias = TOUCH ? 0.16 : 0.04; // coarser shadows need more, or they stripe the grass
  scene.add(sun, sun.target);
  const camera = new THREE.PerspectiveCamera(50, 1, 0.1, 1600);
  const pace = { level: 0, from: 0, frames: 0, last: 0 };
  let odd = false;
  const stage = {
    renderer, scene, camera,
    /** Phones only, every frame of a race: draws shadows every other frame, and gives up some sharpness if the phone can't keep up. */
    adapt(now) {
      if (!TOUCH) return;
      renderer.shadowMap.autoUpdate = false;
      renderer.shadowMap.needsUpdate = odd = !odd;
      if (now - pace.last > 250) Object.assign(pace, { from: now, frames: 0 }); // loading, or away from the page
      pace.last = now;
      pace.frames++;
      if (now - pace.from < 2000) return;
      const slow = (now - pace.from) / pace.frames > 21; // milliseconds
      Object.assign(pace, { from: now, frames: 0 });
      if (!slow || pace.level === SHARPNESS.length - 1) return;
      pace.level++;
      stage.resize();
    },
    light(p) { sun.target.position.copy(p); sun.position.copy(p).add(new THREE.Vector3(56, 136, -64)); },
    /** Playing keeps shadows sharp near the runner. Editing shows the whole section. */
    wide(on) {
      const size = on ? 180 : 40;
      Object.assign(sun.shadow.camera, { left: -size, right: size, top: size, bottom: -size, far: 420 });
      sun.shadow.camera.updateProjectionMatrix();
      Object.assign(scene.fog, on ? { near: 500, far: 1300 } : { near: 130, far: 380 });
      camera.fov = on ? 50 : 60;
      camera.updateProjectionMatrix();
    },
    resize() {
      const { clientWidth: w, clientHeight: h } = canvas.parentElement;
      if (!w || !h) return;
      renderer.setPixelRatio(Math.min(devicePixelRatio, TOUCH ? SHARPNESS[pace.level] : 2));
      renderer.setSize(w, h, false);
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
    },
    clouds() {
      const rnd = random(77);
      for (let i = 0; i < 56; i++) {
        const c = model('cloud');
        c.traverse(o => { o.castShadow = o.receiveShadow = false; });
        c.position.set((i % 2 ? 1 : -1) * (60 + rnd() * 110), -30 + rnd() * 48, -30 + i * 26);
        c.scale.setScalar(5 + rnd() * 8);
        scene.add(c);
      }
    },
  };
  stage.light(new THREE.Vector3());
  return stage;
}
