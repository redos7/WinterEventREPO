# Four-player multiplayer quest audit

The [results for 2.34.3](results-2.34.3.csv) cover all 23 quest rooms on Easy, Normal and Hard at revision `3c6e8ec1142dce4b73da3cd4ab93c027b43343d5`. The later cold-start change is outside this sample. [Baseline hashes](baseline.json) identify the exact client and local test inputs.

Each accepted run used four Windows Unity game processes on one Mac through CrossOver and Steam. Scripted controls chose actions from the live state. The probe checked aiming, sent real inputs through Photon UDP, and used inspection cameras to capture each guest's view. A private server fixture added host commands, snapshots and timing logs. The server advanced continuously, including during captures. The audit covers mechanics, replication and rendering. It does not measure human puzzle discovery or Internet matchmaking.

## Recorded results

All 69 combinations produced matching scores and exits on all four clients. Curling pairs the four guests into two teams and reports both point totals. The relays applied 48–72 ms of delay and independent 3% random loss each way. They dropped 37,101 of 1,238,740 game datagrams in the selected runs. Mean measured relay delay was 60.49 ms one way. Run averages ranged from 49.817 to 50.021 Hz. The longest five-tick interval was 315.4 ms.

Across 104 starts, 69 passes were selected, 18 completed runs were repeated, 16 attempts failed and one driver was interrupted. Long client stalls affected carries, timed inputs and early captures. Easy Mail Rush took six starts and Hard Chest took five. One Normal client timed out during an extra Creaky Floor replay and stalled during shutdown. A fresh group repeated Normal Creaky Floor, Cellar, Kitchen and Belfry. All four replacement runs passed and those clients exited normally. The results CSV excludes superseded runs. The local attempt ledger and raw captures record the retries.

The controls now avoid taking midpoint pictures during carries, wait for replicated resets and the Hard floor opening acknowledgement, solve the Wardrobe clue trail and portrait lock, and confirm Loom exits. The launcher also checks failure markers so an unresponsive player cannot leave the group running until the full audit timeout. Run `python3 -B test_cleanup.py` from this directory to simulate a failed client without starting Unity.

## Reproduce the audit

Use macOS with APFS, CrossOver with Steam signed in, Python 3.11+, .NET, a cached Rust toolchain and dependencies, FFmpeg and Node. Use absolute paths for the following inputs.

* CO points to a clean checkout of the revision in baseline.json, including Authoring/UnityAudit, Server, Mod and ci.
* ZIP points to that checkout's Thunderstore package built with `python3 ci/package.py --flavour thunderstore`.
* CLEAN points to a self-contained copy of the Windows game with BepInEx 5 and no plugins.
* ADAPTER points to the private, loopback-only test adapter.

Keep all test directories, game files, database settings, logs and images outside the checkout. From this directory, stage each group in fresh scratch space.

```sh
export AUDIT_BOTTLE=Steam
export AUDIT_WINE="$HOME/Applications/CrossOver.app/Contents/SharedSupport/CrossOver/bin/wine"
TOOLS=$PWD
WORK=$(mktemp -d /private/tmp/quests.XXXXXXXX)
cp -R driver *.sh *.py baseline.json "$WORK/"
cd "$WORK"
bash stage.sh "$CO" "$ZIP" "$CLEAN" "$ADAPTER" r3 r2 r1
```

Run each difficulty in turn to reduce memory pressure. Use r1 for Easy, r2 for Normal and r3 for Hard. Each needs four simultaneous clients. The optional groups.sh starts all three servers and their clients together on a machine that can support twelve players.

```sh
g=r1
(cd "$g" && RED_CURLING_TRACE=1 bash start.sh) > "$g/start.log" 2>&1 &
server=$!
python3 -Bu suite.py "$g" > "driver-$g.log" 2>&1
python3 -B status.py
```

Check the group log before shutting down. Run `python3 -Bu repeat.py "$g" chest` to retry a room on the same live server after its driver has finished. Replace chest with the room ID. Use only one driver per group. To finish a group, send the normal stop cue and verify the scale pans.

```sh
printf '%s' '{"name":"stop","id":0,"at":0}' > "$g/run/cue.tmp"
mv "$g/run/cue.tmp" "$g/run/cue"
wait "$server"
python3 -B driver/check_pans.py "$g"/run/[ABCD].log --min-span .1 > "$g/pan.log"
```

After all three groups have finished, build and check the offline report. The verifier checks the original timeout separately if the archived recovery group r4 is present. A clean run uses r1 through r3.

```sh
python3 -B collect.py "$WORK/evidence" r1 r2 r3
cp "$TOOLS"/{README.md,verify.py,floor.py,dashboard.py,dashboard.html.in,test_dashboard.js} "$WORK/evidence/"
cd "$WORK/evidence"
python3 -B verify.py --write
python3 -B dashboard.py
node test_dashboard.js .
python3 -B verify.py --seal
python3 -B verify.py
```

The gallery opens locally in index.html. File hashes cover the evidence as collected. Keep the manifest with the report. Puzzle draws and network delivery times vary between runs.
