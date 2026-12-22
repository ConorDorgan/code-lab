// The bow: hangs it on the runner's hand, fires arrows and moves them.
import { aimBow, arrowHits, bottomOf, BOW } from './rules.js';
import { at, model, THREE } from './view.js';

const TICK = 1 / 60;

export class Bow {
  constructor(play) {
    this.play = play;
    this.arrows = [];
    this.reload = 0;
    this.hang(play.animations);
  }

  hang(clips) {
    const { play } = this;
    // Only the upper body shoots, so the legs keep running.
    const clip = clips.find(c => c.name === 'BowShoot').clone();
    clip.tracks = clip.tracks.filter(t => /^(Spine|Chest|Head|UpperArm|LowerArm|Hand)/.test(t.name));
    this.clip = play.mixer.clipAction(clip).setLoop(THREE.LoopOnce).setEffectiveWeight(1000);
    // Pose the aim, then hang the bow on the left hand so it's upright and points forwards in that pose.
    this.clip.play();
    play.mixer.setTime(clip.duration * 0.4);
    play.runner.updateMatrixWorld(true);
    let hand;
    play.runner.traverse(o => { if (o.isBone && /^HandL$|^Hand\.L$|^Hand_L$/.test(o.name)) hand = o; });
    this.mesh = model('bow');
    const grip = new THREE.Vector3(0, 0.09, 0).applyMatrix4(hand.matrixWorld);
    this.mesh.position.copy(grip);
    play.group.add(this.mesh);
    this.mesh.updateMatrixWorld(true);
    hand.attach(this.mesh);
    this.mesh.visible = false;
    play.mixer.stopAllAction();
  }

  /** Returns true if an arrow was fired. */
  use() {
    const { play } = this, { pos, look, motor } = play;
    if (this.reload > 0) return false;
    this.reload = BOW.cooldown;
    const up = 0.3 - look.pitch + 0.05; // the usual camera angle shoots level
    const from = { x: pos.x, y: pos.y + BOW.shootHeight, z: pos.z };
    const v = aimBow(from, { x: Math.sin(look.yaw) * Math.cos(up), y: Math.sin(up), z: Math.cos(look.yaw) * Math.cos(up) }, play.opponents.filter(o => o.open));
    const mesh = model('arrow');
    play.group.add(mesh);
    this.arrows.push({ from, v, t: 0, at: from, mesh });
    motor.facing = { x: Math.sin(look.yaw), z: Math.cos(look.yaw) };
    this.clip.reset().play().time = this.clip.getClip().duration * 0.35;
    play.hooks.sound('bow_shoot');
    return true;
  }

  tick() {
    const { play } = this;
    this.reload = Math.max(0, this.reload - TICK);
    for (const a of this.arrows) {
      a.t += TICK;
      if (a.stuck) { if (a.stuck.gone || a.t > 6) a.over = true; else a.mesh.position.x = a.stickX - (a.stuck.x - a.stuck.homeX); continue; }
      const { from, v, t } = a, next = { x: from.x + v.x * t, y: from.y + v.y * t - BOW.gravity * t * t / 2, z: from.z + v.z * t };
      a.mesh.position.copy(at(next));
      a.mesh.lookAt(at({ x: next.x + v.x, y: next.y + v.y - BOW.gravity * t, z: next.z + v.z }).applyMatrix4(play.group.matrixWorld));
      const target = play.opponents.find(o => o.open && arrowHits(a.at, next, o));
      a.at = next;
      if (target) { target.hit(push(v), BOW.damage); a.over = true; play.hooks.sound('arrow_hit'); continue; }
      const p = play.platforms.find(p => !p.gone && next.y < p.y && next.y > bottomOf(p) && Math.abs(next.x - p.x) < p.w / 2 && Math.abs(next.z - p.z) < p.l / 2);
      if (p) { a.stuck = p; a.stickX = a.mesh.position.x + (p.x - p.homeX); a.t = 0; play.hooks.sound('arrow_hit'); }
      else if (t > BOW.flightTime) a.over = true;
    }
    this.arrows = this.arrows.filter(a => { if (a.over) a.mesh.removeFromParent(); return !a.over; });
  }

  draw(dt, holding) { this.mesh.visible = holding || this.clip.isRunning(); }
}

const push = v => {
  const speed = Math.hypot(v.x, v.z) || 1;
  return { x: v.x / speed * BOW.force, y: BOW.force * BOW.upward, z: v.z / speed * BOW.force };
};
