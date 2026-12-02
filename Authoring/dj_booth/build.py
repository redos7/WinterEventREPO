"""DJ booth from the generated model: drop the floating sign, set real-world size, add a plinth, export for StagePropModels.
blender -b --python build.py -- SOURCE.glb OUT.glb PREVIEW_DIR"""
import bpy,sys,math
from mathutils import Vector
src,out,prev=sys.argv[sys.argv.index('--')+1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes=[o for o in bpy.data.objects if o.type=='MESH']
bpy.ops.object.select_all(action='DESELECT')
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=meshes[0]
if len(meshes)>1:bpy.ops.object.join()
ob=bpy.context.view_layer.objects.active;ob.parent=None
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
for o in list(bpy.data.objects):
    if o!=ob:bpy.data.objects.remove(o,do_unlink=True)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.separate(type='LOOSE');bpy.ops.object.mode_set(mode='OBJECT')
kept=[];dropped=0
for o in [o for o in bpy.data.objects if o.type=='MESH']:
    zs=[v.co.z for v in o.data.vertices]
    # The sign floats above everything else (the lamps end at 0.226).
    if max(zs)>0.24:bpy.data.objects.remove(o,do_unlink=True);dropped+=1
    else:kept.append(o)
print('DROPPED',dropped,'KEPT',len(kept))
bpy.ops.object.select_all(action='DESELECT')
for o in kept:o.select_set(True)
bpy.context.view_layer.objects.active=kept[0];bpy.ops.object.join();ob=bpy.context.view_layer.objects.active
lo=Vector((min(v.co.x for v in ob.data.vertices),min(v.co.y for v in ob.data.vertices),min(v.co.z for v in ob.data.vertices)))
hi=Vector((max(v.co.x for v in ob.data.vertices),max(v.co.y for v in ob.data.vertices),max(v.co.z for v in ob.data.vertices)))
PLINTH=0.18;SXY=1.9;SZ=2.2
for v in ob.data.vertices:
    v.co.x=(v.co.x-(lo.x+hi.x)/2)*SXY;v.co.y=(v.co.y-(lo.y+hi.y)/2)*SXY;v.co.z=(v.co.z-lo.z)*SZ+PLINTH
w=(hi.x-lo.x)*SXY;d=(hi.y-lo.y)*SXY;h=(hi.z-lo.z)*SZ+PLINTH
print('SIZE',round(w,3),round(d,3),round(h,3))
ob.data.materials[0].name='Booth painted'
for node in ob.data.materials[0].node_tree.nodes:
    if node.type=='TEX_IMAGE' and node.image and max(node.image.size)>1024:node.image.scale(1024,1024)
def flat(name,rgb):
    m=bpy.data.materials.new(name);m.use_nodes=True;nt=m.node_tree;img=bpy.data.images.new(name+' colour',8,8);img.pixels=[c for _ in range(64) for c in (*rgb,1)]
    tex=nt.nodes.new('ShaderNodeTexImage');tex.image=img;nt.links.new(tex.outputs['Color'],nt.nodes['Principled BSDF'].inputs['Base Color']);nt.nodes['Principled BSDF'].inputs['Roughness'].default_value=.45;return m
def box(name,size,centre,mat,bevel=.012):
    bpy.ops.mesh.primitive_cube_add(size=1,location=centre);o=bpy.context.active_object;o.name=name;o.scale=size;bpy.ops.object.transform_apply(scale=True)
    b=o.modifiers.new('b','BEVEL');b.width=bevel;b.segments=2;bpy.ops.object.modifier_apply(modifier='b')
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project();bpy.ops.object.mode_set(mode='OBJECT')
    o.data.materials.append(mat);return o
walnut=flat('Booth walnut',(.085,.040,.022));gold=flat('Booth gold',(.78,.56,.20))
parts=[ob,box('plinth',(w+.10,d+.10,PLINTH),(0,0,PLINTH/2),walnut),box('band',(w+.13,d+.13,.028),(0,0,PLINTH-.05),gold,.008)]
bpy.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=ob;bpy.ops.object.join();ob=bpy.context.view_layer.objects.active;ob.name='DjBooth';ob.data.name='DjBooth'
bpy.ops.object.shade_smooth()
try:ob.data.use_auto_smooth=True
except Exception:pass
print('TRIS',sum(len(p.vertices)-2 for p in ob.data.polygons),'MATS',[m.name for m in ob.data.materials])
# previews: audience side (-Y), DJ side (+Y), top
scene=bpy.context.scene;scene.render.engine='BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE'
scene.render.resolution_x=900;scene.render.resolution_y=700
world=bpy.data.worlds.new('w');scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.05,.05,.07,1);world.node_tree.nodes['Background'].inputs[1].default_value=1.0
for i,(x,y,z) in enumerate([(2,-3,3),(-2.5,-2,2.5),(0,3,3.2)]):
    l=bpy.data.lights.new('l%d'%i,'POINT');l.energy=600;lo_=bpy.data.objects.new('l%d'%i,l);lo_.location=(x,y,z);scene.collection.objects.link(lo_)
cam=bpy.data.cameras.new('c');co=bpy.data.objects.new('c',cam);scene.collection.objects.link(co);scene.camera=co
def shot(name,pos,target=(0,0,.6)):
    co.location=pos;dv=Vector(target)-Vector(pos);co.rotation_euler=dv.to_track_quat('-Z','Y').to_euler();scene.render.filepath=prev+'/'+name+'.png';bpy.ops.render.render(write_still=True)
shot('audience',(1.6,-3.2,1.5));shot('dj-side',(-1.2,3.0,1.9));shot('top',(0,-.6,3.6),(0,0,.5))
for l in [o for o in bpy.data.objects if o.type in('LIGHT','CAMERA')]:bpy.data.objects.remove(l,do_unlink=True)
bpy.ops.object.select_all(action='DESELECT');ob.select_set(True)
bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',use_selection=True,export_yup=True,export_apply=True,export_image_format='JPEG',export_jpeg_quality=90,export_texcoords=True,export_normals=True,export_materials='EXPORT',export_cameras=False,export_lights=False)
print('EXPORTED',out)
