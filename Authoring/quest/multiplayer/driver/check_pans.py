"""Check live QuestRender PAN lines from one or more clients in a single session."""
import argparse
import math
import statistics
from collections import defaultdict
from pathlib import Path

# The map's pair of 0.9 m deep boxes is centered under the top of each
# platform. Limits and lever length come from the Scales room definition.
LEVEL, HALF_HEIGHT, TRAVEL, ARM = .35, .45, .30, 5.
REST = LEVEL - HALF_HEIGHT
EPS = .0001   # source logs are rounded to 0.01 mm

def check(logs, min_span=.001):
    failures = []
    samples = defaultdict(dict)
    def test(ok, message):
        if not ok:
            failures.append(message)
    for path in logs:
        stamps, lifts = [], []
        ys = [[], []]
        paired, rendered = set(), 0
        max_delayed = 0.
        with path.open(encoding='utf-8-sig') as f:
            for n, row in enumerate(f, 1):
                if ' PAN ' not in row:
                    continue
                at = f'{path}:{n}'
                try:
                    stamp, _, rest = row.strip().split(' ', 2)
                    header, a, b = rest.split(' id=')
                    _, lift = header.split()
                    lift = float(lift.split('=')[1])
                    pair = [dict(t.split('=', 1) for t in ('id='+part).split()) for part in [a,b]]
                    stamps.append(int(stamp))
                    test(abs(lift) <= TRAVEL+EPS, f'{at} out-of-travel lift {lift}')
                    lifts.append(lift)
                    raw, shown, ids, ticks = [], [], [], []
                    for side, info in enumerate(pair):
                        i, t = int(info['id']), int(info['tick'])
                        r, y, offset, speed = (float(info[k]) for k in ('raw','actual','offset','vy'))
                        test(all(map(math.isfinite,(r,y,offset,speed))), f'{at} non-finite state on pan {i}')
                        test(abs(r-REST) <= TRAVEL+EPS, f'{at} server pan {i} outside shaft at {r}')
                        test(abs(y-REST) <= TRAVEL+EPS, f'{at} rendered pan {i} outside shaft at {y}')
                        test(abs(y-r-offset) <= EPS, f'{at} pan {i} position {y} differs from smoothed server {r+offset:.5f}')
                        prev = samples[i,t].setdefault(path,r)
                        test(abs(prev-r)<=EPS, f'{at} pan {i} changed within tick {t}')
                        raw.append(r); shown.append(y); ids.append(i); ticks.append(t)
                        ys[side].append(y)
                        max_delayed = max(max_delayed,abs(offset))
                    test(ids[0]!=ids[1], f'{at} duplicate pan {ids[0]}')
                    if ticks[0]==ticks[1]:
                        paired.add(ticks[0])
                        test(abs(sum(raw)-2*REST) <= EPS, f'{at} server pans not opposite at {ticks[0]}: {raw}')
                    test(abs(lift-.5*(shown[0]-shown[1])) <= EPS, f'{at} lift {lift} disagrees with displayed props {shown}')
                    if 'left' in pair[1]:
                        rendered += 1
                        left,right,angle = (float(pair[1][k]) for k in ('left','right','angle'))
                        test(abs(left-LEVEL-lift)<=EPS and abs(right-LEVEL+lift)<=EPS, f'{at} visible decks {left}/{right} disagree with lift {lift}')
                        expected = math.degrees(math.asin(-lift/ARM))
                        test(abs(angle-expected)<=.0003, f'{at} beam {angle} points away from lift {lift}')
                except (ValueError, KeyError, IndexError) as err:
                    failures.append(f'{at} invalid PAN row: {err}')
        if not stamps:
            failures.append(f'{path}: no PAN observations')
            continue
        span = max(lifts)-min(lifts)
        test(span >= min_span, f'{path} movement only {span:.5f} m, need {min_span:.5f} m')
        test(bool(paired), f'{path} no simultaneous authoritative pairs')
        test(rendered == len(stamps), f'{path} missing deck telemetry')
        delta = [b-a for a,b in zip(stamps,stamps[1:]) if b>a and b-a<1000]
        hz=1000/statistics.median(delta) if delta else 0.
        print(f'{path} frames={len(stamps)} deckChecks={rendered} pairedTicks={len(paired)} medianFPS={hz:.1f} '
              f'leftY=[{min(ys[0]):.5f},{max(ys[0]):.5f}] rightY=[{min(ys[1]):.5f},{max(ys[1]):.5f}] '
              f'lift=[{min(lifts):.5f},{max(lifts):.5f}] maxDamping={max_delayed:.5f}m')
    overlap = 0
    for (i,t), values in samples.items():
        if len(values)<2:
            continue
        overlap += 1
        test(max(values.values())-min(values.values()) <= EPS, f'conflicting server Y for pan {i} on tick {t}: {values}')
    if len(logs)>1:
        test(overlap>0, 'no authoritative pan ticks shared across logs')
    print(f'authoritativeSamples={len(samples)} crossClientSamples={overlap} failures={len(failures)}')
    for msg in failures[:12]:
        print(msg)
    return not failures

if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('logs', type=Path, nargs='+')
    ap.add_argument('--min-span', type=float, default=.001, help='Minimum travel in metres, default 1 mm')
    args=ap.parse_args()
    if not check(args.logs,args.min_span):
        raise SystemExit(1)
    print('PASS')
