// Pick-ups you can hold. Boxes give one at random, and left click uses it.
// To add one: write a class with use() (true if it was used), tick() and draw(dt, holding), and list it here.
// `uses` is how many times it works before it's gone. `about` is shown when you get it, and `weight` is how often
// boxes give it in first and in last place ([10, 10] if left out). Weapons come from rules-weapons.js.
import { WEAPON_ITEMS } from './weapons.js';
import { Pickup } from './pickups.js';
import { PICKUPS } from './rules-pickups.js';

export const ITEMS = {
  ...WEAPON_ITEMS,
  ...Object.fromEntries(Object.entries(PICKUPS).map(([id, item]) => [id, { ...item, uses: 1, make: play => new Pickup(play, id) }])),
};
