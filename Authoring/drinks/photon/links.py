"""Delay isolated GameServer UDP datagrams, forwarding payloads unchanged on loopback."""
from contextlib import contextmanager, ExitStack
import heapq
import itertools
import json
import random
import select
import socket
import threading
import time

from fixture import HOST


@contextmanager
def links(folder, mode):
    if mode == "direct":
        yield
        return

    server = (HOST, 38932)
    connections = {}
    peer = {}
    log = {}
    stop = threading.Event()
    rng = random.Random(294)
    failed = []

    def route():
        pending = []
        order = itertools.count()
        try:
            while not stop.is_set():
                now = time.monotonic()
                while pending and pending[0][0] <= now:
                    when, _, sock, dest, payload = heapq.heappop(pending)
                    sock.sendto(payload, dest)
                    rec = log[connections[sock]]
                    rec["lateMs"] = max(rec["lateMs"], round((now - when) * 1000, 3))
                wait = max(0, min(.01, pending[0][0] - now)) if pending else .01
                ready = select.select(list(connections), [], [], wait)[0]
                for sock in ready:
                    while True:
                        try:
                            packet, addr = sock.recvfrom(65535)
                        except BlockingIOError:
                            break
                        if addr[0] != HOST:
                            continue
                        response = addr == server
                        if not response:
                            if peer.setdefault(sock, addr) != addr:
                                continue
                            dest = server
                        else:
                            if sock not in peer:
                                continue
                            dest = peer[sock]
                        rec = log[connections[sock]]
                        rec["toClient" if response else "toServer"] += 1
                        rec["bytesToClient" if response else "bytesToServer"] += len(packet)
                        when = time.monotonic() + (rec["baseMs"] + rng.randrange(19)) * .001
                        heapq.heappush(pending, (when, next(order), sock, dest, packet))
        except Exception as exc:
            failed.append(exc)

    with ExitStack() as sockets:
        for role, port, ms in [("A", 38942, 10), ("B", 38952, 130 if mode == "far" else 85)]:
            sock = sockets.enter_context(socket.socket(socket.AF_INET, socket.SOCK_DGRAM))
            sock.bind((HOST, port))
            sock.setblocking(False)
            connections[sock] = role
            log[role] = dict(baseMs=ms, jitterMs=[0, 18], toClient=0, toServer=0,
                             bytesToClient=0, bytesToServer=0, lateMs=0)
        thread = threading.Thread(target=route, daemon=True)
        thread.start()
        try:
            yield
        finally:
            stop.set()
            thread.join(timeout=2)
            (folder / "links.json").write_text(json.dumps(log, indent=2) + "\n")
            if failed:
                raise failed[0]
