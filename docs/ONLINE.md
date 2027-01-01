# Playing online in the browser

A stopgap so friends can race from a link until the Unity version exists. Up to 8 players, PCs with mouse and keyboard, and phones with touch controls.
It's a static page (GitHub Pages) and the players' browsers talk to each other directly, so it costs nothing to run.

## How it works

- **Connecting:** WebRTC through PeerJS 1.5.x and its free public broker, loaded from jsdelivr only when someone hosts or joins.
  One player hosts and gets a 5-letter code (no vowels, 0, 1, I or O). The peer id is `footrace-` plus the code. The link is the page with `?join=CODE`.
  Everyone connects to the host only, and the host passes messages on. If the host leaves, the match ends.
- **Your own computer runs your runner:** movement, health, falls, dogs, storm, events, goblin and item boxes. Everyone builds the same course from the
  same seed. Others are `Ghost`s, drawn from the positions they send. This trusts players not to cheat, which is fine among friends.
  It differs from the Unity plan, where the host decides hits.
- **Hits go to whoever is hit:** when your shot, shove or banana hits a ghost, `Ghost.hit()` sends a message, and that player's own game applies it with its own
  shields and immunity. The same goes for `pull` (ropes) and `place` (the swapper).
- **The match runs on every computer in step:** each has its own `Match` with the same seed and players in the same order, and only applies what the host sends
  (finish times, the end of the race with everyone's progress, and upgrade picks), in the host's order.

## Messages

Plain JSON objects with `t` for the type. `from` is a player id, set by the host, never trusted from the sender. Anything malformed, unknown or over 4 KB is ignored.

| t | Sent by | Fields |
|---|---|---|
| `hello` | joiner to host | `name`, `v` (protocol version, 1), `b` (the site's build, a short hash of its files). A different `v` or `b` is refused with `version` |
| `no` | host to joiner | `why`: `full`, `started` or `version`. The host closes the connection half a second later, so this arrives |
| `room` | host to all | `players: [{ id, name, colour }]`, `you` |
| `start` | host to all | `seed` (a string of digits), `players` (ids in order) |
| `ready` | each to host | `race`: this player's course is loaded |
| `go` | host to all | `race`: start the 3-2-1 now |
| `next` | host to all | `race`: load this race (its course), and wait at the start for `go` |
| `at` | each to all | 20 times a second: `s` (sequence number), `p` [x,y,z], `v` [x,y,z], `f` (facing, radians), `a` (animation name), `h` (health 0 to 1), `o` (bits, added up: 1 open, 2 gone, 4 grounded, 8 frozen, 16 shielded, 32 floating, 64 boosted; at most 127), `i` (item id or null) |
| `hit` | attacker to victim | `to`, `k` [x,y,z] knockback, `d` damage, `s` stun, `m` immunity |
| `pull` | attacker to victim | `to`, `v` [x,y,z], at most 20 a second |
| `place` | swapper to victim | `to`, `p`, `v` |
| `effect` | attacker to victim | `to`, `name`, `time`. `name` is `frozen` (`time`: seconds frozen), `touch` (`time` 0: they're hit by something that does nothing else, so their shield decides) or `drop` (`time` 0: the air horn knocked their pick-up out of their hands) |
| `show` | each to all, except the sender | `kind`, plus what it needs (see Shows). It hurts nobody: it's only something for others to see and hear |
| `done` | each to host | `race`, `time`, `penalty` |
| `finish` | host to all | `id`, `time`, `penalty` |
| `end` | host to all | `race`, `progress: { id: 0 to 1 }` |
| `pick` | each to host, then host to all | `id`, `index`. The host may send it for a player: the id is kept if it is a player's, otherwise it is the host's |
| `left` | host to all | `id` |
| `ping` | each to each link | nothing. Sent every 2 seconds. A link that hears nothing for 15 seconds counts as closed. Never passed on |

## Clocks

Platforms that move, hammers and bananas run on the course's clock. Online, that clock starts at `begin()` (the countdown's start) and counts
real time: each frame runs the ticks that are due, at most 30, so a slow or hidden computer catches up instead of falling behind.
Before `begin()` the course stands still at time 0. Without online, the clock runs from when the course was made, as before.

## Shows

A `show` is sent by the computer of whoever did the thing. It's only drawn and played on the others; nobody is hit, moved or changed by it.
Each kind has its fields in `ghost.js` (`Online.seen`):

- `use` { `item`, `p` [x,y,z], `d` [x,y,z], `to`? }: any pick-up but a banana. The others play its sound and see its look (freeze beam, fist, horn ring, swap puff, heal puff). Smoke makes a real cloud at `p` on every computer, which blocks aiming like a local one.
- `banana` { `n`, `p` }: a real banana on every computer, with `n` unique for its owner. Each computer trips only its own runner on any banana, and then sends `slip`.
- `slip` { `owner`, `n` }: that banana is gone everywhere.
- `shot` { `w`, `p`, `v`, `to`? }: a tracer, arrow or bullet, with its flash and sound, stopping at platforms. A rope spear (`w` rope_spear) is a line from the thrower to `to` until `rope` says it's over.
- `rope` { `over`: true }: the rope spear is over. It also ends by itself after ROPE's longest time.
- `shove`: the whoosh. In Unity it also swings what they hit people with, which is part of their look (protocol version 7), and `Shown.Smack` is the sound when that lands.
- `Shown.Lasso` and `Shown.Caught` (Unity only, protocol version 5): a lasso thrown, with who at and which way, and the catch. The thrower's computer decides the catch and sends the hit like any other, so a shield still stops it.
- The rope spear (Unity only, protocol version 6): `Shown.Shot` without `To` is the throw, and flies like an arrow. A second one with `To` is the catch, and the rope is then to them until `Shown.RopeOver`. `Looks.Drawing` says they're holding a bow or spear back. How far isn't sent, as it takes everyone as long.

## Random events

The storm, lightning, meteors, wind, dogs and goblin act on each player's own runner only. Friends don't see them, and aren't struck or tripped by them.
Each computer runs its own; they aren't sent.

## The match, step by step

- `start` (the seed) makes everyone's match. `next` loads a race (its course, for the players still in the room). When every present player has loaded, the host sends `go`, which starts the countdown. The host sends `go` anyway after 25 seconds.
- A player who leaves is out of the next race onwards: they get no runner, and count as not finished. The host gives them index 0 straight away in every draft.
- Racing: `done` reaches the host, which sends `finish`. The first finish starts a 45-second limit on the host's clock, and `end` goes out when the limit is up or when everyone still here has finished. `end` carries each player's progress, from 0 to 1.
- Results come up 2.5 seconds after `end`, and the cards 8 seconds after the results. The draft clock (20 seconds) starts with the cards: after 20 seconds each computer picks at random for its own player, and the host picks index 0 for anyone still picking after 25 seconds.
- When everyone has picked, the host sends `next` four seconds later.
- The course stops when the race ends: nothing is sent or heard, and it stays on screen behind the results and cards, still for the picks, until the next race or the podium.
- Storm is on in every online race. Nothing else from the editor (runner upgrades, rivals, skill) reaches an online race.
