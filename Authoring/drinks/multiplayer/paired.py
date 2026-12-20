"""Shared lifecycle for the two disposable spill-test players."""
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
if not (HERE / "player.py").is_file():  # Photon copies both helpers to its scratch directory.
    sys.path.insert(0, str(HERE.parent.parent / "UnityAudit"))
from player import Player, stop_all, wait_all

WINE = Path.home() / "Applications/CrossOver.app/Contents/SharedSupport/CrossOver/bin/wine"


def launch(pair, role, flags):
    directory = pair / role
    for name in ("events.txt", "shutdown.log", "go", "complete", "stop", "msg0", "pulse"):
        if (directory / name).exists():
            raise RuntimeError(f"Expected a fresh player directory. Found {directory / name}")
    command = [WINE, "--bottle", "Steam", "--wait", directory / "REPO.exe", "-batchmode",
               "-force-d3d11", "-nologin", "-noaudio", "-logFile", "check.log", *flags]
    with (pair / (role + ".out")).open("w") as output:
        return Player(command, cwd=directory, env=dict(os.environ, WINEDLLOVERRIDES="winhttp=n,b"),
                      stdout=output, stderr=subprocess.STDOUT)


def events(pair, role):
    try:
        return (pair / role / "events.txt").read_text(errors="replace")
    except (FileNotFoundError, PermissionError):
        return ""


def check_running(pair, players):
    for role, player in zip("AB", players):
        trace = events(pair, role)
        if " ERROR " in trace or player.poll() is not None:
            raise RuntimeError(f"{role} failed or exited before stop. See {pair / role}\n{trace[-1100:]}")


def finish(pair, players):
    # The second player may still need live network traffic while the first
    # is finishing. Signal both before starting their shared shutdown clock.
    for role in "AB":
        (pair / role / "stop").touch()
    wait_all(players, timeout=30)
    for role in "AB":
        report = pair / role / "shutdown.log"
        if not report.is_file() or report.read_text() != "SAVED\nREQUEST_QUIT\nQUITTING\n":
            raise RuntimeError(f"Incomplete Unity shutdown. See {report}")


def compare(pair, stall):
    result = subprocess.run([sys.executable, HERE / "compare.py", "--expect-stall-ms", str(stall)],
                            cwd=pair, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    (pair / "results.txt").write_text(result.stdout)
    print(pair.name, result.stdout, flush=True)
    return result.returncode
