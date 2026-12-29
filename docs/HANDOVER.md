# Handover: moving to Unity

For the Claude session that carries on from the browser version. Read this, then `DESIGN.md` and `UNITY_SETUP.md`.

## Where things are

- Work is on branch `claude/blissful-galileo-lkqy53`. `master` is an old, unrelated project. `gh-pages` is the live website.
- The browser version is finished and playable at https://conordorgan.github.io/code-lab/, on PCs and phones, with online play by join code.
  It is the reference for how everything should look, feel and behave: when unsure, copy what `editor/` does.
- The rules in `core/Runtime` are plain C# and tested with `dotnet test tests`. Use them as they are; don't rewrite them in Unity scripts.
- Nothing has been tried in Unity yet. No Unity project exists.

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

## First goal

One runner on one platform in Unity, driven by `RunnerMotor`, that feels as good as the browser version. Then follow the build order in
`UNITY_SETUP.md`. Before starting, check that the Unity MCP server answers and that `core` compiles in Unity without errors.

## Known gaps in the browser version

- The iPhone speed fixes haven't been confirmed on a real iPhone, or online play between two homes.
- Lightning, meteors, wind, dogs and the goblin are separate for each player online. In Unity the host should run them for everyone.
