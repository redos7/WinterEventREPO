"""Run the file relay with two clean APFS game copies under CrossOver."""
import argparse
from pathlib import Path
import subprocess
import sys
import time

from paired import check_running, compare, events, finish, launch, stop_all

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "photon"))
from stage import copy, stage


def prepare(game, pair):
    if pair.is_relative_to(game):
        raise ValueError("Choose a new test directory outside the source game.")
    pair.mkdir()
    build = pair / "build"
    subprocess.run(["dotnet", "build", HERE / "SpillCheck.csproj", "-c", "Release",
                    "-p:GameRoot=" + str(game), "-p:UseSharedCompilation=false",
                    "--artifacts-path", pair / "artifacts", "-o", build], check=True)
    first = pair / "A"
    stage(game, first)
    for dll in (game / "BepInEx/plugins/StarlightCabaret.dll", build / "SpillCheck.dll"):
        copy(dll, first / "BepInEx/plugins" / dll.name)
    copy(first, pair / "B")


def relay(pair, world, stall, options):
    players = []
    try:
        for role in "AB":
            flags = ["-spillRelay"]
            if role == "B":
                flags += ["-spillStallMs", str(stall)]
                if "--follow-b" in options:
                    flags.append("-spillPulse")
            players.append(launch(pair, role, flags))
        deadline = time.monotonic() + 90
        while True:
            check_running(pair, players)
            if all(" READY " in events(pair, role) for role in "AB"):
                break
            if time.monotonic() >= deadline:
                raise TimeoutError("Timed out waiting for both relay players to become ready")
            time.sleep(.1)
        with (pair / "trial.log").open("w") as output:
            subprocess.run([sys.executable, HERE / "trial.py", world, *options], cwd=pair,
                           stdout=output, stderr=subprocess.STDOUT, check=True)
        time.sleep(1)  # Let B drain the last delayed packets before both players flush.
        check_running(pair, players)
        finish(pair, players)
    finally:
        stop_all(players)
    status = compare(pair, stall)
    if not status:
        (pair / "DONE").write_text("PASS\n")
    return status


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game", type=Path, help="game directory with BepInEx and StarlightCabaret.dll")
    parser.add_argument("world", type=Path, help="matching unpacked native world")
    parser.add_argument("pair", type=Path, help="new test directory to create")
    parser.add_argument("--stall-ms", type=int, default=0, help="block B for 0–1000 ms per spill")
    parser.add_argument("--jitter", action="store_true")
    inputs = parser.add_mutually_exclusive_group()
    inputs.add_argument("--cadence-ms", type=int)
    inputs.add_argument("--follow-b", action="store_true")
    args = parser.parse_args()
    if not 0 <= args.stall_ms <= 1000 or (args.cadence_ms is not None and not 0 <= args.cadence_ms <= 980):
        parser.error("Expected a stall of 0–1000 ms and cadence of 0–980 ms")
    world, pair = args.world.resolve(), args.pair.resolve()
    for path in (world / "red-native-world", world / "data/cabaret.json"):
        if not path.is_file():
            parser.error(f"Missing {path}")
    options = ["--jitter"] if args.jitter else []
    if args.follow_b:
        options.append("--follow-b")
    if args.cadence_ms is not None:
        options.extend(["--cadence-ms", str(args.cadence_ms)])
    prepare(args.game.resolve(), pair)
    return relay(pair, world, args.stall_ms, options)


if __name__ == "__main__":
    sys.exit(main())
