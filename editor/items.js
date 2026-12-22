// Pick-ups you can hold. Boxes give one at random, and left click uses it.
// To add one: write a class with use() (true if it was used), tick() and draw(dt, holding), and list it here.
// `uses` is how many times it works before it's gone. `about` is shown when you get it, and `weight` is how often
// boxes give it in first and in last place ([10, 10] if left out).
import { Bow } from './bow.js';
import { Pickup } from './pickups.js';
import { PICKUPS } from './rules-pickups.js';

export const ITEMS = {
  bow: { name: 'Bow and Arrow', about: 'Three sucker arrows. Each one knocks a runner back.', weight: [12, 12], uses: 3, make: play => new Bow(play), left: n => `${n} ${n === 1 ? 'arrow' : 'arrows'}` },
  ...Object.fromEntries(Object.entries(PICKUPS).map(([id, item]) => [id, { ...item, uses: 1, make: play => new Pickup(play, id) }])),
};
