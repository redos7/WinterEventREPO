"""A generated model made small enough to be kept as a source: shape and base colour only, the picture at SIZE as JPEG (sips).
python3 Authoring/prison/slim.py IN.glb OUT.glb [SIZE 512]"""
import json, pathlib, struct, subprocess, sys, tempfile
b = pathlib.Path(sys.argv[1]).read_bytes(); n = struct.unpack('<I', b[12:16])[0]; d = json.loads(b[20:20 + n]); raw = b[28 + n:]; size = sys.argv[3] if len(sys.argv) > 3 else '512'
views, out = [], bytearray()
def add(data, **more): out.extend(b'\0' * (-len(out) % 4)); views.append(dict(buffer=0, byteOffset=len(out), byteLength=len(data), **more)); out.extend(data); return len(views) - 1
def view(i): v = d['bufferViews'][i]; a = v.get('byteOffset', 0); return raw[a:a + v['byteLength']], v
acc, seen, images = [], {}, []
def accessor(i):
    if i not in seen: a = dict(d['accessors'][i]); data, v = view(a['bufferView']); a['bufferView'] = add(data, **{k: v[k] for k in ('byteStride', 'target') if k in v}); acc.append(a); seen[i] = len(acc) - 1
    return seen[i]
mats = []
for m in d.get('materials', []):
    t = m.get('pbrMetallicRoughness', {}).get('baseColorTexture'); new = dict(name=m.get('name', 'Paint'), pbrMetallicRoughness=dict(metallicFactor=0., roughnessFactor=.7))
    if t:
        im = d['images'][d['textures'][t['index']]['source']]
        with tempfile.TemporaryDirectory() as tmp: a, c = pathlib.Path(tmp, 'a.' + im['mimeType'].split('/')[1]), pathlib.Path(tmp, 'b.jpg'); a.write_bytes(view(im['bufferView'])[0]); subprocess.run(['sips', '-s', 'format', 'jpeg', '-s', 'formatOptions', '82', '-Z', size, str(a), '--out', str(c)], check=True, capture_output=True); images.append(dict(mimeType='image/jpeg', bufferView=add(c.read_bytes()))); new['pbrMetallicRoughness']['baseColorTexture'] = dict(index=len(images) - 1)
    mats.append(new)
for m in d['meshes']:
    for p in m['primitives']: p['attributes'] = {k: accessor(v) for k, v in p['attributes'].items() if k in ('POSITION', 'NORMAL', 'TEXCOORD_0')}; p['indices'] = accessor(p['indices'])
j = dict(asset=dict(version='2.0', generator='slim.py'), scene=d.get('scene', 0), scenes=d['scenes'], nodes=d['nodes'], meshes=d['meshes'], materials=mats, accessors=acc, bufferViews=views, images=images, textures=[dict(source=i) for i in range(len(images))]); out.extend(b'\0' * (-len(out) % 4)); j['buffers'] = [dict(byteLength=len(out))]
t = json.dumps(j, separators=(',', ':')).encode(); t += b' ' * (-len(t) % 4); pathlib.Path(sys.argv[2]).write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(t) + len(out)) + struct.pack('<I4s', len(t), b'JSON') + t + struct.pack('<I4s', len(out), b'BIN\0') + bytes(out)); print(sys.argv[2], (28 + len(t) + len(out)) // 1024, 'kB')
