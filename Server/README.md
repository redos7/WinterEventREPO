# Native Cabaret backend

The mod client and native server source live in this same repository. Rust/Rapier
owns the Cabaret world; the C++ Luxon adapter only routes authenticated human
inputs, manages rooms/admissions and transports server snapshots. No Unity,
Mono, Wine or game DLLs run in the backend. The server is not a Photon actor.
There are 30 human slots; MasterClientId=-1 is an authority marker, not a player.

## Build

`cargo test --release --locked --manifest-path Server/Cargo.toml`
`cargo build --release --locked --manifest-path Server/Cargo.toml`

Use a C++23 compiler and CMake3.24+. Clone
https://github.com/niansa/LuxonServer recursively at commit
`e4bab98d` (v1.5). Apply `patches/0001-bounded-loading-grace.patch` in its
`Luxon` submodule, and `patches/0002-drain-scheduled-tasks-and-deadlines.patch`
in the server checkout. Preserve upstream BSD-3-Clause copyright/licenses.
Configure `cmake -S Server -B build-native -DLUXON_SOURCE=/path/to/LuxonServer`
with the upstream dependency/toolchain settings for your platform, then
`cmake --build build-native --target red-luxon-native`.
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
WireGuard keys and user databases are intentionally not published.

Room progress is checkpointed, empty rooms pause, and connections/reservations
are never restored as phantom players. Backend loss fails closed; no human
becomes host. Bounded queues/watchdogs remain enabled. The scheduler patch uses
minimum1ms: SockSelector.run(0) means infinite blocking, NOT nonblocking polling.

## Scope / verification

Implemented: capsule movement/collision, chairs, four selectable costumes,
gifts, festival, Midnight Post, encore, Winterglass puzzles, train and timed
kinematic colliders. Geometry includes323 oriented boxes and3 authored meshes
(2439triangles) from this repository's GLB. Native physics is not a PhysX clone.
The base campaign, enemies, ragdolls and generic object/friend grabbing are not
ported. Client Unity is presentation/input only in a native room.

Model, real Photon SDK, multiroom/admin, voice transport, IPC/crash,30-member
WAN admission/reentry and null-graphics client structural probes were checked.
Real gameplay, microphones, visual rendering and FPS require manual testing.
No game DLLs or private diagnostic patches are distributed in the server source.
