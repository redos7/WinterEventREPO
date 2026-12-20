"""Offline checks of four-player Hard runs. No game or server required."""
from collections import Counter, deque, namedtuple
from itertools import groupby
import json
from math import floor
from pathlib import Path
import re


root = Path(__file__).resolve().parent / "r3" / "run"
Window = namedtuple('Window', 'half row count start stop')
Trial = namedtuple('Trial', 'starts swap solve timeline complete routes')
SLOTS = [1, 2, 3, 4]
guides = ({2, 4}, {1, 3})
OPENING_TIMEOUT = 300


def read(name):
    return (root / name).read_text(encoding="utf-8-sig")


def load(name):
    return json.loads(read(name))


def shortest(safe):
    """Search from every usable entrance to any exit, ignoring optional turns."""
    assert len(safe) == 84 and set(safe) == {0, 1}
    queue = deque((i, 0) for i in range(7) if safe[i])
    seen = set()
    while queue:
        i, distance = queue.popleft()
        if i in seen:
            continue
        seen.add(i)
        if i >= 77:
            return distance - 11  # Eleven forward steps separate the twelve rows.
        for j in (i - 7, i + 7, i - 1, i + 1):
            if j >= 0 and safe[j] and abs(j % 7 - i % 7) <= 1:
                queue.append((j, distance + 1))
    raise AssertionError("Uncrossable floor")


def schedule(half):
    """Expected durations of consecutive lamp states, starting at the entrance."""
    row, step, duration = 0, 1, 38
    while True:
        yield row, 2, duration
        duration = 75 - duration
        if row + step not in range(11):
            if half:
                yield row, 0, 100
            step = -step
        row += step


def reference(case):
    """Check every server tick independently. Keep each crossing's clock for
    frames that predict past the swap or finish before receiving that update."""
    begun = case["begun"]
    trace = [list(map(int, line.split())) for line in read("floor-ticks").splitlines()]
    assert all(len(r) == 8 for r in trace), "Expected eight fields per server sample"
    rows = [r for r in trace if r[1] == begun and r[0] <= case["finish"]]
    assert rows and [r[0] for r in rows] == list(range(begun, rows[-1][0] + 1)), "Incomplete tick trace"
    swap = next(r[0] for r in rows if r[2] == 1)
    solve = next(r[0] for r in rows if r[5] == 2)
    assert (solve - begun) // 50 == case["proof"][0]["seconds"]
    assert all(r[2:] == rows[-1][2:] for r in rows if r[0] >= solve), "Payoff changed"
    times = dict(tuple(map(int, x.split())) for x in read("ticks").splitlines())
    stamps = [times[t] for t in range(begun - begun % 5, solve + 1, 5)]
    hz = 5e6 * (len(stamps) - 1) / (stamps[-1] - stamps[0])
    assert 49.8 < hz < 50.2, hz

    # Opening the new route and releasing its clock are separate server events.
    # Neither a six-second timeout nor a row consumed during the hold is a pass.
    deadline = swap + OPENING_TIMEOUT
    release = rows[-1][7]
    assert swap < release < min(deadline, solve), ("missing release before timeout", swap, release)
    opening = rows[swap - begun:release - begun]
    for r in opening:
        assert r[2:] == [1, 0, 2, 0, 0, deadline], ("provisional window", r)
    starts = (begun, release)
    timeline, complete, routes = {}, [], []
    for half, (start, stop) in enumerate(((begun, swap), (release, solve + 1))):
        part = rows[start - begun:stop - begun]
        assert {r[5] for r in part} == set(range(2 + half)), ("arrivals", half)
        assert all((r[2], r[6], r[7]) == (half, 0, start) for r in part), ("unexpected redraw", half)
        t = start
        for row, count, duration in schedule(half):
            window = Window(half, row, count, t, t + duration)
            if window.stop <= stop:
                complete.append(window)
            elif not count and t < stop:
                print(f"  Solve during blackout at row {row}, {solve-t} ticks after lights out")
            for tick in range(t, window.stop):
                if tick < stop:
                    actual = rows[tick - begun][3:5]
                    assert actual == [row, count], ("server cadence", tick, actual, window)
                timeline[half, tick] = window
            t = window.stop
            if t > rows[-1][0]:
                break
        tag = ("lit", "darkFar")[half]
        view = load(f"{case['prefix']}-{tag}-authority.json")
        room = next(r for r in view["quest"]["rooms"] if r["id"] == "floor")
        s = room["state"]
        assert (room["begun"], s["half"], s["lamp_started"], s["slots"]) == (begun, half, start, SLOTS)
        routes.append(s["safe"])
    steps = [shortest(route) for route in routes]
    assert routes[0] != routes[1] and steps[0] >= 6 and steps[1] >= 8, steps
    dark = [w.row for w in complete if not w.count]
    assert set(dark) == {0, 10}, ("need full blackouts at both ends", dark)
    print(f"  {hz:.3f} Hz, crossings {(swap-begun)/50:.2f} and {(solve-swap)/50:.2f} s, minimum lateral steps {steps}")
    print(f"  Swap at tick {swap}, row 0 held for {release-swap} ticks ({(release-swap)/50:.2f} s), released at {release}")
    print(f"  {len(complete)} complete windows, including {len(dark)} exact 100-tick blackouts at rows {dark}")
    return Trial(starts, swap, solve, timeline, complete, routes)


def check_render(event, actor, trial):
    """A snapshot's wire row may be stale. Use only the presentation clock
    and the route start to identify the expected gameplay window."""
    e = event
    # The server freezes the room during its post-solve animation.
    h, t = e["half"], trial.solve if e["finale"] else floor(e["clock"])
    assert e["actor"] == actor and e["level"] == "hard" and not e["staff"], e
    assert e["begun"] == trial.starts[0] and e["slots"] == SLOTS and not e["mistakes"], e
    assert e["inside"] and t >= (trial.starts[0], trial.swap)[h], ("clock before route", e)
    pending = e["lamp_waiting"]
    if h == 1 and e["lamp_started"] == trial.swap + OPENING_TIMEOUT:
        # A client may still be receiving the release when its clock passes
        # that tick. Do not count a provisional rendering as a released window.
        assert not e["finale"] and t < trial.swap + OPENING_TIMEOUT, ("opening timed out", e)
        if pending is not None:
            assert len(set(pending)) == len(pending) and set(pending) <= set(SLOTS), ("invalid pending actors", e)
        assert (e["wire_lamp"], e["wire_lamp_rows"]) == (0, 2), ("opening wire", e)
        window = Window(1, 0, 2, trial.swap, trial.starts[1])
    else:
        assert not pending and e["lamp_started"] == trial.starts[h] and t >= trial.starts[h], ("released clock", e)
        window = trial.timeline[h, t]
    # The new route and the avatar warp travel separately. Until they agree,
    # both the old path and the incoming path must remain invisible.
    waiting = e["gallery"] != (actor in guides[h])
    assert e["awaiting"] == waiting, ("role mismatch", e)
    if waiting:
        # The initial gallery teleport and room opening can arrive apart too.
        entering = h == 0 and actor in guides[0] and t < trial.starts[0] + 38
        assert entering or t >= trial.swap, ("neutral outside entry or role change", e)
    width = 0 if waiting else window.count
    assert (e["lamp"], e["lamp_rows"]) == (window.row, width), ("presentation cadence", window, e)
    assert e["light"] == e["bulb"] == bool(width), ("spot or bulb", e)
    tiles = [i for i, safe in enumerate(trial.routes[h])
             if safe and e["gallery"] and window.row <= i // 7 < window.row + width]
    assert e["chalk"] == e["expected_chalk"] == len(tiles), ("chalk count", tiles, e)
    assert e["chalk_tiles"] == e["glow_tiles"] == tiles, ("stale or missing chalk", tiles, e)
    if waiting:
        direction = "Swap roles · new path"
    elif not width:
        direction = "Lamp out · the route is unchanged"
    else:
        role = "guide them by the map" if e["gallery"] else "listen to the gallery"
        direction = f"Crossing: {h+1} · {role} · across: {e['arrived']}/2"
    assert e["direction"] == direction, ("mission line", direction, e)
    return window


def verify_floor(path,case,logs,actors):
    """Validate the per-frame probes on all difficulties, including the role swap."""
    hard = case['proof'][0]['level']=='hard'
    b=case['begun']
    rows=[list(map(int,l.split())) for l in (path/'floor-ticks').read_text().splitlines()]
    rows=[x for x in rows if x[1]==b]
    assert rows and [x[0] for x in rows]==list(range(b,rows[-1][0]+1))
    assert [h for h,_ in groupby(rows,key=lambda x:x[2])]==[0,1]
    assert all(any(x[2]==h and x[5]==1 for x in rows) for h in (0,1))
    assert all(x[6]==0 for x in rows)
    assert rows[-1][5]==2 and len([x for x in rows if x[5]==2])==175
    if hard:
        trial=reference(case)
    else:
        assert all(x[3:5]==[-1,3] for x in rows)
    out=[]
    for r,actor in zip('ABCD',actors):
        frames=[(int(t),json.loads(v)) for t,v in re.findall(r'(?m)^(\d+) FLOOR (.+)',logs[r])]
        frames=[(t,v) for t,v in frames if v['begun']==b and v['inside']]
        assert frames and {v['half'] for t,v in frames if v['chalk']>0}=={actor%2}
        seen={}
        for t,e in frames:
            h=e['half']
            assert e['slots']==SLOTS and not e['staff'] and e['actor']==actor
            assert e['awaiting']==((actor in guides[h])!=e['gallery'])
            assert e['chalk']==e['expected_chalk']==len(e['chalk_tiles']) and e['chalk_tiles']==e['glow_tiles']
            if e['awaiting'] or actor not in guides[h]:assert e['chalk']==0
            if hard:
                w=check_render(e,actor,trial)
                if not e['awaiting'] and not e['finale']:seen.setdefault(w,[]).append(t)
            else:
                assert not e['light'] and not e['bulb']
                tiles=[j for j,x in enumerate(e['safe']) if x and e['gallery'] and not e['awaiting']]
                assert e['chalk_tiles']==tiles
        if hard:
            for w in trial.complete:
                hits=seen.get(w,[])
                assert hits, ('missed lamp window',actor,w)
                out.append(dict(client=r,actor=actor,half=w.half,row=w.row,width=w.count,start=w.start,ticks=w.stop-w.start,frames=len(hits),span_ms=hits[-1]-hits[0]))
        print('  Floor',case['proof'][0]['level'],r,len(frames),'frames checked')
    return out
