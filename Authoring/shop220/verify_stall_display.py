"""Check the shipped stall, display and serving layout. Run with Python 3 and NumPy."""
import itertools
import json
import re
import struct
from pathlib import Path

import numpy as np


ROOT = Path(__file__).resolve().parents[2]
VECTOR = r"new Vector3\(([^)]+)\)"


def vectors(text):
    return np.array([[float(n.strip().removesuffix("f")) for n in v.split(",")]
                     for v in re.findall(VECTOR, text)])


def mesh(path):
    raw = (ROOT / path).read_bytes()
    length, = struct.unpack_from("<I", raw, 12)
    doc = json.loads(raw[20:20 + length])
    binary = 28 + length

    def read(index):
        access = doc["accessors"][index]
        view = doc["bufferViews"][access["bufferView"]]
        components = {"VEC3": 3, "SCALAR": 1}[access["type"]]
        dtype = np.dtype({5126: "<f4", 5125: "<u4", 5123: "<u2"}[access["componentType"]])
        return np.ndarray((access["count"], components), dtype=dtype, buffer=raw,
                          offset=binary + view.get("byteOffset", 0) + access.get("byteOffset", 0),
                          strides=(view.get("byteStride", dtype.itemsize * components), dtype.itemsize))

    parts = doc["meshes"][0]["primitives"]
    position = parts[0]["attributes"]["POSITION"]
    assert all(p["attributes"]["POSITION"] == position for p in parts), path
    # StaticGltf reflects the Z axis when converting to Unity coordinates.
    vertices = read(position) * [1, 1, -1]
    indices = np.concatenate([read(p["indices"]).reshape(-1, 3) for p in parts])
    return vertices, indices


def near(triangles, minimum, maximum):
    return triangles[((triangles.max(1) >= minimum) & (triangles.min(1) <= maximum)).all(1)]


def top_below(triangles, point, ceiling):
    x, _, z = point
    candidates = near(triangles, [x, -np.inf, z], [x, ceiling, z])
    a, b, c = candidates.transpose(1, 0, 2)
    u, v = b - a, c - a
    det = u[:, 0] * v[:, 2] - v[:, 0] * u[:, 2]
    valid = np.abs(det) > 1e-12
    a, u, v, det = a[valid], u[valid], v[valid], det[valid]
    dx, dz = x - a[:, 0], z - a[:, 2]
    f = (dx * v[:, 2] - dz * v[:, 0]) / det
    g = (u[:, 0] * dz - u[:, 2] * dx) / det
    ys = (a[:, 1] + f * u[:, 1] + g * v[:, 1])[(f >= -1e-9) & (g >= -1e-9) & (f + g <= 1 + 1e-9)]
    return max(ys[ys <= ceiling], default=-np.inf)


def edge_cuts_face(a, b, c, start, end):
    e1, e2, ray = b - a, c - a, end - start
    h = np.cross(ray, e2)
    det = (e1 * h).sum(-1)
    f = np.divide(1., det, out=np.zeros_like(det), where=np.abs(det) > 1e-12)
    u = f * ((start - a) * h).sum(-1)
    j = np.cross(start - a, e1)
    v, t = f * (ray * j).sum(-1), f * (e2 * j).sum(-1)
    eps = 1e-8
    return ((u > eps) & (v > eps) & (u + v < 1 - eps) & (t > eps) & (t < 1 - eps)).any()


def assert_clear(triangles, obstacles):
    obstacles = near(obstacles, triangles.min((0, 1)), triangles.max((0, 1)))
    if not len(obstacles):
        return
    for triangle in triangles:
        matches = near(obstacles, triangle.min(0), triangle.max(0))
        if len(matches):
            for i, j in ((0, 1), (1, 2), (2, 0)):
                assert not edge_cuts_face(*triangle, matches[:, i], matches[:, j]), triangle
                assert not edge_cuts_face(*matches.transpose(1, 0, 2), triangle[i], triangle[j]), triangle


def main():
    shop = (ROOT / "Mod/FestiveShop.cs").read_text()
    pivot, = vectors(shop.split("RackOnCounter = ", 1)[1].split(";", 1)[0])
    feet = vectors(shop.split("DisplayFeet = {", 1)[1].split("};", 1)[0]).reshape(2, 4, 3)
    width, item_scale = [float(n) for n in re.search(r"RackWidth = ([.\d]+)f, DisplayScale = ([.\d]+)f", shop).groups()]
    assert "if(kind==0)goods.transform.localRotation=Quaternion.Euler(0,0,180)" in shop
    assert "localPosition=DisplayFeet[row,kind]-Vector3.up*(bottom*DisplayScale)" in shop

    st, stix = mesh("Mod/Grounds/MarketStall.glb")
    rv, rix = mesh("Mod/StageProps/ShopDisplay.glb")
    lo, hi = rv.min(0), rv.max(0)
    rv = (rv - [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]) * (width / (hi - lo)[0])
    stall, rack = st[stix], rv[rix]
    mounted = rack + pivot
    for sx, sz in itertools.product((-1, 1), repeat=2):
        quadrant = rv[(sx * rv[:, 0] > .15) & (sz * rv[:, 2] > .05)]
        point = quadrant[quadrant[:, 1].argmin()] + pivot
        gap = point[1] - top_below(stall, point, point[1] + .005)
        print(f"Rack foot {sx:+d}/{sz:+d}   {1000 * gap:+.2f} mm")
        assert abs(gap) < .0015
    above_feet = mounted.min(1)[:, 1] > pivot[1] + .002
    assert_clear(mounted[above_feet], stall)

    for row, slots in enumerate(feet):
        for kind, name in enumerate(("Popper", "Sparkler", "Confetti", "Marshmallow")):
            v, ix = mesh(f"Mod/StageProps/Festive{name}.glb")
            if kind == 0:
                v[:, :2] *= -1
            v *= item_scale
            v[:, 1] -= v[:, 1].min()
            v += slots[kind]
            floor = slots[kind, 1]
            patch = near(rack, v.min(0) - [0, .012, 0], v.max(0))
            footprint = np.unique(v[v[:, 1] < floor + .005], axis=0)
            gap = min(p[1] - top_below(patch, p, floor + .012) for p in footprint)
            assert abs(gap) < .00025, (name, gap)
            triangles = v[ix]
            assert_clear(triangles[triangles.min(1)[:, 1] > floor + .001], rack)
            assert_clear(triangles + pivot, stall)
            print(f"Tier {row + 1} {name:12} {1000 * gap:+.2f} mm")

    layout = json.loads((ROOT / "Mod/Grounds/layout.json").read_text())
    prop, = (p for p in layout["props"] if p["model"] == "MarketStall")
    angle = np.deg2rad(prop["face"] + layout["fronts"]["MarketStall"])
    world_x = prop["at"][0] + prop["scale"] * ((rv[:, 0] + pivot[0]) * np.cos(angle)
                                                + (rv[:, 2] + pivot[2]) * np.sin(angle))
    hull = float("inf")
    drinks = (ROOT / "Mod/CabaretDrinks.cs").read_text()
    axes = vectors(drinks.split("Surface=", 1)[1].split(";", 1)[0])[:, 0]
    serves = json.loads((ROOT / "Mod/Venue/extras.json").read_text())["stall"]["serve"]
    assert len(serves) == 6
    for name, axis in zip(("Cocoa", "Latte", "Tea", "MulledWine", "Sparkling", "Berry"), axes, strict=True):
        cup, _ = mesh(f"Mod/Drinks/{name}.glb")
        # All six kinds can be served in any one of the six slots. Include handles in every orientation.
        radius = np.linalg.norm(cup[:, [0, 2]] - [axis, 0], axis=1).max()
        for x, _, _ in serves:
            gap = world_x.min() - (x + radius)
            assert gap > .045, (name, x, gap)
            hull = min(hull, gap)
    print(f"All 36 cup/slot pairs keep the front grab approach open by at least {100 * hull:.1f} cm.")


if __name__ == "__main__":
    main()
