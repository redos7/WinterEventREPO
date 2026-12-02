"""Optimize owner-generated Tripo stage props. Python: numpy, Pillow, pymeshlab.
Usage: python Authoring/prepare_drinks.py /private/source-directory [Cocoa ...]
Raw exports remain private; public task IDs and hashes establish provenance.
"""
from pathlib import Path
from types import SimpleNamespace
import sys, json, hashlib, io
import numpy as np
import pymeshlab
from PIL import Image
from meshio_cabaret import read_glb, write_map
ROOT=Path(__file__).resolve().parents[1]
HEIGHTS=dict(DjBooth=1.05,Microphone=.28,Speaker=1.3)
source=Path(sys.argv[1]);out=ROOT/'Mod/StageProps';out.mkdir(exist_ok=True)
for name in sys.argv[2:] or HEIGHTS:
 path=source/(name+'.glb');doc,data=read_glb(path)
 assert len(doc['meshes'])==1 and len(doc['meshes'][0]['primitives'])==1
 assert all(not any(k in n for k in ('matrix','rotation','translation','scale')) for n in doc['nodes'])
 pr=doc['meshes'][0]['primitives'][0]
 def array(i):
  a=doc['accessors'][i];v=doc['bufferViews'][a['bufferView']]
  dt=np.dtype({5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1'}[a['componentType']]);c={'SCALAR':1,'VEC2':2,'VEC3':3}[a['type']]
  return np.ndarray((a['count'],c),dtype=dt,buffer=data,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',c*dt.itemsize),dt.itemsize)).copy()
 vertices=array(pr['attributes']['POSITION']).astype(np.float64);faces=array(pr['indices']).reshape(-1,3).astype(np.int32);uv=array(pr['attributes']['TEXCOORD_0']).astype(np.float64)
 low=vertices.min(axis=0);high=vertices.max(axis=0);origin=(low+high)/2;origin[1]=low[1]
 vertices=(vertices-origin)*(HEIGHTS[name]/(high[1]-low[1]))
 ms=pymeshlab.MeshSet();ms.load_new_mesh(str(path))
 # GLB duplicates geometric vertices at UV seams. Weld positions while retaining
 # wedge UVs, otherwise texture-aware collapse opens cracks between charts.
 ms.meshing_remove_duplicate_vertices()
 before_topology=ms.get_topological_measures()
 if not before_topology["is_mesh_two_manifold"]:
  ms.meshing_repair_non_manifold_edges(method="Remove Faces")
  ms.meshing_repair_non_manifold_vertices()
  # Close repair holes only after textured decimation; synthetic faces have no atlas ID.
  assert ms.get_topological_measures()["is_mesh_two_manifold"], "Non-manifold source repair failed"
 ms.meshing_decimation_quadric_edge_collapse_with_texture(targetfacenum=12000,preserveboundary=True,preservenormal=True,qualitythr=.1,extratcoordw=2)
 if ms.current_mesh().face_number()>20000:
  # Thin glass surfaces can prevent every normal-preserving collapse. Keep
  # seam vertices welded, then reject any new geometric boundary edges.
  ms.meshing_decimation_quadric_edge_collapse_with_texture(targetfacenum=12000,preserveboundary=False,preservenormal=False,qualitythr=.1,extratcoordw=2)
 assert ms.current_mesh().face_number()<=20000, "Runtime triangle budget exceeded"
 after_topology=ms.get_topological_measures()
 if after_topology["boundary_edges"]>before_topology["boundary_edges"]:
  ms.meshing_close_holes(maxholesize=64,selfintersection=False)
  after_topology=ms.get_topological_measures()
 assert after_topology["boundary_edges"]<=before_topology["boundary_edges"], "Decimation opened geometry seams"
 assert after_topology["is_mesh_two_manifold"], "Optimized surface is non-manifold"
 assert ms.current_mesh().face_number()<=20000, "Repaired mesh exceeds runtime budget"
 m=ms.current_mesh();f=m.face_matrix();v=(m.vertex_matrix()[f].reshape(-1,3)-origin)*(HEIGHTS[name]/(high[1]-low[1]));n=m.vertex_normal_matrix()[f].reshape(-1,3);tex=m.wedge_tex_coord_matrix()
 # MeshLab imports GLB UVs in bottom-origin convention; GLB requires top-origin.
 tex[:,1]=1-tex[:,1]
 # Exporter's authoring space is Z-up. Preserve every UV seam after decimation.
 v=v[:,[0,2,1]];v[:,1]*=-1;n=n[:,[0,2,1]];n[:,1]*=-1
 matname='Tripo painted '+name
 p=SimpleNamespace(name=name,v=v.tolist(),f=np.arange(len(v)).reshape(-1,3).tolist(),source_normals=n.tolist(),source_uv=tex.tolist(),mats=[matname],mi=[0]*len(f))
 material=doc['materials'][pr.get('material',0)]['pbrMetallicRoughness'];image=doc['images'][doc['textures'][material['baseColorTexture']['index']]['source']];bv=doc['bufferViews'][image['bufferView']];start=bv.get('byteOffset',0)
 im=Image.open(io.BytesIO(data[start:start+bv['byteLength']])).convert('RGB');im.thumbnail((1024,1024),Image.Resampling.LANCZOS);stream=io.BytesIO();im.save(stream,format='PNG',optimize=True)
 p.baked_texture=(matname,'image/png',stream.getvalue())
 write_map(out/(name+'.glb'),[p],[(name,name,(0,0,0),0)],{matname:('ffffff',.04,0)},dict(source='Tripo H3.1',stage_prop=name),[],include_events=False)
 record=dict(source_sha256=hashlib.sha256(path.read_bytes()).hexdigest(),runtime_sha256=hashlib.sha256((out/(name+'.glb')).read_bytes()).hexdigest(),source_triangles=len(faces),runtime_triangles=len(f),height=HEIGHTS[name],texture_size=list(im.size),boundary_edges=after_topology["boundary_edges"])
 (out/(name+'.json')).write_text(json.dumps(record,indent=2)+'\n');print(name,record,flush=True)
