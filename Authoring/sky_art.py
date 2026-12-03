"""The night sky's four pictures, drawn here (numpy; run with Blender's Python, which ships it):

    Blender -b --python Authoring/sky_art.py [-- [PREVIEW_DIR] [only=Lunar surface]]

Writes Mod/SkyArt/{Midwinter sky,Sky aurora,Sky cirrus,Lunar surface}.png, which the client lays over the
map's own small sky textures. The map (and its hash) is not touched.

Mapping of the three shells (see night_sky.shell): column -> bearing a in [-pi, pi), row -> elevation
e = pi/2 - row*1.72/h; in the client that direction is (cos a cos e, sin e, sin a cos e) with x east,
y up, z north, so a = pi/2 is north, where the moon hangs at 0.48 rad.
"""
import sys, zlib, struct, pathlib
import numpy as np

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / 'Mod/SkyArt'
PREVIEW = next((pathlib.Path(x) for x in (sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []) if not x.startswith('only=')), None)
MOON_A, MOON_E = np.pi / 2, .48
LATITUDE, SIDEREAL = np.radians(62.), 5.7  # where and when the stars are taken from: a northern midwinter midnight


def png(path, pixels):
    h, w, c = pixels.shape
    raw = np.concatenate([np.zeros((h, 1), np.uint8), pixels.reshape(h, w * c)], axis=1).tobytes()
    def chunk(tag, b):
        return struct.pack('>I', len(b)) + tag + b + struct.pack('>I', zlib.crc32(tag + b))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2 if c == 3 else 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))
    print(path.name, path.stat().st_size, flush=True)


def lattice(rng, shape):
    return rng.random(shape).astype(np.float32)


def noise3(p, seed, period=None):
    """Value noise at points p (..., 3); period wraps the first axis (for a seamless bearing)."""
    rng = np.random.default_rng(seed)
    table = lattice(rng, (64, 64, 64))
    i = np.floor(p).astype(np.int64); f = (p - i).astype(np.float32); f = f * f * (3 - 2 * f)
    def at(dx, dy, dz):
        x = i[..., 0] + dx
        if period: x = x % period
        return table[x % 64, (i[..., 1] + dy) % 64, (i[..., 2] + dz) % 64]
    x0 = at(0, 0, 0) * (1 - f[..., 0]) + at(1, 0, 0) * f[..., 0]; x1 = at(0, 1, 0) * (1 - f[..., 0]) + at(1, 1, 0) * f[..., 0]
    x2 = at(0, 0, 1) * (1 - f[..., 0]) + at(1, 0, 1) * f[..., 0]; x3 = at(0, 1, 1) * (1 - f[..., 0]) + at(1, 1, 1) * f[..., 0]
    return (x0 * (1 - f[..., 1]) + x1 * f[..., 1]) * (1 - f[..., 2]) + (x2 * (1 - f[..., 1]) + x3 * f[..., 1]) * f[..., 2]


def fbm(p, seed, octaves=5):
    total = 0; amp = .5
    for o in range(octaves):
        total = total + amp * noise3(p * (2 ** o), seed + o * 17); amp *= .5
    return total


def grid(w, h):
    a = -np.pi + 2 * np.pi * (np.arange(w, dtype=np.float32) + .5) / w
    e = np.pi / 2 - (np.arange(h, dtype=np.float32) + .5) * 1.72 / h
    return np.meshgrid(a, e)


def direction(a, e):
    return np.stack([np.cos(a) * np.cos(e), np.sin(e), np.sin(a) * np.cos(e)], -1)


def galactic(a, e):
    """Galactic latitude and longitude of a direction in the client's sky."""
    az = np.arctan2(np.cos(a) * np.cos(e), np.sin(a) * np.cos(e))  # from north, eastward
    sin_dec = np.sin(e) * np.sin(LATITUDE) + np.cos(e) * np.cos(LATITUDE) * np.cos(az)
    dec = np.arcsin(np.clip(sin_dec, -1, 1))
    hour = np.arctan2(-np.sin(az) * np.cos(e), np.sin(e) * np.cos(LATITUDE) - np.cos(e) * np.sin(LATITUDE) * np.cos(az))
    ra = SIDEREAL * np.pi / 12 - hour
    pole_ra, pole_dec = np.radians(192.85948), np.radians(27.12825)
    b = np.arcsin(np.clip(np.sin(dec) * np.sin(pole_dec) + np.cos(dec) * np.cos(pole_dec) * np.cos(ra - pole_ra), -1, 1))
    l = np.radians(122.932) - np.arctan2(np.cos(dec) * np.sin(ra - pole_ra), np.sin(dec) * np.cos(pole_dec) - np.cos(dec) * np.sin(pole_dec) * np.cos(ra - pole_ra))
    return b, l


def panorama(w=4096, h=1536):
    a, e = grid(w, h); d = direction(a, e); rng = np.random.default_rng(3517)
    moon = direction(np.float32(MOON_A), np.float32(MOON_E))
    theta = np.arccos(np.clip(d @ moon, -1, 1))
    up = np.clip(e, 0, None)
    haze = np.exp(-up * 5.2)
    zenith = np.array([5, 8, 21], np.float32); mid = np.array([9, 15, 36], np.float32); low = np.array([40, 50, 78], np.float32)
    t = np.clip(up / 1.2, 0, 1)[..., None]
    sky = mid + (zenith - mid) * t ** .8 + (low - mid) * haze[..., None]
    # The Milky Way: a band along the galactic plane, clumped, with a dark rift down its middle.
    b, l = galactic(a, e)
    p = d * 3.1
    clump = fbm(p * 2.2, 11, 5); rift = fbm(p * 4.0 + 7.3, 29, 4)
    band = np.exp(-(b / .15) ** 2) * (.55 + .45 * np.cos(l)) + .45 * np.exp(-(b / .34) ** 2)
    river = band * (.35 + 1.3 * clump) * (1 - .75 * np.exp(-(b / .035) ** 2) * np.clip(rift * 2.2 - .55, 0, 1))
    river *= np.clip(up * 5, 0, 1) * (1 - .8 * np.exp(-theta / .25))
    sky += (44 * river)[..., None] * np.array([.86, .90, 1.0], np.float32)
    # Faint stars are painted in; the bright ones are separate lights in the client.
    count = 9000
    sa = rng.uniform(-np.pi, np.pi, count * 4); se = np.arcsin(rng.uniform(np.sin(.02), 1, count * 4))
    sb, _ = galactic(sa.astype(np.float32), se.astype(np.float32))
    keep = rng.random(count * 4) < (.22 + .78 * np.exp(-(sb / .22) ** 2))
    sa, se = sa[keep][:count], se[keep][:count]
    power = 26 + 150 * rng.random(len(sa)) ** 5.5
    tint = np.stack([1 - .16 * rng.random(len(sa)), .93 + .05 * rng.random(len(sa)), 1 - .22 * rng.random(len(sa))], -1)
    col = ((sa + np.pi) / (2 * np.pi) * w).astype(np.int64) % w; row = np.clip(((np.pi / 2 - se) / 1.72 * h).astype(np.int64), 0, h - 1)
    fade = np.clip(se * 7, 0, 1)
    for dx, dy, k in ((0, 0, 1.), (1, 0, .34), (-1, 0, .34), (0, 1, .34), (0, -1, .34)):
        strong = (power > 95) | (k == 1.)
        np.add.at(sky, (np.clip(row[strong] + dy, 0, h - 1), (col[strong] + dx) % w), (power[strong] * fade[strong] * k)[:, None] * tint[strong])
    # The far range: two ridges at the foot of the sky, the nearer one dark, the farther one pale with distance;
    # snow on the crests takes the moon, and a hamlet's windows are lit on the near slope.
    ring = np.stack([np.cos(a[0]), np.sin(a[0]), np.zeros(w, np.float32)], -1)
    def ridged(scale, seed):
        n = fbm(ring * scale + 11.3, seed, 5); return 1 - np.abs(2 * n - 1)
    far = .075 + .125 * ridged(3.0, 91) ** 2.3 + .034 * ridged(11.0, 93) ** 1.5; near = .030 + .072 * ridged(5.0, 95) ** 2.0 + .022 * ridged(17.0, 97) ** 1.5
    moonward = .5 + .5 * np.cos(a[0] - MOON_A)
    for crest, rock, snow, veil, seed in ((far, (22, 28, 50), (88, 100, 140), .34, 101), (near, (9, 12, 26), (62, 73, 108), .10, 103)):
        depth = (crest[None, :] - e) / np.maximum(crest[None, :], 1e-3)
        inside = e < crest[None, :]
        line = .07 + .30 * fbm(np.stack([np.cos(a) * 14, np.sin(a) * 14, e * 90], -1), seed, 4) ** 1.5
        cap = np.clip((line - depth) * 22, 0, 1) * (.40 + .60 * moonward[None, :])
        face = np.array(rock, np.float32) + (np.array(snow, np.float32) - np.array(rock, np.float32)) * cap[..., None]
        face = face * (1 - veil) + low * veil
        face += (low - face) * np.clip(1 - np.clip(e, 0, None) * 26, 0, 1)[..., None] * .55
        sky = np.where(inside[..., None], face, sky)
    field = np.array([34, 42, 68], np.float32)
    sky = np.where((e < 0)[..., None], field + (low - field) * np.exp(e * 14)[..., None], sky)
    for bearing, spread, lamps in ((-2.2, .05, 16), (-.55, .035, 9), (.65, .03, 7), (2.85, .045, 12)):
        la = bearing + rng.normal(0, spread, lamps); col = ((la + np.pi) / (2 * np.pi) * w).astype(np.int64) % w
        le = near[col] * rng.uniform(.30, .72, lamps); row = np.clip(((np.pi / 2 - le) / 1.72 * h).astype(np.int64), 0, h - 1)
        warm = np.array([255, 186, 96], np.float32) * rng.uniform(.55, 1, lamps)[:, None]
        sky[row, col] = warm; sky[row, (col + 1) % w] = sky[row, (col + 1) % w] * .5 + warm * .5
    # Ordered dither instead of grain: no banding in the dark gradient, and the file still packs well.
    bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16 - .47
    sky += np.tile(bayer, (h // 4, w // 4))[..., None]
    return np.clip(sky, 0, 255).astype(np.uint8)


def aurora(w=4096, h=1024):
    a, e = grid(w, h); circle = np.stack([np.cos(a) * 3.2, np.sin(a) * 3.2], -1)
    total = np.zeros((h, w), np.float32); colour = np.zeros((h, w, 3), np.float32)
    green = np.array([70, 255, 150], np.float32); teal = np.array([60, 215, 200], np.float32); violet = np.array([165, 80, 235], np.float32); rose = np.array([255, 110, 170], np.float32)
    # Three curtains at different heights; each is alive along part of the horizon only, mostly to the north.
    for k, (base, reach, north, power) in enumerate(((.42, .50, .9, 1.0), (.62, .62, .6, .78), (.86, .46, .25, .55))):
        ridge = base + .10 * np.sin(2 * a + k * 1.9) + .055 * np.sin(5 * a + k * 4.1 + 1.2 * np.sin(3 * a)) + .03 * np.sin(11 * a + k)
        where = np.concatenate([circle * (1.3 + .4 * k), np.full((h, w, 1), 5.5 * k, np.float32)], -1)
        alive = np.clip(fbm(where, 41 + k * 7, 4) * 3.0 - 1.30 + north * .62 * np.cos(a - np.pi / 2), 0, 1) ** 1.2 * (.5 + .5 * np.cos(a - np.pi / 2 - .25 * k)) ** 1.4
        dd = e - ridge
        body = np.where(dd < 0, np.exp(dd * 55), .20 * np.exp(-dd / (reach * .50)) + .80 * np.exp(-dd / (reach * .20))) * np.clip((1.02 - e) / .34, 0, 1)
        # Rays: fine irregular pleats, hardly visible in the bright hem, plain in the long skirt above it.
        fine = np.concatenate([circle * 20, (dd * 1.4 + k * 9.0)[..., None]], -1); wide = np.concatenate([circle * 5.5, (dd * .8 + k * 3.0)[..., None]], -1)
        pleat = np.clip(noise3(fine, 61 + k) * 1.5 - .25, 0, 1) ** 1.6 * (.45 + .9 * noise3(wide, 73 + k))
        rays = 1 + (pleat * 1.9 - 1) * np.clip(dd * 7 + .12, 0, 1)
        strength = power * alive * body * np.clip(rays, .04, 2.2)
        height = np.clip(dd / reach, 0, 1)[..., None]
        shade = np.where(height < .22, green + (teal - green) * (height / .22), teal + (violet - teal) * np.clip((height - .22) / .40, 0, 1))
        # A thin rose fringe under the hem of the strongest curtain.
        shade = np.where((dd < 0)[..., None], green + (rose - green) * np.clip(-dd * 38, 0, 1)[..., None] * (1. if k == 0 else .3), shade)
        colour += shade * strength[..., None]; total += strength
    alpha = np.clip(total, 0, 1.25) / 1.25
    alpha = alpha ** .9 * np.clip((e - .10) * 9, 0, 1) * 168
    rgb = colour / np.maximum(total, 1e-4)[..., None]
    # Colour is kept in coarse steps and flat where nothing shows: the picture packs to a third.
    rgb = np.where((alpha < 1)[..., None], green, np.round(rgb / 6) * 6); alpha = np.round(alpha / 2) * 2
    return np.clip(np.concatenate([rgb, alpha[..., None]], -1), 0, 255).astype(np.uint8)


def cirrus(w=4096, h=1024):
    a, e = grid(w, h)
    # Long thin streaks: the noise is stretched along the horizon and wraps round it.
    p = np.stack([np.cos(a) * 2.4, np.sin(a) * 2.4, e * 9.5], -1)
    warp = fbm(p * .7 + 3.1, 5, 3)
    q = np.stack([np.cos(a) * 5.0 + warp * 1.4, np.sin(a) * 5.0 - warp * 1.4, e * 26 + warp * 5], -1)
    wisp = fbm(q, 9, 5); patch = fbm(p * .55 + 9.0, 13, 3)
    cover = np.clip(wisp * 2.4 - .92, 0, 1) * np.clip(patch * 3.2 - 1.42, 0, 1)
    band = np.exp(-((e - .34) / .26) ** 2) * np.clip(e * 9, 0, 1)
    alpha = np.round(np.clip(cover * band * 120, 0, 52) / 2) * 2
    light = (.72 + .5 * wisp)[..., None]
    rgb = np.where((alpha < 1)[..., None], np.float32(100), np.round(np.array([96, 108, 142], np.float32) * light / 6) * 6)
    return np.clip(np.concatenate([rgb, alpha[..., None]], -1), 0, 255).astype(np.uint8)


def lunar(n=1024):
    """The near side of the Moon as it is: NASA's LRO colour map (CGI Moon Kit, Scientific Visualization
    Studio, public domain) projected onto a disc: a full moon, evenly lit. MOON_MAP may name a larger
    copy of the map than the one kept here."""
    import bpy, os
    source = os.environ.get('MOON_MAP') or str(ROOT / 'Authoring/sky/lroc_color_poles_1k.jpg')
    image = bpy.data.images.load(source)
    image.colorspace_settings.name = 'Non-Color'  # the file's own values, not scene-linear ones
    w, h = image.size
    world = np.array(image.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1, :, :3]
    v, u = np.meshgrid(1 - 2 * (np.arange(n, dtype=np.float32) + .5) / n, 2 * (np.arange(n, dtype=np.float32) + .5) / n - 1, indexing='ij')
    r2 = u * u + v * v; nz = np.sqrt(np.clip(1 - r2, 0, 1))
    lat = np.arcsin(np.clip(v, -1, 1)); lon = np.arctan2(u, np.maximum(nz, 1e-6))
    # The map is plate carree with longitude 0 (the middle of the near side) at its centre.
    x = (lon / (2 * np.pi) + .5) * w - .5; y = (.5 - lat / np.pi) * h - .5
    x0 = np.floor(x).astype(np.int64); y0 = np.clip(np.floor(y).astype(np.int64), 0, h - 2); fx = (x - x0)[..., None]; fy = (y - y0)[..., None]
    sample = (world[y0, x0 % w] * (1 - fx) + world[y0, (x0 + 1) % w] * fx) * (1 - fy) + (world[y0 + 1, x0 % w] * (1 - fx) + world[y0 + 1, (x0 + 1) % w] * fx) * fy
    # The map is a dark grey thing (the Moon is as dark as asphalt); in the sky it is the brightest there is.
    low, high = np.percentile(sample[r2 < .9], [1, 99.7])
    surface = np.clip((sample - low * .55) / (high - low * .55), 0, 1) ** .82
    # Bright: even its dark seas are light against the night.
    surface = .34 + .66 * surface
    # Full, and evenly lit as a full moon is: only a little darker towards the very edge.
    light = .88 + .12 * np.sqrt(nz)
    rgb = surface * light[..., None] * np.array([252, 249, 240], np.float32)
    # A soft edge, for the client's moon disc.
    edge = np.clip((1 - np.sqrt(r2)) * n / 2 / 1.6, 0, 1)
    return np.clip(np.concatenate([rgb, (edge * 255)[..., None]], -1), 0, 255).astype(np.uint8)


if __name__ == '__main__':
    OUT.mkdir(exist_ok=True)
    only = [x for x in sys.argv[sys.argv.index('--') + 1:] if x.startswith('only=')] if '--' in sys.argv else []
    makers = {'Midwinter sky': panorama, 'Sky aurora': aurora, 'Sky cirrus': cirrus, 'Lunar surface': lunar}
    if only:
        makers = {k: f for k, f in makers.items() if k in only[0][5:].split(',')}
    art = {name: make() for name, make in makers.items()}
    for name, pixels in art.items():
        png(OUT / (name + '.png'), pixels)
    if PREVIEW and len(art) == 4:
        PREVIEW.mkdir(parents=True, exist_ok=True)
        sky = art['Midwinter sky'].astype(np.float32)
        for layer in ('Sky aurora', 'Sky cirrus'):
            veil = art[layer].astype(np.float32); rows = np.clip((np.arange(sky.shape[0]) * veil.shape[0] / sky.shape[0]).astype(int), 0, veil.shape[0] - 1)
            veil = veil[rows]; alpha = veil[..., 3:] / 255; sky = sky * (1 - alpha) + veil[..., :3] * alpha
        png(PREVIEW / 'sky-layers.png', np.clip(sky[::2, ::2], 0, 255).astype(np.uint8))
        png(PREVIEW / 'moon.png', art['Lunar surface'][::2, ::2, :3])
        pan = art['Midwinter sky']; png(PREVIEW / 'pan-north.png', pan[300:1100, 2472:3672]); png(PREVIEW / 'pan-south.png', pan[300:1100, 424:1624]); png(PREVIEW / 'pan-foot.png', pan[1136:1536, 300:1900]); png(PREVIEW / 'pan-top.png', pan[0:500:1, 0:4096:3])
