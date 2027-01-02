# Handover

For the Claude session that carries on. Read this, then `DESIGN.md` and `UNITY_SETUP.md`.

## Where things are

- Work is on branch `unity`. `master` is an old, unrelated project.
- There was a browser version first. The owner had it removed on 31 December 2026 ("that is dead now, don't be restricted by what is possible with that"), so nothing has to match it. It's in the git history before that.
- The rules in `core/Runtime` are plain C# and tested with `dotnet test tests`. Use them as they are; don't rewrite them in Unity scripts.
- The Unity project is in `unity/` (Unity 6000.7.1f1, URP), on branch `unity`. `core` compiles there without errors.
- `Assets/Scenes/Courses.unity` plays all 16 courses from `sections.txt`, picked in Match Setup, with checkpoints, falling, health, hammers, fans,
  sliding and crumbling platforms, wall running, dogs, pick-ups, weapons, sounds and a finish. A map changed in `tools/maps.py` shows up by itself, as long as every
  platform size has a model. Rebuild the scene with **Rigger Run > Rebuild Courses Scene** (`Assets/Scripts/Editor/CoursesScene.cs`,
  `HudBuilder.cs` and `MenuBuilder.cs`) rather than editing it by hand. Do that after adding models too, since it fills in `Assets/Settings/ModelLibrary.asset`.
- Everything in `Assets/Scripts/Race` is the game without any Unity in it: `RunnerBody` (a runner), `CourseRun` (the course's clock and moving platforms),
  `Race`, `DogYard`, `Pickups`, `Shots`, `Aim` and `Dummy`. They use box collisions of their own, not a CharacterController. How runners move is in Movement below. The scripts
  outside that folder only draw and play sounds: `Race` tells them what happened through `Show`. Keep it that way: a host can then run the same code.
- The owner wants game setup and menus to work like Super Battle Golf's. Host game opens **Match Setup**: a Courses tab (drag between two lists,
  or a random pick) and a Rules tab (sliders, and pick-up chances for the lead and far behind). `Race/MatchSetup.cs` holds the choices and `MatchRun` plays
  them, both without Unity so a host can send them to everyone. To add a rule, add a `Dial` there and use it in `Stats()` or `Rules()`.
- The menus and HUD are uGUI, laid out by code when the scene is rebuilt: `Editor/UiKit.cs` has the pieces (boards, buttons, key caps, sliders, lists),
  `Editor/HudBuilder.cs` the race and `Editor/MenuBuilder.cs` the screens. `Menus*.cs` and `Hud.cs` make them work. Change the look in the first three only.
  Who is where in a race is worked out in `Race/Standings.cs` (order and spacing, tested by `StandingsTests`) and drawn by `RacerMark.cs` and `StandingRow.cs`.
  The shapes and icons are drawn by `art/scripts/ui.py`, and the look is described in DESIGN.md.
- `Editor/StageBuilder.cs` sets the 3D scene behind the title and other menus. It has its own camera, and the race's camera is off while it's showing.
- The course pictures in Match Setup come from **Rigger Run > Take Course Pictures (While Playing)**. Take them again after changing a course, then rebuild the scene.
- **Maps are meant to be hard, late upgrades or not** (the owner's wish): a decent runner should be knocked off several times in each. `tools/maps.py` draws them all. Eleven are cave maps
  (`theme cave`: `rock_` and `den_` platforms, crystals, mushrooms and so on), and five older ones are on grass. What's hard whatever you can do is hammers close together, landing from a
  wall run on something that moves or falls, and small crumbling steps. Long gaps, fans and dogs soon stop mattering. Each still has to be finishable with no upgrades.
- **Every map has a hidden `rating`**, how often runners are knocked off it, measured by `race-tests/rate.sh` and kept in `RATING` in `maps.py`. Matches always play the chosen maps from the
  lowest up (`MatchSetup.InOrder`), alone and online. It's never shown, so the setup screen lists maps by name and has no stars. Measure again after changing a map.
- **Big pick-ups** aren't in `core`. `Race/Powers/Loot.cs` lists every pick-up (the core ones with new chances, and eight more) and picks what a box gives by metres behind: use `Loot.All`, not `ItemCatalog.All`. `Race/Powers/Powers.cs` is the rules and all their numbers,
  `PowersView.cs` draws them, and `Hud` shows `Powers.Danger` and the gap. Tests: `PowerTests` in `race-tests` and `tests-online`. Online, the victim's computer aims the strikes and decides what hits; see `ONLINE_UNITY.md`.
- **Pick-up boxes go where runners land anyway**: a small step in the middle of the way, not up on a hill. Zigzags get
  cut short, so a box on one is missed. `Race.BoxReach` is 1.6 m.
- `MatchSetup.MapsNow`: raise it when the maps change so much that saved setups should start from the usual ones again. The rules stay.
- The friends screens only know `ILobby` (`Race/Lobby.cs`). With `Menus.Lobby` not set, Play online is greyed out. **Rigger Run > Pretend to Be Online**
  puts in a made-up room while playing, to look at them alone. It's in the Editor folder, so it never ships.
- Sounds are all real recordings (CC0, in `art/recordings`), cut and layered by `art/scripts/recordings.py`. The owner hates anything arcade-like: no beeps, chimes, sweeps, boings or jingles, nothing
  for a jump, and nothing but a body going down for a death. What goes off over and over (traps, menus) is kept quiet. `name-2`, `name-3` are other takes of `name`, and `Sounds.cs` never plays the same one twice
  running. `Footsteps.cs` plays everyone's steps as their feet come down (`BodyMotion.Steps`, or `Head.Steps` through the player's own eyes), in both modes. `SoundTests` checks that every sound exists and is in the mix.
  The clips are CC0 ones from Freesound (by way of the FSD50K collection; `CREDITS.md` has each) and packs from OpenGameArt. The repo is public, so nothing from the Unity Asset Store can go in it. What the owner called dreadful were
  steps built up in layers, and guns with a made-up thump under them: use one good recording of the real thing and touch it as little as possible. `gun()` lays a close recording over the same kind of gun heard out of doors, and `squeeze()` brings the tail up.
  Steps are `footstep` on earth and `footstep_hard` on rock and in the arena. What never stops (saws, fans, beams, belts, boulders, the lava) is in `HazardLoops.cs`, one of each kind at a time through `Sounds.Near`, and what strikes is in `Race.TrapSounds`.
- `Music.cs` plays the cave's music on the courses only, so that footsteps are heard in the arena. The four tracks go from calm to tense with how hard the course is. It sinks behind a pause and under friends
  talking, and has its own slider. They're CC BY: **the credit in the Settings screen and `art/recordings/CREDITS.md` has to stay**. Strip cover art from any new track (`ffmpeg -map 0:a`), or Unity won't import it.
- `Feel.cs` has the camera shake, the white flash on anyone who's hit, and the player's own settings (sound and controls in the Settings screen; kept on the computer, not
  part of the match). Landings squash the runner (`Runner.Squash`). All of it is drawing only: the shake never moves the aim, and nothing slows time on a hit,
  because that would put online players out of step.
- `Motion/BodyMotion.cs` is how every runner moves (yours, friends', arena fighters, dummies, the title's). It's told what they're doing (`Runner.PickAnimation`, the
  names friends send) and picks the clip: walk to sprint by speed, running backwards, skids, which foot a jump leaves from, landings, fidgets. Changes of clip don't
  cross-fade: the old pose's difference and speed die away (`Flow`). It also turns the hips and stride towards where they go while the chest faces ahead (`Turn`), keeps
  standing feet planted until they step (`Stand`), bends the knees on landing (`Sink`) and leans. Everything is after the animator and before arms and limp bodies.
  `Motion/Dangle.cs` swings hair, braids, capes, tails and belts last of all.
- The clips are made in `art/scripts/motion.py` from where the feet are, so they don't slide. If a gait's speed or time changes there, change `BodyMotion.Ahead` or
  `Behind` too; rebuilding the scene checks the times. The owner hated an early run (short, scuttling steps), so keep the strides long: 0.53 s for both steps at 8 m/s.
- Crumbling platforms fall in the slabs they're modelled with: `Editor/Slabs.cs` takes the models apart when the scene is rebuilt, and `CourseView.Crumble`
  drops the pieces. The Unity Mesh Fracture package was tried for this and left out, because it gives every piece one colour and cuts at random.
- One thing was added to `core` for this: `RunnerMotor.Facing` can now be set, because aiming and shoving turn the runner.

## Obstacles and changing a map

- **Obstacles** are in `core/Runtime/Traps.cs`: where each one is and whom it touches, only from the race's time, so online everyone sees the same and nothing is sent. Seven kinds change the platform
  (`Lift`, `Wheel`, `Blink`, `Glass`, `Belt`, `Ice`, `Bounce`) and ten hurt (`Sweeper`, `Stomper`, `Saw`, `Spikes`, `Flame`, `Cannon`, `Boulder`, `Geyser`, `Ram`, `Laser`). `RunnerBody` rides, slips on and is hit
  by them, `CourseView` draws the platforms and `TrapView` the rest, `Race.TrapSounds` plays them, and `art/scripts/traps.py` makes the models. Anything that strikes shows it for `Traps.Warning` first: keep that true of new ones.
- In `sections.txt` a `trap` line belongs to the `piece` above it. `tools/maps.py` has a function for each stretch (`spinner`, `stompers`, `saws`...), each with `hard` from 0 to 1. Low arms and beams
  (0.4 m) are jumped and high ones (1.25 m) slid under.
- **The courses go from fair to brutal in even steps**, which the owner asked for. A practised player should get through the first ones alone at the first go, with a fall or two: they're still difficult,
  just not unfair. The last, Heart of the Mountain, should be very hard even for someone who's played it a few times. Each course is about something of its own. Guessing (glass) costs falls that skill
  can't save, so go easy on it in the first ones. A piece with a trap on it is never a checkpoint.
- To change or add a map: edit `tools/maps.py`, run it, run `dotnet test tests` (it says which models are missing: `props.py platforms`, then copy them to `unity/Assets/models`), run
  `race-tests/rate.sh 1 Perfect` (it must finish, with hardly a fall) and `race-tests/rate.sh 4 Decent` and `rate.sh 4 Good` (falls for an ordinary player and a practised one), put them in `RATING`, run `maps.py` again, take the course pictures, rebuild the scene.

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

- Whether phones matter for the Unity version, or only PC.

## Next goal

Steps 1 and 2 of the build order in `UNITY_SETUP.md` are built, and so are step 5's hazards and pick-ups and step 6's sounds. Get the owner's verdict on the camera and how the courses and weapons feel.

The arena, a second mode of party shooters, is built for playing alone and online: read [ARENA.md](ARENA.md). Power-Up Showdown, with its vote and power cards, has a section of its own there. It has nine maps, three of them bigger ones for 5 to 8: see [ARENA_MAPS.md](ARENA_MAPS.md).

Step 3, racing friends online, is built: read [ONLINE_UNITY.md](ONLINE_UNITY.md). It has been tested with 8 players in one editor over the relay, but **not yet between two real
computers**, which is the next thing to try. The owner also has to link a PurrNet project before sharing a build, and may want to say who decides hits.

Left out so far: rivals, the goblin and storms. The runners in blue at each checkpoint are dummies to practise on.

## Upgrades

One of three after every course but the last, alone or with friends, and all 22 work.

- `Race/Kit.cs` is what someone has and can choose from. Rolling is core's `UpgradeDraft`. Each `MatchRun` and `Entrant` has a kit, and `MatchSetup.Stats(upgrades)` adds
  the host's rules to them. Upgrades that would do nothing under the host's rules aren't offered.
- Alone there's nobody to finish behind, so the odds are those of whoever comes 2nd of 3. A best time only counts without any upgrades.
- The host can turn them off in House rules.
- `RunnerBody` throws the hook (G) and `Race` launches whoever is near a bounce. `AbilityModels.cs` makes the umbrella, hook and marker, and `RaceView.Worn` draws them on anyone.
- Falling is 1.28 times quicker in `Mover` than core expects, so `Mover` allows for that in bounces, or they'd hardly die down. Ordinary jumps never bounce, however high.
- Trampoline Butt makes Leap of Faith, Bat Roost and Bottomless Shaft clearly harder, because bounces come on small or crumbling platforms. Diving lands without one.
- The screen is `Menus.Draft.cs`, laid out by `Draft` in `MenuBuilder.cs`.

## Your runner

Players dress their runner from the title or a room: outfit, two colours, face, skin, eyes, hair and its colour, hat, an extra, bottoms, and what they hit people with. It's only for show.

- `Race/Style.cs` is a look as one number, and lists everything there is to pick. The order is what's saved and sent, so **only add to the end of a list**, and raise the
  version. `Comfort.Style` keeps the player's, `Room.Style` tells friends (`Say.Wear`), and entrants, ghosts and fighters carry everyone's. `Style.Of(name)` is a bot's.
- `Dresser.cs` puts one on a model. People wear the main colour they picked, or their colour in the room if they've picked nothing but something to hit with. Teams wear their team's shirt and bots their
  seat's. Names and marks always have the seat's colour.
- The player's own hat always shows in third person, however close the camera comes (the owner's wish).
- Bottoms are a part of their own (`Legs_` models). "Matching" wears what the outfit comes with, which is `OWN` in `clothes.py` and `Own` in `Style.cs`: **keep the two the same**. An outfit in neither is
  all one piece (a dress, a spacesuit) and nothing else goes under it. Hats that leave the hair alone are `OPEN` and `IsOpen`, in the same two files. Basketball shorts sag (`sagging`), as the owner asked.
- What they hit people with is `Race/Arena/Guns/Club.cs`: a name, a model and a sound for each, in `Style.cs`'s order, with the rubber chicken first. The rules don't know which it is: they're all
  `GunCatalog.Smacker`. To add one, make a `club_` model in `art/scripts/guns.py` with its handle at the origin, as thick as `hand_club` closes, and put it in `CLUBS`; run `guns.py club_name` and
  `guns.py icon Name`; make a `smack_name` in `recordings.py`, with its loudness in `GunSounds.cs`; then add it to `Club.cs` and `Style.cs`. A test checks they all have everything.
- The last tab is the arena's loadouts: `Menus.Loadouts.cs`, laid out by `Editor/LoadoutBuilder.cs`. See Loadouts in ARENA.md.
- The screen is `Menus.Wardrobe.cs`, laid out by `Editor/WardrobeBuilder.cs`. The runner on it is the one from the title, `TitleStage`.
- To add something: make it in `art/scripts/clothes.py`, run `runner.py` and `clothes.py icon Hat_Name`, copy `runner.fbx` over Unity's, add the name to `Style.cs`, and rebuild the scene.
  Hair that sits close to the head can use `skull` and `fitted` in `clothes.py`. The screen shows 14 tiles without scrolling, and a part can have 32 at most (5 bits). A colour row shrinks its swatches to fit.

## Movement and tumbling

The owner asked for movement to be redone without changing `core`, so core's `RunnerMotor` isn't what moves runners.

- `Race/Mover.cs` replaces core's `RunnerMotor`, with the same jump, dive, ledge and wall reach or a little more, since core's checker decides which gaps
  are allowed. It has speeding up, braking and skids, smooth turns, coyote time, early jump presses, short and long jumps, momentum from sliding
  platforms, vaulting low ledges, heavy landings, and wall runs that rise, hold and kick off. The ground is all flat boxes, so it has nothing for slopes.
- Going faster than a run (8 m/s) takes skill, and never passes `Mover.MostSpeed` (1.6 times). Ctrl or C slides feet first: a burst, once every 1.1 s, that wears off and can be let
  go or jumped out of at any time with its speed kept. Jumping within 0.1 s of landing keeps all speed and adds a little (`Hop`). Sliding out of a fall turns some of it into
  speed. Fast turns in the air, vaults and wall runs keep speed too, but a kick off a wall steers as before, because the courses' gaps rely on it. A slide is `Mover.IsSliding` with the state
  still `Normal`, so shooting and pick-ups work. Held too slow to slide, the same key crouches (`Mover.IsCrouching`). Friends see it because animation names are sent.
- `Race/LimpRules.cs`: a push of 5 m/s or more knocks someone limp for 0.65 to 1.5 s, by how hard it was, and never over 1.9 s of hits in a row. Pressing jump on the
  ground gets them up sooner. For 1.5 s after getting up, hits only stagger them. Weaker pushes, like a pistol's, always do.
  Someone limp is still only a position, a velocity and `IsLimp`, so that's all online play has to send.
- `Tumble/` draws it. `Jolt.cs` calls Jolt Physics, `LimpBody.cs` is a body of 11 jointed parts, and `Tumbles.cs` takes over the bones after the
  animator and blends them back. It changes nothing in the race. Windows only for now: another platform needs its own `joltc` library.
- `dotnet test race-tests` tests all of this without Unity, with a bot that finishes all 16 courses (`Scout.cs`: it tries out ways of going on in a copy of the race, so it needs no help with a new course).

## Lasso and hands in courses

- `Race/Lasso.cs` is the lasso: its numbers (`LassoRules`), who it'd catch (`Lassos.Target`, who's outlined) and each throw. It's tested by `race-tests/LassoTests.cs`. `LassoView.cs` draws the coil on
  the hip, the whirl, the flight and the catch, with ropes from `RopeMesh.cs`. After using something up, a click does nothing for 0.8 s, so nobody throws the lasso by mistake.
- `Arena/Guns/GunView.Courses.cs` is both arms in first person: they pump, reach, brace and carry what's held. They're drawn small and close, so they never go into walls.
- Each gun's hands are made closed round that very gun by `art/scripts/guns.py`: `mitten_grip` and `mitten_<gun>` with arms for first person, and `hand_grip` and `hand_<gun>` for
  `WrappedHand`, which puts them in place of a runner's own hands outside and bends the arms to meet them. After changing a gun's front, run `guns.py <gun> mitten_<gun> hand_<gun>`. Its `Hold` is
  where the left hand goes, palm up, or over the top for the guns in `OVER`. All these hands are `BIG` times life size.
- `Grips.cs` says how each item is held: which hand model, how big the item is, and which point of it sits in the hand. The hands are made already closed round a can, ball or bar by
  `art/scripts/guns.py` (`hold_can`, `hold_ball`, `hold_bar`, and `hold_club` for what they hit people with: `ClubSwing.cs` keeps that wrist straight). The runner's own fingers only make a fist, so in third person that hand is shrunk away and one of these replaces it.
- **Empty hands** in first person are `arm_loose`, the one arm with bones in its wrist and fingers. `LooseHand.cs` puts them on springs: relaxed in a run, spread in the air, and shut
  round ropes, strings and gun parts. `GunView.Pumping` is the path the arms take: a loop, never twice the same (`Drift`). Its mesh isn't thinned, because that leaves nicks in the skin, and the
  fingers are modelled spread and brought together by their bones. `LOOSE` in `guns.py` and `Model` in `LooseHand.cs` must match. In third person, `BodyMotion.Wander` adds the same slow drift.
- Every hand comes from `art/scripts/hands.py`: one jointed hand that's posed or wrapped round a shape, then skinned in one piece. `guns.py` prints where each wrist ends up, for `Grips.cs`
  and `GunView.Wrist`. The runner's hands and gloves are the same one, 1.6 times bigger (`HAND_SIZE`, and `Bigger` in `Grips.cs`), with bones `Fingers`, `Tips` and `Thumb`. A clip closes them
  with `p.fingers(side, 0 to 1)`. An outfit with gloves needs its colour in `Dresser.Hands`, for the hands in first person and round items.
  To add an item, add its line to `Grip.Of` and look at it in both views.

## Models the owner puts in

`docs/WORKSHOP.md` has it all: the Models screen on the title, where they're kept, and what to do when the owner says "do my models".

## The picture

- `PictureSettings.cs` is what the player has chosen (saved as `Graphics`, on the computer), the presets, and `Suits`, which suggests one from the graphics chip. `Picture.cs`
  applies it: the screen and pipeline before the first frame, then the sun, cameras, haze and effects. `ScreenControl` in the same file changes the window.
  `Menus.Settings.cs` is the screen. To add an option: a field, a line in `Tidy`, where it's applied, and one row.
- **High is the default for everyone and must never look worse than it does now** (native size, MSAA 4x, 4096 shadows, full-size corner shading, full models). The owner
  said not to give up any picture quality for speed. To make it faster, only remove work that leaves the picture the same, and compare screenshots to prove it.
- It draws with a copy of `PC_RPAsset`, so playing in the editor doesn't change the project. The asset itself only has what never changes. Its list of
  upscalers has to keep FSR and STP, or builds leave them out.
- Unity 6000.7 differs from older guides: the upscaler is chosen with `UniversalRenderPipeline.SetUpscaler`, and ambient occlusion only listens to its volume
  part, not to the renderer feature's settings.
- Every course is in a cave over lava. `Cave.cs` builds it to fit the course when it's shown: walls, roof, holes that let in daylight, stalactites, spires, columns under platforms, lavafalls and embers. `Race/Lava.cs` is the lava's height along the course: it follows the course up and down, 7 m under the lowest platform nearby, and falling in is what sends a runner back, so what's drawn and what counts are always the same. `Lava.Shore` keeps runners inside the walls.
- The light, `Shaders/Sky.shader` (the haze, and daylight seen through the holes), reflection and `Settings/Look.asset` (colour grading) are made by `CoursesScene`. The haze is the colour of the sky's horizon: change them together. The ambient ground colour is the lava's light, and `Cave.cs` makes it waver. Tonemapping stays off because it dulls the colours.
- The cave's shaders (`Rock`, `Lava`, `Shaft`, `Embers`) are made to be cheap: rock is lit at its corners, and all the patterns come from one picture that `Editor/LavaPattern.cs` makes. The cave casts and receives no shadows. Colours are set in the shaders, so delete the material and rebuild the scene after changing one. After changing the look, use Rigger Run > Take Course Pictures (While Playing), then rebuild.
  change them together. Tonemapping stays off because it dulls the colours.
- Still to test in a real build: Full screen at other sizes and refresh rates, Borderless at a smaller size, Keep and its 15 seconds, VSync, and that every anti-aliasing and
  upscaling choice draws properly there. Tested in one: a saved window size is used from the start, and a size the monitor can't show opens at its own.
- There's no texture quality or anisotropic filtering setting: the models have no textures, so they'd do nothing.
- **Low poly** (the first Quality choice) is for trying the movement on a slow computer. It's only an extra choice: High must look exactly as it did. `ModelImport` makes a simple flat-sided version of every
  model as it's imported (`Editor/LowPoly.cs`, about a tenth of the triangles; the runner goes from 42,097 to 4,919) and puts both on a `Plainer`, which swaps them. `Plainer.Use` also sets `_RigPlain`, which makes
  our shaders return early with flat colours. It has no shadows, glow, outlines (except on a target) or picture effects, so the Brightness setting does nothing. Collisions never use these models.
  A new shader of ours should look at `_RigPlain` too. In an arena match with 5 bots on the Intel laptop, in the editor: High 68 fps, Low 108, Low poly 110 in first person and 134 in third, with the graphics chip's
  work down from 13 ms to 4. What's left is mostly the editor.
- **Mouse smoothing** (`Race/MouseSteady.cs`, Settings > Controls). A Bluetooth mouse reports about 100 times a second at uneven moments, so some frames get two reports and some none, and the view stutters however
  fast the game runs. It hands the movement out evenly over the next few frames and never loses any. Auto measures how uneven the mouse is and waits up to 28 ms; a gaming mouse waits under 2 ms.
- Milliseconds a frame in the editor at 1920 x 1080 on an Intel UHD (i7-10510U), warm, at the start of Meadow Mile (since removed): Low 11, Medium 15, High 38, Ultra 44. The game took
  38 before any of this. Other courses take 27 to 37 with High. A real build is faster than the editor. What each change to High does alone:

  | Change to High | ms | Change to High | ms |
  |---|---|---|---|
  | Corner shading off / Low | -13 / -9 | Render scale 50% / 80% / 150% | -14 / -2 / +33 |
  | Shadows off / Low / Medium | -9 / -2 / -1 | 70%, Simple / FSR 1 / STP | -15 / -8 / -1 |
  | Soft shadows off / Low / Medium | -4 / -3 / -2 | Anti-aliasing off / FXAA / SMAA | -5 / -1 / -1 |
  | Shadow distance 30 m | -2 | TAA / MSAA 2x / MSAA 8x | +4 / -1 / +3 |
  | Bloom off | -3 | View distance near | 0 |

  FSR's own work costs more on this chip than 80% scale saves, so Low and Medium don't use it.

## Packages from GitHub

All are pinned in `unity/Packages/manifest.json`.

- **PurrNet 1.27.0** (online play): only `PurrWire.cs` uses it, for its relay. A round trip through the relay took about 0.13 s. Without a linked project it uses PurrNet's shared
  test relay, so link a free project (Tools > PurrNet > PurrServices) before sharing a build.
  - `PURRNET_NO_TELEMETRY` is set in the player settings for Standalone, so it sends no usage data. Set it for any other platform too.
  - Without a `NetworkManager`, call `NetworkManager.CallAllRegisters()` before sending anything.
  - It has to be pumped by hand each frame (`UnityUpdate`, `SendMessages`), and only logs why a room can't be joined, after ten tries. `PurrWire` asks the relay first.
  - Don't use `ByteData.Duplicate()`: it ignores the offset and copies the wrong bytes.
- **Outline**: `Outlines.Set` gives a model an outline. Pick-up boxes within 30 m are gold, and whoever the lasso would catch is red. It needs post
  effects on. Its volume is on layer 4, which the title camera doesn't look at, or the outlines of distant boxes would show through the runner there.
- **In-game Debug Console**: the ` key opens it and frees the mouse. A small button appears after an error.

Not a package, but also from GitHub: **Jolt Physics 5.7.0**, as `joltc.dll` in `Assets/Plugins/Jolt`, with its licences and where it came from.
The ready-made Unity packages for it were unfinished or came from unknown authors, so the official C library is called directly.
