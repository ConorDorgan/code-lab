# The arena

A second mode next to the obstacle courses: short party shooters with bots, in small maps built for sliding, hopping and wall running.
First person by default; `V` switches to third person and back.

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
- **Hip fire lands anywhere in a circle, drawn around the crosshair.** It widens with speed and in the air, and shrinks when standing still, more when crouched. Aiming down
  sights hits the exact middle, except with the two shotguns. The numbers are each gun's `HipSpread`, `MoveSpread`, `AirSpread` and `AimSpread`; `HeldGun.SpreadFor` puts them together,
  and the ring on the HUD is drawn from the same answer.
- **Nothing drawn may move only once a tick.** The match runs 60 times a second and screens don't, so the first person view uses values part of the way between ticks: `HeldGun.KickAt`,
  `Fighter.AimedAt`, and `ArenaAim.Aimed` and `Zoom`. Shots use the tick's own values (`ArenaAim.Ray`). `SmoothTests` checks it.
- The gun in view (`GunView`) moves on springs, never on random places each frame. It's left behind by how far the view has turned, not how fast, because a mouse's speed jumps about
  from frame to frame. Camera thumps from shots only zoom and roll about the middle, so the crosshair stays true.
- Raising the sights takes 0.15 s with a pistol up to 0.27 s with the scope or a heavy gun (`GunDef.RaiseTime`). Only the dot is left of the crosshair.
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
