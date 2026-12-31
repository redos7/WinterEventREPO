#!/usr/bin/env python3
"""Checks the bar's shapes without a picture: from many places in the room rays are cast, and what is met from behind (a face turned the wrong way, a hole) is named."""
import collections, math, pathlib, sys
sys.dont_write_bytecode = True; sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import numpy as np
import plan as B, room, goods, ray
from shapes import KINDS
def main():
    parts = room.build(); goods.build(parts); names, A = [], []
    for n, p in parts.items(): r = p.arrays(); A.append(r); names += [n] * len(r[0])
    P, N, U, W, C, M = (np.concatenate(x) for x in zip(*A)); sc = ray.Scene(P); fn = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); bad = collections.Counter(); where = collections.defaultdict(list); void = 0; rng = np.random.default_rng(1); total = 0
    eyes = [(x, y, z) for x in np.linspace(9.0, 16.8, 7) for z in np.linspace(-5.7, 3.3, 8) for y in (.35, 1.25, 1.65, 2.3)]
    for e in eyes:
        o = np.array(e)
        for k in range(160):
            d = rng.normal(size=3); d /= np.linalg.norm(d); q, t, _, _ = ray.hit(sc.pack, o, d, 60., False); total += 1
            if q < 0: void += 1; continue
            g = sc.order[q]
            if fn[g] @ d > 0 and KINDS[M[g]] not in ("glass", "liquid"): bad[names[g], KINDS[M[g]]] += 1; where[names[g], KINDS[M[g]]].append(o + d * t)
    print("%d triangles, %d rays, %d into the open (doors)" % (len(P), total, void))
    for k, v in bad.most_common(20): p = np.array(where[k]); print("  from behind %5d  %-10s %-8s  between %s and %s" % (v, *k, np.round(np.percentile(p, 5, 0), 2), np.round(np.percentile(p, 95, 0), 2)))
    return bad
if __name__ == "__main__": main()
