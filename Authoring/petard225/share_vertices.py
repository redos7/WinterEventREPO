"""Rewrite a Blender GLB so that all primitives of mesh 0 share ONE vertex buffer (POSITION/NORMAL/TEXCOORD_0), each
keeping its own indices: the layout Mod/StaticGltf.FillMesh reads (it takes the attributes of primitive 0 for all).
Images are carried over. Usage: python3 share_vertices.py in.glb out.glb"""
import json, struct, sys

def read(path):
    b = open(path, "rb").read()
    jl = struct.unpack("<I", b[12:16])[0]
    doc = json.loads(b[20:20 + jl])
    off = 20 + jl
    bl = struct.unpack("<I", b[off:off + 4])[0]
    return doc, b[off + 8:off + 8 + bl]

def acc(doc, buf, i):
    a = doc["accessors"][i]; v = doc["bufferViews"][a["bufferView"]]
    start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    comps = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    fmt = {5126: "f", 5123: "H", 5125: "I", 5121: "B"}[a["componentType"]]
    size = struct.calcsize(fmt)
    stride = v.get("byteStride", size * comps)
    return [struct.unpack_from("<" + fmt * comps, buf, start + k * stride) for k in range(a["count"])]

def main(src, dst):
    doc, buf = read(src)
    prims = doc["meshes"][0]["primitives"]
    pos, nor, uv, idx = [], [], [], []
    for p in prims:
        base = len(pos); at = p["attributes"]
        P = acc(doc, buf, at["POSITION"]); pos += P
        nor += acc(doc, buf, at["NORMAL"])
        uv += acc(doc, buf, at["TEXCOORD_0"]) if "TEXCOORD_0" in at else [(0.0, 0.0)] * len(P)
        idx.append([t[0] + base for t in acc(doc, buf, p["indices"])])
    out = bytearray(); views = []; accs = []
    def blob(data, target=None):
        while len(out) % 4: out.append(0)
        views.append({"buffer": 0, "byteOffset": len(out), "byteLength": len(data), **({"target": target} if target else {})})
        out.extend(data); return len(views) - 1
    def vec(rows, kind):
        n = len(rows[0]); data = b"".join(struct.pack("<" + "f" * n, *r) for r in rows)
        a = {"bufferView": blob(data, 34962), "componentType": 5126, "count": len(rows), "type": kind}
        if kind == "VEC3": a["min"] = [min(r[k] for r in rows) for k in range(3)]; a["max"] = [max(r[k] for r in rows) for k in range(3)]
        accs.append(a); return len(accs) - 1
    attrs = {"POSITION": vec(pos, "VEC3"), "NORMAL": vec(nor, "VEC3"), "TEXCOORD_0": vec(uv, "VEC2")}
    wide = len(pos) > 65535
    for p, ix in zip(prims, idx):
        data = struct.pack("<" + ("I" if wide else "H") * len(ix), *ix)
        accs.append({"bufferView": blob(data, 34963), "componentType": 5125 if wide else 5123, "count": len(ix), "type": "SCALAR"})
        p["attributes"] = dict(attrs); p["indices"] = len(accs) - 1
    for im in doc.get("images", []):
        if "bufferView" in im:
            v = doc["bufferViews"][im["bufferView"]]; s = v.get("byteOffset", 0)
            im["bufferView"] = blob(buf[s:s + v["byteLength"]])
    while len(out) % 4: out.append(0)
    # The mod picks a surface family by material name and reads baseColorFactor always: drop Blender's ".001"
    # suffixes and write the (default white) factor a textured material leaves out.
    import re
    for m in doc.get("materials", []):
        m["name"] = re.sub(r"\.\d+$", "", m["name"])
        m.setdefault("pbrMetallicRoughness", {}).setdefault("baseColorFactor", [1, 1, 1, 1])
    doc["accessors"] = accs; doc["bufferViews"] = views; doc["buffers"] = [{"byteLength": len(out)}]
    j = json.dumps(doc, separators=(",", ":")).encode()
    while len(j) % 4: j += b" "
    with open(dst, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(j) + 8 + len(out)))
        f.write(struct.pack("<I4s", len(j), b"JSON")); f.write(j)
        f.write(struct.pack("<I4s", len(out), b"BIN\0")); f.write(out)
    print(dst, "vertices", len(pos), "triangles", sum(len(i) for i in idx) // 3)

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
