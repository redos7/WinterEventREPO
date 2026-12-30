"""The Mouse King in Blender: king.npz -> joints with handles to pose him by, and clips made of keys (clips/*.py).

Every joint is drawn as a short stick along +y, so its own axes are the model's: x to his left, y behind him, z up. Turns are in degrees, places in millimetres.
  key('head', {0: (0, 0, 0), 8: (12, 0, -20)})            turn (x: + nods down and forward, y: + tilts to his left, z: + turns to his left)
  key('hips.at', {0: (0, 0, 0), 8: (0, 0, -22)})          place
Feet:  stepL/stepR stand on the floor under the ankle, heelL turns about the heel, ballL about the ball of the foot (the toes stay down). Knees follow.
Paws:  armL, foreL, handL are turned by hand; gripL (0..1) hands them over to palmL (place and turn, on the ground's axes): what he holds or leans on.
Lids:  lids {frame: (upper left, upper right[, lower left, lower right])}: + closes. gaze {frame: (yaw, pitch)}: + to his left, + up, 0 0 straight ahead.
A value may be wrapped: hold(v) stays until the next key, line(v) runs evenly. Everything else eases (auto clamped: an extreme is a rest)."""
import math, pathlib, sys
import bpy
import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector
HERE = pathlib.Path(__file__).resolve().parent
Z = np.load(HERE / 'king.npz'); NAMES = [str(n) for n in Z['names']]; UP = Z['up']; AT = {n: Vector(a) for n, a in zip(NAMES, Z['at'])}; FPS = 30; THINGS = [str(t) for t in Z['things']]


class hold(tuple):
    def __new__(cls, v): return super().__new__(cls, v if isinstance(v, (tuple, list)) else (v,))
class line(hold): pass


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.fps = FPS; data = bpy.data.armatures.new('King'); rig = bpy.data.objects.new('King', data); sc.collection.objects.link(rig); bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode='EDIT'); eb = data.edit_bones
    def bone(name, head, parent=None, tail=None, deform=False):
        b = eb.new(name); b.head = head; b.tail = tail if tail is not None else Vector(head) + Vector((0, .02, 0)); b.roll = 0 if tail is None else b.roll; b.use_deform = deform
        if parent: b.parent = eb[parent]
        return b
    bone('root', (0, 0, 0)); own = {}
    for s, k in (('L', 1), ('R', -1)): own.update({f'thigh{s}': f'h.thigh{s}', f'shin{s}': f'h.shin{s}', f'foot{s}': f'h.ankle{s}', f'toes{s}': f'heel{s}', f'arm{s}': f'h.arm{s}', f'fore{s}': f'h.fore{s}'})
    for n, u in zip(NAMES, UP):
        if n in THINGS: continue
        side = n[-1]
        if n.startswith('thigh'):
            a, b, c = AT['thigh' + side], AT['shin' + side], AT['foot' + side]; bone('h.thigh' + side, a, 'hips', b); bone('h.shin' + side, b, 'h.thigh' + side, c); bone('step' + side, (c.x, c.y, 0), 'root'); bone('heel' + side, (c.x, c.y + .032, 0), 'step' + side); bone('ball' + side, (c.x + (.004 if side == 'L' else -.004), c.y - .036, 0), 'heel' + side); bone('h.ankle' + side, c, 'ball' + side); bone('knee' + side, (b.x * 1.25, b.y - .25, b.z), 'root')
        if n.startswith('arm'):
            a, b, c = AT['arm' + side], AT['fore' + side], AT['hand' + side]; bone('h.arm' + side, a, 'clav' + side, b); bone('h.fore' + side, b, 'h.arm' + side, c); bone('palm' + side, c, 'root'); bone('elbow' + side, (b.x * 2.2, b.y + .22, b.z - .10), 'root')
        bone(n, AT[n], own.get(n) or (NAMES[u] if u >= 0 else 'root'), deform=True)
        if n.startswith('lid'): e = Vector(Z[f'eye.{side}.right']); back = Vector((-e.y, e.x, 0)).normalized(); b = eb[n]; b.tail = b.head + back * .02; b.align_roll(e.cross(back))  # x lies across the eye
    for t in THINGS: bone(t, (0, 0, 0), 'root', deform=True)
    bone('crownAt', AT['crown'], 'root')
    bpy.ops.object.mode_set(mode='POSE'); pb = rig.pose.bones
    for b in pb: b.rotation_mode = 'XYZ'
    for s in 'LR':
        for low, up, aim, pole in (('h.shin', 'h.thigh', 'h.ankle', 'knee'), ('h.fore', 'h.arm', 'palm', 'elbow')):
            c = pb[low + s].constraints.new('IK'); c.name = 'IK'; c.target = c.pole_target = rig; c.subtarget, c.pole_subtarget = aim + s, pole + s; c.chain_count = 2; c.use_stretch = True; pb[low + s].ik_stretch = pb[up + s].ik_stretch = .06; pb[up + s].rotation_mode = pb[low + s].rotation_mode = 'QUATERNION'; c.influence = 1 if low == 'h.shin' else 0
            # the pole's angle: so that nothing moves when everything is at rest
            a, b = data.bones[up + s], data.bones[low + s]; base = b.tail_local - a.head_local; pol = data.bones[pole + s].head_local - a.head_local; proj = lambda v, n: v - n * v.dot(n); y = (a.tail_local - a.head_local).normalized(); x = a.matrix_local.to_3x3().col[0]; ax = base.normalized(); p1, p2 = proj(x, y), proj(pol, ax); c.pole_angle = math.atan2(p1.cross(p2).dot(y), p1.dot(p2)); fit(rig, c, up + s)
        c = pb['hand' + s].constraints.new('COPY_ROTATION'); c.name = 'IK'; c.target = rig; c.subtarget = 'palm' + s; c.influence = 0
    for s in 'LR': pb['eye' + s].rotation_mode = 'QUATERNION'
    return rig


def fit(rig, c, name):
    """Turns the pole's angle until the upper joint lies as at rest."""
    keep = c.influence; c.influence = 1; best = None
    for step in (30, 3, .3):
        mid = c.pole_angle if best is None else best[1]
        for i in range(-12 if step < 30 else -6, 13 if step < 30 else 6):
            c.pole_angle = mid + math.radians(i * step); bpy.context.view_layer.update(); b = rig.pose.bones[name]; d = (b.matrix.to_3x3() - b.bone.matrix_local.to_3x3()); err = sum(x * x for r in d for x in r)
            if best is None or err < best[0]: best = (err, c.pole_angle)
    c.pole_angle = best[1]; c.influence = keep; bpy.context.view_layer.update()


def skin(rig):
    """The skin itself, to look at him in Blender."""
    me = bpy.data.meshes.new('KingSkin'); me.from_pydata(Z['p'].tolist(), [], Z['f'].tolist()); uv = me.uv_layers.new(name='UV'); uv.data.foreach_set('uv', Z['uv'][Z['f'].ravel()].astype(np.float32).ravel())
    for i, k in enumerate(('paint', 'atlas')):
        px = Z[k]; h, w = px.shape[:2]; im = bpy.data.images.new('King ' + k, w, h); im.pixels.foreach_set(np.dstack([px / 255., np.ones((h, w))]).astype(np.float32).ravel()); im.pack(); m = bpy.data.materials.new('King ' + k); m.use_nodes = True; t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = im; m.node_tree.links.new(t.outputs[0], m.node_tree.nodes['Principled BSDF'].inputs['Base Color']); me.materials.append(m)
    me.polygons.foreach_set('material_index', Z['m'].astype(np.int32)); ob = bpy.data.objects.new('KingSkin', me); bpy.context.scene.collection.objects.link(ob); g = [ob.vertex_groups.new(name=n) for n in NAMES]
    for v, (j, w) in enumerate(zip(Z['joint'], Z['weight'])):
        for a, b in zip(j, w):
            if b > 0: g[a].add([v], float(b), 'REPLACE')
    me.shade_smooth(); ob.parent = rig; ob.modifiers.new('Joints', 'ARMATURE').object = rig; return ob


class Clip:
    """One movement: keys on handles, then every frame as the game needs it."""
    def __init__(self, rig, name, frames, loop=False):
        self.rig, self.name, self.frames, self.loop = rig, name, frames, loop; self.act = bpy.data.actions.new(name); self.act.use_fake_user = True; rig.animation_data_create(); self.last = {}
        self.clear()
        slot = self.act.slots.new(id_type='OBJECT', name='King'); layer = self.act.layers.new('Keys'); strip = layer.strips.new(type='KEYFRAME'); self.bag = strip.channelbag(slot, ensure=True); self.slot = slot; rig.animation_data.action = self.act; rig.animation_data.action_slot = slot; self.marks = []; self.down = {}; self.tracks = {}; self.late = (1e9, 0); self.held = {}; self.seen = {}; self.apart = False
    def clear(self):
        """Nothing is left over from another clip: handles at rest, paws free."""
        for b in self.rig.pose.bones: b.location = (0, 0, 0); b.rotation_euler = (0, 0, 0); b.rotation_quaternion = (1, 0, 0, 0)
        for n in ('h.foreL', 'h.foreR', 'handL', 'handR'): self.rig.pose.bones[n].constraints['IK'].influence = 0
    def curve(self, path, i, keys):
        a, k = self.late; keys = [(t + k if t >= a else t, v, how) for t, v, how in keys]; old = self.bag.fcurves.find(path, index=i)
        if old: self.bag.fcurves.remove(old)
        f = self.bag.fcurves.new(path, index=i); f.keyframe_points.add(len(keys))
        for p, (t, v, how) in zip(f.keyframe_points, sorted(keys, key=lambda k: k[0])): p.co = (t, v); p.interpolation = how; p.handle_left_type = p.handle_right_type = 'AUTO_CLAMPED'
        if self.loop: f.modifiers.new('CYCLES')
        f.update()
    # late = (frame, k): every key from this frame on comes k frames later (room made in the middle)
    @staticmethod
    def how(v): return 'LINEAR' if isinstance(v, line) else 'CONSTANT' if isinstance(v, hold) else 'BEZIER'
    def key(self, name, keys, lag=0, gain=1.):
        """Turn or place of one handle. lag: frames later; gain: by how much."""
        place = name.endswith('.at'); b = name[:-3] if place else name; b = 'h.' + b if b[:-1] in ('arm', 'fore') else b; bone = self.rig.pose.bones[b]; rows = {t + lag: (tuple(x * gain for x in v), self.how(v)) for t, v in keys.items()}
        if name in ('fingBL', 'fingBR') and not self.apart: self.key('fingC' + name[-1], keys, lag, gain)  # the outer finger goes with the other one
        if place:
            q = bone.bone.matrix_local.to_3x3().inverted()
            for i in range(3): self.curve(f'pose.bones["{b}"].location', i, [(t, (q @ Vector(v))[i] / 1000, h) for t, (v, h) in rows.items()])
        elif bone.rotation_mode == 'QUATERNION':
            r = bone.bone.matrix_local.to_3x3(); prev = None; out = {}
            for t in sorted(rows):
                v, h = rows[t]; m = Euler([math.radians(x) for x in v]).to_matrix(); q = (r.inverted() @ m @ r).to_quaternion()
                if prev and prev.dot(q) < 0: q.negate()
                prev = q; out[t] = (q, h)
            for i in range(4): self.curve(f'pose.bones["{b}"].rotation_quaternion', i, [(t, q[i], h) for t, (q, h) in out.items()])
        else:
            for i in range(3): self.curve(f'pose.bones["{b}"].rotation_euler', i, [(t, math.radians(v[i]), h) for t, (v, h) in rows.items()])
        return self
    def both(self, name, keys, lag=0, off=0, **k):
        """The same on both sides, mirrored; `off`: the right one so many frames later."""
        self.key(name.replace('*', 'L'), keys, lag, **k); f = (lambda v: (-v[0], v[1], v[2])) if name.endswith('.at') else (lambda v: (v[0], -v[1], -v[2])); return self.key(name.replace('*', 'R'), {t: type(v)(f(v)) for t, v in keys.items()}, lag + off, **k)
    def grip(self, side, keys):
        for b in ('h.fore', 'hand'): self.curve(f'pose.bones["{b}{side}"].constraints["IK"].influence', 0, [(t, v if not isinstance(v, tuple) else v[0], 'BEZIER') for t, v in keys.items()])
        return self
    def lids(self, keys):
        rows = {t: (tuple(v) + (0, 0))[:4] if len(v) < 4 else tuple(v) for t, v in keys.items()}
        for i, (n, k) in enumerate((('lidUL', 1), ('lidUR', 1), ('lidDL', -1), ('lidDR', -1))): self.curve(f'pose.bones["{n}"].rotation_euler', 0, [(t, math.radians(v[i] * k), self.how(keys[t])) for t, v in rows.items()])
        return self
    def gaze(self, keys):
        for s in 'LR':
            g = Vector(Z[f'eye.{s}.gaze']); out = []
            for t, v in sorted(keys.items()): a, b = math.radians(v[0]), math.radians(v[1]); out.append((t, g.rotation_difference(Vector((math.sin(a) * math.cos(b), -math.cos(a) * math.cos(b), math.sin(b)))), self.how(v)))
            for i in range(4): self.curve(f'pose.bones["eye{s}"].rotation_quaternion', i, [(t, q[i], h) for t, q, h in out])
        return self
    def tail(self, keys, lag=2.2, gain=1.12, share=None):
        """A turn handed down the tail from root to tip: each joint a little later and a little more."""
        for i in range(8): self.key(f'tail{i + 1}', keys, lag * i, (share[i] if share else gain ** i * .5))
        return self
    def hold(self, thing, a, b, side, at=(0, 0, 0), turn=(0, 0, 0), soft=0):
        """From frame a to b the thing lies in that paw: at millimetres from the wrist and turned, both in the paw's own axes. Outside such spans it goes by its own handle.
        turn=None: the paw only carries it, where it points is keyed on its own handle. at=None: as it happens to lie there at frame a (the crown, when he takes it off). soft: so many frames to come into and out of it."""
        self.held.setdefault(thing, []).append((a, b, side, at, turn, soft)); return self if thing == 'crown' else self.show(thing, a - soft, b + soft)
    def show(self, thing, a, b): self.seen.setdefault(thing, []).append((a, b)); return self
    def round(self, a, b): self.loops = (a, b); return self  # from a to b it can run round as long as it has to; begin and end belong to it
    def mark(self, frame, what, loud=1.): self.marks.append((frame, what, loud)); return self
    def foot(self, side, spans): self.down[side] = spans; return self
    def track(self, name, keys):
        """A number of its own beside the joints (0..1), eased like the rest."""
        self.rig[name] = 0.; self.curve(f'["{name}"]', 0, [(t, v if not isinstance(v, tuple) else v[0], self.how(v) if isinstance(v, tuple) else 'BEZIER') for t, v in keys.items()]); self.tracks[name] = 1; return self

    def carry(self, t, pb, rest):
        """Where the things are that a paw holds at this moment."""
        out = {}
        for thing, spans in self.held.items():
            for a, b, side, at, turn, soft in spans:
                if not a - soft <= t <= b + soft: continue
                on = side if side in NAMES else 'hand' + side; hand = lambda: pb[on].matrix @ rest[on].inverted() @ Matrix.Translation(AT[on])  # in a paw, or on any other joint (in the crown)
                if side == 'LR' or side in 'lr':  # between both paws, or beside one of them, but in his own axes and not the paw's
                    q = [pb['hand' + x.upper()].matrix.translation for x in side.lower()]; hand = lambda: Matrix.Translation(sum(q, Vector()) / len(q))
                if side == 'own': m = pb['crownAt'].matrix.copy()  # the crown led by its own handle
                elif at is None:
                    key = (thing, a)
                    if key not in self.kept: sc = bpy.context.scene; now = sc.frame_current, sc.frame_subframe; sc.frame_set(a); self.kept[key] = hand().inverted() @ pb[thing].matrix.copy(); sc.frame_set(now[0], subframe=now[1])
                    m = hand() @ self.kept[key]
                elif turn is None: m = Matrix.Translation((hand() @ Matrix.Translation(Vector(at) / 1000)).translation) @ pb[thing].matrix.to_3x3().to_4x4()  # the paw carries it, its own handle turns it
                else: m = hand() @ Matrix.Translation(Vector(at) / 1000) @ Euler([math.radians(x) for x in turn]).to_matrix().to_4x4() @ rest[thing].to_3x3().to_4x4()
                k = 1. if a <= t <= b else 1 - (a - t if t < a else t - b) / max(soft, 1e-6); k = k * k * (3 - 2 * k)
                if k < 1: o = pb[thing].matrix; m = Matrix.Translation(o.translation.lerp(m.translation, k)) @ o.to_quaternion().slerp(m.to_quaternion(), k).to_matrix().to_4x4()
                out[thing] = m
        return out

    def bake(self, sub=1):
        """-> turns [frame, joint, xyzw] against the parent, places [frame, joint, xyz] away from rest, both in the model's axes; the root's own way."""
        self.rig.animation_data.action = None; self.clear(); self.rig.animation_data.action = self.act; self.rig.animation_data.action_slot = self.slot; self.kept = {}; sc = bpy.context.scene; n = (self.frames if self.loop else self.frames + 1) * sub; Q, T, R, X = np.zeros((n, len(NAMES), 4)), np.zeros((n, len(NAMES), 3)), np.zeros((n, 4)), {k: np.zeros(n) for k in self.tracks}; rest = {b: self.rig.data.bones[b].matrix_local for b in NAMES}; pb = self.rig.pose.bones
        S = {k: np.zeros((n, 4)) for k in 'LR'}
        for f in range(n):
            t = f / sub; sc.frame_set(int(t), subframe=t - int(t)); root = pb['root'].matrix; rm = root.to_3x3() @ self.rig.data.bones['root'].matrix_local.to_3x3().inverted(); R[f] = (*root.translation, math.atan2(rm[1][0], rm[0][0])); M, P = {}, {}
            carried = self.carry(t, pb, rest)
            for i, b in enumerate(NAMES):
                m = carried.get(b) or pb[b].matrix; r = (m.to_3x3() @ rest[b].to_3x3().inverted()).to_quaternion().to_matrix(); u = NAMES[UP[i]] if UP[i] >= 0 else None; M[b], P[b] = r, m.translation.copy(); ur, up_at, rest_up = (M[u], P[u], AT[u]) if u else (rm, root.translation, Vector((0, 0, 0))); q = (ur.transposed() @ r).to_quaternion(); q = q if f == 0 or Q[f - 1, i] @ (q.x, q.y, q.z, q.w) >= 0 else -q; Q[f, i] = (q.x, q.y, q.z, q.w); T[f, i] = ur.transposed() @ (P[b] - up_at) - (AT[b] - rest_up)
            for k in X: X[k][f] = self.rig[k]
            for k in 'LR': m = pb['step' + k].matrix; q = m.to_3x3() @ self.rig.data.bones['step' + k].matrix_local.to_3x3().inverted(); v = rm.transposed() @ (m.translation - root.translation); S[k][f] = (*v, math.atan2(q[1][0], q[0][0]) - R[f][3])
        T[np.abs(T) < 2e-5] = 0; down = {s: np.array([any(a <= f / sub <= b for a, b in self.down.get(s, [(0, 1e9)])) for f in range(n)]) for s in 'LR'}
        return dict(name=self.name, fps=FPS * sub, loop=self.loop, turns=Q.astype(np.float32), places=T.astype(np.float32), root=R.astype(np.float32), downL=down['L'], downR=down['R'], stepL=S['L'].astype(np.float32), stepR=S['R'].astype(np.float32), end=np.array(getattr(self, 'end', (0, 0, 0)), np.float32), step=np.float32(getattr(self, 'step', 0)), loops=np.array(getattr(self, 'loops', (0, 0)), np.float32), throw=np.float32(getattr(self, 'throw', 0)), accents=np.array(getattr(self, 'accents', (0, 0)), np.float32), marks=np.array(self.marks, dtype=object), **{'track.' + k: v for k, v in X.items()}, **{'track.' + k: np.array([float(any(a <= f / sub <= b for a, b in v)) for f in range(n)]) for k, v in self.seen.items()})
