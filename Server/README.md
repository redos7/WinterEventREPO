# Native Cabaret backend

For 2.34.1, update all clients and the native world together. The Aurora Loom server now checks both the run and the sweep on each press. Older clients lack these fields. The map and the Luxon adapter are unchanged from 2.34.0.

For 2.34.0, deploy the rebuilt native world and matching `data/cabaret.json` together. All players need the 2.34.0 client for the Aurora Loom workshop and controls. Its four stations use the existing quest interaction protocol.

For 2.33.3, rebuild and restart the event server with the matching `data/cabaret.json` and 2.33.3 mod. The server checks the surface supporting each rolling snowball. The mod uses the same rule for motion and powder spray. See [quest rules](QUEST.md).

The mod client and native server source live in this same repository. Rust with PhysX
owns the Cabaret world; the C++ Luxon adapter only routes authenticated human
inputs, manages rooms/admissions and transports server snapshots. No Unity,
Mono, Wine or game DLLs run in the backend. The server is not a Photon actor.
There are 60 human slots; MasterClientId=-1 is an authority marker, not a player.

## Players and quest rooms in 2.33.0

Ship the updated mod, Rust world and native adapter together. The adapter sequences unreliable movement frames
for each recipient. The client measures gaps in the last 10 seconds, up to 200 frames, after at least 20 sequence
positions. Late frames fill gaps. Three seconds of silence restarts sampling.

Worlds advertising `packet_loss` accept optional `loss` on the existing ping report, in thousandths from 0 to 1000.
The client reports every three seconds. Missing or expired readings display as a dash, including when the adapter
does not send sequence numbers. Readings expire in the world after ten seconds. The number describes client-reported
downstream movement delivery. Voice, reliable commands and upstream traffic are outside this measurement.

See [Quest evening](QUEST.md) for the telegraph, drawer streaks, mirror plates and how a run handles a departure.

## Train tickets in 2.32.2

Install the updated client, Rust world and `Server/data/cabaret.json` together. The map adds the oak counter surface
and a shorter clock housing. The existing adapter forwards both ticket actions. Rooms advertise `train_ticket`.

The booking window accepts `festive_buy` with `physical: true` and `kind: 5` for one coin. It checks reach,
stock and all three delivery spots before charging. The six physical tickets follow the existing rules for loose
goods, including automatic cleanup, storage, and dropping on disconnect. The clerk's stamp follows `festive.ticket_at`.
The free Winterglass puzzle runs independently.

Use `festive_use` with the ticket's prop id and kind for `store`, `take` or `activate`. An inventory ticket must come
out of its slot before use. Only a sole holder outside the quest wing can redeem it. The server assigns a free
berth on the excursion train and consumes the ticket in the same action. `train_full` leaves it in the holder's hand.
A gift with kind 5 still means a drink and uses the separate gift-slot path.

## Latency and delivery

The world still runs at 50 Hz. Build the world, `ServerHost/adapter`, panel and
mod together for all improvements. Existing clients can use the updated server.
The adapter checks the worker's `bridge_delta` capability before requesting a
conditional sample or direct action result. Active rooms sample within a 10 ms
polling interval when the bridge is free. Empty rooms check once a second.
Joins and control changes wake a room, and a full sample at least every five
seconds covers changes outside the tick and revision counters.

- Turning with more than two queued commands for 600 ms starts recovery. The
  world skips superseded steering samples while preserving changes in movement,
  posture and train coordinates. It still checks each simulated step against
  the map. The client retains a pending jump for up to 20 commands (400 ms).
- On a room advertising `native_direct`, clients can include a `receipt` number on
  an action. The adapter returns it on event 189 or on worker rejection in event
  181. Accepted cosmetic values and requested ledger pages go to the sender
  immediately. Room changes still travel on the shared reliable stream.
- Clients opting into `sparse` in their patch handshake can receive replacements
  of individual quest, screen and activity fields, plus indexed quest rooms.
  Event 190 still supplies the initial baseline. Refreshes become eligible after
  20 seconds per player, with at least 300 ms between routine sends per room.
  Under load a refresh can wait longer. Owner event 186 carries jump support
  and held prop samples. Unusually large hand samples fall back to event 188.
- Checkpoints and panel files use separate workers. A pending write can be replaced
  by a newer snapshot. The world retries failed saves and flushes on orderly shutdown.
  The panel reads `control/summary.json` at up to 4 Hz. Full diagnostics in
  `control/state.json` update about once a second, and the list RPC samples on demand.

For latency investigations compare the ten-second `world_latency` and
`NATIVE net` logs. `tick_late_us` measures scheduling delay, `step_us` measures
simulation time and `save_io` records background write time and errors. Input
counters cover currently connected players. Check `max_depth_ticks`,
`max_backlog_ms`, `rollbacks` and `drops` alongside the adapter's `missed_ticks`,
`max_gap_us`, `max_reply_us` and `shed`. Delivery rates are event payloads and
exclude packet overhead, voice and film service traffic.

Run `cargo run --release --locked --example bench_capacity` from `Server/` for
the world benchmark with numbered commands, a hunt, a boiler team and held
props. Measure network latency separately with connected clients. For adapter
tests see the build instructions in `ServerHost/adapter/tests/`.

## Market photo booth

Run the matching client and native world with the existing adapter. When a guest chooses to save a
portrait, the client sends the server a 1600 × 1200 JPEG. The world stores the image and a matching
JSON file under `<private-state-dir>/photos/` with generated filenames, directory mode 0700 and
file mode 0600. The JSON records `taken_at` in Unix seconds and `names` in photo order, left to
right. Each matching `heads` entry is an integer `[x,y]` in pixels measured from the top left of
the image to the top of the guest’s head or hat. The gallery places each name above that point.
The JPEG itself has no name labels. Older portraits may lack head positions.

The world records visible guests on the rug at the shutter tick. Only the server supplies names.
The first packet may include up to 12 `[actor,x,y]` hints for costume details. The server checks
these against the guest’s position and pose, estimating missing or implausible points from the
booth camera. Game snapshots carry only the last successful shutter stamp per actor in `photo_archive`.

The separate landing-page service can publish saved portraits and guest nicknames. Run it as the
world account and point `REPOMODS_WORLD_DIR` at the private state directory. Keep that directory
outside the web root. Tell guests that saving a group photo shares the picture and all participating
nicknames. Setting `public_names` to false hides names and head positions on the landing page.
To withdraw a portrait, remove its JSON file first, then its matching JPEG.

An upload must start on the rug during the six-second review. It may finish after the guest walks
away. The server accepts up to three in-progress pictures per guest and sixteen per room. Each is
limited to 512 KiB and 65 seconds. Leaving the room clears partial transfers and receipts. A worker
checks the JPEG and publishes the caption last. The server acknowledges the save after both writes.

The directory holds up to 2,048 photo pairs across all rooms (at most 1 GiB of JPEGs). The server
never deletes old photos to make space. Move files out and restart the world to recount available
slots. If the directory is full or unsafe at startup, the world logs `photo_archive_unavailable`
and runs without archiving. A running server logs `photo_archive_full` when it uses its last slot.

## Movement by the tick in 2.24.0

Update the world, the transport and the clients together; older clients keep the latest-sample input and work as
before. The world advertises `tick_input`. A client that sees it sends, with every input, its own numbered 20 ms ticks
not yet acknowledged (`input.cmds`: `first` and runs of `[x, z, yaw, vertical, flags, count]`, flags 1 jump, 2 crouch,
4 sprint; at most 64 per packet, the 2.24 client sends the newest 10). The world runs exactly one tick per step through
a short queue (`src/commands.rs`) and appends to that player's own motor row (owner event 186) two values: the number
of the newest tick it ran with none unconfirmed before it, and 1 when the step ran that very tick. The transport relays
the row unchanged.

The queue is kept as short as the arrival jitter allows: when for a second it never ran low, it gives a tick back, at
a standstill by dropping an idle tick, and while walking on open level ground by running two equal ticks in one step
(the world carries the body one tick on, as the client did). A tick that is late is run on a guess (the last one, no
press); if it comes as guessed it counts as run there, otherwise the player is put back as it was before the guessed
step and the ticks run again as asked. Others then see that player step back by those steps. `RED_PLAYER_TRACE=1`
logs every step (`PLAYERTRACE C`: wall, tick, tick run, own, at rest, waiting, merged, guesses, undone) and each undo.

Lumps of snow let go out of a hand at rest on another stick in the first step, also a head set straight back on a
snowman (2.24 snow). The 2.24 transport sends physical results (snow, snowmen, drinks, festive, knock-downs) on the
next poll instead of the 200 ms state cadence, within a per-receiver byte budget.

## Physical festive items in 2.23.0

Update the world and its clients together. The world advertises `festive_props` and appends reserved prop IDs after the existing drinks and snow. It uses the current transport's `festive_buy` and `festive_use` actions. Keep the existing production transport, map and save directory.

An order with `physical: true` places one item at a free serving position on the counter. The world publishes purchased units in `festive.items`. Each row records `prop`, `kind`, `owner`, `slot`, `toasted`, `roast_start` and `world_tick`. The last field is the earliest valid motion sample after a unit appears in the world. A unit in the world has owner 0 and slot -1. A stored unit belongs to one actor and one stock inventory slot (0–2).

`festive_use` accepts modes `store`, `take` and `activate` with the item's kind and prop ID. Storage and retrieval also carry the slot. These actions use the same grab and motion stream as drinks. The world checks possession, free space for retrieval, fire proximity while cooking, and sparkler burn time. Dropping a lit sparkler leaves it burning on the prop. Leaving the room drops stored physical purchases. Older clients' bag purchases and shortcuts retain their existing behaviour.

Sparklers have no limits (`free_sparklers` in `implemented`, `src/sparklers.rs`): `use` lights one out of the bag anywhere, one burns in each hand, a third puts the oldest down, and `plant` puts the one last lit where its holder looks. All that burn out of a bag are in the top-level `sparks`, short: `[id, guest, start, ticks, hand]`, and for a planted one (hand 0) its foot in centimetres and its way in hundredths after that. `festive.events` tells older clients of the newest one of each guest. They take no room in the bag and the stall never runs out. The only guard is technical: 64 burning at once for one guest.

The host's gifts of them have none either (`free_gift_sparklers`, 2.36.1): `take` with a slot and no prop puts a gifted sparkler straight into the hand (`bags`: `held` 1), not into the world, so nobody waits for one of the three props of the gift pool; with something else out of the bag in the hand it goes into the bag. A gift that finds the three slots full goes into the bag. A bought one put away comes out as its prop, and into the hand where there is no room before the eyes. The save holds six gifted ones a name in `gifts`, as an older world reads it; what is beyond that is in the side file (`sparklers` in `worlds.estate.json`).

A spill or splash that meets a mouth is drunk (`src/mouthful.rs`): the drink's `gulp` says by whom and how many of the sips that were left; older clients see the ordinary spill.

## Physics sync in 2.22.1

The Rust world includes the held or recently released object's pose and velocities with the player's applied input sequence. The transport must preserve the player row in owner event 186. Observers continue to use the existing NP01 stream. [The wire format and fallback](PROPS.md#wire) are documented for adapter maintainers.

Worlds with the `throw_aim` capability accept a throw with a prop index, an observed server tick, yaw and pitch at release. The world validates the hold and freshness, then computes the launch speed and rotation from its own state. Existing clients can still send a strength-only throw. Use the existing production transport with the 50 Hz PhysX motor profile and support for prop actions. The older C++ adapter in this checkout advertises motor profile 1. It cannot host the current client, which requires profile 3. The world archive does not replace the transport.

## Playing in the secret rooms

The library keeps its shifting gravity. The other rooms offer optional moves alongside their walking and cooperative routes.

* In the snow globe, look down and use the action key on firm ground. Use it again within 30 seconds to return, even from midair. The world checks that the spot is clear. Boarding the train or leaving cancels the mark.
* At a lantern beneath the ice, crouch when the two rings meet. Stand up to try again on the next beat. A partner skating overhead takes precedence.
* In the cloud hall, stand on a star and look at another one on the floor. Confirm the gold preview with the action key. Step off before drawing again. All players contribute to the same seven lines.
* In the silent film, the action key freezes a faulty scene for up to four seconds, once per loop for the whole cast. People can still move and repair the fault. A repair restarts the projector.
* In the garden, jump from the golden circle of a flower you opened to ride the air over the arch. A hop to open the third flower is a separate jump.

The world advertises `glass_watch`, `star_weave`, `film_hold` and `dawn_wind` in the implemented list. The ice uses the presence of `StarlightCabaret.water.echo`. Keep the client and world together for matching motion prediction.

## The secret garden and the Firebird

Build the client and Rust world from the same `Server/data/dawn.json`. Both embed the plan. The existing main map and Luxon transport from 2.34.98 can stay in place. A client hides the entrance unless the world advertises `dawn`.

The five buds open in order for everyone. Visiting an open bud still counts for the guest who performs its gesture. The world tracks the guest by wardrobe profile and accepts a jump and a touch in either network order. Falling below the garden returns the guest to the first platform. Either return gate works at any time.

Twelve seconds into the flight, the first eligible guest on the summit who has touched at least two distinct flowers earns the room's single Firebird outfit, preset 59. Guests who own another unique outfit can still help. The garden resets after 90 seconds of simulated time with nobody inside. The costume stays with its owner across visits and server restarts.

The fifth entry of `others` in `red-native-world finery <private-state-dir> status` reports the Firebird. The local `release5` command removes its ownership in every running room. Existing release numbers retain their meanings.

Run `cargo test --locked --release --lib dawn_tests` to check the route, delayed input, profile restoration, early exits and shared progress.

## Guest wardrobe

Update the Rust world and all clients together to 2.27.0. The «Гостьи» tab adds Kitty, Pixie, Ruby, Cleo and Nyx (IDs 39–43). Earlier worlds reject these IDs. Existing costumes 1–38 keep their numbers and permissions.

Penny, Runa, Clementine, Bijou and Dasha use IDs 45–49. Worlds up to 2.34.54 reject 45–49, so update the world before or together with the clients.

### 2.37.0

Update the world and the clients together. The world names what it can do in `implemented`: `goods` and `one_bag` (the stall's goods and the one bag), `great_tree`, `fox`, `snow_tunnel`, `frost_pair` (Дед Мороз and Снегурочка, guest IDs 62 and 63). A client shows a piece only if the world names it, so an older world keeps the old bag, the old shed on the line and the old fox beside the sleigh.

Saves go both ways with 2.36. What is new lies in `worlds.estate.json` (`goods`, `trees`, `fox`), which an older world passes over. The map's GLB is unchanged. Rebuild both adapters: they publish `native_costume_max=63` now.

A test run of New Year begins with `{"op":"role","room":…,"actor":0,"role":"new_year_test:on"}` and stops with `new_year_test:off`. The panel sends it as an ordinary role command, so no adapter has to know it; for any other actor these words are refused. `new_year` in the snapshot tells `[tick, year, by itself, the evening's own midnight, a test runs, the moment in seconds since 1970, why no test can begin now]`. Nothing of a test is saved, and a test ends a minute before the real midnight at the latest.

Гринч uses guest ID 61. Update the Rust world and clients together so everyone can solve the wardrobe quest. The world advertises `grinch` in `implemented` and both adapters publish `native_costume_max=61`.

Дед Мороз and Снегурочка use guest IDs 62 and 63 and need no role. The world advertises `frost_pair` in `implemented`, and both adapters publish `native_costume_max=63`. A client that meets a world without `frost_pair` keeps the choice and wears Noël (9) or Yelena (10) instead.

The wardrobe quest draws from 33 public outfits (1–10, 29–43, 45–49 and 61–63). The transport still forwards the same `costume` action. Staff suits, the prison robe and earned outfits retain their existing permissions.

## Stage wardrobe in 2.22.0

Update the world together with the client to enable costumes 20–28. The original costume IDs stay the same. Each of the three staff roles now has six outfits. The world checks the role on selection and removes a restricted outfit when that role is lost.

## Cocktail glass physics

The world checks each cup after each physics step (50 Hz). As with the game’s Martini Glass, the first step where the cup’s up vector has a world Y component below 0.4 (about 66.4° from vertical) or the cup’s speed exceeds 7 m/s spills every remaining sip. This also applies in the hand. A cup can land upright after a gentle toss with its contents intact. The estate has no physics carts.

The snapshot records the event once in `spilt`, with the position on the lip and a downward direction in `spill`. A thrown cup that spills wets bystanders near the spill, excluding the thrower. The additive flag `spilled_empty` remains set until the cup is refilled. It distinguishes a spilled cup from one emptied by sipping, including for guests who join later. The three-sip action, automatic return and older clients’ explicit `drink_splash` action remain available.

## Festive inventory and cooking in 2.21.1

Run the new Rust world with its matching `data/cabaret.json`. A previous map without the three authored fire locations cannot provide cooking.

The adapter used by the 2.20 shop forwards `festive_buy` and `festive_use`. A purchase takes a `kind`. Marshmallow skewers are kind 3 and cost one coin. The use action accepts the optional `mode` values `equip`, `equip_cooked`, `stow` and `use`. Without a mode the earlier shortcuts for kinds 0–2 still work with an empty hand. Equipping a skewer selects a raw one first. The snapshot supplies the world positions of the fires, each actor's counts, the cooked count, selected kind, selected cooked state and starting tick of a roast in progress.

A bag holds six items in total, including the selected unit. The world checks fire proximity each physics tick during the three-second roast. Stowing, walking away, or losing the ability to cook cancels the attempt and leaves the skewer raw. A cooked unit can be stored and eaten later. The existing purse rules refund unused purchases on departure. Cooking or activating an item makes it ineligible for refund.

## 2.19.0

PhysX 4.1.2 (vendored physx-sys 0.8.2, `Server/vendor`) replaces Rapier as the world's engine; Rapier stays
behind `--features rapier` for one release. The world steps at 50 Hz (Unity's 0.019999992 s) and every timer
is kept in seconds (`ticks()`); the room tells clients `native_tick_hz`. New actions: `dj_track`, `screen`,
`hall_lights` (the adapter must pass them). The stage screen needs `tools/screen/screen_fetcher.py` running
beside the world (see `tools/screen/PRODUCTION.md`).

## Build

`cargo test --release --locked --manifest-path Server/Cargo.toml`
`cargo build --release --locked --manifest-path Server/Cargo.toml`

Use a C++23 compiler and CMake 3.24 or newer. Configure a fresh adapter
build directory with `cmake -S ServerHost/adapter -B build-native`, then run
`cmake --build build-native --target red-luxon-native`. CMake fetches the pinned
Luxon Server commit `e4bab98d` and applies the project patches. When supplying
a pre-fetched dependency tree, apply 0002 at its root and 0001 and 0003 inside
its Luxon submodule. Keep the upstream BSD-3-Clause copyright and licenses.

Patch 0003 allows the client to retransmit early connection data when the
handshake acknowledgement is lost or reordered. Build the regression check
with `cmake --build build-native --target handshake_test` and run
`build-native/handshake_test` on Unix. The matching plugin can retry a silent
connection before room admission. Run `dotnet run --project ci/packet-loss-tests -c Release`
to check the retry timing and limits.

The current Unix IPC/UID checks target macOS (getpeereid). Linux needs
a SO_PEERCRED adaptation; Windows backend hosting is not implemented.

## Run / integration

Start `red-native-world /private/state-directory Server/data/cabaret.json`,
then start `red-luxon-native /private/state-directory/bridge.sock` from a runtime
directory containing the owner's Luxon `config.yml`, settings database and
`control/rooms.json`. Room definitions are an array such as
`[{"room":"RED","requested_open":true}]`. Production defaults should normally
start CLOSED until the owner explicitly opens admissions. Private IPC/control
files are owner-only. Do not copy settings, tokens, game DLLs or private logs
into this repository. The LAN-only admin panel is an operational deployment
component, not exposed over the public game tunnel.

Name/Master/Game use UDP27000/27001/27002. Public forwarding and advertised
addresses must match; TCP telnet is not a Photon connection test. Voice admission
is capability-bound to an actual game member. Configurations for private LAN/IP,
VPN keys and user databases are intentionally not published.

Room progress is checkpointed, empty rooms pause, and connections/reservations
are never restored as phantom players. Backend loss fails closed; no human
becomes host. Bounded queues/watchdogs remain enabled. The scheduler patch uses
minimum1ms: SockSelector.run(0) means infinite blocking, NOT nonblocking polling.

## Owl Post

Use the Northern Flight client and world build together. The native room stores
the three accepted seals, a dispatch tick and the last reply tick. A visitor
can hold a letter locally. Filing it checks the desk range, tray and matching
slot against current shared progress. A second visitor can finish the batch.

Dispatch is independent of the train. After 15 seconds the reply can be
opened at the village platform if Moon Halt is unlocked. Taking the train
there still requires the usual tickets, clock and request bell. Opening the
postbox again after nine seconds replays the constellation and music. The
songbird music box keeps its own progress.

Varya’s reply enables the second sky pattern. The room checks the rooftop
eyepiece range and accepts only the next star in the owl outline. Each player
aims independently. Everyone sees the same progress, which survives leaving
the eyepiece and restoring the room. After the tail is joined again, winding
the key on the chart stand starts a shared ten-second performance. The desk
stamp and spinning village constellation react locally.

Winding the Dawn Owl enables five bells. The room checks the expected
progress, instrument ID and player position for every note. Any visitor can
continue the melody, with no time limit or penalty for a wrong bell. The last
note starts the Snow Shop carousel in the same update. The show lasts 15
seconds and can be restarted there. The shared note count and show tick
survive room restores. Older saves begin with zero notes. Listening to the
clue and trying the bells before winding the owl are local actions.

During the carousel performance, the room accepts the front reindeer in
the order engraved above the shutters. There are six stops per winding.
Each pole rests for 1.46 seconds. Native validation allows 300 ms for the
request to arrive before the next pole. Players can take turns. A wrong
stop or a rewind preserves the team. Older saves start with no reindeer.
The third stop starts the shared 18-second Starfall Sleigh show. Once it
ends, players can wind either performance. The little leap during flight
is local and leaves the shared clock alone.

Once the team is complete, the blue present on top of the cabinet offers
a ride for one visitor. The native room owns the seat, route, clock and
delivery results. Each circuit takes 32 seconds. Match a parcel to the
bakery, clockmaker or post office and release it inside the three-second
window centred on that roof. The server accepts 300 ms of extra transit
time at the end. A miss leaves the parcel available for the next lap.
Q lands at the shop. If the first landing spot is busy the room looks
for clear ground alongside it.

The room saves the three receipts in `owl_parcels`. Earlier saves start
at zero. Landing, a disconnect or restoring the room frees the seat.
A rider has two laps per outing. Completing the set starts the 17-second
finale. Subsequent rides replay it after a tour of the three roofs.

## Scope / verification

Implemented: capsule movement/collision, server-authoritative crouch/stand with
ceiling clearance, sprint, chairs, 33 public and 22 staff costumes,
gifts, festival, Midnight Post, encore, Winterglass puzzles, train and timed
kinematic colliders. Geometry includes323 oriented boxes and3 authored meshes
(2439triangles) from this repository's GLB. Native physics is not a PhysX clone.
The base campaign, enemies, ragdolls and generic object/friend grabbing are not
ported. Client Unity is presentation/input only in a native room.

Model, real Photon SDK, multiroom/admin, voice transport, IPC/crash,30-member
WAN admission/reentry and null-graphics client structural probes were checked.
Real gameplay, microphones, visual rendering and FPS require manual testing.
No game DLLs or private diagnostic patches are distributed in the server source.

## Motion compatibility

Clients negotiate `motion_ack` only when the room advertises
`native_motion_ack=true`. Legacy clients keep event183 / NC01. Negotiated
clients receive event185 / NC02 with the same bounded37+36*n byte length
(max1117bytes for30 humans). Each player's last4bytes are: seat byte
(255=standing), flags byte (bit0 crouched, bit1 train rider), and little-endian
low16 of the input sequence actually applied by the physics step. The client
reconstructs this sequence within a bounded128-sample window, corrects to the
server pose and replays unacknowledged input for immediate presentation only.
Clients never submit positions, posture dimensions or speed. Optional input
`crouch` / `sprint` default false for legacy clients. Keep the server binary
and client source in step: publishing a client artifact alone does not deploy
the Rust executable or update its supported costume range.

## 2.6.2 motor contract
Room property native_motor=1 enables owner-only event186 (unreliable channel1), carrying epoch/tick and one canonical player including9float motor state. NC01/NC02 stay bounded at1117bytes for30humans. Old clients ignore186; recommend2.6.2 for correct2m/s prediction. Motor runs20ms steps independently of30Hz server and rendering, preserving fractional phase and both filter states across ACK/replay. Source profile measured from loaded v0.5.4 PlayerController: walk2, sprint5, crouch1, friction10, sprintAcceleration10, mass2. This is ordinary horizontal motion, not full base-game sliding/ragdoll/energy semantics.

Tests: cargo test; cargo run --example motor_trace emits1200 alternating-input/mixed-dt samples for comparison with client motor. Do not ship private game assemblies or decompiled source. Exact graphics/FPS certification must record actual frame intervals, not merely targetFrameRate.

## 2.6.7 expressions

The rate-limited native `expression` action carries exactly32 integer weights
(0..100; slot0 reserved/zero). The frontend assigns the authenticated actor;
Rust validates and stores only that player's state. Changed weights advance
world revision for existing reliable snapshots; repeated values are no-ops.
New players start neutral; old client snapshots remain compatible. Clients
only send the action when canonical own state contains `expressions`.
State is transient membership/presentation, not persisted world progression.

### Native table drinks

Snapshots expose `drinks[30]` when the map contains the thirty original Place anchors. Each entry has owner (0 at the table), sips (0–3), canonical sip_tick and per-hold serial. Actions `drink_take`, `drink_sip`, `drink_return` take an integer `drink` index, never an actor ID. The transport inserts the authenticated actor. Pickup/return require 2.8m reach; pickup is exclusive and a player may hold only one drink. Sips are limited to one per two seconds. Return/refill and disconnect restore the original setting. These transient social props are not generic campaign item physics and do not modify SavedRoom. Older clients ignore the added snapshot field.

### Late-join spawn clearance (2.6.8 backend hotfix)

An arrival slot reservation is not physical occupancy. Joining checks every
existing player's current XZ position against each candidate anchor with 0.7m
clearance (two 0.3m capsule radii plus margin), including the spawn's vertical
drop. Prefer unassigned clear anchors, then clear previously assigned anchors.
If none is clear, reject with `no_spawn`; never reposition incumbents to admit
a newcomer. Wire format and client version are unchanged.

Regression coverage moves an incumbent onto the next unused arrival, checks
180 simulation steps without displacement, exercises reuse of vacated anchors
at capacity, and verifies blocked admission leaves existing players untouched.
The drink ownership fixture uses non-overlapping capsules within shared reach.

## 2.7.1 audit fixes

Found by reading the server and reproducing each defect against the shipped
binaries; the earlier suite had no jump press, no IPC-loop and no decode tests.

**Undecodable player payload.** The transport embeds a player's `input` /
`action` JSON verbatim, and the request types reject unknown or mistyped
fields. Such a request used to be answered with `id:0`; the transport does not
know that id, treats the bridge as broken and disconnects every player in
every room. `Engine::reply` now answers `invalid_request` under the request's
own id; only a line whose envelope has no readable id still gets `id:0`. A
reply larger than the 64 KiB frame is likewise an error for that request
(`response_too_large`) instead of the end of the shared session.

**Jump.** Input is unreliable and several samples can arrive per 30 Hz step,
while the step read only the newest one, so a press followed by another sample
in the same tick was lost. The press is now latched until the next step, on
the flag's rising edge only. Clients from 2.7.1 repeat the flag in three
consecutive packets to survive loss; that is still one press. A press that
cannot be honoured (airborne, seated, riding, flying) is dropped, not queued.

**Projector camera.** Every input from the broadcasting operator advanced the
world revision, so the transport resent the full JSON snapshot to everybody at
its 5 Hz cap for as long as the screen was on. Camera pitch/FOV are no longer
a revision. Rooms advertise `native_camera_pose=true`; clients that send
`camera_pose:true` in `hello` receive event187, an unreliable ~90-byte
`{epoch,tick,actor,pitch,fov}` with every motion sample (position and yaw
already travel in NC01/NC02). Clients that did not negotiate it keep the old
behaviour, addressed to them only. Measured with three SDK peers: a negotiated
viewer went from 4.75 to 1.00 full snapshots per second while the operator
pans and receives 19.5 pose events per second.

Tests: `tests/audit_regressions.rs` (twelve, two of which start the real
executable on a private socket). Seven of them fail on the previous source.

## Physics props (2.8.0)

Server-simulated bodies held through the game's own grabber: authoring, hold
model, wire format, measured cost and limits are in [PROPS.md](PROPS.md).

## Quest evening (2.10.0)

Teams, host commands, the sealed wing, twelve rooms and their rules are in
[QUEST.md](QUEST.md).

## Movement authority and the envelope (2.12.1 backend)

A client never says where it is. An input is a direction of length at most
one, a yaw, and the jump, crouch and sprint flags; the wire format refuses
anything else (`position`, `velocity`, a longer direction, a non-finite
number), the adapter passes at most forty-five inputs a second (sixty before
2.18) and only the newest one is walked each tick. The server's motor turns that into at most 2 m/s
walking and 5 m/s sprinting, a jump is the stock impulse (see "The stock
controller" below) and only from something under the feet, the vertical axis is read for a camera operator alone, and
`role_flight`, `role_goto` and `role_follow` need the operator role, which only
the admin panel grants. Sprint has no stamina in the venue for anyone (the
client turns it off there), so an "infinite stamina" cheat gains nothing.

`tests/anticheat.rs` is a hostile client trying anyway: forged fields, four
packets a tick with every flag set, the flight axis without the role, crouch
flips in the air, four players pulling up a plank somebody stands on, a crate
swung through a bystander.

On top of that sits a rule that does not depend on any of it being right, the
movement envelope in `Room::step`. Whatever the solver, a prop or a moving
body did to a player on foot during a step:

- the step covers no more ground than 10 m/s allows (a sprint is 5, the
  express, the fastest thing that can shove somebody, 4.6);
- the feet are never more than 3 m above the last place something held
  them up (a jump is 1.47 m since 2.15).
  Footing is the ground under the feet after the solver, or whatever a jump
  was granted from; a prop in somebody's hands and a flying operator are
  not footing.

Server teleports (rooms starting and ending, wrong tiles, seats, the train)
are not movement and reset the footing. A hold is counted in
`Room::envelope_trips` and written to the log as `movement_envelope: room …
actor … speed|rise …`, at most once in five seconds per player; in honest
play the rise limit is never reached (thirty player-hours of random running
and jumping all over the estate in the unit tests, and every quest test
asserts it on the way out).

What the server cannot do: a modified client can still draw its own camera
anywhere (everybody else sees its body where the server has it, and every
interaction is judged from there), and in a player-hosted visit, without this
backend, movement is the stock game's and is as trusting as the stock game.

## Sixty to a room (2.14.0)

`HUMAN_LIMIT` is 60. The map still seats thirty (`MAP_SEATS`: chairs, drinks, the hall's arrival
anchors); guests beyond them arrive on anchors that `Map::read` lays out in rows across the courtyard,
each clear of every collider and three metres from any prop.

What limited a room to thirty was never the simulation (a step for sixty walking players is about
0.2 ms) but three things between the world and the players:

- **The motion datagram.** Thirty-six bytes a player filled one UDP packet at thirty. Clients that say
  `motion:3` in hello get event 185 as "NC03": the same 37-byte header, then 15 bytes a player
  (actor u16; position as i16 centimetres from the map origin; velocity as i8 quarter metres a second;
  yaw as u16, 65536 to the turn, fine enough for the operator's picture to pan smoothly; seat; flags).
  Bits 0–2 mark crouching, riding and tumbling. Bits 3–7 encode pitch in six-degree
  steps with 16 meaning level and zero reserved for older adapters. The world also
  sends `crawling` and the tick of the last `crawl_impulse` for low jumps.
  Sixty players are 937 bytes; seventy-six fit a datagram. A player's own exact state still comes to
  them alone (event 186).
- **Whole snapshots.** A Photon string ends at 32767 bytes; the room's JSON passes that at about
  thirty-eight players, and before that it was sent whole, to everybody, whenever anything changed.
  Clients that say `patch:true` get the room whole as bytes (event 190) when they join and once in
  twenty seconds, and otherwise event 189: only what changed, each value the new value itself, so a
  patch may be applied twice or over a newer snapshot. A costume change is about ninety bytes.
- **The pipe.** The adapter asks the world for its state twenty times a second over a local socket.
  With the default 8 KB buffers a fifty-kilobyte answer went through in slices of one adapter tick,
  the queue grew, and every player's input waited behind it for seconds. Both ends now ask for 2 MB.

Clients of the first protocol (2.13 and older) are served as before while the room fits a Photon
string; when it has outgrown one they are told to update (event 181) and let go.

Measured with sixty real SDK clients, everybody walking and something changing twice a second: about
250 kbit/s of payload a player (motion 147, own state 85, patches 1, whole snapshots 20) and 15 Mbit/s
up from the server; the first protocol would have needed about 1.3 Mbit/s a player and 77 Mbit/s.
The transport must be told as well: `MaxGamePeers` and `MaxConnections` in Luxon's `config.yml`, and
the peer limits in its settings database (a player is a game peer and a voice peer).

**Voice zones.** Who hears whom is decided by the adapter from where the world has people, through
the voice room's interest groups: the estate is one zone and each quest room its own, so a team's
answer is not overheard from the hall. While the operator shows a room on the stage screen, people in
the estate are sent that room's voices too, and the client plays them through the hall's speakers.
A client cannot subscribe itself to a zone or speak into one from outside: its sound is stamped with
its own zone and its subscriptions are rewritten ten times a second.

## Ground, trunks and scenery (2.15.0)

`export_map.py` adds to the map what the estate model lacks (`dress`): one plain under the whole
estate at the height of the visible snow (the model floored the buildings and an outer ring and
nothing between them), a trunk for every spruce, cedar and birch one can walk up to, and a box for
everything the client stands about the grounds from `Mod/Grounds/layout.json` (generated models, lamp
posts, more spruces), each turned as its model is turned and as wide as the solid part of it. The same
list goes to `Mod/Venue/extras.json`, which the client reads, so that prediction and authority stand
on the same ground. `nobody_can_walk_off_the_ground` floods the walkable area from an arrival anchor
at a quarter of a metre and fails if any reachable place has nothing underfoot.

The host's commands gained `gain` (how loud everybody hears a player, 0 to 100), `home` (one player
to the hall), `gather` (everybody who is neither in a room in play nor in the hall) and `remove`. The
evening (teams, scores, results, the clock) is saved with the room and restored on restart; a player
who drops and returns by the same name is put back in their team.



## The stock controller (2.15.0)

The venue moved like a simplified copy of the game: right top speeds, wrong everything else. 2.15
replaces the motor with the stock controller's arithmetic, measured from the running game on open
ground at a fixed sixty frames a second and replayed by `cargo run --release --example feel_trace`:

- `motor.rs`: eighteen floats of state stepped at 20 ms. Intent and its two filters live in the
  view's frame (turning the mouse turns them at once, as in the game), only the body's velocity has
  inertia in the world. Walk 2, sprint 5 with the stock ramp, crouch 1, and the slide out of a
  sprint (half a second, peak 5.4 m/s).
- the jump: impulse 17 on a body of mass 2 under the stock extra gravity (24.81 m/s² in the air),
  which is 1.47 m up and 0.68 s in the air; a press is remembered for a quarter of a second, the
  ground for a quarter of a second after leaving it, a tenth of a second between jumps.
- the crouch: only on the ground, half a second down and half a second before standing; the feet
  stay where they are. The collider is replaced, not reshaped (Rapier keeps the contacts of a
  resting body whose shape changes under it).
- the tumble (`Input.tumble`, the Q key): the capsule becomes the stock tumble body (a short capsule
  and a box, friction of the stock material), free to turn, gravity 14.81, entering with 0.72 of the
  speed it had; one second before it can be left, then Jump or Q, or the movement keys once it has
  lain still for half a second. It stands up crouched under a low roof.

The room property is `native_motor=2`, the owner's state carries 28 floats (the motor's eighteen and
the timers above) and players carry `tumbling` and `spin`. The client predicts with the same
arithmetic (`Mod/NativeStockMotor.cs`; `PredictionProbe --motor2` compares 2400 steps of both to
1e-6). A hello must say `motor: 2`; a client that does not is told to update and disconnected, since
it would predict a different body. The envelope, the anticheat suite and the audit regressions run
against the new numbers with their bounds kept (`stock_feel` in `world.rs` holds the measured
curves).

## Drinks as props (2.15.0)

`drinks.rs`. The thirty cups are dynamic props laid after the map's own (`Map.first_cup`, kinds
`drink_cocoa` … `drink_berry`, a cylinder each of the model's size, 300 g), so the prop limit is 96.
They are grabbed, carried, thrown and pushed by the same code as every other prop. A snapshot's
`drinks[i]` is `{prop, owner, sips, sip_tick, serial, spilt, spill, thrown, hit}`:

- `drink_sip {drink}`: only for the player holding that cup, one per two seconds, three to a cup;
- `drink_splash {drink}`: only in the hand; empties the cup, records where from and which way
  (`spill`), and lists in `hit` the players within three metres inside a cone of twenty-five degrees;
- an automatic spill empties the cup when the current motion exceeds the limits in “Cocktail glass physics” above;
- empty and alone for twenty seconds, or astray for two minutes, a cup is put back at its place full.

`drink_take` and `drink_return` are gone with the picture they moved.

## Ice, seats out of doors and the stall (2.16.0)

`export_map.py` writes three more things into `data/cabaret.json` (and the same into
`Mod/Venue/extras.json`, which the client reads, so that prediction and authority agree):

- `ice`: sheets of ice as outlines seen from above with a height band for the feet. The pond's is the
  very outline the client draws its shore with (`Mod/Grounds/layout.json`, `pond.shore`). On ice the
  walk motor closes 3.5 % of the gap to the asked velocity a step instead of half (`motor::ICE_GAIN`)
  and keeps 98.5 % of its speed a step when nothing is asked (`ICE_GLIDE`); a tumbling body and any
  prop there rub with `ICE_FRICTION` (0.03). `Drive::ice` is part of the motor contract: the client's
  port (`Mod/NativeStockMotor.cs`) takes the same flag from the same outline.
- `seats`: the hall's thirty chairs, then two for every bench and one for every log seat of the
  grounds. `sit`/`stand` take any of them (`MAX_SEATS` 120; a seat is one byte in the compact motion).
- `stall`: where one stands at the market stall's counter, six places on the counter and where the
  stock is kept. The stock is six more cups after the tables' thirty (one of each kind), fixed under
  the stall's floor until bought. `drink_buy {kind}` takes a token, makes the cup dynamic and sets it
  on the free place nearest the buyer; refusals are `out_of_reach`, `drink_out` (that cup is in
  somebody's hand), `counter_full`, `no_tokens`. A bought cup left alone goes back into stock like a
  table's cup goes back to its table.

Tokens are not kept as a balance: `tokens = 3 + 2 * finds + rooms - spent`, with `spent` stored beside
the scores (and in the evening's checkpoint). Every player in a snapshot carries `tokens`.

The rise backstop of the movement envelope is 3 m (was 2.3): a jump that brushes the top of something
on its way up and is pressed again there builds on the first, and two such brushes in a row were seen
to carry an honest random walker 2.5 m.

## Snow (2.17.0)

`src/snow.rs`. A room keeps `SNOW_LUMPS` (36) lumps of snow as props after the cups (`Map::first_lump`;
`MAX_PROPS` is 160). A prop's shape is static on the wire, so a lump is described once as a sphere of
`SNOW_BASE` (0.25 m) and its real size travels in the room's state:

    "snow": {"first": 94, "lumps": [[r_cm, state, man, placed?], ...], "men": [null | {"lumps": [..], "yaw": deg, "authored": n}],
             "serial": n, "puff": [x, y, z, size], "hit": [actor]}

`state` is 0 in stock (fixed, out of sight under the edge of the map), 1 loose, 2 packed into the
snowman `man`. A fourth value `placed` is the first valid pose tick for a newly
placed lump. It is omitted for stock and initial placements. Clients hide a lump
until the corresponding prop reaches that tick. The server replaces a lump's collider and mass whenever its radius has changed by a
centimetre (`snow_mass(r) = max(0.3, 42 r^3)` kg). A lump is held by its middle whatever it weighs, and the
point a client claims to hold it by is pulled inside its real size (`snow_extent`).

- `snow_make` (action, no arguments): the player stands on snow (`map.snow`: rectangles with the
  height of their top; `export_map.py` takes them from the snowfields and the courtyard), not on ice,
  hands empty, on their feet. A lump of 0.10 m appears before them at the height of a hand (out of
  stock, or, when the stock is empty, the loose lump that has lain longest with nobody by). Refusals: `busy`,
  `no_snow_here`, `snow_cooldown` (1.5 s), `no_snow_left`.
- A loose lump moving over snow grows by `SNOW_GROW` (0.03 m) a metre, to `SNOW_MAX` (0.55 m): pushed along,
  or drawn along with the grab held low; not while its holder pulls it upward (a lump too heavy to come clear of
  the ground at once would grow heavier under the hand). Let go on snow it keeps nine tenths of its pace a tick
  (`SNOW_DRAG`), and under half a metre a second half of it (`SNOW_STICK`): it sits, and what is set on it or
  leans on it does not roll it away.
- With `snow_impact` (2.32.1), a successful `prop_throw` on a loose snowball of any size arms it to burst
  on first contact with a solid surface or another player, even at zero charge. Touching a loose snowball
  during a sprint dive (Sprint + Q) also bursts it. Both return the lump to stock with a single burst
  and zero playable pieces. Letting go normally, rolling and stacking retain their usual rules.
  Attempting a throw while a partner holds on only releases your own grip.
- A lump smaller than `SNOW_SOFT` (0.17 m) that was moving faster than 5.5 m/s and has just lost half
  of that is gone: `serial` counts up, `puff` says where, `hit` names the one person within reach of
  it, if any. Such a snowball never knocks anybody down.
- A bigger lump carrying more than `SNOW_KNOCK` (3.2 kg m/s) into somebody on their feet tumbles them
  (`Player::knocked`, the same tumble as the key's); not the one who held it last, for two seconds after
  letting go.
- A loose lump let go on the upper half of a bigger one, slower than 1.2 m/s, for 0.2 s is packed: fixed
  there, drawn a little toward the middle and pressed in (it need not lie still: a ball let go on a ball is
  rolling off at once). What has just come off a snowman does not stick again for three seconds. Two or more so are a
  snowman (`men`), at most four tall. It is broken by a player moving faster than 3.3 m/s into it, by
  a tumbling one, by any prop coming at it faster than 3 m/s, and by a grab on one of its lumps (that
  lump and all above it come loose).
- `map.snowmen` (from the `Snowman*` props of `Mod/Grounds/layout.json`, which are no longer static
  colliders) are stood up of stock lumps when the room is made, and again when one has been broken,
  its lumps have lain for two minutes and nobody is within reach.
- A loose lump untouched for three minutes goes back into stock.

`implemented` carries `"snow"`. The adapter passes `snow_make` and streams up to 255 props.

Found with it and fixed for every prop: the throw of a release was measured from a point along the aim at
the distance the thing was first taken at whenever the last input before the release carried no pull point,
and the stock grabber's never does. A thing held nearer or farther than it was taken was kicked off the place
it was being set down on. The hold remembers where it was last pulled to (`Grab::pulled`).

## Coins, tidying up and the snowy grounds (2.17.0)

- **Titles** (`player_titles.rs`): the host's `{"do":"title","actor":N,"text":"…","colour":0..5,"press":p}` inside the quest
  command; an empty text clears. Up to 24 characters of an allowed set, 8 changes in 10 s, one ledger line each (kind `title`,
  no points). Kept in `worlds.ledger.json` (`titles`), by connection while somebody is in and by name while they are away;
  read back from the ledger's lines when an older world wrote the file last. Snapshot: `stage_roles.titles`, `title_notes`.
- **Map coins** (`quest.rs`): one coin at a time, laid every 5 to 10 minutes (`COIN_EVERY`, its own random
  sequence so the puzzles draw as before) on a place one reaches on foot from the arrival anchors: a flood
  over half-metre cells (`walk_survey`), a stair's height at a time, room for a body, never on ice or in the
  wing. Taken by whoever comes within `COIN_REACH` (1.25 m) on foot (not seated, not riding). The snapshot
  carries `quest.coin` and `quest.coin_taken {round, actor}`; scores and the evening's checkpoint carry
  `coins`; `tokens = 3 + coins + 2 * finds + rooms - spent`.
- **Tidying up** (`tidy.rs`): what players made (bought cups, loose lumps of snow) is removed `LITTER_TICKS`
  (60 s) after it was last held or moved, with a puff (`snow.serial`); a full bought cup standing upright
  on a table or counter keeps `CUP_TIDY_TICKS` (120 s). Authored props are never removed: a minute away from
  home (0.5 m or tipped) and untouched, they are put back (quest props only while their room has no run).
- **Terrain** (`export_map.py` from `Mod/Grounds/terrain.json`): the drifts, the embankment and the arcade's
  gallery deck are triangle meshes in `meshes` (the drifts and the bank marked `snow`: one packs and rolls
  snow on them); the client draws the very same triangles. The estate GLB is unchanged (map identity kept).
  Gaps under 0.7 m between tree trunks are closed with thin `Tree gap` boxes (a guest wedged there was
  thrown up). Props of the grounds standing on ground the estate lays higher (`layout.raised`, the station
  apron at 0.0) stand on it, the stall's counter and serving places with them.

## Throwing, the operator's follow and props without the lag (2.18.0)

- **Throwing** (`props.rs`, action `prop_throw {strength}`): only while holding, one every `throw_cooldown`
  (0.5 s), the strength clamped to 0..1, a fresh aim needed. The pace is
  `14 m/s * (0.3 kg / mass)^0.75 * (0.25 + 0.75 * strength)` the way the thrower looks, on top of the
  thrower's own pace (at most 5 m/s, and at most what a full-strength throw gives that mass:
  `throw_velocity`), and it replaces the hold's velocity, so waving a thing about does not throw it faster: at full strength a snowball goes at 14 m/s, a 1 kg parcel 5.7, a 2 kg crate 3.4, a 5 kg
  trunk 1.7. No `prop_release` follows a throw. `throw` is in `implemented`; a client that does not find it
  there keeps the 2.17 use key.
- **A thrown cup** can wet bystanders where the spill occurs. The current tilt and speed thresholds are described in “Cocktail glass physics” above.
- **Snowballs on snow** (`snow.rs`): snow is soft ground. A small snowball coming down on it bursts only
  above 9 m/s when it loses a quarter of its pace in a tick (on anything hard, as before, above 5.5 m/s
  when it stops dead): a toss lies whole, a hard throw bursts even skimming along.
- **Snow breaks like the game's fragile things** (`snow.rs`): a loose lump of any size that nobody holds breaks
  when a blow takes much of its pace off it at once, as the stock impact detector breaks a thing on the speed
  one physics step takes off it (`62.5/fragility` m/s for the heavy break that shatters a Weak or Weak+
  valuable; the mass drops out of its sum). For packed snow (`snow_break_pace`): against anything hard from
  `5.5 sqrt(0.17/r)` m/s (5.5 for a snowball as before, 3.8 for a lump of 0.36 m) when the blow takes 45% of
  its pace or it keeps under three quarters of it; coming down on snow (the ground's or another lump's) from
  `9 sqrt(0.17/r)` m/s losing a quarter. Only what flies breaks: a lump held, or lying, rolling or sliding on
  something (a ray down, not falling faster than 1 m/s) slower than `SNOW_ROLL` (6 m/s) does not. A heavy
  lump flying into somebody faster than it breaks knocks them down and breaks over them (`hit`). A broken lump
  goes back to stock; the estate's snowmen are stood up of stock lumps as before, so they come back of fresh
  snow. Clients are told in `snow.puffs`, the last few (eight, three seconds) of every puff and break:
  `{"n": serial, "at": [x, y, z], "size": r, "kind": 0 a puff | 1-3 a break light, medium, heavy, "v": [..], "hit": [actor]}`;
  `serial`, `puff` and `hit` stay as 2.17 clients read them (the last one). `RED_SNOW_TRACE=1` logs every blow
  that takes a fifth of a lump's pace.
- **The operator's follow** (`world.rs`, `stage_roles.rs`, `quest.rs`; QUEST.md): a follow keeps station
  on walking, riding and the step back to one's own spot in the room one plays. When the server puts the
  followed player anywhere else (their `warp` count changed, or another region: a room starting or
  ending, the host sending them to the hall or the train) the camera lets go and stays where it is. Any
  jump or landing of the operator ends a follow. `gather` calls in guests only; `home` on the operator
  still moves the camera.
- **Prop traces** (`RED_PROP_TRACE=1`): every moving prop's pose is written each tick with the wall clock
  (world log `PROPTRACE`), to measure in the real game how far behind the server a client draws props.
  The 2.18 client draws the prop in its own hand from its own run of `props_hold` and everybody else's
  where the server has them now (Mod/NativeProps.cs); nothing changed on the wire.
- **Snow breaks into pieces** (2.18.1, `snow.rs`): a broken lump with r at least `SNOW_SOFT` falls into two
  to five lumps (on the average 2 + 10 (r - 0.2)), together about three quarters of its snow, none under a
  packed snowball, set at the nearest clear spot within 75 degrees of the blow (never downward), flung out at
  1-2 m/s with spin; for 0.5 s they do not break or knock anybody down, for 3 s they do not stick. They come
  from stock, then the longest-lain loose lumps, then the broken lump itself (fewer pieces rather than none).
  The puff tells how many pieces were made (2.18.0 clients ignore it). A lump on the pond's ice keeps 97% of
  its pace a tick.
- **Tumbling into somebody** (`tumble.rs`): a body thrown down (Q) that runs into a player on their feet
  faster than `TUMBLE_HURT_SPEED` (2 m/s: between a walk and a sprint; the stock hurt collider's 4 m/s is
  never reached by this body on flat ground) knocks them down, as the stock PlayerTumble's hurt collider does:
  a line 0.5 m ahead along the way it goes, swept over the tick; both held for 0.15 s, then the one knocked
  pushed away and the other back (5 on 2 kg), the knocked one's grab let go; the same body knocks nobody for
  0.5 s; seated, riding and flying players are not knocked. Clients are told of each impact (`tumble_hits`,
  serial, point, by, hit) and play the stock one. A body down sends its turn (`spin`, `whirl`) a few times a
  second so clients draw it as the stock picture follows its body; lain still two seconds it turns up to
  look the way its player looks (PlayerTumble.FixedUpdate).
- **Player traces** (`RED_PLAYER_TRACE=1`): every player's place and speed each tick, each input as it comes
  and each state the transport asks for, stamped with the wall clock (off unless asked for), to measure how
  far behind a client draws the others. The 2.18 client draws walkers where the world has them by now (their
  newest place carried on by its speed for its age) and sends its frame's input at the end of the frame.
- **Quest levels** (`quest.rs`, QUEST.md): the host's `{"do":"difficulty","level":...}` between rooms; a room
  keeps the level it started at; normal is 2.17's evening exactly. Rooms count the members in the room, not
  the team (a member gone or sent home leaves a room solvable; the chest's weight follows the hands).
- **Avatar colours** (`world.rs`, action `colors {colors}`): a player's colours in the game's own palette,
  two hex digits a colour part (SemiFunc.CosmeticType order) or two for the whole avatar, at most 48 parts.
  The server keeps them as said and passes them on in each player's `colors` ("" until said; a patch carries
  them when they change); it does not read them. `colors` is in `implemented`, and the adapter passes the
  action. Clients say them until the snapshot shows them (again after a reconnect).
- **The adapter's limits** are buckets now: 45 inputs a second with 180 at a stretch, 10 actions a second
  with 40 at a stretch (it was sixty inputs and ten actions in each whole second). A line that stalled
  lets out a few seconds of inputs at once; those are taken, not refused, and inputs beyond the bucket
  are dropped without an error reply each. Joins and leaves are logged with the time, the actor, how long
  they stayed and how long before leaving their last input came.

## Midnight Chimes (2.34.100, spoilers)

Install the matching client and native world. Back up the world directory before the first save. Existing wardrobe slots keep their identifiers. The new slot adds preset 60. Previous builds do not know about its ownership.

Crouch at the parcel behind the hall tree and use it to reach the dial. Use the second parcel by the small fir to return. The server advertises `midnight`. The property `StarlightCabaret.midnight` carries the start time, chime count, latest hit time, last actor and finale time. Timestamps use the room clock in milliseconds. The only requests are `.use` with 0 to enter or 1 to exit. The movement solver determines every hit.

Stay between the gold rings at radii 2.4 and 9.6 m. The second hand takes 4 seconds per turn for two turns, then 3.2 for four, then 2.6. Each jump can ring once. Twelve shared hits start a 24-second fireworks show. Four seconds into the show, the first eligible guest to have cleared the hand twice and still be on the plaza wins the Midnight Sentinel. The centre and the outer rim are safe to stand on. Collect it at V. The next round starts after the show. An empty clock resets after 45 seconds. Neither reset revokes a costume. The wardrobe desk command for the seventh suit is `release6`.
