# Run by room.py for pictures: both characters in the mine, posed.
sys.path.insert(0, str(ROOT / 'Authoring/prison')); import characters as ch


def hand_lamp(at, k=1., power=90):
    x, y, z = at; lamp_shape(x, y, z, k)
    lamp('POINT', (x, y - .21 * k, z), (1., .62, .30), power, .05)


g = ch.guard(); r = lambda *d: [math.radians(a) for a in d]
g['root'].location = P((-4.75, 0, -4.9)); g['root'].rotation_euler = r(0, 0, 180 - 20)
g['armR'].rotation_euler = r(-58, 34, 0); g['foreR'].rotation_euler = r(-30, 0, 0); g['armL'].rotation_euler = r(6, 10, 0); g['foreL'].rotation_euler = r(-10, 0, 0)
g['head'].rotation_euler = r(4, 0, -16); g['jaw'].rotation_euler = r(13, 0, 0); g['spine'].rotation_euler = r(0, 0, 3)
bpy.context.view_layer.update()
hand = g['foreR'].matrix_world @ (Vector((-.262, 0, -.10)) - Vector(ch.GUARD['foreR'][1])); hand_lamp((hand.x, hand.z - .02, hand.y), 1.15, 190)

base, rig, skin = ch.mouse(); mx, my, mz = L['mouse']
base.location = P((L['cell_x'] + .36, my + .02, mz)); base.rotation_euler = r(0, 0, -90 - 12)
for bone, axis, deg in (('armR', (1, 0, 0), -62), ('armR', (0, 0, 1), 12), ('foreR', (1, 0, 0), -46), ('armL', (0, 0, 1), -22), ('armL', (1, 0, 0), -30), ('foreL', (1, 0, 0), -30), ('head', (0, 1, 0), 6), ('head', (0, 0, 1), -8), ('tail2', (0, 0, 1), 14)): ch.turn(rig, bone, axis, deg)
paw = rig.matrix_world @ rig.pose.bones['foreR'].tail; m = Vector((paw.x - .030, paw.y - .008, paw.z)); rod('Mug', (m.x, m.z - .040, m.y), (m.x, m.z + .052, m.y), .034, 'steel2', 18, .040); ring('Mug', (m.x, m.z + .052, m.y), .040, .004, 'steel2'); ring('Mug', (m.x + .046, m.z + .004, m.y), .022, .005, 'steel2', (0, 0, 1), 14)
lamp('POINT', (L['cell_x'] - .75, 1.75, mz + .35), (1., .74, .48), 16, .25)

if 'player' in arg('--shots', ''):  # the moment a pick lands
    grip, head = P((-2.52, .98, 5.30)), P((-2.86, 1.62, 5.86)); h = (head - grip).normalized(); t = P((-.75, 0, 1)); t = (t - h * t.dot(h)).normalized()
    m = Matrix((t.cross(h), t, h)).transposed().to_4x4(); m.translation = head - h * .42
    for o in pick('HeldPick', (0, 0, 0), 0, 1.35): o.matrix_world = m
    hit = head + t * .335 - h * .12 + P((0, 0, .05)); q = random.Random(4)
    for k in range(150):
        d = Vector((q.gauss(0, .75), -abs(q.gauss(.5, .5)), q.gauss(.25, .7))).normalized(); a = abs(q.gauss(0, .30)) + .03; b = a + q.uniform(.02, .13); drop = lambda s: Vector((0, 0, -1.2 * s * s))
        p0, p1 = hit + d * a + drop(a), hit + d * b + drop(b); rod('Spark', (p0.x, p0.z, p0.y), (p1.x, p1.z, p1.y), .0030, 'spark', 5, .0008)
    for k in range(46):
        d = Vector((q.gauss(0, .6), -abs(q.gauss(.35, .3)), q.gauss(.1, .5))); p0 = hit + d * q.uniform(.2, .8); chunk('Chip', (p0.x, p0.z, p0.y), q.uniform(.008, .035), 'lump', q.random(), .8, 9)
    dust = bpy.data.materials.new('Dust'); dust.use_nodes = True; nt = dust.node_tree; nt.nodes.clear(); v = nt.nodes.new('ShaderNodeVolumePrincipled'); v.inputs['Color'].default_value = (.35, .33, .33, 1)
    n = nt.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = 5; n.inputs['Detail'].default_value = 5; r2 = nt.nodes.new('ShaderNodeMapRange'); r2.inputs['From Min'].default_value = .45; r2.inputs['From Max'].default_value = .75; r2.inputs['To Max'].default_value = 5.
    g2 = nt.nodes.new('ShaderNodeNewGeometry'); dist = nt.nodes.new('ShaderNodeVectorMath'); dist.operation = 'DISTANCE'; dist.inputs[1].default_value = hit; fall = nt.nodes.new('ShaderNodeMapRange'); fall.inputs['From Min'].default_value = .5; fall.inputs['From Max'].default_value = .05; mul = nt.nodes.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'; out = nt.nodes.new('ShaderNodeOutputMaterial')
    for a, b in ((g2.outputs['Position'], n.inputs['Vector']), (g2.outputs['Position'], dist.inputs[0]), (dist.outputs['Value'], fall.inputs['Value']), (n.outputs[0], r2.inputs['Value']), (r2.outputs[0], mul.inputs[0]), (fall.outputs[0], mul.inputs[1]), (mul.outputs[0], v.inputs['Density']), (v.outputs[0], out.inputs['Volume'])): nt.links.new(a, b)
    chunk('DustCloud', (hit.x, hit.z, hit.y - .1), .62, dust, 2, 1, 40); lamp('POINT', (hit.x, hit.z + .03, hit.y - .12), (1., .62, .26), 22, .03)
