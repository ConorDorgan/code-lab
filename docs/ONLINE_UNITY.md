# Playing online in Unity

Up to 8 friends play together, on the courses or in the arena (what's different there is in [ARENA.md](ARENA.md#online)). One hosts and gets a five-letter code, the others type it in.

**Two real computers have not been tried yet.** Everything below was tested with several players in one editor, over the real relay.

## Who decides what

- **Your own computer runs your runner.** Everyone builds the same course from the host's setup. The others are `Ghost`s, drawn a moment behind from the positions they send (see *Delay* below).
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
| `Race/Net/Link.cs` | One line between the host and someone: packs what can be lost into one packet a frame, and repeats what can't |
| `Race/Net/Track.cs` | Where someone else is shown, from the positions that have come |
| `Race/Net/Room.cs` | The room: codes, names, colours, looks and loadouts (`Say.Wear`), ping, who may say what, and every way it can go wrong (`ILobby`, which the menus use) |
| `Race/Net/OnlineMatch.cs` | The match in step: loading, countdown, finish times, points, the next course |
| `Race/Net/OnlineRace.cs` | One race: says where you are, does what the others send |
| `Race/Net/Ghost.cs` | Someone else's runner |
| `PurrWire.cs` | The connection, straight to the host, or through PurrNet's relay. The only file that knows about PurrNet |
| `Race/Voice/*.cs` | Voices, without Unity: the microphone made ready (`VoiceIn`), Opus (`VoiceCodec`), put back in order (`VoiceLine`), what's happening to someone (`VoiceMood`) and the sound of it (`VoiceFx`) |
| `Voices.cs`, `VoiceList.cs` | The real microphone and speakers, the talk key, and who's talking |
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
- At most 4 KB a message and 300 messages a second from anyone. The rest is dropped.
- Everyone needs the same version of the game, `sections.txt`, arena guns and arena maps, or they're told so when joining. **Raise the version in the player settings whenever rules or physics
  change**, because only those files are checked by themselves.
- Positions go every tick (60 times a second) and may be lost. Everything else always arrives, in order.
- Race time is the real clock, so a slow computer catches up rather than falling behind. After 15 s of silence someone counts as gone, and after 25 s the race starts without
  whoever is still loading.
- Names are cut to 16 letters with no markup. The host and each guest can see each other's internet address, since they connect directly. The owner
  chose that on 1 January 2027, for games between friends. To hide addresses again, set `attemptDirectConnection` to false in `PurrWire`.

## Delay, and bad connections

This is made to hold up when someone's internet is very uneven.

- **Everything goes at the end of the frame it happened in** (`Game.LateUpdate`, `Room.Flush`, `IWire.Flush`). PurrNet keeps what's sent until it's next pumped, so without this
  each leg took a frame longer.
- **`Track` decides how late to draw someone**, from 0.03 to 0.06 s on top of the time messages take, by how late and how far apart 96% of theirs came. It stops
  at 0.06 on purpose: waiting out a Wi-Fi freeze of 0.2 s or more kept everyone far behind all the time, to hide something that happens now and then. It's worked out for each player
  on each computer, so one bad connection doesn't hold up the others. Through a gap they carry on the way they were going for up to 0.25 s, and then ease to where they really are.
- **`Link` repeats whatever has to arrive** (hits, orders) 0.02, 0.06 and 0.13 s later in the packs of positions. The first copy counts, once, in order. Waiting for the sure channel
  to notice a loss takes over two round trips.
- **Silence is allowed for 15 s** (`Room.Silence`). PurrNet hangs up after 5 by itself, so `PurrWire` raises that. The relay was seen to put up with 12. After that the match goes on without them, and they can get back in (below).
- **Guests connect straight to the host** (`attemptDirectConnection`). The relay introduces them, which takes about 0.1 s, and then only carries the room's comings and goings. Some
  routers don't allow it: after 5 s (`DirectWait`) that guest goes through the relay instead, and the others stay direct. The game's log says which
  (`Online: connected straight to the host`). Guests still reach each other through the host.
- **The host opens the room on the nearest relay.** PurrNet takes the first to answer one try, and once picked one across an ocean. `PurrWire` tries each three times and goes by its best,
  starting when Play online opens (`Prepare`), and waits at most 4 s.
- **The best connection should host**, since everything passes through the host.
- Velocities and angles take two bytes each, and the host sends each guest one packet a frame.

`DelayTests` measures this over the pretend network, and keeps it from getting worse. How far behind others are seen, in ms:

| | Before | After |
|---|---|---|
| Good connections, between guests | 184 | 81 |
| Good connections, with the host | 134 | 47 |
| Bad connection, between guests | 281 | 200 |
| Bad connection, with the host | 175 | 114 |
| Real relay, four players in one editor, between guests | 234 | 155 |
| Real relay, with the host | 160 | 100 |

Direct connections take the trip to the relay out of that. In one editor, where there's no distance left, that leaves about 30 ms with the host and 40 ms between guests. Between two homes, add
the time it takes to get from one to the other.

On lines that are bad or freeze for up to 0.4 s, the biggest jump in a frame went from 0.47-1.45 m to about 0.33 m (0.15 m is a running step).

## Voices

- `Say.Voice` is 20 ms of Opus, about 60 bytes, 50 a second while someone talks. It can be lost and is never repeated. The host passes it to everyone else, in the waiting room and in matches, at most 75 a second from each. Message version 15.
- Nothing is sent, and the microphone is off, unless there's someone else in the room (or they're trying their own voice in the settings). By default it's only heard while B is held.
- `VoiceLine` waits 0.05 s before it plays someone, and up to 0.24 s for a connection that stutters. A lost piece is filled from the rough copy the next one carries.
- **The effects are added by whoever is listening**, from what their own game knows about the speaker, so nothing about them is sent. `VoiceMoods.Of` says what's happening to someone, and the first match in `VoiceMoods.All` is what's heard. To add one: a flag in `Plight`, a line in `Of`, and a `VoiceMood` in `All`. The tests then check that it's loud enough, never clips and dies away.
- Without anything happening it's the place: the cave on every course, a hall in most arenas, a helmet radio on the moon base. Further away means more echo, never silence.
- `VoiceFx` and `VoiceLine.Read` run on the sound's own thread: no garbage, and nothing from Unity. One voice takes about 3% of a processor core.
- [Concentus](https://github.com/lostromb/concentus) 2.2.2 is Opus in C#. At 24 kHz its widest setting comes out silent, so `VoiceCodec` stops at wideband (8 kHz), which is also what its loss repair works in.
- Settings > Sound > Hear yourself plays every effect on your own voice. `Voices.Instead` takes a made-up voice in place of the microphone, for tests in the editor.

## Getting back in

Someone cut off gets their own seat back: same name, colour, points and upgrades. `tests-online/RejoinTests.cs` covers it.

- **By itself** (`LobbyStatus.Rejoining`): the game dials the same code again for 90 s (`Room.RejoinFor`), a try every couple of seconds. This works in a match, on the results and in the waiting room.
- **By hand**: after that, or after the game was closed, Join a friend already has the last code filled in. It works as long as the room is open.
- **Who it is** goes by a private random key (`Comfort.RoomKey`, `Say.Key`) that only the host is sent, not by name. A stranger still can't join a match that's going on.
- **Catching up**: the host keeps every order of the match with its time. Whoever's back gets a copy of the start (`Say.Resume`), then those orders (`Say.Past`), and goes through them without showing them up to the current course or round. That one starts at the time it has really got to.
- **In a race** they start from the last checkpoint before where they were last seen, or keep their finish if they had one. Until then the others see them as gone, and the race doesn't wait.
- **In the arena** a bot has been playing for them, and hands over with its score.
- **If the host is cut off** the match is over, because the host runs it.

## Before sharing a build

Without a linked project PurrNet uses its shared test relay, which promises nothing. Only the owner can link one: in Unity, **Tools > PurrNet > PurrServices**, sign in, make a free
project and link it to Player Builds. No code changes.
