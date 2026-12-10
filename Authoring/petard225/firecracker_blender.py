"""Firecracker (петарда) models for 2.25: a single cracker (hand, thrown) and a paper packet of three (counter,
shelf, hand before it is opened). Built procedurally, in metres, Z up in Blender (exported Y up).
Material names pick the festive surface families (Mod/FestiveSurfaces.cs): "cracker"/"wrap"/"clay" -> paper,
"grit" -> the sparkler's burnable coating (the fuse: the burn front shader runs down it), "twine" -> "birch" wood
fibres, "label" -> a printed label (its own texture, rendered here; kept UVs).
Run: blender -b -P Authoring/petard225/firecracker_blender.py -- <out dir for glb> <out dir for previews>
"""
import bpy, bmesh, math, random, sys, os
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/petard-models"
PREV = argv[1] if len(argv) > 1 else OUT
os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
HERE = os.path.dirname(os.path.abspath(__file__))
FONT = "/System/Library/Fonts/Supplemental/Arial Black.ttf"
FONT2 = "/System/Library/Fonts/Supplemental/DIN Condensed Bold.ttf"
random.seed(225)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

# ---------------------------------------------------------------- labels (rendered flat, emission only)
def emit(name, rgb):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    o = nt.nodes.new("ShaderNodeOutputMaterial"); e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*rgb, 1); e.inputs["Strength"].default_value = 1
    nt.links.new(e.outputs[0], o.inputs[0]); return m

def worn_paper(name, rgb):
    """Cream paper with fibres and a few smudges: emission colour = rgb * noise."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    o = nt.nodes.new("ShaderNodeOutputMaterial"); e = nt.nodes.new("ShaderNodeEmission")
    n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = 9; n.inputs["Detail"].default_value = 8
    r = nt.nodes.new("ShaderNodeValToRGB"); r.color_ramp.elements[0].position = 0.35; r.color_ramp.elements[1].position = 0.75
    r.color_ramp.elements[0].color = (rgb[0] * .80, rgb[1] * .76, rgb[2] * .68, 1); r.color_ramp.elements[1].color = (*rgb, 1)
    nt.links.new(n.outputs["Fac"], r.inputs[0]); nt.links.new(r.outputs[0], e.inputs["Color"]); nt.links.new(e.outputs[0], o.inputs[0])
    return m

def rect(name, x0, y0, x1, y1, mat, z=0.0):
    bpy.ops.mesh.primitive_plane_add(size=1, location=((x0 + x1) / 2, (y0 + y1) / 2, z))
    ob = bpy.context.object; ob.name = name; ob.scale = (x1 - x0, y1 - y0, 1); ob.data.materials.append(mat); return ob

def text(body, x, y, size, mat, font=FONT, z=0.01, align="CENTER", width=None):
    cu = bpy.data.curves.new("t", "FONT"); cu.body = body; cu.font = bpy.data.fonts.load(font)
    cu.size = size; cu.align_x = align; cu.align_y = "CENTER"
    ob = bpy.data.objects.new("text", cu); bpy.context.collection.objects.link(ob); ob.location = (x, y, z)
    ob.data.materials.append(mat)
    if width:
        bpy.context.view_layer.update()
        w = ob.dimensions.x
        if w > width: ob.scale = (width / w, 1, 1)
    return ob

def star(name, x, y, r0, r1, points, mat, z=0.005, turn=0.0):
    bm = bmesh.new(); vs = [bm.verts.new((x, y, z))]
    for i in range(points * 2):
        a = turn + math.pi * i / points; r = r1 if i % 2 == 0 else r0
        vs.append(bm.verts.new((x + r * math.cos(a), y + r * math.sin(a), z)))
    for i in range(points * 2):
        bm.faces.new((vs[0], vs[1 + i], vs[1 + (i + 1) % (points * 2)]))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob); me.materials.append(mat); return ob

def render_label(path, w, h, build):
    reset()
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 16; sc.cycles.device = "CPU"
    sc.render.resolution_x, sc.render.resolution_y = w, h; sc.render.film_transparent = False
    sc.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("w"); sc.world = world
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = max(w, h) / max(w, h) * 2.0
    co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co; co.location = (0, 0, 5)
    sc.render.pixel_aspect_x = 1
    build(w / max(w, h), h / max(w, h))
    sc.render.filepath = path; sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGB"
    bpy.ops.render.render(write_still=True)

RED = (0.62, 0.035, 0.03); DARK = (0.06, 0.05, 0.05); GOLD = (0.78, 0.52, 0.12); CREAM = (0.90, 0.80, 0.60)

def single_label(ax, ay):
    # 256 x 128: a band round the tube. Red stripes top and bottom, name, little gold stars.
    paper = worn_paper("paper", CREAM)
    rect("bg", -ax, -ay, ax, ay, paper, -0.01)
    red = emit("red", RED); gold = emit("gold", GOLD); ink = emit("ink", DARK)
    rect("top", -ax, ay * 0.62, ax, ay, red); rect("bottom", -ax, -ay, ax, -ay * 0.62, red)
    rect("gt", -ax, ay * 0.55, ax, ay * 0.62, gold); rect("gb", -ax, -ay * 0.62, ax, -ay * 0.55, gold)
    for k in range(2):
        cx = -ax * 0.5 + k * ax
        text("ПЕТАРДА", cx, 0, 0.26, ink, width=ax * 0.82)
        star("s", cx - ax * 0.47, 0, 0.03, 0.08, 6, red); star("s", cx + ax * 0.47, 0, 0.03, 0.08, 6, red)

def pack_label(ax, ay):
    # 512 x 256 round the packet's waist: name, count, a burst, a caution line, repeated twice round.
    paper = worn_paper("paper", CREAM)
    rect("bg", -ax, -ay, ax, ay, paper, -0.01)
    red = emit("red", RED); gold = emit("gold", GOLD); ink = emit("ink", DARK); white = emit("white", (0.95, 0.9, 0.8))
    rect("frame_t", -ax, ay * 0.80, ax, ay, red); rect("frame_b", -ax, -ay, ax, -ay * 0.80, red)
    for k in range(2):
        cx = -ax * 0.5 + k * ax
        star("burst", cx - ax * 0.33, ay * 0.05, 0.11, 0.21, 9, gold, 0.004, 0.2)
        star("burst2", cx - ax * 0.33, ay * 0.05, 0.05, 0.12, 9, red, 0.006)
        text("ПЕТАРДЫ", cx + ax * 0.07, ay * 0.26, 0.20, red, width=ax * 0.62)
        text("3 шт.  ГРОМКИЕ", cx + ax * 0.07, -ay * 0.18, 0.12, ink, FONT2, width=ax * 0.6)
        text("БЕРЕЧЬ ОТ ОГНЯ", cx, -ay * 0.89, 0.075, white, FONT2, width=ax * 0.7)
        text("★ ЗВЁЗДНОЕ КАБАРЕ ★", cx, ay * 0.89, 0.07, gold, FONT2, width=ax * 0.7)

# ---------------------------------------------------------------- meshes
def pbr(name, rgb, metal, rough, image=None):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    if image:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(image)
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    return m

def tube(bm, mats, x, y, z0, z1, r, segs, label=None, dent=0.0004, seed=0, caps=True):
    """A paper tube: rings with a little wear (dents), optional label band [za, zb] with cylindrical UVs."""
    rnd = random.Random(seed)
    zs = sorted(set([z0, z1] + ([label[0], label[1]] if label else []) + [z0 + (z1 - z0) * f for f in (0.18, 0.82)]))
    uv = bm.loops.layers.uv.verify()
    rings = []
    for z in zs:
        ring = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            rr = r + rnd.uniform(-dent, dent) * (0.3 if z in (z0, z1) else 1)
            ring.append(bm.verts.new((x + rr * math.cos(a), y + rr * math.sin(a), z)))
        rings.append(ring)
    for k in range(len(zs) - 1):
        inside = label and zs[k] >= label[0] - 1e-6 and zs[k + 1] <= label[1] + 1e-6
        for i in range(segs):
            j = (i + 1) % segs
            f = bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
            f.material_index = mats["label" if inside else "body"]; f.smooth = True
            if inside:
                for loop, (u, v) in zip(f.loops, [(i / segs, 0), ((i + 1) / segs, 0), ((i + 1) / segs, 1), (i / segs, 1)]):
                    loop[uv].uv = (u * label[2], v)
    if caps:
        for ring, z, up in ((rings[0], z0, False), (rings[-1], z1, True)):
            # A clay plug pressed in 1.5 mm.
            c = bm.verts.new((x, y, z - 0.0015 if up else z + 0.0015))
            for i in range(segs):
                j = (i + 1) % segs
                f = bm.faces.new((ring[i], ring[j], c) if up else (ring[j], ring[i], c)); f.material_index = mats["clay"]
    return rings

def fuse(bm, mat, base, length, r=0.0021, segs=6, rings=7, twist=2.5, lean=(0.0, 0.0), seed=0):
    rnd = random.Random(seed); prev = None
    for k in range(rings + 1):
        t = k / rings; z = base[2] + length * t
        cx = base[0] + lean[0] * t * t + 0.0006 * math.sin(t * 7 + seed); cy = base[1] + lean[1] * t * t + 0.0006 * math.cos(t * 5 + seed)
        ring = []
        for i in range(segs):
            a = 2 * math.pi * i / segs + twist * t
            rr = r * (1 - 0.35 * t) * (1.12 if i % 2 == 0 else 0.88)  # a twisted, tapering paper fuse
            ring.append(bm.verts.new((cx + rr * math.cos(a), cy + rr * math.sin(a), z)))
        if prev:
            for i in range(segs):
                j = (i + 1) % segs; f = bm.faces.new((prev[i], prev[j], ring[j], ring[i])); f.material_index = mat; f.smooth = True
        prev = ring
    tip = bm.verts.new((cx, cy, base[2] + length + 0.0012))
    for i in range(segs):
        j = (i + 1) % segs; f = bm.faces.new((prev[i], prev[j], tip)); f.material_index = mat

def ring_band(bm, mat, pts, z, h, out=0.0012, segs_r=4, r=0.0011):
    """Twine round a closed outline `pts` at height z: a thin tube."""
    n = len(pts); rings = []
    for p in range(n):
        a, b = Vector((*pts[p - 1], 0)), Vector((*pts[(p + 1) % n], 0)); c = Vector((*pts[p], 0))
        tangent = (b - a).normalized(); normal = Vector((tangent.y, -tangent.x, 0)).normalized()
        if normal.dot(c) < 0: normal = -normal
        ring = []
        for i in range(segs_r):
            ang = 2 * math.pi * i / segs_r
            off = normal * (out + r * math.cos(ang)) + Vector((0, 0, r * math.sin(ang)))
            ring.append(bm.verts.new((c.x + off.x, c.y + off.y, z + off.z)))
        rings.append(ring)
    for p in range(n):
        q = (p + 1) % n
        for i in range(segs_r):
            j = (i + 1) % segs_r; f = bm.faces.new((rings[p][i], rings[p][j], rings[q][j], rings[q][i])); f.material_index = mat; f.smooth = True

def obj(name, bm, mats):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    for m in mats: me.materials.append(m)
    return ob

TUBE_R, TUBE_L, FUSE_L = 0.0125, 0.095, 0.030

def single(label_png):
    mats = [pbr("cracker", (0.50, 0.035, 0.028), 0.0, 0.72), pbr("label", (1, 1, 1), 0.0, 0.62, label_png),
            pbr("clay", (0.47, 0.38, 0.27), 0.0, 0.92), pbr("grit", (0.17, 0.15, 0.12), 0.0, 0.88)]
    ix = {"body": 0, "label": 1, "clay": 2}
    bm = bmesh.new()
    z0 = -(TUBE_L + FUSE_L) / 2
    tube(bm, ix, 0, 0, z0, z0 + TUBE_L, TUBE_R, 14, (z0 + 0.022, z0 + 0.073, 1.0), seed=1)
    fuse(bm, 3, (0, 0, z0 + TUBE_L - 0.0015), FUSE_L + 0.0015, lean=(0.004, 0.002), seed=1)
    return obj("FestiveFirecracker", bm, mats)

def packet(label_png):
    mats = [pbr("cracker", (0.50, 0.035, 0.028), 0.0, 0.72), pbr("label", (1, 1, 1), 0.0, 0.66, label_png),
            pbr("clay", (0.47, 0.38, 0.27), 0.0, 0.92), pbr("grit", (0.17, 0.15, 0.12), 0.0, 0.88), pbr("twine", (0.55, 0.42, 0.24), 0.0, 0.95)]
    ix = {"body": 0, "label": 1, "clay": 2}
    bm = bmesh.new()
    z0 = -(TUBE_L + FUSE_L) / 2
    d = TUBE_R * 2 + 0.0004; cs = [(0, d / math.sqrt(3)), (-d / 2, -d / (2 * math.sqrt(3))), (d / 2, -d / (2 * math.sqrt(3)))]
    for k, (x, y) in enumerate(cs):
        tube(bm, ix, x, y, z0 + 0.001 * k, z0 + TUBE_L - 0.002 * k, TUBE_R, 12, seed=10 + k)
        fuse(bm, 3, (x * 0.9, y * 0.9, z0 + TUBE_L - 0.002 * k - 0.0015), FUSE_L * 0.92, lean=(-x * 0.35, -y * 0.35), seed=k)
    # The wrap: the hull of the three tubes (rounded triangle), 0.058 m of printed waxed paper round the waist.
    hull = []
    R = TUBE_R + 0.0009
    for k, (x, y) in enumerate(cs):
        mid = math.atan2(y, x)
        for s in range(5):
            a = mid - math.pi / 3 + (2 * math.pi / 3) * s / 4
            hull.append((x + R * math.cos(a), y + R * math.sin(a)))
    za, zb = z0 + 0.019, z0 + 0.077
    uv = bm.loops.layers.uv.verify()
    lo = [bm.verts.new((x, y, za)) for x, y in hull]; hi = [bm.verts.new((x, y, zb)) for x, y in hull]
    per = [0.0]
    for i in range(1, len(hull) + 1):
        per.append(per[-1] + math.dist(hull[i % len(hull)], hull[i - 1]))
    for i in range(len(hull)):
        j = (i + 1) % len(hull)
        f = bm.faces.new((lo[i], lo[j], hi[j], hi[i])); f.material_index = 1; f.smooth = True
        u0, u1 = per[i] / per[-1], per[i + 1] / per[-1]
        for loop, (u, v) in zip(f.loops, [(u0, 0), (u1, 0), (u1, 1), (u0, 1)]): loop[uv].uv = (u, v)
    for z in (za + 0.006, zb - 0.006):
        ring_band(bm, 4, hull[::2], z, 0, out=0.0011)
    return obj("FestiveCrackerPack", bm, mats)

def export(ob, path):
    for o in bpy.context.scene.objects: o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True,
                              export_texcoords=True, export_normals=True, export_materials="EXPORT", export_image_format="AUTO")

def preview(obs, path):
    sc = bpy.context.scene; sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "CYCLES"
    sc.render.resolution_x, sc.render.resolution_y = 640, 400
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.05, 0.06, 1)
    cam = bpy.data.cameras.new("c"); cam.lens = 85; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    co.location = (0.0, -0.42, 0.10); co.rotation_euler = (math.radians(80), 0, 0)
    for name, loc, e in (("key", (0.3, -0.3, 0.4), 60), ("fill", (-0.4, -0.2, 0.1), 15)):
        l = bpy.data.lights.new(name, "POINT"); l.energy = e; lo = bpy.data.objects.new(name, l); sc.collection.objects.link(lo); lo.location = loc
    for k, ob in enumerate(obs): ob.location.x = -0.05 + 0.1 * k
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)

if __name__ == "__main__":
    lab1 = os.path.join(HERE, "label_single.png"); lab3 = os.path.join(HERE, "label_pack.png")
    render_label(lab1, 256, 128, single_label)
    render_label(lab3, 512, 256, pack_label)
    reset()
    s = single(lab1); p = packet(lab3)
    for ob in (s, p):
        tris = sum(len(f.vertices) - 2 for f in ob.data.polygons)
        print("MODEL", ob.name, "tris", tris, "dims", tuple(round(x, 4) for x in ob.dimensions))
    export(s, os.path.join(OUT, "FestiveFirecracker.glb"))
    export(p, os.path.join(OUT, "FestiveCrackerPack.glb"))
    preview([s, p], os.path.join(PREV, "models_blender.png"))
