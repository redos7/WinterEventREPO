"""Noël Express bodywork, articulated narrow-gauge chassis and coach lanterns."""
from math import sin,cos,pi
from meshio_cabaret import accessor, read_glb


def locomotive(k, x, cy, z0):
    """Import the fitted assembly once, keeping the eight drivers on their own pivots."""
    doc, data = read_glb(k.ROOT/'Authoring/train/Noel-Express.glb')
    k.paint('Tripo painted express','ffffff',.10)
    loaded = {}
    for node in doc['nodes']:
        name = node['name']
        if name.startswith('Express reverser '):
            continue  # The yard builds the working lever.
        index = node['mesh']
        if index not in loaded:
            mesh = doc['meshes'][index]
            part = k.Part(mesh['name'])
            attrs = mesh['primitives'][0]['attributes']
            def vectors(key):
                return [(u,-w,v) for u,v,w in accessor(doc,data,attrs[key])]
            part.v = vectors('POSITION')
            part.source_normals = vectors('NORMAL')
            part.source_uv = accessor(doc,data,attrs['TEXCOORD_0'])
            for slot,pr in enumerate(mesh['primitives']):
                assert pr['attributes'] == attrs
                mat = doc['materials'][pr['material']]
                part.mats.append(mat['name'])
                ids = [j for j, in accessor(doc,data,pr['indices'])]
                part.f.extend(zip(ids[::3],ids[1::3],ids[2::3]))
                part.mi.extend([slot]*(len(ids)//3))
                if mat['name']=='Tripo painted express':
                    tex = mat['pbrMetallicRoughness']['baseColorTexture']['index']
                    img = doc['images'][doc['textures'][tex]['source']]
                    view = doc['bufferViews'][img['bufferView']]
                    start = view.get('byteOffset',0)
                    part.baked_texture = (mat['name'],img['mimeType'],data[start:start+view['byteLength']])
            loaded[index] = k.prototype(part)
        dx,dy,dz = node['translation']
        # The standalone rods are shown on the crank pins. Unity adds the crank offset each frame.
        if name.startswith('Express side rod '):
            dz = 0
        k.instances.append((name,loaded[index],(x+dx,cy-dz,z0+dy),0))
    k.light('Express headlamp',(x,cy-2.235,2.242),148,(1,.77,.45),.22,10)


def coach_wheel(k):
    p=k.Part('Coach spoked wheel')
    radii=[(.349,-.070),(.397,-.078),(.441,-.058),(.441,.058),(.397,.078),(.349,.070)]
    for j,(r,x) in enumerate(radii):
        rr,xx=radii[(j+1)%len(radii)]
        for i in range(24):
            a,b=2*pi*i/24,2*pi*(i+1)/24
            p.shape([(ax,rad*cos(t),rad*sin(t)) for ax,rad,t in [(x,r,a),(xx,rr,a),(xx,rr,b),(x,r,b)]],[(0,1,2,3)],'Iron' if j in (1,2,3) else 'Ruby')
    for i in range(12):
        a=i*pi/6
        k.beam(p,(0,.09*cos(a),.09*sin(a)),(0,.361*cos(a),.361*sin(a)),.031,'Ruby',7,.021)
    k.beam(p,(-.103,0,0),(.103,0,0),.113,'Brass',12)
    for side in (-1,1):
        k.beam(p,(side*.050,.201,0),(side*.096,.201,0),.043,'Bronze',10)
    p.v=[tuple(c*.34/.441 for c in v) for v in p.v]
    return k.prototype(p)

def build(k,x):
    z0=.174;cy=-22.40;coach=-17.10
    locomotive(k,x,cy,z0)
    # Passenger deck, opposing padded benches and open entrances share the physics dimensions.
    p=k.Part('Excursion carriage')
    k.block(p,(0,0,.75),(1.72,4.48,.18),'Cranberry',bevel=.045)
    for j in range(17):
        k.block(p,(0,(j-8)*.255,.856),(1.61,.248,.035),'OakLight' if j%3 else 'Oak',bevel=.006)
    for side in (-1,1):
        k.block(p,(side*.49,0,.655),(.14,4.15,.16),'Iron',bevel=.025)
        for end in (-1,1):
            k.block(p,(side*.59,end*1.06,1.03),(.44,1.70,.30),'Oak',bevel=.035)
            k.block(p,(side*.59,end*1.06,1.205),(.46,1.72,.10),'Wine',bevel=.04)
            k.block(p,(side*.80,end*1.06,1.39),(.10,1.72,.43),'Emerald',bevel=.045)
            k.block(p,(side*.80,end*1.06,1.605),(.115,1.73,.034),'Brass',bevel=.012)
        k.block(p,(side*.94,0,.55),(.25,.60,.09),'OakLight',bevel=.016)
    for y in (-1.52,1.52):
        k.beam(p,(-.66,y,.34),(.66,y,.34),.058,'Iron',12)
    for y in (-2.14,2.14):
        k.block(p,(0,y,1.08),(1.67,.095,.42),'Cranberry',bevel=.025)
        k.block(p,(0,y,1.30),(1.69,.11,.035),'Brass',bevel=.012)
        k.beam(p,(0,y,.60),(0,y*1.16,.60),.085,'Bronze',10)
    k.prototype(p);k.instances.append((p.name,p.name,(x,coach,z0),0))
    rim=coach_wheel(k)
    for i in range(4):
        k.instances.append((f'Coach wheel {i}',rim,(x+(-.59 if i%2==0 else .59),coach+(-1.52 if i<2 else 1.52),.171+.34),0))
    p=k.Part('Express coach fairy lights')
    for side in (-1,1):
        xx=side*.85
        pts=[(xx,-2.04+j*.17,1.31-.13*sin(pi*j/12)**2) for j in range(25)]
        k.curve(p,pts,.017,'Fir',6)
        for j,(xx,y,z) in enumerate(pts):
            if j%2==0:k.jewel(p,(xx,y,z-.039),.042,('Filament pearl','Filament rose','Filament honey')[(j//2)%3],n=7)
        for end in (-1.98,1.98):
            k.beam(p,(xx,end,1.13),(xx,end,1.52),.031,'Bronze',6)
            k.jewel(p,(xx,end,1.59),.095,'AmberGlass',(.73,.73,1.2),8)
            k.lathe(p,(xx,end,1.67),[(0,.089),(.044,.06),(.064,.015)],'Brass',8)
    k.prototype(p);k.instances.append((p.name,p.name,(x,coach,z0),0))
    k.light('Express carriage lantern',(x,coach,1.98),45,(1,.58,.27),.2,3.0)
