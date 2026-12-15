"""Small glTF writer/reader scoped to this project's position/normal/material meshes."""
import json, struct, math, zlib
from collections import defaultdict
from pathlib import Path
class Vector(tuple):
    def __new__(cls,seq=(0,0,0)):return super().__new__(cls,tuple(seq))
    x=property(lambda s:s[0]);y=property(lambda s:s[1]);z=property(lambda s:s[2])
    def __add__(s,b):return Vector(a+c for a,c in zip(s,b))
    def __sub__(s,b):return Vector(a-c for a,c in zip(s,b))
    def __mul__(s,k):return Vector(a*k for a in s)
    __rmul__=__mul__
    def lerp(s,b,t):return s+(b-s)*t
    def dot(s,b):return sum(a*c for a,c in zip(s,b))
    def cross(s,b):return Vector((s.y*b[2]-s.z*b[1],s.z*b[0]-s.x*b[2],s.x*b[1]-s.y*b[0]))
    length=property(lambda s:math.sqrt(s.dot(s)))
    def normalized(s):return s*(1/max(s.length,1e-14))
def read_glb(path):
    b=Path(path).read_bytes()
    assert b[:4]==b'glTF' and len(b)==struct.unpack_from('<I',b,8)[0]
    n=struct.unpack_from('<I',b,12)[0]
    return json.loads(b[20:20+n]),b[28+n:]
def accessor(doc,data,i):
    a=doc['accessors'][i];v=doc['bufferViews'][a['bufferView']]
    t={5126:'f',5125:'I',5123:'H',5121:'B'}[a['componentType']]
    k={'VEC3':3,'SCALAR':1,'VEC2':2,'VEC4':4}[a['type']]
    fmt='<'+t*k;off=v.get('byteOffset',0)+a.get('byteOffset',0);stride=v.get('byteStride',struct.calcsize(fmt))
    return [struct.unpack_from(fmt,data,off+j*stride) for j in range(a['count'])]
def simplify_painted(part,cell):
    """Collapse short connected edges in each grid cell, preserving separate UV charts."""
    positions=part.v
    welded={}
    geo=[welded.setdefault(tuple(round(x,7) for x in v),i) for i,v in enumerate(positions)]
    uvkeys={}
    chart=[uvkeys.setdefault((g,tuple(round(x,6) for x in uv)),i) for i,(g,uv) in enumerate(zip(geo,part.source_uv))]
    cells=[tuple(round(x/cell) for x in v) for v in positions]
    def root(parent,i):
        while parent[i]!=i:
            parent[i]=parent[parent[i]]
            i=parent[i]
        return i
    for a,b,c in part.f:
        for i,j in ((a,b),(b,c),(c,a)):
            if cells[i]!=cells[j]:continue
            geo[root(geo,j)]=root(geo,i)
            if max(abs(x-y) for x,y in zip(part.source_uv[i],part.source_uv[j]))<.10:
                chart[root(chart,j)]=root(chart,i)
    geo=[root(geo,i) for i in range(len(positions))]
    chart=[root(chart,i) for i in range(len(positions))]
    def average(values,keys):
        sums={};counts=defaultdict(int)
        for v,key in zip(values,keys):
            if key not in sums:sums[key]=[0.]*len(v)
            for j,c in enumerate(v):sums[key][j]+=c
            counts[key]+=1
        return {k:Vector(c/counts[k] for c in v) for k,v in sums.items()}
    xyz=average(positions,geo);uv=average(part.source_uv,chart);normal=average(part.source_normals,chart)
    verts=[];normals=[];uvs=[];faces=[];seen=set();indices={}
    for f in part.f:
        geom=tuple(geo[i] for i in f);key=tuple(sorted(geom))
        if len(set(geom))!=3 or key in seen:continue
        seen.add(key);tri=[]
        for i in f:
            g,u=geo[i],chart[i]
            if (g,u) not in indices:
                indices[g,u]=len(verts)
                verts.append(xyz[g]);uvs.append(uv[u]);normals.append(normal[u].normalized())
            tri.append(indices[g,u])
        faces.append(tri)
    print(part.name,len(part.f),'->',len(faces),'triangles')
    part.v,part.source_uv,part.source_normals,part.f=verts,uvs,normals,faces
    part.mi=[0]*len(faces)

def import_feature(path,part,kind):
    """Preserve original Tripo baked colour, UV seams and normals for the painted props."""
    doc,data=read_glb(path)
    assert len(doc['meshes'])==1 and len(doc['meshes'][0]['primitives'])==1
    assert all(not any(t in n for t in ('matrix','scale','rotation','translation')) for n in doc['nodes'])
    pr=doc['meshes'][0]['primitives'][0];attr=pr['attributes']
    pos=[(x,-z,y) for x,y,z in accessor(doc,data,attr['POSITION'])]
    normals=[(x,-z,y) for x,y,z in accessor(doc,data,attr['NORMAL'])]
    lo=[min(v[i] for v in pos) for i in range(3)]
    hi=[max(v[i] for v in pos) for i in range(3)]
    mid=[(a+b)/2 for a,b in zip(lo,hi)]
    if kind=='telescope':
        # The wider objective points forward. Pitch the tube around its central mounting plate.
        width=lambda end:max(abs(v[1]-mid[1]) for v in pos if abs(v[0]-end)<.12*(hi[0]-lo[0]))
        sign=1 if width(hi[0])>=width(lo[0]) else -1
        slope=math.radians(29);co=math.cos(slope);si=math.sin(slope)
        def orient(v):
            x,y,z=v
            return (-sign*y,sign*x*co-z*si,sign*x*si+z*co)
        size=1.94/(hi[0]-lo[0])
    elif kind in ('locomotive','express','sleigh','carriage'):
        mid[2]=lo[2]
        rotate=hi[1]-lo[1]>hi[0]-lo[0]
        size={'express':5.55,'locomotive':1.72,'sleigh':2.90,'carriage':4.55}[kind]/max(hi[0]-lo[0],hi[1]-lo[1])
        def orient(v):return (v[1],-v[0],v[2]) if rotate else tuple(v)
    elif kind=='chair':
        mid[2]=lo[2];size=.94/(hi[2]-lo[2])
        back=[v for v in pos if v[2]>lo[2]+.82*(hi[2]-lo[2])]
        theta=math.pi/2-math.atan2(sum(v[1]-mid[1] for v in back),sum(v[0]-mid[0] for v in back))
        def orient(v):return (v[0]*math.cos(theta)-v[1]*math.sin(theta),v[0]*math.sin(theta)+v[1]*math.cos(theta),v[2])
    else:
        mid[2]=lo[2];size={'cedar':5.8,'birch':5.1,'carousel':.84,'press':.64,'lantern':.37,'hearth':1.88,'chamberstick':.31,'fir':4.23,'microphone':1.56,'chandelier':1.34}[kind]/(hi[2]-lo[2])
        def orient(v):return tuple(v)
    part.v=[orient([(a-b)*size for a,b in zip(v,mid)]) for v in pos]
    part.source_normals=[orient(v) for v in normals]
    part.source_uv=accessor(doc,data,attr['TEXCOORD_0'])
    ids=[index for index, in accessor(doc,data,pr['indices'])]
    part.f=list(zip(ids[::3],ids[1::3],ids[2::3]))
    matname='Tripo painted '+kind
    part.mats=[matname];part.mi=[0]*len(part.f)
    tex=doc['materials'][pr['material']]['pbrMetallicRoughness']['baseColorTexture']['index']
    image=doc['images'][doc['textures'][tex]['source']]
    view=doc['bufferViews'][image['bufferView']]
    start=view.get('byteOffset',0)
    part.baked_texture=(matname,image['mimeType'],data[start:start+view['byteLength']])
    print(kind,len(part.f),'triangles, original UVs and baked texture')

def xyz(v):return (v[0],v[2],-v[1])
def linear(c):return ((c+.055)/1.055)**2.4 if c>.04045 else c/12.92
def surface_png(style):
    # Periodic low-frequency grain, dye variation and stone clouds survive minification.
    size=256;raw=bytearray()
    for j in range(size):
        raw.append(0);v=j*2*math.pi/size
        for i in range(size):
            u=i*2*math.pi/size
            if style=='wood':
                phase=7*v+.85*math.sin(u+math.sin(v))+.35*math.cos(2*u-v)
                shade=228+12*math.sin(phase)+5*math.cos(phase*3+math.sin(u))
            elif style=='velvet':
                shade=240+4*math.sin(u*2+math.cos(v))+3*math.cos(v*4-u)+2*math.sin(13*u+14*v)
            else:
                shade=228+8*math.sin(2*u+math.sin(v))+6*math.cos(3*v+math.sin(2*u))+3*math.sin(7*v+8*u)
            if style=='wood':
                shade+=4*math.sin(phase*7+2*math.cos(3*u))+2*math.cos(33*v+math.sin(u))
            elif style=='velvet':shade+=2.5*math.sin(63*u)*math.cos(61*v)
            else:shade+=2.8*math.sin(23*u+5*math.sin(7*v))+1.6*math.cos(61*v+5*u)
            c=max(0,min(255,round(shade)));raw.extend((c,c,c))
    def chunk(tag,b):return struct.pack('>I',len(b))+tag+b+struct.pack('>I',zlib.crc32(tag+b))
    return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',size,size,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b'')
def write_map(path,parts,instances,materials,extras,lights,include_events=True):
    data=bytearray();views=[];acc=[];meshes=[];nodes=[];mt=[]
    def buf(rows,fmt,kind,num,target):
        rows=list(rows)
        while len(data)%4:data.append(0)
        off=len(data);pack=struct.Struct('<'+fmt).pack
        for r in rows:data.extend(pack(*r))
        v=len(views);views.append(dict(buffer=0,byteOffset=off,byteLength=len(data)-off,target=target))
        a=dict(bufferView=v,componentType=num,count=len(rows),type=kind)
        if target is None:
            views[-1].pop('target')
            if kind=='SCALAR':
                a['min']=[min(r[0] for r in rows)];a['max']=[max(r[0] for r in rows)]
        if kind=='VEC3':
            a['min']=[min(t[k] for t in rows) for k in range(3)];a['max']=[max(t[k] for t in rows) for k in range(3)]
        acc.append(a);return len(acc)-1
    images=[];textures=[]
    for style in ['wood','velvet','stone']:
        while len(data)%4:data.append(0)
        pic=surface_png(style);views.append(dict(buffer=0,byteOffset=len(data),byteLength=len(pic)));data.extend(pic)
        images.append(dict(name=style,bufferView=len(views)-1,mimeType='image/png'));textures.append(dict(source=len(images)-1,sampler=0))
    painted={}
    for part in parts:
        if not hasattr(part,'baked_texture'):continue
        name,mime,blob=part.baked_texture
        while len(data)%4:data.append(0)
        view=len(views);views.append(dict(buffer=0,byteOffset=len(data),byteLength=len(blob)))
        data.extend(blob);painted[name]=len(textures)
        textures.append(dict(source=len(images),sampler=0));images.append(dict(name=name,bufferView=view,mimeType=mime))
    for name,(h,metal,glow) in materials.items():
        rgb=[linear(int(h[k:k+2],16)/255) for k in [0,2,4]]
        mat=dict(name=name,pbrMetallicRoughness=dict(baseColorFactor=rgb+[1],metallicFactor=metal,roughnessFactor=.36 if metal>=.30 else .56 if name=='Tripo painted express' else .48 if name.startswith("Tripo") else .88 if name in ("Wine","Cranberry") or name.startswith("Tile") else .70),doubleSided=True)
        family=0 if name in ('Oak','OakLight','Chestnut','Walnut') else 1 if name in ('Wine','Cranberry') else 2 if name.startswith('Tile') else None
        family=painted.get(name,family)
        if family is not None:mat['pbrMetallicRoughness']['baseColorTexture']={'index':family}
        if name in ('Sky cirrus','Sky aurora'):mat['alphaMode']='BLEND'
        if name in ('Midwinter sky','Lunar surface','Fire radiance','Wick radiance','Sky cirrus','Sky aurora'):mat['extensions']={'KHR_materials_unlit':{}}
        if name=='Stemware':
            mat['alphaMode']='BLEND';mat['pbrMetallicRoughness']['baseColorFactor'][3]=.24
        if name=='WindowGlass':
            mat['alphaMode']='BLEND';mat['pbrMetallicRoughness']['baseColorFactor'][3]=.055
        if glow:
            mat['emissiveFactor']=rgb;mat['extensions']={'KHR_materials_emissive_strength':{'emissiveStrength':glow}}
        mt.append(mat)
    for part in parts:
        vs=[];ns=[];uv=[];ix=defaultdict(list);lookup={};sm=getattr(part,'smooth',False);sums=defaultdict(Vector)
        if sm:
            for f in part.f:
                a,b,c=(Vector(part.v[k]) for k in f[:3]);n=(b-a).cross(c-a)
                for k in f:sums[k]=sums[k]+n
        for f,mi in zip(part.f,part.mi):
            a,b,c=(Vector(part.v[k]) for k in f[:3]);normal=(b-a).cross(c-a).normalized()
            if normal.length<.5:continue
            fan=[]
            for k in f:
                n=sums[k].normalized() if sm else normal
                axis=max(range(3),key=lambda c:abs(normal[c]))
                if hasattr(part,'source_normals'):n=part.source_normals[k]
                key=k if hasattr(part,'source_uv') else (k,tuple(round(v,4) for v in n),axis)
                if key not in lookup:
                    lookup[key]=len(vs);vs.append(xyz(part.v[k]));ns.append(xyz(n))
                    x,y,z=part.v[k];uv.append(part.source_uv[k] if hasattr(part,'source_uv') else ((y if axis==0 else x)*.71,(y if axis==2 else z)*.71))
                fan.append(lookup[key])
            for j in range(1,len(f)-1):ix[mi].extend([fan[0],fan[j],fan[j+1]])
        pos=buf(vs,'fff','VEC3',5126,34962);norm=buf(ns,'fff','VEC3',5126,34962)
        tex=buf(uv,'ff','VEC2',5126,34962);prim=[]
        for m,indices in ix.items():
            comp=5123 if len(vs)<65536 else 5125
            ind=buf(((i,) for i in indices),'H' if comp==5123 else 'I','SCALAR',comp,34963)
            prim.append(dict(attributes={'POSITION':pos,'NORMAL':norm,'TEXCOORD_0':tex},indices=ind,material=list(materials).index(part.mats[m])))
        meshes.append(dict(name=part.name,primitives=prim))
    byname={p.name:i for i,p in enumerate(parts)}
    for name,mesh,pos,angle in instances:nodes.append(dict(name=name,mesh=byname[mesh],translation=xyz(pos),rotation=[0,math.sin(angle/2),0,math.cos(angle/2)]))
    punctual=[]
    for name,pos,col,r,power in lights:
        i=len(punctual);punctual.append(dict(name=name,type='point',color=col,intensity=power*.65,range=r))
        node=dict(name=name,translation=xyz(pos),extensions={'KHR_lights_punctual':{'light':i}})
        if name.startswith('Show |'):
            punctual[-1].update(type='spot',spot=dict(innerConeAngle=.34,outerConeAngle=.63),range=6)
            node['rotation']=[-math.sqrt(.5),0,0,math.sqrt(.5)]
        if name.startswith('Moon shaft '):
            from night_sky import MOON_BEARING, MOON_ELEVATION
            # Rotate glTF's local -Z onto the incoming lunar ray.
            dx=-math.cos(MOON_BEARING)*math.cos(MOON_ELEVATION)
            dy=-math.sin(MOON_ELEVATION)
            dz=math.sin(MOON_BEARING)*math.cos(MOON_ELEVATION)
            w=math.sqrt((1-dz)/2)
            node['rotation']=[dy/(2*w),-dx/(2*w),0,w]
            punctual[-1].update(type='spot',spot=dict(innerConeAngle=math.radians(16),outerConeAngle=math.radians(33)))
        nodes.append(node)
    from event_clips import add_event_clips
    animations=add_event_clips(nodes,buf) if include_events else []
    while len(data)%4:data.append(0)
    doc=dict(animations=animations,asset=dict(version='2.0',generator='WinterEventREPO'),scene=0,scenes=[dict(name='Starlight Cabaret',nodes=list(range(len(nodes))),extras=extras)],nodes=nodes,meshes=meshes,materials=mt,accessors=acc,bufferViews=views,buffers=[dict(byteLength=len(data))],extensionsUsed=['KHR_lights_punctual','KHR_materials_emissive_strength','KHR_materials_unlit'],extensions={'KHR_lights_punctual':dict(lights=punctual)})
    doc.update(images=images,textures=textures,samplers=[dict(wrapS=10497,wrapT=10497,magFilter=9729,minFilter=9987)])
    js=json.dumps(doc,separators=(',',':')).encode()
    js+=b' '*(-len(js)%4)
    Path(path).write_bytes(b'glTF'+struct.pack('<III4s',2,28+len(js)+len(data),len(js),b'JSON')+js+struct.pack('<I4s',len(data),b'BIN\0')+data)
