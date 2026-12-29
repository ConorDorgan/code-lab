# Handover: moving to Unity

For the Claude session that carries on from the browser version. Read this, then `DESIGN.md` and `UNITY_SETUP.md`.

## Where things are

- Work is on branch `claude/blissful-galileo-lkqy53`. `master` is an old, unrelated project. `gh-pages` is the live website.
- The browser version is finished and playable at https://conordorgan.github.io/code-lab/, on PCs and phones, with online play by join code.
  It is the reference for how everything should look, feel and behave: when unsure, copy what `editor/` does.
- The rules in `core/Runtime` are plain C# and tested with `dotnet test tests`. Use them as they are; don't rewrite them in Unity scripts.
- The Unity project is in `unity/` (Unity 6000.7.1f1, URP), on branch `unity`. `core` compiles there without errors.
- `Assets/Scenes/Runner.unity` has one runner on one platform, with the browser's movement, camera and keys. Rebuild it with the menu
  **Rigger Run > Rebuild Runner Scene** (`Assets/Scripts/Editor/RunnerScene.cs`) rather than editing the scene by hand.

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

The first goal, one runner on one platform driven by `RunnerMotor`, is built and waiting for the owner to try it. Get their verdict on how it
feels before moving on to step 2 of the build order in `UNITY_SETUP.md`: build a whole course.

Left out of the runner so far: sounds, wall running, moving platforms, health, and knockback from other players. F plays the shove and its cooldown, but
there is nobody to hit. `RunnerMotor` keeps its facing private, so `Runner.Face` works it out again from the same inputs.

## Known gaps in the browser version

- The iPhone speed fixes haven't been confirmed on a real iPhone, or online play between two homes.
- Lightning, meteors, wind, dogs and the goblin are separate for each player online. In Unity the host should run them for everyone.
