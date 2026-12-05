#!/usr/bin/env python3
"""Capture one player's authoritative hand state through a real native-world Unix socket.

Usage: python3 capture_hand_impact.py /path/to/red-native-world /path/to/cabaret.json
Requires the macOS world binary and a build which sends player.hand_prop. No network server is contacted.
"""
import argparse
import csv
import hashlib
import itertools
import json
import math
from pathlib import Path
import socket
import subprocess
import tempfile
import time

ROOM = "HandImpactQA"
FIELDS = "index px py pz qx qy qz qw vx vy vz wx wy wz holder flags".split()


def run(binary, map_file, output):
    output.mkdir(parents=True, exist_ok=True)
    # macOS limits Unix socket paths. A short, private, disposable state directory also isolates saved games.
    with tempfile.TemporaryDirectory(prefix="handhit-", dir="/tmp") as private:
        root = Path(private)
        with (root / "engine.log").open("w") as log:
            server = subprocess.Popen([binary, root, map_file], stdout=log, stderr=log)
            try:
                endpoint = root / "bridge.sock"
                for _ in range(500):
                    if endpoint.exists() or server.poll() is not None:
                        break
                    time.sleep(.01)
                if not endpoint.exists():
                    raise RuntimeError((root / "engine.log").read_text())
                with socket.socket(socket.AF_UNIX, socket.SOCK_STREAM) as client:
                    client.settimeout(4)
                    client.connect(str(endpoint))
                    with client.makefile("rb") as incoming:
                        capture(client, incoming, binary, map_file, output)
            finally:
                if server.poll() is None:
                    server.terminate()
                server.wait(timeout=6)


def capture(client, incoming, binary, map_file, output):
    request_ids, sequences = itertools.count(1), itertools.count(1)

    def request(op, **parameters):
        num = next(request_ids)
        cmd = dict(op=op, **parameters)
        client.sendall(json.dumps(dict(v=1, id=num, command=cmd), separators=(",", ":")).encode() + b"\n")
        reply = json.loads(incoming.readline())
        assert reply["id"] == num, reply
        return reply

    def call(op, **parameters):
        reply = request(op, **parameters)
        assert reply["ok"], reply
        return reply["data"]

    def snapshot():
        return call("snapshot", room=ROOM)

    def look(yaw, pitch, pull=None):
        seq = next(sequences)
        sample = dict(seq=seq, direction=[0, 0], yaw=yaw, pitch=pitch)
        if pull is not None:
            sample.update(pull=pull, turn=[0., 0., 0., 1.])
        return call("input", room=ROOM, actor=1, input=sample)

    def grab(index, point):
        return request("action", room=ROOM, actor=1, action=dict(action="prop_grab", prop=index, point=point))

    call("create", room=ROOM)
    opened = call("open", room=ROOM, open=True)
    call("join", room=ROOM, actor=1, name="Holder")
    time.sleep(.6)
    first = snapshot()
    x, y, z = first["players"][0]["position"]
    eye = [x, y+.65, z]
    assert "hand_prop" not in first["players"][0]
    index = None
    for distance, i, point in sorted((math.dist(row[:3],eye), i, row[:3]) for i, row in enumerate(first["props"])):
        if distance > 4:
            break
        dx, dy, dz = [a-b for a,b in zip(point, eye)]
        look(math.degrees(math.atan2(dx,dz)), -math.degrees(math.atan2(dy, math.hypot(dx,dz))))
        if grab(i, point)["ok"]:
            index = i
            break
    assert index is not None, "no unobstructed prop in reach"
    kind = opened["prop_defs"][index]["kind"]

    # Lift in front of the player, away from the table. Throw across the hall and slightly down.
    # yaw/pitch are supplied ahead of the throw on the input stream. This tests a successful throw
    # with no packet loss and works across both throw request schemas.
    look_yaw, look_pitch = 90., 12.
    pull = [x, y+1.25, z+1.5]
    for _ in range(55):
        look(look_yaw, look_pitch, pull)
        time.sleep(.02)
    capture_len, held_samples, strength = 76, 12, .4
    samples, raw = [], []
    start = time.monotonic()
    throw_tick = None
    while len(samples) < capture_len:
        sc = snapshot()
        tick = sc["tick"]
        if samples and samples[-1]["tick"] == tick:
            time.sleep(.001)
            continue
        if samples and samples[-1]["tick"] + 1 != tick:
            raise RuntimeError("An IPC observation missed a tick. Repeat the capture.")
        p = sc["players"][0]
        motion = p["hand_prop"]
        common = sc["props"][index]
        assert len(motion) == 16 and motion[0] == index and motion[1:8] == common[:7] and motion[14:] == common[7:9]
        ms = round(1000*(time.monotonic()-start), 3)
        samples.append(dict(tick=tick, ack=p["ack"], wall_ms=ms, **dict(zip(FIELDS, motion))))
        raw.append(dict(tick=tick, ack=p["ack"], wall_ms=ms, hand_prop=motion, props_entry=common))
        if len(samples) == held_samples:
            throw_result = call("action", room=ROOM, actor=1, action=dict(action="prop_throw",strength=strength))
            throw_tick = throw_result["tick"]
        look(look_yaw, look_pitch, pull if len(samples)<held_samples else None)
    assert all(r["holder"]==1 and r["flags"] >> 1 == 1 for r in samples[:held_samples])
    assert all(r["holder"]==0 and r["flags"] >> 1 == 0 for r in samples[held_samples:])
    # Gravity and free damping cannot add upwards speed this rapidly. This is the measured
    # collision response in a free body, not a contact callback or a guess from a rendered pose.
    hits = [(a,b) for a,b in zip(samples[held_samples:],samples[held_samples+1:])
            if a["vy"] < -1. and b["vy"]-a["vy"] > .8]
    assert hits, "no collision visible in the free body's vertical velocity"
    pre, post = hits[0]
    info = call("status")
    result = {
        "binary_sha256": hashlib.sha256(binary.read_bytes()).hexdigest(),
        "map_sha256": hashlib.sha256(map_file.read_bytes()).hexdigest(),
        "engine": info["engine"], "tick_hz": info["tick_hz"], "actor_count":1,
        "map_prop_count": len(first["props"]), "prop_index": index, "prop_kind":kind,
        "ticks_recorded":len(samples), "tick_first":samples[0]["tick"], "tick_last":samples[-1]["tick"],
        "throw_accepted_tick": throw_tick, "throw_strength":strength, "yaw":look_yaw, "pitch":look_pitch,
        "tick_free_flight_first":samples[held_samples]["tick"], "before_impact":pre, "at_impact":post,
        "final_state":samples[-1], "all_poses_and_holder_flags_match_common_snapshot":True,
        "physics_errors":info["physics_errors"], "transport":"isolated Unix IPC (no Photon / Unity client)"
    }
    (output/"hand-impact.jsonl").write_text("".join(json.dumps(r,separators=(",",":"))+"\n" for r in raw))
    with (output/"hand-impact.csv").open("w", newline="") as f:
        writer = csv.DictWriter(f,fieldnames=["tick","ack","wall_ms",*FIELDS]); writer.writeheader();writer.writerows(samples)
    (output/"hand-impact-summary.json").write_text(json.dumps(result,indent=2)+"\n")
    print(json.dumps(result,indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary",type=Path)
    parser.add_argument("map",type=Path)
    parser.add_argument("--output",default=Path(__file__).resolve().parent,type=Path)
    args=parser.parse_args()
    run(args.binary.resolve(),args.map.resolve(),args.output.resolve())
