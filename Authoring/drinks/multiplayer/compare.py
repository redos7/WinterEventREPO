"""Compare the wall times of two isolated players on the same machine."""
from argparse import ArgumentParser
from pathlib import Path
from statistics import median

parser = ArgumentParser(description=__doc__)
parser.add_argument("--expect-stall-ms", type=int, help="Require this requested stall on B for all six spills")
args = parser.parse_args()
errors = []


def read(client):
    text = (Path(client) / "events.txt").read_text()
    rows = [line.split() for line in text.splitlines()]
    keys = [row[1] for row in rows if len(row) >= 2]
    if keys.count("READY") != 1 or "ERROR" in keys:
        errors.append(f"{client} missing READY or reported an error")
    if not text.endswith("\n") or keys.count("DONE") != 1 or rows[-1][1:] != ["DONE", "6"]:
        errors.append(f"{client} did not finish with DONE 6")

    def events(key):
        return [row for row in rows if len(row) >= 3 and row[1] == key]

    ticks = [int(e[2]) for e in events("received")]
    if ticks != sorted(set(ticks)):
        errors.append(f"{client} duplicate or out-of-order spill ticks {ticks}")
    captures, stalls = events("captured"), events("stall")
    if captures or stalls or args.expect_stall_ms is not None:
        if [int(e[2]) for e in captures] != ticks:
            errors.append(f"{client} captured and received ticks differ")
        requested = [int(e[3]) for e in captures]
        expected = 0 if client == "A" else args.expect_stall_ms
        if expected is not None and requested != [expected] * 6:
            errors.append(f"{client} expected six requests of {expected} ms, got {requested}")
        if [int(e[2]) for e in stalls] != [int(e[2]) for e in captures if int(e[3]) > 0]:
            errors.append(f"{client} stall ticks differ from requested ticks")
        measured = [int(e[3]) for e in stalls]
        if any(ms < request - 1 for ms, request in zip(measured, (x for x in requested if x > 0))):
            errors.append(f"{client} measured stall shorter than requested")
        dispatch = [int(r[0]) - int(c[0]) for c, r in zip(captures, events("received"))]
        print(client, "requested", requested, "slept", measured, "capture to dispatch", dispatch, "ms")
        gaps = [int(e[2]) for e in events("frame_gap")]
        print(client, "frame gaps over 25 ms", len(gaps), "max", max(gaps, default=0), "ms")

    times = {}
    for key in ("received", "empty", "effect", "visible", "rendered"):
        entries = events(key)
        ids = [int(e[2]) for e in entries]
        if len(entries) != 6 or (key != "received" and ids != list(range(1, 7))):
            errors.append(f"{client} expected six ordered {key} events, got {ids}")
        times[key] = [int(e[0]) for e in entries]
    return times, ticks


a, ticks_a = read("A")
b, ticks_b = read("B")
if ticks_a != ticks_b:
    errors.append(f"different spill ticks A {ticks_a} B {ticks_b}")
for key in a:
    diff = [abs(x - y) for x, y in zip(a[key], b[key])]
    if not diff:
        continue
    print(key, diff, "median", median(diff), "max", max(diff), "ms")
    if key in ("empty", "rendered") and max(diff) > 17:
        errors.append(f"{key} exceeded 17 ms")
if errors:
    raise SystemExit("\n".join(errors))
