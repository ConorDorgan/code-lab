# Game design

A 3D, low-poly, silly foot race for 2–8 friends online. The name is **Rigger Run**.

## Decided

- **Race:** everyone runs a parkour course at once. First to the finish wins the race.
- **Upgrades:** after each race every player is offered 3 random upgrades and keeps 1. The further back you finished, the better your odds of a rare one.
- **Match:** six races, courses harder and events busier each time, final worth double, then a podium. The upgrade choice picks for you after 20 seconds.
- **Computer rivals:** easy, normal or hard, up to 7 (5 by default in a race). They use the same movement, health, pick-ups and weapons as players, and skill changes their reactions, aim and how often they misjudge a jump. One that gets nowhere for 60 seconds moves to the next checkpoint. They aren't in the game yet: their choices are in `Rivals.cs`, and `race-tests/Scout.cs` can find its way along any course.
- **Not finishing:** the race ends 45 seconds after the winner finishes, and anyone still running scores nothing. How far they got still decides their place, and so their upgrade odds.
- **Moves:** everyone can run, jump, shove, dive, grab ledges and run along walls. The dive gains distance but ends in a belly slide you can't steer, and diving repeatedly is slower than running. Ledge grabs rescue near misses, and a shove knocks you off. You can also slide feet first, cancel it or jump out of it, and chain well-timed hops, all keeping your momentum.
- **Arena:** a second mode of short party shooters, alone with bots or online with friends. Shots from the hip land somewhere in a circle that grows as you move; aiming hits the middle. Its main game is **Power-Up Showdown**: rounds where everyone votes on the gun, and then picks one of three power cards, rarer the further back they came. See [ARENA.md](ARENA.md).
- **Wall running:** jump at an orange wall while moving along it. You rise a little, then sink, for up to 1.8 seconds and about 16 metres. Jumping pushes you off, so you can swap between facing walls. You can't use a wall facing the same way twice without landing.
- **Interference:** everyone has a short-range shove on a cooldown. In Unity it's a swing of the rubber chicken (`F`), or whatever they picked to look like it: a sword, a bat, a paint roller and six more, all the same in the rules. It lands 0.12 s after the button. The owner had its cooldown removed, in courses and arenas: another swing can start as soon as the last has landed, and Itchy Palms, which shortened it, isn't dealt. `ShoveRules` still decides who it hits and how hard. Unity runners also always carry a lasso: it aims itself at the nearest runner in front, up to 12 m away, trips them and pulls them over towards you. It rests for 8 seconds after a catch and 1.5 after a miss. A shield or a wall stops it. Single-use pick-ups on the course add bigger sabotage.
- **Dogs:** a big yard full of dogs that chase, duck, then lunge. Jump or sidestep the lunge and don't stop. It isn't a checkpoint.
- **Goblin:** two to four times a race he pops up or scurries in just ahead of someone, more often for the leaders and in later races. After a 0.7-second giggle he trips them (1.1 seconds down, 5 damage) and laughs at them. Jump, swerve or stop to get away; hit him and he sometimes drops a pick-up. A shield stops him.
- **Pick-ups:** boxes give one at random, and racers further back get stronger ones more often. You hold one (more with Big Pockets, Q switches). Banana, freeze ray, swapper, energy drink, giant fist, first aid kit, shield bubble, smoke bomb, party balloons, air horn, and weapons. A shield blocks one hit of any kind.
- **Where everyone is (Unity only):** online, the progress bar has a disc for each racer in their colour with their first letter (yours is cream with an arrow), and a running order under the course's name gives place, name and metres ahead (+) or behind (-), then their time once they finish. Discs that would overlap move apart, so in a bunch the metres are the exact figure. Knocked out is dimmed and says "Out"; whoever leaves is taken off. Solo has only your own disc and no list.
- **Big pick-ups (Unity only):** what a box gives goes by metres behind the leader, not place, and the gap is shown by the progress bar. It turns gold at 25 m, where the biggest start; at 60 m the chances are at their highest. All of them warn whoever they're after and can be avoided:
  - *Storm Curse* (25 m+): a cloud over one runner for 6.5 seconds. Each bolt marks its spot 0.9 seconds ahead, leads someone running straight, and knocks out. Keep changing direction.
  - *Meteor Shower* (25 m+): 5.5 seconds of marked meteors around the leader, 40 damage each.
  - *Homing Chicken* (15 m+): flies at the leader, 55 damage. Dodge as it dives, or swing at the right moment to send it back.
  - *Hot Potato* (8 m+): blows up after 9 seconds for 75 damage. Touch someone to pass it on; a checkpoint puts it out.
  - *Earthshaker* (8 m+): a wave of rock up the course that trips everyone ahead who doesn't jump.
  - *Rocket Ride* (40 m+): a ride of up to 95 m, always landing behind the leader.
  - For whoever is in front: *Trick Box*, a false box that punches whoever opens it, and *Magic Mirror*, which for 12 seconds returns the next curse to its caster.
  - Against dummies, curses go to the next one ahead. The rule "Dummies use curses on you" (off) has them fight back, for practising.
- **Storm:** a wall of cloud sets off 8 seconds after the race and follows everyone along the course. Inside it you lose health, faster the deeper you are. If it has passed your checkpoint, you respawn at one ahead of it and 5 seconds are added to your time.
- **Random events:** lightning (a marker, then instant death 1.25 seconds later), meteor showers, gusts of wind, moon gravity and butter rain. Everyone sees the same ones, and later races have more. A shield bubble stops lightning and meteors.
- **Health:** 100 points. Bites, hammers, shots and shoves take it away, and the less you have the slower you run, down to 65%. At zero you respawn at the last checkpoint. Every respawn gives full health, and it slowly comes back after 6 seconds without being hurt.
- **Difficulty:** hard. Even with nobody near you, a decent player should fall or run out of health three to five times a race.
- **Controls:** mouse and keyboard on a PC, and touch controls on a phone in the web version. The mouse always aims, right click aims down sights and left click uses what you're holding. F shoves, E dives, Ctrl or C slides or crouches, Q switches items and G fires the grappling hook upgrade. In Unity, T throws the lasso, and so does left click with nothing in your hands.
- **Weapons:** pick-ups like any other. Bow (3 arrows that knock you back), pistol (8 quick, weak shots), sniper (2 shots, 60 damage, a scope and a very slow walk while aiming) and rope spear (2 throws, up to 45 metres). Shots from the hip are less accurate, and walls and platforms stop them.
- **Drawing back:** the bow and the rope spear are held back with left click and let go to shoot, and a click alone does nothing. The bow takes 0.75 s to draw all the way and the spear 0.55 s. Further back is faster and so further, and for arrows harder too: 18 to 52 m/s and 5 to 16 damage. The arms, the string and the bow's limbs follow how far it is, in both views, and friends see it. The crosshair closes in and turns gold at the most. Falling over, swinging the chicken, switching or a menu lets it down without using it. Drawing doesn't slow you down, but aiming does. (`Race/Draws.cs` has the numbers.)
- **Rope spear:** it has to hit someone, as nothing locks on. Then it drags them to just in front of you. If it misses, the rope drops and that throw is gone. A shield pops it and a wall snaps the rope.
- **Scale:** big. Grass islands are mostly 25 to 55 metres wide with hills on them, and a course is 360 to 620 metres: about a minute for someone who never falls, and two to five for anyone else.
- **Obstacles:** lots of kinds, 17 besides the hammers, fans, dogs, sliding and crumbling platforms (`core/Runtime/Traps.cs`). Every course has a brutal stretch past halfway, so hard that someone far ahead can be stuck there while the rest catch up. It can always be done, and starts from a checkpoint.
- **Joining:** one player hosts and shares a join code, through PurrNet's free relay (it was going to be Unity's). If the host leaves, the match ends.
- **Engine:** Unity, as a download.
- **Look:** Super Battle Golf is the minimum standard, characters included. The current character style is approved.
- **Budget:** free. Models are made with Blender scripts in this repo.

## How the menus and HUD look

The idea is a rigging crew's kit made of toy plastic: bolted signboards, hazard tape, and thick leaning buttons that sink when pressed.

- **Colours:** ink `#14172e` for edges, plate `#2b3170` for boards, cream `#fff3da` for words. Yellow is the main thing to press, green starts, orange is friends,
  cyan is a side choice, red ends or removes.
- **Letters:** Bungee for the logo, headings and numbers. Kanit ExtraBold Italic for buttons and names, Kanit SemiBold for the rest. Both are under the SIL Open
  Font License, kept beside them in `unity/Assets/UI/Fonts`.
- **Shape:** everything has a thick ink edge. Anything to press also has a darker lip under it. Buttons and race panels lean, and boards that hold lists don't.
- **Moving:** screens slide in within about a third of a second and never make anyone wait. Whatever is selected gets a white ring and grows a little.
- **During a race:** panels stay in the corners, and key hints go once the player has used them.

## Settings

- Four pages: Screen, Graphics, Sound and Controls, from the title or a pause, with a mouse, keys or a gamepad (Q and E, or the shoulder buttons, change page).
- Whatever is selected explains itself in a line and says how much it slows the game. The scene stays in view, so each change shows at once.
- The owner wants no picture quality given up for speed. So everyone starts with High, however slow the computer, and nothing lowers it by itself.
- Quality is Low, Medium, High or Ultra. Changing one thing makes it Custom. Suggest finds what a computer runs smoothly and lists every change before making any.
- A new display mode, monitor, resolution or refresh rate goes back by itself after 15 seconds unless it's kept.
- Everything is kept on the player's computer. None of it changes a race for anyone else.

## Assumed, not yet confirmed

- Upgrades stack during a match and reset for the next one.
- Each course is one handmade section of 360 to 620 metres, played from the lowest hidden rating to the highest. `tools/maps.py` makes them.
- Every section can be finished with no upgrades.
- Every big grass island is a checkpoint. Falling respawns you at the last one you reached after about 2.5 seconds.
- You can't be shoved for 1.5 seconds after a hit or 2 seconds after respawning.
- Players pass through each other unless someone shoves.

## Still open


## Networking plan

Built in Unity, as described in [ONLINE_UNITY.md](ONLINE_UNITY.md).

- The host picks the setup and seed, starts each course, and decides finish times and points.
- Whoever is hit decides if it counted, with their own shield. Chosen by default, as it feels fair to them; the plan was for the host to
  decide. The owner can still choose, and it's easy to change.
- Pick-up boxes and dogs are each player's own for now.
- Each player moves their own runner with `Mover`, so movement feels instant. This trusts players not to cheat,
  which is fine among friends.
- Everyone builds the course locally from the seed, so the layout never needs sending.
- Send positions 60 times a second, packed together, and smooth between them by as little as each player's connection allows.

PurrNet replaced Unity's Relay on 29 December 2026, because its relay is free with no player cap under fair use, and Unity's allowance was unclear for a small group.
Unity's was last listed as 50 average monthly players and 3 GiB of traffic per average player, up to 150 GiB.
It isn't clear how much traffic a small group gets free, since averages for a few hours of play are well below 1.
Before relying on it, check [Unity's pricing](https://unity.com/products/gaming-services/pricing) and measure real traffic.
