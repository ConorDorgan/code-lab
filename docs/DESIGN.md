# Game design

A 3D, low-poly, silly foot race for 2–8 friends online. Working title only.

## Decided

- **Race:** everyone runs a parkour course at once. First to the finish wins the race.
- **Upgrades:** after each race every player is offered 3 random upgrades and keeps 1. The further back you finished, the better your odds of a rare one.
- **Moves:** everyone can run, jump, shove, dive and grab ledges. The dive gains distance but ends in a belly slide you can't steer, and diving repeatedly is slower than running. Ledge grabs rescue near misses, and a shove knocks you off.
- **Interference:** everyone has a short-range shove on a cooldown. Single-use pick-ups on the course add bigger sabotage.
- **Joining:** one player hosts and shares a join code, through Unity's Relay service. If the host leaves, the match ends.
- **Engine:** Unity, as a download.
- **Look:** Super Battle Golf is the minimum standard, characters included. The current character style is approved.
- **Budget:** free. Models are made with Blender scripts in this repo.

## Assumed, not yet confirmed

- A match is 6 races of 1–2 minutes. The last race is worth double.
- Upgrades stack during a match and reset for the next one.
- Courses are 5 handmade sections shuffled together, harder as the match goes on. They're made in the [map editor](../editor/README.md).
- Every section can be finished with no upgrades.
- Falling respawns you at the last checkpoint after about 2.5 seconds.
- You can't be shoved for 1.5 seconds after a hit or 2 seconds after respawning.
- Players pass through each other unless someone shoves.
- Runners who don't finish score 1 point and rank by how far they got.

## Still open

- Whether wall jumping should be a rare upgrade.
- When a race ends after the first finisher (suggested: 30 seconds later).
- Camera, controls and gamepad support.
- The game's name.

## Networking plan

- The host runs `Match` and `ShoveRules`, picks the course seed, and decides pick-ups and scores.
- Each player moves their own runner with `RunnerMotor`, so movement feels instant. This trusts players not to cheat,
  which is fine among friends.
- Everyone builds the course locally from the seed, so the layout never needs sending.
- Send positions about 20 times a second and smooth between them. This keeps Relay traffic low.

Relay's free allowance was last listed as 50 average monthly players and 3 GiB of traffic per average player, up to 150 GiB.
It isn't clear how much traffic a small group gets free, since averages for a few hours of play are well below 1.
Before relying on it, check [Unity's pricing](https://unity.com/products/gaming-services/pricing) and measure real traffic.
