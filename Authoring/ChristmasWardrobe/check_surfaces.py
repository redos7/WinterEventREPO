"""Check that the wardrobe GLBs match the Unity loader's shared vertex and material layout."""
from pathlib import Path
import json
import struct


def read_model(path):
    raw = path.read_bytes()
    magic, version, total, json_size, chunk = struct.unpack_from('<4sIII4s', raw)
    assert (magic, version, total, chunk) == (b'glTF', 2, len(raw), b'JSON'), path.name
    return json.loads(raw[20:20 + json_size])


def check(directory):
    data = {p.stem: read_model(p) for p in directory.glob('*.glb')}
    for name, model in data.items():
        finishes = model['materials']
        for mesh in model['meshes']:
            p = mesh['primitives']
            assert all(prim['attributes'] == p[0]['attributes'] for prim in p), (name, mesh['name'])
            assert all(0 <= prim['material'] < len(finishes) for prim in p), (name, mesh['name'])
        assert finishes[0].get('alphaMode', 'OPAQUE') == 'OPAQUE', name
        for finish in finishes[1:]:
            assert finish['alphaMode'] == 'BLEND', name
            assert 0 < finish['pbrMetallicRoughness']['baseColorFactor'][3] < 1, name
    kaspar = data['Kaspar']
    plume = next(n for n in kaspar['nodes'] if n['extras'].get('motion') == 'plume')
    slots = [p['material'] for p in kaspar['meshes'][plume['mesh']]['primitives']]
    assert len(slots) == 2 and slots[0] == 0 and slots[1] != 0
    assert kaspar['materials'][slots[1]]['pbrMetallicRoughness']['baseColorFactor'][3] == .63
    candles = [n['extras']['candleIndex'] for n in data['Lucia']['nodes'] if n['extras'].get('motion') == 'candle']
    assert len(set(candles)) == len(candles) == 5
    print(f'{len(data)} costumes checked. Kaspar has two plume surfaces. Lucía has five animated candles.')


if __name__ == '__main__':
    check(Path(__file__).resolve().parents[2] / 'Players/Christmas')
