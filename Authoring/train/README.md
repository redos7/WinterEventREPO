# Noël Express audit

The rideable train uses one coach in a hosted game and five on the Event Server. The first coach has four public seats. The other four carry quest teams.

| Symptom | Fix |
| --- | --- |
| At 30 and 40 Hz the locomotive passed the platform and made another lap. | The hosted approach uses the server's 1.5 m/s² braking curve. This leaves some of the 2.35 m/s² brake force in reserve between physics steps. Stepping off at Frost Halt leaves the scheduled return intact. |
| The server refused a pull on the red lever from the path. | Measure reach from the handle behind the cab. Check each platform button separately. |
| A passenger leaving a full carriage could land on another rider. | Look for fixed ground along the path and check standing clearance and other guests. Keep the seat occupied if the exit is blocked. Boarding from a crawl now restores the standing capsule. |
| A late join moved the train through the scene. Riders slipped on bends and grades. | Place the train directly at its first sample. Use the server's level deck frame, including rotation when calculating floor velocity. Position local and remote riders from the same carriage transform. The wheels follow the grade independently. |
| Two bodies, two stacks and a floating lamp appeared after loading. The four rear lanterns lost their connections. | Fit one body on the moving chassis. Serialize each lantern's references so Unity remaps them when copying the coach. |

## Frost Line path

The 368 points cover 283.486 m. The locomotive stops at 0 m and 25.60 m. The first coach stays 5.30 m behind it so the seats line up with both platforms. Subsequent coaches are 5.65 m apart. This leaves room for a player between the inside corners of the decks on bends. Deploy the client and Event Server together because both calculate the carriage positions from the locomotive's distance.

Each coach spans the points 1.52 m ahead of and behind its centre along the rail. The Event Server keeps the floor level at the centreline height. Hosted coaches pitch with the grade. The wheels steer separately on the two rails. The rear carriage, its passengers and loose cargo all use the same spacing.

The train eases down to 2.65 m/s through the Frost Halt bend and holds that speed until the last coach passes. It returns to 4.6 m/s on the open line and takes the curves into Cabaret at 3.1 m/s before braking for the platform. The crossing arms stay down when a stopped train occupies the road.

## Tripo locomotive

[Noel-Express.glb](Noel-Express.glb) is the standalone model and the source for [the map builder](../starfall_express.py). Tripo Studio HD v3.5 generated model `01a27a33-6ca6-79f3-8e75-9efe1e89158a` from text. Its export `01a27a37-29ab-77cf-a9be-a7f1b2bfd4fc` used Meshopt compression. The fitted assembly uses ordinary indexed triangles and keeps the original 2048 × 2048 texture.

The body has 31,505 triangles after removing the static wheels, rail and closed chimney cap. The new flue has a recessed opening. The wreath sits on the cab and the star remains visible on the smokebox. The model includes lit window panes, the headlamp lens, brass rims, pipes and wire for the running board lights. The wheels and rods have separate pivots. Unity drives them from distance along the track and supplies the steam, sparks and headlamp beam.

For a full bake, include the repository's `Tripo` source directory and run `python3 Authoring/build_hall.py` from the root. Run `python3 Authoring/verify_map.py` and `python3 Authoring/verify_surfaces.py` to check the embedded paint, track, access and overlapping faces. The delivered map keeps unrelated geometry intact. Its locomotive triangles match the full bake.

## Verification on 15 December 2026

The [offline player results](TrainCheck.txt) used `fcd462a` plus the train changes and Tripo refit. The earlier [server tests](server-tests.txt) used `a1620e2` with the same train physics. Both runs isolated the train changes from concurrent quest work. The client ZIP contains the same DLL used in the player. The working checkout with the quest changes also compiled.

Each hosted run covered both legs of the 283.49 m loop. The fixture measures distance along the track and requires a full second at rest at each stop. It then supplies a local room snapshot on a slope and checks the five coaches, axle heights and final seat. The snapshot uses no network connection.

## Multiplayer verification on 19 December 2026

Two scripted game clients rode the train on a private Event Server over local Photon UDP. Both saw Frost Halt at 25.582 m and the return stop at 283.468 m. The server refused an occupied berth and a moving exit. A disconnect freed only the departing rider’s berth. Rejoining at speed placed the train within 8 mm of the received position on its first physics step. In a separate run, the passenger braked on the bend and the driver braked at the crossing. Both clients reported the same stops at 32.602 m and 51.587 m.

For a packet ordering check, delay reliable state by 350 ms around boarding and exiting while newer motion keeps arriving. The rider flag must stay with the newer pose. Withhold 50 motion samples at 50 Hz and check that the carriage stops when prediction expires and stays still until fresh motion arrives. The offline fixture checks this outage and recovery.

For the hosted check, the first player left at 4.60 m/s. The second took authority at its displayed position with no backward step. This test kept the Photon room alive by suppressing the game's normal disconnect on host change in the test players. It covers train physics and seat ownership during a handoff. The stock lobby, human controls and internet latency were outside these tests.

### Latency and packet loss

The follow-up runs placed a UDP relay between each game and the server. The relay delayed, reordered and dropped packets in both directions, including Photon room operations. The two Event Server clients had nominal round trips of 80 and 170 ms with 1% and 3% random loss. A 480 ms blackout affected the passenger near 92 m. Hosted players each had a nominal 120 ms round trip and 2% loss to the room server.

The train estimates travel from the filtered motion clock. The last speed reported by the server still determines whether to offer the brake or boarding. On the Event Server, the first sample or a missing clock uses the general 250 ms limit. Once the route and motion clock are established, both multiplayer modes can follow the speed and braking curves for up to 750 ms from the sample time. Past that point the floor holds still. A guest taking over after an outage keeps the projected speed.

Normal exits send a reliable Photon room leave before closing the transport. If the connection disappears without that message, the native adapter checks for five seconds without any incoming traffic, including acknowledgements. The world then returns the silent rider to the hall and frees their berth. This preserves the existing session grace and keeps unrelated passengers aboard. Deploy the adapter and world together for this fallback.

For the packet loss regression, cut traffic in both directions for 480 ms while seated. Next block the passenger's connection permanently, including the disconnect datagram, then join with a fresh actor. Check that only the old passenger's berth clears. Repeat the trip with a normal leave. Include 320 ms and 300 ms gaps on the open line and inspect every 20 ms step for pauses or reverse motion.

For the regression check, measure each 20 ms physics step in addition to the total trip. A fresh sample behind the displayed coach must not pull it backwards at cruise. After a short gap, limit forward catch-up to an extra 40% of cruise speed. Initial placement and large gaps must not sweep the carriage across the scene. Check that the final stationary packet lets a guest disembark even when the last movement rounded to less than a millimetre.

## Reproduce

Run `python3 -B Authoring/verify_train.py` at the repository root. It compares the authoring points, shipped rail mesh and server path, then samples the rails, platforms, fixed boxes and overhead bells at intervals of at most 5 cm. The server test `train_coach_canopies_clear_one_another_for_a_full_lap` checks the gap between adjacent roofs and the 44 cm minimum clearance between decks every 2 cm.

1. From `Server`, run `cargo test --release --locked --offline --no-fail-fast` and `cargo test --release --locked --offline --lib -- --ignored` with the project's Rust dependencies available.
2. Use a separate offline R.E.P.O. installation with BepInEx and the Cabaret plugin under test. From the repository root run `dotnet build Authoring/train/TrainCheck.csproj -c Release -p:GameRoot=/path/to/REPO`.
3. Copy `Authoring/train/bin/Release/netstandard2.1/TrainCheck.dll` into that copy's `BepInEx/plugins` directory. Run `REPO.exe -batchmode --train-check -force-d3d11` from its game directory. The venue needs a working graphics device to load its shaders.
4. Check the final line of `TrainCheck.txt` for `PASS`. The fixture checks both stops and speed limits at four physics rates, then tests seven synthetic joins, wheel positions, the last passenger and the gates. It writes `TrainCheck.jpg` and `TrainDusk.jpg` at the station, `Bend.jpg` outside Frost Halt and `Crossing.jpg` with the rear coaches on the road. It requests game shutdown after the run. The fixture is separate from the packaged mod.

The final Tripo test shut down normally in CrossOver. The offline game menu logged input errors while Steam was unavailable.
