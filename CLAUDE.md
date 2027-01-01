# Rigger Run

Online 3D parkour foot race for friends. Read `docs/DESIGN.md` for what is decided, assumed and open,
and `docs/UNITY_SETUP.md` before any Unity work.

- `core/`: game rules as a Unity package. Plain C# 9, no `UnityEngine`. Keep it that way so tests run anywhere.
- `tests/`: run with `dotnet test tests` (.NET 8). Online play in Unity has its own: `dotnet test tests-online`.
- `art/scripts/`: Blender scripts that generate everything in `art/models` and `art/sounds`. Change the
  script and re-run it; don't hand-edit the output. See `art/README.md`.

- `workshop/`: models the owner has put in from the game's Models screen (not in git). When they say "do my models", follow `docs/WORKSHOP.md`.

The host decides everything that matters (shoves, items, scores, course seed). Clients only ask.
Every course section must pass `SectionValidator`, and each new platform size needs a model (`props.py platforms`).

- `core/Runtime/Resources/sections.txt`: every course section, and the only place they are kept. `SectionText` reads it.
- `editor/`: browser map editor and playtest. `rules.js` copies the C# movement, validator, hazards and map format;
  change both together, then run `UPDATE_RECORDING=1 dotnet test tests` and `node editor/test.mjs`. See `editor/README.md`.
- `tools/maps.py` generates `sections.txt`. `tools/playtest/rate.mjs` measures how hard each is, for its hidden rating, and `boxes.mjs` how many pick-ups are on the way. `tools/playtest/` drives the browser playtest: with `node editor/serve.mjs` running,
  `node bot.cjs 0 1` has a bot finish every map (`0 3`, `1 3`, `2 3` split the work), `node trace.cjs "Crystal Cavern"` shows where it falls.
  Set `PORT` for both to use another port, and `THREE_DIR` to a copy of the `three` 0.180.0 package.
