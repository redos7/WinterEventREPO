"""Re-export the display geometry with Blender, then run:

    python3 Authoring/shop220/stall_finishes.py ShopDisplay

The second step restores the material response for the runtime GLB.
"""
import bpy, pathlib
root=pathlib.Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(root/'Authoring/shop220/display.glb'))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=meshes[0]
bpy.ops.object.join();o=bpy.context.object;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bpy.ops.export_scene.gltf(filepath=str(root/'Mod/StageProps/ShopDisplay.glb'),export_format='GLB',use_selection=True,export_image_format='JPEG',export_jpeg_quality=90)
