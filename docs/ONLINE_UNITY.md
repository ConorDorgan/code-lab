# Playing online in Unity

Up to 8 friends play together, on the courses or in the arena (what's different there is in [ARENA.md](ARENA.md#online)). One hosts and gets a five-letter code, the others type it in.

**Two real computers have not been tried yet.** Everything below was tested with several players in one editor, over the real relay.

## Who decides what

- **Your own computer runs your runner.** Everyone builds the same course from the host's setup. The others are `Ghost`s, drawn 0.1 s behind from the positions they send.
- **Whoever is hit decides if it counted**, with their own shield and the moment's safety after a hit. The attacker's computer only sends it. This was chosen by default, because
  it feels fair to the person being hit. The owner hasn't been asked. To let the host decide instead, change `Ghost`'s "What this player does to
  them" and `OnlineRace.Hear`: nothing else knows. It trusts friends not to cheat.
- **The host moves the match on:** next course, go, finish times and the end. Those orders reach everyone in the same order. If the host leaves, the match ends.
- **Nobody can pause the race.** Behind the pause menu your runner stands still and can be hit.
- Big pick-ups: `Use` names the target and every computer starts the same curse. The target's own computer then picks each strike (`Strike`), says when one is sent back (`Reflected`), passed on (`Passed`), over (`Fizzled`) or has blown up (`Blew`), and tells the caster what it did (`Got`, `Finished`). `Looks` carries riding a rocket and holding a mirror. Message version 11.
- Dogs and pick-up boxes are separate for each player. Crumbling platforms fall when anyone stands on them, and a false pane of glass breaks for everyone when anyone treads on it. Which panes hold comes from `OnlineRace.Seed`. Every other obstacle only goes by the race's clock, so nothing is sent for it.

## Where it is

| File | What it does |
|---|---|
| `Race/Net/Message.cs` | Every message, in bytes. Reading never throws: anything malformed, too long or out of range is refused |
| `Race/Net/IWire.cs` | What a connection has to be able to do |
| `Race/Net/Room.cs` | The room: codes, names, colours, looks and loadouts (`Say.Wear`), ping, who may say what, and every way it can go wrong (`ILobby`, which the menus use) |
| `Race/Net/OnlineMatch.cs` | The match in step: loading, countdown, finish times, points, the next course |
| `Race/Net/OnlineRace.cs` | One race: says where you are, does what the others send |
| `Race/Net/Ghost.cs` | Someone else's runner |
| `PurrWire.cs` | The connection, through PurrNet's relay. The only file that knows about PurrNet |
| `Online.cs` | Has `Game` load and run each course when the match says so |
| `GhostView.cs` | Draws a friend: look, name, animation, health, what they hold. `Tumbles` makes them go limp, from one bit in their messages |

**Upgrades:** every computer rolls the same offers for everyone from the match's seed, so they're never sent. A player asks for one with `Pick`, and it's theirs when the host tells everyone
with `Picked`. There are 5 seconds to see the results and 20 to choose, then the host picks at random for whoever hasn't. The next course starts 3 seconds after the last pick.

Everything in `Race/Net` is without Unity. `dotnet test tests-online` plays whole matches with it over a pretend network that delays, loses and reorders messages.

## What a `Show` can be

Sent by the computer of whoever did the thing. It hurts nobody: it's only something for others to see and hear (`OnlineRace.Seen`).

- `Use`: any pick-up but a banana. Smoke makes a real cloud on every computer, which blocks aiming.
- `Banana`, `Slip`: a real banana on every computer, numbered by its owner. Each computer trips only its own runner, then says it's gone.
- `Shot`: a tracer, arrow or bullet. For the rope spear, without `To` is the throw, and with it is the catch. The rope is then to them until `RopeOver`. `Looks.Drawing` says they're holding a bow or spear back.
- `Shove`, `Smack`: the swing of what they hit people with, and the sound when it lands.
- `Lasso`, `Caught`: a lasso thrown, and the catch. The thrower's computer decides the catch and sends the hit like any other, so a shield still stops it.

## Rules it keeps

- The host writes who a message is from; what the sender says is ignored. Only the host can give orders, and hits only go to the player they're for.
- At most 4 KB a message and 240 messages a second from anyone. The rest is dropped.
- Everyone needs the same version of the game, `sections.txt`, arena guns and arena maps, or they're told so when joining. **Raise the version in the player settings whenever rules or physics
  change**, because only those files are checked by themselves.
- Positions go 20 times a second and may be lost. Everything else always arrives, in order.
- Race time is the real clock, so a slow computer catches up rather than falling behind. After 15 s of silence someone counts as gone, and after 25 s the race starts without
  whoever is still loading.
- Names are cut to 16 letters with no markup. Nobody sees anyone's address, since everything goes through the relay: leave `attemptDirectConnection` off.

## Before sharing a build

Without a linked project PurrNet uses its shared test relay, which promises nothing. Only the owner can link one: in Unity, **Tools > PurrNet > PurrServices**, sign in, make a free
project and link it to Player Builds. No code changes.
