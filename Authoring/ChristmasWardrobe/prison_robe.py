"""The prisoner's striped robe. This is the STAND-IN: right in cut, stripes, sockets and movement, simple in surface; the real one comes
after RED's yes to the drawing and takes the same place.

blender -b --factory-startup --python-exit-code 1 -P prison_robe.py -- rig.json OUT.bin [--peek PICTURE.png]
Tools: brass_suit.py and estate_suits.py; the file is that of the host's suits (FineryModel.cs), surface HostSuit. Head, hands and feet stay bare.
Its words carry the two patches for the number: words.number.chest and .back, each with at, normal, uv (0..1, origin at the lower left as one
reads it) and triangles, metres in the frame of the socket Body Top.
rig.json is the local dump of the player's rest pose. It is not distributed."""
import json, os, sys, tempfile
from math import atan2, cos, pi, radians, sin
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
import brass_suit as b
import estate_suits as e
ARGV = sys.argv[sys.argv.index('--') + 1:]
b.F.update(night=('2a2a31', 0., .10, 0, 1), day=('cbbd9c', 0., .10, 0, 1), hem_=('b3a483', 0., .08, 0, 1), felt_=('ded2b4', 0., .05, 0, 1), button1=('b9813a', 0., .45, 0, 1), button2=('8c2f22', 0., .45, 0, 1), inner=('17161a', 0., .05, 0, 1), plain_=('d8ccae', 0., .08, 0, 1))
ROBE = e.Cloth(lambda t: radians(184), lambda a, t: .300 + .045 * e.smooth(0, .16, t) + .050 * t + .075 * t ** 2.2, lambda p: .262 + .010 * sin(5 * p), 9, lambda p, t: .003 + .030 * t ** 1.4)
STRIPES = 9


def turned(path, radii, finish_of, seg, closed_top=True):
    """Circles along a bent path, a stripe at a time: the cap."""
    path = [np.asarray(p, float) for p in path]; rows = []
    for i, (p, r) in enumerate(zip(path, radii)):
        d = b.unit(path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]); u = b.unit(np.cross((0, 0, 1), d) if abs(d[2]) < .9 else (1, 0, 0)); v = np.cross(d, u)
        rows.append([p + (u * cos(a) + v * sin(a)) * r for a in np.linspace(0, 2 * pi, seg + 1)])
    for i in range(len(rows) - 1):
        V = np.array(rows[i] + rows[i + 1]); b.emit(V, b.grid(2, seg + 1), finish_of(i), hint=tuple((path[i] + path[i + 1]) / 2), crease=89)


def robe():
    near = e.near(); cols = 73 if near else 33
    b.state['socket'] = 'Body Top'
    for i in range(STRIPES): ROBE.sheet(cols, 4 if near else 2, 'night' if i % 2 == 0 else 'day', t0=i / STRIPES, t1=(i + 1) / STRIPES, edge=False)
    ROBE.sheet(cols if near else 21, 6 if near else 3, 'inner', off=-.008, t0=.02, t1=.995, inside=True, edge=False)
    b.lathe([(.205, 1.262), (.262, 1.258), (.300, 1.236), (.318, 1.196), (.312, 1.184), (.290, 1.200), (.240, 1.232)], 'day', seg=40, crease=70)            # the collar
    for y, f in ((1.045, 'button1'), (.905, 'button2')):
        t = (ROBE.TOP - y) / (ROBE.TOP - ROBE.low(1)); q = ROBE(.985, t); b.ball((q[0] * .15, y, abs(q[2]) + .006), .037, f, squash=(1, 1, .38))
    b.state['socket'] = 'Head Top'
    r0 = b.SKULL + .0075; ys = [1.612, 1.640, 1.668, 1.696, 1.716]; path = [(0, y, -.004) for y in ys]; radii = [np.sqrt(r0 ** 2 - (y - 1.475) ** 2) + .012 for y in ys]
    path += [(-.020, 1.752, -.018), (-.062, 1.782, -.045), (-.120, 1.790, -.082), (-.182, 1.768, -.120), (-.232, 1.715, -.150)]; radii += [.104, .086, .068, .050, .030]
    turned(path, radii, lambda i: 'day' if i % 2 else 'night', 32 if near else 14)
    P = [(radii[0] * sin(a), ys[0] - .004, radii[0] * cos(a) - .004) for a in np.linspace(-pi, pi, 49 if near else 21)]; b.tube(P, .017, 'day', seg=6, cap=False, up=(0, 1, 0)); b.ball((-.252, 1.672, -.160), .043, 'felt_', seg=14)
    for s, side in ((-1, 'Left'), (1, 'Right')):
        b.state['socket'] = 'Arm ' + side
        top, tip = np.array((s * .262, 1.131, 0)), np.array((s * .395, .617, 0)); d = b.unit(tip - top); M = np.eye(4); M[:3, 1], M[:3, 2] = -d, (0, 0, 1); M[:3, 0] = np.cross(M[:3, 1], M[:3, 2]); M[:3, 3] = top
        at = [(.066, .062), (.100, .010), (.108, -.075), (.113, -.160), (.118, -.245), (.122, -.318)]
        for i, (p, q) in enumerate(zip(at, at[1:])): b.lathe([q, p], 'day' if i % 2 else 'night', M, seg=24, crease=89)
        b.lathe([(.094, -.352), (.126, -.352), (.134, -.340), (.134, -.306), (.124, -.296), (.112, -.300)], 'day', M, seg=24, crease=50); b.lathe([(.108, -.300), (.094, -.352)], 'inner', M, seg=18, crease=89)


def patch(where, inv, x, y, w, h, back, n=5):
    """A cloth patch that lies on the robe: x, y its middle, seen from outside; n by n points."""
    at, normal, uv = [], [], []
    for j in range(n):
        for i in range(n):
            u, v = i / (n - 1), j / (n - 1); X = (x + (u - .5) * w) * (-1 if back else 1); Y = y + (v - .5) * h; t = (ROBE.TOP - Y) / (ROBE.TOP - .262); r = float(np.hypot(*np.array(ROBE(0, t))[[0, 2]])) + .030 * t ** 1.4 + .010
            q = np.array((X, Y, (-1 if back else 1) * np.sqrt(max(r * r - X * X, 1e-6)))); m = b.unit((q[0], .10, q[2])); at.append([round(float(c), 5) for c in inv[:3, :3] @ q + inv[:3, 3]]); normal.append([round(float(c), 4) for c in inv[:3, :3] @ m]); uv.append([1 - u, v])
    tri = []
    for j in range(n - 1):
        for i in range(n - 1): a = j * n + i; tri += [a, a + 1, a + n, a + 1, a + n + 1, a + n]
    p = np.array(at); g = np.cross(p[tri[1]] - p[tri[0]], p[tri[2]] - p[tri[0]])                     # the game's side: clockwise, as in the suit's own meshes
    if (g @ np.array(normal[0]) > 0) != CLOCK: tri = [k for a in range(0, len(tri), 3) for k in (tri[a], tri[a + 2], tri[a + 1])]
    return dict(at=at, normal=normal, uv=uv, triangles=tri)


def shade(rig):
    b.occlusion(rig)


def peek(rig, out, words):
    """Looks at it in Blender: the player's body in orange, the robe in its colours; front, side, back."""
    import bpy, mathutils
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; V3 = lambda p: (-p[0], -p[2], p[1])           # (the game counts left-handed: x is turned, or one sees a mirror)
    def paint(name, c, rough=.8): m = bpy.data.materials.new(name); m.use_nodes = True; q = m.node_tree.nodes['Principled BSDF']; q.inputs['Base Color'].default_value = (*[(v / 255) ** 2.2 for v in c], 1); q.inputs['Roughness'].default_value = rough; return m
    def put(name, V, T, m):
        me = bpy.data.meshes.new(name); me.from_pydata([V3(p) for p in V], [], [tuple(t)[::-1] for t in T]); o = bpy.data.objects.new(name, me); s.collection.objects.link(o); me.materials.append(m); me.shade_smooth(); return o
    skin_ = paint('Skin', (232, 122, 30), .45); eye = paint('Eye', (235, 235, 235), .2)
    for m in rig['meshes']:
        if not m['mesh'].startswith('player_') or 'grabber' in m['mesh']: continue
        X = np.array(m['M']); p = np.array(m['v']) @ X[:3, :3].T + X[:3, 3]; put(m['mesh'], p, np.array(m['tri']).reshape(-1, 3), eye if 'eye' in m['mesh'] else skin_)
    for i, q in enumerate(b.parts):
        if q['fine'] == 2: continue
        put('Part%d' % i, q['rows'][:, :3], q['idx'].reshape(-1, 3), paint('P%d' % i, q['colour']))
    w = {k: v for s_ in rig['sockets'] for k, v in ((s_['name'].replace('Cosmetic Parent - ', ''), np.array(s_['M'])),)}['Body Top']
    for k, v in words['number'].items(): put(k, [w[:3, :3] @ np.array(p) + w[:3, 3] for p in v['at']], np.array(v['triangles']).reshape(-1, 3), paint(k, (222, 210, 178)))
    s.world = bpy.data.worlds.new('W'); s.world.use_nodes = True; s.world.node_tree.nodes['Background'].inputs[0].default_value = (.10, .10, .12, 1); s.world.node_tree.nodes['Background'].inputs[1].default_value = 1.
    for at, c, p, z in (((-2.2, -2.8, 3.2), (1., .78, .55), 260, 1.2), ((2.6, 2.2, 2.4), (.6, .75, 1.), 200, 1.5), ((2.2, -2.6, 1.2), (1, .9, .8), 60, 2.)): d = bpy.data.lights.new('L', 'AREA'); d.energy, d.color, d.size = p, c, z; o = bpy.data.objects.new('L', d); s.collection.objects.link(o); o.location = at; o.rotation_euler = (mathutils.Vector((0, 0, .9)) - mathutils.Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    s.render.engine = 'BLENDER_EEVEE'; s.view_settings.view_transform = 'Standard'; s.render.resolution_x, s.render.resolution_y = 520, 760; cam = bpy.data.objects.new('C', bpy.data.cameras.new('C')); s.collection.objects.link(cam); s.camera = cam; cam.data.lens = 50
    for i, a in enumerate((20, 100, 200, 305)):
        a = radians(a); cam.location = (4.2 * sin(a), -4.2 * cos(a), 1.35); cam.rotation_euler = (mathutils.Vector((0, 0, .93)) - cam.location).to_track_quat('-Z', 'Y').to_euler(); s.render.filepath = out.replace('.png', f'{i}.png'); bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    rig = json.loads(Path(ARGV[0]).read_text()); b.parts.clear(); b.Q = 1.; robe(); shade(rig); close = list(b.parts); b.parts[:] = []; b.Q = .45; robe()
    for q in b.parts: q['fine'] = 2
    shade(rig); b.parts[:0] = close
    q = next(p for p in b.parts if p['socket'] == 'Body Top'); r = q['rows']; t = q['idx'].reshape(-1, 3)[0]; CLOCK = bool(np.cross(r[t[1]][:3] - r[t[0]][:3], r[t[2]][:3] - r[t[0]][:3]) @ r[t[0]][3:6] > 0)
    where = next(np.array(s['M']) for s in rig['sockets'] if s['name'].endswith('Body Top')); inv = np.linalg.inv(where)
    words = dict(number=dict(chest=patch(where, inv, -.175, 1.020, .150, .130, False), back=patch(where, inv, 0., .985, .270, .210, True)))
    with tempfile.NamedTemporaryFile('w', suffix='.json', delete=False) as f: f.write(json.dumps(words))
    b.ARGV = [ARGV[0], f.name]; b.OUT = Path(ARGV[1]); b.write(rig); os.unlink(f.name)
    if '--peek' in ARGV: peek(rig, ARGV[ARGV.index('--peek') + 1], words)
