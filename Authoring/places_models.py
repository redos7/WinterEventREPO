"""Prepare the generated models of the places off the paths (2.25; Blender, headless). The same treatment as
Authoring/grounds_props.py (whose models stand about the grounds), for the Meshy models of the lodge and the wagon.

    Blender -b --python Authoring/places_models.py -- SOURCE_DIR

SOURCE_DIR holds the generated GLBs (snowman_tall.glb, bench_snowy.glb, ...); they are not kept in the
repository. Each becomes Mod/Grounds/NAME.glb: one mesh, one primitive, one 1024 px colour map,
standing on y = 0 over its own middle, no node transforms (the client reads the mesh alone).
"""
import bpy, json, hashlib, pathlib, sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
SOURCE = pathlib.Path(sys.argv[sys.argv.index('--') + 1])
OUT = ROOT / 'Mod/Grounds'
OUT.mkdir(exist_ok=True)
# name in the client: (generated model, height in metres, triangle budget)
MODELS = {
    'PlankTable': ('plank_table', 0.78, 2500), 'BrokenChair': ('broken_chair', 0.95, 2500), 'MailSacks': ('mail_sacks', 0.8, 4000),
    'BoxcarWreck': ('boxcar_wreck', 3.3, 9000),
}

for name, (source, height, budget) in MODELS.items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    path = SOURCE / (source + '.glb')
    bpy.ops.import_scene.gltf(filepath=str(path))
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    world = ob.matrix_world.copy()
    ob.parent = None
    ob.matrix_world = world
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in list(bpy.data.objects):
        if o != ob:
            bpy.data.objects.remove(o, do_unlink=True)
    before = len(ob.data.polygons)
    if before > budget:
        m = ob.modifiers.new('Budget', 'DECIMATE')
        m.ratio = budget / before
        bpy.ops.object.modifier_apply(modifier=m.name)
    xs = [v.co for v in ob.data.vertices]
    lo = [min(c[i] for c in xs) for i in range(3)]
    hi = [max(c[i] for c in xs) for i in range(3)]
    scale = height / (hi[2] - lo[2])
    for v in ob.data.vertices:
        v.co.x = (v.co.x - (lo[0] + hi[0]) / 2) * scale
        v.co.y = (v.co.y - (lo[1] + hi[1]) / 2) * scale
        v.co.z = (v.co.z - lo[2]) * scale
    ob.name = ob.data.name = name
    for slot in ob.material_slots:
        nt = slot.material.node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            # The client shows the colour map only.
            for socket in ('Normal', 'Roughness', 'Metallic'):
                for link in list(bsdf.inputs[socket].links):
                    nt.links.remove(link)
        slot.material.name = 'Painted ' + name
        for node in nt.nodes:
            if node.type == 'TEX_IMAGE' and node.image and max(node.image.size) > 1024:
                node.image.scale(1024, 1024)
    target = OUT / (name + '.glb')
    bpy.ops.export_scene.gltf(filepath=str(target), export_format='GLB', export_image_format='JPEG', export_jpeg_quality=88,
                              export_apply=True, export_yup=True, export_animations=False, export_normals=True, export_texcoords=True)
    record = dict(source_sha256=hashlib.sha256(path.read_bytes()).hexdigest(), runtime_sha256=hashlib.sha256(target.read_bytes()).hexdigest(),
                  source_triangles=before, runtime_triangles=len(ob.data.polygons), height=height,
                  size=[round((hi[i] - lo[i]) * scale, 3) for i in (0, 2, 1)])
    (OUT / (name + '.json')).write_text(json.dumps(record, indent=2) + '\n')
    print('PLACES PROP', name, record, flush=True)
