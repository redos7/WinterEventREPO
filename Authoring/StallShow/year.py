"""The year on the printed sheets, any from 2000 to 2099: the fountain's label, the battery's, the stamp and the postmark of the postcard.
The sheets themselves stay as they are printed, with 2027 (and 2026 in the postmark); Mod/YearPrints.cs lays another year over them from
what is made here: the ten digits of each lettering as a strip, where each digit stands in each year (the browser's own setting, kerning and all),
and the same place of each sheet once without any digits and once inked all over. A digit is then the one seen through the other.
For the glasses: the lines their ten digits are bent along (models.py, digit and bar), and which corners of the frame are the boots of the last two (Mod/YearTubes.cs).

    python3 Authoring/StallShow/year.py Mod/StallShow           year.jpg, year-ink.bin, year.json
    python3 Authoring/StallShow/year.py --whole DIR 2028 2031   the same places printed in one go, to compare with (year-tests)"""
import base64, importlib.util, json, re, subprocess, sys, tempfile, zlib
from pathlib import Path
import numpy as np
from PIL import Image
HERE = Path(__file__).resolve().parent; sys.path.insert(0, str(HERE))
import models  # noqa: E402
import paint  # noqa: E402
spec = importlib.util.spec_from_file_location("fire_labels", HERE.parent / "GuestFireworks/labels.py"); fire = importlib.util.module_from_spec(spec); spec.loader.exec_module(fire)

BW, BH = fire.fire.LABELS[7][2:]; BX, BY = fire.fire.LABELS[7][:2]
# name: the sheets it is on; its place there (x, y, w, h from the top left, in the colour sheet's pixels; sixty-fourths, so that it stays whole blocks far down the mip levels);
# lettering, size, middle and foot line of the year there; how wide it is always set (0: as it comes); how the gold stands out (blur, height times strength)
PLACES = {
    "fountain": dict(sheets=["label.jpg", "label-f.jpg", "label-n.jpg"], at=(320, 640, 384, 192), font="Lobster", size=136, mid=512, foot=784, wide=0, blur=1.6, raised=.9 * 2.6),
    "battery": dict(sheets=["labels.jpg", "labels-f.jpg", "labels-n.jpg"], at=(832, 960, 512, 192), font="Ruslan", size=BH * .215, mid=BX + BW * .5, foot=BY + BH * .205, wide=BW * .46, blur=1.75, raised=1.6 * 1.7),
    "stamp": dict(sheets=["card-back.jpg"], at=(832, 208, 80, 40), font="Yeseva", size=26, mid=872, foot=236, wide=0, blur=0, raised=0),
    "postmark": dict(sheets=["card-back.jpg"], at=(788, 144, 40, 36), font="Narrow", size=27, mid=764, foot=170, wide=0, blur=0, raised=0, before="31.12.20", less=1),
}
PAD = 10   # round each digit of a strip, in the strip's own pixels
FINE = 2   # how much larger than on the sheet a strip is: as the browser draws the sheets before they are shrunk (small letters come out of it a little fatter than large ones shrunk)


def settings():
    """Where each of the four digits begins in every year, from the middle, and how much each year is stretched."""
    face = "".join("@font-face{font-family:%s;src:url(data:font/ttf;base64,%s)}" % (k, base64.b64encode((paint.ROOT / "Mod/FestiveFonts" / (v + ".ttf")).read_bytes()).decode()) for k, v in paint.FONTS.items() if k in {p["font"] for p in PLACES.values()})
    ask = json.dumps({k: [p["font"], p["size"], p.get("before", ""), p.get("less", 0)] for k, p in PLACES.items()})
    code = "(async()=>{const ask=%s,o={},t=document.getElementById('t');for(const k in ask){const [f,s,b,less]=ask[k];await document.fonts.load('100px '+f,'0123456789.');t.setAttribute('font-family',f);t.setAttribute('font-size',s);o[k]=[];for(let y=2000;y<2100;y++){t.textContent=b?b+String(y-2000).padStart(2,'0'):y;const a=[];for(let i=b.length;i<t.getNumberOfChars();i++)a.push(t.getStartPositionOfChar(i).x);a.push(t.getComputedTextLength());o[k].push(a)}}document.body.innerHTML='<pre>'+JSON.stringify(o)+'</pre>'})()" % ask
    with tempfile.TemporaryDirectory(prefix="year-set-") as t:
        page = Path(t) / "p.html"; page.write_text("<!doctype html><meta charset=utf-8><style>%s</style><body><svg xmlns='http://www.w3.org/2000/svg' width='2000' height='400'><text id='t' x='0' y='200' text-anchor='middle'></text></svg><script>%s</script>" % (face, code))
        told = subprocess.run([paint.CHROME, "--headless=new", "--disable-gpu", "--user-data-dir=" + t + "/u", "--virtual-time-budget=6000", "--dump-dom", page.as_uri()], capture_output=True, text=True, timeout=120).stdout
    return json.loads(re.search(r"<pre>(.*?)</pre>", told, re.S).group(1))


def strip(p, widest, edge=False):
    """Ten cells, a digit each: how much ink lies where."""
    up, down = round(p["size"] * .92), round(p["size"] * .26); cell = int(np.ceil(widest * FINE)) + 2 * PAD; cell += cell % 2
    body = "".join("<text x='%.1f' y='%d' font-family=\"'%s'\" font-size='%.2f' %s>%d</text>" % ((d * cell + PAD) / FINE, up, p["font"], p["size"], "stroke='#000' stroke-width='%.3f' stroke-linejoin='round'" % (p["size"] * .11) if edge else "", d) for d in range(10))
    return paint.ink(paint.render(body, cell * 10 // FINE, up + down, "digits " + p["font"], True)), cell, up


def sheets(year):
    """The printed sheets in full, as they come before they are saved: year "": none, "ink": all its place is inked, "edge": all of it in the edge's colour, else that year."""
    got = {}; saved = paint.save; fill = lambda p, colour="#000": "<rect x='%d' y='%d' width='%d' height='%d' fill='%s'/>" % (*p["at"], colour)
    def keep(path, rgb, q=84, half=False): im = Image.fromarray((np.clip(rgb, 0, 1) * 255 + .5).astype(np.uint8)); got[path.name] = im.resize((im.width // 2, im.height // 2), Image.LANCZOS) if half else im
    paint.save = keep
    try:
        with tempfile.TemporaryDirectory(prefix="year-") as t:
            n = year.isdigit(); text = lambda x, y, f, s, w, fill="": "<text x='%s' y='%s' font-family=\"'%s'\" font-size='%d' text-anchor='middle'%s>%s</text>" % (x, y, f, s, fill, w)
            paint.label(Path(t), text(512, 784, "Lobster", 136, year) if n else fill(PLACES["fountain"]) if year else "")
            # (The stamp is drawn from its own corner, and only its line of writing is inked.)
            paint.card(Path(t), text(72, 156, "Yeseva", 26, year) if n else "<rect x='36' y='132' width='72' height='28'/>" if year else "", text(764, 170, "Narrow", 27, "<tspan fill='none'>31.12.20</tspan>%02d" % (int(year) - 2001)) if n else "<rect x='788' y='144' width='40' height='36'/>" if year else "")
    finally: paint.save = saved
    p = PLACES["battery"]; x, y, w, h = p["at"]; whole = "<rect x='%d' y='%d' width='%d' height='%d' fill='%s'/>" % (x - BX, y - BY, w, h, "#1a0d12" if year == "edge" else fire.GOLD)
    got.update(zip(p["sheets"], fire.printed(fire.sheet(year if n else whole if year else "<g/>", 7)))); return got


def cut(im, name, p):
    x, y, w, h = p["at"]; k = im.width / (1024 if name.startswith("card") else 2048); return im.crop(tuple(round(v * k) for v in (x, y, x + w, y + h)))


if __name__ == "__main__":
    if sys.argv[1] == "--whole":
        out = Path(sys.argv[2]); out.mkdir(parents=True, exist_ok=True)
        for year in sys.argv[3:]:
            got = sheets(year)
            for key, p in PLACES.items():
                for name in p["sheets"]: cut(got[name], name, p).save(out / ("%s-%s-%s.png" % (year, key, name[:-4])))
        sys.exit()
    out = Path(sys.argv[1]); set_ = settings(); doc = dict(note="Authoring/StallShow/year.py writes this.", pad=PAD, places={}); inks = []; top = 0
    kinds = {k: sheets(k) for k in ("", "ink", "edge")}; pieces = []
    for key, p in PLACES.items():
        rows = np.array(set_[key]); ends = np.c_[rows[:, :-1], rows[:, 0] + rows[:, -1] if not p.get("before") else rows[:, -2] + np.diff(rows[:, :2], axis=1)[:, 0]]
        widest = np.diff(ends, axis=1).max(); e = dict(at=p["at"], foot=p["foot"], mid=round(p["mid"], 3), sheets=p["sheets"], blur=p["blur"], raised=round(p["raised"], 4), less=p.get("less", 0), ink=[])
        for edge in (False, True) if key == "battery" else (False,): a, cell, up = strip(p, widest + (p["size"] * .2 if key == "battery" else 0), edge); e["ink"].append(top); inks.append(a); top += len(a)
        e.update(fine=FINE, cell=cell, tall=len(a), up=up); stretch = p["wide"] / rows[:, -1] if p["wide"] else np.ones(100)
        # (A strip's digits begin PAD in from the left of their cells.)
        e["begins"] = [[round(float(v) * s, 2) for v in r[:-1]] for r, s in zip(rows, stretch)]; e["stretch"] = [round(float(s), 4) for s in stretch] if p["wide"] else []
        e["pieces"] = {}
        for name in p["sheets"]:
            for kind in ("", "ink", "edge"):
                if kind == "edge" and key != "battery" or kind == "ink" and name.endswith("-n.jpg"): continue
                pieces.append((e["pieces"], name + " " + kind if kind else name, cut(kinds[kind][name], name, p)))
        doc["places"][key] = e
    boots = []; models.glasses(seen=boots); lines = lambda a: [] if a is None else [[round(float(x), 6), round(float(y), 6)] for x, y in a]
    doc["glasses"] = dict(high=models.HIGH, step=models.STEP, lines=[lines(models.digit(d)) for d in range(10)], bars=[lines(models.bar(d)) for d in range(10)], boots=boots)
    wide = max(a.shape[1] for a in inks); wide += -wide % 4; sheet = np.zeros((top + -top % 4, wide), np.float32); y = 0
    for a in inks: sheet[y:y + len(a), :a.shape[1]] = a; y += len(a)
    # (Not a picture: unpacked beside the game, without a pause for it.)
    squeeze = zlib.compressobj(9, zlib.DEFLATED, -15); (out / "year-ink.bin").write_bytes(np.int32([sheet.shape[1], sheet.shape[0]]).tobytes() + squeeze.compress((sheet * 255 + .5).astype(np.uint8).tobytes()) + squeeze.flush())
    # The pieces on one sheet, in rows; each row as tall as its tallest.
    pieces.sort(key=lambda q: (-q[2].height, -q[2].width)); W = 1024; x = y = row = 0; at = []
    for into, name, im in pieces:
        if x + im.width > W: x = 0; y += row; row = 0
        into[name] = [x, y, im.width, im.height]; at.append((im, x, y)); row = max(row, im.height); x += im.width
    all_ = Image.new("RGB", (W, y + row)); [all_.paste(im, (a, b)) for im, a, b in at]; all_.save(out / "year.jpg", quality=93, subsampling=0, optimize=True)
    (out / "year.json").write_text(json.dumps(doc, separators=(",", ":"))); print(*((n, (out / n).stat().st_size) for n in ("year.jpg", "year-ink.bin", "year.json")), all_.size, sheet.shape)
