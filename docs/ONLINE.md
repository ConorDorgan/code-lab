# Playing online in the browser

A stopgap so friends can race from a link until the Unity version exists. Up to 8 players, PC only, mouse and keyboard.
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
| `hello` | joiner to host | `name`, `v` (protocol version, 1) |
| `no` | host to joiner | `why`: `full`, `started` or `version`. Then the host closes the connection |
| `room` | host to all | `players: [{ id, name, colour }]`, `you` |
| `start` | host to all | `seed` (a string of digits), `players` (ids in order) |
| `ready` | each to host | `race`: this player's course is loaded |
| `go` | host to all | `race`: start the 3-2-1 now |
| `next` | host to all | `race`: load this race (its course), and wait at the start for `go` |
| `at` | each to all | 20 times a second: `s` (sequence number), `p` [x,y,z], `v` [x,y,z], `f` (facing, radians), `a` (animation name), `h` (health 0 to 1), `o` (bits: 1 open, 2 gone, 4 grounded, 8 frozen, 16 shielded), `i` (item id or null) |
| `hit` | attacker to victim | `to`, `k` [x,y,z] knockback, `d` damage, `s` stun, `m` immunity |
| `pull` | attacker to victim | `to`, `v` [x,y,z], at most 20 a second |
| `place` | swapper to victim | `to`, `p`, `v` |
| `effect` | attacker to victim | `to`, `name`, `time`: such as frozen |
| `show` | each to all | `kind`, plus what it needs: something for others to see or hear, such as a shot or a banana |
| `done` | each to host | `race`, `time`, `penalty` |
| `finish` | host to all | `id`, `time`, `penalty` |
| `end` | host to all | `race`, `progress: { id: 0 to 1 }` |
| `pick` | each to host, then host to all | `id`, `index`. The host may send it for a player: the id is kept if it is a player's, otherwise it is the host's |
| `left` | host to all | `id` |
| `ping` | each to each link | nothing. Sent every 2 seconds. A link that hears nothing for 15 seconds counts as closed. Never passed on |
