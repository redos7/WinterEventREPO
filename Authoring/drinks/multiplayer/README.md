# Two-player drink timing check

For real Photon UDP and multi-actor load tests, see the [private live room check](../photon/README.md). The file relay below remains useful for controlled comparisons.

## Run a supervised pair

Use macOS on APFS with Python 3.11+, the .NET 10 SDK and CrossOver's Steam bottle. From the repository root, set `game` to a disposable Windows game copy containing BepInEx and `BepInEx/plugins/StarlightCabaret.dll`. Set `world` to a matching unpacked macOS world containing `red-native-world` and `data/cabaret.json`.

```sh
work=$(mktemp -d /private/tmp/spill-relay.XXXXXXXX)
python3 Authoring/drinks/multiplayer/run.py "$game" "$world" "$work/control" --jitter --cadence-ms 0
python3 Authoring/drinks/multiplayer/run.py "$game" "$world" "$work/load" --jitter --follow-b --stall-ms 360
```

Each run creates a new directory with two clean game copies, `A` and `B`, and builds the relay probe there. Each probe warms up the test camera for at least 180 frames and disables unused offline menu input before reporting ready. The launcher waits up to 90 seconds for both players to report `READY`, runs `trial.py`, then gives delayed packets one more second to arrive before signalling both players to stop. It passes `--stall-ms` and the `--follow-b` pulse flag to B only.

Check `trial.log` for the server's timing, `A/events.txt` and `B/events.txt` for individual spills and `results.txt` for the comparison. Each player's `shutdown.log` must record `SAVED`, `REQUEST_QUIT` and `QUITTING` in order. Both players and their wrappers must exit successfully within a shared 30 seconds. Only the launcher writes `DONE` in the pair directory, after shutdown and a passing timing comparison. A timeout fails the run and targets only its disposable players. To exercise both coordinators without a game, run `python3 -m unittest discover -s Authoring/drinks/multiplayer`.

## Run the relay manually

Use two disposable game copies called `A` and `B` on the same machine with identical client DLLs. This test exits both players. Keep it outside the regular BepInEx profile.

1. Build `SpillCheck.csproj` with `dotnet build -c Release -p:GameRoot=/absolute/path/to/A`. Place `SpillCheck.dll` in both copies’ BepInEx plugins directories.
2. Start each copy from its own game directory with `-batchmode -force-d3d11 -spillRelay` in separate offline profiles. Use fresh directories for each run. For a controlled main-thread stall, add `-spillStallMs 360` to **B only**. Omit this option on both copies for a control run.
3. From the parent of A and B, once both report READY in `events.txt`, run `python3 /path/to/trial.py /path/to/unpacked-world --jitter --cadence-ms 360`. Use `--cadence-ms 0` for a control. Save the trial output alongside both event logs. Omit `--jitter` to use fixed delays. The trial uses a private Unix socket, a temporary copy of the map with six cups placed within reach, and two actors in one running native world.
4. After the trial finishes, wait one second and create empty files `A/stop` and `B/stop`. Confirm both games exit with status zero and both shutdown logs are complete. Run `python3 /path/to/compare.py --expect-stall-ms 360` from the same parent directory. Use `--expect-stall-ms 0` for a control. The probe writes READY immediately and flushes the remaining measurements when it exits. The timeout is 180 seconds from startup.

The relay scripts three throws and three held tips. It delivers live drink updates, prop poses and tick samples through files, simulating 10 and 85 ms one-way delay and the associated round trips. Jitter adds 0–18 ms and drops some motion-only packets. The probe supplies the Photon room context locally. This exercises the client’s motion clock, reliable patch handler, rendering and effects. It does not connect to Steam or measure real Photon transport, GPU presentation latency or audio output.

## Timing and stress measurements

For a test driven by B's own frame rate, use `--follow-b` in place of `--cadence-ms` and launch B with `-spillPulse -spillStallMs 360`. B touches a file after each completed test frame. The relay sends a fresh idle input only after that file changes. One additional hitch before the first throw establishes recurring load. The relay records the gaps it observes. No deadline or stall duration is sent to the server.

The relay and player simulate two independent symptoms of a busy client. The relay's `--cadence-ms` controls the inputs the native world sees. Zero sends idle input for both actors once per observed 50 Hz server tick. A's scripted inputs replace its idle inputs during grabs and turns. A positive value suppresses B's idle inputs at the end of each second for the specified duration, rounded up to whole 20 ms ticks. The range is 0–980 ms. Omitting the option preserves the original action-only input script.

The relay prints B's pause and resume ticks, each spill's snapshot tick, its server-supplied `spill_at` and the difference in ticks. Worlds without a presentation deadline show `None`. With steady inputs the expected lead is six ticks (120 ms). With recurring 360 ms gaps the expected lead is 28 ticks (560 ms). The relay preserves the order of reliable drink updates even if the server produces two snapshots in quick succession.

The stall option accepts 0–1000 milliseconds. For each of the six spill packets, B sleeps on the Unity main thread immediately after reading the file and before dispatching motion or state to the mod. The server and A continue running. Pending packets accumulate and are consumed in order when B resumes. This simulates a blocked main thread at a known point. It does not measure sustained CPU saturation. Keep launch options, warmup, relay settings and stall duration identical when comparing builds.

The first column in `events.txt` is the UTC wall time in milliseconds. Each `captured` row records the server tick and requested stall. A `stall` row records the tick and elapsed sleep. The `received` timestamp follows patch dispatch. Frame intervals longer than 25 ms appear as `frame_gap`, including any startup stalls after READY. The rendered timestamp follows a test camera render with nonzero drop geometry in its frustum.

The comparison requires six ordered events per client with matching server ticks. It allows at most 17 ms between players for the empty glass and the first splash frame on every spill. The comparison reports both metrics before returning failure. Injected sleep counts toward the measured gaps.
