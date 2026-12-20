# Live Photon spill timing

Two disposable Unity players join a private SpillLab room through the game's Photon Realtime UDP SDK. The repository's Luxon adapter runs the NameServer, MasterServer and GameServer. Each test starts a fresh native world. The only transport change is the test adapter's loopback bind. No test payloads go to a public lobby or to Photon Cloud.

Player A throws three cups and tips three while holding them. Player B can block its main thread once before the sequence and again at each confirmed drink update, before handing it to the mod. This tests recurring stalls. Both send idle inputs between actions and report the SDK's measured ping every three seconds. The server gets no stall or timing flags. Optional console guests join through the same three servers, send ordinary 50 Hz idle inputs and check the six spill counters and ticks. Only A and B render.

## Prepare a disposable fixture

Use macOS on APFS, Python 3.11+, CMake, the .NET 10 SDK, CrossOver with the Steam bottle and a disposable copy of the Windows game with BepInEx. This probe bypasses menu boot and exits both game processes. Keep the probe, guest assemblies and game libraries out of the mod package and your normal game profile.

Start in the repository root with a short scratch path. Set `game` to a copy with BepInEx, `client_zip` to the client under test and `world_zip` to its matching macOS arm64 world. These archives contain `plugins/StarlightCabaret.dll` and `red-native-world` at the indicated relative paths.

```sh
work=$(mktemp -d /private/tmp/spill-run.XXXXXXXX)
cp -R Authoring/drinks/photon/. "$work/"
cp Authoring/drinks/multiplayer/compare.py Authoring/drinks/multiplayer/paired.py Authoring/UnityAudit/player.py "$work/"
git archive HEAD ServerHost | tar -x -C "$work"
cd "$work"
unzip -q "$client_zip" -d latest
unzip -q "$world_zip" -d world2
python3 stage.py "$game"
dotnet build live/LiveSpill.csproj -c Release -p:GameRoot="$work/base"
dotnet build crowd/Crowd.csproj -c Release -p:GameManaged="$work/base/REPO_Data/Managed"
python3 build_adapter.py
python3 fixture.py
```

CMake fetches the pinned dependencies during setup. The build helper checks the upstream socket source before patching the isolated build. The fixture disables HTTP and requires all three UDP listeners to be on 127.0.0.1 at ports 38930–38932. The optional delay queues bind 38942 and 38952. The fixture copies the map and moves the first six cups into reach. Use a compatible map and client revision. The original environment used the ServerHost tree from `d3257104`.

## Run and inspect

Each argument to `launch.py` is `new-name,route,stall-in-ms,build[,extra-guests]`. The name must be fresh. Run cases sequentially, since the local adapter owns the same ports throughout a case. A control takes about a minute on the test Mac.

```sh
python3 launch.py control,direct,0,latest delayed,far,0,latest loaded,far,360,latest
python3 launch.py busy,wan,430,latest
python3 launch.py twenty,far,360,latest,18 full,far,360,latest,58
python3 verify.py control delayed loaded busy twenty full
```

For a baseline comparison, extract the prior client into `client/` and its world into `world/`. Use `client` as the build name. The launcher waits for both Unity players and all optional guests to join before a 17-second warmup. Guests must join before the first throw and stay through the last. The `go`, `complete` and `stop` files coordinate test phases only. All game traffic travels through Photon.

The launcher stops the guests after the final spill, then signals both Unity players together. Each player's `shutdown.log` must contain `SAVED`, `REQUEST_QUIT` and `QUITTING` in order. The launcher allows 30 seconds for both games and their wrappers to exit successfully. A timeout fails the run and targets only those disposable players. A final `DONE 6` in an event log confirms the six measurements. The launcher writes `DONE` in the pair directory only after clean shutdown, comparison and verification all succeed.

| Route | A base delay | B base delay | Additional delay per packet |
| --- | ---: | ---: | ---: |
| direct | 0 ms | 0 ms | none |
| wan | 10 ms | 85 ms | 0–18 ms |
| far | 10 ms | 130 ms | 0–18 ms |

Delays apply separately in both directions on each Unity player's GameServer connection. The queues forward real packets unchanged. Reordering and retransmission are possible. The two players have different round trips, with matched upstream and downstream delay distributions per player. Additional guests use direct loopback.

`settings.json` records binary hashes. `links.json` counts delayed packets. `crowd.json` records each console guest's population, inputs, events and spill sequence. `A/events.txt` and `B/events.txt` log capture, dispatch, empty glass, burst and first completed camera render with nonzero in-view drop geometry. The first column is UTC milliseconds from the same host. The deadline comes from each burst's original start time. No time synchronization between machines is assumed.

The verifier requires the same room epoch, distinct actors, six ordered confirmations, identical authoritative ticks and deadlines, the requested stalls and a successful finish. Every pair of scheduled times, empty glasses and first splash frames must be within **17 ms**. A failure still writes the measured gaps to `metrics.json` when the sequence is valid. The test measures rendering in an isolated drink scene. It excludes full venue rendering, display scanout, audible output, Steam sign-in and real internet routing. A blocked renderer can miss a deadline even when both clients agree on it.
