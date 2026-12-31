"""For stills only: the hall as the map really has it, with the bar's doorway cut out of it by the rule the mod uses (Mod/Bar.cs BarCut), and what stands round about. Paint without its pictures."""
import json, pathlib, struct
import numpy as np
import plan as B
from shapes import Soup
ROOT = pathlib.Path(__file__).resolve().parents[2]; KEPT = ("01 |", "05 |", "14 |", "Table", "Seat", "Moon", "Aurora", "Passing")
def outside(p, lo, hi):
    """Triangles [n, 3, 3] without what of them lies in the box."""
    a, b = p.min(1), p.max(1); meets = ((b > lo) & (a < hi)).all(1); keep = [p[~meets]]; extra = []
    for t in p[meets]:
        rest = [v for v in t]
        for side in range(6):
            x = side >> 1; edge, s = (lo[x], 1) if side % 2 == 0 else (hi[x], -1); inner, outer = [], []
            for i, q in enumerate(rest):
                r = rest[(i + 1) % len(rest)]; dq, dr = (q[x] - edge) * s, (r[x] - edge) * s; (inner if dq >= 0 else outer).append(q)
                if (dq >= 0) != (dr >= 0): c = q + (r - q) * (dq / (dq - dr)); inner.append(c); outer.append(c)
            extra += [[outer[0], outer[i], outer[i + 1]] for i in range(1, len(outer) - 1)]; rest = inner
            if len(rest) < 3: break
    return np.concatenate(keep + ([np.array(extra)] if extra else []))
def build(cut=True):
    b = (ROOT / "Map/StarlightCabaret.glb").read_bytes(); n = struct.unpack("<I", b[12:16])[0]; g = json.loads(b[20:20 + n]); D = b[28 + n:]; K = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8}; S = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}; m = Soup(); o = B.OPENING; lo, hi = np.array([o["x"][0], .004, o["z"][0]]), np.array([o["x"][1], o["y"][1], o["z"][1]]); taken = 0
    def acc(i):
        a = g["accessors"][i]; v = g["bufferViews"][a["bufferView"]]; q = S[a["type"]]; d = K[a["componentType"]]; at = v.get("byteOffset", 0) + a.get("byteOffset", 0); st = v.get("byteStride") or q * d().nbytes; return np.lib.stride_tricks.as_strided(np.frombuffer(D, np.uint8, (a["count"] - 1) * st + q * d().nbytes, at), (a["count"], q * d().nbytes), (st, 1)).copy().view(d).reshape(-1, q)
    for nd in g["nodes"]:
        gone = [q for q in B.MOVED if "spruce" in nd.get("name", "") and "translation" in nd and abs(nd["translation"][0] - q[1]) < .1 and abs(-nd["translation"][2] - q[2]) < .1]
        if gone: nd["translation"] = [gone[0][3], nd["translation"][1], -gone[0][4]]
        if "mesh" not in nd or nd["name"].startswith(("Moon", "Aurora", "Passing", "Lunar", "19 |", "20 |", "Frostline", "Trestle", "Glasswater")): continue
        t = np.array(nd.get("translation", [0, 0, 0]), float); x, y, z, w = nd.get("rotation", [0, 0, 0, 1]); R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]); s = np.array(nd.get("scale", [1, 1, 1]), float)
        for p in g["meshes"][nd["mesh"]]["primitives"]:
            v = ((acc(p["attributes"]["POSITION"]) * s) @ R.T + t) * [1, 1, -1]; f = acc(p["indices"]).reshape(-1, 3)[:, ::-1]; T = v[f]; c = T.mean(1); T = T[(c[:, 0] > -3) & (c[:, 0] < 22) & (c[:, 2] > -15) & (c[:, 2] < 12)]
            if not len(T): continue
            q = g["materials"][p["material"]]; name = q["name"]; base = q.get("pbrMetallicRoughness", {}).get("baseColorFactor", [.5, .5, .5, 1]); glow = np.array(q.get("emissiveFactor", [0, 0, 0])) * q.get("extensions", {}).get("KHR_materials_emissive_strength", {}).get("emissiveStrength", 1)
            if cut and not nd["name"].startswith(KEPT): was = len(T); T = outside(T, lo, hi); taken += was != len(T)
            if name == "WindowGlass": m.tris(T, kind="glass", tint=(.80, .88, .92), extra=(0, -10), smooth=False); continue
            if "baseColorTexture" in q.get("pbrMetallicRoughness", {}): base = {"Tripo painted chair": (.26, .03, .05), "Tripo painted fir": (.03, .12, .06)}.get(name, (.12, .08, .05))
            lit = glow.max() > .3; m.tris(T, kind="lamp" if lit else "plaster", tint=np.clip(glow / max(glow.max(), 1e-6), 0, 1) if lit else base[:3], extra=(min(1.6, float(glow.max())), 0) if lit else (0, 0), smooth=False)
    print("hall: %d triangles, %d pieces cut for the doorway" % (m.count, taken)); return m
def ground():
    """The estate's own snow round the bar (Server/data/cabaret.json), pressed down and cleared by the rules of plan.py, the plain under it, and the spruces where they stand now."""
    m = Soup(); mesh = next(q for q in json.loads((ROOT / "Server/data/cabaret.json").read_text())["meshes"] if q["name"] == "Grounds drifts"); v = np.array(mesh["vertices"], float); f = np.array(mesh["triangles"]); c = v[f].mean(1); f = f[(c[:, 0] > 2) & (c[:, 0] < 36) & (c[:, 2] > -24) & (c[:, 2] < 20)]
    for l in B.LEVEL: k = (v[:, 0] >= l["x"][0]) & (v[:, 0] <= l["x"][1]) & (v[:, 2] >= l["z"][0]) & (v[:, 2] <= l["z"][1]) & (v[:, 1] > l["y"]); v[k, 1] = l["y"]
    T = v[f]; up = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])[:, 1] < 0; T[up] = T[up][:, ::-1]; m.tris(T, T[..., [0, 2]], kind="snow", tint=(.62, .70, .82), crease=80); m.flat((-6, B.GROUND, 26), (46, 0, 0), (0, 0, -54), step=1.2, kind="snow", tint=(.62, .70, .82))
    caps = next(q for q in json.loads((ROOT / "Mod/Grounds/terrain.json").read_text())["parts"] if q["name"] == "Grounds snow caps"); v = np.array(caps["vertices"], float); T = v[np.array(caps["triangles"])]; c = T.mean(1); T = T[(c[:, 0] > 2) & (c[:, 0] < 24) & (c[:, 2] > -16) & (c[:, 2] < 12)]; o = B.OPENING
    for box in [dict(x=o["x"], y=[.004, o["y"][1]], z=o["z"])] + B.CLEAR: T = outside(T, *(np.array([box[a][k] for a in "xyz"]) for k in (0, 1)))
    m.tris(T, T[..., [0, 2]], kind="snow", tint=(.62, .70, .82), smooth=False); return m
