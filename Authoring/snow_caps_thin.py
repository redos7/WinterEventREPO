"""Thin the snow caps of Mod/Grounds/terrain.json to a budget (quadric collapse), then give them their normals again:
    blender -b --python Authoring/snow_caps_thin.py -- [triangles]          (after snow_grounds.py; 2.34.44)
snow_caps.cap_cells traces smooth outlines from fine cells, about four times the triangles the low relief needs."""
import bpy,json,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from snow_caps import smooth_normals
path=Path(__file__).resolve().parents[1]/'Mod/Grounds/terrain.json'
want=int(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv and len(sys.argv)>sys.argv.index('--')+1 else 32000
terrain=json.loads(path.read_text());part=next(p for p in terrain['parts'] if p['name']=='Grounds snow caps')
v,f=part['vertices'],part['triangles']
if len(f)>want:
    mesh=bpy.data.meshes.new('caps');mesh.from_pydata([(x,z,y) for x,y,z in v],[],[(a,c,b) for a,b,c in f]);mesh.update()
    ob=bpy.data.objects.new('caps',mesh);bpy.context.scene.collection.objects.link(ob)
    m=ob.modifiers.new('thin','DECIMATE');m.ratio=want/len(f);m.use_collapse_triangulate=True
    done=ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    nv=[[round(p.co.x,3),round(p.co.z,3),round(p.co.y,3)] for p in done.vertices];nf=[]
    for p in done.polygons:
        a,c,b=p.vertices
        if nv[a]!=nv[b] and nv[b]!=nv[c] and nv[a]!=nv[c]:nf.append([a,b,c])
    print('caps',len(v),len(f),'->',len(nv),len(nf))
    part['vertices'],part['triangles'],part['normals']=nv,nf,smooth_normals(nv,nf)
    path.write_text(json.dumps(terrain,separators=(',',':'))+'\n')
