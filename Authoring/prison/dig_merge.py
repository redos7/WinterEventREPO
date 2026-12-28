"""Puts freshly baked nodes into a GLB in place of those of the same name, pictures as they are (nothing is compressed twice).
python3 Authoring/prison/dig_merge.py INTO.glb NEW.glb      both files with one buffer, as dig.py writes them"""
import json, struct, sys


def read(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; return json.loads(b[20:20 + n]), b[28 + n:]
class Joined:
    def __init__(self): self.d = dict(asset=dict(version='2.0', generator='dig_merge.py'), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], accessors=[], bufferViews=[], materials=[], textures=[], images=[], samplers=[]); self.b = bytearray(); self.seen = {}
    def view(self, src, i):
        d, b = src; v = dict(d['bufferViews'][i]); at = v.get('byteOffset', 0); self.b += b'\0' * (-len(self.b) % 4); v.update(buffer=0, byteOffset=len(self.b)); self.b += b[at:at + v['byteLength']]; self.d['bufferViews'].append(v); return len(self.d['bufferViews']) - 1
    def once(self, src, kind, i, make):
        key = (id(src[0]), kind, i)
        if key not in self.seen: x = make(dict(src[0][kind][i])); self.d[kind].append(x); self.seen[key] = len(self.d[kind]) - 1
        return self.seen[key]
    def accessor(self, src, i): return self.once(src, 'accessors', i, lambda a: {**a, 'bufferView': self.view(src, a['bufferView'])})
    def texture(self, src, i):
        def make(t):
            t['source'] = self.once(src, 'images', t['source'], lambda m: {**m, 'bufferView': self.view(src, m['bufferView'])})
            if 'sampler' in t: t['sampler'] = self.once(src, 'samplers', t['sampler'], lambda s: s)
            return t
        return self.once(src, 'textures', i, make)
    def material(self, src, i):
        def make(m):
            m = json.loads(json.dumps(m)); t = m['pbrMetallicRoughness'].get('baseColorTexture')
            if t: t['index'] = self.texture(src, t['index'])
            return m
        return self.once(src, 'materials', i, make)
    def node(self, src, n):
        mesh = json.loads(json.dumps(src[0]['meshes'][n['mesh']]))
        for p in mesh['primitives']: p['attributes'] = {k: self.accessor(src, v) for k, v in p['attributes'].items()}; p['indices'] = self.accessor(src, p['indices']); p['material'] = self.material(src, p['material'])
        self.d['meshes'].append(mesh); self.d['nodes'].append({**n, 'mesh': len(self.d['meshes']) - 1}); self.d['scenes'][0]['nodes'].append(len(self.d['nodes']) - 1)


old, new = read(sys.argv[1]), read(sys.argv[2]); fresh = {n['name'] for n in new[0]['nodes']}; out = Joined()
for src, keep in ((new, lambda n: True), (old, lambda n: n not in fresh)):
    for n in src[0]['nodes']:
        if 'mesh' in n and keep(n['name']): out.node(src, n)
out.b += b'\0' * (-len(out.b) % 4); out.d['buffers'] = [dict(byteLength=len(out.b))]; d = {k: v for k, v in out.d.items() if v != []}; j = json.dumps(d, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4)
open(sys.argv[1], 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(out.b)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(out.b), b'BIN\0') + bytes(out.b))
print(len(d['nodes']), 'nodes,', len(fresh), 'fresh, pictures', [m['name'] for m in d['images']], round((28 + len(j) + len(out.b)) / 1048576, 2), 'MB')
