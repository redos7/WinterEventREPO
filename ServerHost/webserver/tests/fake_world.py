#!/usr/bin/env python3
"""Pretend to be the adapter for the web tests: rewrite control/state.json every second (fresh timestamp), two players,
one team, a film on the screen. Usage: fake_world.py /opt/starlight/control"""
import json
import os
import sys
import time

control = sys.argv[1]
while True:
    state = {"backend": "rust_native", "timestamp": time.time(), "connections": 4, "rooms": [{
        "room": "Starlight Cabaret", "app": "app", "version": "v", "open": True, "worker_connected": True, "password": False,
        "capacity": 60, "players": [{"actor": 1, "name": "Petya"}, {"actor": 2, "name": "Masha"}, {"actor": 9, "name": "srv", "server": True}],
        "native_world": {"tick": int(time.time() * 50), "capacity": 60,
                         "players": [{"actor": 1, "role": {"kind": "host"}, "wing": 3}, {"actor": 2, "role": {"kind": "guest"}}],
                         "quest": {"teams": [{"id": 1, "name": "Owls", "members": [1, 2], "place": None}],
                                   "scores": [{"actor": 1, "name": "Petya", "points": 12}, {"actor": 2, "name": "Masha", "points": 5}]},
                         "screen_play": {"title": "A winter film", "source": "youtube"}}}]}
    tmp = os.path.join(control, "state.json.tmp")
    with open(tmp, "w") as f:
        json.dump(state, f)
    os.replace(tmp, os.path.join(control, "state.json"))
    time.sleep(1)
