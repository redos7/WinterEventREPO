"""Refit the shipped cabin and prop GLBs in place. Run once on the original assets, or use --check."""
from pathlib import Path
import argparse
import hashlib
import json
import math
import struct

import numpy as np

ROOT = Path(__file__).resolve().parents[2] / 'Mod/Grounds'
ORIGINAL = {
    'MarketStall': 'bb33dcb35af6de8cc34c3fa8ff6ce83df5589437873bfe7905183551c738291b',
    'MarketStallProps': 'f7d3d37b0299f361226fd5fa17a2152df42f0f0bed3440c7ba298eb23b4daef2',
}
# Unity metres. The glTF importer reflects Z.
FLIP = np.array([1, 1, -1])
FACE = np.array([2.03, .87, -1.59])
s, c = math.sin(math.radians(28)), math.cos(math.radians(28))
AXES = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def refit(name, check):
    path = ROOT / (name + '.glb')
    meta = path.with_suffix('.json')
    info = json.loads(meta.read_text())
    raw = path.read_bytes()
    digest = hashlib.sha256(raw).hexdigest()
    assert digest == info['runtime_sha256'] and len(raw) == info['bytes']
    length, = struct.unpack_from('<I', raw, 12)
    doc = json.loads(raw[20:20+length])
    data = bytearray(raw[28+length:])
    nodes = {n['name']: n for n in doc['nodes']}

    def array(i):
        a = doc['accessors'][i]
        view = doc['bufferViews'][a['bufferView']]
        assert 'byteStride' not in view
        dim = {'VEC3': 3, 'SCALAR': 1}[a['type']]
        dtype = {5126: '<f4', 5123: '<u2', 5125: '<u4'}[a['componentType']]
        offset = view.get('byteOffset', 0) + a.get('byteOffset', 0)
        return np.frombuffer(data, dtype, a['count'] * dim, offset).reshape(-1, dim)

    def geometry(node):
        p, = doc['meshes'][node['mesh']]['primitives']
        return p['attributes'], array(p['indices']).reshape(-1, 3)

    def anchor(key, point):
        nodes[key]['extras']['at'] = point
        nodes[key]['translation'] = (FLIP * point).tolist()

    if not check and digest == ORIGINAL[name]:
        anchor('samovar_steam', [-.978, 1.25, -.782])
        if name == 'MarketStall':
            attr, tri = geometry(nodes[name])
            pos, normal = array(attr['POSITION']), array(attr['NORMAL'])
            # Isolate whole easel pieces in slate space. The two inclined front
            # legs originally pierced the writing surface by up to 89 mm.
            local = (pos * FLIP - FACE) @ AXES
            mask = (abs(local[:, 0]) < .345) & (local[:, 1] < .50) & (abs(local[:, 2]) < .46)
            assert mask.sum() == 276 and np.all(mask[tri].any(1) == mask[tri].all(1))
            q = local[mask].copy()
            # Box faces have split vertices. Identify the legs by their top and
            # bottom vertices, including the two end caps.
            legs = (q[:, 1] < -.8) | (q[:, 1] > .44)
            assert legs.sum() == 72
            q[:, 0] *= 1.12
            q[~legs, 1] = q[~legs, 1] * 1.2 - .04
            q[legs & (abs(q[:, 0]) > .1), 2] += .106
            pos[mask] = (q @ AXES.T + FACE) * FLIP
            n = normal[mask] * FLIP @ AXES
            n[:, 0] /= 1.12
            n[~legs, 1] /= 1.2
            normal[mask] = (n / np.linalg.norm(n, axis=1)[:, None]) @ AXES.T * FLIP
            acc = doc['accessors'][attr['POSITION']]
            acc.update(min=pos.min(0).tolist(), max=pos.max(0).tolist())
            info['size'] = np.round(np.ptp(pos.astype(float), axis=0), 3).tolist()
            anchor('menu_face', [2.03, .83, -1.59])
            nodes['menu_face']['extras']['size'] = [.538, .746]
            for i in range(4):
                node = nodes[f'stall_icicles_{i}']
                attr, _ = geometry(node)
                v = array(attr['POSITION']) * FLIP
                tips = np.unique(v[v[:, 1] < -.001].round(5), axis=0)
                node['extras']['tips'] = tips.tolist()
                print('Ice tips', len(tips))
        else:
            anchor('slate_face', [-.405, .822, -.996])
            nodes['slate_face']['extras']['size'] = [.206, .13]
            for key in ('prop_cat', 'hang_cord', 'hang_mugs', 'prop_lantern'):
                node = nodes[key]
                node['extras']['pivot'] = (FLIP * node['translation']).round(4).tolist()
        header = json.dumps(doc, separators=(',', ':')).encode()
        header += b' ' * (-len(header) % 4)
        raw = struct.pack('<4s4I', b'glTF', 2, 28+len(header)+len(data), len(header), 0x4e4f534a)
        raw += header + struct.pack('<2I', len(data), 0x004e4942) + data
        info.update(runtime_sha256=hashlib.sha256(raw).hexdigest(), bytes=len(raw),
                    refit='Authoring/lavka/refit.py')
    if name == 'MarketStall':
        attr, _ = geometry(nodes[name])
        q = (array(attr['POSITION']) * FLIP - FACE) @ AXES
        legs = (abs(q[:, 0]) < .31) & (q[:, 1] < -.8) & (abs(q[:, 2]) < .46)
        assert legs.sum() == 36 and q[legs, 2].min() > .01
        # No leg triangle intersects the clear writing area.
        _, indices = geometry(nodes[name])
        side = q[indices]
        tall = (np.ptp(side[:, :, 1], axis=1) > 1.1) & (abs(side[:, :, 0]).max(1) < .31) & (abs(side[:, :, 2]).max(1) < .46)
        assert tall.sum() == 24 and side[tall, :, 2].min() > .01
        assert np.allclose(nodes['menu_face']['extras']['size'], [.538, .746])
        for i in range(4):
            ice = nodes[f'stall_icicles_{i}']
            ice_attr, _ = geometry(ice)
            points = array(ice_attr['POSITION']) * FLIP
            tips = np.unique(points[points[:, 1] < -.001].round(5), axis=0)
            assert np.allclose(ice['extras']['tips'], tips)
        assert sum(len(nodes[f'stall_icicles_{i}']['extras']['tips']) for i in range(4)) == 35
    else:
        for key in ('prop_cat', 'hang_cord', 'hang_mugs', 'prop_lantern'):
            assert np.allclose(nodes[key]['extras']['pivot'], FLIP * nodes[key]['translation'])
    triangles = 0
    for node in nodes.values():
        if 'mesh' not in node:
            continue
        attr, tri = geometry(node)
        v = array(attr['POSITION'])
        assert np.isfinite(v).all() and tri.max() < len(v)
        triangles += len(tri)
    assert triangles == info['runtime_triangles']
    if not check and digest == ORIGINAL[name]:
        path.write_bytes(raw)
        meta.write_text(json.dumps(info, indent=2) + '\n')
    print(name, triangles, 'triangles')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    for model in ORIGINAL:
        refit(model, args.check)
