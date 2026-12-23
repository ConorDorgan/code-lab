// Playing on a phone or tablet: a stick under the left thumb, drag anywhere else to look, and buttons on the right.
// Dragging from a button also turns the view, so you can look around while jumping or shooting.
import { WEAPONS } from './rules-weapons.js';

const query = new URLSearchParams(globalThis.location?.search);
/** Is this played by touch? ?touch and ?mouse decide it for testing. */
export const TOUCH = query.has('touch') || (!query.has('mouse') && matchMedia('(hover: none) and (pointer: coarse)').matches);
const TURN = 0.0062, REACH = 52, DEAD = 0.16; // radians a pixel, pixels to full speed, and the share of that which does nothing
const WORDS = [['Hold right click to lock on, left click to throw.', 'Tap Aim to lock on, then Use to throw.'], ['Left click to shoot, right click to aim.', 'Tap Use to shoot, Aim to aim.'], ['Left click to use.', 'Tap Use.'],
  ['Press Q to switch to it.', 'Tap Swap to switch to it.'], ['Press G to throw your hook', 'Tap Hook to throw your hook'], ['Press G to pull', 'Tap Hook to pull'], ['Press 1, 2 or 3, or click one.', 'Tap one.'], [' Q: ', ' Swap: ']];
/** Text that names keys and clicks, in words for this device. */
export const said = text => TOUCH ? WORDS.reduce((s, [from, to]) => s.replace(from, to), text) : text;

const HINT = 'Left thumb runs, drag on the right to look. Purple boxes hold weapons and tricks: Use fires them. Run along an orange wall and jump at it to wall run, then jump again to push off.';
const BUTTONS = [['jump', 'Jump'], ['use', 'Use'], ['aim', 'Aim'], ['shove', 'Shove'], ['dive', 'Dive'], ['swap', 'Swap'], ['hook', 'Hook']];

/** Fills the screen and turns it sideways, where the browser allows it (not on an iPhone). Call from a tap. */
export async function fillScreen() {
  if (!TOUCH) return;
  try { if (!document.fullscreenElement) await document.documentElement.requestFullscreen?.({ navigationUI: 'hide' }); await screen.orientation?.lock?.('landscape'); } catch { /* it plays without */ }
}

export class Touch {
  /** playing() gives the Play, or null. */
  constructor(stage, playing) {
    Object.assign(this, { playing, fingers: new Map(), awake: null });
    document.body.classList.add('touch');
    document.getElementById('hint').textContent = HINT;
    const make = (tag, props) => Object.assign(document.createElement(tag), props);
    this.pad = make('div', { id: 'touch' });
    this.stick = make('div', { className: 'stick' });
    this.knob = make('i');
    this.stick.append(this.knob);
    this.buttons = Object.fromEntries(BUTTONS.map(([id, text]) => [id, make('button', { type: 'button', className: `tap ${id}`, textContent: text, tabIndex: -1 })]));
    this.pad.append(this.stick, ...Object.values(this.buttons));
    stage.append(this.pad, make('div', { id: 'turn', textContent: 'Turn your phone sideways to play' }));
    const { pad } = this;
    pad.addEventListener('pointerdown', e => this.down(e));
    pad.addEventListener('pointermove', e => this.move(e));
    for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) pad.addEventListener(type, e => this.up(e));
    pad.addEventListener('touchstart', e => e.preventDefault(), { passive: false }); // no zooming, scrolling or pretend mouse
    document.addEventListener('contextmenu', e => { if (this.playing()) e.preventDefault(); });
    document.addEventListener('visibilitychange', () => { this.awake = null; if (document.hidden) this.letGo(); });
  }

  down(e) {
    const play = this.playing();
    if (!play) return;
    e.preventDefault();
    this.pad.setPointerCapture(e.pointerId);
    const button = e.target.closest('.tap'), id = button?.classList[1], box = this.pad.getBoundingClientRect(), x = e.clientX - box.left, y = e.clientY - box.top;
    const steering = [...this.fingers.values()].some(f => f.steers), steers = !button && x < box.width * 0.45 && !steering;
    this.fingers.set(e.pointerId, { id, steers, x: e.clientX, y: e.clientY, fromX: e.clientX, fromY: e.clientY });
    if (steers) { this.stick.style.left = `${x}px`; this.stick.style.top = `${y}px`; this.stick.classList.add('on'); }
    if (!id) return;
    button.classList.add('on');
    if (id === 'use') play.use();
    else if (id === 'swap') play.switchItem();
    else if (id === 'aim') play.aim.held = !play.aim.held;
    else { play.press(id); play.keys.add(id); }
  }

  move(e) {
    const f = this.fingers.get(e.pointerId), play = this.playing();
    if (!f || !play) return;
    if (f.steers) {
      const x = e.clientX - f.fromX, y = e.clientY - f.fromY, far = Math.hypot(x, y), pull = Math.min(1, far / REACH), k = far ? pull / far : 0;
      this.knob.style.translate = `${x * k * REACH}px ${y * k * REACH}px`;
      play.stick = pull < DEAD ? { x: 0, y: 0 } : { x: x * k, y: -y * k };
    } else play.aim.turn((e.clientX - f.x) * TURN, (e.clientY - f.y) * TURN);
    Object.assign(f, { x: e.clientX, y: e.clientY });
  }

  up(e) {
    const f = this.fingers.get(e.pointerId);
    if (!f) return;
    this.fingers.delete(e.pointerId);
    this.end(f);
  }

  end(f) {
    const play = this.playing();
    if (f.steers) { this.stick.classList.remove('on'); this.stick.style.left = this.stick.style.top = this.knob.style.translate = ''; if (play) play.stick = { x: 0, y: 0 }; }
    if (!f.id) return;
    this.buttons[f.id].classList.remove('on');
    play?.keys.delete(f.id);
  }

  letGo() {
    for (const f of this.fingers.values()) this.end(f);
    this.fingers.clear();
  }

  /** Every frame: shows only the buttons that do something, and keeps the screen on. */
  draw(play, screenUp) {
    if (screenUp && this.fingers.size) this.letGo();
    const item = play?.item, weapon = !!WEAPONS[item?.id], show = { use: !!item, aim: weapon || !!play?.aim.held, swap: !!play?.pocket?.length, hook: !!play?.motor.has('GrapplingHook') };
    if (play?.aim.held && !weapon && !play.aim.active) play.aim.held = false;
    for (const id in show) if (this.buttons[id].hidden === show[id]) this.buttons[id].hidden = !show[id];
    this.buttons.aim.classList.toggle('held', !!play?.aim.held);
    if (play && !this.awake && !document.hidden && navigator.wakeLock) this.awake = navigator.wakeLock.request('screen').catch(() => {});
  }
}
