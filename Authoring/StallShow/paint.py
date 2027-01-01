"""The printed sheets of the four show pieces: drawn as SVG here (headless Chrome sets them), paper fibres and creases computed.
Nothing comes from outside but the mod's own open fonts (Mod/FestiveFonts).

    python3 Authoring/StallShow/paint.py Mod/StallShow [lantern|label|card ...]"""
import base64, heapq, math, random, subprocess, sys, tempfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

TAU = 2 * math.pi
ROOT = Path(__file__).resolve().parents[2]
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
FONTS = {"Ruslan": "RuslanDisplay-Regular", "Lobster": "Lobster-Regular", "Marck": "MarckScript-Regular", "Playfair": "PlayfairDisplaySC-Bold", "Narrow": "PT_Sans-Narrow-Web-Bold", "Yeseva": "YesevaOne-Regular", "Neucha": "Neucha"}


def render(svg, w, h, name, large=False):
    """An SVG as an RGBA picture, twice as large and then shrunk (large: left as it is)."""
    face = "".join("@font-face{font-family:%s;src:url(data:font/ttf;base64,%s)}" % (k, base64.b64encode((ROOT / "Mod/FestiveFonts" / (v + ".ttf")).read_bytes()).decode()) for k, v in FONTS.items() if "'%s'" % k in svg or '"%s"' % k in svg)
    with tempfile.TemporaryDirectory(prefix="show-paint-") as t:
        page, shot = Path(t) / "p.html", Path(t) / "p.png"
        page.write_text("<!doctype html><meta charset=utf-8><style>%s*{margin:0}body{width:%dpx;height:%dpx;overflow:hidden;background:transparent}</style><svg xmlns='http://www.w3.org/2000/svg' width='%d' height='%d' viewBox='0 0 %d %d'>%s</svg>" % (face, w, h, w, h, w, h, svg))
        subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=2", "--default-background-color=00000000", "--user-data-dir=" + t + "/u", "--window-size=%d,%d" % (w, h), "--virtual-time-budget=4000", "--screenshot=" + str(shot), page.as_uri()], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
        im = Image.open(shot).convert("RGBA"); print("SET", name, im.size); return im if large else im.resize((w, h), Image.LANCZOS)


def ink(im):  # how much of a layer drawn in black lies there
    return np.asarray(im)[..., 3].astype(np.float32) / 255


# ---- pieces of drawing
def poly(p, extra=""): return "<path d='M%sZ' %s/>" % ("L".join("%.1f %.1f" % tuple(q) for q in p), extra)


def fir(x, y, h, w=None, layers=5, seed=0):
    """Cut out like paper: tiers with drooping points."""
    rng = random.Random(seed); w = w or h * .44; left, right = [], []
    for k in range(layers):
        t0, t1 = k / layers, (k + 1) / layers; a = w / 2 * (t1 ** .92) * (1 + rng.uniform(-.05, .05)); b = a * .56; yy = y - h + h * .93 * t1
        left += [(x - a, yy + h * .022), (x - b, yy - h * .012)]; right += [(x + a, yy + h * .022), (x + b, yy - h * .012)]
    pts = [(x, y - h)] + right[:-1] + [(x + w * .05, y - h * .07), (x + w * .05, y), (x - w * .05, y), (x - w * .05, y - h * .07)] + left[:-1][::-1]
    return poly(pts)


def flake(x, y, r, arms=6, turn=0, w=None, kind=0):
    """A snowflake of strokes, with twigs."""
    w = w or r * .075; s = "<g transform='translate(%.1f %.1f) rotate(%.1f)' stroke='#000' stroke-width='%.2f' stroke-linecap='round' fill='none'>" % (x, y, turn, w)
    for k in range(arms):
        s += "<g transform='rotate(%.2f)'><path d='M0 0V%.1f'/>" % (360 * k / arms, -r)
        for at, len_ in ((.42, .26), (.64, .30), (.84, .17)) if kind == 0 else ((.34, .16), (.55, .34), (.80, .22)): s += "<path d='M%.1f %.1fL0 %.1fL%.1f %.1f'/>" % (-r * len_ * .8, -r * (at + len_ * .62), -r * at, r * len_ * .8, -r * (at + len_ * .62))
        s += "</g>"
    return s + "<path d='%s' fill='#000' stroke='none'/></g>" % ("M" + "L".join("%.2f %.2f" % (r * .17 * math.sin(math.tau * k / arms), -r * .17 * math.cos(math.tau * k / arms)) for k in range(arms)) + "Z")


def star(x, y, r, points=8, inner=.36, turn=0, extra=""):
    return poly([(x + (r if k % 2 == 0 else r * inner) * math.sin(math.radians(turn) + math.pi * k / points), y - (r if k % 2 == 0 else r * inner) * math.cos(math.radians(turn) + math.pi * k / points)) for k in range(points * 2)], extra)


def robot(x, y, h, arm=0, hat=0, lantern=False):
    """A small semibot from behind the light: legs, belly, head, two eyes left open."""
    u = h; s = "<g transform='translate(%.1f %.1f)'>" % (x, y)
    s += "<path fill-rule='evenodd' d='M%f 0h%fv%fh%fv%fh%fv%f h%fv%f c0 %f %f %f %f %f h%f c%f 0 %f %f %f %f v%fh%fz" % (-.13 * u, .09 * u, -.20 * u, .08 * u, .20 * u, .09 * u, -.20 * u, .03 * u, -.52 * u, -.17 * u, -.08 * u, -.27 * u, -.16 * u, -.27 * u, 0, -.08 * u, -.16 * u, .10 * u, -.16 * u, .27 * u, .52 * u, 0)
    for e in (-.065, .065): s += "M%f %fa%f %f 0 1 0 .01 0z" % (e * u, -.735 * u - .05 * u, .05 * u, .05 * u)
    s += "'/>"
    s += "<path d='M%f %fL%f %f' stroke='#000' stroke-width='%f' stroke-linecap='round'/>" % (.15 * u, -.46 * u, .33 * u, (-.46 - .26 * arm) * u, .06 * u) + "<path d='M%f %fL%f %f' stroke='#000' stroke-width='%f' stroke-linecap='round'/>" % (-.15 * u, -.46 * u, -.30 * u, (-.30 if hat != 2 else -.62) * u, .06 * u)
    if hat == 1: s += "<path d='M%f %fL%f %fQ%f %f %f %fz'/><circle cx='%f' cy='%f' r='%f'/>" % (-.17 * u, -.90 * u, .17 * u, -.90 * u, .12 * u, -1.22 * u, .27 * u, -1.10 * u, .27 * u, -1.09 * u, .045 * u)
    if hat == 2: s += "<rect x='%f' y='%f' width='%f' height='%f'/><rect x='%f' y='%f' width='%f' height='%f'/>" % (-.13 * u, -1.24 * u, .26 * u, .34 * u, -.19 * u, -.95 * u, .38 * u, .05 * u)
    if lantern: yy = (-.46 - .26 * arm) * u; s += "<path d='M%f %fc%f %f %f %f 0 %f h%f c%f %f %f %f 0 %f z'/>" % (.25 * u, yy - .04 * u, -.07 * u, -.12 * u, -.05 * u, -.25 * u, -.27 * u, .16 * u, .05 * u, .02 * u, .07 * u, .15 * u, .27 * u)
    return s + "</g>"


def lamp(x, y, h): return "<path d='M%f %fv%fh%fv%fz'/><path fill-rule='evenodd' d='M%f %fl%f %fh%fl%f %fz M%f %fl%f %fh%fl%f %fz'/><path d='M%f %fl%f %fl%f %fz'/>" % (x - 2, y, -h * .8, 4, h * .8, x - h * .05, y - h * .8, -h * .035, -h * .15, h * .17, -h * .035, h * .15, x - h * .032, y - h * .815, -h * .025, -h * .11, h * .114, -h * .025, h * .11, x - h * .10, y - h * .95, h * .10, -h * .07, h * .10, h * .07)


def windows(x, y, w, h, n, gap=.42, arch=False):
    """Holes: the light comes through them."""
    step = w / n; s = ""
    for k in range(n):
        a, b = x + step * (k + gap / 2), step * (1 - gap)
        s += ("M%.1f %.1fv%.1fa%.1f %.1f 0 0 1 %.1f 0v%.1fz" % (a, y + h, -(h - b / 2), b / 2, b / 2, b, h - b / 2)) if arch else "M%.1f %.1fh%.1fv%.1fh%.1fz" % (a, y, b, h, -b)
        s += "M%.1f %.1fv%.1fh2v%.1fz" % (a + b / 2 - 1, y + (b * .1 if arch else 0), h - (b * .1 if arch else 0), -(h - (b * .1 if arch else 0)))
    return s


def manor(x, y, k):
    """The hall of the estate: two long wings with lit windows, the gable with its star in the middle."""
    s = "<g transform='translate(%.1f %.1f) scale(%.3f)'>" % (x, y, k)
    for sg in (-1, 1):
        a = -330 if sg < 0 else 90; s += "<path fill-rule='evenodd' d='M%d 0v-74h240v74z%s'/>" % (a, windows(a + 10, -58, 220, 40, 7)); s += poly([(sg * 78, -76), (sg * 345, -76), (sg * 318, -112), (sg * 78, -118)]); s += "<path d='M%d -108v-34h20v34z'/>" % (sg * 240 - 10)
        for q in range(9): s += "<circle cx='%f' cy='%f' r='4.4'/>" % (sg * (96 + q * 29), -66 + 6 * math.sin(q * math.pi / 2) ** 2)
    s += "<path fill-rule='evenodd' d='M-92 0v-96L0 -178L92 -96V0z M-26 0v-54a26 26 0 0 1 52 0v54z M-70 -8v-46h26v46z M44 -8v-46h26v46z %s'/>" % ("M" + "L".join("%.1f %.1f" % ((19 if q % 2 == 0 else 7.5) * math.sin(math.pi * q / 8), -112 - (19 if q % 2 == 0 else 7.5) * math.cos(math.pi * q / 8)) for q in range(16)) + "z")
    s += "<path d='M-112 -92L0 -196L112 -92L100 -84L0 -178L-100 -84z'/>"; return s + "</g>"


def tower(x, y, k):
    """The station's clock: five minutes to twelve."""
    s = "<g transform='translate(%.1f %.1f) scale(%.3f)'><path fill-rule='evenodd' d='M-46 0v-150h92v150z %s'/><path fill-rule='evenodd' d='M-60 -150h120v-104h-120z M0 -246a44 44 0 1 0 .01 0z'/><path d='M-72 -254h144L30 -312h-60z M-24 -312h48v-34h-48z M-34 -346h68L0 -408z M-1.6 -406v-34h3.2v34z'/>" % (x, y, k, windows(-34, -120, 68, 92, 2, .4, True))
    return s + "<path d='M0 -202L-17 -231' stroke='#000' stroke-width='6' stroke-linecap='round'/><path d='M0 -202V-228' stroke='#000' stroke-width='8' stroke-linecap='round'/><circle cx='0' cy='-202' r='6'/>" + "".join("<path d='M%.1f %.1fL%.1f %.1f' stroke='#000' stroke-width='%d'/>" % (40 * math.sin(a), -202 - 40 * math.cos(a), 34 * math.sin(a), -202 - 34 * math.cos(a), 5 if q % 3 == 0 else 3) for q in range(12) for a in [q * math.tau / 12]) + "</g>"


def train(x, y, k):
    s = "<g transform='translate(%.1f %.1f) scale(%.3f)'>" % (x, y, k)
    s += "<path fill-rule='evenodd' d='M-20 -26h150v-10a34 34 0 0 0-34-34h-42v-26h-18v26h-34v-40h-52v84z M-14 -96h28v30h-28z'/><path d='M-30 -118h74v8h-74z M40 -96l-8 -30h34l-8 30z M130 -34l34 34h-40v-24h-140v12h100z'/>"
    for c, r in ((8, 18), (52, 18), (100, 13)): s += "<path fill-rule='evenodd' d='M%f -18a%f %f 0 1 0 .01 0z M%f %fa%f %f 0 1 0 .01 0z'/>" % (c, r, r, c, -18 + r * .55, r * .45, r * .45)
    for q in range(3):
        a = -170 - q * 150; s += "<path fill-rule='evenodd' d='M%d -14v-74h138v74z %s'/><path d='M%d -88h150l-10 -14h-130z M%d -22h16v6h-16z'/>" % (a, windows(a + 6, -74, 126, 34, 4, .34), a - 6, a + 136)
        for c in (24, 112): s += "<circle cx='%d' cy='-8' r='12'/>" % (a + c)
    smoke = [(52, -140, 14), (30, -160, 19), (0, -176, 24), (-42, -186, 28), (-92, -196, 30), (-146, -196, 24), (-190, -204, 17)]
    return s + "".join("<circle cx='%d' cy='%d' r='%d' fill-opacity='%.2f'/>" % (a, b, c, .62 - .06 * q) for q, (a, b, c) in enumerate(smoke)) + "</g>"


# ---- the lantern's paper: 2048 round, 1024 from the hoop (below) to the crown (above)
def lantern(out):
    W, H = 2048, 1024; base = 900; red = "<g fill='#000'>"; rng = random.Random(4)
    drift = [(x, base + 13 * math.sin(x / W * math.tau * 3) + 8 * math.sin(x / W * math.tau * 7 + 1)) for x in range(-40, W + 41, 16)]; red += poly(drift + [(W + 40, 978), (-40, 978)])
    for k in range(3): red += "<path d='M0 %dH%d' stroke='#000' stroke-width='%d' %s/>" % (989 + k * 11, W, 3 if k != 1 else 6, "" if k != 1 else "stroke-dasharray='2 14' stroke-linecap='round'")
    def round_(s, x): return s(x) + (s(x - W) if x > W - 420 else "") + (s(x + W) if x < 420 else "")
    red += round_(lambda x: manor(x, base + 6, 1.02), 512) + round_(lambda x: tower(x, base + 8, .78), 1130) + round_(lambda x: train(x, base + 6, .92), 1760)
    for x, h, s in [(80, 220, 1), (142, 150, 2), (24, 130, 3), (905, 240, 4), (968, 170, 5), (850, 135, 6), (1032, 120, 7), (1236, 190, 8), (1290, 250, 9), (1352, 150, 10), (1960, 160, 11), (2010, 240, 12), (1415, 105, 13), (1905, 110, 14)]: red += round_(lambda q: fir(q, base + 12, h, seed=s), x)
    red += lamp(720 + 170, base + 8, 118) + lamp(1212, base + 8, 112) + robot(1040, base + 8, 64, 1, 1, True) + robot(1078, base + 8, 58, .2, 0) + robot(188, base + 8, 66, 1, 2) + robot(228, base + 8, 56, 1.3, 1, True) + "</g>"
    gold = "<g fill='#000'>"
    for k in range(8):  # one great flake on every other gore, a star or a small lantern between
        x = (k + .5) * W / 8
        gold += flake(x, 400, 92, kind=k // 2 % 2, turn=15 * (k % 4)) if k % 2 == 0 else star(x, 410, 58, 8, .30) + star(x, 410, 25, 8, .5, 22.5, "fill='#fff'") + "".join(star(x + dx, 410 + dy, r, 4, .28) for dx, dy, r in ((-74, -58, 17), (70, -70, 13), (62, 64, 18), (-60, 72, 12)))
        for q in range(9): gold += star((k + rng.random()) * W / 8, rng.uniform(250, 720), rng.uniform(5, 11), 4, .28)
        x = k * W / 8; gold += "".join("<circle cx='%.1f' cy='%.1f' r='%.1f'/>" % (x + W / 8 * t, 168 + 46 * math.sin(math.pi * t), 5 + 3 * (q % 2)) for q, t in enumerate(np.linspace(0, 1, 13))) + flake(x + W / 16, 118, 34, w=4.5, kind=1)
    gold += "</g>"
    r, g = ink(render(red, W, H, "lantern red")), ink(render(gold.replace("fill='#fff'", "fill='#000' fill-opacity='.0'"), W, H, "lantern gold"))
    # Mulberry paper: long fibres every way, thicker and thinner like clouds. It goes round without a seam.
    rs = np.random.default_rng(8); S = 2; fib = Image.new("L", (W * S // 2, H * S // 2), 0); d = ImageDraw.Draw(fib); w2, h2 = fib.size
    for _ in range(5200):
        x, y, a, c = rs.random() * w2, rs.random() * h2, rs.random() * math.tau, rs.normal(0, .035); n = int(rs.integers(12, 46)); p = []
        for _ in range(n): p.append((x, y)); x += 4.2 * math.cos(a); y += 4.2 * math.sin(a); a += c + rs.normal(0, .05)
        v = int(rs.integers(26, 120))
        for o in (-w2, 0, w2): d.line([(q[0] + o, q[1]) for q in p], fill=v, width=int(rs.integers(1, 3)))
    fibres = np.asarray(fib.filter(__import__("PIL.ImageFilter", fromlist=["x"]).GaussianBlur(.7)).resize((W, H), Image.BICUBIC)).astype(np.float32) / 255
    def cloud(s, seed): q = ndimage.gaussian_filter(np.random.default_rng(seed).normal(0, 1, (H, W)), (s, s), mode=("nearest", "wrap")); return q / np.abs(q).max()
    thick = np.clip(.36 + .22 * cloud(38, 1) + .16 * cloud(11, 2) + .07 * cloud(3, 3) + .62 * fibres, 0, 1)
    blot = np.clip(1 + .30 * cloud(5, 7) - .25 * fibres, 0, 1.15); red_ = np.clip(r * .94 * blot, 0, 1); gold_ = np.clip(g * (.97 + .05 * cloud(2, 9)), 0, 1)
    save(out / "lantern.jpg", np.stack([thick, red_, gold_], -1)); Image.open(out / "lantern.jpg")
    # Creases: a paper folded flat and pressed, opened again. Sharp folds in two families, small crumples between.
    y, x = np.mgrid[0:H, 0:W].astype(np.float32); height = np.zeros((H, W), np.float32)
    warp = 16 * cloud(46, 21); fold = lambda q, w: np.exp(-np.abs(((q + .5) % 1) - .5) * w)
    height += .9 * fold(y / 128 + warp / 128, 26) * (.6 + .4 * cloud(60, 22)); height += .7 * fold(x / 128 + 9 * cloud(50, 23) / 128, 28)
    cells = np.full((H, W), 9., np.float32); second = cells.copy(); pts = rs.random((260, 2)) * (W, H)
    small = 4; yy, xx = np.mgrid[0:H // small, 0:W // small].astype(np.float32) * small
    c1 = np.full(yy.shape, 1e9, np.float32); c2 = c1.copy()
    for px, py in pts:
        dx = np.abs(xx - px); dx = np.minimum(dx, W - dx); q = np.hypot(dx, yy - py); c2 = np.where(q < c1, c1, np.minimum(c2, q)); c1 = np.minimum(c1, q)
    ridge = ndimage.zoom(np.exp(-(c2 - c1) / 7), small, order=1); height += .8 * ridge + .30 * fibres + .5 * cloud(7, 24)
    save_normal(out / "lantern-n.jpg", ndimage.gaussian_filter(height, 1.0, mode=("nearest", "wrap")), 3.4, shade=1 - .32 * np.clip(ndimage.gaussian_filter(height, 3) - height, 0, 1) * 2)


def save(path, rgb, q=84, half=False):
    im = Image.fromarray((np.clip(rgb, 0, 1) * 255 + .5).astype(np.uint8)); im = im.resize((im.width // 2, im.height // 2), Image.LANCZOS) if half else im
    im.save(path, quality=q, subsampling=0, optimize=True); print("SAVED", path.name, path.stat().st_size)


def save_normal(path, height, strength, shade=None, wrap_y=False, size=None):
    """Unity's normal map: x to the right, y up (the picture's rows go down)."""
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * .5; up = np.roll(height, 1, 0) if wrap_y else np.r_[height[:1], height[:-1]]; dn = np.roll(height, -1, 0) if wrap_y else np.r_[height[1:], height[-1:]]
    n = np.stack([-gx * strength, -(up - dn) * .5 * strength, np.ones_like(height)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); rgb = n * .5 + .5
    if shade is not None: rgb[..., 2] = np.clip(shade, 0, 1)
    save(path, rgb, 86, True)


# ---- the fountain's label: once round the cone (front at a quarter), 2048 x 1024
def label(out, year=None):
    """year: what stands in the gold layer where the year is (year.py leaves it out, or inks all of its place)."""
    W, H = 2048, 1024; f = W / 4; rng = random.Random(12)
    s = "<defs><radialGradient id='g' cx='.25' cy='.56' r='.75' gradientTransform='scale(1 1)'><stop offset='0' stop-color='#2c3f8f'/><stop offset='.55' stop-color='#17235c'/><stop offset='1' stop-color='#0d1338'/></radialGradient><linearGradient id='r' x2='0' y2='1'><stop offset='0' stop-color='#c8283f'/><stop offset='1' stop-color='#8e1430'/></linearGradient></defs><rect width='%d' height='%d' fill='url(#g)'/>" % (W, H)
    gold = ""
    # rays of gold behind the picture, stars everywhere
    def burst(cx, cy, k, col, op=1):
        t = ""
        for q in range(15):  # sheaves that rise, bend over and fall like water
            a = (q - 7) / 7; h = 330 * (1 - .32 * a * a); x1 = a * 250; t += "<path d='M%.1f %.1fC%.1f %.1f %.1f %.1f %.1f %.1f' fill='none' stroke='%s' stroke-opacity='%.2f' stroke-width='%.1f' stroke-linecap='round'/>" % (cx, cy, cx + a * 46 * k, cy - h * 1.05 * k, cx + x1 * .86 * k, cy - h * 1.02 * k, cx + x1 * 1.18 * k, cy - (h * .32 - 70 * abs(a)) * k, col, op, 7 * k)
            for d in range(3): t += star(cx + x1 * (1.22 + .06 * d) * k, cy - (h * .30 - 70 * abs(a) - 34 * (d + 1)) * k, (9 - 2 * d) * k, 4, .3, 0, "fill='%s' fill-opacity='%.2f'" % (col, op))
        return t
    gold += burst(f, 645, 1.06, "#000"); gold += burst(f + W / 2, 560, .55, "#000")
    for _ in range(150):
        x, y = rng.uniform(0, W), rng.uniform(170, 880)
        if abs(x - f) < 350 and 240 < y < 800 or abs(x - f - W / 2) < 260: continue
        gold += star(x, y, rng.choice((6, 8, 11, 16)), rng.choice((4, 4, 8)), .3, rng.uniform(0, 45))
    stripes = "".join(poly([(x, 0), (x + 64, 0), (x + 64 - 60, 100), (x - 60, 100)], "fill='#f3ead6'") for x in range(0, W + 128, 128))
    s += "<rect width='%d' height='100' fill='url(#r)'/>%s" % (W, stripes); gold += "<rect y='96' width='%d' height='14'/><rect y='806' width='%d' height='16'/>" % (W, W)
    s += "<rect y='820' width='%d' height='204' fill='url(#r)'/>" % W
    gold += "".join("<text x='%d' y='%d' font-family=\"'Ruslan'\" font-size='88' text-anchor='middle' letter-spacing='2'>%s</text>" % (x, 934, t) for x, t in ((f, "ЗОЛОТОЙ ФОНТАН"), (f + W / 2, "GOLDEN FOUNTAIN"))) + "".join(star(x, 906, 30, 8, .4) for x in (f - 505, f + 512, (f + W / 2 + 512) % W))
    gold += year if year is not None else "<text x='%d' y='784' font-family=\"'Lobster'\" font-size='136' text-anchor='middle'>2027</text>" % f
    # behind: how to do it, in three pictures (set it in the snow, light it, step back)
    x = f + W / 2; card = "<rect x='%d' y='594' width='420' height='190' rx='18' fill='#f3ead6'/>" % (x - 210)
    for k, (dx, body) in enumerate(((-138, "<path d='M-34 40h68M-14 40l6 -50h16l6 50z' /><path d='M0 -62v34m-10 -12l10 12l10 -12' fill='none' stroke='#8e1430' stroke-width='6'/>"), (0, "<path d='M-34 40h68M-14 40l6 -50h16l6 50z'/><path d='M8 -14q14 -14 24 -4' fill='none' stroke='#23305f' stroke-width='5'/>" + star(38, -24, 16, 8, .4, 0, "fill='#d9581c'")), (138, "<path d='M-44 40h30M-40 40l5 -34h10l5 34z'/>" + star(-29, -20, 20, 8, .4, 0, "fill='#e0a02a'") + robot(28, 40, 74, 1.2).replace("#000", "#23305f")))): card += "<g transform='translate(%d 684)' fill='#23305f' stroke='none'>%s<text x='0' y='78' font-family=\"'Narrow'\" font-size='30' text-anchor='middle'>%d</text></g>" % (x + dx, body, k + 1)
    base = np.asarray(render(s + card, W, H, "label").convert("RGB")).astype(np.float32) / 255; g = ink(render("<g fill='#000'>%s</g>" % gold, W, H, "label gold"))
    rs = np.random.default_rng(3); c = lambda k, seed: (lambda q: q / np.abs(q).max())(ndimage.gaussian_filter(np.random.default_rng(seed).normal(0, 1, (H, W)), k, mode="wrap"))
    wear = np.clip(c(6, 1) * .5 + c(1.2, 2) * .8 - .62, 0, 1) * 1.6; g = g * (1 - np.clip(wear, 0, .8)); gold_col = np.array([1., .70, .27]) * (1 + .06 * c(14, 5))[..., None]
    col = base * (1 + .05 * c(3, 6) + .03 * c(.8, 7))[..., None]; col = col * (1 - g[..., None]) + gold_col * g[..., None]
    save(out / "label.jpg", col, 87); save(out / "label-f.jpg", np.stack([g * .62, .34 + .22 * g + .05 * c(5, 8), g], -1), 86, True)
    grain = .10 * c(1.0, 9) + .22 * c(9, 10) + ndimage.gaussian_filter(g, 1.6) * .9; save_normal(out / "label-n.jpg", grain, 2.6)


# ---- the postcard: the inside (both pages), the back, the foil of all three
def frost(out, n=1024):
    """Ice flowers: feathers of ice climbing from below (v 0). r: when each place freezes (0 first), g: how bright the crystal is there.
    It goes round without a seam; on a bubble its lower edge is the pole the frost starts from."""
    rs = np.random.default_rng(14); N = n * 2; when = np.full((N, N), 9., np.float32); lit = np.zeros((N, N), np.float32); whose = np.zeros((N, N), np.int32); jobs = []; count = [0]
    def feather(x, y, a, long_, born, depth, thick, of=0): count[0] += 1; heapq.heappush(jobs, (born, count[0], x, y, a, long_, depth, thick, of or count[0]))
    for k in range(9): feather((k + rs.uniform(-.3, .3)) / 9 * N, -10, np.pi / 2 + rs.normal(0, .16), N * rs.uniform(.5, 1.05), rs.uniform(0, .10), 0, 5.)
    for k in range(34): y = rs.uniform(.16, .97) * N; feather(rs.uniform(0, N), y, rs.uniform(0, TAU), N * rs.uniform(.16, .38), .12 + y / N * .62, 0, 3.8)
    while jobs:
        born, _, x, y, a, long_, depth, thick, of = heapq.heappop(jobs); steps = int(long_ / 2.); curl = rs.normal(0, .0016) * (1 + depth); px, py = x, y
        for q in range(steps):
            t = q / steps; px += 2. * math.cos(a); py += 2. * math.sin(a); a += curl
            if py >= N - 1 or py < -12: break
            # Where another flower stands already it ends: they meet like fields, and never grow over one another.
            if 0 <= int(py) < N and whose[int(py), int(px) % N] not in (0, of): break
            time = born + q * 2. / N * (.80 if depth == 0 else 1.0); w = thick * (1 - t) ** .7 + .6; r = int(w) + 1; iy, ix = int(py), int(px)
            for dy in range(-r, r + 1):
                yy = iy + dy
                if 0 <= yy < N: xx = np.arange(ix - r, ix + r + 1) % N; d = np.hypot(np.arange(-r, r + 1), dy); hit = d <= w; lit[yy, xx[hit]] = np.maximum(lit[yy, xx[hit]], (1 - (d[hit] / (w + .8)) ** 2) * (1 - .35 * t) * (1 - .12 * depth)); when[yy, xx[hit]] = np.minimum(when[yy, xx[hit]], time); whose[max(0, yy - 5):yy + 6:5, xx[hit]] = of
            if depth < 2 and q > 6 and q % (13 if depth == 0 else 9) == 0:
                for sg in (-1, 1): feather(px, py, a + sg * (1.02 + rs.normal(0, .07)), long_ * (.30 if depth == 0 else .26) * (1 - t) ** .75 * rs.uniform(.75, 1.15), time + .004, depth + 1, thick * .52, of)
    pad = N // 4; far, (iy, ix) = ndimage.distance_transform_edt(np.concatenate([when[:, -pad:], when, when[:, :pad]], 1) > 8, return_indices=True); all_ = np.concatenate([when[:, -pad:], when, when[:, :pad]], 1)
    full = (all_[iy, ix] + far / N * 2.4)[:, pad:-pad]; full = (full - full.min()) / (np.percentile(full, 99.5) - full.min()); veil = np.clip(.30 * np.exp(-far[:, pad:-pad] / 9.) + .10 * np.abs(np.sin(full * 160)), 0, 1)
    both_ = np.stack([np.clip(full, 0, 1), np.clip(np.maximum(lit, veil), 0, 1), np.zeros_like(full)], -1)[::-1]; im = Image.fromarray((both_ * 255).astype(np.uint8)).resize((n, n), Image.LANCZOS); im.save(out / "frost.jpg", quality=78, subsampling=0, optimize=True); print("SAVED frost.jpg", (out / "frost.jpg").stat().st_size)


def covers(out, src="Authoring/StallShow/covers"):
    """The six cover pictures (made with an image model after pictures of the estate, see Mod/ASSETS.md), cut to the card."""
    for k, f in enumerate(sorted((ROOT / src).glob("*.jpg"))[:6]):
        im = Image.open(f).convert("RGB"); w = round(im.height * 1024 / 722); x = (im.width - w) // 2; im = im.crop((x, 0, x + w, im.height)).resize((1024, 722), Image.LANCZOS); a = np.asarray(im).astype(np.float32) / 255; save(out / ("card-%d.jpg" % (k + 1)), a, 82)


def frame(w, h, m, col, n=0):
    """Fir twigs, berries and flakes round a page."""
    s = "<rect x='%d' y='%d' width='%d' height='%d' rx='14' fill='none' stroke='%s' stroke-width='3'/><rect x='%d' y='%d' width='%d' height='%d' rx='8' fill='none' stroke='%s' stroke-width='7'/>" % (m, m, w - 2 * m, h - 2 * m, col, m + 10, m + 10, w - 2 * m - 20, h - 2 * m - 20, col)
    for cx, cy, sx, sy in ((m, m, 1, 1), (w - m, m, -1, 1), (m, h - m, 1, -1), (w - m, h - m, -1, -1)): s += "<g transform='translate(%d %d) scale(%d %d)'>%s</g>" % (cx, cy, sx, sy, flake(44, 44, 40, w=5).replace("#000", col) + "".join(star(96 + 40 * k, 14 + 3 * k, 9 - k, 4, .3, 0, "fill='%s'" % col) + star(14 + 3 * k, 96 + 40 * k, 9 - k, 4, .3, 0, "fill='%s'" % col) for k in range(4)))
    return s


def twig(x, y, len_, ang, seed):
    rng = random.Random(seed); s = "<g transform='translate(%.1f %.1f) rotate(%.1f)' stroke-linecap='round' fill='none'>" % (x, y, ang) + "<path d='M0 0Q%.1f -10 %.1f 0' stroke='#5b4327' stroke-width='5'/>" % (len_ / 2, len_)
    for k in range(int(len_ / 4.2)):
        t = k * 4.2; y0 = -20 * (t / len_) * (1 - t / len_); l = 34 * (1 - .55 * t / len_) * rng.uniform(.8, 1.1)
        for sg in (-1, 1): s += "<path d='M%.1f %.1fl%.1f %.1f' stroke='%s' stroke-width='3'/>" % (t, y0, l * .72, sg * l * .62, rng.choice(("#23543c", "#2f6b4a", "#3b7f58", "#1b4530")))
    return s + "</g>"


def card(out, stamped=None, marked=None):
    """stamped, marked: what stands in place of the year on the stamp and of the last two digits in the postmark (year.py)."""
    W, H = 1024, 722; cream = "#f6ecd8"
    paper = lambda w: "<rect width='%d' height='%d' fill='%s'/>" % (w, H, cream)
    # Left page: the greeting, with two small guests at the fountain; right page: lines to write on.
    s = paper(2 * W); s += "".join(twig(x, y, l, a, q) for q, (x, y, l, a) in enumerate(((60, 86, 230, 8), (60, 86, 190, 62), (964, 86, 230, 172), (964, 86, 190, 118), (58, 640, 200, -14), (966, 640, 200, 194)))) + "".join("<circle cx='%d' cy='%d' r='11' fill='#b3203a'/><circle cx='%d' cy='%d' r='3' fill='#ffd9c9'/>" % (x, y, x - 3, y - 4) for x, y in ((74, 92), (96, 80), (82, 112), (950, 92), (928, 80), (942, 112), (72, 634), (90, 648), (952, 634), (934, 648)))
    g = "<g fill='#000'>" + "<text x='512' y='262' font-family=\"'Lobster'\" font-size='104' text-anchor='middle'>С Новым годом!</text><text x='512' y='336' font-family=\"'Lobster'\" font-size='50' text-anchor='middle'>Happy New Year!</text>" + "".join(star(512 + dx, 388, r, 8, .36) for dx, r in ((0, 17), (-62, 10), (62, 10), (-110, 6), (110, 6)))
    s += "<g fill='#26346b'>" + robot(392, 632, 132, 1.0, 1).replace("#000", "#26346b") + "<g transform='translate(1024 0) scale(-1 1)'>" + robot(392, 632, 124, 1.0, 2).replace("#000", "#7c1c33") + "</g></g><path d='M250 634Q512 618 774 634' stroke='#9fb2cc' stroke-width='6' fill='none' stroke-linecap='round'/><path d='M492 632l10 -56h20l10 56z' fill='#8e1430'/>"
    for q in range(11): a = (q - 5) / 5; g += "<path d='M512 570C%.1f %.1f %.1f %.1f %.1f %.1f' fill='none' stroke='#000' stroke-width='4' stroke-linecap='round'/>" % (512 + a * 14, 570 - 130 * (1 - .3 * a * a), 512 + a * 62, 570 - 128 * (1 - .3 * a * a), 512 + a * 84, 570 - 30 + 26 * abs(a)) + star(512 + a * 88, 552 + 30 * abs(a), 6, 4, .3)
    for k in range(6): y = 250 + k * 72; s += "<path d='M%d %dH%d' stroke='#c9b48c' stroke-width='2.4' stroke-dasharray='1 7' stroke-linecap='round'/>" % (W + 96, y, W + 928)
    g += "<g transform='translate(%d 0)'>%s</g></g>" % (W, frame(W, H, 34, "#000"))
    inside = np.asarray(render(s, 2 * W, H, "card inside").convert("RGB")).astype(np.float32) / 255; gi = ink(render(g, 2 * W, H, "card inside foil"))
    b = paper(W) + "<path d='M512 96V626' stroke='#c9b48c' stroke-width='3'/>" + "".join("<path d='M572 %dH944' stroke='#c9b48c' stroke-width='3'/>" % y for y in (392, 456, 520, 584)) + "<g transform='translate(250 420) scale(.62)' fill='#26346b'>%s</g>" % (manor(0, 0, 1) + fir(-352, 4, 170, seed=2) + fir(356, 4, 190, seed=3))
    stamp = "<g transform='translate(800 80)'><path d='M0 0h144v172h-144z' fill='#8e1430'/>%s<g fill='#f6ecd8'>%s%s%s</g></g>" % ("".join("<circle cx='%d' cy='%d' r='6' fill='%s'/>" % (x, y, cream) for x in range(0, 145, 16) for y in (0, 172)) + "".join("<circle cx='%d' cy='%d' r='6' fill='%s'/>" % (x, y, cream) for y in range(0, 173, 16) for x in (0, 144)), robot(72, 124, 88, 1, 1, True).replace("#000", cream), star(26, 32, 9, 4, .3), stamped if stamped is not None else "<text x='72' y='156' font-family=\"'Yeseva'\" font-size='26' text-anchor='middle'>2027</text>")
    b += stamp + "<g fill='none' stroke='#26346b' stroke-opacity='.72' stroke-width='5'><circle cx='764' cy='176' r='72'/><circle cx='764' cy='176' r='50'/>%s</g><g fill='#26346b' fill-opacity='.78'><text x='764' y='170' font-family=\"'Narrow'\" font-size='27' text-anchor='middle'>31.12.20%s</text>%s<text x='764' y='198' font-family=\"'Narrow'\" font-size='22' text-anchor='middle'>23:55</text></g>" % ("".join("<path d='M%d %dq22 -14 44 0t44 0t44 0'/>" % (560, 140 + 22 * k) for k in range(4)), *(("26", "") if marked is None else ("<tspan fill='none'>26</tspan>", marked)))
    gb = "<g fill='#000'><text x='250' y='560' font-family=\"'Yeseva'\" font-size='38' text-anchor='middle'>STARLIGHT CABARET</text>%s</g>" % "".join(star(250 + dx, 600, r, 8, .36) for dx, r in ((0, 13), (-44, 8), (44, 8)))
    back = np.asarray(render(b, W, H, "card back").convert("RGB")).astype(np.float32) / 255; gb = ink(render(gb, W, H, "card back foil"))
    gc = "<g fill='#000'>%s</g>" % frame(W, H, 26, "#000"); gc = ink(render(gc, W, H, "card cover foil"))
    c = lambda h, w, k, seed: (lambda q: q / np.abs(q).max())(ndimage.gaussian_filter(np.random.default_rng(seed).normal(0, 1, (h, w)), k))
    save(out / "card-inside.jpg", inside * (1 + .035 * c(H, 2 * W, 9, 1) + .03 * c(H, 2 * W, 1.2, 2))[..., None], 86); save(out / "card-back.jpg", back * (1 + .035 * c(H, W, 9, 3) + .03 * c(H, W, 1.2, 4))[..., None], 86)
    wide = np.asarray(Image.fromarray((gi * 255).astype(np.uint8)).resize((2 * W, H))).astype(np.float32) / 255
    foil = np.zeros((H, 2 * W, 3), np.float32); up = lambda a: np.repeat(a, 2, 1); foil[..., 0] = up(gc); foil[..., 1] = wide; foil[..., 2] = up(gb); Image.fromarray((foil * 255).astype(np.uint8)).quantize(64).save(out / "card-foil.png", optimize=True); print("SAVED card-foil.png", (out / "card-foil.png").stat().st_size)


if __name__ == "__main__":
    out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True); todo = sys.argv[2:] or ["lantern", "label", "card", "covers", "frost"]
    for t in todo: {"lantern": lantern, "label": label, "card": card, "covers": covers, "frost": frost}[t](out)
