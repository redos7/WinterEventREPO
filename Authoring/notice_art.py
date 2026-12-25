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


def fir(x, base, height, spread=1):
    size = height * P / 108
    return f'<use href="#spruce" transform="translate({x * P:.1f} {base * P:.1f}) scale({size * spread:.3f} {size:.3f})"/>'


def forest(seed):
    """The ground with its far trees, and the near trees that hide its left end."""
    dice = random.Random(seed)
    far, x = [], 62 + dice.uniform(0, 10)
    while x < WIDTH:
        for k in range(dice.choice([1, 2, 3])):
            far.append(fir(x + k * dice.uniform(5, 8), dice.uniform(19, 21), dice.uniform(10, 17) * (1.15 if k == 1 else .9), 1.25))
        x += dice.uniform(30, 58)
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
{"".join(far)}
<path fill="#08090b" d="{ridge}V{RAIL * P}Z"/>
<path fill="#353535" d="{bank}"/>
<g mask="url(#fade)"><g transform="translate(0 {RAIL * P - 2:g})"><rect width="{WIDTH * P}" height="19" fill="url(#sleepers)"/><path fill="#747474" d="M0 2H{WIDTH * P}V5.600H0z"/><path fill="#c0c0c0" d="M0 2H{WIDTH * P}V3H0z"/></g></g>'''
    near = "".join(fir(at + dice.uniform(-.8, .8), RAIL, height * dice.uniform(.95, 1.05), spread)
                   for at, height, spread in ((29, 38, .95), (8, 15, 1.05), (19.5, 27, 1)))
    return svg(WIDTH * P, HEIGHT * P, ground), svg(48 * P, HEIGHT * P, f"<defs>{SPRUCE}</defs>{near}")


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
COINS = "".join(f'<path fill="#fff" d="M{x} {y}h27v7h-27z"/>' for x, y in ((3, 49), (5, 39.5), (2, 30), (86, 49), (88, 39.5))) + f"""
<g transform="translate(58 22)"><circle r="39" fill="{INK}"/><circle r="35" fill="#fff"/><circle r="29.500" fill="{INK}"/><circle r="25.500" fill="{SHADE}"/><path fill="#fff" d="M-13-22A25.500 25.500 0 1 1-6 24.800 30 30 0 0 0-13-22Z"/><path fill="{INK}" transform="scale(30)" d="{STAR}"/></g>"""

MAIL = f"""<path fill="#fff" d="M18 60Q6 24 42 11L34-9Q57-17 82-9L74 11Q110 24 98 60Z"/><path fill="{SHADE}" d="M42 11Q6 24 18 60H28Q19 28 50 13ZM34-9Q41-13 48-14L49 4H40Z"/><path fill="{INK}" d="M38 4H78V11H38Z"/>
<path fill="{INK}" d="M31 24H85V56H31Z"/><path fill="none" stroke="#fff" stroke-width="4.500" stroke-linejoin="round" d="M35 28L58 45 81 28"/>"""

CAMERA = f"""<path fill="#fff" d="M38 4L44-9H72L78 4Z"/><path fill="{INK}" d="M49-4H67V3H49Z"/><path fill="#fff" d="M14-1H30V6H14Z"/>
<path fill="#fff" d="M8 4H108V60H8Z"/><path fill="{SHADE}" d="M8 4H14V60H8ZM8 54H108V60H8Z"/><path fill="{INK}" d="M8 19H108V45H8Z"/><path fill="{INK}" d="M90 8H102V15H90Z"/>
<circle cx="58" cy="32" r="27" fill="{INK}"/><circle cx="58" cy="32" r="23.500" fill="#fff"/><path fill="{SHADE}" d="M42 14.800A23.500 23.500 0 0 0 48 53.300L51 47A16.500 16.500 0 0 1 46 20.500Z"/><circle cx="58" cy="32" r="16.500" fill="{INK}"/><path fill="#fff" d="M46 31a12 12 0 0 1 11-11l1 6a7 7 0 0 0-6 6Z"/>"""

TREE = f"""<path fill="#9a9a9a" d="M52 44H64V60H52Z"/>
<path fill="#fff" d="M58 6L98 53Q78 48 58 53 38 48 18 53Z"/><path fill="{SHADE}" d="M58 6L18 53Q27 50 36 50Q44 28 58 6Z"/><path fill="{INK}" d="M58-1L90 34Q74 30 58 34 42 30 26 34Z"/>
<path fill="#fff" d="M58-14L86 27Q72 23 58 27 44 23 30 27Z"/><path fill="{SHADE}" d="M58-14L30 27Q36 25 42 24.600 47 6 58-14Z"/><path fill="{INK}" d="M58-14L79 9Q69 6 58 9 47 6 37 9Z"/><path fill="#fff" d="M58-30L77 2Q67-1 58 2 49-1 39 2Z"/><path fill="{SHADE}" d="M58-30L39 2Q43 .5 47 0 50-14 58-30Z"/>
<g fill="{INK}"><circle cx="58" cy="-7" r="3.600"/><circle cx="48" cy="17" r="4"/><circle cx="67" cy="19" r="4"/><circle cx="38" cy="44" r="4.300"/><circle cx="58" cy="43" r="4.300"/><circle cx="78" cy="44" r="4.300"/></g>
<path fill="#fff" d="M58-44L62.500-33.500 74-32.500 65-25 68-14 58-20 48-14 51-25 42-32.500 53.500-33.500Z"/>"""

CLOCK = f"""<path fill="#fff" d="M30 242H90V254H30ZM40 226H80V238H40ZM51 118H69V222H51Z"/><path fill="{SHADE}" d="M63 118H69V222H63ZM72 226H80V238H72ZM80 242H90V254H80Z"/><path fill="{INK}" d="M51 136H69V142H51ZM51 198H69V204H51Z"/>
<circle cx="60" cy="62" r="59" fill="#fff"/><circle cx="60" cy="62" r="51" fill="{INK}"/><circle cx="60" cy="62" r="45" fill="#fff"/>
<path stroke="{INK}" stroke-width="8" d="M60 19V31M60 93V105M17 62H29M91 62H103"/>"""

BOOTH = f"""<path fill="#fff" d="M22 66H198V202H22Z"/><path fill="{SHADE}" d="M184 66H198V202H184Z"/><path fill="{INK}" d="M46 66H174V138H46Z"/>
<path fill="#fff" d="M14 134H206V148H14Z"/><path fill="{SHADE}" d="M14 144H206V148H14Z"/><path fill="{INK}" d="M22 148H198V156H22ZM40 166H102V192H40ZM118 166H180V192H118Z"/>
<path fill="{INK}" d="M6 28H214V70H6Z"/><path fill="#fff" d="M20 10H200L214 28H6Z"/>""" + "".join(
    f'<path fill="{INK if k % 2 else "#fff"}" d="M{8 + k * 29.14:.1f} 32h29.140v13a14.570 14.570 0 0 1-29.140 0z"/>' for k in range(7))

MOON = f"""<mask id="dark"><rect width="216" height="208" fill="#fff"/><circle cx="140" cy="62" r="60" fill="#000"/></mask>
<g mask="url(#dark)"><circle cx="102" cy="82" r="76" fill="{SHADE}"/><circle cx="94" cy="74" r="72" fill="#fff"/><g fill="{SHADE}"><circle cx="50" cy="78" r="9"/><circle cx="66" cy="112" r="6"/><circle cx="62" cy="46" r="5"/></g></g>
<path fill="#fff" d="M150 20L157 45 182 52 157 59 150 84 143 59 118 52 143 45ZM192 82L196 97 211 101 196 105 192 120 188 105 173 101 188 97Z"/>
<path fill="{INK}" d="M0 196Q46 150 104 168T216 196V202H0Z"/><path fill="#fff" d="M0 202Q46 160 104 178T216 202Z"/>"""

# The loading screen's signal and lever cabin (Authoring/loading_trestle.py) at three times its size, in black and white.
CABIN = f"""<path fill="#fff" d="M274 382H326V416H274Z"/><path fill="{SHADE}" d="M317 382H326V416H317ZM274 381H326V384.500H274Z"/><path fill="{INK}" d="M291 389H309V416H291Z"/><path fill="#fff" d="M268 414H334V420H268Z"/>
<path fill="{INK}" d="M270 346H336V376H270Z"/><path fill="#fff" d="M275 352H287V371H275ZM290.500 352H302.500V371H290.500ZM306 352H318V371H306ZM321.500 352H331V371H321.500Z"/><path fill="#fff" d="M267 375H339V381H267Z"/>
<path fill="#fff" d="M308 316H320V330H308ZM258 347L275 324H327L346 347Z"/><path fill="{SHADE}" d="M315 324H327L346 347H327Z"/><path fill="none" stroke="#fff" stroke-width="4" d="M336 380L354 418"/>
<path fill="#fff" d="M219.500 294H232.500V416H219.500ZM213 412H239V420H213ZM219 294L226 283 233 294Z"/><path fill="{SHADE}" d="M228.500 298H232.500V412H228.500Z"/><path fill="{INK}" d="M219.500 392H232.500V398H219.500Z"/>"""

ARM = f"""<path fill="#fff" d="M1 3H42V18.500H1Z"/><path fill="{INK}" d="M9 3H17V18.500H9Z"/><circle cx="43" cy="10.750" r="10.500" fill="#fff"/><circle cx="43" cy="10.750" r="6.500" fill="{INK}"/>"""

BARRIER = f"""<path fill="#fff" d="M158 192H226V202H158ZM168 74H216V188H168Z"/><path fill="{SHADE}" d="M204 74H216V188H204Z"/><path fill="{INK}" d="M168 140H216V152H168Z"/>
<path fill="#fff" d="M184 52H200V76H184ZM168 4H216V52H168Z"/><circle cx="192" cy="28" r="18" fill="{INK}"/>"""

BOOM = f"""<path fill="{INK}" d="M0 22H232V62H0Z"/><path fill="#fff" d="M4 26H226V58H4Z"/><path fill="{INK}" d="M22 31H48L32 53H8L8 50ZM150 31H176L160 53H134ZM200 31H221V53H184Z"/>
<circle cx="94" cy="42" r="42" fill="{INK}"/><circle cx="94" cy="42" r="37" fill="#fff"/><path fill="{INK}" d="M71 33H117V51H71Z"/>"""


def drawings():
    for index, seed in enumerate((3, 8, 21), 1):
        yield f"Ground{index}", (made := forest(seed))[0]
        yield f"Copse{index}", made[1]
    yield "Gifts", wagon(GIFTS, 16)
    yield "Coins", wagon(COINS, 18)
    yield "Mail", wagon(MAIL, 18)
    yield "Camera", wagon(CAMERA, 12)
    yield "Tree", wagon(TREE, 44)
    yield "Clock", svg(120, 260, CLOCK)
    yield "Booth", svg(220, 208, BOOTH)
    yield "Moon", svg(216, 208, MOON)
    yield "Signal", svg(348, 304, CABIN, "186 270 174 152")
    yield "SignalArm", svg(116, 44, ARM, "0 0 58 22")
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
