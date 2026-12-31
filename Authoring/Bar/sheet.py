#!/usr/bin/env python3
"""The bar's one printed sheet: labels, photographs, menu, dials, and (lowest strip) what is frozen into the counter. sheet.py [out.png]. PLACES says where each thing stands (u0, v0, u1, v1; v upwards).
Every name on a label is invented here. The photographs are the estate's own published pictures (Map/*.jpg), toned."""
import math, pathlib, random, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps, ImageEnhance
ROOT = pathlib.Path(__file__).resolve().parents[2]; FONTS = ROOT / "Mod/FestiveFonts"; N = 2048; STRIP = 256; Q = 2
font = lambda n, s: ImageFont.truetype(str(FONTS / {"lob": "Lobster-Regular", "marck": "MarckScript-Regular", "play": "PlayfairDisplaySC-Bold", "yes": "YesevaOne-Regular", "rus": "RuslanDisplay-Regular", "pac": "Pacifico-Regular", "pt": "PT_Sans-Narrow-Web-Bold", "neu": "Neucha"}[n]) + ".ttf", int(s))
PLACES = {}
def star(d, x, y, r, c, w=.17, short=.55):
    p = []
    for k in range(16): a = k * math.pi / 8 - math.pi / 2; q = r if k % 4 == 0 else r * short if k % 2 == 0 else r * w * 1.5; p.append((x + q * math.cos(a), y + q * math.sin(a)))
    d.polygon(p, fill=c)
def fit(d, text, f, size, wide):
    while size > 6 and d.textlength(text, font=font(f, size)) > wide: size -= 1
    return font(f, size)
def deco(d, w, h, m, c, t, cut):
    p = [(m + cut, m), (w - m - cut, m), (w - m, m + cut), (w - m, h - m - cut), (w - m - cut, h - m), (m + cut, h - m), (m, h - m - cut), (m, m + cut)]; d.line(p + p[:2], fill=c, width=t, joint="curve")
# name, what it is, small print, paper, ink, accent, script, form of the frame, proof
LABELS = [("Северный полюс", "СУХОЙ ДЖИН", "POLAR GIN", "#e9efe9", "#12304a", "#b98a35", "play", 0), ("Метель", "ВОДКА", "SNOWSTORM", "#eef3f6", "#1d3f66", "#8fb4d0", "lob", 1), ("Золотой экспресс", "ВИСКИ · 12 ЛЕТ", "GOLDEN EXPRESS", "#e8d7ae", "#3a1c0c", "#a3301f", "yes", 0), ("Старый трамвай", "ТЁМНЫЙ РОМ", "OLD TRAM RUM", "#d9b98a", "#2a130a", "#8c2a1a", "rus", 2),
    ("Вишнёвый сад", "ЛИКЁР", "CHERRY ORCHARD", "#f2e2d6", "#6d0f1f", "#b98a35", "marck", 1), ("Изумруд", "АБСЕНТ", "ABSINTHE EMERALD", "#0f3a2a", "#e6cf8a", "#7fc08a", "play", 3), ("Лунная дорожка", "АНИСОВАЯ", "MOON PATH", "#16233f", "#e9e2c4", "#9fb7dd", "marck", 3), ("Рыжий лис", "КОНЬЯК", "RED FOX COGNAC", "#ecd6a8", "#5a230c", "#c65a1e", "lob", 2),
    ("Горький апельсин", "БИТТЕР", "ORANGE BITTER", "#f0a24a", "#4a1606", "#fff0d0", "yes", 0), ("Фиалка", "CRÈME DE VIOLETTE", "VIOLET", "#e6dcf0", "#43246b", "#9a78c4", "marck", 1), ("Мята и снег", "МЯТНЫЙ ЛИКЁР", "MINT & SNOW", "#dff0e4", "#0f4a35", "#3f9a72", "lob", 1), ("Кабаре", "ВЕРМУТ РОССО", "VERMOUTH CABARET", "#7a1220", "#f0d9a0", "#e0b050", "play", 3),
    ("Звёздная пыль", "ИГРИСТОЕ · БРЮТ", "STARDUST BRUT", "#15171c", "#ecd9a2", "#c9a24a", "marck", 3), ("Портвейн 1925", "СТАРЫЙ ПОГРЕБ", "OLD CELLAR PORT", "#dcc7a2", "#3d0f18", "#7a1a28", "yes", 2), ("Айсберг", "ТОНИК", "ICEBERG TONIC", "#d8ecf4", "#12506e", "#5fb0d0", "pac", 0), ("Гренадин", "СИРОП", "GRENADINE", "#f6e6e0", "#8a1230", "#d04058", "lob", 1)]
def label(k, w, h):
    name, what, small, paper, ink, gold, f, form = LABELS[k]; w, h = w * Q, h * Q; im = Image.new("RGB", (w, h), paper); d = ImageDraw.Draw(im); rng = random.Random(k)
    for _ in range(900): x, y = rng.random() * w, rng.random() * h; c = im.getpixel((int(x), int(y))); v = rng.choice((-7, 6)); d.point((x, y), fill=tuple(max(0, min(255, a + v)) for a in c))
    m = int(w * .045); deco(d, w, h, m, gold, max(3, w // 90), int(w * .10) if form in (0, 3) else 1); deco(d, w, h, m + int(w * .028), ink, max(2, w // 200), int(w * .09) if form in (0, 3) else 1); cx = w / 2
    if form == 0:
        star(d, cx, h * .25, w * .17, gold); star(d, cx, h * .25, w * .10, ink)
        for s in (-1, 1):
            for q in range(4): d.line([(cx + s * w * .20, h * (.19 + q * .04)), (cx + s * w * (.38 - q * .03), h * (.19 + q * .04))], fill=ink, width=max(2, w // 150))
    elif form == 1:
        d.ellipse([cx - w * .22, h * .09, cx + w * .22, h * .09 + w * .44], outline=gold, width=max(3, w // 70))
        for q in range(6):
            a = q * math.pi / 3; x, y = cx, h * .09 + w * .22; r = w * .16; d.line([(x, y), (x + r * math.cos(a), y + r * math.sin(a))], fill=ink, width=max(3, w // 80))
            for t in (.5, .75):
                for s in (-1, 1): b = a + s * .8; d.line([(x + r * t * math.cos(a), y + r * t * math.sin(a)), (x + r * t * math.cos(a) + r * .28 * math.cos(b), y + r * t * math.sin(a) + r * .28 * math.sin(b))], fill=ink, width=max(2, w // 120))
    elif form == 2:
        # the estate's skyline: hall, station clock, firs
        y = h * .38; d.rectangle([w * .14, y - 3, w * .86, y], fill=ink); d.pieslice([w * .28, y - w * .22, w * .58, y + w * .22], 180, 360, fill=ink); d.rectangle([w * .62, y - w * .30, w * .70, y], fill=ink); d.polygon([(w * .60, y - w * .30), (w * .66, y - w * .40), (w * .72, y - w * .30)], fill=ink); d.ellipse([w * .635, y - w * .27, w * .685, y - w * .22], fill=paper)
        for x in (.17, .23, .76, .82): d.polygon([(w * (x - .04), y), (w * x, y - w * .20), (w * (x + .04), y)], fill=ink)
        star(d, w * .43, y - w * .33, w * .07, gold)
    else:
        for r in (.23, .20): d.line([(cx, h * .24 - w * r), (cx + w * r, h * .24), (cx, h * .24 + w * r), (cx - w * r, h * .24), (cx, h * .24 - w * r)], fill=gold, width=max(3, w // 90))
        star(d, cx, h * .24, w * .16, gold)
    parts = name.split(" ") if len(name) > 9 and " " in name else [name]
    if parts[0] in ("Мята",): parts = ["Мята", "и снег"]
    y = h * (.50 if len(parts) > 1 else .55)
    for p in parts: ft = fit(d, p, f, w * .25, w * .78); d.text((cx, y), p, font=ft, fill=ink, anchor="mm"); y += h * .125
    y = h * .75; d.line([(w * .16, y), (w * .84, y)], fill=gold, width=max(3, w // 110)); d.text((cx, h * .81), what, font=fit(d, what, "pt", w * .11, w * .74), fill=ink, anchor="mm"); d.text((cx, h * .885), small, font=fit(d, small, "pt", w * .070, w * .70), fill=ink, anchor="mm"); return im.resize((w // Q, h // Q), Image.LANCZOS)
def frozen(w, h):
    """Fir and berries in clear ice, on black (black is clear)."""
    s = 2; im = Image.new("RGB", (w * s, h * s)); d = ImageDraw.Draw(im); rng = random.Random(12); W, H = w * s, h * s
    def twig(x, y, a, L, size):
        n = int(L / (5 * s)); px, py = x, y; bend = rng.uniform(-.5, .5)
        for i in range(n):
            t = i / n; aa = a + bend * t; nx, ny = px + math.cos(aa) * L / n, py + math.sin(aa) * L / n; d.line([(px, py), (nx, ny)], fill=(96, 62, 34), width=max(2, int(size * .10 * (1 - t * .6))))
            for q in (-1, 1):
                for _ in range(2): b = aa + q * rng.uniform(.55, 1.05); l = size * rng.uniform(.75, 1.05) * (1 - .55 * t ** 2); g = rng.uniform(.55, 1.15); c = (int(38 * g), int(104 * g), int(62 * g)); d.line([(nx, ny), (nx + math.cos(b) * l, ny + math.sin(b) * l)], fill=c, width=2 * s)
            px, py = nx, ny
    for k in range(11):
        x = W * (.05 + .085 * k); y = H * rng.uniform(.30, .72); a = rng.choice((0, math.pi)) + rng.uniform(-.7, .7); L = H * rng.uniform(.55, 1.05)
        if 20 < x + math.cos(a) * L < W - 20: twig(x, y, a, L, H * .16)
    for k in range(17):
        x, y, r = W * rng.uniform(.03, .97), H * rng.uniform(.2, .8), H * rng.uniform(.030, .046); d.ellipse([x - r, y - r, x + r, y + r], fill=(190, 24, 26)); d.ellipse([x - r * .75, y - r * .8, x + r * .55, y + r * .5], fill=(222, 44, 38)); d.ellipse([x - r * .45, y - r * .55, x - r * .05, y - r * .15], fill=(255, 190, 170))
    for k in range(6): star(d, W * rng.uniform(.06, .94), H * rng.uniform(.25, .75), H * .075, (236, 190, 92))
    im = im.filter(ImageFilter.GaussianBlur(.6 * s)); d = ImageDraw.Draw(im)
    for k in range(150): x, y, r = W * rng.random(), H * rng.uniform(.05, .95), s * rng.uniform(.8, 3.4); d.ellipse([x - r, y - r, x + r, y + r], outline=(120, 150, 160), width=s)
    return im.resize((w, h), Image.LANCZOS)
def photo(name, w, h):
    im = ImageOps.fit(Image.open(ROOT / "Map" / name).convert("L"), (w - 28, h - 28), Image.LANCZOS); im = ImageEnhance.Contrast(ImageOps.autocontrast(im, 1)).enhance(1.05); im = ImageOps.colorize(im, "#150c07", "#f0dfbf", "#7d5a3c"); o = Image.new("RGB", (w, h), "#e9dcc2"); o.paste(im, (14, 14)); return o
def dial(n):
    s = n * Q; im = Image.new("RGB", (s, s), "#efe3c6"); d = ImageDraw.Draw(im); c = s / 2; d.ellipse([4, 4, s - 4, s - 4], outline="#2a160c", width=s // 60); d.ellipse([s * .05, s * .05, s * .95, s * .95], outline="#a87a2c", width=s // 110); star(d, c, c, s * .20, "#c9a04c")
    for k in range(60): a = k * math.pi / 30; r = .43 if k % 5 else .40; d.line([(c + s * r * math.sin(a), c - s * r * math.cos(a)), (c + s * .445 * math.sin(a), c - s * .445 * math.cos(a))], fill="#2a160c", width=s // (150 if k % 5 else 70))
    for k, t in enumerate(("XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI")): a = k * math.pi / 6; d.text((c + s * .325 * math.sin(a), c - s * .325 * math.cos(a)), t, font=font("play", s * .085), fill="#2a160c", anchor="mm")
    d.text((c, s * .737), "БАР", font=font("pt", s * .060), fill="#7a1a20", anchor="mm"); return im.resize((n, n), Image.LANCZOS)
def darts(n):
    s = n * Q; im = Image.new("RGB", (s, s), "#0c0a09"); d = ImageDraw.Draw(im); c = s / 2; order = [6, 13, 4, 18, 1, 20, 5, 12, 9, 14, 11, 8, 16, 7, 19, 3, 17, 2, 15, 10]
    ring = lambda r, cols: [d.pieslice([c - r, c - r, c + r, c + r], k * 18 - 9, k * 18 + 9, fill=cols[k % 2]) for k in range(20)]
    R = s * .40; ring(R, ("#1f6a44", "#a3231f")); ring(R * .94, ("#e9d9b4", "#14110f")); ring(R * .64, ("#1f6a44", "#a3231f")); ring(R * .58, ("#e9d9b4", "#14110f")); d.ellipse([c - R * .11, c - R * .11, c + R * .11, c + R * .11], fill="#1f6a44"); d.ellipse([c - R * .05, c - R * .05, c + R * .05, c + R * .05], fill="#a3231f")
    for k, t in enumerate(order): a = k * math.pi / 10; d.text((c + s * .45 * math.cos(a), c + s * .45 * math.sin(a) * -1), str(t), font=font("pt", s * .062), fill="#e9d9b4", anchor="mm")
    return im.resize((n, n), Image.LANCZOS)
COCKTAILS = [("Полярная звезда", "Polar Star"), ("Северное сияние", "Northern Lights"), ("Золотая полночь", "Golden Midnight"), ("Огненный снег", "Fire Snow"), ("Снежная королева", "Snow Queen"), ("Жар-птица", "Firebird"), ("Туман над прудом", "Mist on the Pond"), ("Мандариновый джаз", "Mandarin Jazz"), ("Лунное молоко", "Moon Milk"), ("5 минуточек", "Five More Minutes"), ("Приятная эротика", "Pleasant Erotica"), ("Сюрприз бармена", "Bartender's Surprise")]
def menu(w, h):
    w, h = w * Q, h * Q; im = Image.new("RGB", (w, h), "#0e2a22"); d = ImageDraw.Draw(im); g = "#e0b968"; deco(d, w, h, 16, g, 5, 46); deco(d, w, h, 30, g, 2, 42); star(d, w / 2, h * .10, w * .11, g); d.text((w / 2, h * .195), "Коктейли", font=font("marck", w * .175), fill="#f3e6c4", anchor="mm"); d.text((w / 2, h * .245), "COCKTAILS", font=font("pt", w * .052), fill=g, anchor="mm")
    for k, (a, b) in enumerate(COCKTAILS): y = h * (.291 + .0537 * k); d.text((w / 2, y), a, font=fit(d, a, "play", w * .056, w * .80), fill="#f3e6c4", anchor="mm"); d.text((w / 2, y + h * .0262), b, font=font("pt", w * .037), fill=g, anchor="mm")
    d.text((w / 2, h * .952), "угощает бармен · on the house", font=font("marck", w * .055), fill=g, anchor="mm"); return im.resize((w // Q, h // Q), Image.LANCZOS)
def card(w, h, rows, paper="#efe3c6", ink="#3a0f14"):
    w, h = w * Q, h * Q; im = Image.new("RGB", (w, h), paper); d = ImageDraw.Draw(im); deco(d, w, h, 12, "#a87a2c", 5, 26)
    for t, f, s, y in rows: d.text((w / 2, h * y), t, font=fit(d, t, f, h * s, w * .84), fill=ink, anchor="mm")
    return im.resize((w // Q, h // Q), Image.LANCZOS)
def coaster(n):
    s = n * Q; im = Image.new("RGB", (s, s), "#7a1220"); d = ImageDraw.Draw(im); c = s / 2
    for r, w in ((.47, 60), (.43, 160)): d.ellipse([c - s * r, c - s * r, c + s * r, c + s * r], outline="#e0b968", width=s // w)
    star(d, c, c, s * .34, "#e0b968"); star(d, c, c, s * .20, "#7a1220"); return im.resize((n, n), Image.LANCZOS)
def tuner(w, h):
    w, h = w * Q, h * Q; im = Image.new("RGB", (w, h), "#f0cf86"); d = ImageDraw.Draw(im)
    for j, row in enumerate((("МОСКВА", "ПАРИЖ", "ОСЛО", "ПОЛЮС"), ("ЛОНДОН", "ВЕНА", "КАБАРЕ", "ЛУНА"))):
        y = h * (.30 + .42 * j); d.line([(w * .04, y + h * .15), (w * .96, y + h * .15)], fill="#5a2a10", width=3)
        for k, t in enumerate(row): d.text((w * (.14 + .24 * k), y), t, font=fit(d, t, "pt", h * .20, w * .19), fill="#5a2a10", anchor="mm")
        for k in range(49): d.line([(w * (.04 + .92 * k / 48), y + h * .15), (w * (.04 + .92 * k / 48), y + h * (.09 if k % 4 else .05))], fill="#5a2a10", width=2)
    d.line([(w * .62, h * .06), (w * .62, h * .94)], fill="#b01c14", width=5); return im.resize((w // Q, h // Q), Image.LANCZOS)
def make():
    im = Image.new("RGB", (N, N), "#1a1210"); top = N - STRIP; im.paste(frozen(N, STRIP), (0, top)); PLACES.clear()
    def put(name, pic, x, y): im.paste(pic, (x, y)); w, h = pic.size; PLACES[name] = [round((x + 1) / N, 5), round(1 - (y + h - 1) / N, 5), round((x + w - 1) / N, 5), round(1 - (y + 1) / N, 5)]
    for k in range(16): put("label%d" % k, label(k, 252, 320), 256 * (k % 8), 324 * (k // 8))
    for k, n in enumerate(("Frostline-Cabaret.jpg", "Frostline-Moonrise.jpg", "Frostline-Tree.jpg", "Frostline-Hearth.jpg", "Frostline-Courtyard.jpg", "Frostline-Glasswater.jpg", "Frostline-Observatory.jpg", "Starlight-Cabaret-Depot.png")): put("photo%d" % k, photo(n, 380, 284), 384 * (k % 4), 650 + 288 * (k // 4))
    put("menu", menu(460, 800), 1540, 650); put("dial", dial(380), 0, 1230); put("darts", darts(380), 384, 1230); put("coaster", coaster(250), 768, 1230); put("tuner", tuner(250, 124), 768, 1484)
    put("back soon", card(380, 190, (("Бармен", "marck", .30, .28), ("скоро вернётся", "marck", .26, .52), ("BACK IN A MOMENT", "pt", .13, .78))), 1024, 1230); put("tips", card(250, 124, (("НА МЕЧТУ", "yes", .30, .38), ("FOR A DREAM", "pt", .18, .70))), 1024, 1424); put("slip", card(250, 340, (("ЗАКАЗ", "pt", .09, .10),), "#f3ecd8"), 1280, 1430); b = Image.new("RGB", (640 * Q, 176 * Q), "#0d241d"); d = ImageDraw.Draw(b); deco(d, 640 * Q, 176 * Q, 10, "#e0b968", 6, 30); deco(d, 640 * Q, 176 * Q, 20, "#e0b968", 2, 28); d.text((320 * Q, 82 * Q), "Бар", font=font("marck", 112 * Q), fill="#f6e7bf", anchor="mm"); [star(d, x * Q, 88 * Q, 50 * Q, "#e0b968") for x in (118, 522)]; put("board", b.resize((640, 176), Image.LANCZOS), 384, 1612); put("notice", card(380, 186, (("Снег с валенок —", "neu", .22, .26), ("в камин не класть", "neu", .22, .50), ("NO SNOW IN THE FIRE", "pt", .12, .78)), "#e3d4ae", "#2a160c"), 0, 1600); return im
def ferns(n=1024, seed=7):
    """Frost on a pane, grey: feathers of ice that grow up from the sill, each branch with branches, sparser towards the top. It joins itself left and right."""
    im = Image.new("L", (n * 2, n * 2)); d = ImageDraw.Draw(im); rng = random.Random(seed); W = n * 2
    def line(x0, y0, x1, y1, c, w): [d.line([(x0 + k, y0), (x1 + k, y1)], fill=c, width=w) for k in (-W, 0, W) if -40 < max(x0, x1) + k and min(x0, x1) + k < W + 40]
    def feather(x, y, a, L, bend, bright, deep):
        n_ = max(4, int(L / 13)); px, py = x, y
        for i in range(n_):
            t = i / n_; a += bend / n_; nx, ny = px + math.cos(a) * L / n_, py + math.sin(a) * L / n_; line(px, py, nx, ny, int(bright * (1 - .5 * t)), max(1, int((5 if deep == 0 else 3 if deep == 1 else 2) * (1 - t * .7))))
            if deep < 3 and i > 0 and i % (3 if deep == 0 else 2) == 0:
                for s in (-1, 1):
                    l = L * (.40 if deep == 0 else .30) * (1 - t) ** .8 * rng.uniform(.5, 1.15)
                    if l > 9: feather(nx, ny, a + s * rng.uniform(.80, 1.05), l, -s * rng.uniform(.1, .5), bright * .80, deep + 1)
            px, py = nx, ny
    for k in range(17): feather(W * (k + rng.uniform(.1, .9)) / 17, W * 1.01, -math.pi / 2 + rng.uniform(-.75, .75), W * rng.choice((.16, .22, .28, .36, .48)), rng.uniform(-1.6, 1.6), rng.uniform(170, 250), 0)
    for k in range(34): feather(W * rng.random(), W * rng.uniform(.05, .85), rng.uniform(0, 6.28), W * rng.uniform(.05, .13), rng.uniform(-1.5, 1.5), 150, 1)
    return im.filter(ImageFilter.GaussianBlur(1.3)).resize((n, n), Image.LANCZOS)
make_places = lambda: (make(), dict(PLACES))[1]
if __name__ == "__main__": out = sys.argv[1] if len(sys.argv) > 1 else "/Users/server/dpw-033-notes/bar/work/sheet.png"; make().save(out); ferns().save(pathlib.Path(out).with_name("ferns.png")); print(out, len(PLACES), "things")
