"""Render the exported wardrobe GLBs on locally supplied R.E.P.O. meshes in their rest pose.

blender -b --python preview.py -- --fit path/to/gameplay-fit.json --atlas path/to/StockShellAtlas.png
Use --collection to choose a set, --reverse for a rear view, or --portraits for the complete
game menu atlas. Costume geometry comes from the shipping GLBs.
"""
import argparse
import json
import math
from pathlib import Path
import sys
import tempfile

import bpy
from mathutils import Vector


WARDROBE = Path(__file__).resolve().parents[2] / "Players" / "Christmas"
FLOOR_OFFSET = .68642
ORIGINALS = [
    ("Kaspar", "Kaspar", "Nutcracker bandmaster"),
    ("Bram", "Bram", "Gingerbread baker"),
    ("Lucia", "Lucía", "Star chorister"),
    ("Sylvie", "Sylvie", "Sugar-plum ballerina"),
]
WINTER = [
    ("Otto", "Otto", "Clockwork toymaker"),
    ("Finn", "Finn", "Yule stag herald"),
    ("Lumi", "Lumi", "Aurora lamplighter"),
    ("Alba", "Alba", "Poinsettia florist"),
]
CHRISTMAS_EVE = [
    ("Noel", "Noël", "Father Christmas"),
    ("Yelena", "Yelena", "Snow maiden"),
]
# Append in preset order. The role galleries regroup these IDs for display only.
STAFF = [(model,name,role) for role, entries in [
    ("DJ", [("AuroraDJ","Аврора"),("VinylDJ","Винил"),("PrismDJ","Призма")]),
    ("Operator", [("FieldOperator","Репортёр"),("NoirOperator","Нуар"),("BroadcastOperator","Эфир")]),
    ("Host", [("GalaHost","Гала"),("RingmasterHost","Конферансье"),("StarlightHost","Звездочёт")]),
    ("DJ", [("NyaDJ","Ня"),("SirenDJ","Сирена")]),
    ("Operator", [("PolarOperator","Полюс"),("SignalOperator","Импульс")]),
    ("Host", [("MasqueradeHost","Маскарад"),("MaestroHost","Маэстро")]),
    ("DJ", [("PunkDJ","Искра")]),
    ("Operator", [("IrisOperator","Ирис")]),
    ("Host", [("DivaHost","Дива")]),
] for model,name in entries]
GUESTS = [
    ("Mochi", "Mochi", "Seal on ice"),
    ("GingerSnap", "GingerSnap", "Candy cottage"),
    ("Spruce", "Spruce", "Tree express"),
    ("Cocoa", "Cocoa", "Peppermint café"),
    ("Bandit", "Bandit", "Gift thief"),
]
LADIES = [
    ("Pippa", "Pippa", "Snow bunny"),
    ("Odette", "Odette", "Swan queen"),
    ("Marta", "Marta", "Mrs Claus"),
    ("Vesper", "Vesper", "Aurora moth"),
    ("Belle", "Belle", "Winter carousel"),
]
SOCIAL = [
    ("Kitty", "Kitty", "Jingle cat"),
    ("Pixie", "Pixie", "Pick me"),
    ("Ruby", "Ruby", "Velvet diva"),
    ("Cleo", "Cleo", "Clean girl"),
    ("Nyx", "Nyx", "Neon e-girl"),
]
NEW_YEAR = [
    ("Penny", "Penny", "Letter carrier"),
    ("Runa", "Runa", "Aurora fox"),
    ("Clementine", "Clementine", "Mandarin"),
    ("Bijou", "Bijou", "Tree bauble"),
    ("Dasha", "Dasha", "Nesting doll"),
]
GRINCH = [("Grinch", "Grinch", "Christmas thief")]
COLLECTIONS = {"grinch": GRINCH, "new-year": NEW_YEAR, "social": SOCIAL, "ladies": LADIES, "guests": GUESTS, "original": ORIGINALS, "winter": WINTER, "christmas-eve": CHRISTMAS_EVE}
for key, role in (("dj","DJ"), ("operators","Operator"), ("hosts","Host")):
    COLLECTIONS[key] = [spec for spec in STAFF if spec[2] == role]


def args():
    parser = argparse.ArgumentParser(__doc__)
    parser.add_argument("--fit", type=Path, required=True)
    parser.add_argument("--atlas", type=Path, help="Native body albedo corresponding to the supplied UVs")
    parser.add_argument("--wardrobe", type=Path, default=WARDROBE)
    parser.add_argument("--collection", choices=COLLECTIONS, default="original")
    view = parser.add_mutually_exclusive_group()
    view.add_argument("--reverse", action="store_true")
    view.add_argument("--portraits", action="store_true")
    parser.add_argument("--samples", default=48, type=int)
    parser.add_argument("--scale", default=100, type=int)
    parser.add_argument("--output", type=Path)
    return parser.parse_args(sys.argv[sys.argv.index("--")+1:])


def linear_color(swatch):
    srgb = [int(swatch[k:k+2], 16) / 255 for k in (0, 2, 4)]
    return tuple(c / 12.92 if c < .04045 else ((c + .055)/1.055)**2.4 for c in srgb)


def surface(name, color, roughness=.48, metal=0.0, emission=0):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    rgba = (*linear_color(color), 1)
    mat.diffuse_color = rgba
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = roughness
    if emission:
        bsdf.inputs["Emission Color"].default_value = rgba
        bsdf.inputs["Emission Strength"].default_value = emission
    return mat


def painted_shell(atlas, green=False):
    # Match the dedicated enamel in GrinchPaint.
    shell = (surface("Grinch enamel", "79b92e", .33, .47) if green else
             surface("White enamel", "e0dfd7", .41, .16))
    if atlas is None:
        return shell
    nodes = shell.node_tree.nodes
    if nodes.get("Native paint"):
        return shell
    texture = nodes.new("ShaderNodeTexImage")
    texture.name = "Native paint"
    texture.image = bpy.data.images.load(str(atlas), check_existing=True)
    paint = texture.outputs["Color"]
    if green:
        tint = nodes.new("ShaderNodeMixRGB")
        tint.blend_type = 'MULTIPLY'
        tint.inputs[0].default_value = 1.0
        tint.inputs[2].default_value = shell.diffuse_color
        shell.node_tree.links.new(paint, tint.inputs[1])
        paint = tint.outputs[0]
    shell.node_tree.links.new(paint, nodes.get("Principled BSDF").inputs["Base Color"])
    return shell


def add_reference(parts, parent, atlas, green=False):
    shell = painted_shell(atlas, green)
    dark = surface("Panel surround", "242629", .50, .20)
    sclera = surface("Porcelain eye", "faf9ed", .26)
    pupil = surface("Graphite pupil", "101418", .30)
    led = surface("Health indicator", "76deaa", .36, .1, .20)
    for part in parts:
        key = part["mesh"]
        if "normals" in part:
            verts = part["vertices"]
            vertex_indices = range(len(verts))
        else:
            # A position-only menu fitting reference can still provide smooth
            # shading once coincident UV-seam vertices are joined.
            rounded = [tuple(round(c, 6) for c in vert) for vert in part["vertices"]]
            verts = list(dict.fromkeys(rounded))
            lookup = {v:i for i,v in enumerate(verts)}
            vertex_indices = [lookup[v] for v in rounded]
        faces = [tuple(vertex_indices[j] for j in reversed(face)) for face in part["faces"]]
        mesh = bpy.data.meshes.new(key)
        mesh.from_pydata([(-x, -z, y + FLOOR_OFFSET) for x,y,z in verts], [], faces)
        mesh.update()
        obj = bpy.data.objects.new(key, mesh)
        bpy.context.collection.objects.link(obj)
        obj.parent = parent
        if part.get("material") == "Player Avatar - Body":
            mat = shell
        elif key.startswith("player_eye_"):
            mat = sclera
        elif key.startswith("player_iris_"):
            mat = pupil
        elif key == "player_health_LED":
            mat = led
        elif key.startswith("player_health"):
            mat = dark
        else:
            mat = shell
        mesh.materials.append(mat)
        for poly in mesh.polygons:
            poly.use_smooth = True
        if "normals" in part:
            mesh.normals_split_custom_set_from_vertices([(-x,-z,y) for x,y,z in part["normals"]])
            uv = mesh.uv_layers.new(name="Native UV")
            for polygon,face in zip(mesh.polygons,part["faces"]):
                for loop,vertex in zip(polygon.loop_indices,reversed(face)):
                    uv.data[loop].uv = part["uv"][vertex]
        else:
            mesh.set_sharp_from_angle(angle=math.radians(53))


def add_character(spec, outfit_dir, parts, x, angle, atlas):
    key, name, role = spec
    root = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(root)
    add_reference(parts, root, atlas, key == "Grinch")
    if key:
        previous = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=str(outfit_dir / (key+".glb")))
        for obj in set(bpy.data.objects) - previous:
            if obj.parent is None:
                obj.parent = root
    root.location.x = x
    root.rotation_euler.z = math.radians(angle)
    return root


def point_at(obj, target):
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat("-Z","Y").to_euler()


def area(name, loc, target, power, size, color):
    bpy.ops.object.light_add(type="AREA",location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.data.shape = "DISK"
    obj.data.size = size
    obj.data.energy = power
    obj.data.color = linear_color(color)
    point_at(obj, target)


def studio():
    bpy.ops.mesh.primitive_plane_add(size=200)
    floor = bpy.context.object
    floor.name = "Deep pine cyclorama"
    floor.location.z = -.003
    floor.data.materials.append(surface("Pine sweep", "305652", .84))
    area("Large warm softbox",(-2.5,-3.2,5.8),(0,0,.9),460,4.4,"fff2dc")
    area("Cool fill",(3.2,-1.5,3.2),(0,0,.8),235,4.0,"e1f3ff")
    area("Hair and enamel rim",(.3,2.0,4.0),(0,0,1.1),560,3.5,"ffe1b6")
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new("Soft studio ambience")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (.43,.51,.51,1)
    bg.inputs["Strength"].default_value = .20


def editorial_font(paths):
    for path in paths:
        if Path(path).is_file():
            return bpy.data.fonts.load(path, check_existing=True)
    return None


def printed(camera, collection, name, body, pos, size, mat, font, align="LEFT", spacing=1):
    curve = bpy.data.curves.new(name, type="FONT")
    curve.body = body
    curve.size = size
    curve.space_character = spacing
    if font:
        curve.font = font
    curve.align_x = align
    obj = bpy.data.objects.new(name, curve)
    collection.objects.link(obj)
    obj.parent = camera
    obj.location = (*pos, -1)
    # Camera-parented typography sits in a parallel orthographic plane.
    for ray in ("diffuse", "glossy", "shadow", "transmission", "volume_scatter"):
        setattr(obj, "visible_"+ray, False)
    curve.materials.append(mat)


def ink(name, color, strength):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    emission = nt.nodes.new("ShaderNodeEmission")
    emission.inputs["Color"].default_value = (*linear_color(color),1)
    emission.inputs["Strength"].default_value = strength
    nt.links.new(emission.outputs["Emission"],nt.nodes["Material Output"].inputs["Surface"])
    return mat


def render_portraits(settings, parts):
    import OpenImageIO as oiio
    import numpy as np

    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new("Portrait charcoal")
    scene.world.use_nodes = True
    background = scene.world.node_tree.nodes.get("Background")
    background.inputs["Color"].default_value = (*linear_color("343b40"), 1)
    background.inputs["Strength"].default_value = .8
    area("Softbox", (-2.4,-4,5.7), (0,0,1.55), 700, 5.5, "fff0da")
    area("Fill", (2.8,-3,3.4), (0,0,1.55), 450, 5.0, "deedff")
    area("Rim", (1,2.5,5.1), (0,0,1.55), 720, 5.0, "ffebc4")
    bpy.ops.object.camera_add(location=(0,-10,2.56))
    camera = bpy.context.object
    point_at(camera, (0,0,1.51))
    scene.camera = camera
    camera.data.type = "ORTHO"
    scene.render.engine = "CYCLES"
    scene.cycles.samples = settings.samples
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 128
    scene.render.resolution_y = 128
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "AgX"
    # Keep tile 44 blank. Grinch occupies tile 50, independently of the saved ID.
    cast = ORIGINALS + WINTER + CHRISTMAS_EVE + STAFF + GUESTS + LADIES + SOCIAL + [None] + NEW_YEAR + GRINCH
    pixels = []
    with tempfile.TemporaryDirectory() as tmp:
        scene.render.filepath = str(Path(tmp) / "portrait.png")
        for spec in cast:
            if spec is None:
                pixels.append(np.zeros((128, 128, 3), np.uint8))
                continue
            root = add_character(spec, settings.wardrobe, parts, 0, 8, settings.atlas)
            bpy.context.view_layer.update()
            # Keep the eyes and upper chest in every tile, and give wide antlers and tall hats room.
            up = camera.rotation_euler.to_quaternion() @ Vector((0, 1, 0))
            head = [o for o in root.children_recursive if o.type == 'MESH' and
                    (o.name.split('.')[0] == 'Head' or o.name.startswith('player_head_top'))]
            corners = [o.matrix_world @ Vector(p) for o in head for p in o.bound_box]
            top = max(up.dot(p) for p in corners) + .055
            bottom = .88
            width = 2 * max(abs(p.x) for p in corners) + .06
            camera.data.ortho_scale = max(top - bottom, width, .96)
            center = top - camera.data.ortho_scale * .5
            camera.location = Vector((0, -10, 2.56)) + up * (center - up.dot(Vector((0, 0, 1.51))))
            bpy.ops.render.render(write_still=True)
            tile = oiio.ImageInput.open(scene.render.filepath)
            pixels.append(tile.read_image(format=oiio.UINT8))
            tile.close()
            for child in list(root.children_recursive):
                bpy.data.objects.remove(child, do_unlink=True)
            bpy.data.objects.remove(root, do_unlink=True)
    path = str((settings.output or settings.wardrobe / "SkinPortraits.png").resolve())
    atlas = oiio.ImageOutput.create(path)
    if not atlas.open(path, oiio.ImageSpec(128 * len(cast), 128, 3, oiio.UINT8)):
        raise RuntimeError(atlas.geterror())
    if not atlas.write_image(np.concatenate(pixels, axis=1)):
        raise RuntimeError(atlas.geterror())
    atlas.close()


def render(settings):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = json.loads(settings.fit.read_text())
    if settings.portraits:
        render_portraits(settings, parts)
        return
    cast = COLLECTIONS[settings.collection]
    compact = len(cast) <= 2
    if len(cast) == 1:
        xs = [0]
        headings = [168 if settings.reverse else 8]
    elif len(cast) > 4:
        xs = [(i-(len(cast)-1)/2)*1.21 for i in range(len(cast))]
        headings = [(180+6*x if settings.reverse else -5*x) for x in xs]
    elif compact:
        xs = [-.75, .75]
        headings = [151, 199] if settings.reverse else [14, -23]
    else:
        xs = [-1.82, -.61, .61, 1.82]
        headings = [151, 188, 161, 194] if settings.reverse else [12, -8, 8, -13]
    for spec, x, heading in zip(cast,xs,headings):
        add_character(spec,settings.wardrobe,parts,x,heading,settings.atlas)
    studio()
    scene=bpy.context.scene
    bpy.ops.object.camera_add(location=(0,-11,2.72))
    camera=bpy.context.object
    scene.camera=camera
    camera.data.type="ORTHO"
    width = 3.3 if compact else 1.21 * len(cast) + .3
    camera.data.ortho_scale=width
    point_at(camera,(0,0,1.04 if compact else 1.00))
    serif=editorial_font(["/System/Library/Fonts/Supplemental/STIXTwoText.ttf",
                          "/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf"])
    sans=editorial_font(["/System/Library/Fonts/Supplemental/Arial.ttf",
                         "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"])
    paper=ink("Warm paper", "fff5de", 1.5)
    gold=ink("Linen imprint", "eedbb9", 1.15)
    labels=bpy.data.collections.new("Catalogue typography")
    scene.collection.children.link(labels)
    # Place the captions on their own strip so that neither the color of a
    # costume nor a shadow on the floor can reduce their contrast.
    strip_mesh = bpy.data.meshes.new("Caption field")
    edge = width / 2 + .01
    baseline = -1.235 if compact else -1.19
    strip_mesh.from_pydata([(-edge,-1.53,-1.01),(edge,-1.53,-1.01),
                            (edge,baseline+.135,-1.01),(-edge,baseline+.135,-1.01)],[],[(0,1,2,3)])
    strip = bpy.data.objects.new("Caption field", strip_mesh)
    labels.objects.link(strip)
    strip.parent = camera
    for ray in ("diffuse", "glossy", "shadow", "transmission", "volume_scatter"):
        setattr(strip, "visible_"+ray, False)
    strip_mesh.materials.append(ink("Pine ink", "183630", .83))
    side = width / 2 - .21
    title_y = 1.18 if compact else 1.086
    title = "Christmas Eve" if compact else "The Christmas Wardrobe"
    if settings.collection == "grinch":
        title = "Winter guest"
    printed(camera,labels,"Collection",title,(-side,title_y),.170,paper,serif)
    edition="R.E.P.O.   /   REVERSE VIEW" if settings.reverse else "R.E.P.O.   /   STARLIGHT CABARET"
    printed(camera,labels,"Imprint",edition,(side,title_y+.029),.058,gold,sans,align="RIGHT",spacing=1.13)
    for i,(_, name,role) in enumerate(cast):
        printed(camera,labels,name,name,(xs[i],baseline),.152,paper,serif,"CENTER")
        printed(camera,labels,role,role.upper(),(xs[i],baseline-.097),.056,gold,sans,"CENTER",1.13)
    scene.render.engine="CYCLES"
    scene.cycles.samples=settings.samples
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1650 if compact else round(width * 2400 / 5.14)
    scene.render.resolution_y=1450 if compact else 1270
    scene.render.resolution_percentage=settings.scale
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    scene.view_settings.view_transform="AgX"
    prefix = {"grinch": "Grinch", "new-year": "NewYear", "social": "Social", "ladies": "Ladies", "guests": "Guests", "original": "", "winter": "Winter", "christmas-eve": "ChristmasEve", "dj": "DJ", "operators": "Operators", "hosts": "Hosts"}[settings.collection]
    output=settings.output or settings.wardrobe / (prefix + ("Reverse.png" if settings.reverse else "Lineup.png"))
    scene.render.filepath=str(output.resolve())
    bpy.ops.render.render(write_still=True)


if __name__=="__main__":
    render(args())
