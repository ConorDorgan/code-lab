// Makes models cheaper to draw, for phones: fewer triangles, simpler lighting and fewer separate parts.
import * as THREE from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';

const DETAIL = 48, PART = 9; // cells across the whole model, and at least this many across each part of it

/** Joins vertices that are close together, and drops the triangles that leaves with no area. Keeps every attribute, bones included. */
export function thin(geometry, cell) {
  const { position, normal } = geometry.attributes, { index } = geometry, count = position.count;
  const cells = new Map(), corners = new Map(), corner = new Int32Array(count), place = new Int32Array(count), kept = [], sums = [], normals = [];
  const n = new THREE.Vector3();
  for (let i = 0; i < count; i++) {
    const at = [position.getX(i), position.getY(i), position.getZ(i)], key = at.map(v => Math.round(v / cell)).join();
    let c = cells.get(key);
    if (c === undefined) { cells.set(key, c = sums.length); sums.push([0, 0, 0, 0]); }
    at.forEach((v, a) => { sums[c][a] += v; });
    sums[c][3]++;
    // Edges stay sharp: a cell has a vertex for each way its faces point.
    n.fromBufferAttribute(normal, i);
    const way = Math.abs(n.x) > Math.abs(n.y) && Math.abs(n.x) > Math.abs(n.z) ? `x${n.x > 0}` : Math.abs(n.y) > Math.abs(n.z) ? `y${n.y > 0}` : `z${n.z > 0}`, id = `${c} ${way}`;
    let k = corners.get(id);
    if (k === undefined) { corners.set(id, k = kept.length); kept.push(i); normals.push(new THREE.Vector3()); place[k] = c; }
    normals[k].add(n);
    corner[i] = k;
  }
  const faces = [], total = index ? index.count : count;
  for (let i = 0; i < total; i += 3) {
    const [a, b, c] = [0, 1, 2].map(k => corner[index ? index.getX(i + k) : i + k]);
    if (place[a] !== place[b] && place[b] !== place[c] && place[a] !== place[c]) faces.push(a, b, c);
  }
  const out = new THREE.BufferGeometry();
  for (const [name, from] of Object.entries(geometry.attributes)) {
    const to = new THREE.BufferAttribute(new from.array.constructor(kept.length * from.itemSize), from.itemSize, from.normalized);
    kept.forEach((i, k) => { for (let a = 0; a < from.itemSize; a++) to.setComponent(k, a, from.getComponent(i, a)); });
    out.setAttribute(name, to);
  }
  kept.forEach((_, k) => {
    const s = sums[place[k]];
    out.attributes.position.setXYZ(k, s[0] / s[3], s[1] / s[3], s[2] / s[3]);
    normals[k].normalize();
    out.attributes.normal.setXYZ(k, normals[k].x, normals[k].y, normals[k].z);
  });
  return out.setIndex(faces);
}

/** Gives every vertex one colour. */
export function tint(geometry, { r, g, b }) {
  const list = new Float32Array(geometry.attributes.position.count * 3);
  for (let i = 0; i < list.length; i += 3) { list[i] = r; list[i + 1] = g; list[i + 2] = b; }
  return geometry.setAttribute('color', new THREE.BufferAttribute(list, 3));
}

/** Turns all of a model's meshes into one with its colours in its vertices. */
export function join(scene, material) {
  scene.updateMatrixWorld(true);
  const meshes = [];
  scene.traverse(o => { if (o.isMesh) meshes.push(o); });
  const [first] = meshes, bones = first.isSkinnedMesh, back = scene.matrixWorld.clone().invert();
  const whole = mergeGeometries(meshes.map(m => {
    const g = new THREE.BufferGeometry(), copy = m.geometry.clone();
    for (const name of ['position', 'normal', ...bones ? ['skinIndex', 'skinWeight'] : []]) g.setAttribute(name, copy.attributes[name]);
    g.setIndex(copy.index);
    if (!bones) g.applyMatrix4(back.clone().multiply(m.matrixWorld));
    return tint(g, m.material.color.clone().add(m.material.emissive)); // glowing parts stay bright
  }));
  const mesh = bones ? new THREE.SkinnedMesh(whole, material) : new THREE.Mesh(whole, material);
  mesh.castShadow = mesh.receiveShadow = true;
  (bones ? first.parent : scene).add(mesh);
  if (bones) mesh.bind(first.skeleton, first.bindMatrix);
  meshes.forEach(m => m.removeFromParent());
}

/** matt(props) makes a material. detail is how many cells to use across the model. */
export function lighten(scene, whole, matt, detail = DETAIL) {
  const size = o => { const s = new THREE.Box3().setFromBufferAttribute(o.geometry.attributes.position).getSize(new THREE.Vector3()); return Math.max(s.x, s.y, s.z); };
  const meshes = [], made = new Map();
  scene.traverse(o => { if (o.isMesh) meshes.push(o); });
  const all = Math.max(...meshes.map(size));
  for (const m of meshes) {
    m.geometry = thin(m.geometry, Math.min(all / detail, size(m) / PART));
    const { name, color, emissive, emissiveIntensity, transparent, opacity, side, depthWrite } = m.material;
    if (!made.has(m.material)) made.set(m.material, matt({ name, color, emissive, emissiveIntensity, transparent, opacity, side, depthWrite }));
    m.material = made.get(m.material);
  }
  if (whole) join(scene, matt({ vertexColors: true }));
}
