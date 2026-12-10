"""The estate and the grounds' props as triangles in the grounds' own frame (Unity's: x east, y up, z north), for the
snow generator (2.25 drifts-b): what the caps lie on, where the eaves drip icicles, what the paths are.
The estate model is Map/StarlightCabaret.glb, put in Unity as (x, y, -z) (StaticGltf); a grounds prop is
Mod/Grounds/<model>.glb, turned by its face + front about y, scaled, and stood on the ground (Grounds.Place)."""
import json,math,pathlib,struct
HERE=pathlib.Path(__file__).resolve().parent;ROOT=HERE.parent

def read_glb(path):
    b=pathlib.Path(path).read_bytes();n=struct.unpack_from('<I',b,12)[0]
    return json.loads(b[20:20+n]),b[28+n:]
def accessor(doc,data,i):
    a=doc['accessors'][i];v=doc['bufferViews'][a['bufferView']]
    t={5126:'f',5125:'I',5123:'H',5121:'B'}[a['componentType']];k={'VEC3':3,'SCALAR':1,'VEC2':2,'VEC4':4}[a['type']]
    fmt='<'+t*k;off=v.get('byteOffset',0)+a.get('byteOffset',0);stride=v.get('byteStride',struct.calcsize(fmt))
    return [struct.unpack_from(fmt,data,off+j*stride) for j in range(a['count'])]

def mat_mul(a,b):return [[sum(a[i][k]*b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]
def trs(node):
    if 'matrix' in node:
        m=node['matrix'];return [[m[c*4+r] for c in range(4)] for r in range(4)]
    tx,ty,tz=node.get('translation',[0,0,0]);x,y,z,w=node.get('rotation',[0,0,0,1]);sx,sy,sz=node.get('scale',[1,1,1])
    r=[[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]]
    return [[r[0][0]*sx,r[0][1]*sy,r[0][2]*sz,tx],[r[1][0]*sx,r[1][1]*sy,r[1][2]*sz,ty],[r[2][0]*sx,r[2][1]*sy,r[2][2]*sz,tz],[0,0,0,1]]
def apply(m,p):return (m[0][0]*p[0]+m[0][1]*p[1]+m[0][2]*p[2]+m[0][3],m[1][0]*p[0]+m[1][1]*p[1]+m[1][2]*p[2]+m[1][3],m[2][0]*p[0]+m[2][1]*p[1]+m[2][2]*p[2]+m[2][3])

def estate(want=None):
    """{node name: [(material, ((x,y,z),(x,y,z),(x,y,z))), ...]} for the estate's mesh nodes (want: a name filter)."""
    doc,data=read_glb(ROOT/'Map/StarlightCabaret.glb');out={}
    I=[[1,0,0,0],[0,1,0,0],[0,0,1,0],[0,0,0,1]]
    def walk(i,parent):
        node=doc['nodes'][i];m=mat_mul(parent,trs(node));name=node.get('name','')
        if 'mesh' in node and (want is None or want(name)):
            tris=out.setdefault(name,[])
            for pr in doc['meshes'][node['mesh']]['primitives']:
                mat=doc['materials'][pr['material']]['name'] if 'material' in pr else ''
                pos=[apply(m,p) for p in accessor(doc,data,pr['attributes']['POSITION'])];pos=[(x,y,-z) for x,y,z in pos]
                idx=[k[0] for k in accessor(doc,data,pr['indices'])] if 'indices' in pr else list(range(len(pos)))
                for k in range(0,len(idx)-2,3):tris.append((mat,(pos[idx[k]],pos[idx[k+1]],pos[idx[k+2]])))
        for c in node.get('children',[]):walk(c,m)
    for s in doc['scenes'][doc.get('scene',0)]['nodes']:walk(s,I)
    return out

_models={}
def prop_model(file):
    if file not in _models:
        doc,data=read_glb(ROOT/f'Mod/Grounds/{file}.glb');pr=doc['meshes'][0]['primitives'][0]
        pos=[(x,y,-z) for x,y,z in accessor(doc,data,pr['attributes']['POSITION'])]
        idx=[k[0] for k in accessor(doc,data,pr['indices'])]
        _models[file]=(pos,[(idx[k],idx[k+1],idx[k+2]) for k in range(0,len(idx)-2,3)])
    return _models[file]
def placed_prop(p,layout):
    """A layout prop's triangles where Grounds.Place puts them."""
    file=p['model'];scale=p.get('scale',1);yaw=math.radians(p.get('face',0)+layout['fronts'].get(file,180))
    pos,tris=prop_model(file);c,s=math.cos(yaw),math.sin(yaw)
    ground=layout['ground']
    for r in layout.get('raised',[]):
        if r['min'][0]<=p['at'][0]<=r['max'][0] and r['min'][1]<=p['at'][1]<=r['max'][1]:ground=r['top']
    lift=-min(q[1] for q in pos)*scale-.02
    w=[(p['at'][0]+scale*(x*c+z*s),ground+lift+scale*y,p['at'][1]+scale*(-x*s+z*c)) for x,y,z in pos]
    return [(w[a],w[b],w[d]) for a,b,d in tris]
