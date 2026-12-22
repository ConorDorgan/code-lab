// Where the player is looking: turning, aiming down sights, the camera, and the point under the crosshair.
import { cover, middle, muzzle, sub, add, dot, size, touch, WEAPONS } from './rules-weapons.js';
import { bottomOf } from './rules.js';
import { at, THREE } from './view.js';

const TICK = 1 / 60, FOV = 60, BLEND = 0.16; // seconds to raise or lower the sights
const LIFT = 0.15;      // the camera looks this far above the runner, so the crosshair clears their head
const FAR = 250, AWAY = 10, SHOULDER = { away: 2.7, right: 0.85, up: 1.5 };
const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));
const mix = (a, b, k) => a + (b - a) * k;
const smooth = k => k * k * (3 - 2 * k);
export const viewOf = degrees => Math.tan(degrees * Math.PI / 360);

export class Aim {
  constructor(play) {
    Object.assign(this, { play, held: false, blend: 0, linger: 0, turned: { yaw: 0, pitch: 0 }, w: null });
    play.runner.traverse(o => { if (o.isBone && o.name === 'Chest') this.chest = o; });
  }

  /** Are the sights up, or on their way? */
  get active() { return this.wanted; }
  /** Are they up enough for an accurate shot? */
  get steady() { return this.wanted && this.blend > 0.7; }
  /** Share of normal running speed. */
  get speed() { return this.w ? mix(1, this.w.aimSpeed, this.blend) : 1; }
  get zoom() { return this.w ? this.w.zoom ** smooth(this.blend) : 1; }
  get scoped() { return !!this.w?.scope && this.blend > 0.8; }

  /** Puts the sights down at once, for when a screen comes up. */
  lower() { Object.assign(this, { held: false, wanted: false, blend: 0, linger: 0, w: null }); }

  turn(right, down) {
    const { look } = this.play;
    look.yaw += right / this.zoom;
    look.pitch = clamp(look.pitch + down / this.zoom, -0.6, 1.2);
  }

  tick() {
    const { play } = this, w = WEAPONS[play.item?.id];
    // Keep the sights up for a moment after the last shot, to see where it went.
    this.linger = w ? 0.5 : Math.max(0, this.linger - TICK);
    const want = this.held && this.linger > 0 && !play.falling && !play.done && play.motor.state === 'Normal' && !!(w || this.w);
    if (want && w) this.w = w;
    if (want !== !!this.wanted) this.settle(want);
    this.wanted = want;
    const before = this.blend;
    this.blend = clamp(before + (want ? 1 : -1) * TICK / BLEND, 0, 1);
    const moved = Math.abs(this.blend - before);
    play.look.yaw += this.turned.yaw * moved;
    play.look.pitch = clamp(play.look.pitch + this.turned.pitch * moved, -0.6, 1.2);
    if (!want && !this.blend) this.w = null;
  }

  /** The camera moves to one side when aiming, so turn it to keep the crosshair on the same thing. */
  settle(up) {
    this.turned = { yaw: 0, pitch: 0 };
    const { look } = this.play, point = this.point(), from = this.play.pos, goal = up ? 1 : 0, left = Math.abs(goal - this.blend);
    if (!left || Math.hypot(point.x - from.x, point.z - from.z) < 5) return;
    let { yaw, pitch } = look;
    for (let i = 0; i < 4; i++) {
      const to = sub(point, this.view({ yaw, pitch }, goal).eye);
      yaw += Math.atan2(Math.sin(Math.atan2(to.x, to.z) - yaw), Math.cos(Math.atan2(to.x, to.z) - yaw));
      pitch = LIFT - Math.atan2(to.y, Math.hypot(to.x, to.z));
    }
    if (Math.abs(yaw - look.yaw) < 0.6) this.turned = { yaw: (yaw - look.yaw) / left, pitch: (pitch - look.pitch) / left };
  }

  /** The camera's place and direction. */
  view(look = this.play.look, blend = this.blend, focus = this.play.focus) {
    const { play } = this, k = smooth(blend);
    focus ||= play.pos;
    const body = { x: mix(focus.x, play.pos.x, k), y: mix(focus.y, play.pos.y, k), z: mix(focus.z, play.pos.z, k) };
    const down = look.pitch - LIFT, s = Math.sin(look.yaw), c = Math.cos(look.yaw);
    const way = { x: s * Math.cos(down), y: -Math.sin(down), z: c * Math.cos(down) };
    const orbit = Math.max(look.pitch, -0.05); // stays above the ground when looking up
    const eye = { x: body.x - s * Math.cos(orbit) * AWAY, y: body.y + 1.2 + Math.sin(orbit) * AWAY, z: body.z - c * Math.cos(orbit) * AWAY };
    if (!k) return { eye, way };
    let near;
    if (this.w?.scope) near = muzzle(this.w, body);
    else {
      const head = { x: body.x, y: body.y + SHOULDER.up, z: body.z }, step = add({ x: c * SHOULDER.right, y: 0, z: -s * SHOULDER.right }, way, -SHOULDER.away);
      step.y = Math.max(step.y, 0.35 - SHOULDER.up);
      near = add(head, step, Math.max(0, block(play.platforms, head, step).t * 1.02 - 0.12));
    }
    return { eye: { x: mix(eye.x, near.x, k), y: mix(eye.y, near.y, k), z: mix(eye.z, near.z, k) }, way };
  }

  /** What's under the crosshair, looking past anything nearer the camera than the runner. */
  point() {
    const { play } = this, f = play.focus, jumped = f && size(sub(f, play.pos)) > 4; // the camera is still catching up, after a respawn for example
    const { eye, way } = this.view(play.look, this.blend, jumped ? play.pos : f), start = add(eye, way, Math.max(0, dot(sub(middle(play.pos), eye), way))), step = { x: way.x * FAR, y: way.y * FAR, z: way.z * FAR };
    let t = block(play.platforms, start, step).t;
    for (const r of play.targets(play.pos)) {
      const hit = r.open ? touch(start, step, middle(r), 0.55) : -1;
      if (hit >= 0 && hit < t) t = hit;
    }
    const point = add(start, step, t), from = muzzle(this.w || WEAPONS.pistol, play.pos);
    return size(sub(point, from)) < 1.5 ? add(from, step) : point;
  }

  draw(dt, camera) {
    const { play } = this, ease = 1 - Math.exp(-dt * 12), f = play.focus ||= { ...play.pos };
    for (const k of ['x', 'y', 'z']) f[k] = mix(f[k], play.pos[k], ease);
    const { eye, way } = this.view();
    camera.position.copy(at(eye));
    camera.lookAt(at(add(eye, way)));
    const fov = Math.atan(viewOf(FOV) / this.zoom) * 360 / Math.PI;
    if (Math.abs(camera.fov - fov) > 0.001) { camera.fov = fov; camera.updateProjectionMatrix(); }
    play.runner.visible = !this.scoped;
    this.lean(way);
  }

  /** Tilts the chest up or down to match the aim. */
  lean(way) {
    const q = this.chest.quaternion;
    if (this.leaning && q.equals(this.leaning)) q.copy(this.upright); // the animation didn't move it this frame
    this.upright = q.clone();
    q.multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), -Math.asin(way.y) * 0.8 * this.blend));
    this.leaning = q.clone();
  }
}

/** The first platform or wall in the way of a step: how far along (1 for none) and which. */
export function block(platforms, from, step) {
  let t = 1, platform = null;
  for (const p of platforms) {
    if (p.gone) continue;
    const k = cover(from, step, { x: p.x - p.w / 2, y: bottomOf(p), z: p.z - p.l / 2 }, { x: p.x + p.w / 2, y: p.y, z: p.z + p.l / 2 });
    if (k < t) { t = k; platform = p; }
  }
  return { t, platform };
}
