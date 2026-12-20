# Batch footprint audit

Use a disposable copy of the installed game with BepInEx and the client DLL to test. The launcher builds the audit plugin into that copy. Keep the game installation and the package free of test plugins. The plugin only runs in batch mode with the explicit `-cabaretFootprintAudit` argument. Remove any older copy of the Snow Survey plugin from the fixture before switching runners.

From the checkout, create a **new** results directory and run the survey. The first argument to the runner is the directory containing the isolated `REPO.exe`. The second is the directory created by the preparation step. Use the same drive on Windows.

```sh
python3 Authoring/FootprintAudit/prepare.py "$RESULTS" --routes dist/preview-2.33.7/routes.csv
python3 Authoring/FootprintAudit/run.py "$GAME" "$RESULTS"
```

Omit `--routes` to sample the full grid if there is no earlier route survey. The historical 2.33.7 comparison skips 14,141 previously tested positions. To use CrossOver on macOS, append the path to the Wine launcher and its bottle arguments.

```sh
WINEDLLOVERRIDES="winhttp=n,b" python3 Authoring/FootprintAudit/run.py "$GAME" "$RESULTS" "$WINE" --bottle "$BOTTLE"
```

## Shutdown and results

The survey waits for Snowfall, syncs physics, then measures one snapshot. The batch player's window can stop repainting during this CPU-bound part. Follow `probe.log` for progress. The survey flushes the two tables periodically and closes them before writing `SAVED`.

The probe calls Unity's quit API on the same frame as the final write. Unity handles scene disposal during normal shutdown. During testing under CrossOver the player sometimes stalled after extra frames for rendering or unloading. Keep graphics enabled because the estate requires supported materials.

The log records `REQUEST_QUIT` and Unity's `QUITTING` callback. The launcher writes `DONE` only after a zero exit status and a check of both table lengths and final line endings. Under CrossOver it also verifies that the Unity process associated with the launcher has exited. A timeout or incomplete report exits with an error and preserves the files for diagnosis. The host allows ten minutes for the survey and thirty seconds for shutdown. The [shared Unity supervisor](../UnityAudit/README.md) identifies this invocation with a unique process token and limits timeout cleanup to that run.

`sites.tsv` records the surface, height, eligibility and location. `marks.tsv` records each placement and the measured clearance and support of the visible tread and the full mesh. A complete run can still reveal footprint problems. Check the `mark`, `bad` and `badPaint` columns. See [the ground audit](../GROUND_AUDIT.md) for the interpretation of these results.

Run the launcher tests without Unity with `python3 Authoring/FootprintAudit/test_shutdown.py`.
