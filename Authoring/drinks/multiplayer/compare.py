"""Compare the wall times of the two isolated players on the same machine."""
from pathlib import Path
from statistics import median

def read(client):
    rows = (Path(client) / "events.txt").read_text().splitlines()
    assert rows[-1].endswith("DONE 6"), rows[-1]
    times = {}
    for key in ("received", "empty", "effect", "visible", "rendered"):
        events = [row.split() for row in rows if row.split()[1] == key]
        assert len(events) == 6, (client, key, events)
        if key != "received":
            assert [int(e[2]) for e in events] == list(range(1, 7)), (key, events)
        times[key] = [int(e[0]) for e in events]
    return times

a, b = read("A"), read("B")
for key in a:
    diff = [abs(x-y) for x,y in zip(a[key], b[key])]
    print(key, diff, "median", median(diff), "max", max(diff), "ms")
    if key in ("empty", "rendered"):
        assert max(diff) <= 17, "more than about one 60 Hz frame"
