# The arena's guns

Twenty-one guns. The numbers are in `Race/Arena/Guns/GunCatalog.cs` and nowhere else; `art/previews/guns.png` shows each from the side, as its owner sees it, and
down its sights.

| Gun | What it's like |
|---|---|
| **Pistols** | |
| Peashooter | A pea pod. As quick as your finger, 14 rounds, dead straight if you pace it and wild if you don't. |
| Grandad | A huge revolver with a moustache. Two to the body or one to the head, a big kick, loaded one round at a time. |
| Chatterbox | Wind-up teeth that fire bursts of three. Climbs to the right. Only good close up. |
| Bank Shot | A gumball machine. Its rubber balls bounce five times and gain 35% damage at each. |
| **Small and quick** | |
| Sewing Machine | 15 a second, light, almost no kick, useless past 25 m. |
| Office Stapler | 9 staples a second that have to be led, and stick in walls. Works a bit further out. |
| **Rifles** | |
| The Foreman | The all-rounder, with a girder and a spirit level. Climbs straight, then leans right and swings back. |
| Hopscotch | Bursts of three, very accurate, holds its damage far away. |
| Jackhammer | 5 heavy shots a second that zigzag up and shove whoever they hit. Slow to carry. |
| **Shotguns** | |
| Pipe Dream | Pump action, 9 pellets, loaded shell by shell. Firing stops the loading. |
| Terrible Twins | 14 pellets from each of two barrels as fast as you can click, then a long reload. Pushes its owner too, so it's also a jump. |
| **Far away** | |
| Long Goodbye | Scope, bolt action, 75 to the body and a kill to the head. Hopeless from the hip. |
| Woodpecker | A quick single-shot rifle: three to the body. Tap too fast and it wanders. |
| **Things that go off** | |
| Special Delivery | Rockets from a postbox: 4 m blast, three loaded one by one. Blasts hurt their owner 35% as much but push them just as hard. |
| Pinball | Lobbed bombs with three bounces or 1.7 s in them, whichever ends first. |
| **Heavy** | |
| Coffee Grinder | 0.7 s to spin up (aiming keeps it spinning), then 20 a second. It gets *more* accurate the longer it fires. Very slow to carry. |
| **Odd** | |
| The Kettle | Hold for up to a second, let go to fire. A full charge kills within 24 m; half a charge does about a third. |
| Disc Jockey | Records that fly level and bounce six times. Good for corners and corridors. |
| Bubble Trouble | Slow bubbles that drift, hang about for 3 s and burst. For filling doorways. |
| Captain's Hook | One harpoon at a time, 65 damage, and it pulls them to you. |
| **To finish with** | |
| Wet Kipper | A fish. Two slaps within 2.6 m, and you run 12% faster with it. Never runs out. |

Everyone also has the **Rubber Chicken** on `F`, or the sword, bat, paint roller and so on they picked in the wardrobe, which all do the same: two smacks within 2.5 m. It's `GunCatalog.Smacker`, and apart from the guns; see [ARENA.md](ARENA.md).

## Seconds to win

From pulling the trigger until 100 health is gone, sights up and steady, at the middle of the body, with each gun's real spread and time in the air (the middle one of 40
tries). A dash is over 6 seconds. `CatalogTests` checks the table is up to date and that ordinary guns take 0.45 to 1.2 s at their best. To write it again after
changing a number, run the gun tests with `UPDATE_GUN_TIMES=1`.

<!-- times -->
| Gun | 2 m | 8 m | 16 m | 30 m | Head shots, 8 m |
|---|---|---|---|---|---|
| Peashooter | 0.67 | 0.67 | 0.67 | 0.93 | 0.40 |
| Grandad | 0.58 | 0.58 | 0.58 | 1.15 | 0.00 |
| Chatterbox | 0.65 | 0.65 | 0.75 | 1.40 | 0.38 |
| Bank Shot | 0.97 | 1.10 | 1.27 | 1.57 | 0.78 |
| Sewing Machine | 0.60 | 0.60 | 0.73 | 1.60 | 0.47 |
| Office Stapler | 0.67 | 0.75 | 0.87 | 1.07 | 0.53 |
| The Foreman | 0.63 | 0.63 | 0.63 | 0.63 | 0.32 |
| Hopscotch | 0.58 | 0.58 | 0.58 | 0.58 | 0.47 |
| Jackhammer | 0.60 | 0.60 | 0.60 | 0.80 | 0.40 |
| Pipe Dream | 0.78 | 0.78 | 1.55 | - | 0.78 |
| Terrible Twins | 0.00 | 0.25 | - | - | 2.20 |
| Long Goodbye | 1.25 | 1.25 | 1.25 | 1.25 | 0.00 |
| Woodpecker | 0.57 | 0.57 | 0.57 | 0.57 | 0.28 |
| Special Delivery | 0.95 | 1.15 | 1.42 | 1.88 | 1.15 |
| Pinball | 0.45 | 0.68 | 1.02 | - | 0.68 |
| Coffee Grinder | 1.28 | 1.28 | 1.28 | 1.43 | 1.13 |
| The Kettle | 1.02 | 1.02 | 1.02 | 2.43 | 1.02 |
| Disc Jockey | 0.77 | 0.92 | 1.12 | 1.47 | 0.55 |
| Bubble Trouble | 0.72 | 1.18 | - | - | 1.18 |
| Captain's Hook | 1.85 | 1.95 | 2.08 | 2.33 | 0.12 |
| Wet Kipper | 0.48 | - | - | - | - |
<!-- end -->

## How they work

- `HeldGun.Step` once a tick says how many times to fire. Shots are due at set times, so the rates are exact.
- `Kick` is degrees up (X) and right (Y). A gun's `Pattern` is where each shot in a row throws the view, always the same, then it swings over the last `KickLoop` of
  them. It settles once the shooting stops. Whatever part of it the player held down with the mouse
  is kept (`Against`, `GiveBack`): it moves from the kick into where they look, so the view stays on the target instead of sinking below it.
- `Spread` is a disc round the aim: hip or aimed, more while moving or in the air, and `Bloom` for each shot.
- Heads start 1.02 m up, because these runners' heads are a third of them. That's why head shots only do 1.25 to 2 times as much.
- An ordinary gun's push stays under 5 m/s, which is where `LimpRules` knocks people over. The rockets, bombs, hook and fish go past it on purpose.
- `HeldGun.Sound` is a reload, pump or click for this tick. `Bullets.Hear` plays it. In first person the reload's own sounds are played instead (`QuietReload`).
- `Bullets.Marks` lists tracers, sparks and blasts to draw. `BulletsView` shows and clears them, so `Show.Tracer`, `Flash` and `Dust` aren't used here.

## How they feel

Only for show, and never in the way of a shot:

- `GunView.HeftOf` is how heavy a gun feels, 0 to 1. It sets how long it takes to come up, how far it trails behind the view and how quick its springs are. One-handed guns
  flip up when fired, and ones with a stock go straight back. The old gun goes down (`StowTime`) before the next comes up, unless that's fired first.
- Hits make people rock back (`BodyMotion.Flinch`), though they're still hit where the rules have them. Being hit tips the player's own view away from it, about its middle, so the aim stays true.
- The crosshair turns red on someone this gun can hurt properly from there (`ArenaHud.OnFoe`).
- Shots light up what's round them in `Arena.shader`, through `_ShotAt`. Unity's own extra lights are off in this project. None with flashes off in the settings.

## Reloads

`Race/Arena/Guns/Reload.cs` has how each gun is reloaded, as times, ways to hold it, places for the left hand, parts that move, things it brings, drops and pours, and sounds. It's only
for show: `HeldGun` still has the rules, and the rounds are in at `ReloadTime` whatever it looks like. `Time` has to be the same as that, and `After` is a flourish once they're in, which
ends within about 0.1 s of firing, aiming, smacking, swapping or climbing. Guns loaded a round at a time go round it once for each. Power cards that reload faster play it faster.
`ReloadPlay.cs` keeps the time, `GunView.Reload.cs` draws it in first person, and `GunInHand.cs` shows others the moving parts and a smaller version of the rest. `ReloadTests` checks
that the times match and that parts end up where they belong.

### Hands stay out of things

Closed hands (`mitten_`, `hand_`) are posed round each gun in `guns.py`; `FRONTS` has where the left one goes under fronts that are too wide to reach round. The free left hand is fitted while
the game runs: `HandFit` moves the palm and elbow out of whatever's in the way and closes each finger until it touches. It knows the shapes from `solids.bytes` (`GunSolids`), so **run
`guns.py solids` after changing any gun** or anything the hand brings. Keys in `Reload.cs` can still ask for somewhere inside a gun, and then the hand is pushed a long way: use
`.Round(x, y, z)` to send it round the outside. `LooseHand.Flesh` is the shape of the palm, and has to be measured again if `arm_loose` changes.

## Having a look at one

`X` (up on a gamepad's d-pad) in first person turns the gun over and plays with it: `Inspect.cs` has one for each gun, as times, ways to hold it, parts that move and places the
left hand touches. It's only for show, so nothing is sent online and nobody else sees it. Firing ends it in the same frame, and aiming, reloading, smacking, swapping or climbing within about
0.1 s; running doesn't. `GunView.Inspect.cs` works out how far away the gun has to be to fit, and swaps the hands for ones that come off at the wrist (`hand_*` and `arm_bare`), so a wrist
never bends more than 26 degrees. The courses' pistol and sniper share a plain one. `InspectTests` checks that every gun has its own and that its parts and sounds exist.

## Adding one

1. An entry in `GunCatalog.All`, and in `Ladder` if Gun Game should have it.
2. A function in `art/scripts/guns.py`, named after the id, in `GUNS`. Moving parts are named after how they move (`Slide`, `Magazine`, `Pump`, `Barrels` and so on; see
   `GunModel.Move`). Run `python guns.py <id>`, then `python guns.py draw <folder> <id>` to look at it. For a two-handed gun also run `guns.py mitten_<id> hand_<id>`, which closes a left hand round it at its `Hold`.
3. A sound in `art/scripts/recordings.py`, and how loud it is in `GunSounds.cs`. Each gun is a recording of a real one, through `gun()`: pick the nearest in size. Never make a tone for it.
4. What its owner does with it on `X`, in `Inspect.cs`.
5. How it's reloaded, in `Reload.cs`.
6. Rigger Run > Rebuild Courses Scene, so the game has the new model and sound.
