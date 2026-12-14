"""Reduce the two private source GLBs for the estate. Run with Python, numpy, Pillow and pymeshlab.
    python3 Authoring/estate/foxes.py seated /path/to/Meshy.glb
    python3 Authoring/estate/foxes.py runner /path/to/Tripo.glb
"""
from collections import Counter
import hashlib
import io
import json
from pathlib import Path
import sys
from types import SimpleNamespace
import numpy as np
from PIL import Image
import pymeshlab

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'Authoring'))
from meshio_cabaret import read_glb, write_map


def reduce_model(source, limit):
    # Keep coincident vertices welded through decimation, including UV seams.
    ms = pymeshlab.MeshSet()
    ms.load_new_mesh(str(source))
    ms.meshing_remove_duplicate_vertices()
    before = ms.current_mesh().face_number()
    if not ms.get_topological_measures()['is_mesh_two_manifold']:
        ms.meshing_repair_non_manifold_edges(method='Remove Faces')
        ms.meshing_repair_non_manifold_vertices()
        ms.meshing_remove_unreferenced_vertices()
    ms.meshing_decimation_quadric_edge_collapse_with_texture(
        targetfacenum=limit, preservenormal=True, preserveboundary=True, qualitythr=.12, extratcoordw=2)
    if ms.current_mesh().face_number() > limit+100:
        ms.meshing_decimation_quadric_edge_collapse_with_texture(
            targetfacenum=limit, preservenormal=False, qualitythr=.05, extratcoordw=2)
    ms.meshing_remove_unreferenced_vertices()
    info = ms.get_topological_measures()
    print(source.name, before, ms.current_mesh().face_number(), info, flush=True)
    m = ms.current_mesh()
    f = m.face_matrix()
    v = m.vertex_matrix()
    n = m.vertex_normal_matrix()
    uv = m.wedge_tex_coord_matrix()
    uv[:, 1] = 1 - uv[:, 1]
    return v, f, n, uv, before, info['boundary_edges']


def seal(v, f, n, uv, edges):
    # Two sub-millimetre pinholes on the Tripo brush have the same edge
    # wound twice. Weld their endpoints and discard the collapsed faces.
    if edges:
        def directed():
            return Counter((a,b) for tri in f for a,b in zip(tri,np.roll(tri,-1)))
        for (a,b), count in directed().items():
            if count > 1:
                assert np.linalg.norm(v[a]-v[b]) < .002
                f[f == a] = b
        keep = (f != np.roll(f,1,axis=1)).all(axis=1)
        f = f[keep]
        uv = uv.reshape(-1,3,2)[keep].reshape(-1,2)
        pairs = directed()
        assert all(count == pairs[b,a] == 1 for (a,b),count in pairs.items())
    return v, f, n, uv


def prepare(kind, source):
    seated = kind == 'seated'
    name = 'Bellwood' if seated else 'Vixen'
    height = 1.08 if seated else .56
    v, f, n, uv, original, edges = reduce_model(source, 14000 if seated else 16000)
    v, f, n, uv = seal(v, f, n, uv, edges)
    assert len(f) <= 18500 and np.isfinite(uv).all()
    print(v.min(axis=0),v.max(axis=0),flush=True)
    center = (v.max(axis=0)+v.min(axis=0))*.5
    center[1] = v[:, 1].min()
    v = (v-center)*(height/np.ptp(v[:, 1]))
    # Orient and center the bone frame. Unity's loader reflects glTF Z.
    if seated:
        v[:, [0,2]] *= -1
        n[:, [0,2]] *= -1
        v[:, 0] += .205
    else:
        v[:, [0,2]] = v[:, [2,0]] * [-1,1]
        n[:, [0,2]] = n[:, [2,0]] * [-1,1]
    # Convert to the map writer's Z-up frame, retaining one vertex per UV split.
    v = v[:, [0,2,1]]
    n = n[:, [0,2,1]]
    v[:, 1] *= -1
    n[:, 1] *= -1
    rows, tri = np.unique(np.column_stack((f.ravel(), uv)),axis=0,return_inverse=True)
    idx = rows[:,0].astype(int)
    doc, data = read_glb(source)
    pbr = doc['materials'][0]['pbrMetallicRoughness']
    image = doc['images'][doc['textures'][pbr['baseColorTexture']['index']]['source']]
    view = doc['bufferViews'][image['bufferView']]
    start = view.get('byteOffset', 0)
    im = Image.open(io.BytesIO(data[start:start+view['byteLength']])).convert('RGB')
    im.thumbnail((1024,1024), Image.Resampling.LANCZOS)
    stream = io.BytesIO()
    im.save(stream, format='JPEG', quality=95, subsampling=0)
    part = SimpleNamespace(name=name,v=v[idx].tolist(), f=tri.reshape(-1,3).tolist(),
        source_normals=n[idx].tolist(), source_uv=rows[:,1:].tolist(), mats=[name], mi=[0]*len(f),
        baked_texture=(name,'image/jpeg',stream.getvalue()))
    target = ROOT/'Mod/Grounds'/(name+'.glb')
    provider = 'Meshy 7.5' if seated else 'Tripo H3.5'
    write_map(target, [part], [(name,name,(0,0,0),0)], {name:('ffffff',.01,0)}, dict(source=provider), [], include_events=False)
    info = dict(provider=provider,source=source.name,sourceSHA256=hashlib.sha256(source.read_bytes()).hexdigest(),
        originalTriangles=original, triangles=len(f),sealedEdges=edges,texture=im.size,
        runtimeSHA256=hashlib.sha256(target.read_bytes()).hexdigest())
    record = Path(__file__).with_name(name+'.json')
    record.write_text(json.dumps(info,indent=2)+'\n')


if __name__ == '__main__':
    assert sys.argv[1] in ('seated','runner')
    prepare(sys.argv[1],Path(sys.argv[2]))
