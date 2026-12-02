"""Bake the runtime flame cross-sections and a tileable charcoal fissure map."""
import math
import struct
import zlib
from functools import lru_cache
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / 'Mod' / 'FireArt'
COLS, ROWS = 8, 6
WIDTH, HEIGHT = 64, 112


def png(name, width, height, pixels):
    def chunk(kind, data):
        return (struct.pack('>I', len(data)) + kind + data
                + struct.pack('>I', zlib.crc32(kind + data)))
    scan = b''.join(b'\0' + pixels[i:i + width * 4] for i in range(0, len(pixels), width * 4))
    header = struct.pack('>2I5B', width, height, 8, 6, 0, 0, 0)
    (OUT / name).write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', header)
                             + chunk(b'IDAT', zlib.compress(scan, 9)) + chunk(b'IEND', b''))


def clamp(v):
    return max(0, min(1, v))


def ramp(lo, hi, v):
    f = clamp((v - lo) / (hi - lo))
    return f * f * (3 - 2 * f)


@lru_cache(None)
def grain(x, y):
    h = (x * 374761393 + y * 668265263) & 0xffffffff
    h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff
    return ((h ^ (h >> 16)) & 65535) / 65535


def noise(x, y, period):
    ix, iy = math.floor(x), math.floor(y)
    fx, fy = ramp(0, 1, x - ix), ramp(0, 1, y - iy)
    a = grain(ix, iy % period) * (1 - fx) + grain(ix + 1, iy % period) * fx
    b = grain(ix, (iy + 1) % period) * (1 - fx) + grain(ix + 1, (iy + 1) % period) * fx
    return a + (b - a) * fy


def mix(a, b, t):
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def heat_color(heat):
    stops = ((0, (163, 43, 9)), (.36, (238, 83, 15)), (.64, (255, 151, 36)),
             (.86, (255, 202, 83)), (1, (255, 247, 205)))
    for (lo, a), (hi, b) in zip(stops, stops[1:]):
        if heat <= hi:
            return mix(a, b, (heat - lo) / (hi - lo))
    return stops[-1][1]


def candle(x, y):
    # Transparent fuel at the wick, a short blue mantle and a luminous wax-vapour core.
    r = abs(x + .025 * math.sin(y * 8))
    body = math.exp(-2.9 * r ** 2) * (1 - ramp(.82, 1, r))
    mantle = (1 - ramp(.075, .24, y)) * (.36 + .64 * ramp(.05, .55, r))
    hot_core = math.exp(-8 * r * r - ((y - .37) / .24) ** 2)
    heat = clamp(.92 - .56 * r ** 1.4 - .20 * y + .20 * hot_core + .08 * math.sin(math.pi * y))
    color = mix(heat_color(heat), (90, 140, 227), mantle)
    alpha = body * (.87 - .36 * mantle) * ramp(0, .065, y) * (1 - ramp(.89, 1, y))
    alpha *= 1 - .62 * (1 - ramp(.09, .28, y)) * (1 - ramp(.08, .66, r))
    return (*color, round(255 * alpha))


def wood(x, y, t):
    # A broad plume carries smaller folds upward. Periodic noise along the flow
    # closes the film loop at the same speed and shape as the intervening frames.
    plume = noise(4.6 + 1.7 * x, y * 3.0 - 8 * t, 8) - .5
    fold = noise(15 + 3.7 * x + plume, y * 5.6 - 14 * t, 14) - .5
    fine = noise(37 + 6.2 * x, y * 9.4 - 21 * t, 21) - .5
    drift = (.07 + .77 * y) * plume + (.04 + .26 * y) * fold
    r = abs(x - drift)
    shell = .78 - .22 * y + .26 * plume + .19 * fold
    edge = 1 - ramp(shell - .24, shell + .085, r)
    # Narrow luminous folds turn and separate within a cooler, transparent envelope.
    inside = x - drift + .35 * fold - .09 * math.sin(8.3 * y + 2 * math.pi * t)
    inner = math.exp(-inside * inside / (.036 + .045 * (1 - y)))
    core = math.exp(-((y - .28) / .27) ** 2) * inner
    ridge = math.exp(-((inside + .24 + .13 * plume) / .10) ** 2)
    filament = ridge * ramp(.12, .38, y) * (1 - ramp(.58, .97, y))
    heat = clamp(.54 + .24 * (1 - r) + .46 * plume + .23 * fold - .31 * y
                 + .56 * core + .24 * filament)
    # Pinched transparent gaps separate hot sheets near the tip.
    gap = ramp(.31, .82, y) * ramp(.02, .39, -fold - .26 * plume - .16 * fine)
    alpha = edge * (.63 + .22 * plume + .27 * core + .14 * filament) * (1 - .96 * gap)
    alpha *= ramp(0, .105, y) * (1 - ramp(.78 + .09 * plume, 1, y))
    alpha *= 1 - .51 * (1 - ramp(.07, .30, y)) * (1 - ramp(.14, .78, r))
    return (*heat_color(heat), round(255 * clamp(alpha)))


def coal(size=128):
    pixels, char = bytearray(), bytearray()
    # Periodic cellular boundaries make hairline hot cracks between blackened scales.
    for row in range(size):
        for col in range(size):
            x, y = col / size * 6, row / size * 6
            ix, iy = int(x), int(y)
            samples = []
            for j in range(iy - 1, iy + 2):
                for i in range(ix - 1, ix + 2):
                    gx, gy = i % 6, j % 6
                    dx = i + .14 + .72 * grain(gx, gy) - x
                    dy = j + .14 + .72 * grain(gx + 23, gy) - y
                    samples.append(dx * dx + dy * dy)
            a, b = sorted(samples)[:2]
            gap = math.sqrt(b) - math.sqrt(a)
            grain_value = grain(col % size, row % size)
            hot = (1 - ramp(.01, .23, gap)) * (.60 + .40 * grain_value)
            patch = (.48 + .24 * math.cos(2 * math.pi * x / 6)
                     + .18 * math.sin(2 * math.pi * (x + y) / 6))
            ash = mix((31, 24, 22), (77, 64, 53), patch * grain_value)
            pixels.extend((*mix(ash, (246, 89, 18), hot * (.47 + .53 * patch)), 255))
            # Burnt wood has only a scattering of live seams between the ashy scales.
            char.extend((*mix(ash, (218, 77, 17), hot * patch ** 2), 255))
    png('Coals.png', size, size, pixels)
    png('Char.png', size, size, char)


def bake():
    OUT.mkdir(exist_ok=True)
    w, h = 64, 96
    pixels = bytearray()
    for row in range(h):
        for col in range(w):
            pixels.extend(candle(2 * (col + .5) / w - 1, 1 - (row + .5) / h))
    png('Candle.png', w, h, pixels)
    stride = COLS * WIDTH * 4
    atlas = bytearray(stride * ROWS * HEIGHT)
    for frame in range(COLS * ROWS):
        for row in range(HEIGHT):
            y = 1 - (row + .5) / HEIGHT
            start = (frame // COLS * HEIGHT + row) * stride + frame % COLS * WIDTH * 4
            strip = bytearray()
            for col in range(WIDTH):
                strip.extend(wood(2 * (col + .5) / WIDTH - 1, y, frame / (COLS * ROWS)))
            atlas[start:start + len(strip)] = strip
    png('Wood.png', COLS * WIDTH, ROWS * HEIGHT, atlas)
    coal()


if __name__ == '__main__':
    bake()
