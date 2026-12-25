"""Draw the pictures of the notification strips in the style of the loading screen.

Writes Authoring/NoticeArt/*.svg and renders them to Mod/NoticeArt/*.png with headless Chrome
(set CHROME to use another build). The train, wheels, steam and glow come from Mod/LoadingArt.
"""

import base64
import json
import os
import random
import re
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TRAIN = ROOT / "Authoring/LoadingTrain"
SOURCES = ROOT / "Authoring/NoticeArt"
OUTPUT = ROOT / "Mod/NoticeArt"
CHROME = os.environ.get("CHROME", "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome")

# Pixels per strip unit, the strip's size in units and the height of the rail head in it.
P, WIDTH, HEIGHT, RAIL = 4, 340, 48, 43.6
SPRUCE = re.search(r'<g id="spruce">.*?</g>', (TRAIN / "Forest.svg").read_text(), re.S).group(0)
WAGON = (TRAIN / "Wagon.svg").read_text()
FLATCAR = WAGON[WAGON.index("  <!-- The leaf springs"):WAGON.index("</svg>")]


def svg(width, height, body, box=None):
    box = box or f"0 0 {width:g} {height:g}"
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{width:g}" height="{height:g}" viewBox="{box}">\n{body}\n</svg>\n'


def lamp(x, y, size=6):
    return f'<circle class="light" cx="{x:.0f}" cy="{y:.0f}" r="{size:g}" fill="#fff"/>'


def fir(x, base, height, spread=1):
    size = height * P / 108
    return f'<use href="#spruce" transform="translate({x * P:.1f} {base * P:.1f}) scale({size * spread:.3f} {size:.3f})"/>'


def cottage(x, base, wide, chimney=True, roof_fill="#8f8f8f", light='class="light" fill="#fff"'):
    x, base, w = x * P, base * P, wide * P
    wall, roof = w * .5, w * .46
    stack = f'<path fill="#5a5a5a" d="M{x + w * .2:.0f} {base - wall - roof:.0f}h{w * .13:.0f}v{roof:.0f}h-{w * .13:.0f}z"/>' if chimney else ""
    return stack + (f'<path fill="#343434" d="M{x - w / 2:.0f} {base:.0f}v-{wall:.0f}h{w:.0f}v{wall:.0f}z"/>'
                    f'<path fill="{roof_fill}" d="M{x - w * .64:.0f} {base - wall:.0f}L{x:.0f} {base - wall - roof:.0f} {x + w * .64:.0f} {base - wall:.0f}z"/>'
                    f'<path {light} d="M{x - w * .27:.0f} {base - wall * .86:.0f}h{w * .19:.0f}v{wall * .5:.0f}h-{w * .19:.0f}zM{x + w * .08:.0f} {base - wall * .86:.0f}h{w * .19:.0f}v{wall * .5:.0f}h-{w * .19:.0f}z"/>')


def chapel(x, base, high):
    x, base, h = x * P, base * P, high * P
    return (f'<path fill="#3d3d3d" d="M{x - h * .15:.0f} {base:.0f}v-{h * .55:.0f}h{h * .3:.0f}v{h * .55:.0f}z"/><path fill="#8f8f8f" d="M{x - h * .2:.0f} {base - h * .55:.0f}L{x:.0f} {base - h:.0f} {x + h * .2:.0f} {base - h * .55:.0f}z"/>'
            f'{lamp(x, base - h * .42, h * .08)}')


def peak(x, base, high, wide, rock="#3a3a3a", snow="#a2a2a2"):
    x, base, h, w = x * P, base * P, high * P, wide * P
    return (f'<path fill="{rock}" d="M{x - w / 2:.0f} {base:.0f}L{x:.0f} {base - h:.0f} {x + w / 2:.0f} {base:.0f}z"/>'
            f'<path fill="{snow}" d="M{x:.0f} {base - h:.0f}L{x + w * .2:.0f} {base - h * .6:.0f} {x + w * .09:.0f} {base - h * .68:.0f} {x:.0f} {base - h * .54:.0f} {x - w * .08:.0f} {base - h * .66:.0f} {x - w * .2:.0f} {base - h * .6:.0f}z"/>')


def firs(dice):
    x = 62 + dice.uniform(0, 10)
    while x < WIDTH:
        for k in range(dice.choice([1, 2, 3])):
            at, base, high = x + k * dice.uniform(5, 8), dice.uniform(19, 21), dice.uniform(10, 17) * (1.15 if k == 1 else .9)
            yield fir(at, base, high, 1.25)
            yield lamp(at * P, (base - high) * P, 5) + (lamp(at * P + 9, (base - high * .5) * P, 4) if k == 1 else "")
        x += dice.uniform(30, 58)


def village(dice):
    x, k = 66, 0
    while x < WIDTH:
        yield chapel(x, 19, 17.5) if k % 5 == 2 else cottage(x, 18.5, dice.uniform(12, 15), k % 2 == 0)
        x += dice.uniform(15, 21) if k % 3 else dice.uniform(28, 36)
        k += 1


def tent(x, base, high):
    x, base, h = x * P, base * P, high * P
    eaves, top = base - h * .46, base - h
    stripes = "".join(f'<path fill="{"#474747" if k % 2 else "#2a2a2a"}" d="M{x + h * (k * .2 - .5):.0f} {eaves:.0f}L{x:.0f} {top:.0f} {x + h * (k * .2 - .3):.0f} {eaves:.0f}L{x + h * (k * .17 - .255):.0f} {base:.0f}H{x + h * (k * .17 - .425):.0f}z"/>' for k in range(5))
    return stripes + f'<path fill="#6a6a6a" d="M{x - 2:.0f} {top - 16:.0f}h4v20h-4zM{x:.0f} {top - 16:.0f}l22 6 -22 6z"/>'


def garland(dice):
    """Strings of bulbs between masts, over the tops of the fair's tents."""
    x = 60
    while x < WIDTH:
        w = 44
        yield (f'<path fill="#6d6d6d" d="M{(x + 10) * P} {19 * P}L{(x + 22) * P} {8 * P} {(x + 34) * P} {19 * P}z"/><path fill="#2e2e2e" d="M{(x + 17) * P} {19 * P}L{(x + 22) * P} {8 * P} {(x + 27) * P} {19 * P}z"/>')
        yield f'<path fill="#777" d="M{x * P - 3} {3 * P}h6v{16 * P}h-6z"/><path fill="none" stroke="#777" stroke-width="3" d="M{x * P} {4 * P}Q{(x + w / 2) * P} {11 * P} {(x + w) * P} {4 * P}"/>'
        for k in range(1, 6):
            t = k / 6
            at, hang = (x + w * t) * P, (4 + 14 * t * (1 - t)) * P + 6
            yield lamp(at, hang, 7) if k % 2 else f'<circle cx="{at:.0f}" cy="{hang:.0f}" r="5.500" fill="#b4b4b4"/>'
        x += w


def wires(dice):
    """The telegraph line along a railway."""
    x, w = 64, 40
    while x < WIDTH:
        for y in (5, 8.5):
            yield (f'<path fill="none" stroke="#7a7a7a" stroke-width="3" d="M{x * P} {y * P}Q{(x + w / 2) * P} {(y + 3.6) * P} {(x + w) * P} {y * P}"/>'
                   f'<path fill="#a8a8a8" d="M{(x - 4.500) * P} {y * P - 4}h{9 * P}v7h-{9 * P}z"/><path fill="#dcdcdc" d="M{(x - 4.500) * P} {y * P - 12}h7v9h-7zM{(x + 4.500) * P - 7} {y * P - 12}h7v9h-7z"/>')
        yield f'<path fill="#8a8a8a" d="M{x * P - 5} {2.500 * P}h10v{17 * P}h-10z"/>' + lamp(x * P, 13 * P, 6.500)
        x += w


def peaks(dice):
    x = 58
    while x < WIDTH + 20:
        wide = dice.uniform(34, 50)
        yield peak(x + 20, 20, dice.uniform(9, 12), wide * .8)
        yield peak(x, 20, high := dice.uniform(14, 18), wide)
        yield lamp(x * P, (20 - high) * P - 8, 5) + lamp((x + wide * .3) * P, (20 - high * .42) * P, 4.500)
        x += wide * .95


# What stands along the horizon behind the words, and the near things that hide a strip's left end.
HORIZONS = {
    "Forest": (3, firs, lambda: fir(29, RAIL, 38, .95) + fir(8, RAIL, 15, 1.05) + fir(19.5, RAIL, 27)),
    "Village": (8, village, lambda: cottage(27, RAIL, 25, True, "#4c4c4c", 'fill="#141414"') + fir(9, RAIL, 19, 1.05) + fir(37, RAIL, 21)),
    "Fair": (21, garland, lambda: tent(26, RAIL, 34) + fir(7, RAIL, 17, 1.05)),
    "Line": (5, wires, lambda: fir(30, RAIL, 25) + fir(8, RAIL, 15, 1.05) + fir(18, RAIL, 20)),
    "Peaks": (13, peaks, lambda: peak(29, RAIL, 36, 40, "#262626", "#565656") + peak(13, RAIL, 20, 24, "#2e2e2e", "#565656")),
}


LIGHT = r'<(?:path|circle) class="light"[^>]*/>'


def strip(name):
    """The ground with its horizon, the lights on it for the game to colour, and what hides its left end."""
    seed, horizon, near = HORIZONS[name]
    dice = random.Random(seed)
    drawn = "".join(horizon(dice))
    lights, far = "".join(re.findall(LIGHT, drawn)), re.sub(LIGHT, "", drawn)
    ridge, x, y = f"M{4 * P} {RAIL * P}C{14 * P} {RAIL * P} {15 * P} {17 * P} {34 * P} {15.5 * P}", 34, 15.5
    while x < WIDTH:
        nx, ny = x + dice.uniform(38, 62), dice.uniform(14, 16.5)
        ridge += f"C{(x + 16) * P:.0f} {y * P:.0f} {(nx - 16) * P:.0f} {ny * P:.0f} {nx * P:.0f} {ny * P:.0f}"
        x, y = nx, ny
    bank = (f"M{2 * P} {RAIL * P}Q{20 * P} {40.3 * P} {46 * P} {41.6 * P}T{110 * P} {41.2 * P}T{180 * P} {41.8 * P}"
            f"T{260 * P} {41.1 * P}T{WIDTH * P} {41.6 * P}V{RAIL * P}Z")
    ground = f'''<defs>{SPRUCE}
<pattern id="sleepers" width="58" height="19" patternUnits="userSpaceOnUse"><path fill="#4b4b4b" d="M9 5.6h22.500v7.200H9z"/><path fill="#363636" d="M9 10h22.500v2.800H9z"/><path fill="#777" d="M11.200 5.600h2.700v2.700h-2.700zm14.400 0h2.700v2.700h-2.700z"/></pattern>
<linearGradient id="end"><stop offset="0" stop-color="#fff" stop-opacity="0"/><stop offset=".07" stop-color="#fff"/></linearGradient>
<mask id="fade"><rect width="{WIDTH * P}" height="{HEIGHT * P}" fill="url(#end)"/></mask></defs>
{far}
<path fill="#08090b" d="{ridge}V{RAIL * P}Z"/>
<path fill="#353535" d="{bank}"/>
<g mask="url(#fade)"><g transform="translate(0 {RAIL * P - 2:g})"><rect width="{WIDTH * P}" height="19" fill="url(#sleepers)"/><path fill="#747474" d="M0 2H{WIDTH * P}V5.600H0z"/><path fill="#c0c0c0" d="M0 2H{WIDTH * P}V3H0z"/></g></g>'''
    lit = f'''<defs><filter id="halo" x="-5%" y="-50%" width="110%" height="200%"><feGaussianBlur stdDeviation="7"/></filter>
<linearGradient id="end"><stop offset=".02" stop-color="#fff" stop-opacity="0"/><stop offset=".14" stop-color="#fff"/></linearGradient>
<mask id="sky"><rect width="{WIDTH * P}" height="{HEIGHT * P}" fill="#fff"/><path fill="#000" d="{ridge}V{RAIL * P}Z"/></mask></defs>
<g mask="url(#sky)"><g filter="url(#halo)" opacity=".5">{lights}</g>{lights}</g>
<path fill="url(#end)" opacity=".75" d="M0 {RAIL * P:g}H{WIDTH * P}V{RAIL * P + 3:g}H0z"/>'''
    return svg(WIDTH * P, HEIGHT * P, ground), svg(WIDTH * P, HEIGHT * P, lit), svg(48 * P, HEIGHT * P, f"<defs>{SPRUCE}</defs>{near()}")


def wagon(cargo, headroom=0):
    """The loading screen's parcel wagon with something else on board; the rail is 3 units above the lower edge."""
    return svg(232, 208 + 2 * headroom, cargo + "\n" + FLATCAR, f"0 {-headroom} 116 {104 + headroom}")


# The pictures are about 75 pixels wide on the screen, so they are white with black details at least three pixels thick.
# SHADE is the side away from the light, as on the engine; wagons are drawn facing right and mirrored in the game.
INK, SHADE = "#08090b", "#c6c6c6"

GIFTS = f"""<path fill="#c4c4c4" d="M8 36H30V60H8Z"/><path fill="{INK}" d="M16 36H22V60H16ZM30 30H34V60H30Z"/><path fill="none" stroke="#c4c4c4" stroke-width="4" d="M19 35Q8 31 11 26 17 24 19 35 21 24 27 26 30 31 19 35Z"/>
<path fill="#fff" d="M85 30H109V60H85Z"/><path fill="{INK}" d="M88.500 33.500H105.500V60H88.500ZM78 24H85V60H78Z"/><path fill="#fff" d="M94.500 32H99.500V60H94.500Z"/><path fill="none" stroke="#fff" stroke-width="4" d="M97 30Q86 26 89 20 95 18 97 30 99 18 105 20 108 26 97 30Z"/>
<path fill="#fff" d="M32 13H83V25H32ZM35 29H80V60H35Z"/><path fill="{SHADE}" d="M32 13H39V25H32ZM35 29H42V60H35Z"/><path fill="{INK}" d="M53 13H62V60H53ZM35 25H80V29H35Z"/>
<path fill="{INK}" stroke="#fff" stroke-width="5.500" stroke-linejoin="round" d="M57.500 12Q33 5 38-7 53-12 57.500 12 62-12 77-7 82 5 57.500 12Z"/>"""

STAR = "M0-.62L.17-.2.6-.19.27.09.38.52 0 .27-.38.52-.27.09-.6-.19-.17-.2Z"

# The last carriage of a train, with an open platform for the semibot at its end.
COACH = f"""<path fill="#fff" d="M60 5H164V14H60Z"/><path fill="{INK}" d="M66 8H84V12H66ZM92 8H110V12H92ZM118 8H136V12H118ZM144 8H160V12H144Z"/>
<path fill="{INK}" d="M8 22H54V74H8Z"/><path fill="#fff" d="M52 22H172V77H52Z"/><path fill="{SHADE}" d="M52 70H172V77H52ZM166 22H172V77H166Z"/><path fill="#fff" d="M1 24V19Q4 12 16 12H164Q174 12 176 19V24Z"/><path fill="{INK}" d="M52 24H172V28H52Z"/>
<path fill="{INK}" d="M60 33H80V55H60ZM88 33H108V55H88ZM116 33H136V55H116ZM144 33H162V55H144ZM52 61H172V65H52Z"/>
<path fill="#fff" d="M4 22H9V76H4ZM2 55H52V60H2ZM18 58H22.500V74H18ZM30 58H34.500V74H30ZM42 58H46.500V74H42ZM1 72H54V78H1Z"/>
<path fill="#8c8c8c" d="M6 78H174V82H6ZM22 82H66V87H22ZM116 82H160V87H116Z"/><path fill="#fff" d="M0 82H11V86H0ZM2 90H13V94H2Z"/>"""

HANDCAR = f"""<path fill="#fff" d="M84 128L107 34H125L148 128H128L116 80 104 128Z"/><path fill="{SHADE}" d="M84 128L107 34H113L96 128Z"/>
<path fill="none" stroke="#fff" stroke-width="9" d="M34 80V70H58V80"/><path fill="#fff" d="M10 78H82V126H10Z"/><path fill="{SHADE}" d="M10 78H18V126H10Z"/><path fill="{INK}" d="M24 78H34V126H24ZM58 78H68V126H58Z"/>
<path fill="#fff" d="M2 128H230V146H2Z"/><path fill="{SHADE}" d="M2 139H230V146H2Z"/><path fill="#8c8c8c" d="M20 146H212V158H20ZM48 158H68V172H48ZM164 158H184V172H164Z"/>"""
LEVER = f"""<path fill="#fff" d="M6 19H194V33H6Z"/><circle cx="14" cy="26" r="14" fill="#fff"/><circle cx="186" cy="26" r="14" fill="#fff"/><circle cx="14" cy="26" r="6" fill="{INK}"/><circle cx="186" cy="26" r="6" fill="{INK}"/>
<circle cx="100" cy="26" r="19" fill="{INK}"/><circle cx="100" cy="26" r="10" fill="#fff"/>"""

COIN = f"""<circle cx="104" cy="104" r="102" fill="#fff"/><circle cx="104" cy="104" r="86" fill="{INK}"/><circle cx="104" cy="104" r="73" fill="none" stroke="#fff" stroke-width="13" stroke-linecap="round" stroke-dasharray="0 28.670"/>
<path fill="#fff" transform="translate(104 107) scale(92)" d="{STAR}"/>"""

CRANE = f"""<path fill="none" stroke="#fff" stroke-width="13" d="M44 142L118 60"/><path fill="#fff" d="M20 44H178V61H20ZM26 26H50V286H26ZM10 266H66V286H10Z"/><circle cx="38" cy="18" r="14" fill="#fff"/>
<path fill="{SHADE}" d="M42 62H50V266H42ZM56 266H66V286H56Z"/><path fill="{INK}" d="M26 156H50V166H26ZM26 236H50V246H26ZM146 44H156V61H146Z"/>"""
SACK = f"""<path fill="none" stroke="#fff" stroke-width="9" d="M75 0V28"/><path fill="#fff" d="M44 20Q75 30 106 20L94 46H56Z"/><path fill="#fff" d="M56 54Q6 82 6 132 6 172 75 172 144 172 144 132 144 82 94 54Z"/><path fill="{SHADE}" d="M94 54Q144 82 144 132 144 172 84 172 122 164 122 128 122 84 84 54Z"/>
<path fill="{INK}" d="M50 44H100V55H50ZM30 88H116V146H30Z"/><path fill="none" stroke="#fff" stroke-width="9" stroke-linejoin="round" d="M38 96L73 124 108 96"/>"""

LENS = f"""<path fill="{INK}" d="M136 160L160 136 228 204Q234 228 204 228Z"/><path fill="#fff" d="M146 160L160 146 220 206Q224 222 206 220Z"/><path fill="{INK}" d="M166 180L180 166 189 175 175 189Z"/>
<circle cx="92" cy="92" r="90" fill="{INK}"/><circle cx="92" cy="92" r="85" fill="#fff"/><circle cx="92" cy="92" r="63" fill="{INK}"/><path fill="#fff" transform="translate(92 94) scale(74)" d="{STAR}"/>"""
DRIFT = f"""<path fill="{INK}" d="M0 54Q20 14 66 22 104-10 146 14 196 4 226 54Z"/><path fill="#fff" d="M6 54Q26 24 68 32 106 2 146 24 192 16 218 54Z"/><path fill="{SHADE}" d="M150 54Q176 30 146 24 192 16 218 54Z"/>"""

CUP = f"""<path fill="none" stroke="#fff" stroke-width="15" d="M56 44Q8 30 12 70 18 108 74 116M144 44Q192 30 188 70 182 108 126 116"/>
<path fill="#fff" d="M42 12H158Q162 122 114 148H86Q38 122 42 12ZM89 146H111V190H89Z"/><path fill="{SHADE}" d="M134 12H158Q162 122 114 148H100Q138 118 134 12ZM102 146H111V190H102Z"/><path fill="#fff" d="M32 4H168V20H32Z"/><path fill="{INK}" d="M42 20H158V28H42ZM86 146H114V154H86Z"/>
<path fill="{INK}" transform="translate(98 82) scale(62)" d="{STAR}"/><path fill="#fff" d="M60 184H140V210H60ZM42 206H158V234H42Z"/><path fill="{SHADE}" d="M146 206H158V234H146ZM130 184H140V206H130Z"/><path fill="{INK}" d="M68 214H132V226H68Z"/>"""

BURST = "".join(f'<g transform="rotate({k * 36}) scale({1 if k % 2 else .7})"><path d="M-4-22L-12-66 0-84 12-66 4-22Z"/><circle cy="-102" r="13"/></g>' for k in range(10))
MORTARS = "".join(f'<g transform="translate({x} 58) rotate({turn})"><path fill="{INK}" d="M-17-{high + 4}H17V0H-17Z"/><path fill="#fff" d="M-12-{high}H12V0H-12Z"/><path fill="{INK}" d="M-12-{high - 14}H12V-{high - 22}H-12Z"/></g>'
                  for x, turn, high in ((34, -14, 42), (92, 0, 52), (150, 14, 42)))

STAGE = f"""<path fill="#fff" d="M28 34Q120-22 212 34Z"/><path fill="{INK}" transform="translate(120 21) scale(22)" d="{STAR}"/><path fill="{INK}" d="M26 56H214V190H26Z"/>
<path fill="#fff" d="M10 56H36V190H10ZM204 56H230V190H204ZM2 32H238V58H2Z"/><path fill="{SHADE}" d="M26 58H36V190H26ZM220 58H230V190H220Z"/><path fill="{INK}" d="M10 58H230V64H10Z"/>
<path fill="#fff" d="M0 188H240V226H0Z"/><path fill="{INK}" d="M0 202H240V209H0Z"/><path fill="{SHADE}" d="M0 217H240V226H0Z"/>""" + "".join(
    f'<path fill="#fff" d="M{36 + k * 33.6 + 3:.1f} 64h27.600v8a13.800 13.800 0 0 1-27.600 0z"/>' for k in range(5))
CURTAIN = f"""<path fill="#fff" d="M0 0H84V108H0Z"/><path fill="{INK}" d="M17 0H24V108H17ZM40 0H47V108H40ZM63 0H70V108H63ZM0 90H84V97H0Z"/>"""

CROWN = f"""<path fill="{INK}" d="M16 98L0 14 42 38 74-6 106 38 148 14 132 98Z"/><path fill="#fff" d="M22 70L10 24 46 48 74 8 102 48 138 24 126 70ZM22 77H126V94H22Z"/><circle cx="10" cy="20" r="9" fill="#fff"/><circle cx="138" cy="20" r="9" fill="#fff"/><circle cx="74" cy="9" r="9" fill="#fff"/>
<path fill="{SHADE}" d="M126 70L138 24 112 40 108 70ZM110 77H126V94H110Z"/><path fill="{INK}" d="M74 34L84 50 74 64 64 50Z"/>"""
PLINTH = f"""<path fill="#fff" d="M4 2H176V20H4ZM18 20H162V60H18ZM6 52H174V60H6Z"/><path fill="{SHADE}" d="M150 20H162V52H150ZM160 2H176V20H160Z"/><path fill="{INK}" d="M18 20H162V26H18ZM46 34H134V45H46Z"/>"""

TRIPOD = f"""<path fill="none" stroke="{INK}" stroke-width="24" d="M104 140L38 270M116 140L182 270"/><path fill="none" stroke="#fff" stroke-width="14" d="M104 140L38 274M110 140V274M116 140L182 274"/><path fill="{INK}" d="M26 274H50V280H26ZM170 274H194V280H170Z"/>
<path fill="#fff" d="M80 134H140V152H80Z"/><path fill="{INK}" d="M80 152H140V158H80Z"/><path fill="#fff" d="M196 42H206V92H176V82H196ZM170 24H232V40H170Z"/><path fill="{INK}" d="M178 28H224V33H178Z"/>"""
CAMERA = f"""<path fill="#fff" d="M84 26H136V46H84ZM36 44H184V134H36Z"/><path fill="{SHADE}" d="M172 44H184V134H172ZM36 124H184V134H36Z"/><path fill="{INK}" d="M46 54H64V68H46Z"/>
<circle cx="110" cy="88" r="42" fill="{INK}"/><circle cx="110" cy="88" r="35" fill="#fff"/><circle cx="110" cy="88" r="24" fill="{INK}"/><path fill="#fff" d="M94 86a17 17 0 0 1 15-15l1 9a9 9 0 0 0-8 8Z"/>"""

MIC = f"""<g transform="translate(0 12)"><path fill="#fff" d="M54 128H70V252H54Z"/><path fill="{SHADE}" d="M64 146H70V252H64Z"/><path fill="{INK}" d="M8 44A54 54 0 0 1 116 44V86A54 54 0 0 1 8 86Z"/><path fill="#fff" d="M14 46A48 48 0 0 1 110 46V84A48 48 0 0 1 14 84Z"/><path fill="{SHADE}" d="M92 10A48 48 0 0 1 110 46V84A48 48 0 0 1 74 130Q92 116 92 84Z"/>
<path fill="{INK}" d="M30 26H40V56H30ZM57 14H67V56H57ZM84 26H94V56H84ZM14 61H110V71H14ZM30 78H40V106H30ZM57 78H67V116H57ZM84 78H94V106H84Z"/><path fill="#fff" d="M44 128H80V146H44Z"/><path fill="{INK}" d="M44 146H80V152H44Z"/></g>"""
MIC_BASE = f"""<path fill="#fff" d="M14 34Q14 12 50 10H90Q126 12 126 34Z"/><path fill="{SHADE}" d="M90 10Q126 12 126 34H104Q104 18 90 10Z"/><path fill="{INK}" d="M58 0H82V10H58Z"/>"""
NOTE = f"""<path fill="none" stroke="{INK}" stroke-width="22" stroke-linejoin="round" d="M22 54V12L54 6V46"/><circle cx="16" cy="54" r="15" fill="{INK}"/><circle cx="48" cy="46" r="15" fill="{INK}"/>
<path fill="none" stroke="#fff" stroke-width="9" d="M22 54V14L54 8V46"/><path fill="#fff" d="M18 10L58 3V16L18 23Z"/><circle cx="16" cy="54" r="11" fill="#fff"/><circle cx="48" cy="46" r="11" fill="#fff"/>"""

CLOCK = f"""<path fill="#fff" d="M30 242H90V254H30ZM40 226H80V238H40ZM51 118H69V222H51Z"/><path fill="{SHADE}" d="M63 118H69V222H63ZM72 226H80V238H72ZM80 242H90V254H80Z"/><path fill="{INK}" d="M51 136H69V142H51ZM51 198H69V204H51Z"/>
<circle cx="60" cy="62" r="59" fill="#fff"/><circle cx="60" cy="62" r="49" fill="{INK}"/>"""
DIAL = f"""<circle cx="45" cy="45" r="43" fill="#fff"/><path stroke="{INK}" stroke-width="8" d="M45 4V15M45 75V86M4 45H15M75 45H86"/>"""

MOON = f"""<mask id="dark"><rect width="216" height="208" fill="#fff"/><circle cx="140" cy="62" r="60" fill="#000"/></mask>
<g mask="url(#dark)"><circle cx="102" cy="82" r="76" fill="{SHADE}"/><circle cx="94" cy="74" r="72" fill="#fff"/><g fill="{SHADE}"><circle cx="50" cy="78" r="9"/><circle cx="66" cy="112" r="6"/><circle cx="62" cy="46" r="5"/></g></g>
<path fill="#fff" d="M150 20L157 45 182 52 157 59 150 84 143 59 118 52 143 45ZM192 82L196 97 211 101 196 105 192 120 188 105 173 101 188 97Z"/>"""
HILL = f"""<path fill="{INK}" d="M0 196Q46 150 104 168T216 196V202H0Z"/><path fill="#fff" d="M0 202Q46 160 104 178T216 202Z"/>"""

SIGNAL = f"""<path fill="#d9d9d9" d="M140 92H149V290H140ZM166 92H175V290H166Z"/><path fill="#d9d9d9" d="M149 116H166V125H149ZM149 146H166V155H149ZM149 176H166V185H149ZM149 206H166V215H149ZM149 236H166V245H149ZM149 266H166V275H149Z"/><path fill="#fff" d="M122 82H184V94H122Z"/>
<path fill="#fff" d="M103 36H125V290H103ZM88 268H140V290H88ZM98 38L114 8 130 38Z"/><path fill="{SHADE}" d="M117 38H125V268H117ZM128 268H140V290H128Z"/><path fill="{INK}" d="M103 38H125V45H103ZM103 150H125V162H103ZM103 256H125V268H103Z"/>"""

ARM = f"""<path fill="{INK}" d="M0 2H112V54H0L14 28Z"/><path fill="#fff" d="M8 8H110V48H8L20 28Z"/><path fill="{INK}" d="M36 8H52V48H36Z"/><circle cx="112" cy="28" r="27" fill="#fff"/><circle cx="112" cy="28" r="18" fill="{INK}"/>"""

BARRIER = f"""<path fill="#fff" d="M158 192H226V202H158ZM168 74H216V188H168Z"/><path fill="{SHADE}" d="M204 74H216V188H204Z"/><path fill="{INK}" d="M168 140H216V152H168Z"/>
<path fill="#fff" d="M184 52H200V76H184ZM168 4H216V52H168Z"/><circle cx="192" cy="28" r="18" fill="{INK}"/>"""

BOOM = f"""<path fill="{INK}" d="M0 22H232V62H0Z"/><path fill="#fff" d="M4 26H226V58H4Z"/><path fill="{INK}" d="M22 31H48L32 53H8L8 50ZM150 31H176L160 53H134ZM200 31H221V53H184Z"/>
<circle cx="94" cy="42" r="42" fill="{INK}"/><circle cx="94" cy="42" r="37" fill="#fff"/><path fill="{INK}" d="M71 33H117V51H71Z"/>"""


def drawings():
    for name in HORIZONS:
        yield f"Ground{name}", (made := strip(name))[0]
        yield f"Lights{name}", made[1]
        yield f"Near{name}", made[2]
    yield "Gifts", wagon(GIFTS, 16)
    yield "Coach", svg(352, 208, COACH, "0 0 176 104")
    yield "Handcar", svg(232, 208, HANDCAR)
    yield "Lever", svg(200, 52, LEVER)
    yield "Coin", svg(208, 208, COIN)
    yield "Crane", svg(190, 292, CRANE)
    yield "Sack", svg(150, 176, SACK)
    yield "Lens", svg(236, 236, LENS)
    yield "Drift", svg(226, 60, DRIFT)
    yield "Cup", svg(200, 240, CUP)
    yield "Burst", svg(232, 232, f'<g fill="#fff">{BURST}</g>', "-116 -116 232 232")
    yield "Mortars", svg(184, 64, MORTARS)
    yield "Stage", svg(240, 232, STAGE)
    yield "Curtain", svg(84, 108, CURTAIN)
    yield "Crown", svg(148, 104, CROWN, "0 -6 148 104")
    yield "Plinth", svg(180, 66, PLINTH)
    yield "Camera", svg(236, 280, TRIPOD + CAMERA)
    yield "Mic", svg(124, 264, MIC)
    yield "MicBase", svg(140, 40, MIC_BASE)
    yield "Note", svg(66, 72, NOTE)
    yield "Clock", svg(120, 260, CLOCK + f'<g transform="translate(15 17)">{DIAL}</g>')
    yield "Moon", svg(216, 208, MOON + HILL)
    yield "Signal", svg(190, 296, SIGNAL)
    yield "SignalArm", svg(142, 56, ARM)
    yield "Barrier", svg(232, 208, BARRIER)
    yield "Boom", svg(232, 84, BOOM)


def render(pictures):
    jobs = {name: "data:image/svg+xml;base64," + base64.b64encode(text.encode()).decode() for name, text in pictures.items()}
    page = f'''<pre id="out"></pre><script>const jobs={json.dumps(jobs)},made={{}};Promise.all(Object.entries(jobs).map(([name,url])=>new Promise((done,fail)=>{{
const image=new Image;image.onload=()=>{{const c=document.createElement("canvas");c.width=image.width;c.height=image.height;c.getContext("2d").drawImage(image,0,0);made[name]=c.toDataURL();done()}};
image.onerror=()=>fail(name);image.src=url}}))).then(()=>out.textContent="@@"+JSON.stringify(made)+"@@")</script>'''
    with tempfile.TemporaryDirectory() as folder:
        (Path(folder) / "page.html").write_text(page)
        dom = subprocess.run([CHROME, "--headless=new", "--disable-gpu", f"--user-data-dir={folder}/profile", "--virtual-time-budget=6000",
                              "--dump-dom", f"file://{folder}/page.html"], capture_output=True, text=True, timeout=60, check=True).stdout
    made = json.loads(re.findall(r"@@(\{.*?\})@@", dom, re.S)[-1])
    return {name: base64.b64decode(url.split(",")[1]) for name, url in made.items()}


def main():
    pictures = dict(drawings())
    SOURCES.mkdir(exist_ok=True)
    OUTPUT.mkdir(exist_ok=True)
    for name, text in pictures.items():
        (SOURCES / f"{name}.svg").write_text(text)
    for name, png in render(pictures).items():
        (OUTPUT / f"{name}.png").write_bytes(png)


if __name__ == "__main__":
    main()
