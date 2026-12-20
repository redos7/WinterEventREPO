"""Prepare quarter-metre grid exclusions and extra terrain-face probes."""
import argparse
import csv
import json
import math
from pathlib import Path

WORLD = Path(__file__).resolve().parents[2] / 'Server/data/cabaret.json'


def previous_grid(routes):
    positions = set()
    if routes:
        with routes.open(newline='') as fp:
            for row in csv.DictReader(fp):
                if row['sample'] not in ('grid', 'dense'):
                    continue
                x, z = float(row['x_m']) + 45.94, float(row['z_m']) + 69.87
                i, j = round(x * 4), round(z * 4)
                if abs(x - i / 4) < .001 and abs(z - j / 4) < .001:
                    positions.add(i * 1000 + j)
    return positions


def grid_hits(a, b, c, det):
    """Test only the 25 cm grid columns inside the projected bounds."""
    xs, _, zs = zip(a, b, c)
    x0 = max(0, math.ceil((min(xs) + 45.94) * 4))
    x1 = min(379, math.floor((max(xs) + 45.94) * 4))
    z0 = max(0, math.ceil((min(zs) + 69.87) * 4))
    z1 = min(411, math.floor((max(zs) + 69.87) * 4))
    for i in range(x0, x1 + 1):
        for j in range(z0, z1 + 1):
            x, z = i / 4 - 45.94 - a[0], j / 4 - 69.87 - a[2]
            u = ((c[2] - a[2]) * x - (c[0] - a[0]) * z) / det
            v = ((b[0] - a[0]) * z - (b[2] - a[2]) * x) / det
            if min(u, v, 1 - u - v) > .0001:
                return True
    return False


def extra_faces():
    for mesh in json.loads(WORLD.read_text())['meshes']:
        if not mesh.get('snow'):
            continue
        for indices in mesh['triangles']:
            a, b, c = (mesh['vertices'][i] for i in indices)
            dx, dy, dz = (b[i] - a[i] for i in range(3))
            ex, ey, ez = (c[i] - a[i] for i in range(3))
            det = dx * ez - dz * ex
            if det >= -1e-9:
                continue
            slope_x = (dy * ez - dz * ey) / det
            slope_z = (ey * dx - ex * dy) / det
            if 1 / math.hypot(slope_x, slope_z, 1) < .15:
                continue
            x, y, z = (sum(axis) / 3 for axis in zip(a, b, c))
            if -46 < x < 49 and -70 < z < 33 and not grid_hits(a, b, c, det):
                yield f'{x:.6f}\t{y:.6f}\t{z:.6f}\n'


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    parser.add_argument('--routes', type=Path, help='skip columns already tested in this earlier routes.csv')
    args = parser.parse_args()
    previous = sorted(previous_grid(args.routes))
    args.output.mkdir(parents=True, exist_ok=False)
    (args.output / 'prior.txt').write_text(''.join(f'{i}\n' for i in previous))
    with (args.output / 'faces.tsv').open('w') as fp:
        fp.writelines(extra_faces())
