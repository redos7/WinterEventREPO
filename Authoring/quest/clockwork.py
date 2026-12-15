"""Blender 5.2. Turned-wood maquette, with UV swatches from the concept.
All measurements and texture coordinates are in 420ths of the reference height.
Run in Blender background mode before prepare_keeper.py.
"""
from math import sin,cos,pi,radians
from pathlib import Path
import bpy
from mathutils import Vector,Quaternion

folder=Path(__file__).resolve().parent/'sources'
bpy.ops.wm.read_factory_settings(use_empty=True)
verts,faces,groups,uvs=[],[],{},[]
def metres(v):
    return (Vector(v)+Vector((0,8.3,-2)))*(.73/398)
swatches={
 'teal': (190,190,12,28), 'navy': (226,268,10,19), 'edge':(226,159,8,20),
 'gold': (214,181,3,3), 'red': (196,108,6,3), 'ebony':(174,348,10,12),
 'sole':(169,403,12,1.6),'cheek':(190,75,4,4),'black':(196,57,2,2),
 'skin':(211,90,11,4), 'hand': (93,214,9,11),'lip':(212,84,4,1),
 'walnut': (200,78,4,1.4),'hair':(181,48,2,6),'nose':(211,68,4,4),
 'white':(195,54,1,.7)
}
def vertex(p,bone,col,u,v):
    i=len(verts)
    verts.append(metres((p[0],p[1],406-p[2])))
    groups.setdefault(bone,[]).append(i)
    x,y,w,h=swatches[col]
    uvs.append(((x+u*w)/420,1-(y+v*h)/420))
    return i
def lathe(bone,col,at,profile,n=16,depth=1,roll=0):
    off=len(verts)
    rot=Quaternion((0,1,0),radians(roll))
    span=profile[-1][0]-profile[0][0]
    for j,part in enumerate(profile):
        z,r=part[:2]
        for i in range(n):
            a=2*pi*i/n
            p=Vector(at)+rot@Vector((r*cos(a),r*depth*sin(a)+(part[2] if len(part)>2 else 0),z))
            vertex(p,bone,col,cos(a),2*(z-profile[0][0])/span-1)
            if j:
                index=off+j*n+i
                nxt=off+j*n+(i+1)%n
                faces.append((index-n,nxt-n,nxt,index))
    faces.append(tuple(off+i for i in range(n-1,-1,-1)))
    faces.append(tuple(off+(len(profile)-1)*n+i for i in range(n)))
def orb(bone,col,at,w,d,h,roll=0,n=12):
    lathe(bone,col,at,[(h*sin(a),w*cos(a)) for a in (-1.53,-1.1,-.55,0,.55,1.1,1.53)],n,d/w,roll)
def rod(bone,col,x,y,z,r,h,roll=0,depth=1):
    lathe(bone,col,(x,y,z),[(-h*.5,r*.92),(-h*.41,r),(h*.41,r),(h*.5,r*.92)],12,depth,roll)
def badge(bone,col,coords,y):
    side=len(coords)
    off=len(verts)
    for k in range(2):
        for i,(x,z) in enumerate(coords):vertex((x,y+k*1.9,z),bone,col,cos(2*pi*i/side),sin(2*pi*i/side))
    faces.append(tuple(off+i for i in range(side)))
    faces.append(tuple(off+i+side for i in range(side-1,-1,-1)))
    for i in range(side):
        a=off+i;b=off+(i+1)%side
        faces.append((a,b,b+side,a+side))

head='Crown'
torso='Spring'
for s in [-1,1]:
    x=31*s
    lathe('Base','ebony',(x,0,0),[(400,19,-8),(397,23,-10),(390,23,-10),(381,21,-8),(374,18,-3),(367,16),(332,19),(325,20)],16,1.36)
    rod('Base','sole',x,-10,401,23,6,depth=1.46)
    orb('Base','ebony',(x,-22,388),23,23,14)
    lathe('Base','navy',(s*27,0,0),[(328,19),(300,20),(238,23),(216,21)],16,1.13)
    rod('Base','gold',s*28.5,0,325,20,5,depth=1.16)
    arm='Right' if s>0 else 'Left'
    lathe(arm,'teal',(s*45,0,137),[(-18,6),(-11,16),(1,19),(20,18),(70,16),(78,17),(84,16)],14,1,s*19)
    rod(arm,'gold',s*69,0,207,17.4,6,s*19)
    orb(arm,'hand',(s*77,-1,230),16,16,19,s*22)
    orb(arm,'hand',(s*72,-12,226),7,8,11,s*16)
lathe(torso,'teal',(0,0,0),[(232,51),(221,50),(186,42),(134,46),(120,44),(110,28),(104,21)],24,.695)
rod(torso,'gold',0,0,232,51.5,4,depth=.70)
rod(torso,'red',0,0,107,29,17,depth=.89)
rod(torso,'gold',0,0,114,29,3,depth=.91)
for z,y in [(156,-31),(181,-30),(207,-33)]:
    orb(torso,'gold',(4,y,z),5.5,4.5,5.5)
for s in [-1,1]:
    badge(torso,'gold',[(s*2,113),(s*15,127),(s*33,114),(s*25,104)],-30)
    badge(torso,'red',[(s*5,113),(s*15,124),(s*30,114),(s*24,106)],-32)
    rod(torso,'gold',s*16,-32,135,1.7,29,-s*54)
rod(torso,'gold',-6,-32,187,1.5,81)
orb(head,'hair',(0,3,62),38,34,41,n=20)
lathe(head,'skin',(0,-5,0),[(103,12),(99,23),(93,29),(84,33),(72,35),(45,34),(31,30)],24,.89)
for s in [-1,1]:
    orb(head,'hand',(s*36,-3,68),8,6,10)
    orb(head,'hair',(s*33,-8,47),4,9,14,s*8)
    orb(head,'cheek',(s*23,-28,73),7,2,5)
    orb(head,'black',(s*15,-33.5,58),5,4,5.6)
    orb(head,'white',(s*15-1.3,-37,56),1.4,1.3,1.4,n=8)
    orb(head,'walnut',(s*15,-33.8,47),7.3,2.6,2.2,-s*11)
    orb(head,'walnut',(s*9,-36,78),11,4.1,4.7,-s*13)
    orb(head,'walnut',(s*18,-35,77),2.1,2.2,4.7,s*31)
orb(head,'lip',(0,-32.2,85),6,1.8,1.7)
orb(head,'nose',(0,-37,68),7.2,7,7)
lathe(head,'teal',(0,0,0),[(34,35),(26,36),(14,41),(10,40),(7,35),(6,6)],24,.90)
rod(head,'red',0,0,26,37.6,8,depth=.93)
rod(head,'gold',0,0,21,38,2,depth=.93)
orb(head,'ebony',(0,-27,34),33,21,3,n=18)
orb(head,'teal',(0,-28,32),32,22,3,n=18)
badge(head,'gold',[(sin(a)*r,19-cos(a)*r) for a,r in [(i*pi/5,11 if i%2==0 else 5.5) for i in range(10)]],-38)
# Convert the descending lathe axis to Blender Z, then orient every closed part.
m=bpy.data.meshes.new('Turned walnut')
m.from_pydata(verts,[],faces)
m.update()
body=bpy.data.objects.new('Stationmaster',m)
bpy.context.collection.objects.link(body)
bpy.context.view_layer.objects.active=body
body.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.object.mode_set(mode='OBJECT')
for poly in m.polygons:poly.use_smooth=len(poly.vertices)==4
uv=m.uv_layers.new()
for loop in m.loops:uv.data[loop.index].uv=uvs[loop.vertex_index]
for name,indices in groups.items():body.vertex_groups.new(name=name).add(indices,1,'REPLACE')
mat=bpy.data.materials.new('Enamel')
mat.use_nodes=True
tex=mat.node_tree.nodes.new('ShaderNodeTexImage')
tex.image=bpy.data.images.load(str(folder/'Keeper.png'))
bsdf=mat.node_tree.nodes.get('Principled BSDF')
mat.node_tree.links.new(tex.outputs[0],bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value=.74
m.materials.append(mat)
arm=bpy.data.armatures.new('Escapement')
rig=bpy.data.objects.new('Escapement',arm)
bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig
rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
for name,centre,parent in [('Base',(0,0,0),None),(torso,(0,0,178),'Base'),(head,(0,0,303),torso),('Left',(-45,0,269),torso),('Right',(45,0,269),torso)]:
    bone=arm.edit_bones.new(name)
    bone.head=metres(centre)
    bone.tail=metres(Vector(centre)+Vector((0,0,24)))
    if parent:bone.parent=arm.edit_bones[parent]
bpy.ops.object.mode_set(mode='OBJECT')
body.modifiers.new('Clock movement','ARMATURE').object=rig
body.parent=rig
bpy.context.scene.render.fps=24
bpy.context.scene.frame_start=1
bpy.context.scene.frame_end=97
for t in range(0,97,3):
    a=t*pi/48
    for name,xyz in [(torso,(0,0,.029*sin(a))), (head,(.04*cos(2*a),0,.18*sin(a-.29))),
                     ('Right',(.08*cos(a),.033*sin(2*a),0)), ('Left',(-.08*cos(a),-.033*sin(2*a),0))]:
        bone=rig.pose.bones[name]
        bone.rotation_quaternion=arm.bones[name].matrix_local.to_quaternion().inverted() @ Quaternion((0,0,1),xyz[2]) @ Quaternion((0,1,0),xyz[1]) @ Quaternion((1,0,0),xyz[0]) @ arm.bones[name].matrix_local.to_quaternion()
        bone.keyframe_insert('rotation_quaternion',frame=t+1)
rig.animation_data.action.name='Stationmaster idle'
bpy.ops.export_scene.gltf(filepath=str(folder/'Clockwork.glb'),export_format='GLB',export_animations=True,export_skins=True)
