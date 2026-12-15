# Noël Express audit

The rideable train uses one coach in a hosted game and five on the Event Server. The first coach has four public seats. The other four carry quest teams.

| Symptom | Fix |
| --- | --- |
| At 30 and 40 Hz the locomotive passed the platform and made another lap. | The hosted approach uses the server's 1.5 m/s² braking curve. This leaves some of the 2.35 m/s² brake force in reserve between physics steps. Stepping off at Frost Halt leaves the scheduled return intact. |
| The server refused a pull on the red lever from the path. | Measure reach from the handle behind the cab. Check each platform button separately. |
| A passenger leaving a full carriage could land on another rider. | Look for fixed ground along the path and check standing clearance and other guests. Keep the seat occupied if the exit is blocked. Boarding from a crawl now restores the standing capsule. |
| A late join moved the train through the scene. Riders slipped on bends and grades. | Place the train directly at its first sample. Use the server's level deck frame, including rotation when calculating floor velocity. Position local and remote riders from the same carriage transform. The wheels follow the grade independently. |
| Two bodies, two stacks and a floating lamp appeared after loading. The four rear lanterns lost their connections. | Fit one body on the moving chassis. Serialize each lantern's references so Unity remaps them when copying the coach. |

## Tripo locomotive

[Noel-Express.glb](Noel-Express.glb) is the standalone model and the source for [the map builder](../starfall_express.py). Tripo Studio HD v3.5 generated model `01a27a33-6ca6-79f3-8e75-9efe1e89158a` from text. Its export `01a27a37-29ab-77cf-a9be-a7f1b2bfd4fc` used Meshopt compression. The fitted assembly uses ordinary indexed triangles and keeps the original 2048 × 2048 texture.

The body has 31,505 triangles after removing the static wheels, rail and closed chimney cap. The new flue has a recessed opening. The wreath sits on the cab and the star remains visible on the smokebox. The model includes lit window panes, the headlamp lens, brass rims, pipes and wire for the running board lights. The wheels and rods have separate pivots. Unity drives them from distance along the track and supplies the steam, sparks and headlamp beam.

For a full bake, include the repository's `Tripo` source directory and run `python3 Authoring/build_hall.py` from the root. Run `python3 Authoring/verify_map.py` and `python3 Authoring/verify_surfaces.py` to check the embedded paint, track, access and overlapping faces. The delivered map keeps unrelated geometry intact. Its locomotive triangles match the full bake.

## Verification on 15 December 2026

The [offline player results](TrainCheck.txt) used `fcd462a` plus the train changes and Tripo refit. The earlier [server tests](server-tests.txt) used `a1620e2` with the same train physics. Both runs isolated the train changes from concurrent quest work. The client ZIP contains the same DLL used in the player. The working checkout with the quest changes also compiled.

Each hosted run covered both legs of the 283.49 m loop. The fixture measures distance along the track and requires a full second at rest at each stop. It then supplies a local room snapshot on a slope and checks the five coaches, axle heights and final seat. The snapshot uses no network connection. Live multiplayer latency and handoff between hosts remain untested.

## Reproduce

1. From `Server`, run `cargo test --release --locked --offline --no-fail-fast` and `cargo test --release --locked --offline --lib -- --ignored` with the project's Rust dependencies available.
2. Use a separate offline R.E.P.O. installation with BepInEx and the Cabaret plugin under test. From the repository root run `dotnet build Authoring/train/TrainCheck.csproj -c Release -p:GameRoot=/path/to/REPO`.
3. Copy `Authoring/train/bin/Release/netstandard2.1/TrainCheck.dll` into that copy's `BepInEx/plugins` directory. Run `REPO.exe -batchmode --train-check -force-d3d11` from its game directory. The venue needs a working graphics device to load its shaders.
4. Check the final line of `TrainCheck.txt` for `PASS`. The fixture writes `TrainCheck.jpg` with fixed inspection lighting and `TrainDusk.jpg` from the opposite side in low light. It requests game shutdown after the run. The fixture is separate from the packaged mod.

The final Tripo test shut down normally in CrossOver. The offline game menu logged input errors while Steam was unavailable.
