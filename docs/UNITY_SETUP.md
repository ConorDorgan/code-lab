# Picking this up in Unity

The project exists in `unity/` and steps 1 and 2 of the build order are done, along with the hazards and pick-ups from step 5 and the sounds from step 6. The runner, dog, platform,
scenery, hazard and item models import correctly; the goblin hasn't been checked in Unity yet. The setup below is for a new computer: skip steps 2 to 4, which are already in the repo.

## First-time setup

1. Clone the branch named in `HANDOVER.md` (`master` is an old project), and install Unity Hub and a current Unity 6 LTS editor.
2. In Unity Hub, create a **Universal 3D** project called `unity` inside the repo folder.
3. Window > Package Manager > + > **Install package from disk**, and choose `core/package.json`.
4. Copy `art/models`, `art/icons` and `art/sounds` into `unity/Assets`.
5. Connect Claude Code to the editor with a Unity MCP server. One option is the open-source
   [MCP for Unity](https://github.com/CoplayDev/unity-mcp), which needs Python 3.10+ and `uv`.
   Add it in Package Manager with this git URL, then follow its setup window:
   `https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main`
6. Start Claude Code in the repo folder on that computer. A cloud session can't reach your editor.

## Model notes

- 1 unit is 1 metre. Models should face +Z; check this on the first import.
- **Runner:** `characters/runner.fbx`. Turn on Loop Time for Idle, Run, Fall, Victory, BellySlide, LedgeHang, WallRunLeft and WallRunRight. Animations play
  in place, so code moves the character. Recolour a player through the `Shirt`, `Shorts`, `Skin`, `Hair` and `Eye` materials (`Dresser.cs`).
- **Moves:** pick the animation from `RunnerMotor.State`. When a slide ends, play GetUp blended with running. Each tick, look for
  a ledge in front, check it with `LedgeRules.CanGrab`, and pass it in through `RunnerInput`. Only allow shoves and pick-ups while `CanAct` is true.
- **Wall runs:** each tick, look for a `Wall` piece beside the runner, check it with `WallRules.CanRun`, and pass it in through
  `RunnerInput`. Compare `RunnerMotor.WallNormal` with the way the runner faces to choose WallRunLeft or WallRunRight (the side the wall is on).
- **Weapons:** the numbers are in `Weapons.cs`, and the host fires and resolves shots. Play the aim and shoot clips on an upper-body
  layer so the legs keep running. `editor/weapons.js` shows how each one is held: the bow in the left hand, the rest in the right.
- **Dogs, storm and events:** the host ticks `DogPack`, `Storm` and the events, and the seed gives everyone the same ones.
- **Clothes:** the runner file is a `Body` with every `Outfit_`, `Face_`, `Hair_`, `Hat_` and `Extra_` on the same skeleton. Show one of each. Under every hat but the crown,
  hair is `Hair_Under` or `Hair_UnderLong`. The browser's hat models still go at the runner's root plus 0.98 m up, on the `Head` bone.
- **Platforms:** named `kind_WIDTHxLENGTH`, with the origin at the centre of the walkable top. This matches
  `PlacedPlatform.Top`. `Hammer` and `Fan` platforms use the grass model plus the hazard.
- **Walls:** named `wall_WIDTHxLENGTHxHEIGHT`, with the origin at the middle of the top.
- **Hammer:** origin is the pivot. Scale the hammer and frame by `Hazards.HammerScale`, hang it 4 m (times that scale) above the frame's
  origin and swing it from side to side.
- **Fan:** scale it by `Hazards.FanScale`. Before scaling, put `fan_blades` 1.25 m above the `fan_body` origin and spin it around Z.

## Build order

1. One runner on one flat platform: hook up `RunnerMotor` until moving feels great. Done, with the browser's own collisions (`RunnerBody.cs`).
2. Build a course: read `Resources/sections.txt` with `SectionText.Parse`, pass it to `CourseBuilder.Build`, then add falling, checkpoints and a finish. `editor/play.js` is a working example.
3. Two players online with shoves. Do this early, because networking affects everything after it.
4. The match loop: scores and the pick-1-of-3 screen, driven by `Match`.
5. Hazards (timings in `Hazards.cs`), pick-ups and special upgrade abilities.
6. Hats, colours, sound, music and menus.
