"""Exercise two shoppers in disposable native rooms. Optionally relay actual Unity menu commands."""
import argparse
import json
import socket
import subprocess
import tempfile
import time
from pathlib import Path


class Players:
    def __init__(self, folder):
        self.roots = [folder / name for name in ("A", "B")] if folder else []
        self.step = 0
        for root in self.roots:
            print(root.name, self.read(root, "lavka.ready"), flush=True)

    @staticmethod
    def read(root, name):
        deadline = time.monotonic() + 150
        while not (root / name).exists():
            if (root / "lavka.error").exists():
                raise RuntimeError((root / "lavka.error").read_text())
            if time.monotonic() > deadline:
                raise TimeoutError(name)
            time.sleep(.04)
        return (root / name).read_text(encoding="utf-8-sig")

    def send(self, root, request):
        path = root / f"lavka.{self.step}.in"
        path.with_suffix(".tmp").write_text(json.dumps(request))
        path.with_suffix(".tmp").replace(path)

    def stop(self):
        for root in self.roots:
            self.send(root, {"stop": True})

    def exchange(self, state, defs, buys, rings, blocked=False):
        for actor, root in enumerate(self.roots, 1):
            request = dict(actor=actor, state=state)
            if not self.step:
                request["defs"] = defs
            if actor in buys:
                request["buy"] = buys[actor]
            self.send(root, request)
        name = f"lavka.{self.step}.out"
        self.step += 1
        replies = [json.loads(self.read(root, name)) for root in self.roots]
        if replies:
            assert replies[0]["board"] == replies[1]["board"]
        result = {}
        for actor in (1, 2):
            kind = buys.get(actor)
            expected = None
            if kind is not None and not blocked:
                expected = (dict(action="drink_buy", kind=kind) if kind < 6 else
                            dict(action="festive_buy", kind=kind-6, physical=True))
            if replies:
                r = replies[actor-1]
                assert r["wallet"] == wallets(state)[actor] and r["rings"] == rings, r
                lines = r["board"].splitlines()
                assert len(lines) == 13, lines
                prices = state["festive"]["prices"]
                for k, price in enumerate([1]*6 + prices):
                    line = lines[k+1 if k < 6 else k+2]
                    if k >= 6:
                        left = (12 if k == 10 else 6) - sum(x["kind"] == k-6 for x in state["festive"]["items"])
                        assert r["stock"][k-6] == left, r["stock"]
                        if left == 0:
                            assert "нет" in line and r["notes"][k] == "нет в продаже"
                            continue
                    assert f"<b>{price}</b>" in line and f"{price} мон." in r["notes"][k], r
                assert r["order"] == expected, (expected, r)
                expected = r["order"]
            if expected:
                result[actor] = expected
        return result


def wallets(state):
    return {p["actor"]: p["tokens"] for p in state["players"]}


def exercise(wire, players):
    seq = rings = 0

    def call(op, error=None, **fields):
        nonlocal seq
        seq += 1
        command = dict(op=op, room=room, **fields)
        wire.write(json.dumps(dict(v=1, id=seq, command=command)).encode()+b"\n")
        ans = json.loads(wire.readline())
        assert ans["id"] == seq
        if error:
            assert not ans["ok"] and ans["error"] == error, (op, ans.get("error"))
        else:
            assert ans["ok"], (op, ans.get("error"))
            return ans["data"]

    for room, rounds in [("Mixed", [{1: 0}, {2: 9}, {1: 7, 2: 7}]),
                         ("LastSix", [{1: 6, 2: 6}]*2 + [{1: 6}, {2: 6}])]:
        call("create")
        defs = call("open", open=True)["prop_defs"]
        for actor in (1, 2):
            call("join", actor=actor, name=f"Buyer{actor}")
        time.sleep(.3)
        state = call("snapshot")
        balance = {1: 3, 2: 3}
        goods = []
        assert wallets(state) == balance and not state["festive"]["items"]
        for buys in rounds:
            # Collect same-snapshot orders before dispatching either to the single room.
            orders = players.exchange(state, defs, buys, rings)
            for actor, order in orders.items():
                call("action", actor=actor, action=order)
                if order["action"] == "drink_buy":
                    balance[actor] -= 1
                else:
                    goods.append(order["kind"])
                    balance[actor] -= state["festive"]["prices"][order["kind"]]
                assert wallets(call("snapshot")) == balance
            rings += 1
            time.sleep(.6 if players.roots else .12)
            state = call("snapshot")
            items = state["festive"]["items"]
            assert sorted(x["kind"] for x in items) == sorted(goods)
            props = [x["prop"] for x in items]
            assert all(x["owner"] == 0 for x in items)
            if room == "Mixed":
                cup = state["drinks"][30]
                assert (cup["bought"], cup["serial"], cup["sips"]) == (1, 1, 3)
                props.append(cup["prop"])
            assert len(set(props)) == len(props)
            assert all(state["props"][i][1] > .5 for i in props)
            print(room, buys, "wallets", balance, "props", props, flush=True)
        players.exchange(state, defs, {1: 6, 2: 6}, rings, blocked=True)
        error = "no_tokens" if room == "Mixed" else "festive_sold_out"
        for actor in (1, 2):
            call("action", actor=actor, action=dict(action="festive_buy", kind=0, physical=True), error=error)
        after = call("snapshot")
        assert wallets(after) == balance and after["festive"]["items"] == state["festive"]["items"]
        players.exchange(after, defs, {}, rings)
        print("rejected twice without mutation:", error, flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("world", type=Path, help="Directory with red-native-world and data/cabaret.json")
    parser.add_argument("--clients", type=Path, help="Parent of isolated players A and B running LavkaMultiplayerCheck")
    args = parser.parse_args()
    players = Players(args.clients)
    try:
        with tempfile.TemporaryDirectory(prefix="lavka-") as temp:
            path = Path(temp)
            data = json.loads((args.world/"data/cabaret.json").read_text())
            data["arrivals"][:2] = [[17.85, 1., -24.40], [17.85, 1., -25.60]]
            scenario = path/"test.json"
            scenario.write_text(json.dumps(data))
            with subprocess.Popen([args.world/"red-native-world", path, scenario], stdout=subprocess.DEVNULL) as proc:
                try:
                    for _ in range(240):
                        if (path/"bridge.sock").exists() or proc.poll() is not None:
                            break
                        time.sleep(.025)
                    with socket.socket(socket.AF_UNIX, socket.SOCK_STREAM) as sock:
                        sock.settimeout(10)
                        sock.connect(str(path/"bridge.sock"))
                        with sock.makefile("rwb", buffering=0) as wire:
                            exercise(wire, players)
                finally:
                    proc.terminate()
                    proc.wait(timeout=5)
    finally:
        players.stop()
    print("PASS", "two Unity clients" if players.roots else "native only")


if __name__ == "__main__":
    main()
