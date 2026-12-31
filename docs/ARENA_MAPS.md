# Arena maps

Six arenas for 4 to 8 fighters. Pictures of each from above are in `art/previews/arenas`.

| Id | Place | How it plays |
|---|---|---|
| `meltdown` | A foundry round a pit of lava | A slab on chains over the melt is the power position; run walls either side of the pit, furnaces to climb, decks at both ends |
| `toy_box` | A toy chest in a bedroom at night | A castle in the middle, reached along rulers and a shelf; a toy train is the low lane |
| `topping_out` | The unfinished top of a tower at sundown | Open edges and a hole in the floor; run walls hang over the drop |
| `deck_cargo` | A container ship in a harbour | Two lanes past stacked containers, and run walls out over the sea |
| `clock_tower` | Inside a great clock | The smallest and tallest: floor, balconies and a top bridge |
| `crystal_hollow` | Islands in a cavern | Bridges, gaps and run walls round a middle island |

## What a runner can do

Measured with `RunnerBody` (`race-tests/Arena/Maps/MeasureTests.cs`). Lay maps out with these.

| Move | Reach |
|---|---|
| Standing jump | 5.75 m far |
| Running jump | 6.8 m far |
| Slide jump | 8.16 m far |
| Any jump | 1.85 m high, 0.85 s |
| Jump and climb a ledge | 3.45 m high |
| Slide | 11.4 m, up to 10.5 m/s |
| Wall run | 16.6 m |
| Run | 8 m/s |

A riser of exactly 0.3 m stops a runner because of rounding, so stairs use 0.28.

## Making a map

A map is a method in `ArenaMaps` (`Race/Arena/Maps`) that fills an `ArenaMap` through `ArenaBuilder`: `Solid`, `Span`, `Slab`, `Run` (a wall to run along), `Stairs`, `Post`, `Rail`, `Spawn`, `Health`, `Gun`, and `Twice`, which makes the same again turned half way round with the teams swapped. Add it to `ArenaMaps.All`.

- Keep rails at least 0.55 m in from an edge, and take posts up into the deck they hold. Otherwise they make ledges people get stuck on. `NoLedgeIsATrap` checks this.
- `HalfWidth` and `HalfLength` stop people at the outer walls. For an open map leave them at 40.
- Set `HasLava` if it's lava below. Otherwise it's a drop.

`MapTests` checks every map in `All`: spots on open ground, teams apart and out of sight of each other, views under 47 m, quick paths, and a bot going from every spawn to every spot.

## Finding the way

`new ArenaPaths(map, run)` works out where people can stand and how to get between those places: walking, steps, drops, jumps and climbs. `Find`, `Nearest`, `Anywhere`, `Straight` and `Ground` don't allocate. It isn't for more than one thread at a time. `ArenaWalker` follows a path with a `RunnerBody`: call `Go(place)`, then give the body `Step()` each tick.

## How it looks

`ArenaMapView.Show(map, run)` draws a map, `Draw(dt, camera)` moves it on each frame, and `Clear()` takes it away and puts the light back as it was.

An `ArenaDress` for each map turns every box into something by its `Look`, builds the place round it, and sets the light, haze and sky. Everything still goes into one mesh, everything out of reach into another, and moving parts have their own. Lamps are worked out into the corners of the mesh, since the game has only the one real light.

`Arena.shader` draws planks, bricks, plates, tape and the rest from where a point is, so there are no textures to make. The number of each is in `Grain`. Orange zigzags always mean a wall to run along.

Dressing must stay within about 10 cm of its box at body height, or people hide in things that don't stop shots.
