"""Launch disposable Windows Unity players against a private Photon room on macOS."""
import json
import subprocess
import sys
import time

from fixture import ROOT, digest, host, stop, wait
from links import links

if not (ROOT / "paired.py").is_file():
    sys.path.insert(0, str(ROOT.parent / "multiplayer"))
from paired import check_running, compare, events, finish, launch, stop_all


def player(pair, role, mode, stall):
    args = ["-spillActor", role, "-spillPort", "38930"]
    if mode != "direct":
        args += ["-spillGamePort", "38942" if role == "A" else "38952"]
    if role == "B":
        args += ["-spillStallMs", str(stall)]
    return launch(pair, role, args)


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

    def check():
        check_running(pair, processes)
        if guests and guests.poll() is not None:
            raise RuntimeError((pair / "crowd.log").read_text()[-600:])

    with host(pair / "server", world_dir=world) as servers, links(pair, mode):
        try:
            for role in "AB":
                processes.append(player(pair, role, mode, stall))
                wait(lambda: check() or " READY " in events(pair, role), servers, 66, role + " room join")
                print("READY", role, events(pair, role).splitlines()[-1], flush=True)
            if extra:
                with (pair / "crowd.log").open("w") as output:
                    guests = subprocess.Popen(["dotnet", crowd, str(extra)], cwd=pair, stdout=output,
                                              stderr=subprocess.STDOUT)
                wait(lambda: check() or (pair / "crowd-ready").exists(), servers, 32, "guest joins")
                print("READY", extra, "guests", flush=True)
            until = time.monotonic() + warmup
            while time.monotonic() < until:
                check()
                time.sleep(.1)
            for role in "AB":
                (pair / role / "go").touch()
            print("GO", name, flush=True)
            wait(lambda: check() or all((pair / role / "complete").exists() for role in "AB"),
                 servers, 30, "six confirmed spills")
            time.sleep(.3)
            check()
            if guests:
                (pair / "crowd-stop").touch()
                if guests.wait(5):
                    raise RuntimeError((pair / "crowd.log").read_text()[-600:])
            finish(pair, processes)
        finally:
            try:
                if guests:
                    stop(guests)
            finally:
                stop_all(processes)

    comparison = compare(pair, stall)
    verified = subprocess.run([sys.executable, ROOT / "verify.py", pair])
    status = comparison or verified.returncode
    if not status:
        (pair / "DONE").write_text("PASS\n")
    return status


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
