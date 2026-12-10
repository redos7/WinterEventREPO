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
    # The native loader attaches exactly one fixed mesh per socket. A moving
    # detail must keep its own pivot and the same parent as its fixed mesh.
    guests = {'Mochi': ['flipper', 'flipper'], 'GingerSnap': ['rotor'], 'Spruce': ['orbit'],
              'Cocoa': ['steam', 'steam'], 'Bandit': ['pendant', 'plume'],
              'Pippa': ['bunnyear']*2, 'Odette': ['swanwing']*2,
              'Marta': ['aprontie']*2, 'Vesper': ['mothwing']*2,
              'Belle': ['carousel']*4 + ['windup'],
              'Kitty': ['cattail'], 'Pixie': ['pickme'], 'Ruby': ['silkfan'],
              'Cleo': ['bagcharm','hoop','hoop'], 'Nyx': ['pigtail']*2}
    for name, motions in guests.items():
        model = data[name]
        nodes = model['nodes']
        mounts = {n['name']: n['extras']['cosmeticParent'] for n in nodes if 'motion' not in n['extras']}
        expected = {'Head','Body','Waist','LegLeft','LegRight'}
        assert set(mounts) == expected, name
        assert len(nodes) == len(mounts) + len(motions), name
        assert 'emissiveTexture' in model['materials'][0] and any(n['extras'].get('illuminated') for n in nodes), name
        animated = []
        for node in nodes:
            e = node['extras']
            if 'motion' not in e:
                continue
            k = e['motion'].lower()
            animated.append(k)
            assert len(e['pivot']) == 3 and e['cosmeticParent'] == mounts[node['name'].split('.')[0]], name
            if k not in ('pendant','plume'):
                assert abs(sum(c*c for c in e['axis']) - 1) < .001, name
        assert sorted(animated) == motions, name
        if name not in ('Mochi','GingerSnap','Spruce','Cocoa','Bandit'):
            assert mounts['Head'] == 'Cosmetic Parent - Head Top'
            # Out-of-phase parts with the same motion require distinct indices.
            for kind in set(motions):
                if motions.count(kind) < 2:
                    continue
                indices = [n['extras']['candleIndex'] for n in nodes
                           if n['extras'].get('motion', '').lower() == kind]
                assert sorted(indices) == list(range(motions.count(kind))), (name,kind)
            assert len({n['extras']['cosmeticParent'] for n in nodes if n['extras'].get('illuminated')}) >= 2, name
    atlas = (directory / 'SkinPortraits.png').read_bytes()
    assert struct.unpack_from('>II', atlas, 16) == (128 * len(data), 128), 'One square tile per costume'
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
