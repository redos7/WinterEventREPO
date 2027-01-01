"""The printed labels of the guests' fireworks, one sheet for all: python3 Authoring/GuestFireworks/labels.py Mod/Fireworks
The pictures in labels/ were drawn by an image model (OpenAI gpt-image-2) after our own descriptions; frames, names and small print are
set here in the mod's open fonts (headless Chrome), and where the ink is gold is read off the finished sheet: it shines like metal."""
import base64, io, math, sys
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage
HERE = Path(__file__).resolve().parent; sys.path.insert(0, str(HERE.parent / "StallShow")); sys.path.insert(0, str(HERE))
from paint import render  # noqa: E402
import importlib.util  # noqa: E402
spec = importlib.util.spec_from_file_location("fire_models", HERE / "models.py"); fire = importlib.util.module_from_spec(spec); sys.modules["models"] = importlib.util.module_from_spec(importlib.util.spec_from_file_location("models", HERE.parent / "StallShow/models.py")); sys.modules["models"].__spec__.loader.exec_module(sys.modules["models"]); spec.loader.exec_module(fire)
GOLD = "#e2ab45"; CREAM = "#f6e7c6"


def picture(name, box, w, h):
    """A part of a picture (shares of its width and height) as an image element's address."""
    im = Image.open(HERE / "labels" / (name + ".jpg")); W, H = im.size; im = im.crop((int(box[0] * W), int(box[1] * H), int(box[2] * W), int(box[3] * H))).resize((int(w * 1.6), int(h * 1.6)), Image.LANCZOS); b = io.BytesIO(); im.save(b, "PNG"); return "data:image/png;base64," + base64.b64encode(b.getvalue()).decode()
def words(x, y, size, text, wide, font="Ruslan", fill=GOLD, edge="#1a0d12", extra=""):
    fit = "textLength='%.0f' lengthAdjust='spacingAndGlyphs'" % wide if wide else ""; return "<text x='%.1f' y='%.1f' font-family='%s' font-size='%.1f' text-anchor='middle' %s fill='%s' stroke='%s' stroke-width='%.1f' paint-order='stroke' stroke-linejoin='round' %s>%s</text>" % (x, y, font, size, fit, fill, edge, size * .11, extra, text)
def band(y, h, w, colour, n=0):
    s = "<rect x='0' y='%.1f' width='%.1f' height='%.1f' fill='%s'/>" % (y, w, h, GOLD) + "<rect x='0' y='%.1f' width='%.1f' height='%.1f' fill='%s'/>" % (y + h * .14, w, h * .72, colour)
    for k in range(n): x = (k + .5) * w / n; r = h * .20; s += "<path d='M%.1f %.1fL%.1f %.1fL%.1f %.1fL%.1f %.1fZ' fill='%s'/>" % (x, y + h / 2 - r * 1.25, x + r * 1.25, y + h / 2, x, y + h / 2 + r * 1.25, x - r * 1.25, y + h / 2, GOLD)
    return s
def tall(name, box, w, h, title, small, ground, stripe, repeats=2, lines=1):
    """A label for a tube: the same field twice round it, so that it faces whoever looks."""
    f = w / repeats; head = h * .085; pic = h - head * 2 - h * .20 - (h * .06 if lines > 1 else 0); s = "<rect width='%d' height='%d' fill='%s'/>" % (w, h, ground)
    for k in range(repeats):
        x = k * f; s += "<image href='%s' x='%.1f' y='%.1f' width='%.1f' height='%.1f' preserveAspectRatio='none'/>" % (picture(name, box, f, pic), x, head, f, pic); y = head + pic; s += "<rect x='%.1f' y='%.1f' width='%.1f' height='%.1f' fill='%s'/><rect x='%.1f' y='%.1f' width='%.1f' height='%.1f' fill='%s'/>" % (x, y, f, h - y, ground, x, y, f, h * .006, GOLD)
        parts = title if isinstance(title, tuple) else (title,); size = h * (.078 if len(parts) == 1 else .066)
        for j, t in enumerate(parts): s += words(x + f / 2, y + h * .085 + j * h * .068, size, t, min(f * .90, len(t) * size * .72))
        s += words(x + f / 2, y + h * (.085 + .068 * (len(parts) - 1)) + h * .052, h * .032, small, 0, "Lobster", CREAM)
        s += "<rect x='%.1f' y='%.1f' width='%.1f' height='%.1f' fill='%s'/>" % (x - w * .004, 0, w * .008, h, GOLD)
    return s + band(0, head, w, stripe, repeats * 5) + band(h - head, head, w, stripe, repeats * 5)


def sheet(year="2027", only=None):
    """year: what is written over the battery's picture, or a drawing in its place; only: that label alone (year.py)."""
    out = Image.new("RGB", (fire.SHEET, fire.SHEET), (30, 20, 24)); made = {}
    w, h = fire.LABELS[0][2:]; made[0] = tall("40-candle", (.03, .0, .325, .98), w, h, ("РИМСКАЯ", "СВЕЧА"), "восемь огней", "#8d1420", "#17213f", 1, 2)
    # The candle's eight lights stand once more along the neck of the label.
    lights = ["#ea2440", "#f4d23a", "#25b35a", "#3a7ff0", "#8a45e0", "#f2801f", "#f07ab8", "#fff4d8"]; made[0] += band(0, h * .085, w, "#17213f") + "".join("<circle cx='%.1f' cy='%.1f' r='%.1f' fill='%s' stroke='%s' stroke-width='4'/>" % ((k + .5) * w / 8, h * .0425, w * .036, c, GOLD) for k, c in enumerate(lights))
    w, h = fire.LABELS[1][2:]; made[1] = tall("41-chrysanthemum", (.335, .0, .665, 1), w, h, "ХРИЗАНТЕМА", "меняет цвет", "#131b3c", "#a4142b")
    w, h = fire.LABELS[3][2:]; made[3] = tall("43-snowflake", (.335, .0, .665, 1), w, h, "СНЕЖИНКА", "рассыпается снегом", "#0d2f63", "#1a86b8")
    w, h = fire.LABELS[4][2:]; made[4] = tall("44-firebird", (.04, .0, .97, 1), w, h, "ЖАР-ПТИЦА", "облетит весь двор", "#8d1418", "#0c6b66", 1)
    w, h = fire.LABELS[2][2:]; made[2] = "".join("<image href='%s' x='%.1f' y='0' width='%.1f' height='%d' preserveAspectRatio='none'/>" % (picture("42-willow", (.06, 0, .94, .94), w / 2, h), k * w / 2, w / 2, h) + words((k + .5) * w / 2, h * .70, h * .150, "ЗОЛОТАЯ ИВА", w * .38, fill="#ffdf8e") for k in range(2))
    w, h = fire.LABELS[5][2:]; made[5] = "<image href='%s' width='%d' height='%d' preserveAspectRatio='none'/>" % (picture("45-aurora", (.14, 0, .86, 1), w, h), w, h) + words(w / 2, h * .955, h * .135, "СЕВЕРНОЕ СИЯНИЕ", w * .52, fill="#e9f3ff", edge="#0f1038")
    w, h = fire.LABELS[6][2:]; made[6] = "<image href='%s' width='%d' height='%d' preserveAspectRatio='none'/><defs><path id='o' d='M%.1f %.1fA%.1f %.1f 0 0 0 %.1f %.1f'/></defs><circle cx='%.1f' cy='%.1f' r='%.1f' fill='none' stroke='%s' stroke-width='%.1f'/>" % (picture("46-galaxy", (0, 0, 1, 1), w, h), w, h, w * .085, h * .55, w * .418, h * .418, w * .915, h * .55, w / 2, h / 2, w * .478, GOLD, w * .02) + "<text font-family='Ruslan' font-size='%.0f' fill='%s' stroke='#120a30' stroke-width='9' paint-order='stroke' text-anchor='middle'><textPath href='#o' startOffset='50%%'>ГАЛАКТИКА</textPath></text>" % (h * .125, GOLD)
    # The mortars' crate: a pine board, stencilled in red.
    w, h = fire.LABELS[8][2:]; grain = "".join("<path d='M0 %.1fC%.0f %.1f %.0f %.1f %d %.1f' stroke='#8a5a30' stroke-opacity='%.2f' stroke-width='%.1f' fill='none'/>" % (y, w * .3, y + 5 * math.sin(y), w * .7, y - 5 * math.cos(y * 1.7), w, y + 2, .18 + .14 * (int(y) % 3), 1 + int(y) % 2) for y in np.arange(4, h, 7.3)); ball = lambda x, c: "<g stroke='%s' stroke-width='4' stroke-linecap='round'>%s</g>" % (c, "".join("<path d='M%.1f %.1fL%.1f %.1f'/>" % (x + 11 * math.cos(q), h / 2 + 11 * math.sin(q), x + 31 * math.cos(q), h / 2 + 31 * math.sin(q)) for q in np.arange(12) * math.pi / 6)); made[8] = "<rect width='%d' height='%d' fill='#c99a62'/>%s" % (w, h, grain) + words(w / 2, h * .78, h * .72, "ЗАЛП", w * .40, fill="#a3141c", edge="#c99a62") + "".join(ball(x, c) for x, c in ((46, "#a3141c"), (112, "#23406f"), (w - 112, "#1d6b3a"), (w - 46, "#a3141c")))
    w, h = fire.LABELS[7][2:]; made[7] = "<rect width='%d' height='%d' fill='#101a3a'/><image href='%s' y='%.1f' width='%d' height='%.1f' preserveAspectRatio='none'/>" % (w, h, picture("47-battery", (.10, .17, .90, 1), w, h * .82), h * .18, w, h * .82) + (words(w * .5, h * .205, h * .215, year, w * .46) if year[:1] != "<" else year) + words(w * .15, h * .165, h * .070, "36 залпов", 0, "Lobster", CREAM) + words(w * .855, h * .165, h * .058, "с Новым годом!", 0, "Lobster", CREAM) + "<rect x='6' y='6' width='%d' height='%d' fill='none' stroke='%s' stroke-width='9'/>" % (w - 12, h - 12, GOLD)
    for k, svg in sorted(made.items()):
        if only is not None and k != only: continue
        x, y, w, h = fire.LABELS[k]; out.paste(render("<svg width='%d' height='%d' viewBox='0 0 %d %d'>%s</svg>" % (w, h, w, h, svg), w, h, "label %d" % (40 + k)).convert("RGB"), (x, y))
    return out


def printed(im):
    """The three finished sheets (colour, finish, relief) of a drawn one."""
    a = np.asarray(im).astype(np.float32) / 255; rng = np.random.default_rng(6); mx, mn = a.max(-1), a.min(-1); sat = (mx - mn) / np.maximum(mx, 1e-3); r, g, b = a[..., 0], a[..., 1], a[..., 2]
    # Gold ink: yellow to orange, and darker than cream; never the reds or the greens beside it.
    hue = np.where(r > b, (g - b) / np.maximum(r - b, 1e-3), 0); gold = np.clip((sat - .42) / .18, 0, 1) * np.clip((mx - .42) / .2, 0, 1) * np.clip((hue - .42) / .12, 0, 1) * np.clip((.90 - hue) / .08, 0, 1) * (r >= g); gold = ndimage.gaussian_filter(gold, .7)
    fibre = ndimage.gaussian_filter(rng.standard_normal(gold.shape), (.8, 3.2)) + ndimage.gaussian_filter(rng.standard_normal(gold.shape), (3.2, .8)); fibre /= np.abs(fibre).max(); a = a * (1 + .035 * fibre[..., None]) * (1 + .22 * gold[..., None]); colour = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    f = np.stack([.52 * gold, .42 + .26 * gold + .05 * fibre, np.zeros_like(gold)], -1); finish = Image.fromarray((np.clip(f, 0, 1) * 255).astype(np.uint8)).resize((1024, 1024), Image.LANCZOS)
    height = ndimage.gaussian_filter(gold, 1.6) * 1.6 + .30 * ndimage.gaussian_filter(fibre, .8); dy, dx = np.gradient(height); n = np.stack([-dx * 1.7, dy * 1.7, np.ones_like(dx)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); return colour, finish, Image.fromarray(((n * .5 + .5) * 255).round().astype(np.uint8)).resize((1024, 1024), Image.LANCZOS)


if __name__ == "__main__":
    to = Path(sys.argv[1]); to.mkdir(parents=True, exist_ok=True); im = sheet(); colour, finish, relief = printed(im); colour.save(to / "labels.jpg", quality=88, subsampling=0); finish.save(to / "labels-f.jpg", quality=86); relief.save(to / "labels-n.jpg", quality=88, subsampling=0)
    im.resize((1024, 1024), Image.LANCZOS).save("/tmp/labels-look.jpg", quality=88)
    for p in sorted(to.glob("labels*.jpg")): print(p.name, p.stat().st_size)
