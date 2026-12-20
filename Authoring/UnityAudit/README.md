# Unity batch audits

These helpers are only for disposable R.E.P.O. players. Build one probe into a fresh BepInEx game copy with the matching Cabaret client. Keep that copy separate from play and from the release package. Use Python 3.11 or newer.

## Choosing a runner

| Check | Entry point |
| --- | --- |
| All 23 quest rooms with four Unity players and simulated UDP delay and loss | [Quest audit](../quest/multiplayer/README.md) |
| Grid and terrain faces | [Footprint survey](../FootprintAudit/README.md) |
| Local relay with two players | [Spill relay](../drinks/multiplayer/README.md) |
| Two players with a private Photon adapter | [Photon trial](../drinks/photon/README.md) |
| Train, drink rendering, standalone probes and captures | See below |

In the checkout, set `probe` to `train/TrainCheck` or `drinks/DrinkPlayerCheck` and `game` to an absolute path. Start each variant in its own copy.

```sh
runner="$PWD/Authoring/UnityAudit/run.py"
dotnet build "Authoring/$probe.csproj" -c Release -p:GameRoot="$game" -o "$game/BepInEx/plugins"
cd "$game"
```

For a train run use the following command. On Windows use the corresponding Python and game paths. On CrossOver set the Wine launcher and bottle.

```sh
WINEDLLOVERRIDES="winhttp=n,b" python3 "$runner" \
  --report TrainCheck.txt --match '^PASS$' \
  --require TrainCheck.jpg TrainDusk.jpg Bend.jpg Crossing.jpg \
  -- "$WINE" --bottle "$BOTTLE" ./REPO.exe -batchmode --train-check -force-d3d11 -logFile train.log
```

For drink rendering add `-drinkCheckCpu` to exercise the fallback mesh.

```sh
WINEDLLOVERRIDES="winhttp=n,b" python3 "$runner" \
  --report DrinkPlayerCheck.json --match '"failed":\s*\[\]' --require DrinkPlayerCheck.png \
  -- "$WINE" --bottle "$BOTTLE" ./REPO.exe -batchmode -force-d3d11 -logFile drinks.log
```

For other probes, set `--report` to the final log and `--match` to a multiline regular expression for its completion line. For example, the yard survey uses `--match '^Success$'`. Add expected images or tables with `--require`. Without a pattern, the first write to the report starts the shutdown deadline. Use that mode only for reports written once at the end.

## What counts as a completed run

The probe should close its writers, release any quit veto and request exit on the same frame. Keep setup and measured animation frames. Return a nonzero status for a probe error, cleanup failure or timeout. Write any failure detail before exiting.

The supervisor waits for the wrapper and the associated game process, using a per-invocation token to distinguish concurrent players under CrossOver. A successful standalone run needs a zero exit status and new, nonempty outputs. The survey and multiplayer runners also verify their own shutdown acknowledgements and results. The default standalone limits are 600 seconds to run and 30 seconds to exit after the report. Override them with `--timeout` and `--quit-timeout` in seconds. A timeout preserves evidence, stops the affected test processes and fails the run.

Run the launcher regression tests from the checkout without starting Unity.

```sh
python3 -m unittest discover -s Authoring/UnityAudit
python3 -m unittest discover -s Authoring/FootprintAudit
python3 -m unittest discover -s Authoring/drinks/multiplayer
```
