"""The guard and the Mouse King from Tripo's models, jointed. Used by cast.py (pictures) and the export to Mod/Prison/*.bin.

Joints are in the model's own units: 1 high, feet at z = -0.5, facing -y.
"""
import bmesh, bpy, math, pathlib
from mathutils import Matrix, Vector

SRC = pathlib.Path(__file__).resolve().parent / 'sources'
GUARD_HEIGHT, MOUSE_HEIGHT = 2.35, .66
ELBOW = Vector((.198, 0, .003)); ARM = Vector((.514, 0, -.858))
GUARD = dict(root=(None, (0, 0, -.5)), spine=('root', (0, 0, -.13)), head=('spine', (0, 0, .155)), jaw=('head', (0, .03, .20)),
             armL=('spine', (.130, 0, .112)), foreL=('armL', tuple(ELBOW)), armR=('spine', (-.130, 0, .112)), foreR=('armR', (-ELBOW.x, 0, ELBOW.z)),
             legL=('root', (.063, 0, -.13)), legR=('root', (-.063, 0, -.13)))
MOUSE = dict(hips=(None, (-.053, -.03, -.30), (-.053, -.03, -.16)), spine=('hips', (-.053, -.03, -.16), (-.053, -.04, .06)), head=('spine', (-.053, -.05, .07), (-.053, -.06, .36)),
             earR=('head', (-.17, -.03, .30), (-.29, -.03, .37)), earL=('head', (.065, -.03, .30), (.19, -.03, .37)),
             armR=('spine', (-.165, -.05, -.02), (-.235, -.075, -.063)), foreR=('armR', (-.235, -.075, -.063), (-.30, -.10, -.11)),
             armL=('spine', (.06, -.05, -.02), (.13, -.075, -.063)), foreL=('armL', (.13, -.075, -.063), (.195, -.10, -.11)),
             legR=('hips', (-.153, -.04, -.31), (-.165, -.06, -.47)), legL=('hips', (.049, -.04, -.31), (.062, -.06, -.47)),
             tail1=('hips', (-.02, .06, -.235), (.09, .16, -.285)), tail2=('tail1', (.09, .16, -.285), (.225, .225, -.318)),
             tail3=('tail2', (.225, .225, -.318), (.318, .26, -.22)), tail4=('tail3', (.318, .26, -.22), (.333, .27, -.125)))


def _import(name):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=str(SRC / (name + '.glb'))); new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == 'MESH'); m = ob.matrix_world.copy(); ob.parent = None; ob.data.transform(m); ob.matrix_world = Matrix()
    for o in new:
        if o is not ob: bpy.data.objects.remove(o, do_unlink=True)
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); return ob, bm


def _islands(bm):
    seen, out = set(), []
    for f in bm.faces:
        if f in seen: continue
        todo, group = [f], []; seen.add(f)
        while todo:
            g = todo.pop(); group.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h not in seen: seen.add(h); todo.append(h)
        out.append(group)
    return out


def _cut(bm, faces, at, normal):
    geom = list({v for f in faces for v in f.verts} | {e for f in faces for e in f.edges}) + list(faces)
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=at, plane_no=normal, dist=1e-6)


def _guard_bone(faces):
    c = [v.co for f in faces for v in f.verts]; lo = [min(p[i] for p in c) for i in range(3)]; hi = [max(p[i] for p in c) for i in range(3)]; side = 'L' if lo[0] + hi[0] > 0 else 'R'
    if hi[2] < -.11 and (hi[0] < -.01 or lo[0] > .01) and hi[2] - lo[2] > .075 and hi[0] - lo[0] > .05: return 'leg' + side
    if min(abs(lo[0]), abs(hi[0])) > .085 and hi[2] > 0 and lo[2] < .1 and lo[0] * hi[0] > 0: return 'arm' + side
    if lo[2] > .17 and hi[2] < .2: return 'jaw'
    return 'head' if hi[2] > .22 else 'spine'


def guard(lever=True):
    """-> {bone: Empty}; each bone holds its rigid part. The root is 1:1 in metres with the feet at its origin."""
    ob, bm = _import('Guard'); tag = bm.faces.layers.int.new('bone'); names = list(GUARD)
    for group in _islands(bm):
        co = [v.co for f in group for v in f.verts]
        if len(group) > 1500 and max(abs(p.x) for p in co) > .25:
            s = 1 if co[0].x > 0 else -1; _cut(bm, group, (s * ELBOW.x, 0, ELBOW.z), (s * ARM.x, 0, ARM.z))
        elif len(group) > 1500:  # the head: its beard and chin come off with the jaw
            for at, n in (((.0595, 0, 0), (1, 0, 0)), ((-.0595, 0, 0), (1, 0, 0)), ((0, 0, .1785), (0, 0, 1)), ((0, -.045, 0), (0, 1, 0))):
                _cut(bm, [f for f in bm.faces if .09 < f.calc_center_median().z < .24 and f.calc_center_median().y < 0 and abs(f.calc_center_median().x) < .13 and f in set(next(g for g in _islands(bm) if len(g) > 1500 and max(v.co.z for h in g for v in h.verts) > .3))], at, n)
    for group in _islands(bm):
        bone = _guard_bone(group)
        for f in group:
            c = f.calc_center_median(); b = bone
            if len(group) > 1500 and bone == 'head' and c.z < .1785 and abs(c.x) < .0595 and c.y < -.045: b = 'jaw'
            if len(group) > 1500 and bone.startswith('arm') and (Vector((abs(c.x), 0, c.z)) - ELBOW).dot(ARM) > 0: b = 'fore' + bone[-1]
            f[tag] = names.index(b)
    dark = bpy.data.materials.new('GuardInside'); dark.use_nodes = True; dark.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.03, .012, .01, 1)
    out = {}
    for i, name in enumerate(names):
        parent, at = GUARD[name]; e = out[name] = bpy.data.objects.new('Guard.' + name, None); bpy.context.scene.collection.objects.link(e)
        if parent: e.parent = out[parent]; e.location = Vector(at) - Vector(GUARD[parent][1])
        part = bm.copy(); layer = part.faces.layers.int['bone']
        bmesh.ops.delete(part, geom=[f for f in part.faces if f[layer] != i], context='FACES')
        if part.faces:
            made = bmesh.ops.holes_fill(part, edges=[x for x in part.edges if x.is_boundary], sides=0)['faces']
            for f in made: f.material_index = 1
            me = bpy.data.meshes.new('Guard.' + name); part.transform(Matrix.Translation(-Vector(at))); part.to_mesh(me)
            for m in list(ob.data.materials) + [dark]: me.materials.append(m)
            me.shade_smooth(); me.set_sharp_from_angle(angle=.7); o = bpy.data.objects.new('GuardPart.' + name, me); bpy.context.scene.collection.objects.link(o); o.parent = e
        part.free()
    bm.free(); bpy.data.objects.remove(ob, do_unlink=True); out['root'].scale = (GUARD_HEIGHT,) * 3
    return out


def mouse():
    """-> armature object, skinned; feet at its origin, in metres."""
    ob, bm = _import('MouseKing'); bm.to_mesh(ob.data); bm.free(); ob.data.shade_smooth(); ob.name = 'Mouse'
    arm = bpy.data.objects.new('MouseRig', bpy.data.armatures.new('MouseRig')); bpy.context.scene.collection.objects.link(arm)
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = arm; arm.select_set(True); bpy.ops.object.mode_set(mode='EDIT')
    for name, (parent, a, b) in MOUSE.items():
        e = arm.data.edit_bones.new(name); e.head, e.tail = a, b
        if parent: e.parent = arm.data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT'); ob.select_set(True); bpy.context.view_layer.objects.active = arm; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    bare = sum(1 for v in ob.data.vertices if sum(g.weight for g in v.groups) < .5)
    print('MOUSE vertices without weights:', bare, 'of', len(ob.data.vertices))
    base = bpy.data.objects.new('MouseRoot', None); bpy.context.scene.collection.objects.link(base); arm.parent = base; arm.location = (.053, .03, .5); base.scale = (MOUSE_HEIGHT,) * 3
    return base, arm, ob


def turn(arm, bone, axis, degrees):
    """Turn a pose bone about an axis of the model (not its own) through its head."""
    b = arm.pose.bones[bone]; h = b.matrix.translation.copy()
    b.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(degrees), 4, Vector(axis)) @ Matrix.Translation(-h) @ b.matrix; bpy.context.view_layer.update()
