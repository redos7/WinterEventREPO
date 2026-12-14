# Two-player drink timing check

Use two disposable game copies called `A` and `B` on the same machine with identical client DLLs. This test exits both players. Keep it outside the regular BepInEx profile.

1. Build `SpillCheck.csproj` with `dotnet build -c Release -p:GameRoot=/absolute/path/to/A`. Place `SpillCheck.dll` in both copies’ BepInEx plugins directories.
2. Start each copy from its own game directory with `-batchmode -force-d3d11` in separate offline profiles. Start with fresh directories for each run.
3. From the parent of A and B, once both report READY in `events.txt`, run `python3 /path/to/trial.py /path/to/unpacked-world --jitter`. Omit `--jitter` to use fixed delays. The trial uses a private Unix socket, a temporary copy of the map with six cups placed within reach, and two actors in one running native world.
4. After the trial finishes, wait one second and create empty files `A/stop` and `B/stop`. Wait for both games to exit and run `python3 /path/to/compare.py` from the same parent directory.

The relay scripts three throws and three held tips. It delivers live drink updates, prop poses and tick samples through files, simulating 10 and 85 ms one-way delay and the associated round trips. Jitter adds 0–18 ms and drops some motion-only packets. The probe supplies the Photon room context locally. This exercises the client’s motion clock, reliable patch handler, rendering and effects. It does not connect to Steam or measure real Photon transport, GPU presentation latency or audio output.

The rendered timestamp is taken after a test camera render with nonzero drop geometry in its frustum. The comparison allows 17 ms between players for the empty glass and the first splash frame.
