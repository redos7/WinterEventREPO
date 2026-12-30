"""Run by room.py --dig mine|deep [--out FILE] [--keep DIR] [--size 2048] [--samples 192] [--show NAME,...]: the things of the digging, lit and
painted into sheets of their own beside today's Prison.glb, which stays as it is.
mine: Map/PrisonMine.glb: Rails, Tip.stand, Tip.arms, Tip.tower, Tip.cradle, Tip.wheel, Shelf (lit where they stand), Cart2.*, Prop.* (lit by a soft light of their own).
      and the coal wall, Seam<face>.<0|1|2|back>.d0.
deep: Map/PrisonDeep.glb: Seam<face>.<0|1|2|back|glow>.d<1-3>, a sheet for each depth.
life, escape, drift, ways, yard, duo, growth: Map/PrisonLife.glb, PrisonEscape.glb, PrisonDrift.glb, PrisonWays.glb, PrisonYard.glb, PrisonDuo.glb, PrisonGrowth.glb, described in the script of that name.
--only Finds bakes one sheet of `mine` by itself (then dig_merge.py). --show renders the unbaked models instead (see SHOW)."""
import numpy as np
WHAT = arg('--dig'); SIZE, SPP = int(arg('--size', '2048')), int(arg('--samples', '192'))
KEEP = pathlib.Path(arg('--keep', str(ROOT / 'Authoring/prison/baked'))); KEEP.mkdir(parents=True, exist_ok=True); GAIN = 1.52
AWAY = Vector((0, -60, 0))                                    # where things without a place of their own are lit
PARTS = {}                                                    # node: dict(sheet, pivot in the bake, pivot in the file, objects)


def outward(o):
    """Every closed body in it looks outwards: its volume says so. (Blender's own guess is wrong for some thin, turned boxes.)"""
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); n = len(bm.faces); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    if len(bm.faces) != n: bm.free(); return 0
    seen_, turned = set(), 0
    for f in bm.faces:
        if f.index in seen_: continue
        island, todo = [], [f]; seen_.add(f.index)
        while todo:
            g = todo.pop(); island.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen_: seen_.add(h.index); todo.append(h)
        if any(len(e.link_faces) != 2 for g in island for e in g.edges): continue
        c = island[0].verts[0].co; v = sum((g.verts[0].co - c).dot((a.co - c).cross(b.co - c)) for g in island for a, b in zip(g.verts[1:], g.verts[2:]))
        if v < 0: turned += 1; [o.data.polygons[g.index].flip() for g in island]
    bm.free(); return turned
def part(name, sheet, make, at=(0, 0, 0), away=None, fine=1.):
    """What `make` builds is one node. `at`: its pivot on the map; `away`: built about the origin and lit out there."""
    before = set(bpy.data.objects); make(); new = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    pivot = P(at) if away is None else AWAY + P(away)
    if WHAT != 'deep' and sheet != 'Wall0':
        turned = sum(outward(o) for o in new)
        if turned: print('TURNED', name, turned)
    for o in new:
        o['part'], o['fine'] = name, o.get('fine', fine)
        if away is not None: o.matrix_world = Matrix.Translation(pivot) @ o.matrix_world
    p = PARTS.setdefault(name, dict(sheet=sheet, pivot=pivot, put=P(at) if away is None else Vector((0, 0, 0)), obs=[])); p['obs'] += new; return new
def include(name): p = ROOT / 'Authoring/prison' / name; exec(compile(p.read_text(), str(p), 'exec'), globals())


# ---- sheets: as bake.py does it, with several jobs into one picture
def one(obs, name):
    deps = bpy.context.evaluated_depsgraph_get(); made = []
    for o in obs:
        me = bpy.data.meshes.new_from_object(o.evaluated_get(deps)); me.transform(o.matrix_world); n = bpy.data.objects.new('One', me); scene.collection.objects.link(n)
        for key, v, kind in (('fine', o['fine'], 'FLOAT'), ('node', list(PARTS).index(o['part']), 'INT')): a = me.attributes.new(key, kind, 'FACE'); a.data.foreach_set('value', [v] * len(me.polygons))
        made.append(n); bpy.data.objects.remove(o, do_unlink=True)
    pick_only(made); bpy.context.view_layer.objects.active = made[0]
    if len(made) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active; ob.name = name
    new = ob.data.uv_layers.new(name='Sheet'); ob.data.uv_layers.active = ob.data.uv_layers['Sheet']; ob.data.uv_layers['Sheet'].active_render = True; return ob
def pick_only(obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
def unwrap(ob, size):
    pick_only([ob]); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0., area_weight=0., correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
    uv = ob.data.uv_layers.active.data; co = np.empty(len(uv) * 2, np.float32); uv.foreach_get('uv', co); n = len(ob.data.polygons)
    fine = np.empty(n, np.float32); ob.data.attributes['fine'].data.foreach_get('value', fine); loops = np.empty(n, np.int32); ob.data.polygons.foreach_get('loop_total', loops)
    uv.foreach_set('uv', (co.reshape(-1, 2) * np.repeat(fine, loops)[:, None]).ravel())
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method='ADD', margin=1.5 / size, shape_method='AABB'); bpy.ops.object.mode_set(mode='OBJECT')
def raw(name, size): i = bpy.data.images.new('Raw' + name, size, size, alpha=False, float_buffer=True); i.colorspace_settings.name = 'Non-Color'; return i
def cook(ob, image, kind='COMBINED', clear=True):
    for slot in ob.material_slots:
        nt = slot.material.node_tree; t = nt.nodes.get('BakeTarget') or nt.nodes.new('ShaderNodeTexImage'); t.name = 'BakeTarget'; t.image = image; nt.nodes.active = t
    pick_only([ob]); scene.render.bake.use_clear = clear; bpy.ops.object.bake(type=kind)
def pixels(image): px = np.empty(image.size[0] * image.size[1] * 4, np.float32); image.pixels.foreach_get(px); return px.reshape(image.size[1], image.size[0], 4)
def developed(px, name):
    """The raw light as the picture the game shows: bright parts bent down softly instead of cut off."""
    size = px.shape[0]; c = np.maximum(px[..., :3], 0) * GAIN; knee = .55; x = np.maximum(c - knee, 0) / (1 - knee); c = np.where(c > knee, knee + (1 - knee) * x / (1 + x), c)
    s = np.where(c <= .0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-8), 1 / 2.4) - .055)
    out = bpy.data.images.new('Prison' + name, size, size, alpha=False); out.colorspace_settings.name = 'sRGB'; px = px.copy(); px[..., :3] = s; px[..., 3] = 1
    out.pixels.foreach_set(px.astype(np.float32).ravel()); out.filepath_raw = str(KEEP / (name + '.png')); out.file_format = 'PNG'; out.save(); return out
def painted(name, picture):
    m = bpy.data.materials.new('Prison' + name); m.use_nodes = True; t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = picture; m.node_tree.links.new(t.outputs[0], m.node_tree.nodes['Principled BSDF'].inputs['Base Color']); return m
def apart(ob, m):
    """The joined mesh as its nodes again, each about its own pivot."""
    whole = bmesh.new(); whole.from_mesh(ob.data); layer = whole.faces.layers.int['node']; names = list(PARTS); out = []
    for i in sorted({f[layer] for f in whole.faces}):
        bm = whole.copy(); l = bm.faces.layers.int['node']; bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[l] != i], context='FACES'); p = PARTS[names[i]]
        me = bpy.data.meshes.new(names[i]); bm.to_mesh(me); bm.free(); me.materials.clear(); me.materials.append(m); me.polygons.foreach_set('material_index', [0] * len(me.polygons)); me.transform(Matrix.Scale(p.get('grow', 1.), 4) @ Matrix.Translation(-p['pivot']))
        for u in [u.name for u in me.uv_layers if u.name != 'Sheet']: me.uv_layers.remove(me.uv_layers[u])
        for a in [a.name for a in me.attributes if a.name in ('fine', 'node', 'heat', 'rim', 'bulb', 'hue', 'local', 'away')]: me.attributes.remove(me.attributes[a])
        o = bpy.data.objects.new(names[i], me); scene.collection.objects.link(o); o.location = p['put']; out.append(o)
    whole.free(); bpy.data.objects.remove(ob, do_unlink=True); return out
def export(final, target):
    odd = [o.name for o in final if o.name[-4:-3] == '.' and o.name[-3:].isdigit()]; assert not odd, ('these names were taken', odd)
    pick_only(final)
    bpy.ops.export_scene.gltf(filepath=str(target), export_format='GLB', use_selection=True, export_yup=True, export_apply=False, export_image_format='JPEG', export_jpeg_quality=int(arg('--jpeg', '86')),
                              export_texcoords=True, export_normals=True, export_materials='EXPORT', export_cameras=False, export_lights=False, export_extras=False)
    print('EXPORTED', target, round(target.stat().st_size / 1048576, 2), 'MB', len(final), 'nodes', sum(len(p.vertices) - 2 for o in final for p in o.data.polygons), 'triangles', flush=True)


def own_light():
    """A warm lamp up in front, a cool window behind, grey all round: kind to a thing that will be turned in a hand."""
    made = []
    for way, colour, power, wide in (((-.5, -.75, -.9), (1., .78, .54), 2.7, 25), ((.8, .5, -.35), (.70, .78, .95), .60, 50), ((.2, -.3, 1.), (.9, .72, .55), .45, 70)):
        d = bpy.data.lights.new('Own', 'SUN'); d.color = colour; d.energy = power; d.angle = math.radians(wide); o = bpy.data.objects.new('Own', d); scene.collection.objects.link(o); o.rotation_euler = Vector(way).to_track_quat('-Z', 'Y').to_euler(); made.append(o)
    return made
def world(colour, power): b = scene.world.node_tree.nodes['Background']; b.inputs[0].default_value = (*colour, 1); b.inputs[1].default_value = power
def alone(names):
    """Everything but these goes out of the light."""
    keep = {o for n in names for o in PARTS[n]['obs']}
    for o in bpy.data.objects:
        if o.type == 'LIGHT' or o.type == 'MESH' and o not in keep: o.hide_render = True
    world((.55, .47, .39), .52); own_light()


include('dig_cart.py')
if (ROOT / 'Authoring/prison/dig_finds.py').exists(): include('dig_finds.py')
if WHAT == 'mine':
    crown_paints()                                             # ink and brass are wanted here too
    part('Rails', 'Track', rails); part('Tip.stand', 'Track', stand); part('Shelf', 'Track', shelf, SHELF['at']); part('Tip.tower', 'Track', tower); include('dig_heart.py'); tally_parts('Track')
    part('Tip.arms', 'Things', arms, away=(0, 0, 0)); PARTS['Tip.arms']['put'] = P(TIP)
    part('Tip.cradle', 'Things', cradle, away=(0, 0, 2.5)); PARTS['Tip.cradle']['put'] = P(LIFT); part('Tip.wheel', 'Things', shaft, away=(3, 0, 2.5)); PARTS['Tip.wheel']['put'] = P(WHEEL)
    part('Cart2.frame', 'Things', frame, away=(3, 0, 0)); part('Cart2.tub', 'Things', tub, away=(6, 0, 0)); part('Cart2.wheel', 'Things', wheel, away=(8, 0, 0))
    if '--no-finds' not in argv: finds()
    if '--no-wall' not in argv and '--only' not in argv: include('dig_wall.py'); walls([0])
if WHAT == 'deep': include('dig_wall.py'); walls([int(d) for d in arg('--depths', '123')])
if WHAT in ('life', 'escape', 'drift', 'ways', 'yard', 'duo', 'growth'): crown_paints(); include(WHAT + '.py')


scene.cycles.samples = SPP; scene.cycles.use_adaptive_sampling = False; scene.cycles.max_bounces = 6; scene.cycles.use_denoising = True
scene.render.bake.margin = 8; scene.render.bake.margin_type = 'EXTEND'; scene.cycles.sample_clamp_indirect = 4.
SHOW = dict(cart=((-1.9, 1.35, -1.9), (0, .45, 0), 34), rail=((-3.6, 1.7, 2.4), (3.2, .3, 4.6), 20), tip=((.7, 1.6, -.2), (2.75, .8, -2.5), 24), shelf=((-5.6, 1.6, 3.9), (-7.95, 1.25, 4.75), 26),
            wall=((-.95, 1.5, 3.6), (-.95, 1.35, 6.4), 20), room=((-6.2, 2.0, -3.4), (2.0, 1.5, 3.0), 18), heart=((0, 1.75, .6), (0, 2.45, 6.4), 21), gate=((-.5, 1.65, 3.2), (0, 2.8, 6.6), 22), tally=((1.35, 1.62, 4.75), (1.88, 1.76, 5.9), 30), near=((-.95, 1.55, 5.2), (-.95, 1.25, 6.4), 24), finds=((0, 2.6, .6), (0, 0, 5.1), 40), hand=((0, .45, -1.9), (0, 0, 0), 41), picks=((-1.5, .5, -2.6), (0, .02, 0), 44))
SHOW.update(globals().get('VIEWS', {}))
if '--show' in argv:
    r = scene.render; r.resolution_x, r.resolution_y, r.resolution_percentage = 1920, 1080, int(arg('--percent', '40')); scene.view_settings.exposure = .6; scene.cycles.samples = int(arg('--samples', '48'))
    cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); scene.collection.objects.link(cam); scene.camera = cam; out = pathlib.Path(arg('--to', '/tmp/dig'))
    if WHAT == 'mine':                                        # the cart put together, once by itself and once under the arms
        def copy_of(name, m):
            for o in PARTS[name]['obs']: c = o.copy(); scene.collection.objects.link(c); c.matrix_world = m @ Matrix.Translation(-PARTS[name]['pivot']) @ o.matrix_world
        def cart_at(m):
            copy_of('Cart2.frame', m); copy_of('Cart2.tub', m)
            for a in (-.3, .3):
                for s in (-.26, .26): copy_of('Cart2.wheel', m @ Matrix.Translation(P((a, .20, s))))
        cart_at(Matrix.Translation(P((-3.4, 0, 5.30)))); tilt = float(arg('--tilt', '0')); dock = Matrix.Translation(P((2.70, 0, -1.90))) @ Matrix.Rotation(math.radians(90), 4, 'Z')
        swing = Matrix.Translation(P(TIP)) @ Matrix.Rotation(math.radians(tilt), 4, 'X') @ Matrix.Translation(-P(TIP)); copy_of('Tip.arms', swing @ Matrix.Translation(P(TIP))); copy_of('Cart2.frame', dock); copy_of('Cart2.tub', swing @ dock)
        for a in (-.3, .3):
            for s in (-.26, .26): copy_of('Cart2.wheel', dock @ Matrix.Translation(P((a, .20, s))))
        cart_at(Matrix.Translation(AWAY + P((0, 0, 20)))); SHOW['cart'] = (AWAY[0] - 1.5, 1.25, 20 - 1.75 + AWAY[1]), (AWAY[0], .45, 20 + AWAY[1]), 38
    for i in [v for v in arg('--out0', '').split(',') if v]:       # places whose loose block is taken out
        for n, p in PARTS.items():
            if n.startswith(f'Seam{i}.0.'): [setattr(o, 'hide_render', True) for o in p['obs']]
    if '--gate' in argv:                                         # both wings turned inwards by so many degrees
        for n, s_ in (('Heart.door.L.d3', 1), ('Heart.door.R.d3', -1)):
            for o in PARTS[n]['obs']: v = PARTS[n]['pivot']; o.matrix_world = Matrix.Translation(v) @ Matrix.Rotation(math.radians(s_ * float(arg('--gate'))), 4, 'Z') @ Matrix.Translation(-v) @ o.matrix_world
        bpy.data.objects['Face'].hide_render = True
    for name in arg('--show').split(','):
        if name in ('cart', 'finds', 'hand', 'picks', 'props'):
            for o in bpy.data.objects: o.hide_render = o.hide_render or o.type == 'LIGHT'
            world((.55, .47, .39), .52); own_light(); scene.view_settings.exposure = .3
        at, to, lens = SHOW[name]
        if name in ('hand', 'picks'):                                      # the finds named by --of, side by side as one looks at them
            of = arg('--of').split(','); at = tuple(P(at) + AWAY + P((0, 0, 30))); to = tuple(P(to) + AWAY + P((0, 0, 30))); at, to = [(v[0], v[2], v[1]) for v in (at, to)]
            for k, f in enumerate(of):
                for o in PARTS['Prop.' + f]['obs']: c = o.copy(); scene.collection.objects.link(c); c.hide_render = False; c.matrix_world = Matrix.Translation(AWAY + P(((k - (len(of) - 1) / 2) * (.32 if name == 'hand' else .62), 0, 30)) - PARTS['Prop.' + f]['pivot']) @ o.matrix_world
        if name == 'finds': at, to = [tuple(P(v) + AWAY) for v in (at, to)]; at, to = [(v[0], v[2], v[1]) for v in (at, to)]
        cam.location = P(at); cam.rotation_euler = (P(to) - P(at)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; cam.data.clip_start = .03; r.filepath = str(out / (name + '.png')); bpy.ops.render.render(write_still=True); print('SHOW', name, flush=True)
    for n, p in (PARTS.items() if '--count' in argv else []): print('PART', n, sum(len(f.vertices) - 2 for o in p['obs'] for f in o.data.polygons), 'triangles')
else:
    if WHAT != 'deep':
        final = bake_walls() if WHAT == 'mine' else []; pre = 'Mine' if WHAT == 'mine' else ''; groups = {s: [n for n, p in PARTS.items() if p['sheet'] == s] for s in dict.fromkeys(p['sheet'] for p in PARTS.values()) if not s.startswith('Wall') and s in arg('--only', s)}
        for sheet_ in groups:
            if 'BEFORE' in globals(): BEFORE(sheet_, final)                            # what stands in this sheet's light and what does not
            elif sheet_ not in ('Track', 'LifeRoom'): alone(groups[sheet_])
            obs = [o for n in groups[sheet_] for o in PARTS[n]['obs']]; size = globals().get('SIZES', {}).get(sheet_, SIZE // 2 if sheet_.endswith('Things') else SIZE)
            ob = one(obs, 'Sheet' + sheet_); ob.hide_render = False; unwrap(ob, size); image = raw(sheet_, size); cook(ob, image); print('BAKED', sheet_, size, flush=True); final += apart(ob, painted(pre + sheet_, developed(pixels(image), pre + sheet_))) 
            for n in groups[sheet_]: PARTS[n]['obs'] = []
        final += globals().get('GLOWING', lambda: [])(); export(final, ROOT / arg('--out', dict(mine='Map/PrisonMine.glb', life='Map/PrisonLife.glb', escape='Map/PrisonEscape.glb', drift='Map/PrisonDrift.glb', ways='Map/PrisonWays.glb', yard='Map/PrisonYard.glb', duo='Map/PrisonDuo.glb', growth='Map/PrisonGrowth.glb')[WHAT]))
    else: export(bake_walls(), ROOT / arg('--out', 'Map/PrisonDeep.glb'))
