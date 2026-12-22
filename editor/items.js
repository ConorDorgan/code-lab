// Pick-ups you can hold. Boxes give one at random, and left click uses it.
// To add one: write a class with use() (true if it was used), tick() and draw(dt, holding), and list it here.
// `uses` is how many times it works before it's gone. Weapons come from rules-weapons.js.
import { WEAPON_ITEMS } from './weapons.js';

export const ITEMS = {
  ...WEAPON_ITEMS,
};
