#!/usr/bin/env python3
"""Scores the spike's scenarios the same way for every engine: <dir>/{rapier,physx,unity}/<track>.csv.
rapier = the world as the server runs it now; physx = the prototype; unity = the game itself (probe)."""
import csv, math, sys, os

def load(path):
    with open(path) as f:
        r = csv.DictReader(f)
        return [{k: float(v) for k, v in row.items()} for row in r]

def speed(r):
    return math.sqrt(r['vx'] ** 2 + r['vy'] ** 2 + r['vz'] ** 2)

def spin(r):
    return math.sqrt(r['wx'] ** 2 + r['wy'] ** 2 + r['wz'] ** 2)

def tilt(r):
    # How far the crate is from lying flat on a face: the smallest angle between any of its axes and up.
    x, y, z, w = r['qx'], r['qy'], r['qz'], r['qw']
    up_in_body = [2 * (x * y + w * z), 1 - 2 * (x * x + z * z), 2 * (y * z - w * x)]
    return math.degrees(math.acos(min(1.0, max(abs(c) for c in up_in_body))))

def settle(rows, v=0.02, w=0.05):
    last = 0.0
    for r in rows:
        if speed(r) > v or spin(r) > w:
            last = r['t']
    dt = rows[1]['t'] - rows[0]['t']
    return last + dt

def drop(rows):
    rest = rows[-1]['y']
    lowest = min(r['y'] for r in rows)
    first = next((i for i, r in enumerate(rows) if i > 0 and r['vy'] > rows[i - 1]['vy'] + 0.5), None)
    bounces, rebound, going_up, top = 0, 0.0, False, None
    if first is not None:
        for i in range(first, len(rows)):
            y = rows[i]['y']
            if rows[i]['vy'] > 0.05 and not going_up:
                going_up, top = True, y
            elif going_up:
                top = max(top, y)
                if rows[i]['vy'] < -0.05:
                    going_up = False
                    if top - rest > 0.005:
                        bounces += 1
                        rebound = max(rebound, top - rest)
    return {
        'impact s': rows[first]['t'] if first is not None else float('nan'),
        'bounces>5mm': bounces,
        'rebound cm': 100 * rebound,
        'sink cm': 100 * max(0.0, rest - lowest) if rest > 0.25 else float('nan'),
        'lowest y': lowest,
        'settle s': settle(rows),
        'rest y': rest,
        'tilt deg': tilt(rows[-1]),
        'drift cm': 100 * math.hypot(rows[-1]['x'] - rows[0]['x'], rows[-1]['z'] - rows[0]['z']),
    }

def stack(tracks):
    top = tracks[2]
    drift = max(100 * math.hypot(t[-1]['x'] - t[0]['x'], t[-1]['z'] - t[0]['z']) for t in tracks)
    return {
        'top drift cm': 100 * math.hypot(top[-1]['x'] - top[0]['x'], top[-1]['z'] - top[0]['z']),
        'max drift cm': drift,
        'top y': top[-1]['y'],
        'standing': top[-1]['y'] > 1.4,
        'settle s': max(settle(t) for t in tracks),
    }

def throw(rows):
    x0 = rows[0]['x']
    first = next((i for i, r in enumerate(rows) if i > 0 and r['vy'] > rows[i - 1]['vy'] + 0.5), None)
    after = rows[first:] if first is not None else rows
    rest = rows[-1]['y']
    return {
        'impact s': rows[first]['t'] if first is not None else float('nan'),
        'impact at m': rows[first]['x'] - x0 if first is not None else float('nan'),
        'rebound cm': 100 * (max(r['y'] for r in after[1:]) - rest) if len(after) > 1 else 0.0,
        'travel m': rows[-1]['x'] - x0,
        'speed@6s': speed(rows[-1]),
        'stop s': settle(rows, 0.05, 1e9),
    }

def slide(rows):
    x0 = rows[0]['x']
    stop = next((r for r in rows if speed(r) < 0.02 and r['t'] > 0.05), None)
    return {
        'distance m': (stop or rows[-1])['x'] - x0,
        'stop s': stop['t'] if stop else float('nan'),
        'speed@1s': speed(min(rows, key=lambda r: abs(r['t'] - 1.0))),
        'speed@6s': speed(rows[-1]),
        'final m': rows[-1]['x'] - x0,
        'max spin': max(spin(r) for r in rows),
        'settle s': settle(rows),
    }

def walk(rows):
    def at(t):
        return min(rows, key=lambda r: abs(r['t'] - t))
    hspeed = lambda r: math.hypot(r['vx'], r['vz'])
    t90 = next((r['t'] for r in rows if r['t'] >= 0.5 and hspeed(r) >= 1.8), float('nan'))
    release = at(2.0)
    stop = next((r for r in rows if r['t'] > 2.0 and hspeed(r) < 0.05), None)
    return {
        'v@0.1s': hspeed(at(0.6)),
        'v@0.2s': hspeed(at(0.7)),
        'to 90% s': t90 - 0.5,
        'top m/s': max(hspeed(r) for r in rows),
        'stop m': math.hypot((stop or rows[-1])['x'] - release['x'], (stop or rows[-1])['z'] - release['z']),
        'stop s': (stop['t'] - 2.0) if stop else float('nan'),
    }

def grab(rows):
    y0 = rows[0]['y']
    rise = [r for r in rows if r['t'] < 2.0]
    t90 = next((r['t'] for r in rise if r['y'] - y0 >= 1.08), float('nan'))
    t50 = next((r['t'] for r in rise if r['y'] - y0 >= 0.6), float('nan'))
    peak = max(r['y'] - y0 for r in rise)
    hold = [r for r in rows if 1.5 <= r['t'] < 2.0]
    sag = 1.2 - sum(r['y'] - y0 for r in hold) / len(hold)
    side = [r for r in rows if 2.0 <= r['t'] < 4.0]
    x0 = rows[0]['x']
    s90 = next((r['t'] - 2.0 for r in side if r['x'] - x0 >= 0.9), float('nan'))
    over = max(r['x'] - x0 for r in side) - 1.0
    return {'to 50% s': t50, 'to 90% s': t90, 'overshoot cm': 100 * (peak - 1.2), 'sag cm': 100 * sag, 'side 90% s': s90, 'side over cm': 100 * over}

def fmt(v):
    if isinstance(v, bool):
        return 'yes' if v else 'no'
    if isinstance(v, int):
        return str(v)
    if v != v:
        return '-'
    return f'{v:.2f}' if abs(v) < 100 else f'{v:.0f}'

def main(base):
    engines = [e for e in ('rapier', 'physx', 'unity') if os.path.isdir(os.path.join(base, e))]
    def get(engine, name):
        p = os.path.join(base, engine, name + '.csv')
        return load(p) if os.path.exists(p) else None
    scenarios = []
    for s in ('srv', 'stock'):
        scenarios += [(f'{s}-drop', drop), (f'{s}-droptilt', drop), (f'{s}-stack', None), (f'{s}-throw', throw), (f'{s}-slide', slide), (f'{s}-ice', slide), (f'{s}-walk', walk)]
    scenarios += [('srv-grab', grab), ('stock-grab', grab)]
    for name, fn in scenarios:
        results = {}
        for e in engines:
            if fn is None:
                tracks = [get(e, f'{name}{i}') for i in range(3)]
                if all(tracks):
                    results[e] = stack(tracks)
            else:
                rows = get(e, name)
                if rows:
                    results[e] = fn(rows)
        if not results:
            continue
        keys = list(next(iter(results.values())).keys())
        print(f'\n{name}: ' + ' | '.join(f'{e}' for e in results))
        for k in keys:
            print(f'  {k:<13} ' + ' | '.join(f'{fmt(results[e][k]):>8}' for e in results))

if __name__ == '__main__':
    main(sys.argv[1])
