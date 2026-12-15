"""Run with --built after the release build to check the actual embedded bytes."""
import hashlib
import json
import math
from pathlib import Path
import struct
import sys
import wave

ROOT = Path(__file__).resolve().parents[2]
SOURCES = Path(__file__).resolve().parent / "sources"
dll = None
if "--built" in sys.argv:
    dll = (ROOT / "Mod/bin/Release/netstandard2.1/StarlightCabaret.dll").read_bytes()


def resource(path):
    data = path.read_bytes()
    if dll is not None:
        assert data in dll, f"Stale embedded resource: {path.name}"
    sidecar = path.with_name(path.name + ".unityai.json")
    meta = json.loads(sidecar.read_text())
    assert hashlib.sha256(data).hexdigest() == meta["output"]["sha256"], path
    # Verify every input back through the animated GLB, Tripo rig and concept.
    for edit in meta["edits"]:
        for item in edit["from"]:
            source = SOURCES / item["file"]
            assert hashlib.sha256(source.read_bytes()).hexdigest() == item["sha256"], source
    return data


for name in ("step", "slip", "nocturne"):
    wav = ROOT / "Audio" / ("quest_" + name + ".wav")
    data = resource(wav)
    with wave.open(str(wav)) as f:
        assert (f.getnchannels(), f.getsampwidth(), f.getframerate()) == (1, 2, 44100)
        count = f.getnframes()
        pcm = struct.unpack("<%dh" % count, f.readframes(count))
        assert 0 < max(map(abs, pcm)) < 32767
        assert pcm[0] == pcm[-1] == 0
        assert count == 44100 * 21 if name == "nocturne" else 0 < count < 44100
        print(name, count, "samples")

# Same layout as QuestKeeper. Check all influences, index bounds, sample
# lengths and quaternion norms before handing the binary to the player.
blob = resource(ROOT / "Mod/Quest/stationmaster.bin")
header = struct.Struct("<4s5If")
vertex = struct.Struct("<8f4B4f")
pose = struct.Struct("<7f")
magic, atlas, vertices, indices, joints, samples, duration = header.unpack_from(blob)
assert magic == b"QSK1" and 0 < vertices < 65536 and 0 < joints < 256
assert indices > 0 and indices % 3 == 0 and samples > 1 and 0 < duration < 120
offset = header.size + atlas
assert blob[header.size:header.size+2] == b"\xff\xd8" and blob[offset-2:offset] == b"\xff\xd9"
for _ in range(vertices):
    values = vertex.unpack_from(blob, offset)
    assert all(map(math.isfinite, values)) and max(values[8:12]) < joints
    assert abs(sum(values[12:]) - 1) < .0001 and min(values[12:]) >= 0
    assert abs(math.sqrt(sum(v*v for v in values[3:6])) - 1) < .001
    offset += vertex.size
assert max(struct.unpack_from("<%dH" % indices, blob, offset)) < vertices
offset += 2 * indices
assert offset + pose.size * samples * joints == len(blob)
frames = set()
for _ in range(samples):
    frames.add(blob[offset:offset + pose.size * joints])
    for _ in range(joints):
        transform = pose.unpack_from(blob, offset)
        assert all(map(math.isfinite, transform))
        assert abs(sum(v*v for v in transform[3:]) - 1) < .001
        offset += pose.size
assert len(frames) > 1, "The idle animation has no motion"
print("Stationmaster", indices // 3, "triangles,", joints, "joints,", samples, "poses")
