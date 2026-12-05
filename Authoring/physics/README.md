# Prop reconciliation test

This BepInEx plugin drives the installed Cabaret DLL with synthetic prop frames and input acknowledgements. It creates a local rigid prop, runs its prediction and checks its trajectory. It does not join a room. Use a separate offline copy of R.E.P.O. because the plugin exits the game after the checks.

1. Build with `dotnet build PropReconciliationCheck.csproj -c Release -p:GameRoot=/path/to/isolated/REPO`. The separate copy needs the game's managed assemblies, BepInEx and the Cabaret mod under test.
2. Place the generated `PropReconciliationCheck.dll` beside the Cabaret plugin in that copy's BepInEx plugins directory.
3. Run the copy with `-batchmode -nographics` using the game directory as the working directory. Check `PropReconciliationResults.txt` for the individual assertions and final `PASS`.

The cases cover both arrival orders, duplicate and missing events, linear and angular velocity corrections, an old server sending positions only, ownership changes, sleep, teleportation and malformed input. They do not measure network latency or visual frame time.

For the additional server impact replay, put the output file `hand-impact.jsonl` from `capture_hand_impact.py` in the game working directory. The probe replays the recorded cocoa cup above the estate floor and checks the exact owner frame against position-only updates on the same trajectory.

To capture the source trajectory in a private world process, run `python3 capture_hand_impact.py /path/to/red-native-world /path/to/data/cabaret.json --output /path/to/test-output`. To verify the direction of a throw under delayed or lost input, run `python3 throw_order.py /path/to/unpacked-world`. Both scripts use temporary local Unix sockets. They do not contact a multiplayer service.
