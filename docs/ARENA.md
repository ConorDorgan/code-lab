# The arena

A second mode next to the obstacle courses: short party shooters with bots, in small maps built for sliding, hopping and wall running.
First person by default; `V` switches to third person and back.

| Part | Rules (no Unity, `Race/Arena/`) | Drawing and sound (`Scripts/Arena/`) | Also |
|---|---|---|---|
| Guns | `Guns/` | `Guns/` | `art/scripts/guns.py`, `Assets/models/guns`, gun sounds |
| Maps | `Maps/` | `Maps/` | `art/scripts/arena.py`, `Assets/models/arena`, shaders for the maps |
| Match | `Match/` | `Match/` | modes, bots, camera, HUD, menus, `Game.cs` |

`Race/Arena/Contract.cs` is what they agree on.

## Decided

- Everyone has 100 health. A fight should last about 0.5 to 1.2 seconds for ordinary guns, because everyone moves fast.
- Movement is the courses' own (`RunnerBody`, `Mover`): sliding, hops, wall runs, ledges. Bots are `RunnerBody`s given `Orders`, so they
  move by the same rules as the player.
- The rules in `core/` and `WeaponCatalog` stay as they are. Arena guns are in `GunCatalog`.
- Recoil is a pattern to learn, added to the view and settling by itself. It's never written into where the player looks.
- Shots go from the eye to what's under the crosshair, then from the barrel, so cover in front of the gun still blocks.
- Maps are boxes along the axes. No slopes: steps up to 0.3 m are walked, ledges up to 2.2 m or so are grabbed (`LedgeRules`).
- Playing against friends online isn't part of this yet.
