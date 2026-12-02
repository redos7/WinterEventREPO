# Server-simulated physics props

Status: shipped in 2.8.0 (backend, client and thirteen props in the map).

The clients' physics engine is not an authority in a native room. There is no
player host, PhysX and Rapier do not produce the same results, and a rule such
as "the crate rests on the plate" has to be decided where it cannot be faked.
Props are therefore ordinary dynamic bodies in the room's Rapier world.

The client does not get a second grab system. Each prop is built there as a
stock `PhysGrabObject`, so the game's own grabber aims at it, draws its beam
and runs push/pull and rotation input. A native room runs the game in its
single-player mode, where that object would simulate locally; the server plays
the part the host plays in an ordinary multiplayer game instead, and the local
body is kept kinematic and follows the server's pose, exactly like a non-host
client's copy. The grabber's grab point, pull point and target orientation are
reported to the server, which applies the stock forces itself. A holder
therefore sees their prop with roughly the latency a non-host player has in
the stock game; it is not predicted locally.

## Authoring

`props` in the map JSON, at most 64, hand-authored in `data/props.json` and
merged by `python3 export_map.py . --props-only` (a full export keeps them
too). The array index is the prop's identity on the wire. Clients do not need
the list in advance: the server publishes kind, shape, mass and pushability as
the room property `native_prop_defs` when the room opens, and a client draws
unknown kinds as plain shapes. Moving or adding props is a server-side change.
`shipped_props_stand_where_they_were_authored` fails if a prop starts inside
furniture, on a slope, or within 3 m of an arrival anchor.

```json
{"kind":"crate","shape":{"type":"box","size":[0.4,0.4,0.4]},"mass":1.0,
 "position":[0.0,0.2,-5.24],"rotation":[0,0,0,1],"pushable":true,
 "friction":0.6,"restitution":0.1}
```

Shapes: `box{size}`, `sphere{radius}`, `capsule{half_height,radius}`,
`cylinder{half_height,radius}`; every dimension 0.05–4 m. Mass 0.25–500 kg.
`position` is map-local like every other map point and must lie inside the map
bounds. `rotation`, `pushable`, `friction`, `restitution` are optional.
`pushable:false` makes the prop outrank player capsules in the solver (walking
into it stops the player); such a prop must weigh at least 50 kg, otherwise a
carried one would bulldoze people. Invalid authoring fails map load with
`invalid_map_props`. Props are transient: they are not saved, and a restart or
`props_reset` puts them back where they were authored.

## Holding

Actions, sent like every other native action (the transport supplies the
authenticated actor): `prop_grab{prop, point?}`, `prop_release`,
`prop_distance{distance}`. While holding, `input` may carry `pull` (world
point) and `turn` (world quaternion) from the stock grabber.

- Reach is 4 m, measured by the server from the player's eye to the prop, and
  the first thing on that line must be the prop itself (`prop_obstructed`,
  `out_of_reach`). Other players' bodies do not block the line, as with the
  stock grabber. `point` is where the client's crosshair met the prop; it is
  only a hint and is pulled inside the prop's own extent before the server
  aims at it, so it cannot extend reach or see through things. The grab point
  is where the server's line meets the surface.
- The prop is pulled toward `pull` when the client sends it, kept within 3.5 m
  of the server's eye; otherwise toward a point `distance` (1–2.5 m) along
  the yaw/pitch aim. A client that stops sending input loses the hold after
  nine ticks.
- The pull is the stock grabber's spring (0.9), damping (0.5), force constant
  (4) and force limit (4), including its discrete stability bound. Acceleration
  is limited to about 28.8/mass m/s², so one player lifts up to roughly 2.9 kg
  and several holders add up (four at most). The prop turns toward `turn`
  (the stock grabber's target, including rotation input) when sent; otherwise
  it keeps its orientation relative to the first holder's heading.
- Round shapes get extra damping (linear 0.2, angular 1.5): the solver has no
  rolling resistance, and a nudged ball otherwise crossed the hall and never
  slept.
- Release hands over the remaining pull as a small throw, as the stock game does.
- The hold ends on leave, sitting, boarding, flight, at 10 m, or if the prop
  leaves the playable volume (it then returns home).
- A prop someone is holding, or one that is itself falling, is not ground for
  jumping. Without that rule a held plank could be flown up under the holder's
  feet faster than they fall, making every press an air jump (measured: 2.57 m
  gained in a test before the rule, bounded to one jump after).
- A holder cannot pull upward on the prop they stand on.

## Wire

Rooms advertise `native_props=true` and carry `native_prop_defs` (JSON array of
`{kind, shape, mass, pushable}`). The JSON snapshot gains
`props: [[x,y,z, qx,qy,qz,qw, holder, flags], ...]` in map order (flags bit0 =
asleep, the rest = number of holders) and each player gains `grab` (prop index
or null). 64 props add about 3.2 kB to a full snapshot.

Clients that send `props:true` in `hello` also receive event188 `NP01`,
unreliable: 22-byte header (magic `NP01`, epoch u64, tick u64, props in world
u8, entries u8) and 24 bytes per entry (index u8, flags u8, holder actor u16,
position 3×f32, rotation 4×i16/32767), at most 40 entries per event. Props
that are awake or whose holder/sleep state just changed are sent with every
motion sample (about 20/s); everything is repeated once a second. A resting
world costs one small event per second. Other clients receive nothing new.

Trusted control: IPC `{"op":"props_reset","room":...}`, reachable through the
admin file-RPC as `{"action":"props_reset"}`.

## Measured (examples/bench_props.rs, release build, this host)

- 30 walking players, no props: tick p50 46 µs, p95 62 µs.
- plus 64 resting props: p50 58 µs, p95 87 µs.
- plus 30 of them held and carried: p50 91 µs, p95 136 µs, max 193 µs of a
  33 ms tick.
- A stack of three crates does not drift over 30 s and falls asleep.
- Held 0.25–2 kg crates settle without visible oscillation, 0.24–0.52 m below
  the aim point (the heavier, the lower); 3 kg stays on the floor.

## Known limits

- Walking players push any pushable prop at close to their own speed whatever
  it weighs (a sprint moves a 100 kg crate at 4.6 m/s): the movement motor sets
  player velocity every tick. "Needs two people to push" is not expressible
  yet; use `pushable:false` for things that must not move.
- 30 Hz simulation. Tall stacks and very fast small props are outside what was
  tested; props use continuous collision detection and speed limits (40 m/s,
  30 rad/s).
- A prop can be pressed against another player, but the pull is at most 32 N
  per holder against a 60 kg body whose horizontal velocity the motor resets.
- No breakage, value, cart, hinges, enemies or ragdoll. No rotation control
  beyond the heading-relative hold.
- Client prediction lets the player walk through the sides of pushable props
  (the server shoves them aside at walking speed, so a wall there would stall
  the view) and stands on their tops; fixed props are solid. Measured while
  walking a parcel 5 m across the floor at ~9 rendered FPS: worst view/server
  disagreement 0.56 m, no stall.
- The holder's own prop is not predicted: it trails the hand by network
  latency, as for a non-host player in the stock game.
- The stock impact detector is attached (the grabber reads it) but its
  collision handling is switched off for these props: no stock impact sounds,
  particles or breakage.
- Clients older than 2.8.0 do not see props but still collide with them on the
  server.

## Tests

`tests/props.rs` (11) and `world::props_recovery` (3): authoring validation,
the shipped set resting where authored, round props stopping, bounds on the
stock grabber's hints, players not blocking the grab line,
rest/sleep, lift/follow/turn/distance/release, two-holder weight, reach, line
of sight, holder limit, release on leave/seat/silence, pushable vs fixed,
the held-prop jump exploit, recovery from lost or corrupt bodies, reset.
The private SDK probe `PropsProbe` drives the same path through Photon, and the
private rendered-client scenario (`client_view_test.py --graphics --props-only`)
uses the real game's grabber: lift, pull point, rotation target, pull-in and
push-out, release, a remote holder with its beam, two-holder lifting, admin
reset, walking through a pushable parcel, and a tap released before the server
confirmed the grab.
