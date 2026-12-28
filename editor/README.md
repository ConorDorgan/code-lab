# Map editor

Build course sections in the browser, check they can be finished, and run them with the game's movement.

Run it locally with `node editor/serve.mjs`, then open http://localhost:4321.

| File | What it does |
| --- | --- |
| `rules.js` | Map format, "can it be finished" check, hazards and movement, copied from `core/Runtime` |
| `view.js` | Draws platforms, props and sky |
| `play.js` | Playtest: collisions, ledges, wall runs, hazards, checkpoints |
| `app.js` | The editor itself and saving |
| `test.mjs` | `node editor/test.mjs`: movement and the finish check match the C# recordings, every map can be finished |
| `models/` | Made by `art/scripts/export_editor.py` |

`motor-recording.txt` and `reach-recording.txt` are written by the C# tests (`UPDATE_RECORDING=1 dotnet test tests`).

## Getting maps into the game

The game's maps are in `core/Runtime/Resources/sections.txt`. Edits made in the published editor are saved there,
not in this repo. To bring them over, press **Copy or load**, copy the text and replace the section lines in
`sections.txt`, then run `dotnet test tests`. If a new platform size is used, run `props.py platforms` to make its model.

Platform collisions in `play.js` are simple boxes. Unity's character controller will feel slightly different.

## How the playtest is split up

- `play.js`: the runner, the course and the camera. `play.hurt(amount, knockback)` is the only way to take health.
- `items.js`: every pick-up. One is held at a time in `play.item` and left click calls its `use()`. `play.give(id)` hands one over.
- `rules-weapons.js`: every weapon's numbers. To add one, add an entry there, in `Weapons.cs` and in `Items.cs`, plus an icon. `weapons.js` holds, fires and draws them.
- `play.shots.fire(owner, id, aimAt, { target })` works for anyone, so rivals can shoot too. Only something with `pull()` can be roped.
- `aim.js`: the camera, aiming down sights and what's under the crosshair. `aim-hud.js` draws the crosshair, scope and markers, and `mouse.js` captures the mouse.
- `opponents.js`: everyone else on the course. Anything in `play.opponents` can be aimed at and hit.
- `storm.js`: the storm and the random events. `editor.play.weather.trigger('Lightning')` in the console sets one off (names in
  `EVENT_KINDS`), and `editor.run(['canyon_run'], { storm: true, seed: 1, race: 6 })` runs chosen sections with a chosen seed.
- `goblin.js` and `rules-goblin.js`: the goblin who trips people up. He comes when `seed` says, and `goblins: false` in the `editor.run` options keeps him away. `node tools/playtest/goblin-races.mjs` counts his visits.
- `SYSTEMS` in `play.js`: things that run alongside the race and don't belong to a runner.
- `rules.js`: copies of the C# rules. Big new ones go in their own `rules-*.js` file.
- `dogs.js` and `rules-dogs.js`: the dog packs. `pickups.js` and `rules-pickups.js`: the other pick-ups and their effects.
- `play.everyone` is everything that can be hit, dogs included. `play.targets(from)` is what can be aimed at. `play.me` is the player in the same shape.
- `rules-rng.js`: the same random numbers as C# for the same seed.

## Phones

`touch.js` adds a stick, look-by-dragging and buttons when the device has no mouse. Add `?touch` to the address to try it on a computer.
`node tools/playtest/phone.cjs` plays it with real touches on two phone sizes (add `iphone` or `small` for one).

Phones draw less: `lighten.js` thins each model and joins its parts when it loads, platforms have fewer edges, shadows are drawn every other frame,
and `stage.adapt` in `view.js` lowers the sharpness if frames take too long. A model whose parts change colour or hide must stay out of `JOINED` in `view.js`.
`sound.js` plays through Web Audio, since `<audio>` elements stall an iPhone. Add new sounds to its list.
