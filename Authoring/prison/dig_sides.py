"""Does anything vanish because it faces the wrong way? Each node from eight sides, with back faces and without: what differs is a fault.
python3 Authoring/prison/dig_sides.py FILE.glb [NAME-PART...]        (prints the share of its picture that is missing; walls: dig_holes.py)"""
import pathlib, sys
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent)); import dig_holes as h
found = []
for n, T, U, _ in h.load(pathlib.Path(sys.argv[1])):
    if n.startswith('Seam') or sys.argv[2:] and not any(a in n for a in sys.argv[2:]): continue
    lo, hi = T.min((0, 1)), T.max((0, 1)); T = (T - (lo + hi) / 2) / np.linalg.norm(hi - lo) * 2; miss = total = 0; worst = (0, None)
    for eye in ((0, 1., -3.6), (2.6, 1., -2.6), (3.7, 1., 0), (2.6, 1., 2.6), (0, 1., 3.6), (-3.7, 1., 0), (-2.6, 1., -2.6), (0, -2.4, -2.8)):
        C = np.zeros((len(T), 3), np.uint8); a = h.seen(eye, (0, 0, 0), T, C, size=(160, 160), lens=66., cull=False)[1]; b = h.seen(eye, (0, 0, 0), T, C, size=(160, 160), lens=66.)[1]
        m = ((a >= 0) & (a != b)); inner = m[1:-1, 1:-1] & m[:-2, 1:-1] & m[2:, 1:-1] & m[1:-1, :-2] & m[1:-1, 2:]; miss += inner.sum(); total += (a >= 0).sum(); worst = max(worst, (int(inner.sum()), eye), key=lambda v: v[0])
    found.append((100 * miss / max(total, 1), n, worst))
for share, n, worst in sorted(found, reverse=True)[:16]: print(f'{share:6.2f} %  {n:20} worst from {worst[1]}')
print(len(found), 'nodes looked at,', sum(f[0] > 1 for f in found), 'with more than 1 % missing')
