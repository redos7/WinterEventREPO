"""Turn the two graphics-player captures into a comparison sheet and a 12 s H.264 clip.
Usage: python compose_pbr_check.py <FestiveEffectCheck> <output-directory>
Requires Pillow and FFmpeg. Images are captures from an unmodified player renderer.
"""
import argparse
import shutil
import subprocess
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageStat

p = argparse.ArgumentParser(description=__doc__)
p.add_argument("captures", type=Path)
p.add_argument("out", type=Path)
a = p.parse_args()
a.out.mkdir(parents=True, exist_ok=True)
base, new = a.captures / "baseline", a.captures / "release"
version = "2.23.1"
ink = (240, 229, 208)
secondary = (186, 194, 206)
bg = (22, 26, 37)
gold = (232, 186, 110)


def font(size, serif=False, bold=False):
    filenames = ["Georgia Bold.ttf" if bold else "Georgia.ttf", "DejaVuSerif.ttf"] if serif else [
        "Trebuchet MS Bold.ttf" if bold else "Trebuchet MS.ttf",
        "DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf"]
    for name in filenames:
        for path in [Path("/System/Library/Fonts/Supplemental") / name, Path("/usr/share/fonts/truetype/dejavu") / name]:
            if path.is_file():
                return ImageFont.truetype(str(path), size)
    raise RuntimeError("A font with Cyrillic glyphs is required")


def render(source, size):
    with Image.open(source) as im:
        return im.convert("RGB").resize(size, Image.Resampling.LANCZOS)


def label(draw, at, text, size, color=ink, bold=False, serif=False):
    draw.text(at, text, font=font(size, serif, bold), fill=color)


titles = ["Хлопушка", "Бенгальский огонь", "Конфетти", "Маршмеллоу"]
short = ["Бумага и фольга", "Проволока и горючий слой", "Перламутровая упаковка", "Сахарная корочка"]
w, gap, margin, cell = 1712, 12, 24, 407
canvas = Image.new("RGB", (w, 1024), bg)
d = ImageDraw.Draw(canvas)
label(d, (margin, 18), "Фактуры зимней лавки", 46, serif=True)
label(d, (margin + 2, 79), "R.E.P.O.    /    Starlight Cabaret  " + version, 21, secondary)
d.line((margin, 118, w-margin, 118), fill=(88,86,84), width=1)
for k in range(4):
    x = margin + k * (cell + gap)
    label(d, (x+4, 135), titles[k], 27, bold=True)
    label(d, (x+4, 174), short[k], 19, secondary)
    canvas.paste(render(new / f"item-{k}.png", (cell,305)), (x,210))
    for row, folder, caption in [(0,base,"2.23.0"), (1,new,"2.23.1")]:
        y = 541 + row * 207
        # A central strip preserves native texel detail without distorting the camera image.
        tile = Image.open(folder / f"detail-{k}.png").convert("RGB").resize((cell,305), Image.Resampling.LANCZOS)
        canvas.paste(tile.crop((0,56,cell,245)), (x,y))
        d.rounded_rectangle((x+9,y+8,x+85,y+36), radius=4, fill=(28,33,45))
        label(d,(x+17,y+10),caption,18,gold if row else secondary,bold=True)
d.line((margin,957,w-margin,957),fill=(88,86,84),width=1)
label(d,(margin+1,973),"Сверху — предмет целиком. Ниже — крупные планы двух версий. Положение камеры и освещение совпадают.",20,secondary)
prefix=a.out / ("StarlightCabaret-"+version)
canvas.save(str(prefix)+"-materials.jpg", quality=94, optimize=True, progressive=True)

# Reject captures that differ only in their logs. Use a foreground mask from the old and new
# renders and record the differences without choosing a threshold for the artistic direction.
reports=[]
for k in range(4):
    for light in ("detail","side"):
        oa=Image.open(base / f"{light}-{k}.png").convert("RGB")
        ob=Image.open(new / f"{light}-{k}.png").convert("RGB")
        def mask(im):
            return ImageChops.difference(im,Image.new("RGB",im.size,im.getpixel((0,0)))).convert("L").point(lambda v:255 if v>10 else 0)
        active=ImageChops.lighter(mask(oa),mask(ob))
        delta=sum(ImageStat.Stat(ImageChops.difference(oa,ob),mask=active).mean)/3
        if not delta>1: raise RuntimeError(f"{light} {k} looks unchanged; RGB MAE {delta}")
        rr,gg,bb=ob.split()
        magenta=ImageChops.darker(ImageChops.darker(rr.point(lambda x:255 if x>225 else 0),bb.point(lambda x:255 if x>225 else 0)),gg.point(lambda x:255 if x<55 else 0))
        if ImageStat.Stat(magenta,mask=active).mean[0]>2.55: raise RuntimeError(f"Unexpected error-shader colour on item {k}")
        reports.append(f"item {k} {light} changed on screen; mean foreground RGB difference {delta:.1f} / 255")
print("\n".join(reports))
# Record the actual shader names as reported by Unity, alongside the measured frame differences.
(a.out / ("StarlightCabaret-"+version+"-graphics-check.txt")).write_text(
    "R.E.P.O. graphics player | 720x540 capture, 25 fps, Windows D3D11 via CrossOver.\n"
    "Identical geometry, camera, lights and neutral reflection environment in both builds.\n\n"
    +"2.23.0\n"+(base/"checks.txt").read_text()+"\n\n"+version+"\n"+(new/"checks.txt").read_text()+"\n\n"
    +"\n".join(reports)+"\n",encoding="utf8")
# Keep the simulation's own clock and the full burn. No synthetic trails or interpolation.
frames=new / "frames"
if len(list(frames.glob("spark-???.png"))) != 300: raise RuntimeError("Expected 300 player frames")
subprocess.run([shutil.which("ffmpeg") or "ffmpeg","-nostdin","-hide_banner","-loglevel","error","-y",
                "-framerate","25","-i",str(frames/"spark-%03d.png"),"-frames:v","300","-c:v","libx264",
                "-pix_fmt","yuv420p","-crf","16","-preset","fast","-movflags","+faststart",str(prefix)+"-sparkler.mp4"],check=True)

# The same server times in each version make the ignition, steady burn and final ember easy to inspect.
story=Image.new("RGB",(1464,844),bg);draw=ImageDraw.Draw(story)
label(draw,(24,16),"Бенгальский огонь",41,serif=True)
for i,(frame,caption) in enumerate([(5,"Розжиг  ·  0,2 с"),(105,"Горение  ·  4,2 с"),(285,"Угасание  ·  11,4 с")]):
    x=24+i*476
    label(draw,(x+2,80),caption,22,secondary)
    for row,folder,v in [(0,base,"2.23.0"),(1,new,version)]:
        y=119+row*353
        story.paste(render(folder/"frames"/f"spark-{frame:03d}.png",(460,345)),(x,y))
        draw.rounded_rectangle((x+9,y+8,x+85,y+36),radius=4,fill=(28,33,45))
        label(draw,(x+17,y+10),v,18,gold if row else secondary,bold=True)
story.save(str(prefix)+"-sparkler-comparison.jpg",quality=93,optimize=True,progressive=True)
