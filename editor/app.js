import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { BASE, check, checkpointAt, CHECKPOINT, DECOR, hammerScale, hammerSwing, KINDS, LATE_GAME, parse, slideOffset, write } from './rules.js';
import { animateHazard, ARCH_SCALE, at, createStage, decor, free, fromThree, loadModels, model, platform, THREE } from './view.js';
import { Play } from './play.js';
import { AimHud } from './aim-hud.js';
import { Mouse } from './mouse.js';
import { fillScreen, said, Touch, TOUCH } from './touch.js';
import { dogNote, IdleDogs } from './dogs.js';
import { MatchGame, nth } from './match.js';
import { createLobby } from './lobby.js';
import { MatchSync } from './online-match.js';
import { RIVALS } from './race.js';

const $ = id => document.getElementById(id);
const make = (tag, props = {}, ...kids) => { const e = Object.assign(document.createElement(tag), props); e.append(...kids); return e; };
const KIND_NAMES = { solid: 'Grass', crumbling: 'Crumbling', sliding: 'Sliding', hammer: 'Hammer', fan: 'Fan', wall: 'Wall run', dogs: 'Dogs' };
const DECOR_NAMES = { tree_round: 'Round tree', tree_pine: 'Pine tree', rocks: 'Rocks', cloud: 'Cloud', checkpoint_flag: 'Flag' };
const SIZES = { solid: [36, 30], crumbling: [8, 8], sliding: [12, 10], hammer: [20, 24], fan: [18, 34], wall: [1, 16], dogs: [30, 40] };
const WALL_HEIGHT = 10;
const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));
const snap = v => Math.round(v * 2) / 2;

// ---------- Maps and saving ----------

let originals = new Map(); // id -> text shipped with the game
let maps = [], shipped = [], map = null, selected = null; // shipped: the sections as the game ships them, for online matches // selected: { type: 'piece' | 'decor' | 'exit', i }
let play = null;
const history = new Map(); // id -> { undo: [], redo: [], now }

const store = {
  db: null, waiting: new Map(), busy: false, timer: 0,
  local: { get() { try { return JSON.parse(localStorage.getItem('course-editor') || '{}'); } catch { return {}; } }, set(v) { try { localStorage.setItem('course-editor', JSON.stringify(v)); } catch { /* storage is off */ } } },

  async connect() {
    if (!window.claude?.use) return;
    const db = await Promise.race([window.claude.use('db'), new Promise(r => setTimeout(r, 10000, null))]).catch(() => null);
    if (!db) return;
    // A cached answer can be older than what another device saved, so wait for a fresh one.
    let stop;
    const snapshot = await new Promise((yes, no) => {
      setTimeout(no, 10000, new Error('timeout'));
      stop = db.collection('maps').onSnapshot(s => { if (!s.metadata?.fromCache) yes(s); }, no);
    }).finally(() => stop?.());
    this.db = db;
    const docs = Object.fromEntries(snapshot.docs.map(d => [d.id, d.data()]));
    // Edits this browser made while it couldn't save go in now.
    for (const [id, { unsaved, ...doc }] of Object.entries(this.local.get())) if (unsaved) { docs[id] = doc; this.waiting.set(id, doc); }
    if (this.waiting.size) this.timer = setTimeout(() => this.flush(), 0);
    return docs;
  },

  save(id, doc) {
    this.keep(id, { ...doc, unsaved: true });
    this.waiting.set(id, doc);
    this.show('Saving…');
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.flush(), 700);
  },

  keep(id, doc) { this.local.set({ ...this.local.get(), [id]: doc }); },

  async flush() {
    if (this.busy) return;
    if (!this.db) return this.show('Saved in this browser only');
    this.busy = true;
    let failed = false;
    for (const [id, doc] of [...this.waiting]) {
      try {
        await this.db.doc(`maps/${id}`).set(doc);
        if (this.waiting.get(id) === doc) { this.waiting.delete(id); this.keep(id, doc); }
      } catch (e) { console.error(e); failed = true; break; }
    }
    this.busy = false;
    if (failed) { this.show('Couldn’t save. Retrying…'); this.timer = setTimeout(() => this.flush(), 5000); }
    else if (this.waiting.size) this.flush();
    else this.show('All changes saved');
  },
  show(text) { $('saved').textContent = text; },
};

function applySaved(docs) {
  for (const [id, doc] of Object.entries(docs || {})) {
    if (!doc || typeof doc !== 'object') continue;
    if (doc.deleted) { maps = maps.filter(m => m.id !== id); continue; }
    try {
      const [m] = parse(doc.text);
      if (!m || m.id !== id) continue;
      const i = maps.findIndex(x => x.id === id);
      i < 0 ? maps.push(m) : maps[i] = m;
    } catch (e) { console.warn(`Skipped saved map ${id}`, e); }
  }
}

function commit() {
  const text = write(map), h = historyOf(map);
  if (text === h.now) return;
  h.undo.push(h.now);
  if (h.undo.length > 200) h.undo.shift();
  h.redo = [];
  h.now = text;
  store.save(map.id, { text, deleted: false });
  refresh();
}
function historyOf(m) {
  if (!history.has(m.id)) history.set(m.id, { undo: [], redo: [], now: write(m) });
  return history.get(m.id);
}
function travel(from, to) {
  const h = historyOf(map);
  if (play || !h[from].length) return;
  h[to].push(h.now);
  h.now = h[from].pop();
  replace(parse(h.now)[0]);
  store.save(map.id, { text: h.now, deleted: false });
}
function replace(next) {
  maps[maps.indexOf(map)] = next;
  map = next;
  if (selected && !target()) selected = null;
  rebuild();
  refresh();
}

function open(m) {
  map = m;
  selected = null;
  historyOf(m);
  rebuild();
  refresh();
  frameMap();
}

const newId = () => 'map_' + Math.random().toString(36).slice(2, 8);
function addMap(m) {
  maps.push(m);
  store.save(m.id, { text: write(m), deleted: false });
  open(m);
}
function removeMap() {
  const gone = map, i = maps.indexOf(map);
  if (maps.length < 2) return toast('Keep at least one section.');
  maps.splice(i, 1);
  store.save(gone.id, { deleted: true });
  open(maps[Math.min(i, maps.length - 1)]);
  toast(`Deleted “${gone.name}”.`, 'Undo', () => { maps.splice(i, 0, gone); store.save(gone.id, { text: write(gone), deleted: false }); open(gone); });
}

// ---------- 3D editing ----------

const canvas = $('view');
const stage = createStage(canvas);
const orbit = new OrbitControls(stage.camera, canvas);
orbit.maxPolarAngle = Math.PI * 0.49;
orbit.minDistance = 5;
orbit.maxDistance = 900;
const world = new THREE.Group(), overlay = new THREE.Group();
stage.scene.add(world, overlay);
let handles = []; // { type, i, object }
let result = null;

const target = () => !selected ? null : selected.type === 'exit' ? map.exit : map[selected.type === 'piece' ? 'pieces' : 'decor'][selected.i];

function rebuild() {
  world.traverse(o => o.skeleton?.dispose()); // the dogs. Everything else is shared
  world.clear();
  handles = [];
  const add = (object, type, i) => { world.add(object); if (type) handles.push({ type, i, object }); return object; };
  const start = checkpointAt({ x: 0, y: 0, z: -CHECKPOINT.l });
  add(platform(start));
  const first = add(model('start_arch'));
  first.position.copy(at(start));
  first.scale.setScalar(ARCH_SCALE);
  map.pieces.forEach((p, i) => {
    const object = add(platform(p), 'piece', i);
    if (p.kind === 'dogs') object.add((object.userData.dogs = new IdleDogs(p, i + 1)).group);
  });
  map.decor.forEach((d, i) => add(decor(d), 'decor', i));
  const end = platform(checkpointAt(map.exit)), arch = model('finish_arch');
  arch.scale.setScalar(ARCH_SCALE);
  end.add(arch);
  add(end, 'exit', 0);
}

function boxOf(p) {
  const h = p.h || 1.5;
  if (p.w) return new THREE.Box3().setFromCenterAndSize(at(p, 0.05 - h / 2), new THREE.Vector3(p.w, h, p.l)).expandByScalar(0.06);
  return new THREE.Box3().setFromObject(handles.find(h => h.type === 'decor' && map.decor[h.i] === p).object);
}
function outline(box, color) {
  const lines = new THREE.Box3Helper(box, color);
  lines.material.depthTest = false;
  lines.renderOrder = 5;
  overlay.add(lines);
}
/** The point of a spot (see rules.js) nearest to somewhere else. */
function nearest(spot, p) {
  const on = ([lo, hi], v) => hi - lo < 1 ? (lo + hi) / 2 : clamp(v, lo + 0.4, hi - 0.4);
  return { x: on(spot.x, p.x) + (spot.axis === 'z' ? spot.side * 0.15 : 0), y: spot.y + 0.15, z: on(spot.z, p.z) + (spot.axis === 'x' ? spot.side * 0.15 : 0) };
}
const middle = spot => ({ x: (spot.x[0] + spot.x[1]) / 2, z: (spot.z[0] + spot.z[1]) / 2 });
const spotOf = p => ({ x: [p.x - p.w / 2, p.x + p.w / 2], y: p.kind === 'wall' ? p.y - p.h / 2 : p.y, z: [p.z - p.l / 2, p.z + p.l / 2] });
function straightLine(a, b, color) {
  const from = at(a), to = at(b);
  if (from.distanceTo(to) < 0.5) return;
  overlay.add(new THREE.Mesh(new THREE.TubeGeometry(new THREE.LineCurve3(from, to), 1, 0.12, 6), new THREE.MeshBasicMaterial({ color })));
}
function jumpLine(a, b, color) {
  // From the nearest edge of one platform to the nearest edge of the next, arcing like a jump.
  const from = at(a), to = at(b), top = from.clone().lerp(to, 0.5);
  top.y = Math.max(from.y, to.y) + Math.min(2, from.distanceTo(to) * 0.35);
  const tube = new THREE.TubeGeometry(new THREE.QuadraticBezierCurve3(from, top, to), 16, color === '#ffffff' ? 0.14 : 0.25, 6);
  overlay.add(new THREE.Mesh(tube, new THREE.MeshBasicMaterial({ color })));
}

const arrow = new THREE.Group();
{
  const mat = new THREE.MeshBasicMaterial({ color: '#ffc93c', depthTest: false, transparent: true });
  for (const s of [1, -1]) {
    const cone = new THREE.Mesh(new THREE.ConeGeometry(0.32, 0.6, 18), mat);
    cone.position.y = s * 0.65;
    if (s < 0) cone.rotation.x = Math.PI;
    arrow.add(cone);
  }
  const bar = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.08, 0.8, 10), mat);
  arrow.add(bar);
  arrow.traverse(o => { o.renderOrder = 6; });
}

function drawOverlay() {
  overlay.remove(arrow);
  free(overlay);
  overlay.clear();
  result = check(map);
  // White arcs are jumps, yellow lines are wall runs.
  let arrived = null;
  for (let i = 1; i < result.route.length; i++) {
    const a = result.route[i - 1], b = result.route[i], leave = nearest(a, middle(b)), land = nearest(b, leave);
    if (a.axis) straightLine(arrived, leave, '#ffe066');
    jumpLine(leave, land, '#ffffff');
    arrived = land;
  }
  if (result.miss) {
    const { from, to } = result.miss, there = spotOf(result.pieces[to]), leave = nearest(from, middle(there));
    jumpLine(leave, nearest(there, leave), '#f0483e');
  }
  for (const i of result.unreachable) outline(boxOf(map.pieces[i]), '#ff8a3d');
  const t = target();
  if (!t) return;
  const box = boxOf(selected.type === 'exit' ? checkpointAt(t) : t);
  outline(box, '#ffe066');
  arrow.position.copy(box.getCenter(new THREE.Vector3()));
  const size = clamp(orbit.getDistance() / 30, 1, 5);
  arrow.scale.setScalar(size);
  arrow.position.y = box.max.y + 1.3 * size + (selected.type === 'exit' ? 12.5 : t.kind === 'hammer' ? 4 * hammerScale(t.w) : 0);
  overlay.add(arrow);
}

function frameMap() {
  const box = new THREE.Box3().setFromObject(world), centre = box.getCenter(new THREE.Vector3()), size = box.getSize(new THREE.Vector3());
  const corners = [0, 1, 2, 3, 4, 5, 6, 7].map(i => new THREE.Vector3(i & 1 ? 0.5 : -0.5, i & 2 ? 0.5 : -0.5, i & 4 ? 0.5 : -0.5).multiply(size).add(centre));
  orbit.target.copy(centre);
  // Back away until everything is in the picture.
  for (let far = 14; far < orbit.maxDistance; far *= 1.06) {
    stage.camera.position.copy(centre).add(new THREE.Vector3(0.8, 0.62, -0.5).normalize().multiplyScalar(far));
    orbit.update();
    stage.camera.updateMatrixWorld();
    if (corners.every(c => { const v = c.clone().project(stage.camera); return Math.abs(v.x) < 0.94 && Math.abs(v.y) < 0.86 && v.z < 1; })) break;
  }
}

const ray = new THREE.Raycaster();
function aim(e) {
  const r = canvas.getBoundingClientRect();
  ray.setFromCamera(new THREE.Vector2((e.clientX - r.left) / r.width * 2 - 1, 1 - (e.clientY - r.top) / r.height * 2), stage.camera);
}
function hitTest(e) {
  aim(e);
  if (arrow.parent && ray.intersectObject(arrow, true).length) return { lift: true };
  const hit = ray.intersectObjects(handles.map(h => h.object), true)[0];
  if (!hit) return null;
  return { ...handles.find(h => { let o = hit.object; while (o && o !== h.object) o = o.parent; return !!o; }), point: hit.point };
}

let drag = null;
// Runs before OrbitControls so the camera stays still while something is being dragged.
canvas.addEventListener('pointerdown', e => {
  if (play || e.button) return;
  const hit = hitTest(e);
  drag = { x: e.clientX, y: e.clientY, moved: false, hit };
  if (!hit) return;
  orbit.enabled = false;
  canvas.setPointerCapture(e.pointerId);
  if (!hit.lift && !(selected?.type === hit.type && selected.i === hit.i)) { selected = { type: hit.type, i: hit.i }; drawOverlay(); inspector(); }
  const t = target();
  drag.start = { ...t };
  if (hit.lift) {
    const facing = stage.camera.getWorldDirection(new THREE.Vector3()).setY(0).normalize();
    drag.plane = new THREE.Plane().setFromNormalAndCoplanarPoint(facing, arrow.position);
  } else drag.plane = new THREE.Plane(new THREE.Vector3(0, 1, 0), -hit.point.y);
  aim(e);
  const p = ray.ray.intersectPlane(drag.plane, new THREE.Vector3());
  drag.from = p && fromThree(p);
}, true);

canvas.addEventListener('pointermove', e => {
  if (!drag) { if (!play) canvas.style.cursor = e.buttons ? 'grabbing' : ''; return; }
  if (Math.hypot(e.clientX - drag.x, e.clientY - drag.y) > 4) drag.moved = true;
  if (!drag.hit || !drag.moved || !drag.from) return;
  aim(e);
  const p = ray.ray.intersectPlane(drag.plane, new THREE.Vector3());
  if (!p) return;
  const now = fromThree(p), t = target();
  if (drag.hit.lift) t.y = clamp(snap(drag.start.y + now.y - drag.from.y), -80, 80);
  else { t.x = clamp(snap(drag.start.x + now.x - drag.from.x), -100, 100); t.z = clamp(snap(drag.start.z + now.z - drag.from.z), -10, 600); }
  placeSelected();
});
const release = () => {
  if (!drag) return;
  const { moved, hit } = drag;
  drag = null;
  orbit.enabled = !play;
  if (hit && moved) commit();
  else if (!hit && !moved && selected) { selected = null; drawOverlay(); inspector(); }
};
canvas.addEventListener('pointerup', release);
canvas.addEventListener('pointercancel', release);

function placeSelected() {
  const h = handles.find(x => x.type === selected.type && x.i === selected.i);
  const t = target();
  h.object.position.copy(at(selected.type === 'exit' ? checkpointAt(t) : t));
  drawOverlay();
  inspector();
}

function addPiece(kind) {
  const [w, l] = SIZES[kind];
  const after = selected?.type === 'piece' ? target() : map.pieces[map.pieces.length - 1] || checkpointAt({ x: 0, y: 0, z: -CHECKPOINT.l });
  // Walls stand beside the path with their middle at running height. A second one goes opposite the first.
  const wall = kind === 'wall', onWall = after.kind === 'wall', before = map.pieces[map.pieces.indexOf(after) - 1];
  const facing = onWall && before?.kind === 'wall' && before.x !== after.x ? before : { x: after.x - 4 };
  const path = onWall ? { x: (after.x + facing.x) / 2, y: after.y - 7 } : after;
  map.pieces.push({ kind, x: snap(!wall ? path.x : onWall ? facing.x : path.x + 3), y: path.y + (wall ? 7 : 0), z: snap(after.z + after.l / 2 + (wall ? (onWall ? -2 : 1) : 3) + l / 2),
    w, l, item: false, ...(wall && { h: WALL_HEIGHT }) });
  selected = { type: 'piece', i: map.pieces.length - 1 };
  // Keep the finish beyond the new platform.
  const p = target(), end = p.z + l / 2;
  if (end > map.exit.z && p.z - l / 2 < map.exit.z + CHECKPOINT.l) Object.assign(map.exit, { x: snap(path.x), y: path.y, z: snap(end + 3) });
  changed();
}
function addDecor(name) {
  const p = selected?.type === 'piece' ? target() : checkpointAt({ x: 0, y: 0, z: -CHECKPOINT.l });
  map.decor.push({ model: name, x: snap(p.x + p.w / 2 - 0.5), y: name === 'cloud' ? p.y + 10 : p.y, z: snap(p.z), turn: 0, scale: name === 'checkpoint_flag' ? 1.5 : 2 });
  selected = { type: 'decor', i: map.decor.length - 1 };
  changed();
}
function changed() { rebuild(); commit(); refresh(); }
function removeSelected() {
  if (!selected || selected.type === 'exit') return;
  map[selected.type === 'piece' ? 'pieces' : 'decor'].splice(selected.i, 1);
  selected = null;
  changed();
}
function duplicateSelected() {
  if (!selected || selected.type === 'exit') return;
  const list = map[selected.type === 'piece' ? 'pieces' : 'decor'], t = target();
  list.push({ ...t, z: snap(t.z + (t.l ? t.l + 3 : 2)) });
  selected.i = list.length - 1;
  changed();
}

// ---------- Panels ----------

function refresh() { drawOverlay(); inspector(); list(); status(); const h = historyOf(map); $('undo').disabled = !h.undo.length; $('redo').disabled = !h.redo.length; }

function list() {
  $('maps').replaceChildren(...maps.map(m => {
    const ok = check(m).ok;
    const b = make('button', { type: 'button', className: 'map', onclick: () => m !== map && open(m) },
      make('span', { textContent: m.name }), make('small', { textContent: ok ? ['Easy', 'Medium', 'Hard'][m.difficulty - 1] : 'Can’t be finished', className: ok ? '' : 'bad' }));
    if (m === map) b.setAttribute('aria-current', 'true');
    return b;
  }));
}

const label = i => i < 0 ? 'the start' : i === map.pieces.length ? 'the finish' : `${map.pieces[i].kind === 'wall' ? 'wall' : 'platform'} ${i + 1}`;
function status() {
  const s = $('status'), { ok, miss, unreachable } = result;
  s.className = ok ? 'ok' : 'bad';
  const m = v => `${(Math.ceil(v * 10) / 10).toFixed(1)} m`;
  s.textContent = ok ? 'Can be finished without upgrades'
    : !miss ? 'Can’t be finished yet'
    : `Can’t be finished yet: ${label(miss.to)} is ${[miss.far && m(miss.far) + ' too far', miss.high && m(miss.high) + ' too high'].filter(Boolean).join(' and ')} from ${label(miss.from.piece)}`;
  $('bonus').textContent = ok && unreachable.length ? `${unreachable.length === 1 ? '1 piece is' : unreachable.length + ' pieces are'} out of reach without upgrades (orange outline).` : '';
}

function field(text, input) { return make('label', { className: 'field' }, make('span', { textContent: text }), input); }
function numberField(id, text, key, min, max, step, t) {
  const input = make('input', { id, type: 'number', min, max, step, value: Math.round(t[key] * 100) / 100, inputMode: 'decimal' });
  input.onchange = () => {
    const v = Number(input.value);
    if (input.value === '' || !Number.isFinite(v)) { input.value = t[key]; return; }
    t[key] = clamp(Math.round(v / step) * step, min, max);
    changed();
  };
  const nudge = (d, name) => make('button', { type: 'button', id: `${id}-${d < 0 ? 'less' : 'more'}`, textContent: d < 0 ? '−' : '+', ariaLabel: `${name} ${text.toLowerCase()}`,
    onclick: () => { t[key] = clamp(Math.round((t[key] + d * step) / step) * step, min, max); changed(); } });
  return make('div', { className: 'field' }, make('label', { htmlFor: id, textContent: text }), make('div', { className: 'stepper' }, nudge(-1, 'Decrease'), input, nudge(1, 'Increase')));
}

function inspector() {
  const box = $('inspector'), t = target();
  if (box.contains(document.activeElement) && drag) return;
  const focus = document.activeElement?.id;
  if (!t) {
    const name = make('input', { id: 'map-name', value: map.name, maxLength: 40, onchange: e => { map.name = e.target.value.trim() || 'Untitled'; commit(); } });
    const level = make('select', { id: 'map-difficulty', onchange: e => { map.difficulty = +e.target.value; commit(); } },
      ...['Easy', 'Medium', 'Hard'].map((d, i) => make('option', { value: i + 1, textContent: d, selected: map.difficulty === i + 1 })));
    const row = make('div', { className: 'row' }, make('button', { type: 'button', textContent: 'Duplicate', onclick: () => addMap({ ...parse(write(map))[0], id: newId(), name: `${map.name} copy`.slice(0, 40) }) }));
    if (originals.has(map.id) && originals.get(map.id) !== write(map))
      row.append(make('button', { type: 'button', textContent: 'Reset to original', onclick: () => { replace(parse(originals.get(map.id))[0]); commit(); } }));
    row.append(make('button', { type: 'button', className: 'danger', textContent: 'Delete section', onclick: removeMap }));
    box.replaceChildren(make('h2', { textContent: 'This section' }), field('Name', name), field('Difficulty', level),
      make('p', { textContent: 'Harder sections turn up more in later races. Big grass islands are checkpoints. Select anything in the picture to change it.' }), row);
  } else {
    const parts = [];
    if (selected.type === 'piece') {
      const kind = make('select', { id: 'kind', onchange: e => {
        const was = t.kind;
        t.kind = e.target.value;
        if (was === 'wall' || t.kind === 'wall') { [t.w, t.l] = SIZES[t.kind]; t.h = t.kind === 'wall' ? WALL_HEIGHT : undefined; t.item = false; }
        changed();
      } },
        ...KINDS.map(k => make('option', { value: k, textContent: KIND_NAMES[k], selected: t.kind === k })));
      const item = make('input', { id: 'item', type: 'checkbox', checked: t.item, onchange: e => { t.item = e.target.checked; changed(); } });
      parts.push(make('h2', { textContent: `${t.kind === 'wall' ? 'Wall' : 'Platform'} ${selected.i + 1}` }), field('Type', kind),
        numberField('w', 'Width', 'w', 1, 60, 1, t), numberField('l', 'Length', 'l', 1, 80, 1, t));
      if (t.kind === 'wall') parts.push(numberField('h', 'Tall', 'h', 3, 30, 1, t), make('button', { type: 'button', id: 'turn-wall', textContent: 'Turn sideways', onclick: () => { [t.w, t.l] = [t.l, t.w]; changed(); } }),
        make('p', { textContent: 'Jump at a long side while running along it. A run covers about 14 m. Jump to push off to another wall facing it.' }));
      else parts.push(make('label', { className: 'check' }, item, 'Has a pick-up box'));
      if (t.kind === 'dogs') parts.push(make('p', { textContent: dogNote(t) }));
    } else if (selected.type === 'decor') {
      const which = make('select', { id: 'decor-model', onchange: e => { t.model = e.target.value; changed(); } },
        ...DECOR.map(k => make('option', { value: k, textContent: DECOR_NAMES[k], selected: t.model === k })));
      parts.push(make('h2', { textContent: 'Scenery' }), field('Type', which), numberField('scale', 'Size', 'scale', 0.5, 10, 0.5, t),
        numberField('turn', 'Turn', 'turn', -180, 180, 15, t), make('p', { textContent: 'Runners pass straight through scenery.' }));
    } else parts.push(make('h2', { textContent: 'Finish' }), make('p', { textContent: 'The next section starts here. Drag it to where this one should end.' }));
    parts.push(numberField('y', 'Height', 'y', -80, 80, 0.5, t), numberField('x', 'Left / right', 'x', -100, 100, 0.5, t), numberField('z', 'Forwards', 'z', -10, 600, 0.5, t));
    if (selected.type !== 'exit') parts.push(make('div', { className: 'row' }, make('button', { type: 'button', textContent: 'Duplicate', onclick: duplicateSelected }),
      make('button', { type: 'button', className: 'danger', textContent: 'Delete', onclick: removeSelected })));
    box.replaceChildren(...parts);
  }
  if (focus) $(focus)?.focus();
}

let toastTimer = 0;
function toast(text, action, run) {
  const t = $('toast');
  t.replaceChildren(make('span', { textContent: text }));
  if (action) t.append(make('button', { type: 'button', textContent: action, onclick: () => { t.hidden = true; run(); } }));
  t.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { t.hidden = true; }, action ? 8000 : 3500);
}

// ---------- Playtest ----------

const sounds = {};
let muted = false;
function sound(name) {
  if (muted) return;
  const a = sounds[name] ||= new Audio(`sounds/${name}.wav`);
  a.currentTime = 0;
  a.volume = 0.5;
  a.play().catch(() => {});
}
/** A sound that keeps going, such as wind. Volume 0 stops it. */
function loop(name, volume) {
  const a = sounds[`${name} loop`] ||= Object.assign(new Audio(`sounds/${name}.wav`), { loop: true });
  a.volume = muted || mouse.paused || game?.screen ? 0 : volume;
  if (a.volume > 0.01) { if (a.paused) a.play().catch(() => {}); } else if (!a.paused) a.pause();
}
const calm = matchMedia('(prefers-reduced-motion: reduce)');
let flashed = 0;
/** Lights up the screen, at most three times a second whatever happens. */
function flash(strength, time, look = {}) {
  if (performance.now() - flashed < 340) return;
  flashed = performance.now();
  $('flash').animate([{ opacity: strength, ...look }, { opacity: 0, ...look }], time);
}
let noteTimer;
let game = null; // the full match, if one is being played
let run = null, racing = false; // the maps being played, for Retry, and whether it's a random race
let countTimer;
/** options replace what's chosen in the Playtest panel: { storm, seed, race, rivals, skill, stats, realRespawn }, and may have finish(). */
function startPlay(list, race = racing, options = {}) {
  run = list;
  racing = race;
  play?.dispose();
  world.visible = overlay.visible = orbit.enabled = false;
  document.body.classList.add('playing');
  $('finish').hidden = true;
  $('item').hidden = $('note').hidden = true;
  $('hint').hidden = game?.match.race > 1;
  $('ability').hidden = true;
  $('place').hidden = $('count').hidden = true;
  $('came').textContent = '';
  play = new Play(stage, list, options.stats || ($('stats').value === 'late' ? LATE_GAME : BASE), {
    sound,
    item: (item, uses, pocket = []) => {
      $('item').hidden = !uses;
      if (uses) $('item').textContent = said(`${item.left?.(uses) || item.name}. ${TOUCH ? '' : item.help || 'Left click to use.'}${pocket.length ? ` Q: ${pocket.join(', ')}` : ''}`);
    },
    note: (title, text = '') => {
      $('note').replaceChildren(make('b', { textContent: title }), said(text));
      $('note').hidden = false;
      clearTimeout(noteTimer);
      noteTimer = setTimeout(() => { $('note').hidden = true; }, 3500);
    },
    health: (h, max) => {
      const n = Math.ceil(h);
      if ($('health').getAttribute('aria-valuenow') === String(n) && $('health').ariaValueMax === String(max)) return;
      $('health').setAttribute('aria-valuemax', max);
      $('health').setAttribute('aria-valuenow', n);
      $('health').style.setProperty('--left', `${n / max * 100}%`);
      $('health').classList.toggle('low', n <= 35);
      $('health-text').textContent = `Health ${n}`;
    },
    marker: finished => aimHud.hit(finished),
    hurt: () => flash(calm.matches ? 0.25 : 0.55, 350),
    flash: () => { if (!calm.matches) flash(0.6, 300, { background: '#eef4ff', boxShadow: 'none' }); },
    loop,
    storm: (text, close) => {
      $('storm').hidden = !text;
      $('storm').classList.toggle('close', !!close);
      if (text && $('storm').textContent !== text) $('storm').textContent = text;
    },
    event: words => {
      $('event').hidden = !words;
      if (words && $('event').textContent !== words.join('')) $('event').replaceChildren(make('b', { textContent: words[0] }), words[1]);
    },
    clock: t => {
      if (t > 12) $('hint').hidden = true;
      const s = t.toFixed(1); if ($('clock').textContent !== s) $('clock').textContent = s; },
    count: n => {
      $('count').textContent = n || 'Go!';
      $('count').hidden = false;
      clearTimeout(countTimer);
      if (!n) countTimer = setTimeout(() => { $('count').hidden = true; }, 700);
    },
    place: (n, of) => {
      const s = `${nth(n)} of ${of}`, came = `You came ${nth(n)}. `;
      if ($('place').textContent !== s) $('place').textContent = s;
      $('place').hidden = false;
      if ($('came').textContent !== came) $('came').textContent = came; // can still change if the storm added seconds
    },
    hook: left => {
      $('ability').hidden = left === null;
      const s = left ? `Hook ready in ${Math.ceil(left)}` : 'Press G to throw your hook'; if ($('ability').textContent !== s) $('ability').textContent = s; },
    finish: options.finish || (t => { $('time').textContent = `Finished in ${t.toFixed(1)} seconds`; $('finish').hidden = false; $('hint').hidden = true; mouse.release(true); }),
  }, {
    storm: $('storms').value === 'always' || ($('storms').value === 'races' && race), race: $('stats').value === 'late' ? 6 : 1,
    rivals: Number($('rivals').value || (list.length > 1 ? 5 : 3)), skill: $('skill').value, ...options,
  });
  stage.wide(false);
  stage.resize();
  canvas.focus();
  mouse.capture();
}
function endPlay() {
  play?.dispose();
  play = null;
}
function stopPlay() {
  if (!play && !game) return;
  mouse.release();
  endPlay();
  game?.sync?.dispose();
  game?.dispose();
  game = null;
  document.body.classList.remove('in-match', 'at-podium');
  $('stop').textContent = 'Back to editing';
  world.visible = overlay.visible = orbit.enabled = true;
  document.body.classList.remove('playing');
  stage.wide(true);
  stage.resize();
  stage.light(orbit.target);
  frameMap();
}
function randomRace() {
  const pool = maps.filter(m => check(m).ok), pick = [];
  while (pick.length < 4 && pool.length) pick.push(...pool.splice(Math.floor(Math.random() * pool.length), 1));
  if (!pick.length) return toast('No section can be finished yet.');
  startPlay(pick.sort((a, b) => a.difficulty - b.difficulty), true);
}

/** What MatchGame needs from this page. Online, leaving goes back to the front page and playing again goes to the lobby. */
function matchHost(online) {
  return { stage, root: $('match'), sound, startPlay: (list, options) => { startPlay(list, true, options); return play; },
    endPlay: () => { endPlay(); document.body.classList.add('at-podium'); }, release: () => mouse.release(true),
    quit: online || TOUCH ? () => lobby.leave() : stopPlay, again: online ? () => lobby.again() : () => startMatch() };
}

/** An online match: every computer runs the same one, and the room's messages keep them in step. */
function startOnline(room, seed) {
  const library = shipped.filter(m => check(m).ok);
  if (!library.length) return lobby.leave();
  game?.sync?.dispose();
  game?.dispose();
  game = null;
  document.body.classList.add('in-match');
  $('stop').textContent = 'Leave match';
  document.body.classList.remove('at-podium');
  const sync = new MatchSync(room, library, { seed, now: () => performance.now() / 1000, fire: (...args) => game?.onSync(...args), progress: id => game?.progressOf(id) ?? 0 });
  game = new MatchGame(matchHost(true), library, { seed, skill: $('skill').value, online: { room, sync } });
  sync.begin();
}
let kept = null, backdropOn = false;
/** Behind the front page and the lobby the full window shows a shipped section, in the playing layout. The editor's map comes back after. */
function backdrop(on) {
  backdropOn = on;
  if (on) {
    kept = map;
    map = shipped.find(m => m.id === 'canyon_run') || shipped[0];
    rebuild();
    const p = map.pieces.find(q => q.kind === 'solid') || map.pieces[0];
    orbit.target.set(p.x, p.y + 2, p.z);
    stage.camera.position.set(p.x + 9, p.y + 6, p.z - 13);
    orbit.update();
    stage.wide(false);
  } else if (kept) {
    map = kept;
    kept = null;
    rebuild();
    stage.wide(true);
    frameMap();
  }
  document.body.classList.toggle('backdrop', on);
  stage.resize();
}
const lobby = createLobby({ begin: startOnline, end: () => stopPlay(), cpu: () => startMatch(), tapped: fillScreen });
lobby.init();

/** Six races, with upgrades in between. The same seed gives the same courses and the same offers for the same results. */
function startMatch(seed = Math.floor(Math.random() * 2 ** 48)) {
  const library = maps.filter(m => check(m).ok), cast = [...RIVALS].sort(() => Math.random() - 0.5).slice(0, Number($('rivals').value || 5));
  if (!library.length) return toast('No section can be finished yet.');
  game?.dispose();
  game = null;
  document.body.classList.add('in-match');
  $('stop').textContent = 'Leave match';
  document.body.classList.remove('at-podium');
  game = new MatchGame(matchHost(false), library, { seed, cast, skill: $('skill').value });
}

const KEYS = { KeyW: 'up', ArrowUp: 'up', KeyS: 'down', ArrowDown: 'down', KeyA: 'left', ArrowLeft: 'left', KeyD: 'right', ArrowRight: 'right', Space: 'jump', KeyE: 'dive', KeyF: 'shove', KeyG: 'hook' };
addEventListener('keydown', e => {
  const typing = /INPUT|SELECT|TEXTAREA/.test(e.target.tagName);
  if ($('share').open || !$('front').hidden || !$('lobby').hidden) return;
  if (play) {
    if (e.code === 'Escape') return mouse.escape() && !game ? stopPlay() : undefined; // a match is only left with its button
    if (e.code === 'KeyR') return game ? undefined : startPlay(run);
    if (e.code === 'KeyQ') return play.switchItem();
    const k = KEYS[e.code];
    if (!k || typing || mouse.paused) return;
    e.preventDefault();
    if (!e.repeat && ['jump', 'dive', 'shove', 'hook'].includes(k)) play.press(k);
    play.keys.add(k);
    return;
  }
  if (typing) return;
  const cmd = e.ctrlKey || e.metaKey;
  if (cmd && e.code === 'KeyZ') { e.preventDefault(); e.shiftKey ? travel('redo', 'undo') : travel('undo', 'redo'); }
  else if (cmd && e.code === 'KeyY') { e.preventDefault(); travel('redo', 'undo'); }
  else if (cmd && e.code === 'KeyD') { e.preventDefault(); duplicateSelected(); }
  else if (!cmd && (e.code === 'Delete' || e.code === 'Backspace')) removeSelected();
  else if (e.code === 'Escape') { selected = null; drawOverlay(); inspector(); }
  else if (!cmd && selected) {
    const step = { ArrowUp: ['z', 0.5], ArrowDown: ['z', -0.5], ArrowRight: ['x', 0.5], ArrowLeft: ['x', -0.5], PageUp: ['y', 0.5], PageDown: ['y', -0.5] }[e.code];
    if (!step) return;
    e.preventDefault();
    target()[step[0]] += step[1];
    placeSelected();
    commit();
  }
});
addEventListener('keyup', e => play?.keys.delete(KEYS[e.code]));
addEventListener('blur', () => play?.keys.clear());

const aimHud = new AimHud($('stage'));
const mouse = new Mouse(canvas, () => play, state => {
  $('grab').hidden = state !== 'free';
  if (state === 'captured') canvas.focus();
  if (state === 'drag') toast('Your browser won’t capture the mouse here, so drag to look around.');
});

const touch = TOUCH ? new Touch($('stage'), () => play) : null;

// ---------- Buttons ----------

for (const kind of KINDS) $('add').append(make('button', { type: 'button', textContent: KIND_NAMES[kind], onclick: () => addPiece(kind) }));
$('add-decor').append(...DECOR.map(d => make('option', { value: d, textContent: DECOR_NAMES[d] })));
$('add-decor').onchange = e => { addDecor(e.target.value); e.target.value = ''; };
$('undo').onclick = () => travel('undo', 'redo');
$('redo').onclick = () => travel('redo', 'undo');
$('fit').onclick = frameMap;
$('new').onclick = () => addMap({ id: newId(), name: 'New section', difficulty: 1, decor: [], exit: { x: 0, y: 0, z: 37 }, pieces: [{ kind: 'solid', x: 0, y: 0, z: 18, w: 36, l: 30, item: false }] });
$('play').onclick = () => startPlay([map], false);
$('race').onclick = randomRace;
$('full-match').onclick = () => startMatch();
$('grab').onclick = () => mouse.capture();
$('stop').onclick = () => (game?.online || TOUCH ? lobby.leave() : stopPlay());
$('back').onclick = stopPlay;
$('again').onclick = $('retry').onclick = () => startPlay(run);
$('mute').onclick = () => { muted = !muted; $('mute').textContent = muted ? 'Sound off' : 'Sound on'; };
for (const id of ['stats', 'storms', 'rivals', 'skill']) $(id).onchange = () => { if (play) startPlay(run); };
$('open-share').onclick = () => { $('text').value = maps.map(write).join('\n\n') + '\n'; $('share-note').textContent = ''; $('share').showModal(); };
$('close-share').onclick = () => $('share').close();
$('copy').onclick = async () => {
  try { await navigator.clipboard.writeText($('text').value); $('share-note').textContent = 'Copied.'; }
  catch { $('text').select(); $('share-note').textContent = 'Press Ctrl+C or Cmd+C to copy.'; }
};
$('import').onclick = () => {
  let incoming;
  try { incoming = parse($('text').value); } catch (e) { $('share-note').textContent = e.message; return; }
  if (!incoming.length) { $('share-note').textContent = 'There are no sections in that text.'; return; }
  let count = 0;
  for (const m of incoming) {
    const i = maps.findIndex(x => x.id === m.id);
    if (i >= 0 && write(maps[i]) === write(m)) continue;
    count++;
    if (i < 0) maps.push(m);
    else { const h = historyOf(maps[i]); h.undo.push(h.now); h.redo = []; h.now = write(m); maps[i] = m; }
    store.save(m.id, { text: write(m), deleted: false });
  }
  $('share').close();
  open(maps.find(m => m.id === map.id));
  toast(count ? `Loaded ${count} changed ${count === 1 ? 'section' : 'sections'}.` : 'Nothing had changed.');
};

// ---------- Start ----------

async function start(kept) {
  try {
    const [text] = await Promise.all([fetch('sections.txt').then(r => { if (!r.ok) throw new Error(`sections.txt: ${r.status}`); return r.text(); }),
      loadModels(p => { $('bar').value = p; })]);
    maps = parse(text);
    shipped = parse(text);
    originals = new Map(maps.map(m => [m.id, write(m)]));
    let docs = null, online = true;
    try { docs = await store.connect(); } catch (e) { console.error(e); online = false; }
    applySaved(docs || store.local.get());
    store.show(store.db ? 'All changes saved' : online ? 'Saved in this browser only' : 'Couldn’t load saved maps. Changes stay in this browser.');
    if (!maps.length) maps = parse(text);
  } catch (e) {
    console.error(e);
    $('loading').textContent = 'The editor couldn’t load. Refresh the page to try again.';
    return;
  }
  stage.wide(true);
  stage.resize();
  stage.clouds();
  new ResizeObserver(() => stage.resize()).observe(canvas.parentElement);
  open(maps.find(m => m.id === kept?.id) || maps.find(m => m.id === 'canyon_run') || maps[0]);
  $('loading').remove();
  document.body.classList.add('ready');
  lobby.loaded();
  let last = performance.now(), time = 0;
  stage.renderer.setAnimationLoop(now => {
    const dt = Math.min(0.1, (now - last) / 1000);
    last = now;
    const still = mouse.paused || game?.frame(dt); // waiting for a click, or a screen is up
    const covered = !$('front').hidden || !$('lobby').hidden;
    if (covered !== backdropOn) backdrop(covered);
    orbit.autoRotate = covered && !calm.matches; // the course turns slowly behind the front page and the lobby
    orbit.autoRotateSpeed = 0.5;
    if (!play && !game) overlay.visible = !covered;
    touch?.draw(play, !!game?.screen);
    if (play) { play.frame(still ? 0 : dt); aimHud.draw(play, stage.camera); }
    else if (!game) {
      time += dt;
      orbit.update();
      stage.light(orbit.target);
      for (const h of handles) {
        if (h.type !== 'piece' || drag?.hit) continue;
        const p = map.pieces[h.i];
        if (!p) continue;
        animateHazard(h.object, p.kind === 'hammer' ? hammerSwing(time, h.i + 1, p.w) : 0, dt);
        h.object.userData.dogs?.draw(dt);
        if (p.kind === 'sliding') h.object.position.x = -(p.x + (selected?.type === 'piece' && selected.i === h.i ? 0 : slideOffset(time, h.i + 1, p.w)));
      }
    }
    stage.renderer.render(stage.scene, stage.camera);
  });
  window.claude?.hot?.snapshot?.(() => ({ id: map.id }));
  window.editor = { get map() { return map; }, get play() { return play; }, get result() { return result; }, get selected() { return selected; }, get match() { return game; }, startMatch, stage,
    run: (ids, options) => startPlay(ids.map(id => maps.find(m => m.id === id)), true, options) }; // for tests
}
window.claude?.hot?.ready ? window.claude.hot.ready(start) : start(window.claude?.hot?.data);
