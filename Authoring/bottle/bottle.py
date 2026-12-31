"""The bottle of sparkling wine: turned glass with a true hollow, foil, wire, cork and labels, made of arithmetic (no scan, no outside model).
   python3 bottle.py [--show DIR]   writes Mod/Drinks/Bottle.glb (the hollow as a table in asset.extras); with --show also bare arrays and the paint for a show scene.
"""
import argparse, io, json, math, struct, pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
here = pathlib.Path(__file__).resolve().parent; mod = here.parents[1]/'Mod'
rng = np.random.default_rng(29)
OUT = [(0,.0440),(.0012,.0480),(.005,.0508),(.012,.0520),(.10,.0520),(.190,.0520),(.208,.0514),(.228,.0486),(.246,.0428),(.262,.0348),(.277,.0268),(.292,.0212),(.310,.0177),(.328,.0159),(.3385,.0152),(.3395,.0176),(.3440,.0181),(.3490,.0176),(.3500,.0154),(.3560,.0152),(.3580,.0140)]
IN = [(.0240,.0),(.0215,.0180),(.0175,.0330),(.0190,.0420),(.0260,.0472),(.040,.0484),(.10,.0484),(.190,.0484),(.208,.0477),(.228,.0448),(.246,.0390),(.262,.0310),(.277,.0230),(.292,.0174),(.310,.0140),(.328,.0122),(.3580,.0116)]
def smooth(pts, n):
    p = np.array(pts, float); d = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]; t = np.linspace(0, d[-1], n); h = np.diff(d)[:, None]; s = np.diff(p, axis=0)/h
    m = np.vstack([s[:1], (s[:-1]*h[1:]+s[1:]*h[:-1])/(h[1:]+h[:-1]), s[-1:]]); m[1:-1][(s[:-1]*s[1:]) <= 0] = 0   # no bump of its own
    i = np.clip(np.searchsorted(d, t, 'right')-1, 0, len(d)-2); u = ((t-d[i])/(d[i+1]-d[i]))[:, None]; H = (d[i+1]-d[i])[:, None]
    return (2*u**3-3*u**2+1)*p[i]+(u**3-2*u**2+u)*H*m[i]+(3*u**2-2*u**3)*p[i+1]+(u**3-u**2)*H*m[i+1]
def radius(pts, y):
    p = np.array(sorted((a, b) for a, b in pts if b > 0 and a >= .0175)); return np.interp(y, p[:, 0], p[:, 1])
class Mesh:
    def __init__(s, name, paint): s.name, s.paint, s.v, s.n, s.uv, s.f = name, paint, [], [], [], []; s.count = 0
    def grid(s, P, uv, close=True):
        """P[rows, columns, 3]; normals from the surface itself."""
        R, C, _ = P.shape; du = np.gradient(P, axis=0); dv = np.empty_like(P)
        if close: dv = (np.roll(P[:, :-1], -1, 1)-np.roll(P[:, :-1], 1, 1)); dv = np.concatenate([dv, dv[:, :1]], 1)
        else: dv = np.gradient(P, axis=1)
        n = np.cross(du, dv); l = np.linalg.norm(n, axis=2, keepdims=True); n = np.where(l > 1e-14, n/np.maximum(l, 1e-14), [0, 1, 0])
        i = np.arange(R*C).reshape(R, C)+s.count; a, b, c, d = i[:-1, :-1], i[:-1, 1:], i[1:, :-1], i[1:, 1:]
        s.v.append(P.reshape(-1, 3)); s.n.append(n.reshape(-1, 3)); s.uv.append(uv.reshape(-1, 2)); s.f.append(np.stack([a, d, b, a, c, d], -1).reshape(-1, 3)); s.count += R*C
    def done(s): return np.concatenate(s.v), np.concatenate(s.n), np.concatenate(s.uv), np.concatenate(s.f)
def turned(m, prof, seg, bump=None, span=(0, 2*math.pi), uvbox=(0, 0, 1, 1), close=True):
    a = np.linspace(*span, seg+1); y, r = prof[:, 0], prof[:, 1]; A, Y = np.meshgrid(a, y); R = np.repeat(r[:, None], seg+1, 1)
    if bump is not None: R = R+bump(A, Y)
    # Facing outward for a profile that runs upward.
    P = np.stack([R*np.cos(A), Y, R*np.sin(A)], -1); u0, v0, u1, v1 = uvbox
    U = u0+(u1-u0)*(A-span[0])/(span[1]-span[0]); d = np.r_[0, np.cumsum(np.hypot(np.diff(y), np.diff(r)))]; V = np.repeat((v0+(v1-v0)*d/max(d[-1], 1e-9))[:, None], seg+1, 1)
    m.grid(P, np.stack([U, V], -1), close)
def waves(k, amp, seed):
    g = np.random.default_rng(seed); q = [(g.integers(1, 15), g.uniform(20, 420), g.uniform(0, 6.28), g.uniform(.3, 1)) for _ in range(k)]
    return lambda A, Y: amp*sum(w*np.abs(np.sin(n*A+f*Y+p)) for n, f, p, w in q)/k
glass = Mesh('Glass', None)
punt = np.array([(.0200, 0.0001), (.0185, .0120), (.0125, .0240), (.0040, .0360), (.0003, .0415)])
turned(glass, np.vstack([smooth([tuple(x) for x in punt], 12), smooth(OUT, 84)]), 72)
foil = Mesh('Foil', (.86, .66, .26)); crease = waves(22, .0011, 4); long = waves(9, .0009, 8)
fp = smooth([(.2480, .0436), (.262, .0360), (.277, .0280), (.292, .0224), (.310, .0189), (.328, .0172), (.3380, .0170), (.3405, .0192), (.3450, .0198), (.3500, .0200), (.3580, .0203), (.3660, .0204), (.3740, .0188), (.3785, .0140), (.3800, .0075), (.3805, .0002)], 70)
# The lower edge is torn: every column begins at a height of its own.
def torn(A, Y): return crease(A, Y)+long(A, Y*.2)*np.clip((Y-.25)/.02, 0, 1)
turned(foil, fp, 128, torn); P = foil.v[-1].reshape(len(fp), 129, 3); a = np.linspace(0, 2*math.pi, 129); lift = .0045*np.abs(np.sin(7*a+.6))+.0035*np.abs(np.sin(17*a))+.002*np.sin(3*a)
for k in range(8): P[k, :, 1] += lift*(1-k/8)
foil.v[-1] = P.reshape(-1, 3)
label = Mesh('Label', None); lp = np.array([(y, .05235) for y in np.linspace(.062, .168, 14)]); turned(label, lp, 64, span=(math.pi*.5-1.22, math.pi*.5+1.22), uvbox=(1, 1, 0, .28), close=False)
np_ = np.array([(y, radius(OUT, y)+.0006) for y in np.linspace(.206, .238, 14)]); turned(label, np_, 64, span=(math.pi*.5-1.15, math.pi*.5+1.15), uvbox=(1, .25, 0, 0), close=False)
cork = Mesh('Cork', (.73, .56, .36)); grain = waves(30, .0006, 12)
turned(cork, smooth([(.3300, .0002), (.3302, .0105), (.3320, .0114), (.3560, .0116), (.3590, .0150), (.3620, .0176), (.3700, .0180), (.3745, .0160), (.3770, .0100), (.3780, .0002)], 40), 48, grain)
wire = Mesh('Wire', (.80, .80, .78))
def tube(path, r, k=6):
    path = np.array(path); t = np.gradient(path, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True); up = np.where(np.abs(t[:, 1:2]) > .9, [1., 0, 0], [0, 1., 0]); x = np.cross(t, up); x /= np.linalg.norm(x, axis=1, keepdims=True); y = np.cross(x, t)
    a = np.linspace(0, 2*math.pi, k+1); wire.grid(np.stack([path+r*(x*math.cos(q)+y*math.sin(q)) for q in a], 1), np.zeros((len(path), k+1, 2)))
ring = lambda R, y, n=48: [(R*math.cos(q), y+.0004*math.sin(9*q), R*math.sin(q)) for q in np.linspace(0, 2*math.pi, n)]
tube(ring(.0186, .3420), .0007); tube(ring(.0112, .3772), .0006)
for q in range(4):
    b = q*math.pi/2+.3; tube([((.0186-(.0074*max(0, (s-.6)/.4)))*math.cos(b+.10*math.sin(s*9)), .3420+.0352*s+.0010*math.sin(s*3.1), (.0186-(.0074*max(0, (s-.6)/.4)))*math.sin(b+.10*math.sin(s*9))) for s in np.linspace(0, 1, 16)], .0007)
# ---- the label's print
def font(n, s):
    for f in (f'/System/Library/Fonts/Supplemental/{n}', '/System/Library/Fonts/Supplemental/Didot.ttc', '/System/Library/Fonts/Supplemental/Baskerville.ttc'):
        try: return ImageFont.truetype(f, s)
        except OSError: pass
    return ImageFont.load_default()
W = 1024; paper = np.full((W, W, 3), (238, 228, 205), float); fibre = np.asarray(Image.fromarray((rng.random((W//2, W//2))*255).astype('uint8')).resize((W, W), 3).filter(ImageFilter.GaussianBlur(1.2)), float)-127
paper += fibre[..., None]*.10; im = Image.fromarray(np.clip(paper, 0, 255).astype('uint8')); d = ImageDraw.Draw(im); gold, ink, wine = (168, 124, 44), (38, 30, 46), (112, 22, 38)
def star(x, y, r, c, k=8, w=.32):
    d.polygon([(x+(r if i % 2 == 0 else r*w)*math.sin(i*math.pi/k), y-(r if i % 2 == 0 else r*w)*math.cos(i*math.pi/k)) for i in range(2*k)], fill=c)
def text(y, s, f, c, gap=0):
    w = sum(d.textlength(q, font=f)+gap for q in s)-gap; x = W/2-w/2
    for q in s: d.text((x, y), q, font=f, fill=c); x += d.textlength(q, font=f)+gap
H = int(W*.72)
for o, w in ((16, 7), (32, 2)): d.rectangle((o, o, W-o, H-o), outline=gold, width=w)
for x in (58, W-58):
    for y in (58, H-58): star(x, y, 17, gold)
star(W/2, 150, 74, gold); star(W/2, 150, 44, wine, 8, .4)
for k in range(-3, 4):
    if k: star(W/2+k*92, 158+9*k*k, 15-abs(k)*2, gold)
text(262, 'STARLIGHT', font('Didot.ttc', 124), ink, 10); text(402, 'CABARET', font('Didot.ttc', 82), wine, 22)
d.line((230, 512, W-230, 512), fill=gold, width=3); text(530, 'sparkling wine', font('SnellRoundhand.ttc', 72), ink); text(634, 'BRUT   ·   NEW YEAR   ·   75 CL', font('Didot.ttc', 34), ink, 3)
y0 = int(W*.75); d.rectangle((0, y0, W, W), fill=(112, 22, 38)); d.rectangle((0, y0+12, W, y0+20), fill=gold); d.rectangle((0, W-22, W, W-14), fill=gold)
for k in range(-4, 5): star(W/2+k*108, (y0+W)/2, 40 if k == 0 else 20, gold)
paint = im
meshes = [glass, foil, label, cork, wire]
hollow = smooth(IN, 400); lo, hi = .0180, .3520; table = [round(float(radius(IN, lo+(hi-lo)*i/32)), 5) for i in range(33)]
ys = np.linspace(lo, hi, 2001); vol = float(np.trapezoid(math.pi*radius(IN, ys)**2, ys))
print('triangles', {m.name: len(m.done()[3]) for m in meshes}, f'hollow {vol*1e6:.0f} ml, {vol*.9/213e-6:.1f} flutes')
buf = bytearray(); views, accs, gm, mats = [], [], [], []
def put(a, target):
    while len(buf) % 4: buf.append(0)
    views.append(dict(buffer=0, byteOffset=len(buf), byteLength=a.nbytes, target=target)); buf.extend(a.tobytes()); return len(views)-1
for m in meshes:
    v, n, uv, f = m.done(); v, n, uv = v.astype('<f4'), n.astype('<f4'), uv.astype('<f4'); i0 = len(accs)
    accs += [dict(bufferView=put(v, 34962), componentType=5126, count=len(v), type='VEC3', min=v.min(0).tolist(), max=v.max(0).tolist()), dict(bufferView=put(n, 34962), componentType=5126, count=len(n), type='VEC3'), dict(bufferView=put(uv, 34962), componentType=5126, count=len(uv), type='VEC2'), dict(bufferView=put(f.astype('<u2' if len(v) < 65536 else '<u4').ravel(), 34963), componentType=5123 if len(v) < 65536 else 5125, count=f.size, type='SCALAR')]
    mats.append(dict(name=m.name, pbrMetallicRoughness=dict(baseColorFactor=[*(m.paint or (1, 1, 1)), 1], **({'baseColorTexture': {'index': 0}} if m.name == 'Label' else {}))))
    gm.append(dict(name=m.name, primitives=[dict(attributes=dict(POSITION=i0, NORMAL=i0+1, TEXCOORD_0=i0+2), indices=i0+3, material=len(mats)-1)]))
png = io.BytesIO(); paint.save(png, 'JPEG', quality=88); pv = put(np.frombuffer(png.getvalue(), 'u1'), None); views[pv].pop('target')
doc = dict(asset=dict(version='2.0', generator='Authoring/bottle/bottle.py', extras=dict(bottom=lo, top=hi, inner=table, volume=round(vol, 7))), scene=0, scenes=[dict(nodes=list(range(len(gm))))], nodes=[dict(name=g['name'], mesh=i) for i, g in enumerate(gm)], meshes=gm, materials=mats, textures=[dict(source=0)], images=[dict(bufferView=pv, mimeType='image/jpeg')], accessors=accs, bufferViews=views, buffers=[dict(byteLength=len(buf)+(-len(buf) % 4))])
while len(buf) % 4: buf.append(0)
j = json.dumps(doc, separators=(',', ':')).encode(); j += b' '*(-len(j) % 4)
glb = b'glTF'+struct.pack('<II', 2, 28+len(j)+len(buf))+struct.pack('<I', len(j))+b'JSON'+j+struct.pack('<I', len(buf))+b'BIN\0'+bytes(buf)
(mod/'Drinks'/'Bottle.glb').write_bytes(glb); (mod/'Drinks'/'Bottle.json').write_text(json.dumps(dict(source='Authoring/bottle/bottle.py', bottom=lo, top=hi, inner=table, volume=round(vol, 7)))+'\n'); print('Bottle.glb', len(glb)//1024, 'kB')
ap = argparse.ArgumentParser(); ap.add_argument('--show'); a = ap.parse_args()
if a.show:
    o = pathlib.Path(a.show); o.mkdir(parents=True, exist_ok=True); paint.save(o/'label.png')
    for m in meshes:
        v, n, uv, f = m.done(); np.concatenate([v, n, uv], 1).astype('<f4').tofile(o/f'{m.name}.vtx'); f.astype('<i4').tofile(o/f'{m.name}.idx')
