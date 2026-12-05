"""Bake the two shop finish maps after kit217/build.py or shop220/normalize.py.

Run python3 Authoring/shop220/stall_finishes.py [--check] [MarketStall|ShopDisplay ...]
with Pillow and NumPy. Works directly from the embedded albedo, including when the
private kit sources aren't available. Geometry, base colours and UVs are preserved.
"""
import argparse
import hashlib
import io
import json
from pathlib import Path
import struct

import numpy as np
from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
MODELS = {"MarketStall": ROOT / "Mod/Grounds/MarketStall.glb",
          "ShopDisplay": ROOT / "Mod/StageProps/ShopDisplay.glb"}
MAP_NAME = "Shop finishes (linear)"
SIZE = 512


def ramp(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def finish_map(model, albedo):
    # Colour thresholds identify painted regions of these specific authored atlases.
    # Evaluate at 2x the delivered resolution to retain narrow piping at UV seams.
    side = 2 * SIZE
    colour = albedo.convert("RGB").resize((side, side), Image.Resampling.BOX)
    r, g, b = np.asarray(colour, dtype=np.float32).transpose(2, 0, 1)
    metal = np.zeros((side, side), dtype=np.float32)
    smooth = .26 + .06 * ramp(r, 35, 135)  # oiled wood
    if model == "MarketStall":
        # The kit217 colour atlas is packed from the bottom left. These coordinates
        # are in PNG order (top left). The 2x2 frame, counter and crates remain wood.
        c = side // 4

        def region(x, y):
            return np.s_[y*c:(y+1)*c, x*c:(x+1)*c]

        # Brass and enamel on the samovar, lantern fittings and sign border.
        for x, y, base_m, base_s in [(2, 2, .02, .44), (0, 1, .38, .33), (1, 1, 0, .30)]:
            a = region(x, y)
            gold = (ramp(r[a] - b[a], 26, 65) * ramp(g[a] - b[a], 13, 38)
                    * ramp(r[a] - g[a], 7, 22) * ramp(g[a], 55, 103))
            metal[a] = base_m + (.79 - base_m) * gold
            smooth[a] = base_s + (.58 - base_s) * gold
        # Striped awning, slate menu and packed snow.
        smooth[region(3, 2)] = .12
        a = region(2, 1)
        slate = ramp(g[a] - r[a], -5, 4)
        smooth[a] += (.09 - smooth[a]) * slate
        a = region(1, 0)
        smooth[a] = .13 + .05 * ramp(b[a], 235, 251)

        # Covers and flame from kit217's ordered procedural swatches. Exact
        # swatch support matters: zero-area UVs on cover faces sample the centre.
        for i, (m, s) in enumerate([(0, .26), (.02, .43), (.82, .59),
                                    (.69, .35), (0, .10), (0, .15)]):
            k = c // 8
            a = np.s_[c-k:c, i*k:(i+1)*k]
            metal[a], smooth[a] = m, s
    else:
        # The rack's packed islands share one material. Its fabric is deep red,
        # carved wood warm brown, gilding ochre/yellow and garland olive green.
        # Soft transitions preserve the existing painted decoration at grazing angles.
        velvet = ramp(r - 2.7*g, 4, 26) * ramp(b - .84*g, -1, 7)
        foliage = ramp(g - .85*r, -2, 7) * ramp(g - b, 5, 17)
        brass = (ramp(g - .63*r, 1, 11) * ramp(g, 53, 91) *
                 ramp(g - b, 11, 31) * ramp(r - g, 3, 13))
        smooth += (.13 - smooth) * foliage
        smooth += (.085 - smooth) * velvet
        metal = .75 * brass
        smooth += (.56 - smooth) * brass

    def channel(values):
        # Forty-eight levels across the full range keep noise and package size low.
        return Image.fromarray(np.rint(values*48).astype(np.uint8), "L").resize(
            (SIZE, SIZE), Image.Resampling.BOX).point(lambda x: round(255*x/48))
    m, s = channel(metal), channel(smooth)
    # glTF reads B=metallic/G=roughness. Unity Standard reads R=metallic/A=smoothness.
    # Both can sample this same linear PNG; there is no runtime CPU channel conversion.
    image = Image.merge("RGBA", (m, s.point(lambda x: 255-x), m, s))
    output = io.BytesIO()
    image.save(output, "PNG", compress_level=9)
    return output.getvalue()


def bake(name, check):
    path = MODELS[name]
    original = path.read_bytes()
    n = struct.unpack_from("<I", original, 12)[0]
    doc = json.loads(original[20:20+n])
    buf = original[28+n:][:doc["buffers"][0]["byteLength"]]
    views, images, textures = (doc[k] for k in ("bufferViews", "images", "textures"))
    pbr = doc["materials"][doc["meshes"][0]["primitives"][0]["material"]]["pbrMetallicRoughness"]
    base = textures[pbr["baseColorTexture"]["index"]]
    view = views[images[base["source"]]["bufferView"]]
    start = view.get("byteOffset", 0)
    with Image.open(io.BytesIO(buf[start:start+view["byteLength"]])) as albedo:
        assert albedo.size == (2048, 2048)
        png = finish_map(name, albedo)

    if "metallicRoughnessTexture" in pbr:
        texture = textures[pbr["metallicRoughnessTexture"]["index"]]
        image = images[texture["source"]]
        if image.get("name") != MAP_NAME:
            raise ValueError(f"{name} already has another finish map")
        view = views[image["bufferView"]]
        offset = view["byteOffset"]
        if offset + view["byteLength"] != len(buf):
            raise ValueError("The shop finish texture must be the last buffer view")
        buf = buf[:offset]
    else:
        pbr["metallicRoughnessTexture"] = {"index": len(textures)}
        textures.append({**base, "source": len(images)})
        images.append({"bufferView": len(views), "mimeType": "image/png", "name": MAP_NAME})
        view = {"buffer": 0}
        views.append(view)
    pbr.update(metallicFactor=1, roughnessFactor=1)
    buf += bytes((-len(buf)) % 4)
    view.update(byteOffset=len(buf), byteLength=len(png))
    buf += png
    doc["buffers"][0]["byteLength"] = len(buf)
    js = json.dumps(doc, separators=(",", ":"), ensure_ascii=False).encode()
    js += b" " * ((-len(js)) % 4)
    buf += bytes((-len(buf)) % 4)
    result = (struct.pack("<4s4I", b"glTF", 2, 28+len(js)+len(buf), len(js), 0x4E4F534A)
              + js + struct.pack("<II", len(buf), 0x004E4942) + buf)
    outputs = {path: result}
    if name == "MarketStall":
        record_path = path.with_suffix(".json")
        record = json.loads(record_path.read_text())
        count = sum(doc["accessors"][p["indices"]]["count"] // 3
                    for mesh in doc["meshes"] for p in mesh["primitives"])
        record.update(meshes=[m["name"] for m in doc["meshes"]], runtime_triangles=count,
                      runtime_sha256=hashlib.sha256(result).hexdigest(),
                      bytes=len(result), finish_map_size=[SIZE, SIZE])
        outputs[record_path] = (json.dumps(record, indent=2) + "\n").encode()
    for dst, data in outputs.items():
        if dst.read_bytes() != data:
            if check:
                raise SystemExit(f"Stale asset: {dst}")
            dst.write_bytes(data)
    print(f"{name}: {SIZE}x{SIZE} linear finish map, {len(png):,} encoded bytes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="verify without writing")
    parser.add_argument("models", nargs="*", metavar="MODEL")
    args = parser.parse_args()
    for model in args.models or MODELS:
        if model not in MODELS:
            parser.error(f"Unknown shop model: {model}")
        bake(model, args.check)
