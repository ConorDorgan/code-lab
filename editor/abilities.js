// How the special upgrades look, for everyone in the race: the umbrella, the hook and its rope, and bounces.
// What they do is in rules-match.js, rules.js (Motor) and runner.js.
import { findHook, LAUNCH } from './rules-match.js';
import { at, THREE } from './view.js';

const UP = new THREE.Vector3(0, 1, 0);
const paint = (color, extra) => new THREE.MeshStandardMaterial({ color, roughness: 0.6, side: THREE.DoubleSide, ...extra });

function umbrella() {
  const g = new THREE.Group();
  for (let i = 0; i < 8; i++) g.add(new THREE.Mesh(new THREE.SphereGeometry(1, 4, 6, i * Math.PI / 4, Math.PI / 4, 0, 1.25), paint(i % 2 ? '#ff7ac0' : '#fff4e0')));
  g.children.forEach(m => { m.scale.y = 0.6; m.position.y = 1.35; m.castShadow = true; });
  const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.03, 0.03, 1.3, 8), paint('#c98b55'));
  pole.position.y = 1.3;
  g.add(pole);
  return g;
}

function hook() {
  const g = new THREE.Group(), rope = new THREE.Mesh(new THREE.CylinderGeometry(0.035, 0.035, 1, 6), paint('#c98b55')), claw = new THREE.Mesh(new THREE.TorusGeometry(0.2, 0.06, 8, 12, 4.2), paint('#c9d2dc'));
  g.add(rope, claw);
  return Object.assign(g, { rope, claw });
}

export class Abilities {
  constructor(play) {
    Object.assign(this, { play, worn: new Map(), looked: 0, spot: null });
    // Shows the player where the hook would go.
    this.marker = new THREE.Mesh(new THREE.TorusGeometry(0.45, 0.1, 8, 24), new THREE.MeshBasicMaterial({ color: '#ffc93c' }));
    this.marker.visible = false;
    play.group.add(this.marker);
  }

  wear(r) {
    if (!this.worn.has(r)) {
      const set = { umbrella: umbrella(), hook: hook() };
      this.play.group.add(set.umbrella, set.hook);
      this.worn.set(r, set);
    }
    return this.worn.get(r);
  }

  /** Someone landed on their Trampoline Butt. */
  bounced(r) {
    const ring = new THREE.Mesh(new THREE.TorusGeometry(1, 0.06, 8, 40), new THREE.MeshBasicMaterial({ color: '#3fa7f5', transparent: true }));
    ring.rotation.x = Math.PI / 2;
    ring.position.copy(at(r, 0.15));
    this.play.pickups.show(ring, 0.45, (m, t) => { m.scale.set(0.5 + t * LAUNCH.radius, 0.5 + t * LAUNCH.radius, 1); m.material.opacity = 1 - t; });
  }

  draw(dt) {
    const { play } = this;
    for (const r of play.racers) {
      const { motor } = r;
      if (!motor || !(motor.gliding || r.hook || this.worn.has(r))) continue;
      const w = this.wear(r), here = at(r, 1);
      w.umbrella.visible = motor.gliding && !r.falling;
      w.umbrella.position.copy(at(r, 0.6));
      w.umbrella.rotation.set(0.12, play.time * 0.8, 0);
      w.hook.visible = !!r.hook;
      if (!r.hook) continue;
      const end = at(r.hookSpot(), 0.6), way = end.clone().sub(here);
      w.hook.rope.position.copy(here).lerp(end, 0.5);
      w.hook.rope.scale.y = way.length();
      w.hook.rope.quaternion.setFromUnitVectors(UP, way.normalize());
      w.hook.claw.position.copy(end);
    }
    this.mark(dt);
  }

  mark(dt) {
    const { play, marker } = this, ready = play.motor.has('GrapplingHook') && !play.hookBack && !play.hook && !play.falling && !play.done;
    this.looked -= dt;
    if (!ready) this.spot = null;
    else if (this.looked <= 0) { this.looked = 0.1; this.spot = findHook(play.pos, play.hookWay(), play.platforms, (a, b) => play.clear(a, b)); }
    marker.visible = !!this.spot;
    if (!this.spot) return;
    marker.position.copy(at(this.spot, 0.6));
    marker.lookAt(play.stage.camera.position);
    marker.scale.setScalar(1 + Math.sin(play.time * 6) * 0.12);
  }
}
