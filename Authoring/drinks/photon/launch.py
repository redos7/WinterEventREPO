"""Launch disposable Windows Unity players against a private Photon room on macOS."""
import json
import os
from pathlib import Path
import subprocess
import sys
import time

from fixture import ROOT, digest, host, stop, wait
from links import links

wine = Path.home() / "Applications/CrossOver.app/Contents/SharedSupport/CrossOver/bin/wine"


def player(pair, role, mode, stall):
    directory = pair / role
    args = [
        wine, "--bottle", "Steam", "--wait", directory / "REPO.exe", "-batchmode",
        "-force-d3d11", "-nologin", "-noaudio", "-logFile", "check.log",
        "-spillActor", role, "-spillPort", "38930",
    ]
    if mode != "direct":
        args += ["-spillGamePort", "38942" if role == "A" else "38952"]
    if role == "B":
        args += ["-spillStallMs", str(stall)]
    with (pair / (role + ".out")).open("w") as output:
        return subprocess.Popen(args, cwd=directory, env=dict(os.environ, WINEDLLOVERRIDES="winhttp=n,b"),
                                stdout=output, stderr=subprocess.STDOUT)


def pairing(name, mode, stall, variant, extra=0, warmup=17):
    if not name.replace("-", "").isalnum() or mode not in ("wan", "direct", "far"):
        raise ValueError("Expected a fresh run name and a direct, wan or far route.")
    if not 0 <= stall <= 1000 or not 0 <= extra <= 58 or variant not in ("client", "latest"):
        raise ValueError("Invalid stall, guest count or build.")
    pair = ROOT / name
    pair.mkdir()
    dll = ROOT / variant / "plugins/StarlightCabaret.dll"
    world = "world2" if variant != "client" else "world"
    live = ROOT / "live/bin/Release/netstandard2.1/LiveSpill.dll"
    crowd = ROOT / "crowd/bin/Release/net10.0/Crowd.dll"
    binaries = [dll, live, ROOT / world / "red-native-world", ROOT / "build/red-luxon-native"]
    if extra:
        binaries.append(crowd)
    hashes = {f.name: digest(f) for f in binaries}
    for role in "AB":
        subprocess.run(["cp", "-cR", ROOT / "base", pair / role], check=True)
        for plugin in (dll, live):
            target = pair / role / "BepInEx/plugins" / plugin.name
            subprocess.run(["cp", "-c", plugin, target], check=True)
            if digest(target) != hashes[plugin.name]:
                raise RuntimeError(f"Plugin changed for {role}")
    props = dict(link=mode, stallMs=stall, warmup=warmup, version=variant, extra=extra, hashes=hashes)
    (pair / "settings.json").write_text(json.dumps(props, indent=2) + "\n")
    processes = []
    guests = None
    print("START", name, mode, stall, extra, flush=True)

    def event(role):
        path = pair / role / "events.txt"
        return path.read_text(errors="replace") if path.exists() else ""

    def check():
        for role in "AB":
            if " ERROR " in event(role):
                raise RuntimeError(role + " " + event(role)[-1100:])
        if guests and guests.poll() is not None:
            raise RuntimeError((pair / "crowd.log").read_text()[-600:])

    with host(pair / "server", world_dir=world) as servers, links(pair, mode):
        try:
            for role in "AB":
                processes.append(player(pair, role, mode, stall))
                wait(lambda: check() or " READY " in event(role), [*processes, *servers], 66, role + " room join")
                print("READY", role, event(role).splitlines()[-1], flush=True)
            if extra:
                with (pair / "crowd.log").open("w") as output:
                    guests = subprocess.Popen(["dotnet", crowd, str(extra)], cwd=pair, stdout=output,
                                              stderr=subprocess.STDOUT)
                wait(lambda: check() or (pair / "crowd-ready").exists(), [*processes, *servers], 32, "guest joins")
                print("READY", extra, "guests", flush=True)
            until = time.monotonic() + warmup
            while time.monotonic() < until:
                check()
                time.sleep(.1)
            for role in "AB":
                (pair / role / "go").touch()
            print("GO", name, flush=True)
            wait(lambda: check() or all((pair / role / "complete").exists() for role in "AB"),
                 [*processes, *servers], 30, "six confirmed spills")
            time.sleep(.3)
        finally:
            if guests:
                (pair / "crowd-stop").touch()
                try:
                    guests.wait(5)
                except subprocess.TimeoutExpired:
                    stop(guests)
            for role in "AB":
                (pair / role / "stop").touch()
            for p in processes:
                try:
                    p.wait(25)
                except subprocess.TimeoutExpired:
                    stop(p)

    comparison = subprocess.run([sys.executable, ROOT / "compare.py", "--expect-stall-ms", str(stall)],
                                cwd=pair, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    (pair / "results.txt").write_text(comparison.stdout)
    print(name, comparison.stdout, flush=True)
    verified = subprocess.run([sys.executable, ROOT / "verify.py", pair])
    return comparison.returncode or verified.returncode or (guests.returncode if guests else 0)


if __name__ == "__main__":
    if not sys.argv[1:]:
        raise SystemExit("Use launch.py NAME,LINK,STALL_MS,BUILD[,EXTRA_PLAYERS] ...")
    rc = 0
    for arg in sys.argv[1:]:
        name, mode, stall, variant, *extra = arg.split(",")
        if len(extra)>1:
            raise SystemExit("Use one optional guest count.")
        rc |= pairing(name, mode, int(stall), variant, *map(int, extra))
    sys.exit(rc)
