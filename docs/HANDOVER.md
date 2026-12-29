# Handover: moving to Unity

For the Claude session that carries on from the browser version. Read this, then `DESIGN.md` and `UNITY_SETUP.md`.

## Where things are

- Work is on branch `claude/blissful-galileo-lkqy53`. `master` is an old, unrelated project. `gh-pages` is the live website.
- The browser version is finished and playable at https://conordorgan.github.io/code-lab/, on PCs and phones, with online play by join code.
  It is the reference for how everything should look, feel and behave: when unsure, copy what `editor/` does.
- The rules in `core/Runtime` are plain C# and tested with `dotnet test tests`. Use them as they are; don't rewrite them in Unity scripts.
- The Unity project is in `unity/` (Unity 6000.7.1f1, URP), on branch `unity`. `core` compiles there without errors.
- `Assets/Scenes/Courses.unity` plays all 15 courses from `sections.txt`, picked from a menu, with checkpoints, falling, health, hammers, fans,
  sliding and crumbling platforms, wall running, dogs and a finish. A map changed or added in the editor shows up by itself, as long as every
  platform size has a model. Rebuild the scene with **Rigger Run > Rebuild Courses Scene** (`Assets/Scripts/Editor/CoursesScene.cs` and
  `HudBuilder.cs`) rather than editing it by hand. Do that after adding models too, since it fills in `Assets/Settings/ModelLibrary.asset`.
- `RunnerBody.cs`, `CourseRun.cs` and `DogYard.cs` are ports of `editor/runner.js`, `play.js` and `dogs.js` without any Unity in them. They use the
  browser's own box collisions, not a CharacterController, so the two versions give the same run for the same key presses. `Runner`,
  `CourseView` and `DogView` only draw. Keep it that way: a host can then run the same code.

## Connecting Claude Code to Unity

1. Open `unity/` in Unity Hub. MCP for Unity should start its server by itself, on this computer only (`http://127.0.0.1:8080/mcp`).
   If it doesn't, use Window > MCP for Unity > Start Server. "'uvx' is not recognized" in `unity/Library/MCPForUnity/Logs` means the uvx path
   needs setting in that window's advanced settings. It's already set on the owner's PC.
2. Start Claude Code in `C:\dev\code-lab`, because the `UnityMCP` server is registered for that folder. `/mcp` should show it as connected.
3. The project also has `com.unity.pipeline`, so the `unity command` line tool can drive the open editor without MCP.

## What the owner has decided

- The game is called **Rigger Run**. Use it for the Unity product name and anything players see. Code keeps its `FootRace` names.
- Super Battle Golf is the lowest acceptable standard for how it looks. The character style is approved: keep it.
- Assets are made for free with Blender scripts. Don't use Meshy.
- Didn't finish means no points. Everyone has 45 seconds to finish after the winner. The storm's 5-second penalty stays.
- Losing players get better odds of rare upgrades. Friends join with a code.
- They like to see progress often, in short steps, with something to try at each one.

## Not decided

- Which networking package to use in Unity.
- Whether phones matter for the Unity version, or only PC.

## Next goal

Steps 1 and 2 of the build order in `UNITY_SETUP.md` are built, and so are step 5's hazards. Get the owner's verdict on the camera (7 m back, the
browser's is 10) and how the courses feel, then go on to step 3: two players online with shoves. The networking package needs choosing first.

Left out so far: sounds, pick-up boxes (they aren't shown, because there's nothing to pick up yet), upgrades, rivals, the goblin and storms. F plays the
shove and its cooldown, but there is nobody to hit.

To check movement after a change, record the inputs of the bot in `tools/playtest/sim.mjs` and play them through `RunnerBody`. Without dogs every
course stayed within 0.1 mm of the browser. With dogs it drifts by rounding, because C# gives them 32-bit positions.

## Known gaps in the browser version

- The iPhone speed fixes haven't been confirmed on a real iPhone, or online play between two homes.
- Lightning, meteors, wind, dogs and the goblin are separate for each player online. In Unity the host should run them for everyone.
