# Foot race game

Online 3D parkour foot race for friends. Read `docs/DESIGN.md` for what is decided, assumed and open,
and `docs/UNITY_SETUP.md` before any Unity work.

- `core/`: game rules as a Unity package. Plain C# 9, no `UnityEngine`. Keep it that way so tests run anywhere.
- `tests/`: run with `dotnet test tests` (.NET 8).
- `art/scripts/`: Blender scripts that generate everything in `art/models` and `art/sounds`. Change the
  script and re-run it; don't hand-edit the output. See `art/README.md`.

The host decides everything that matters (shoves, items, scores, course seed). Clients only ask.
Every course section must pass `SectionValidator`, and each new platform size needs a model (`props.py platforms`).

- `core/Runtime/Resources/sections.txt`: every course section, and the only place they are kept. `SectionText` reads it.
- `editor/`: browser map editor and playtest. `rules.js` copies the C# movement, validator, hazards and map format;
  change both together, then run `UPDATE_RECORDING=1 dotnet test tests` and `node editor/test.mjs`. See `editor/README.md`.
