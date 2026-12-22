// Runs the real playtest without a browser or drawing: the same Play, models included. Set THREE_DIR as for the others.
import { readFileSync } from 'node:fs';
import { registerHooks } from 'node:module';
import { pathToFileURL } from 'node:url';

const three = process.env.THREE_DIR || new URL('./node_modules/three', import.meta.url).pathname, editor = new URL('../../editor/', import.meta.url);
registerHooks({
  resolve(id, context, next) {
    if (id === 'three') return next(pathToFileURL(`${three}/build/three.module.js`).href, context);
    if (id.startsWith('three/addons/')) return next(pathToFileURL(`${three}/examples/jsm/${id.slice(13)}`).href, context);
    return next(id, context);
  },
  load(url, context, next) { return url.startsWith(editor.href) && url.endsWith('.js') ? next(url, { ...context, format: 'module' }) : next(url, context); },
});

// Just enough of a page.
const nothing = () => {}, pen = new Proxy({}, { get: () => nothing, set: () => true });
globalThis.self = globalThis;
globalThis.ProgressEvent ||= class { constructor(type, o) { Object.assign(this, { type }, o); } };
globalThis.matchMedia = () => ({ matches: false });
globalThis.document = { createElement: () => ({ getContext: () => pen, style: {}, append: nothing }), createElementNS: () => ({ style: {} }), addEventListener: nothing };
globalThis.Request = class { constructor(url) { this.url = url; } };
globalThis.fetch = async ({ url }) => {
  try { return new Response(readFileSync(new URL(url, editor))); } catch { return new Response('', { status: 404 }); }
};

const view = await import(new URL('view.js', editor)), { THREE } = view;
await view.loadModels(nothing);
export const { Play } = await import(new URL('play.js', editor));
export const rules = await import(new URL('rules.js', editor));
export { THREE };
export const load = name => import(new URL(name, editor));
export const maps = rules.parse(readFileSync(new URL('../../core/Runtime/Resources/sections.txt', import.meta.url), 'utf8'));

/** What a Play draws into. */
export function stage() {
  const scene = new THREE.Scene(), camera = new THREE.PerspectiveCamera(60, 1.6, 0.1, 1600);
  scene.background = new THREE.Color('#9fd8ff');
  scene.fog = new THREE.Fog('#9fd8ff', 130, 380);
  scene.add(new THREE.HemisphereLight('#fff', '#888', 2));
  return { scene, camera, light: nothing };
}
/** Hooks that write down what they're told in `said`: { note: [...], sound: [...] }. */
export function hooks(said = {}) {
  return new Proxy({}, { get: (_, name) => (...args) => { (said[name] ||= []).push(args); } });
}
