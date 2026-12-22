// What computer rivals are like and what they choose: a copy of Rivals.cs. rivals.js does the running.
import { PICKUP } from './rules-pickups.js';

/**
 * reaction: seconds to notice something. pace: share of full speed on open ground. mistake: chance of getting a jump wrong.
 * judge: chance of timing a hammer or dog right. aim: degrees a shot can be off. aggression: chance of taking an opening to hit someone.
 * mercy: seconds they leave someone alone after anyone hits them. greed: chance of going out of the way for a box.
 */
export const SKILLS = {
  easy: { reaction: 0.55, pace: 0.86, mistake: 0.12, judge: 0.6, aim: 9, aggression: 0.25, mercy: 8, greed: 0.35 },
  normal: { reaction: 0.35, pace: 0.94, mistake: 0.07, judge: 0.8, aim: 5, aggression: 0.5, mercy: 5, greed: 0.55 },
  hard: { reaction: 0.2, pace: 1, mistake: 0.02, judge: 0.95, aim: 2.5, aggression: 0.8, mercy: 3, greed: 0.7 },
};

export const RESCUE_AFTER = 60; // seconds without getting any further

/**
 * Who to aim at, or -1. Each candidate is { distance, ahead, sinceHit, last } with sinceHit in seconds and last true for whoever
 * they aimed at before. Nobody is told which one is the player, and whoever was just hit or aimed at is left alone.
 */
export function pickTarget(skill, candidates, range, rng) {
  let best = -1, most = 0;
  candidates.forEach((c, i) => {
    const luck = rng.nextDouble() * 0.6;
    if (c.distance > range || c.sinceHit < skill.mercy) return;
    const score = 1 - c.distance / range + (c.ahead ? 0.25 : 0) - (c.last ? 0.5 : 0) + luck;
    if (score <= most) return;
    most = score;
    best = i;
  });
  return best;
}

/**
 * Is now a good time to use a pick-up that isn't a weapon? s is { health, ahead, behind, inFront, near, grounded, clear, falling, danger, held }:
 * metres to the nearest runner ahead and behind (Infinity for nobody), metres to someone right in front, how many are within
 * earshot, whether there's open ground ahead, whether they're falling with nowhere to land, whether something is about to
 * hurt them, and how many seconds they've had it. The longer they've had it, the less fussy they are.
 */
export function wantsItem(id, s) {
  const urge = Math.min(1, s.held / 20);
  switch (id) {
    case 'banana': return s.grounded && s.behind < 8 + 22 * urge;
    case 'swap': return s.grounded && s.ahead > 15 - 10 * urge && s.ahead < PICKUP.swap.range;
    case 'energy_drink': return s.grounded && s.clear;
    case 'giant_fist': return s.inFront < 4;
    case 'first_aid_kit': return s.health < 45 + 30 * urge;
    case 'shield_bubble': return s.danger || Math.min(s.ahead, s.behind) < 6 + 14 * urge;
    case 'smoke_bomb': return s.grounded && s.behind < 12 + 13 * urge;
    case 'balloons': return s.falling;
    case 'air_horn': return s.near >= (urge < 0.5 ? 2 : 1);
    default: return true;
  }
}

/** How far a shot is off, in degrees: small misses are likelier than big ones, and running targets are harder. */
export const aimError = (skill, targetSpeed, rng) => (rng.nextDouble() - rng.nextDouble()) * skill.aim * (0.6 + targetSpeed / 20);
