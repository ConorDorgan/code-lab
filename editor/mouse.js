// The mouse while playing. It's captured, so moving it always turns the view: left button uses, right button aims.
// Where the browser won't capture it, dragging turns the view instead.
import { TOUCH } from './touch.js';

const TURN = 0.0022, DRAG = 0.0055, SETTLE = 100, RETRY = 1300; // browsers refuse to capture again for about a second after Esc

export class Mouse {
  /** playing() gives the Play, or null. changed(state) hears 'asking', 'captured', 'free' (click to carry on) or 'drag'. */
  constructor(canvas, playing, changed) {
    Object.assign(this, { canvas, playing, changed, state: 'off', worked: false, lostAt: -Infinity, grip: null });
    const on = (type, run) => document.addEventListener(type, e => { if (this.playing()) run(e); });
    on('pointerlockchange', () => this.captured ? this.got() : this.lost());
    on('pointerlockerror', () => this.refused());
    on('mousedown', e => this.down(e));
    on('mousemove', e => this.move(e));
    on('mouseup', e => this.up(e));
    on('contextmenu', e => { if (e.target.closest('#stage')) e.preventDefault(); });
    addEventListener('blur', () => { this.letGo(); if (this.captured) document.exitPointerLock(); });
  }

  get captured() { return document.pointerLockElement === this.canvas; }
  /** The race waits while the mouse is free, unless dragging is all there is. */
  get paused() { return this.state === 'asking' || this.state === 'free'; }

  set(state) { this.state = state; this.changed(state); }

  /** Call from a click or key press, since browsers only allow it then. */
  capture() {
    if (TOUCH) return this.set('touch'); // nothing to capture, and nothing waits for it
    if (this.captured) return this.set('captured');
    clearTimeout(this.timer);
    this.set('asking');
    if (!this.canvas.requestPointerLock) return this.refused();
    this.canvas.requestPointerLock()?.catch?.(() => {}); // pointerlockerror says the same
    this.timer = setTimeout(() => this.refused(), RETRY);
  }

  /** Hands the mouse back so buttons can be clicked. `carryOn` keeps the race running. */
  release(carryOn) {
    clearTimeout(this.timer);
    this.letGo();
    this.set(carryOn ? 'done' : 'off');
    if (this.captured) document.exitPointerLock();
  }

  got() {
    clearTimeout(this.timer);
    this.worked = true;
    this.gotAt = performance.now();
    if (this.state === 'done') document.exitPointerLock();
    else this.set('captured');
  }

  lost() {
    this.lostAt = performance.now();
    this.letGo();
    if (this.state === 'captured') this.set('free');
  }

  refused() {
    if (this.state !== 'asking') return;
    clearTimeout(this.timer);
    if (!this.worked) return this.set('drag');
    this.set('free');
    const wait = RETRY - (performance.now() - this.lostAt);
    if (wait > 0) this.timer = setTimeout(() => { if (this.playing() && this.state === 'free') this.capture(); }, wait);
  }

  /** Esc hands the mouse back first. Returns true if it's already free, so Esc should leave the playtest. */
  escape() {
    if (this.captured) { document.exitPointerLock(); return false; }
    return performance.now() - this.lostAt > 200; // some browsers send the key as well as releasing the mouse
  }

  letGo() {
    this.grip = null;
    const play = this.playing();
    if (play) { play.aim.held = false; play.keys.clear(); }
  }

  down(e) {
    if (!this.captured && e.target !== this.canvas) return;
    if (this.state === 'free') return this.capture();
    const play = this.playing();
    if (e.button === 2) play.aim.held = true;
    if (this.captured) { if (e.button === 0 && this.state === 'captured') play.use(); return; }
    if (this.state !== 'drag') return;
    this.canvas.focus();
    if (e.button === 0 && play.aim.held) play.use();
    else this.grip = { button: e.button, far: 0 };
  }

  move(e) {
    const { aim } = this.playing(), x = e.movementX, y = e.movementY;
    if (this.captured) {
      // Browsers can jump now and then, mostly just after capturing it.
      if (performance.now() - this.gotAt > SETTLE && Math.abs(x) + Math.abs(y) < 600) aim.turn(x * TURN, y * TURN);
      return;
    }
    if (!this.grip || this.state !== 'drag') return;
    if (!e.buttons) { this.grip = null; aim.held = false; return; } // let go outside the page
    this.grip.far += Math.abs(x) + Math.abs(y);
    aim.turn(x * DRAG, y * DRAG);
  }

  up(e) {
    const play = this.playing();
    if (e.button === 2) play.aim.held = false;
    if (this.grip?.button !== e.button) return;
    if (e.button === 0 && this.grip.far < 5) play.use();
    this.grip = null;
  }
}
