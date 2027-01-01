// Plays the sounds. Everything is decoded once and played through one audio context, because on an iPhone starting an <audio>
// element holds up drawing, and its volume can't be changed.
export const SOUNDS = [
  'air_horn', 'air_jump', 'arrow_hit', 'balloon_pop', 'balloon_up', 'banana_slip', 'belly_slide', 'bow_draw', 'bow_shoot', 'checkpoint',
  'countdown', 'dive', 'dog_bark', 'dog_bite', 'drink', 'empty_click', 'fall', 'finish', 'footstep_1', 'footstep_2', 'freeze',
  'go', 'goblin_angry', 'goblin_appear', 'goblin_laugh', 'goblin_laugh_2', 'goblin_laugh_3', 'goblin_squeal', 'goblin_trip',
  'hammer_swing', 'heal', 'hurt', 'jump', 'land', 'ledge_grab', 'lightning_strike', 'meteor_fall', 'meteor_hit', 'pickup',
  'pistol_shot', 'platform_crumble', 'respawn', 'rope_pull', 'shield_break', 'shield_up', 'shove_hit', 'shove_whoosh', 'smoke',
  'sniper_shot', 'spear_hit', 'spear_throw', 'spear_wind', 'stumble', 'swap', 'thunder', 'upgrade_hover', 'upgrade_pick', 'wind',
];

const LATE = 0.25; // seconds: a sound that wasn't ready in time is dropped

export class Sounds {
  constructor() {
    Object.assign(this, { context: null, ready: {}, playing: {}, loops: {} });
    // Browsers only allow sound after a touch, click or key, and iPhones stop it again after a call or a trip to another app.
    for (const type of ['pointerdown', 'pointerup', 'touchend', 'click', 'keydown']) addEventListener(type, () => this.wake(), { capture: true, passive: true });
    document.addEventListener('visibilitychange', () => { if (document.hidden) this.context?.suspend().catch(() => {}); else this.wake(); });
  }

  wake() {
    const Context = globalThis.AudioContext || globalThis.webkitAudioContext;
    if (!Context) return;
    if (!this.context) {
      this.context = new Context();
      SOUNDS.forEach(name => this.load(name));
    }
    if (this.context.state !== 'running') this.context.resume().catch(() => {});
  }

  load(name) {
    return this.ready[name] ||= { buffer: null, wait: fetch(`sounds/${name}.wav`).then(r => { if (!r.ok) throw new Error(name); return r.arrayBuffer(); })
      .then(data => this.context.decodeAudioData(data)).then(buffer => { this.ready[name].buffer = buffer; }).catch(() => {}) };
  }

  start(buffer, volume, loop) {
    const { context } = this, source = context.createBufferSource(), gain = context.createGain();
    Object.assign(source, { buffer, loop });
    gain.gain.value = volume;
    source.connect(gain).connect(context.destination);
    source.start();
    return { source, gain };
  }

  /** Once, from the beginning. The same sound again cuts the last one off. */
  play(name, volume = 0.5) {
    if (this.context?.state !== 'running') return;
    const sound = this.load(name), asked = this.context.currentTime, go = () => {
      if (!sound.buffer || this.context.currentTime - asked > LATE) return;
      this.playing[name]?.source.stop();
      this.playing[name] = this.start(sound.buffer, volume, false);
    };
    if (sound.buffer) go(); else sound.wait.then(go);
  }

  /** Keeps going, such as wind, until the volume is 0. Called every frame. */
  loop(name, volume) {
    const on = this.loops[name];
    if (volume <= 0.01) { if (on) { on.source.stop(); delete this.loops[name]; } return; }
    if (on) { if (Math.abs(on.volume - volume) > 0.01) { on.volume = volume; on.gain.gain.setTargetAtTime(volume, this.context.currentTime, 0.05); } return; }
    if (this.context?.state !== 'running') return;
    const { buffer } = this.load(name);
    if (buffer) this.loops[name] = Object.assign(this.start(buffer, volume, true), { volume });
  }
}
