"""Measure the generated models the quest wing is dressed with:
    python3 Authoring/quest_assets.py /path/to/meshy/glbs
writes Authoring/quest/assets.json: for every model its width, height and depth as
quest_blender.py will see them (origin at the base centre, front toward the viewer),
so quest_wing.py can size collision boxes and check ceilings without Blender.
"""
import json, pathlib, struct, sys

def matrix(node):
    if 'matrix' in node:
        m = node['matrix']
        return [[m[c * 4 + r] for c in range(4)] for r in range(4)]
    t, q, s = node.get('translation', [0, 0, 0]), node.get('rotation', [0, 0, 0, 1]), node.get('scale', [1, 1, 1])
    x, y, z, w = q
    r = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
         [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    return [[r[i][0] * s[0], r[i][1] * s[1], r[i][2] * s[2], t[i]] for i in range(3)] + [[0, 0, 0, 1]]

def mul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]

def measure(path):
    f = path.open('rb'); f.read(12); n = struct.unpack('<I', f.read(4))[0]; f.read(4)
    d = json.loads(f.read(n))
    lo, hi = [float('inf')] * 3, [float('-inf')] * 3
    def walk(index, parent):
        node = d['nodes'][index]
        m = mul(parent, matrix(node))
        if 'mesh' in node:
            for prim in d['meshes'][node['mesh']]['primitives']:
                a = d['accessors'][prim['attributes']['POSITION']]
                for x in (a['min'][0], a['max'][0]):
                    for y in (a['min'][1], a['max'][1]):
                        for z in (a['min'][2], a['max'][2]):
                            p = [m[i][0] * x + m[i][1] * y + m[i][2] * z + m[i][3] for i in range(3)]
                            for i in range(3):
                                lo[i] = min(lo[i], p[i]); hi[i] = max(hi[i], p[i])
        for child in node.get('children', []):
            walk(child, m)
    identity = [[1 if i == j else 0 for j in range(4)] for i in range(4)]
    for root in d['scenes'][d.get('scene', 0)]['nodes']:
        walk(root, identity)
    # glTF is y-up: width x, height y, depth z.
    return dict(width=round(hi[0] - lo[0], 4), height=round(hi[1] - lo[1], 4), depth=round(hi[2] - lo[2], 4))

if __name__ == '__main__':
    source = pathlib.Path(sys.argv[1])
    out = pathlib.Path(__file__).resolve().parent / 'quest/assets.json'
    sizes = {p.stem: measure(p) for p in sorted(source.glob('*.glb'))}
    out.write_text(json.dumps(sizes, indent=1) + '\n')
    print(len(sizes), 'models measured')
