"""Run the production Photon adapter and native world in a private loopback fixture."""
from contextlib import contextmanager
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import time

ROOT = Path(__file__).resolve().parent
HOST = "127.0.0.1"
PORTS = (38930, 38931, 38932)


def digest(file):
    with file.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def run(exe, *args, cwd, log):
    with log.open("w") as output:
        return subprocess.Popen([exe, *args], cwd=cwd, stdout=output, stderr=subprocess.STDOUT)


def wait(check, processes, seconds, label):
    until = time.monotonic() + seconds
    while time.monotonic() < until:
        if check():
            return
        for p in processes:
            if p.poll() is not None:
                raise RuntimeError(f"{p.args[0]} exited {p.returncode} during {label}")
        time.sleep(.05)
    raise RuntimeError("Timed out during " + label)


def stop(p):
    if p.poll() is None:
        p.terminate()
        try:
            p.wait(10)
        except subprocess.TimeoutExpired:
            p.kill()
            p.wait()


@contextmanager
def host(dest, init=False, world_dir="world"):
    dest.mkdir()
    cfg = json.loads((ROOT / world_dir / "data/cabaret.json").read_text())
    # Bring six cups within player A's reach, as in multiplayer/trial.py.
    for i in range(6):
        cfg["drinks"][i] = [(i - 2.5) * .34, .035, cfg["arrivals"][0][2] + 1.45]
    (dest / "test.json").write_text(json.dumps(cfg))
    settings = (ROOT / "ServerHost/config/server/config.yml.example").read_text()
    for i, port in enumerate(PORTS):
        settings = settings.replace(str(27000 + i), str(port))
    settings = settings.replace("203.0.113.10", HOST).replace("enabled: true", "enabled: false")
    (dest / "config.yml").write_text(settings)
    (dest / "control").mkdir()
    rooms = [] if init else [{"room": "SpillLab", "requested_open": True}]
    (dest / "control/rooms.json").write_text(json.dumps(rooms))
    if not init:
        shutil.copyfile(ROOT / "init/settings.sqlite3", dest / "settings.sqlite3")
    world = run(ROOT / world_dir / "red-native-world", "state", "test.json", cwd=dest, log=dest / "world.log")
    try:
        bridge = dest / "state/bridge.sock"
        wait(bridge.exists, [world], 12, "native world")
        adapter = run(ROOT / "build/red-luxon-native", bridge, cwd=dest, log=dest / "adapter.log")
        try:
            wait((dest / "settings.sqlite3").exists, [world, adapter], 10, "adapter database")
            time.sleep(1)
            bindings = subprocess.check_output(
                ["/usr/sbin/lsof", "-nP", "-a", "-p", str(adapter.pid), "-iUDP"], text=True)
            (dest / "bindings.txt").write_text(bindings)
            endpoints = {line.split()[-1] for line in bindings.splitlines()[1:]}
            if endpoints != {f"{HOST}:{p}" for p in PORTS}:
                raise RuntimeError("Unexpected adapter bindings " + str(endpoints))
            yield world, adapter
        finally:
            stop(adapter)
    finally:
        stop(world)


if __name__ == "__main__":
    # Bootstrap the database before advertising the first room.
    with host(ROOT / "init", init=True, world_dir="world2"):
        print((ROOT / "init/bindings.txt").read_text())
    subprocess.run([sys.executable, ROOT / "ServerHost/tools/luxon_settings.py",
                    ROOT / "init/settings.sqlite3", "--capacity", "60"], check=True)
