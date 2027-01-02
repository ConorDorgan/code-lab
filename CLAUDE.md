# Rigger Run

Online 3D parkour foot race for friends. Read `docs/DESIGN.md` for what is decided, assumed and open,
and `docs/UNITY_SETUP.md` before any Unity work.

- `core/`: game rules as a Unity package. Plain C# 9, no `UnityEngine`. Keep it that way so tests run anywhere.
- `tests/`: run with `dotnet test tests` (.NET 8). After changing movement or rules on purpose, `UPDATE_RECORDING=1 dotnet test tests` records them again. Online play in Unity has its own: `dotnet test tests-online`.
- `art/scripts/`: Blender scripts that generate everything in `art/models`, and `recordings.py`, which makes `unity/Assets/sounds` from real recordings. Change the
  script and re-run it; don't hand-edit the output. See `art/README.md`.

- `workshop/`: models the owner has put in from the game's Models screen (not in git). When they say "do my models", follow `docs/WORKSHOP.md`.

The host decides everything that matters (shoves, items, scores, course seed). Clients only ask.
Every course section must pass `SectionValidator`, and each new platform size needs a model (`props.py platforms`).

- `core/Runtime/Resources/sections.txt`: every course section, and the only place they are kept. `SectionText` reads it.
- `tools/maps.py` writes `sections.txt`: change maps there, never by hand. Obstacles are in `core/Runtime/Traps.cs`. See "Changing a map" in `docs/HANDOVER.md`.
- `race-tests/`: the races without Unity. `Scout.cs` is a bot that looks ahead, and `race-tests/rate.sh` uses it to measure how hard each course is.
- There used to be a browser version. It's gone (December 2026), and nothing has to match it.
