"""Build the quest wing model from Authoring/quest/layout.json.

    /Applications/Blender.app/Contents/MacOS/Blender -b -P Authoring/quest_blender.py -- \
        --assets /path/to/meshy/glbs [--rooms wardrobe,mail] [--preview DIR] [--samples 192] [--size 2048]

Each room is a sealed interior. Its shell (floor, walls, ceiling, mouldings,
built-in furniture) gets procedural materials and is lit by the room's lamps;
that lighting is baked with Cycles into one texture per room, which the game
shows unlit. Generated dressing models are placed, take part in the bake as
shadow casters and are exported with their own textures for real-time light.

Blender axes: X = map x, Y = map z, Z = map y (up).
Output: Map/QuestWing.glb, one primitive per mesh, shells with applied transforms.
"""
import bpy, bmesh, json, math, pathlib, sys
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[1]
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def arg(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default
# Generated dressing models (GLB, one per asset name in quest_wing.py); they are not kept in the repository.
ASSETS = pathlib.Path(arg('--assets', 'Authoring/quest/assets'))
ONLY = set(arg('--rooms', '').split(',')) - {''}
PREVIEW = arg('--preview')
SAMPLES = int(arg('--samples', '192'))
SIZE = int(arg('--size', '2048'))
OUT = arg('--out', 'Map/QuestWing.glb')
# (Every model NativeProps.Models names: a bake without one of them ships that prop as a plain grey shape.)
PROPS = arg('--props', 'gift_parcel,mail_parcel,travel_trunk,oak_keg,wooden_crate,brass_weight,brass_gear,wooden_plank,'
            'cheese_wheel,bread_loaf,pumpkin,fish_board,flour_sack,book_stack,storm_lantern').split(',')
layout = json.loads((ROOT / 'Authoring/quest/layout.json').read_text())
# What hangs flat on a wall and is there to be looked at (the room lint, quest_lint.py, checks the same list).
WALL_PICTURES = {'landscape_painting', 'gilded_frame', 'railway_map', 'notice_board', 'clock_face', 'fish_board'}
ASSET_SIZES = json.loads((ROOT / 'Authoring/quest/assets.json').read_text())

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
scene.view_settings.view_transform = 'Standard'  # what the bake stores is what the preview shows
try:
    prefs = bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type = 'METAL'
    prefs.get_devices()
    for d in prefs.devices:
        d.use = True
    scene.cycles.device = 'GPU'
except Exception as e:  # CPU is slower but identical
    print('GPU unavailable:', e)
world = bpy.data.worlds.new('Dark')
scene.world = world
world.use_nodes = True
world.node_tree.nodes['Background'].inputs[0].default_value = (0.004, 0.004, 0.006, 1)


def P(p):
    """Map point (x, y, z) to Blender (x, z, y)."""
    return Vector((p[0], p[2], p[1]))


# ---------------------------------------------------------------- materials
def material(name, build):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes['Principled BSDF']
    build(nt, bsdf)
    return m


def coords(nt, scale=1.0):
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = (scale, scale, scale)
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    return mp.outputs['Vector']


def ramp(nt, fac, stops):
    r = nt.nodes.new('ShaderNodeValToRGB')
    el = r.color_ramp.elements
    el[0].position, el[0].color = stops[0][0], (*stops[0][1], 1)
    el[1].position, el[1].color = stops[-1][0], (*stops[-1][1], 1)
    for pos, col in stops[1:-1]:
        e = el.new(pos)
        e.color = (*col, 1)
    nt.links.new(fac, r.inputs['Fac'])
    return r.outputs['Color']


def mix(nt, a, b, fac, mode='MIX'):
    n = nt.nodes.new('ShaderNodeMix')
    n.data_type = 'RGBA'
    n.blend_type = mode
    for sock, v in ((n.inputs[6], a), (n.inputs[7], b), (n.inputs[0], fac)):
        if isinstance(v, (int, float)):
            sock.default_value = v
        elif isinstance(v, tuple):
            sock.default_value = (*v, 1)
        else:
            nt.links.new(v, sock)
    return n.outputs[2]


def noise(nt, vec, scale, detail=6.0, rough=0.6):
    n = nt.nodes.new('ShaderNodeTexNoise')
    n.inputs['Scale'].default_value = scale
    n.inputs['Detail'].default_value = detail
    n.inputs['Roughness'].default_value = rough
    nt.links.new(vec, n.inputs['Vector'])
    return n.outputs['Fac']


def bump(nt, bsdf, height, strength=0.25, distance=0.02):
    b = nt.nodes.new('ShaderNodeBump')
    b.inputs['Strength'].default_value = strength
    b.inputs['Distance'].default_value = distance
    nt.links.new(height, b.inputs['Height'])
    nt.links.new(b.outputs['Normal'], bsdf.inputs['Normal'])


def wood(colors, plank=(0.14, 1.2), rough=0.45, gloss_var=True):
    """Boards laid along local Y: brick texture gives the joints, stretched noise the grain."""
    def build(nt, bsdf):
        v = coords(nt)
        br = nt.nodes.new('ShaderNodeTexBrick')
        br.inputs['Scale'].default_value = 1.0
        br.inputs['Mortar Size'].default_value = 0.004
        br.inputs['Brick Width'].default_value = plank[1]
        br.inputs['Row Height'].default_value = plank[0]
        br.offset = 0.37
        rot = nt.nodes.new('ShaderNodeMapping')
        rot.inputs['Rotation'].default_value = (0, 0, math.radians(90))
        nt.links.new(v, rot.inputs['Vector'])
        nt.links.new(rot.outputs['Vector'], br.inputs['Vector'])
        st = nt.nodes.new('ShaderNodeMapping')
        st.inputs['Scale'].default_value = (18, 1.2, 18)
        nt.links.new(v, st.inputs['Vector'])
        grain = noise(nt, st.outputs['Vector'], 3.0, 8.0, 0.65)
        base = ramp(nt, grain, [(0.25, colors[0]), (0.55, colors[1]), (0.8, colors[2])])
        tint = ramp(nt, br.outputs['Color'], [(0.0, (0.82, 0.82, 0.82)), (1.0, (1.12, 1.12, 1.12))])
        col = mix(nt, base, tint, 1.0, 'MULTIPLY')
        col = mix(nt, col, (0.03, 0.02, 0.015), br.outputs['Fac'])
        nt.links.new(col, bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = rough
        bump(nt, bsdf, mix(nt, grain, (0, 0, 0), br.outputs['Fac']), 0.2, 0.01)
    return build


def bricks(brick, mortar, size=(0.075, 0.24), rough=0.85):
    def build(nt, bsdf):
        v = coords(nt)
        # Walls stand in XZ or YZ: drive the pattern from height and whichever horizontal runs along the wall.
        sep = nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(v, sep.inputs[0])
        add = nt.nodes.new('ShaderNodeMath')
        add.operation = 'ADD'
        nt.links.new(sep.outputs['X'], add.inputs[0])
        nt.links.new(sep.outputs['Y'], add.inputs[1])
        comb = nt.nodes.new('ShaderNodeCombineXYZ')
        nt.links.new(add.outputs[0], comb.inputs['X'])
        nt.links.new(sep.outputs['Z'], comb.inputs['Y'])
        br = nt.nodes.new('ShaderNodeTexBrick')
        br.inputs['Scale'].default_value = 1.0
        br.inputs['Mortar Size'].default_value = 0.012
        br.inputs['Brick Width'].default_value = size[1]
        br.inputs['Row Height'].default_value = size[0]
        nt.links.new(comb.outputs[0], br.inputs['Vector'])
        var = noise(nt, v, 9.0, 4.0)
        tone = ramp(nt, var, [(0.3, tuple(c * 0.75 for c in brick)), (0.7, tuple(min(1, c * 1.15) for c in brick))])
        tint = ramp(nt, br.outputs['Color'], [(0.0, (0.8, 0.8, 0.8)), (1.0, (1.1, 1.1, 1.1))])
        col = mix(nt, tone, tint, 1.0, 'MULTIPLY')
        col = mix(nt, col, mortar, br.outputs['Fac'])
        nt.links.new(col, bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = rough
        inv = nt.nodes.new('ShaderNodeMath')
        inv.operation = 'SUBTRACT'
        inv.inputs[0].default_value = 1.0
        nt.links.new(br.outputs['Fac'], inv.inputs[1])
        bump(nt, bsdf, inv.outputs[0], 0.5, 0.012)
    return build


def stone(colors, cell=1.6, mortar=(0.05, 0.05, 0.055), rough=0.8):
    def build(nt, bsdf):
        v = coords(nt)
        vo = nt.nodes.new('ShaderNodeTexVoronoi')
        vo.feature = 'DISTANCE_TO_EDGE'
        vo.inputs['Scale'].default_value = cell
        nt.links.new(v, vo.inputs['Vector'])
        cells = nt.nodes.new('ShaderNodeTexVoronoi')
        cells.inputs['Scale'].default_value = cell
        nt.links.new(v, cells.inputs['Vector'])
        var = noise(nt, v, 5.0, 8.0, 0.7)
        base = ramp(nt, var, [(0.3, colors[0]), (0.7, colors[1])])
        tint = ramp(nt, cells.outputs['Color'], [(0.0, (0.82, 0.82, 0.82)), (1.0, (1.12, 1.12, 1.12))])
        col = mix(nt, base, tint, 1.0, 'MULTIPLY')
        edge = ramp(nt, vo.outputs['Distance'], [(0.0, (1, 1, 1)), (0.035, (0, 0, 0))])
        col = mix(nt, col, mortar, edge)
        nt.links.new(col, bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = rough
        bump(nt, bsdf, mix(nt, var, (0, 0, 0), edge), 0.45, 0.02)
    return build


def checker(a, b, size=0.6, rough=0.3):
    def build(nt, bsdf):
        v = coords(nt)
        ch = nt.nodes.new('ShaderNodeTexChecker')
        ch.inputs['Scale'].default_value = 1.0 / size
        nt.links.new(v, ch.inputs['Vector'])
        var = noise(nt, v, 14.0, 5.0)
        col = mix(nt, a, b, ch.outputs['Fac'])
        col = mix(nt, col, ramp(nt, var, [(0.2, (0.85, 0.85, 0.85)), (0.8, (1.08, 1.08, 1.08))]), 1.0, 'MULTIPLY')
        br = nt.nodes.new('ShaderNodeTexBrick')
        br.inputs['Scale'].default_value = 1.0
        br.inputs['Brick Width'].default_value = size
        br.inputs['Row Height'].default_value = size
        br.inputs['Mortar Size'].default_value = 0.006
        br.offset = 0.0
        nt.links.new(v, br.inputs['Vector'])
        col = mix(nt, col, (0.12, 0.11, 0.1), br.outputs['Fac'])
        nt.links.new(col, bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = rough
    return build


def marble(base, vein, rough=0.18):
    def build(nt, bsdf):
        v = coords(nt)
        warp = noise(nt, v, 1.3, 9.0, 0.7)
        w = nt.nodes.new('ShaderNodeTexWave')
        w.wave_type = 'BANDS'
        w.inputs['Scale'].default_value = 0.7
        w.inputs['Distortion'].default_value = 14.0
        w.inputs['Detail'].default_value = 6.0
        nt.links.new(v, w.inputs['Vector'])
        col = ramp(nt, w.outputs['Fac'], [(0.0, vein), (0.12, base), (1.0, tuple(min(1, c * 1.05) for c in base))])
        col = mix(nt, col, ramp(nt, warp, [(0.3, (0.9, 0.9, 0.9)), (0.7, (1.05, 1.05, 1.05))]), 1.0, 'MULTIPLY')
        nt.links.new(col, bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = rough
    return build


def wallpaper(base, figure, scale=3.2, rough=0.75):
    """Damask-like repeat from two crossed wave fields, with a paper fibre."""
    def build(nt, bsdf):
        v = coords(nt)
        sep = nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(v, sep.inputs[0])
        add = nt.nodes.new('ShaderNodeMath')
        add.operation = 'ADD'
        nt.links.new(sep.outputs['X'], add.inputs[0])
        nt.links.new(sep.outputs['Y'], add.inputs[1])
        def wave(src, s):
            m = nt.nodes.new('ShaderNodeMath')
            m.operation = 'SINE'
            k = nt.nodes.new('ShaderNodeMath')
            k.operation = 'MULTIPLY'
            k.inputs[1].default_value = s
            nt.links.new(src, k.inputs[0])
            nt.links.new(k.outputs[0], m.inputs[0])
            return m.outputs[0]
        a, b = wave(add.outputs[0], scale * 6.283), wave(sep.outputs['Z'], scale * 6.283)
        prod = nt.nodes.new('ShaderNodeMath')
        prod.operation = 'MULTIPLY'
        nt.links.new(a, prod.inputs[0])
        nt.links.new(b, prod.inputs[1])
        pat = ramp(nt, prod.outputs[0], [(0.45, (0, 0, 0)), (0.62, (1, 1, 1))])
        fibre = noise(nt, v, 60.0, 3.0)
        col = mix(nt, base, figure, pat)
        col = mix(nt, col, ramp(nt, fibre, [(0.3, (0.92, 0.92, 0.92)), (0.7, (1.05, 1.05, 1.05))]), 1.0, 'MULTIPLY')
        nt.links.new(col, bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = rough
    return build


def stripes(a, b, line, width=0.22, rough=0.7):
    """Regency stripe: two close tones with a hairline of gilt between them."""
    def build(nt, bsdf):
        v = coords(nt)
        sep = nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(v, sep.inputs[0])
        add = nt.nodes.new('ShaderNodeMath')
        add.operation = 'ADD'
        nt.links.new(sep.outputs['X'], add.inputs[0])
        nt.links.new(sep.outputs['Y'], add.inputs[1])
        frac = nt.nodes.new('ShaderNodeMath')
        frac.operation = 'PINGPONG'
        frac.inputs[1].default_value = width
        nt.links.new(add.outputs[0], frac.inputs[0])
        band = ramp(nt, frac.outputs[0], [(0.0, (0, 0, 0)), (width * 0.46, (0, 0, 0)), (width * 0.5, (1, 1, 1)), (1.0, (1, 1, 1))])
        gilt = ramp(nt, frac.outputs[0], [(0.0, (0, 0, 0)), (width * 0.455, (0, 0, 0)), (width * 0.48, (1, 1, 1)), (width * 0.505, (0, 0, 0)), (1.0, (0, 0, 0))])
        fibre = noise(nt, v, 70.0, 3.0)
        col = mix(nt, a, b, band)
        col = mix(nt, col, line, gilt)
        col = mix(nt, col, ramp(nt, fibre, [(0.3, (0.9, 0.9, 0.9)), (0.7, (1.06, 1.06, 1.06))]), 1.0, 'MULTIPLY')
        nt.links.new(col, bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = rough
    return build


def paint(color, rough=0.55, metal=0.0, wear=0.08):
    def build(nt, bsdf):
        v = coords(nt)
        var = noise(nt, v, 7.0, 6.0)
        col = ramp(nt, var, [(0.25, tuple(c * (1 - wear) for c in color)), (0.75, tuple(min(1, c * (1 + wear)) for c in color))])
        nt.links.new(col, bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = rough
        bsdf.inputs['Metallic'].default_value = metal
    return build


OAK = [(0.1, 0.05, 0.025), (0.17, 0.09, 0.042), (0.24, 0.135, 0.065)]
DARK = [(0.04, 0.022, 0.014), (0.075, 0.042, 0.024), (0.12, 0.07, 0.04)]
PINE = [(0.22, 0.14, 0.07), (0.32, 0.21, 0.11), (0.4, 0.28, 0.16)]
MATERIALS = {
    'parquet': wood(OAK, (0.09, 0.45), 0.3),
    'planks_dark': wood(DARK, (0.16, 1.6), 0.5),
    'planks_light': wood(PINE, (0.16, 1.6), 0.55),
    'stone': stone([(0.22, 0.22, 0.23), (0.34, 0.33, 0.33)], 1.1),
    'flagstone': stone([(0.2, 0.19, 0.17), (0.33, 0.3, 0.26)], 1.7),
    'tiles_check': checker((0.78, 0.74, 0.66), (0.09, 0.1, 0.13)),
    'marble': marble((0.8, 0.79, 0.76), (0.25, 0.26, 0.3)),
    'damask_red': stripes((0.16, 0.022, 0.03), (0.21, 0.035, 0.04), (0.5, 0.36, 0.14)),
    'damask_blue': stripes((0.03, 0.055, 0.12), (0.045, 0.08, 0.16), (0.5, 0.42, 0.24)),
    'panel_green': paint((0.07, 0.17, 0.13), 0.5),
    'panel_blue': paint((0.07, 0.12, 0.22), 0.5),
    'panel_oak': wood(OAK, (0.3, 2.4), 0.45),
    'brick_white': bricks((0.72, 0.7, 0.66), (0.55, 0.54, 0.5)),
    'brick_red': bricks((0.42, 0.14, 0.09), (0.42, 0.4, 0.36)),
    'stone_dark': stone([(0.1, 0.1, 0.11), (0.19, 0.19, 0.2)], 0.9, (0.03, 0.03, 0.035)),
    'trim_oak': wood(DARK, (0.4, 3.0), 0.35),
    'trim_brass': paint((0.72, 0.52, 0.2), 0.3, 1.0, 0.12),
    'trim_iron': paint((0.07, 0.07, 0.075), 0.55, 0.9, 0.2),
    'plaster': paint((0.42, 0.38, 0.31), 0.9, 0.0, 0.06),
    'brass': paint((0.75, 0.55, 0.22), 0.28, 1.0, 0.1),
    'oak_beam': wood(DARK, (0.5, 3.0), 0.5),
    'stone_carved': stone([(0.42, 0.4, 0.36), (0.55, 0.52, 0.47)], 2.4, (0.2, 0.19, 0.17)),
    'mat': paint((0.5, 0.45, 0.36), 0.95, 0.0, 0.1),
    # 2.25: the snowman's yard and the curling sheet.
    'snow': paint((0.80, 0.83, 0.88), 0.85, 0.0, 0.05),
    'ice': paint((0.58, 0.72, 0.80), 0.06, 0.0, 0.02),
    'cabinet': wood(OAK, (0.5, 3.0), 0.4),
    'drawer': wood(PINE, (0.5, 3.0), 0.4),
    'pit': stone([(0.05, 0.05, 0.055), (0.1, 0.1, 0.11)], 0.8, (0.01, 0.01, 0.012)),
}
def mat(name):
    return material('Wing.' + name, MATERIALS[name])


# ----------------------------------------------------------------- geometry
def block(name, lo, hi, material_name, parts, inward=False, bevel=0.0):
    """Axis-aligned box between two Blender-space corners."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    size = Vector(hi) - Vector(lo)
    for v in bm.verts:
        v.co = Vector(lo) + Vector(((v.co.x + 0.5) * size.x, (v.co.y + 0.5) * size.y, (v.co.z + 0.5) * size.z))
    if bevel:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=2, affect='EDGES', profile=0.6)
    if inward:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    me.materials.append(mat(material_name))
    parts.append(ob)
    return ob


def build_shell(sh):
    """Interior faces, mouldings and beams of one room. Returns its parts."""
    c, (w, h, d) = P(sh['center']), sh['size']
    x0, x1, y0, y1 = c.x - w / 2, c.x + w / 2, c.y - d / 2, c.y + d / 2
    parts = []
    T = 0.05  # shells are thin slabs facing inward; the outside is never seen
    if sh.get('has_floor', True):
        block('floor', (x0, y0, -T), (x1, y1, 0), sh['floor'], parts)
    block('ceiling', (x0, y0, h), (x1, y1, h + T), 'plaster', parts)
    dado = 1.05
    lower = 'panel_oak' if sh['wall'].startswith('damask') else sh['wall']
    for name, lo, hi in (('west', (x0 - T, y0, 0), (x0, y1, h)), ('east', (x1, y0, 0), (x1 + T, y1, h)),
                         ('south', (x0, y0 - T, 0), (x1, y0, h)), ('north', (x0, y1, 0), (x1, y1 + T, h))):
        block('wall_' + name, lo, hi, sh['wall'], parts)
    trim = 'trim_' + sh['trim']
    # Skirting, dado rail and cornice run round the room; panelled rooms get a wainscot.
    for z0, z1, depth in ((0, 0.14, 0.035), (dado, dado + 0.07, 0.045), (h - 0.16, h, 0.09)):
        block('rail', (x0, y0, z0), (x0 + depth, y1, z1), trim, parts, bevel=0.008)
        block('rail', (x1 - depth, y0, z0), (x1, y1, z1), trim, parts, bevel=0.008)
        block('rail', (x0, y0, z0), (x1, y0 + depth, z1), trim, parts, bevel=0.008)
        block('rail', (x0, y1 - depth, z0), (x1, y1, z1), trim, parts, bevel=0.008)
    if lower != sh['wall']:
        for lo, hi in (((x0, y0, 0.14), (x0 + 0.02, y1, dado)), ((x1 - 0.02, y0, 0.14), (x1, y1, dado)),
                       ((x0, y0, 0.14), (x1, y0 + 0.02, dado)), ((x0, y1 - 0.02, 0.14), (x1, y1, dado))):
            block('wainscot', lo, hi, lower, parts)
    # Pilasters in the corners and every ~2.6 m along the long walls break up flat runs. Not where a picture, a
    # map or a board hangs: a pilaster stands 13 cm out of the wall and would run straight through it.
    hung = []
    for item in layout['dressing']:
        if item['room'] != sh['room'] or item['asset'] not in WALL_PICTURES:
            continue
        m = ASSET_SIZES[item['asset']]
        k = item['height'] / m['height'] if item.get('height') else item['width'] / max(m['width'], m['depth'])
        wide = max(m['width'], m['depth']) * k
        at = P(item['position'])
        if round(abs(item['yaw'])) % 180 == 90:
            hung.append((at.x, at.y - wide / 2, at.y + wide / 2))
    def pilaster(px, py):
        if any(abs(px - x) < 0.5 and lo - 0.14 < py < hi + 0.14 for x, lo, hi in hung):
            return
        block('pilaster', (px - 0.09, py - 0.09, 0), (px + 0.09, py + 0.09, h), trim, parts, bevel=0.012)
    for px in (x0 + 0.05, x1 - 0.05):
        for py in (y0 + 0.05, y1 - 0.05):
            pilaster(px, py)
    n = max(1, round(d / 2.8))
    for i in range(1, n):
        py = y0 + d * i / n
        pilaster(x0 + 0.04, py)
        pilaster(x1 - 0.04, py)
    # Ceiling beams across the short span.
    m = max(2, round(d / 2.4))
    for i in range(m):
        py = y0 + d * (i + 0.5) / m
        block('beam', (x0, py - 0.09, h - 0.22), (x1, py + 0.09, h), 'oak_beam', parts, bevel=0.01)
    return parts


def build_solid(s, parts, glass):
    c, size = P(s['center']), s['size']
    half = Vector((size[0] / 2, size[2] / 2, size[1] / 2))
    lo, hi = c - half, c + half
    if s['material'] == 'glass':
        # Light passes through it: it takes no part in the bake and is exported as its own see-through object.
        pane = block('glass', lo, hi, 'plaster', [])
        pane.data.uv_layers.new(name='UVMap')
        pane.hide_render = True
        glass.append(pane)
        return
    if s['name'] == 'pit':
        # Sunk shelves on both sides of the gap, and the pit walls and bottom.
        near, gap0, gap1, far = s['shelves']
        t = s['thickness']
        x0, x1 = lo.x, hi.x
        z0 = scene_origin_z
        for a, b in ((near, gap0), (gap1, far)):
            block('shelf', (x0, a, -t - 0.05), (x1, b, -t), 'flagstone', parts)
        block('pit_floor', (x0, gap0, -3.05), (x1, gap1, -3.0), 'pit', parts)
        for a in (gap0, gap1):
            block('pit_wall', (x0, a - 0.02, -3.0), (x1, a + 0.02, -t), 'pit', parts)
        block('pit_wall', (x0 - 0.02, gap0, -3.0), (x0 + 0.02, gap1, 0), 'pit', parts)
        block('pit_wall', (x1 - 0.02, gap0, -3.0), (x1 + 0.02, gap1, 0), 'pit', parts)
        for a in (near, far):
            block('lip', (x0, a - 0.02, -t), (x1, a + 0.02, 0), 'trim_iron', parts)
        return
    if s['name'] == 'cabinet':
        block('cabinet', lo, hi, 'cabinet', parts, bevel=0.02)
        # Sixteen drawer fronts where the server's drawer points are.
        for r in range(4):
            for col in range(4):
                cx, cz = c.x - 2.25 + col * 1.5, 0.65 + r * 0.6
                block('drawer', (cx - 0.62, lo.y - 0.035, cz - 0.24), (cx + 0.62, lo.y, cz + 0.24), 'drawer', parts, bevel=0.012)
                block('pull', (cx - 0.09, lo.y - 0.075, cz - 0.02), (cx + 0.09, lo.y - 0.035, cz + 0.02), 'brass', parts, bevel=0.008)
        return
    if s.get('hollow'):
        # A frame round an opening: four bars.
        t = (size[0] - s['hollow']) / 2
        for a, b in (((lo.x, lo.y, lo.z), (hi.x, lo.y + t, hi.z)), ((lo.x, hi.y - t, lo.z), (hi.x, hi.y, hi.z)), ((lo.x, lo.y, lo.z), (lo.x + t, hi.y, hi.z)), ((hi.x - t, lo.y, lo.z), (hi.x, hi.y, hi.z))):
            block(s['name'], a, b, s['material'], parts)
        return
    bevel = 0.0 if min(size) < 0.06 else 0.02
    block(s['name'], lo, hi, s['material'], parts, bevel=bevel)


scene_origin_z = 0.0

# ----------------------------------------------------------------- dressing
cache = {}
def asset(name):
    """Import a generated model once: one object, origin at its base centre, front facing -Y."""
    if name in cache:
        return cache[name]
    path = ASSETS / (name + '.glb')
    if not path.exists():
        print('MISSING ASSET', name)
        cache[name] = None
        return None
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(path))
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.parent = None
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in new:
        if o != ob and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)
    lo = Vector((min(v.co.x for v in ob.data.vertices), min(v.co.y for v in ob.data.vertices), min(v.co.z for v in ob.data.vertices)))
    hi = Vector((max(v.co.x for v in ob.data.vertices), max(v.co.y for v in ob.data.vertices), max(v.co.z for v in ob.data.vertices)))
    shift = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    for v in ob.data.vertices:
        v.co -= shift
    ob.data.name = 'Asset.' + name
    ob.name = 'Source.' + name
    ob['asset_size'] = list(hi - lo)
    # Textures are shown small in a room: 1024 is plenty and keeps the package light.
    for slot in ob.material_slots:
        nt = slot.material.node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            # The game shows the colour map only: normal and roughness maps would be dead weight in the package.
            for socket in ('Normal', 'Roughness', 'Metallic'):
                for link in list(bsdf.inputs[socket].links):
                    nt.links.remove(link)
        slot.material.name = 'Lit.' + name
        for node in slot.material.node_tree.nodes:
            if node.type == 'TEX_IMAGE' and node.image and max(node.image.size) > 1024:
                node.image.scale(1024, 1024)
    ob.hide_render = True
    ob.hide_set(True)
    cache[name] = ob
    return ob


def dress(d, placed):
    src = asset(d['asset'])
    if src is None:
        return
    ob = bpy.data.objects.new(d['asset'], src.data)
    scene.collection.objects.link(ob)
    w, depth, height = src['asset_size']
    k = d['height'] / height if d.get('height') else d['width'] / max(w, depth)
    ob.scale = (k, k, k)
    ob.rotation_euler = (0, 0, math.radians(180 - d['yaw']))
    ob.location = P(d['position'])
    if d.get('hang'):
        ob.location.z -= height * k
    ob['room'] = d['room']
    placed.append(ob)


# -------------------------------------------------------------------- build
rooms = {}
glass = []
for sh in layout['shells']:
    if ONLY and sh['room'] not in ONLY:
        continue
    rooms[sh['room']] = dict(shell=sh, parts=build_shell(sh), lamps=[], dressing=[])
for s in layout['solids']:
    if s['room'] in rooms:
        build_solid(s, rooms[s['room']]['parts'], glass)
for d in layout['dressing']:
    if d['room'] in rooms:
        dress(d, rooms[d['room']]['dressing'])
for l in layout['lights']:
    if l['room'] not in rooms:
        continue
    data = bpy.data.lights.new('lamp', 'POINT')
    data.energy = 200 * l['power']
    data.color = l['color']
    data.shadow_soft_size = 0.22
    ob = bpy.data.objects.new('lamp', data)
    ob.location = P(l['position'])
    scene.collection.objects.link(ob)
    rooms[l['room']]['lamps'].append(ob)
# 2.25: the three new rooms' own look (strongroom, courtyard, rink), see Authoring/quest_newrooms_art.py.
if any(r in rooms for r in ('safe', 'snowman', 'curling')):
    exec((ROOT / 'Authoring/quest_newrooms_art.py').read_text())
bpy.context.view_layer.update()

if PREVIEW:
    # Quick look: a camera in a corner of each room, rendered with the real lights.
    out = pathlib.Path(PREVIEW)
    out.mkdir(parents=True, exist_ok=True)
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.cycles.samples = min(SAMPLES, 96)
    for name, room in rooms.items():
        c, (w, h, d) = P(room['shell']['center']), room['shell']['size']
        for shot, (sx, sz) in enumerate(((-1, -1), (1, 1))):
            cam_data = bpy.data.cameras.new('cam')
            cam_data.lens = 15
            cam = bpy.data.objects.new('cam', cam_data)
            scene.collection.objects.link(cam)
            cam.location = (c.x + sx * (w / 2 - 1.1), c.y + sz * (d / 2 - 1.1), min(h - 0.4, 1.75))
            look = Vector((c.x - sx * w * 0.2, c.y - sz * d * 0.2, 1.0)) - cam.location
            cam.rotation_euler = look.to_track_quat('-Z', 'Y').to_euler()
            scene.camera = cam
            scene.render.filepath = str(out / ('%s-%d.png' % (name, shot)))
            bpy.ops.render.render(write_still=True)
        print('PREVIEW', name)
    raise SystemExit

# Bake each shell's lighting into one texture.
def bake(name, room):
    parts = [p for p in room['parts'] if p.name in bpy.data.objects]
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = 'Room.' + name
    ob.data.name = 'Room.' + name
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.003, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    image = bpy.data.images.new('Bake.' + name, SIZE, SIZE, alpha=False)
    for slot in ob.material_slots:
        nt = slot.material.node_tree
        node = nt.nodes.get('BakeTarget') or nt.nodes.new('ShaderNodeTexImage')
        node.name = 'BakeTarget'
        node.image = image
        nt.nodes.active = node
    scene.render.bake.margin = 6
    scene.cycles.bake_type = 'COMBINED'
    bpy.ops.object.bake(type='COMBINED')
    image.filepath_raw = str(ROOT / 'Authoring/quest' / ('bake_' + name + '.png'))
    image.file_format = 'PNG'
    image.save()
    baked = bpy.data.materials.new('Baked.' + name)
    baked.use_nodes = True
    nt = baked.node_tree
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = image
    nt.links.new(tex.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Base Color'])
    ob.data.materials.clear()
    ob.data.materials.append(baked)
    print('BAKED', name)
    return ob

exported = []
for name, room in rooms.items():
    exported.append(bake(name, room))
    exported += room['dressing']
# Models the client fits onto physics props (see NativeProps): exported once each, out of sight below the wing.
for name in [p for p in PROPS if p]:
    src = asset(name)
    if src is None:
        continue
    ob = bpy.data.objects.new('Prop.' + name, src.data)
    scene.collection.objects.link(ob)
    ob.location = (0, 0, -60)
    exported.append(ob)
gm = bpy.data.materials.new('Glass')
gm.use_nodes = True
gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.55, 0.75, 0.8, 0.16)
gm.node_tree.nodes['Principled BSDF'].inputs['Alpha'].default_value = 0.16
gm.blend_method = 'BLEND' if hasattr(gm, 'blend_method') else None
for g in glass:
    g.hide_render = False
    g.data.materials.clear()
    g.data.materials.append(gm)
    g.name = 'Glass'
    exported.append(g)
for l in list(bpy.data.objects):
    if l.type in ('LIGHT', 'CAMERA'):
        bpy.data.objects.remove(l, do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
for o in exported:
    o.hide_set(False)
    o.select_set(True)
target = ROOT / OUT
bpy.ops.export_scene.gltf(filepath=str(target), export_format='GLB', use_selection=True, export_yup=True, export_apply=False,
                          export_image_format='JPEG', export_jpeg_quality=int(arg('--jpeg', '86')), export_texcoords=True, export_normals=True,
                          export_materials='EXPORT', export_cameras=False, export_lights=False, export_extras=True)
print('EXPORTED', target, round(target.stat().st_size / 1048576, 1), 'MB,', len(exported), 'objects')
