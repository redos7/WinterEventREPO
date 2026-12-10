"""The places' Tripo models (2.25 pass 2): the mail wagon, the belfry's bell, the orangery's lemon tree. Blender, headless.

    Blender -b --python Authoring/places_tripo.py -- WORK_DIR [NAME ...]

Tripo (text to model, the owner's studio session) gives ~5 M triangles and 4 k PBR maps per model; they are not kept in
the repository. Before this script each was cut down with pymeshlab's textured quadric decimation (duplicate vertices
welded first, boundary and UV seams kept; topology checked before and after: no new open edges) to WORK_DIR/<name>.obj,
and its base colour map taken out of the GLB to WORK_DIR/<name>.jpg. Here each is turned and scaled to the game's
measure and written as Mod/Grounds/NAME.glb the way Authoring/grounds_props.py writes the grounds' models: one mesh, one
primitive, one colour map (the client shows the colour map only), standing on y = 0 over its own middle.

The wagon replaces the first pass's Meshy "BoxcarWreck" under the same name and in the same box: its record keeps the old
`size`, which is the footprint the server collides with (Server/export_map.py), so the map does not change shape.
"""
import bpy, json, hashlib, pathlib, sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
ARGS = sys.argv[sys.argv.index('--') + 1:]
WORK = pathlib.Path(ARGS[0]); ONLY = set(ARGS[1:])   # optionally only these names
OUT = ROOT / 'Mod/Grounds'
# name: (work file, (length x, width y, height z) in metres or None to keep proportions with `height`, height, texture px,
#        lift of the dark texels, kept collision size or None, the long side along x)
MODELS = {
    'BoxcarWreck': ('wagon', (5.45, 2.65, 3.3), 3.3, 2048, .85, [6.032, 3.3, 2.655], True),
    'Bell': ('bell', None, .62, 1024, .92, None, False),
    'LemonTree': ('lemon', None, .5, 1024, .9, None, False),
}

for name, (work, dims, height, px, lift, keep, long_x) in MODELS.items():
    if ONLY and name not in ONLY: continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.obj_import(filepath=str(WORK / (work + '.obj')))
    ob = [o for o in bpy.data.objects if o.type == 'MESH'][0]
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    vs = ob.data.vertices
    lo = [min(v.co[i] for v in vs) for i in range(3)]; hi = [max(v.co[i] for v in vs) for i in range(3)]
    if long_x and (hi[1] - lo[1]) > (hi[0] - lo[0]):
        for v in vs: v.co.x, v.co.y = -v.co.y, v.co.x   # a quarter turn about up: the long side along x
        lo = [min(v.co[i] for v in vs) for i in range(3)]; hi = [max(v.co[i] for v in vs) for i in range(3)]
    size = [hi[i] - lo[i] for i in range(3)]
    k = height / size[2]
    s = [dims[0] / size[0], dims[1] / size[1], k] if dims else [k, k, k]
    for v in vs:
        v.co.x = (v.co.x - (lo[0] + hi[0]) / 2) * s[0]
        v.co.y = (v.co.y - (lo[1] + hi[1]) / 2) * s[1]
        v.co.z = (v.co.z - lo[2]) * s[2]
    ob.data.update()
    ob.name = ob.data.name = name
    # One material, its colour map resized and the darks lifted a little (night readability: the estate's own lamps and
    # moon are dim; the models' painted darks are near black there).
    img = bpy.data.images.load(str(WORK / (work + '.jpg')))
    img.scale(px, px)
    import numpy
    pix = numpy.empty(px * px * 4, dtype=numpy.float32); img.pixels.foreach_get(pix); pix = pix.reshape(-1, 4)
    pix[:, :3] = numpy.minimum(1.0, pix[:, :3] ** lift * 1.04)
    img.pixels.foreach_set(pix.ravel()); img.update()
    mat = bpy.data.materials.new('Painted ' + name); mat.use_nodes = True
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']; tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    ob.data.materials.clear(); ob.data.materials.append(mat)
    for p in ob.data.polygons: p.use_smooth = True
    target = OUT / (name + '.glb')
    bpy.ops.export_scene.gltf(filepath=str(target), export_format='GLB', export_image_format='JPEG', export_jpeg_quality=86,
                              export_apply=True, export_yup=True, export_animations=False, export_normals=True, export_texcoords=True)
    size = [round((hi[i] - lo[i]) * s[i], 3) for i in (0, 2, 1)]
    record = dict(source='Tripo text-to-model (2.25 places pass 2), pymeshlab textured decimation, Authoring/places_tripo.py',
                  runtime_sha256=hashlib.sha256(target.read_bytes()).hexdigest(), runtime_triangles=len(ob.data.polygons),
                  texture=px, height=height, drawn_size=size, size=keep or size)
    if keep: record['note'] = 'size is the collision footprint of the first wagon (export_map.py): kept so the map is unchanged'
    (OUT / (name + '.json')).write_text(json.dumps(record, indent=2) + '\n')
    print('PLACES TRIPO', name, record, flush=True)
