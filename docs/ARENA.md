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
- Shots leave from the shooter's eyes, so in first person they go exactly where the sights say, over any cover the sights can see over. The barrel is only where they're drawn coming from.
  In third person they go from the runner's eyes to what's under the crosshair, so cover the camera sees round still blocks. Once raised, the tip of the front sight is held in the
  middle of the view whatever else moves the gun (`GunView.Draw`).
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
- `GunDef.Sort` says what a gun is and how it fires ("Rifle  •  Automatic"). It's under the name by the rounds, on the vote cards and on the loadout screen.
- Raising the sights takes 0.15 s with a pistol up to 0.27 s with the scope or a heavy gun (`GunDef.RaiseTime`). In first person the crosshair goes away meanwhile, and the gun's own sights do the aiming; in third person it stays.
- Every mode works alone with bots and online with friends.

## Power-Up Showdown

One game is 3 to 10 rounds (1 to 10 online). Each goes: the map, a vote on the gun, the round, the results, a card each. Points for each round's place add up, and the most at the end wins.

- **Two ways to win a round** (`ArenaSetup.Showdown`, the setup's "Win by"): the most knockouts in 1 or 2 minutes, or the last one standing, best of three. Whoever is out of a bout watches the others, and
  fire switches between them. After 60 s everyone left loses 5 health a second, so nobody can hide. If three people take a bout each, knockouts decide.
- **The vote** (`Ballot`): three guns of different kinds or Random, and none of the three from last time. A draw is settled by luck. Everyone gets the same gun.
- **The cards** (`Powers.cs`): three to pick from, with the courses' own draft (`Kit`, `UpgradeDraft`), so the further back someone came, the rarer they are. First place gets 70% common and no legendary; last gets
  20% common, 35% uncommon, 30% rare and 15% legendary; everyone between is in between. They last for the whole game, and there are none after the last round.
- Six cards are the courses' (`CharacterStats` does those). The rest are added up in `Boosts`, with caps so they can't run away: fire rate stops at 1.8 times. `HeldGun.Tuned` is the gun as they have it, and `HeldGun.Gun` is always the one in the catalogue.
- A dash (`Mover.Dash`, `E`) replaces the dive: 0.17 s at three times running speed, then 1.3 times. It comes back in 4 s.
- To add a card: a line in `ArenaPowers.All`, a picture from `art/scripts/icons.py` in `Assets/icons/powers` with its id, and nothing else. `ShowdownTests` checks that it does something. A new gun needs `guns.py vote <id>` for its picture on the vote.
- It isn't part of Party Mix, because it's a whole game by itself.
- Online, a round waits up to 15 s for votes and 20 s for cards, then the host picks for whoever hasn't. Everyone works out the offers from the same seed. A card picked on a faster computer waits until the round has ended on this one (`ArenaGame.Take`).

## Loadouts

- On **Your runner**, the **Loadouts** tab keeps three (`Loadout.Kept`): a main gun, and a side gun (a pistol or the kipper). Every gun in the catalogue is there, with `GunStats` under it: bars against the gun it would replace (the white mark), its magazine, its reload, and the seconds to knock someone out up close. The Loadouts button on the arena screen leads there too.
- **`ArenaSetup.Loadouts`** (the setup's "Loadouts", on to begin with) lets people bring them to the modes with `ModeDef.MayBring`: Free For All, Team Deathmatch and King of the Hill, alone or in a Party Mix. Off, those modes hand out guns as they always did. The other modes are about their own guns, so the setting isn't shown for them.
- Bots get a different pair each life. Free For All still has guns on the floor, and they take the side gun's place.
- **Q while out** goes to the next loadout, for the next life.
- Online, everyone's goes with their looks (`Say.Hello`, `Say.Wear`, `Seat`), and a change during a round is `Say.Swap`. The host hands them out. A pair that doesn't go together is refused as it's read.
- A new gun joins in by itself. It needs `guns.py vote <id>` for its picture.

## Online

Same rooms and codes as the courses ([ONLINE_UNITY.md](ONLINE_UNITY.md)). The host picks **Change the game > Arena**, and bots fill the empty places.

- **The host's `Arena` decides** health, knockouts, scores, bots, guns handed out, pick-ups and where people come back. A guest's `Arena` (`IsGuest`) only follows.
- **Your own computer runs your runner and your shots.** It says what they hit (`Claim`), and the host checks it and caps the damage. Your own hit marks show at once.
- Others are drawn a moment behind, by how even their connection is (`Track`, `Puppet`). A life number on each message stops a late shot counting after someone has come back.
- If a guest leaves or is cut off, a bot takes over with their score, and hands it back if they return (`Party.Back`, `Arena.HandBack`). If the host leaves, the room closes.
- Pausing doesn't stop the round for anyone.
- After the last round everyone goes back to the room.

| File | What it does |
|---|---|
| `Race/Arena/Match/ArenaLink.cs` | What a match needs from a connection, without knowing about one |
| `Race/Net/ArenaNet.cs` | That, over a room |
| `Race/Net/OnlineArena.cs` | Rounds in step: loading, voting in a showdown, playing, results and cards, the next one |
| `tests-online/ArenaTests.cs` | Every mode played on three computers over a bad network, ending the same on all |
