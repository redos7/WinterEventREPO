"""Light the shop stock in object space and combine with the imported props.
The UV from Goods is a swatch key until we split out the atlas islands here.
"""
import io
from pathlib import Path
import tempfile

import numpy as np
from PIL import Image

import stall_goods as goods
from paint_village import (ALLOY, BRASS, BREAD, BULB, ENAMEL, PAINT, VELVET, WOOD,
                           build_baker, render_faces)

INK = {
    'red': (0xdb3040, ENAMEL, 1), 'wine': (0x9c2043, VELVET, 1),
    'brass': (0xe09845, BRASS, 1), 'gold': (0xffc24a, BRASS, 1),
    'cream': (0xffe3b6, PAINT, 1), 'white': (0xfff9ed, ENAMEL, 1),
    'pine': (0x15554c, WOOD, .78), 'green': (0x207363, ENAMEL, .88),
    'ink': (0x233053, ENAMEL, 1), 'cocoa': (0x653025, WOOD, .96),
    'crust': (0xa55330, WOOD, 1), 'biscuit': (0xde8739, BREAD, 1.27),
    'honey': (0xffb543, PAINT, 1), 'coffee': (0x482227, PAINT, 1),
    'silver': (0xd3dfef, ALLOY, 1), 'pearl': (0xfdccac, PAINT, 1),
    'leaf': (0x339552, PAINT, 1), 'amber': (0xffde80, BULB, 1),
}


def paint(doc, chunks):
    meshes = {'StallProps': goods.furnishings(), 'hang_cord': goods.cookies(),
              'prop_lantern': goods.lantern()}
    for i in range(4):
        name = f'shelf_kind_{i}'
        meshes[name] = goods.shelves(name)
    # Give each movable or sellable group its own occlusion scene. Selling out
    # must leave a clean shelf without the shadows of the missing merchandise.
    lookup = {v: list(INK).index(k) for k, v in goods.INK.items()}
    triangles = []
    for index, (name, (pos, normal, uv, faces)) in enumerate(meshes.items()):
        keys = np.floor(uv[faces[:, 0]] * 256).astype(int)
        materials = np.array([lookup[tuple(key)] for key in keys])
        if name == 'prop_lantern':
            materials[materials == list(INK).index('cream')] = list(INK).index('amber')
        rows = np.empty((len(faces), 20), dtype='<f4')
        rows[:, :18] = np.hstack((pos, normal))[faces].reshape(-1, 18)
        rows.view('<i4')[:, 18] = index
        rows.view('<i4')[:, 19] = materials
        triangles.append(rows)
    with tempfile.TemporaryDirectory() as folder:
        exe = Path(folder) / 'bake'
        build_baker(exe)
        uv, paint = render_faces(exe, np.vstack(triangles), len(meshes), INK, 2048, 32, 5, [])
    uv = uv.copy()
    uv[:, :, 0] = .5 + uv[:, :, 0] * .5
    uv[:, :, 1] = 1 - uv[:, :, 1]  # Unity UVs to glTF
    start = 0
    for name, (pos, normal, _, faces) in meshes.items():
        end = start + len(faces)
        coords = np.column_stack((pos[faces].reshape(-1, 3), normal[faces].reshape(-1, 3),
                                  uv[start:end].reshape(-1, 2)))
        v, ix = np.unique(coords, axis=0, return_inverse=True)
        assert len(v) < 65536
        meshes[name] = v[:, :3], v[:, 3:6], v[:, 6:], ix.reshape(-1, 3).astype('<u2')
        start = end

    for info in doc['images']:
        idx = info['bufferView']
        old = Image.open(io.BytesIO(chunks[idx]))
        color = info['mimeType'] == 'image/jpeg'
        right = paint if color else Image.new('RGBA', (512, 512), (0, 200, 0, 55))
        assert old.size == right.size
        atlas = Image.new(right.mode, (2 * old.width, old.height))
        atlas.paste(old)
        atlas.paste(right, (old.width, 0))
        buf = io.BytesIO()
        if color:
            atlas.save(buf, 'JPEG', quality=96, subsampling=0)
        else:
            atlas.save(buf, 'PNG')
        chunks[idx] = buf.getvalue()
    return meshes
