// The dog packs: ticks each platform's dogs, lets them bite, and draws them.
import { dogCount, DogPack, DOGS } from './rules-dogs.js';
import { Rng } from './rules-rng.js';
import { at, dogModel, THREE } from './view.js';

const TICK = 1 / 60;
const CLIPS = { Idle: 'Idle', Bark: 'Bark', Chase: 'Run', Crouch: 'Lunge', Lunge: 'Lunge', Recover: 'Idle', GoHome: 'Run', Scared: 'Scared' };

/** Draws one dog. Uses models/dog.glb, or a plain one made of boxes if there isn't one. */
class DogMesh {
  constructor(d) {
    const gltf = dogModel();
    this.dog = d;
    this.mesh = new THREE.Group();
    this.time = d.reaction * 10; // so they don't all move together
    if (gltf) {
      this.mesh.add(gltf.scene);
      this.mixer = new THREE.AnimationMixer(gltf.scene);
      this.clips = Object.fromEntries(gltf.animations.map(c => [c.name, this.mixer.clipAction(c)]));
      const lunge = this.clips.Lunge;
      if (lunge) { lunge.setLoop(THREE.LoopOnce); lunge.clampWhenFinished = true; lunge.timeScale = lunge.getClip().duration / (DOGS.crouchTime + DOGS.lungeTime); }
    } else this.boxes = boxDog(this.mesh);
    this.mesh.traverse(o => { o.raycast = () => {}; });
    this.mesh.rotation.y = Math.atan2(-d.fx, d.fz);
  }

  draw(dt) {
    const { dog: d, mesh } = this, speed = Math.hypot(d.vx, d.vz), turn = Math.atan2(-d.fx, d.fz) - mesh.rotation.y;
    mesh.position.copy(at(d));
    mesh.rotation.y += Math.atan2(Math.sin(turn), Math.cos(turn)) * Math.min(1, dt * 14);
    // Ducking down is the warning that a lunge is coming.
    mesh.scale.y += ((d.state === 'Crouch' ? 0.72 : 1) - mesh.scale.y) * Math.min(1, dt * 25);
    if (this.mixer) {
      let name = CLIPS[d.state];
      if (name === 'Idle' && speed > 1.5) name = 'Run';
      if (!this.clips[name]) name = 'Idle';
      if (name !== this.playing) {
        const next = this.clips[name]?.reset().play();
        if (next && this.playing) next.crossFadeFrom(this.clips[this.playing], 0.1, false);
        else if (next) next.time = this.time % next.getClip().duration;
        this.playing = name;
      }
      if (this.clips.Run) this.clips.Run.timeScale = Math.max(0.5, speed / DOGS.runSpeed);
      this.mixer.update(dt);
      return;
    }
    const { legs, head, tail } = this.boxes;
    this.time += dt * (speed > 0.5 ? 2 + speed * 1.6 : 3);
    const swing = Math.min(0.8, speed * 0.12) * Math.sin(this.time);
    legs.forEach((leg, i) => { leg.rotation.x = d.state === 'Lunge' ? (i < 2 ? -1 : 1) : i % 3 ? swing : -swing; });
    head.rotation.x = d.state === 'Bark' ? Math.sin(this.time * 6) * 0.3 : d.state === 'Scared' ? 0.5 : 0;
    tail.rotation.y = d.state === 'Idle' ? Math.sin(this.time * 2) * 0.5 : 0;
  }

  dispose() { this.mixer?.stopAllAction(); }
}

const shapes = {}, paints = {};
function boxDog(group) {
  const box = (parent, color, w, h, l, x, y, z) => {
    const mesh = new THREE.Mesh(shapes[[w, h, l]] ||= new THREE.BoxGeometry(w, h, l), paints[color] ||= new THREE.MeshStandardMaterial({ color, roughness: 0.8 }));
    mesh.position.set(x, y, z);
    mesh.castShadow = true;
    parent.add(mesh);
    return mesh;
  };
  const joint = (x, y, z) => { const j = new THREE.Group(); j.position.set(x, y, z); group.add(j); return j; };
  box(group, '#a8693a', 0.3, 0.28, 0.66, 0, 0.42, 0);
  const head = joint(0, 0.56, 0.36), tail = joint(0, 0.52, -0.32);
  box(head, '#a8693a', 0.28, 0.26, 0.26, 0, 0.06, 0.06);
  box(head, '#fff4e0', 0.16, 0.12, 0.2, 0, 0, 0.26);
  for (const s of [1, -1]) box(head, '#5b3820', 0.08, 0.16, 0.1, s * 0.15, 0.12, 0);
  box(tail, '#5b3820', 0.07, 0.07, 0.28, 0, 0.08, -0.1);
  const legs = [[1, 1], [-1, 1], [1, -1], [-1, -1]].map(([x, z]) => {
    const leg = joint(x * 0.1, 0.3, z * 0.24);
    box(leg, '#8a522b', 0.09, 0.3, 0.1, 0, -0.15, 0);
    return leg;
  });
  return { legs, head, tail };
}

/** Dogs standing around, for the editor. Positions are relative to the platform. */
export class IdleDogs {
  constructor(p, seed) {
    this.group = new THREE.Group();
    this.dogs = new DogPack({ ...p, x: 0, y: 0, z: 0 }, new Rng(seed)).dogs.map(d => new DogMesh(d));
    this.dogs.forEach(d => this.group.add(d.mesh));
  }
  draw(dt) { this.dogs.forEach(d => d.draw(dt)); }
}

export const dogNote = p => `${dogCount(p.w, p.l)} dogs. More fit on a bigger platform. They chase anyone on it and never leave it.`;

/** Every pack on the course. */
export class Dogs {
  constructor(play) {
    this.play = play;
    this.quiet = 0;
    this.packs = play.platforms.filter(p => p.kind === 'dogs').map(platform => {
      const pack = new DogPack(platform, new Rng(platform.phase));
      const meshes = pack.dogs.map(d => new DogMesh(d));
      meshes.forEach(m => play.group.add(m.mesh));
      return { platform, pack, meshes };
    });
    // What weapons see (play.targets). A hit sends the dog running, and it can't be hit again until it's back.
    this.targets = this.packs.flatMap(({ pack }) => pack.dogs.map(d => ({
      dog: d,
      get x() { return d.x; }, get y() { return d.y; }, get z() { return d.z; },
      get open() { return d.state !== 'Scared'; },
      hit: knockback => pack.scare(d, knockback),
    })));
  }

  tick() {
    const { play } = this;
    this.quiet = Math.max(0, this.quiet - TICK);
    if (!this.packs.length) return;
    // The runner, and everyone else who can be hit just now.
    const runners = play.opponents.filter(o => o.open !== false).map(o => ({ id: o, x: o.x, y: o.y, z: o.z }));
    if (!play.falling && !play.done) runners.unshift({ id: play, ...play.pos });
    for (const { pack } of this.packs) {
      const calm = pack.dogs.map(d => d.state !== 'Bark');
      for (const bite of pack.tick(TICK, runners)) {
        if (bite.id !== play) { bite.id.hit(bite.knockback, bite.damage); continue; }
        play.hooks.sound('dog_bite');
        play.hooks.sound('hurt');
        play.hurt(bite.damage, bite.knockback);
      }
      if (this.quiet || !pack.dogs.some((d, i) => calm[i] && d.state === 'Bark' && Math.hypot(d.x - play.pos.x, d.z - play.pos.z) < 40)) continue;
      play.hooks.sound('dog_bark');
      this.quiet = 0.5;
    }
  }

  draw(dt) {
    for (const { platform: p, meshes } of this.packs) {
      const near = Math.abs(p.z - this.play.pos.z) - p.l / 2 < 110;
      for (const m of meshes) if (m.mesh.visible = near) m.draw(dt);
    }
  }

  dispose() { this.packs.forEach(p => p.meshes.forEach(m => m.dispose())); }
}
