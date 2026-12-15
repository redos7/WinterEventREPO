"""Bake a four-second clockwork idle on the original Tripo biped in Blender 5.2."""
from math import cos, pi, sin
from pathlib import Path

import bpy
from mathutils import Quaternion

folder = Path(__file__).resolve().parent / 'sources'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(folder / 'StationmasterRig.glb'))
scene = bpy.context.scene
rig, = [obj for obj in scene.objects if obj.type == 'ARMATURE']
model, = [obj for obj in scene.objects if obj.type == 'MESH' and obj.find_armature() == rig]
assert model.parent == rig
# This export faces +X. Align it with the board's -Y front before posing.
rig.rotation_mode = 'QUATERNION'
rig.rotation_quaternion = Quaternion((0, 0, 1), -pi/2) @ rig.rotation_quaternion
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True)
model.select_set(True)
model.name = 'Stationmaster'
model.data.materials[0].name = 'Painted walnut'
scene.render.fps = 24
scene.frame_start, scene.frame_end = 0, 96


def turn(name, pitch=0., roll=0., yaw=0.):
    # Local axes vary between a shoulder, a neck and a spine joint. Express
    # the turns in the character's rest space to keep the swing symmetric.
    bone = rig.pose.bones[name]
    axes = (rig.matrix_world @ bone.bone.matrix_local).to_quaternion()
    rot = Quaternion((0, 0, 1), yaw) @ Quaternion((0, 1, 0), roll) @ Quaternion((1, 0, 0), pitch)
    bone.rotation_mode = 'QUATERNION'
    bone.rotation_quaternion = axes.inverted() @ rot @ axes
    bone.keyframe_insert('rotation_quaternion', frame=t)


for t in range(0, 97, 3):
    phase = pi * t / 48
    # Two gentle nods behind a slower sweep of the clock. The lower body
    # stays in its bind pose so both boots stay on the brass plinth.
    turn('Spine', pitch=.009*cos(2*phase), yaw=.029*sin(phase))
    turn('Head', pitch=.044*cos(2*phase), roll=.016*sin(phase), yaw=.18*sin(phase-.29))
    for side, sign in [('Left', 1), ('Right', -1)]:
        turn(side+'_UpperArm', pitch=sign*.088*cos(phase), roll=sign*(.46+.024*sin(2*phase)))
        turn(side+'_LowerArm', pitch=-.16+.025*cos(2*phase+.45))

rig.animation_data.action.name = 'Stationmaster idle'
bpy.ops.export_scene.gltf(filepath=str(folder / 'Stationmaster.glb'), export_format='GLB',
                          use_selection=True, export_animations=True, export_skins=True, export_image_format='AUTO')
