"""Verify Photon joins, authority, presentation deadlines and camera output for each run."""
import json
from pathlib import Path
import sys

ORDER = [5, 0, 1, 2, 3, 4]
LIMIT_MS = 17


def field(row, key):
    return next(w.split("=", 1)[1] for w in row[2:] if w.startswith(key + "="))


def read(directory, role, stall):
    rows = [s.split() for s in (directory / role / "events.txt").read_text().splitlines()]

    def group(key):
        return [r for r in rows if len(r) > 1 and r[1] == key]

    def one(key):
        [entry] = group(key)
        return entry

    def values(key, name, convert=int):
        return [convert(field(row, name)) for row in group(key)]

    def column(key, n):
        return [int(row[n]) for row in group(key)]

    phases = ["ConnectedToNameServer", "ConnectedToMasterServer", "Joined"]
    assert [row[2] for row in group("NET") if row[2] in phases] == phases
    assert rows[-1][1:] == ["DONE", "6"] and not group("ERROR")
    ready = one("READY")
    assert field(one("HELLO"), "actor") == field(ready, "actor")
    assert field(one("HELLO"), "tickHz") == "50" and field(one("HELLO"), "patch") == "True"
    assert field(one("COMPLETE"), "observed") == "6"
    ticks = column("received", 2)
    assert len(ticks) == 6 and ticks == sorted(set(ticks))
    assert values("received", "count") == [1] * 6
    assert values("received", "thrown", str) == ["True" if i % 2 else "False" for i in ORDER]
    for key in ("captured", "received", "empty", "rendered"):
        assert values(key, "cup") == ORDER
    for key in ("empty", "effect", "visible", "rendered"):
        assert column(key, 2) == list(range(1, 7)) and values(key, "tick") == ticks
    assert column("captured", 2) == ticks and column("captured", 3) == [stall] * 6
    assert all(code in (189, 190) for code in values("captured", "code"))
    assert column("stall", 2) == (ticks if stall else [])
    assert len(group("warmup_stall")) == int(stall > 0)
    assert all(ms >= stall - 1 for ms in column("warmup_stall", 2) + column("stall", 3))
    keys = ["inputs", "actions", "events", "bytes", "motion", "props", "patches", "wholes"]
    traffic = {k: int(field(one("traffic"), k)) for k in keys}
    assert all(traffic[k] > 0 for k in keys if k != "actions")
    assert traffic["actions"] == (12 if role == "A" else 0)
    due = values("received", "due")
    lead = values("received", "leadTicks")
    assert all(d > 0 and d - t == n and n <= 32 for d, t, n in zip(due, ticks, lead))
    info = dict(epoch=field(ready, "epoch"), actor=field(ready, "actor"), tick=ticks, due=due,
                leadTicks=lead, rttMs=values("received", "rtt"), pingReports=column("ping", 2),
                stallMs=column("stall", 3), warmupStallMs=column("warmup_stall", 2), traffic=traffic,
                deadline=values("rendered", "dueWallMs", float),
                renderMinusDeadline=values("rendered", "offsetMs", float),
                maxFrameGapMs=max(column("frame_gap", 2), default=0))
    for k in ("captured", "received", "effect", "empty", "visible", "rendered"):
        info[k] = column(k, 0)
    return info


def verify(directory):
    meta = json.loads((directory / "settings.json").read_text())
    a, b = read(directory, "A", 0), read(directory, "B", meta["stallMs"])
    assert a["actor"] != b["actor"] and a["epoch"] == b["epoch"]
    assert a["tick"] == b["tick"] and a["due"] == b["due"]
    if meta["version"] != "client":
        assert a["pingReports"] and b["pingReports"]
    if meta["link"] != "direct":
        links = json.loads((directory / "links.json").read_text())
        assert set(links) == {"A", "B"}
        assert [links[r]["baseMs"] for r in "AB"] == [10, 130 if meta["link"] == "far" else 85]
        assert all(entry[k] > 0 for entry in links.values() for k in ("toServer", "toClient"))
    extra = meta.get("extra", 0)
    if extra:
        crowd = json.loads((directory / "crowd.json").read_text())
        assert crowd["passed"] and len(crowd["peers"]) == crowd["requested"] == extra
        actors = {int(a["actor"]), int(b["actor"])}
        for guest in crowd["peers"]:
            assert guest["complete"] and guest["population"] == extra + 2
            assert guest["inputs"] > 0 and guest["motion"] > 0 and guest["state"] == "Joined"
            actors.add(guest["actor"])
            assert [s["Cup"] for s in guest["spills"]] == ORDER
            assert [s["Tick"] for s in guest["spills"]] == a["tick"]
        assert len(actors) == extra + 2
    keys = ("captured", "received", "deadline", "effect", "empty", "visible", "rendered")
    delta = {k: [round(abs(x - y), 2) for x, y in zip(a[k], b[k])] for k in keys}
    passed = all(max(delta[k]) <= LIMIT_MS for k in ("deadline", "empty", "rendered"))
    result = dict(A=a, B=b, extra=extra, gapsMs=delta, passed=passed)
    (directory / "metrics.json").write_text(json.dumps(result, indent=2) + "\n")
    print(directory.name, "PASS" if passed else "MISS", a["leadTicks"], "RTT", a["rttMs"], b["rttMs"])
    for key in ("received", "deadline", "empty", "rendered"):
        print(key, delta[key], max(delta[key]))
    return passed


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Run without Python optimization so that all checks execute.")
    outcomes = [verify(Path(name)) for name in sys.argv[1:]]
    sys.exit(0 if outcomes and all(outcomes) else 1)
