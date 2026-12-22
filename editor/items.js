// Pick-ups you can hold. Boxes give one at random, and left click uses it.
// To add one: write a class with use() (true if it was used), tick() and draw(dt, holding), and list it here.
// `uses` is how many times it works before it's gone.
import { Bow } from './bow.js';

export const ITEMS = {
  bow: { name: 'Bow and Arrow', uses: 3, make: play => new Bow(play), left: n => `${n} ${n === 1 ? 'arrow' : 'arrows'}` },
};
