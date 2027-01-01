# The arena

A second mode next to the obstacle courses: short party shooters with bots, in small maps built for sliding, hopping and wall running.
First person by default; `V` switches to third person and back, unless the setup's `View` (`ViewRule`) says first or third person only. The courses have the same rule, as a dial in `MatchSetup`.

| Part | Rules (no Unity, `Race/Arena/`) | Drawing and sound (`Scripts/Arena/`) | Also |
|---|---|---|---|
| Guns | `Guns/` | `Guns/` | `art/scripts/guns.py`, `Assets/models/guns`, gun sounds |
| Maps | `Maps/` | `Maps/` | `art/scripts/arena.py`, `Assets/models/arena`, shaders for the maps |
| Match | `Match/` | `Match/` | modes, bots, camera, HUD, menus, `Game.cs` |

`Race/Arena/Contract.cs` is what they agree on.

## Decided

- Everyone has 100 health. A fight should last about 0.5 to 1.2 seconds for ordinary guns, because everyone moves fast.
- Movement is the courses' own (`RunnerBody`, `Mover`): sliding, hops, wall runs, ledges. Bots are `RunnerBody`s given `Orders`, so they
  move by the same rules as the player.
- The rules in `core/` and `WeaponCatalog` stay as they are. Arena guns are in `GunCatalog`.
- Recoil is a pattern to learn, added to the view and settling by itself. It's never written into where the player looks.
- Shots go from the eye to what's under the crosshair, then from the barrel, so cover in front of the gun still blocks.
- Maps are boxes along the axes. No slopes: steps up to 0.3 m are walked, ledges up to 2.2 m or so are grabbed (`LedgeRules`).
- The slide key also crouches: held when too slow to slide, or after a slide has worn off. Crouching is 0.45 of the running speed, lowers the eyes and makes a smaller target.
- **Hip fire lands anywhere in a circle, as wide as the gap in the crosshair.** It widens with speed and in the air, and shrinks when standing still, more when crouched. Aiming down
  sights hits the exact middle, except with the two shotguns. The numbers are each gun's `HipSpread`, `MoveSpread`, `AirSpread` and `AimSpread`; `HeldGun.SpreadFor` puts them together,
  and the crosshair opens and closes by the same answer.
- **Nothing drawn may move only once a tick.** The match runs 60 times a second and screens don't, so the first person view uses values part of the way between ticks: `HeldGun.KickAt`,
  `Fighter.AimedAt`, and `ArenaAim.Aimed` and `Zoom`. Shots use the tick's own values (`ArenaAim.Ray`). `SmoothTests` checks it.
- The gun in view (`GunView`) moves on springs, never on random places each frame. It's left behind by how far the view has turned, not how fast, because a mouse's speed jumps about
  from frame to frame. Camera thumps from shots only zoom and roll about the middle, so the crosshair stays true.
- **Everyone can smack** with `F` (right stick on a gamepad) whatever they hold: `GunCatalog.Smacker`, a purple rubber chicken unless they've picked something else in the wardrobe (`Club`). It lands 0.12 s in, takes 0.7 s, does 55 and knocks people back.
  It goes through `Bullets` as a shot of its own, so scores, claims and other computers treat it like any gun, but it isn't in `GunCatalog.All`, so no mode hands it out. The gun can't fire,
  aim or reload meanwhile, and a smack in Gun Game costs whoever is hit a gun. `Fighter.StepSmack` has the rules and `SmackTests` checks them.
- The gun can't fire with both hands on a ledge (`Fighter.HandsFull`). Hopping over a low one only takes the left hand, so that still can.
- `GunView` draws the arms. At a run the right hand carries the gun and the left pumps with the stride; a hop doesn't put it back. On a ledge the gun goes away and both hands stay where the ledge
  is in the world (`RunnerBody.LedgeAt`) while the body goes up past them. The chicken and the hand round its legs move as one, and the forearm joins at the wrist. Its `Flop` parts swing by themselves. From outside, `ClubInHand` swings the arm, here and on the courses.
- Raising the sights takes 0.15 s with a pistol up to 0.27 s with the scope or a heavy gun (`GunDef.RaiseTime`). In first person the crosshair goes away meanwhile, and the gun's own sights do the aiming; in third person it stays.
- Every mode works alone with bots and online with friends.

## Online

Same rooms and codes as the courses ([ONLINE_UNITY.md](ONLINE_UNITY.md)). The host picks **Change the game > Arena**, and bots fill the empty places.

- **The host's `Arena` decides** health, knockouts, scores, bots, guns handed out, pick-ups and where people come back. A guest's `Arena` (`IsGuest`) only follows.
- **Your own computer runs your runner and your shots.** It says what they hit (`Claim`), and the host checks it and caps the damage. Your own hit marks show at once.
- Others are drawn 0.1 s behind (`Track`, `Puppet`). A life number on each message stops a late shot counting after someone has come back.
- If a guest leaves, a bot takes over with their score. If the host leaves, the room closes.
- Pausing doesn't stop the round for anyone.
- After the last round everyone goes back to the room.

| File | What it does |
|---|---|
| `Race/Arena/Match/ArenaLink.cs` | What a match needs from a connection, without knowing about one |
| `Race/Net/ArenaNet.cs` | That, over a room |
| `Race/Net/OnlineArena.cs` | Rounds in step: loading, playing, results, the next one |
| `tests-online/ArenaTests.cs` | Every mode played on three computers over a bad network, ending the same on all |
