"""Pictures of the countdown panel: python3 Authoring/prison/clock.py OUT_DIR  (drawn by Chrome from the art the mod uses)"""
import pathlib, subprocess, sys
HERE = pathlib.Path(__file__).resolve().parent; LOAD = HERE.parents[1] / 'Mod/LoadingArt'; OUT = pathlib.Path(sys.argv[1]).resolve(); OUT.mkdir(parents=True, exist_ok=True)
CHROME = '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
u = lambda p: p.as_uri()


def panel(time, note='', look=0, wide=False, go=False, shift=0):
    wheels = ''.join(f'<img src="{u(LOAD/"Wheel.png")}" style="left:{x}px;top:{y}px;width:{w}px">' for x, y, w in ((348 + 58 - 32, 135, 64), (348 + 138 - 32, 135, 64), (348 + 218 - 32, 135, 64), (348 + 286 - 20, 159, 40), (62 - 27, 145, 54), (274 - 27, 145, 54)))
    eye = 'height:3px;margin-top:9px' if wide is None else ''
    lamp = 'background:#3a3d45' if go else 'background:#ff3423;box-shadow:0 0 14px 4px #ff342399,0 0 40px 12px #ff342344'
    return f'''<div class=panel><div class=sky style="background-image:url({u(LOAD/"Forest.png")})"></div>
<div class=track style="background-image:url({u(LOAD/"Track.png")})"></div>
<div class=train style="left:{34 + shift}px"><img src="{u(HERE/"art/PrisonWagon.svg")}" style="left:0;top:0"><img src="{u(LOAD/"Engine.png")}" style="left:348px;top:0">{wheels}<div class=hitch></div>
<div class=eyes style="left:{44 + look}px"><i style="{eye}"><b style="left:{6 + look * .35}px"></b></i><i style="{eye}"><b style="left:{6 + look * .35}px"></b></i></div><img src="{u(HERE/"art/WindowBars.svg")}" style="left:34px;top:76px">
<div class=head>ВЫ В ТЮРЬМЕ</div><div class="time{' last' if wide else ''}">{time}</div>
{"".join(f'<img src="{u(LOAD/"Steam.png")}" style="left:{x}px;top:{y}px;width:{w}px;opacity:{o}">' for x, y, w, o in ((604, -34, 52, .85), (574, -66, 70, .55), (532, -96, 92, .28)))}</div>
<div class=post></div><div class=arm style="transform:rotate({38 if go else 0}deg)"></div><div class=lamp style="{lamp}"></div>
<div class=note>{note}</div></div>'''


CSS = '''*{box-sizing:border-box}body{margin:0;font-family:"Arial Narrow";font-weight:700;background:var(--bg)}img{position:absolute;display:block}
.panel{position:relative;width:860px;height:330px;overflow:hidden}.sky{position:absolute;left:0;right:0;top:104px;height:178px;background-size:1220px 178px;background-position:-60px 0;-webkit-mask-image:linear-gradient(90deg,#0000,#000 14%,#000 86%,#0000)}
.track{position:absolute;left:0;right:0;top:282px;height:16px;background-size:614px 16px;-webkit-mask-image:linear-gradient(90deg,#0000,#000 14%,#000 86%,#0000)}
.train{position:absolute;top:84px;width:700px;height:208px}.hitch{position:absolute;left:332px;top:147px;width:22px;height:7px;background:#545454}
.eyes{position:absolute;top:91px;display:flex;gap:7px}.eyes i{position:relative;width:19px;height:21px;border-radius:50%;background:#fff;overflow:hidden}.eyes b{position:absolute;top:7px;width:8px;height:8px;border-radius:50%;background:#060607}
.head{position:absolute;left:14px;width:308px;top:35px;text-align:center;font-size:27px;line-height:28px;letter-spacing:4px;color:#17181b}
.time{position:absolute;left:121px;width:182px;top:73px;height:58px;text-align:center;font-size:58px;line-height:58px;color:#fff;letter-spacing:2px;font-variant-numeric:tabular-nums}.time.last{color:#fff}
.post{position:absolute;left:786px;top:118px;width:11px;height:172px;background:linear-gradient(90deg,#fff 60%,#c6c6c6 60%)}.post:after{content:"";position:absolute;left:-6px;bottom:0;width:23px;height:8px;background:#fff}.post:before{content:"";position:absolute;left:0;bottom:22px;width:11px;height:8px;background:#08090b}
.arm{position:absolute;left:726px;top:124px;width:66px;height:18px;background:linear-gradient(90deg,#fff 12%,#08090b 12% 28%,#fff 28%);transform-origin:64px 9px}.lamp{position:absolute;left:781px;top:123px;width:20px;height:20px;border-radius:50%;border:3px solid #fff}
.note{position:absolute;left:0;right:0;top:299px;text-align:center;color:#fff;font-size:27px;line-height:30px;letter-spacing:1px;text-shadow:0 0 6px #000,0 2px 4px #000}.note em{font-style:normal;background:#fff;color:#101114;text-shadow:none;padding:0 9px;margin-right:9px}'''


def shoot(name, body, w, h, scale, bg='transparent'):
    page = OUT / (name + '.html'); page.write_text(f'<meta charset=utf-8><style>:root{{--bg:{bg}}}{CSS}</style>{body}')
    subprocess.run([CHROME, '--headless=new', '--disable-gpu', '--hide-scrollbars', '--allow-file-access-from-files', f'--force-device-scale-factor={scale}', '--default-background-color=00000000', f'--window-size={w},{h}', f'--screenshot={OUT/(name+".png")}', u(page)], check=True, capture_output=True); page.unlink()


NOTE = '<em>−15 с</em>полный бункер'
shoot('panel', panel('3:42', NOTE, 5), 860, 330, .66)
grid = ''.join(f'<div style="width:860px">{p}</div>' for p in (panel('3:42', '', 5), panel('3:27', NOTE, -4), panel('0:07', '', 0, True), panel('0:00', 'Свобода!', 4, go=True, shift=96)))
shoot('states', f'<div style="display:grid;grid-template-columns:860px 860px;gap:26px 40px;padding:24px 30px;width:1820px">{grid}</div>', 1820, 740, 1, '#23262d')
