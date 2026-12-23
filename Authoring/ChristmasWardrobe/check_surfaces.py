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
        # Every costume should have something that can move independently
        # of the five rigid player sockets, even when particles are hidden.
        nodes = model['nodes']
        fixed = [n for n in nodes if 'motion' not in n['extras']]
        sockets = {n['name']: n['extras']['cosmeticParent'] for n in fixed}
        assert len(fixed) == 5 and set(sockets) == {'Head','Body','Waist','LegLeft','LegRight'}, name
        assert len(nodes) > len(fixed), f'{name} has no animated detail'
        for detail in nodes:
            props = detail['extras']
            if 'motion' in props:
                assert len(props['pivot']) == 3, name
                assert props['cosmeticParent'] == sockets[detail['name'].split('.')[0]], name
        for mesh in model['meshes']:
            p = mesh['primitives']
            assert all(prim['attributes'] == p[0]['attributes'] for prim in p), (name, mesh['name'])
            assert all(0 <= prim['material'] < len(finishes) for prim in p), (name, mesh['name'])
        assert finishes[0].get('alphaMode', 'OPAQUE') == 'OPAQUE', name
        for finish in finishes[1:]:
            assert finish['alphaMode'] == 'BLEND', name
            assert 0 < finish['pbrMetallicRoughness']['baseColorFactor'][3] < 1, name
    for name, socket, kind, count in [('Bram','Waist','ribbon',2), ('Sylvie','Head','ribbon',2),
                                      ('Alba','Body','bloom',3), ('Yelena','Head','braid',2)]:
        parts = [n for n in data[name]['nodes'] if n['extras'].get('motion') == kind]
        assert all(n['name'].startswith(socket + '.') for n in parts), name
        assert sorted(n['extras']['candleIndex'] for n in parts) == list(range(count)), name
    guests = {'Mochi': ['flipper', 'flipper'], 'GingerSnap': ['rotor'], 'Spruce': ['orbit'],
              'Cocoa': ['steam', 'steam'], 'Bandit': ['pendant', 'plume'],
              'Pippa': ['bunnyear']*2, 'Odette': ['swanwing']*2,
              'Marta': ['aprontie']*2, 'Vesper': ['mothwing']*2,
              'Belle': ['carousel']*4 + ['windup'],
              'Kitty': ['cattail'], 'Pixie': ['pickme'], 'Ruby': ['silkfan'],
              'Cleo': ['bagcharm','hoop','hoop'], 'Nyx': ['pigtail']*2,
              'Penny': ['bagcharm','flipper','flipper'], 'Runa': ['bunnyear','bunnyear','cattail'],
              'Clementine': ['bagcharm','plume'], 'Bijou': ['hoop']*3,
              'Dasha': ['aprontie','aprontie','pickme']}
    for name, motions in guests.items():
        model = data[name]
        nodes = model['nodes']
        assert 'emissiveTexture' in model['materials'][0] and any(n['extras'].get('illuminated') for n in nodes), name
        animated = []
        for node in nodes:
            e = node['extras']
            if 'motion' not in e:
                continue
            k = e['motion'].lower()
            animated.append(k)
            if k not in ('pendant','plume'):
                assert abs(sum(c*c for c in e['axis']) - 1) < .001, name
        assert sorted(animated) == motions, name
        if name not in ('Mochi','GingerSnap','Spruce','Cocoa','Bandit'):
            head = next(n for n in nodes if n['name'] == 'Head')
            assert head['extras']['cosmeticParent'] == 'Cosmetic Parent - Head Top'
            # Out-of-phase parts with the same motion require distinct indices.
            for kind in set(motions):
                if motions.count(kind) < 2:
                    continue
                indices = [n['extras']['candleIndex'] for n in nodes
                           if n['extras'].get('motion', '').lower() == kind]
                assert sorted(indices) == list(range(motions.count(kind))), (name,kind)
            assert len({n['extras']['cosmeticParent'] for n in nodes if n['extras'].get('illuminated')}) >= 2, name
    atlas = (directory / 'SkinPortraits.png').read_bytes()
    # Tiles follow the saved IDs, and one ID is unused.
    assert struct.unpack_from('>II', atlas, 16) == (128 * (len(data) + 1), 128), 'One square tile per ID'
    kaspar = data['Kaspar']
    plume = next(n for n in kaspar['nodes'] if n['extras'].get('motion') == 'plume')
    slots = [p['material'] for p in kaspar['meshes'][plume['mesh']]['primitives']]
    assert len(slots) == 2 and slots[0] == 0 and slots[1] != 0
    assert kaspar['materials'][slots[1]]['pbrMetallicRoughness']['baseColorFactor'][3] == .63
    candles = [n['extras']['candleIndex'] for n in data['Lucia']['nodes'] if n['extras'].get('motion') == 'candle']
    assert len(set(candles)) == len(candles) == 5
    lumi = data['Lumi']
    assert 'emissiveTexture' in lumi['materials'][0]
    lit = [n for n in lumi['nodes'] if n['extras'].get('illuminated')]
    assert len(lit) == 1 and lit[0]['name'] == 'Waist.pendant', 'Only the hanging lantern should glow'
    assert abs(sum(c*c for c in lit[0]['extras']['axis']) - 1) < .001, 'Lumi lantern hinge'
    print(f'{len(data)} costumes checked, each with five sockets and moving details.')


if __name__ == '__main__':
    check(Path(__file__).resolve().parents[2] / 'Players/Christmas')
