// What's drawn over the playtest for aiming: crosshair, scope, hit marker and lock-on marker.
import { middle } from './rules-weapons.js';
import { viewOf } from './aim.js';
import { at } from './view.js';

const make = (parent, className, count = 0) => {
  const e = document.createElement('div');
  e.className = className;
  e.hidden = true;
  for (let i = 0; i < count; i++) e.append(document.createElement('i'));
  parent.append(e);
  return e;
};

export class AimHud {
  constructor(parent) {
    this.parent = parent;
    this.scope = make(parent, 'scope');
    this.cross = make(parent, 'cross', 5);
    this.lock = make(parent, 'lock', 4);
    this.mark = make(parent, 'mark', 2);
    this.mark.hidden = false;
  }

  draw(play, camera) {
    const { aim } = play, w = aim.w || play.gear[play.item?.id]?.w, high = this.parent.clientHeight, wide = this.parent.clientWidth;
    this.scope.hidden = !aim.scoped;
    this.parent.classList.toggle('scoped', aim.scoped);
    this.cross.hidden = aim.scoped || play.done || !!play.falling;
    // The gap shows how far off a shot can go.
    const spread = w ? w.hipSpread + (w.aimedSpread - w.hipSpread) * aim.blend : 0;
    this.cross.classList.toggle('dot', !w);
    const gap = `${(viewOf(spread * 2) / viewOf(camera.fov) * high / 2 + (w ? 9 - 5 * aim.blend : 0)).toFixed(1)}px`;
    if (gap !== this.gap) this.cross.style.setProperty('--gap', this.gap = gap);
    const target = w?.lockDegrees && play.gear[w.id].lock;
    this.lock.hidden = !target;
    if (!target) return;
    const p = at(middle(target)), far = p.distanceTo(camera.position), box = Math.max(34, 2 / (far * viewOf(camera.fov)) * high / 2);
    p.project(camera);
    Object.assign(this.lock.style, { left: `${(p.x + 1) / 2 * wide}px`, top: `${(1 - p.y) / 2 * high}px`, width: `${box}px`, height: `${box}px` });
  }

  hit(finished) {
    this.mark.classList.toggle('big', finished);
    this.mark.getAnimations().forEach(a => a.cancel());
    this.mark.animate([{ opacity: 1, scale: 1.3 }, { opacity: 1, scale: 1, offset: 0.3 }, { opacity: 0, scale: 1 }], finished ? 600 : 300);
  }
}
