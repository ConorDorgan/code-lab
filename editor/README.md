# Map editor

Build course sections in the browser, check they can be finished, and run them with the game's movement.

Run it locally with `node editor/serve.mjs`, then open http://localhost:4321.

| File | What it does |
| --- | --- |
| `rules.js` | Map format, "can it be finished" check, hazards and movement, copied from `core/Runtime` |
| `view.js` | Draws platforms, props and sky |
| `play.js` | Playtest: collisions, ledges, wall runs, the bow, hazards, checkpoints, camera |
| `app.js` | The editor itself and saving |
| `test.mjs` | `node editor/test.mjs`: movement and the finish check match the C# recordings, every map can be finished |
| `models/` | Made by `art/scripts/export_editor.py` |

`motor-recording.txt` and `reach-recording.txt` are written by the C# tests (`UPDATE_RECORDING=1 dotnet test tests`).

## Getting maps into the game

The game's maps are in `core/Runtime/Resources/sections.txt`. Edits made in the published editor are saved there,
not in this repo. To bring them over, press **Copy or load**, copy the text and replace the section lines in
`sections.txt`, then run `dotnet test tests`. If a new platform size is used, run `props.py platforms` to make its model.

Platform collisions in `play.js` are simple boxes. Unity's character controller will feel slightly different.
