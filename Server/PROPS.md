# Server-simulated physics props

The Rust world simulates each prop in PhysX at 50 Hz and decides the outcome of collisions, grabs and throws. On the client a stock `PhysGrabObject` supplies the grab point, pull point and orientation. Its kinematic body follows the displayed pose for aiming and collision queries.

The client predicts a single-player hold and briefly follows the released prop. It reconciles that prediction against the server tick and applied input sequence. If another player joins the hold or takes the prop, the client displays server motion. Observers extrapolate recent samples, limit extra travel when packets are overdue, and settle to the server pose when the object sleeps.

## Authoring

The world accepts up to 250 props including the pools it adds at load time.
The `props` in the map JSON are hand-authored in `data/props.json` and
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
  one second.
- The pull is the stock grabber's spring (0.9), damping (0.5), force constant
  (4) and force limit (4), including its discrete stability bound. Acceleration
  is limited to about 28.8/mass m/s², so one player lifts up to roughly 2.9 kg
  and several holders add up (four at most). The prop turns toward `turn`
  (the stock grabber's target, including rotation input) when sent; otherwise
  it keeps its orientation relative to the first holder's heading.
- On an intact hinge the host doubles the pull gain and skips the turn
  toward the camera. An off-centre pull can still rotate the prop around
  the pin. Gravity acts as torque about that pin.
- Round shapes get extra damping (linear 0.2, angular 1.5): the solver has no
  rolling resistance, and a nudged ball otherwise crossed the hall and never
  slept.
- Up to four guests can also carry a physical shop item. Storing or activating it while
  another guest is holding it returns `shared_item`. If a partner moves a held prop out
  of the initial ray, the server retries toward the centre with the same reach and visibility checks.
- A release or throw removes only that hand while others hold on. The last hand can
  give the prop a small release impulse or throw it.
- The server checks the host's 5 m/s continuous collision threshold before
  each step, including the first step after a throw.
- The hold ends on leave, sitting, boarding, flight, at 10 m, or if the prop
  leaves the playable volume (it then returns home).
- A prop someone is holding, or one that is itself falling, is not ground for
  jumping. Without that rule a held plank could be flown up under the holder's
  feet faster than they fall, making every press an air jump (measured: 2.57 m
  gained in a test before the rule, bounded to one jump after).
- A holder cannot pull upward on the prop they stand on.

## Wire

Rooms advertise `native_props=true` and carry `native_prop_defs`. Each entry
includes `kind`, `shape` and `mass`. The optional `pushable` defaults to true.
The optional `mat` pair gives friction and restitution, with defaults of
0.6 and 0.1. Hinged props also include the pin in `hinge`.
The JSON snapshot gains
`props: [[x,y,z, qx,qy,qz,qw, holder, flags], ...]` in map order (flags bit0 =
asleep, the rest = number of holders) and each player gains `grab` (prop index
or null) and `grip` (local surface contact [x, y, z] in metres or null). The
client attaches each beam to that point on the displayed prop. The physics spring
can still act at the centre for light objects and snow. A grounded player with no jump support carries `launch=false` so
the owner's next predicted tick respects the same restriction. Players
using the short crouch capsule carry `low=true` while retaining the original
position convention for older clients. 64 props add about 3.2 kB to a full snapshot.

Clients that send `props:true` in `hello` also receive event188 `NP01`,
unreliable: 22-byte header (magic `NP01`, epoch u64, tick u64, props in world
u8, entries u8) and 24 bytes per entry (index u8, flags u8, holder actor u16,
position 3×f32, rotation 4×i16/32767), at most 40 entries per event. Props
that are awake or whose holder/sleep state just changed are sent with every
motion sample (about 20/s); everything is repeated once a second. A resting
world costs one small event per second. Other clients receive nothing new.

A world with hand reconciliation also puts an optional `hand_prop` array in the
player row used by owner motion event 186. Its 16 values are
`[index, px, py, pz, qx, qy, qz, qw, vx, vy, vz, wx, wy, wz, holder, flags]`.
The position and rotation match that tick’s prop stream entry. Linear velocity
is in world metres per second and angular velocity is in world radians per
second. The holder and flags use the NP01 encoding above. The frame’s tick and
the player’s applied input sequence (`ack`) apply to this sample together. The
field tracks the prop currently in hand and remains available for up to three
seconds after release. A subsequent grab switches it to the new prop. Older
worlds may omit the field, and older clients can ignore it. NP01 is unchanged.
Without this field the client pairs a prop pose with the input acknowledgement
for the same tick in either arrival order. It estimates velocity only after
successive, consistent pose samples. A gap or ownership change breaks that estimate.

The `throw_aim` entry in the world's `implemented` array enables
`prop_throw {strength, aim: {prop, tick, yaw, pitch}}`. Angles are in degrees.
The world also accepts the original strength-only action. The client uses that
format on an older world and sends its release aim in the preceding reliable input.

Trusted control: IPC `{"op":"props_reset","room":...}`, reachable through the
admin file-RPC as `{"action":"props_reset"}`.

## Historical measurements (30 Hz backend)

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
- Tall stacks and very fast small props are outside what was
  tested; props use continuous collision detection and speed limits (40 m/s,
  30 rad/s).
- A prop can be pressed against another player, but the pull is at most 32 N
  per holder against a 60 kg body whose horizontal velocity the motor resets.
- Physical props have no general breakage, value or hinges.
- Client prediction lets the player walk through the sides of pushable props
  (the server shoves them aside at walking speed, so a wall there would stall
  the view) and stands on their tops; fixed props are solid. Measured while
  walking a parcel 5 m across the floor at ~9 rendered FPS: worst view/server
  disagreement 0.56 m, no stall.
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
