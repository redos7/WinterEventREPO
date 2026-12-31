#!/usr/bin/env python3
"""The plan of the bar «Полярная звезда»: every measure of it in one place. plan.py -> Authoring/Bar/bar.json and Server/data/bar.json (the same file; the mod embeds it).

Metres of the estate as Server/data/cabaret.json counts them: x to the east, y up (the hall's floor is 0), z to the north. Turns are degrees from north to east (a sitter who
faces 90 looks east). The map's GLB and cabaret.json stay as they are: what has to go or move is named here (`moved`, `opening`, `level`) and world and mod do it alike in memory."""
import json, math, pathlib
ROOT = pathlib.Path(__file__).resolve().parents[2]
r3 = lambda v: round(float(v), 4)

# ---- the room. IN: the inner faces of its four walls; WALL how thick they are
W, E, S, N = 8.70, 17.00, -6.00, 4.00
WALL, CEIL, BEAM, EAVES, RIDGE = .18, 3.60, 3.38, 3.78, 4.86
HALL_WALL = 7.54                                                                   # where the hall's own wall ends on the outside
# Out of the hall: between two posts of its glass wall, under the bronze band at 2.44 (the garland above and the curtain beside it stay as they are).
OPENING = dict(x=[7.12, 7.80], y=[-.05, 2.44], z=[-2.36, -.24])
PASSAGE = dict(x=[7.54, 8.70], z=[-2.20, -.40], high=2.44)
STREET = dict(z=[-4.80, -3.20], high=2.30); PORCH = dict(x=[17.18, 18.75], z=[-5.15, -2.85], step=.30, y=-.02, steps=2)
GROUND = -.31

# ---- counter: its middle line runs east, turns with a quarter circle and meets the north wall; the western end is round
HALF, HIGH = .375, 1.04
LINE = dict(z=1.525, west=10.02, bend=14.70, turn=.90)                             # the round end is centred on (west, z); the bend on (bend, z + turn)
BEND = (LINE["bend"], LINE["z"] + LINE["turn"]); EASTX = LINE["bend"] + LINE["turn"]
LENGTH = [LINE["bend"] - LINE["west"], LINE["turn"] * math.pi / 2, N - BEND[1]]
def along(s, off=0.):
    """A point `s` metres along the counter's middle line, `off` metres towards the guests; and the way out to them (x, z)."""
    if s <= LENGTH[0]: return LINE["west"] + s, LINE["z"] - off, 0., -1.
    s -= LENGTH[0]
    if s <= LENGTH[1]:
        a = s / LINE["turn"]; r = LINE["turn"] + off; return BEND[0] + r * math.sin(a), BEND[1] - r * math.cos(a), math.sin(a), -math.cos(a)
    s -= LENGTH[1]; return EASTX + off, BEND[1] + s, 1., 0.
face = lambda x, z: math.degrees(math.atan2(x, z)) % 360

# ---- the back bar along the north wall
BACK = dict(x=[9.20, 15.05], deep=.56, high=.94, shelf=.30, mirror=dict(x=12.13, half=1.12, foot=1.02, spring=1.72, rise=1.02), bays=[[9.32, 10.88], [13.38, 14.94]], shelves=[1.30, 1.70, 2.10, 2.50], sign=[12.13, 3.10])

# ---- places to sit: kind, x, z, faces, height of what one sits on
STOOLS, seats = [], []
for x in (10.30, 11.10, 11.90, 12.70, 13.50, 14.30): STOOLS.append((x, LINE["z"] - HALF - .53, 0.))
x, z, nx, nz = along(LENGTH[0] + LENGTH[1] * .56, HALF + .53); STOOLS.append((x, z, face(-nx, -nz)))
for x, z, f in STOOLS: seats.append(["BarStool", x, z, f, .74])
TABLES = [dict(x=10.55, z=-3.15, r=.40, chairs=[60, 180, 300]), dict(x=13.05, z=-2.55, r=.40, chairs=[35, 155, 275]), dict(x=15.55, z=-.95, r=.40, chairs=[195, 315, 75])]
for t in TABLES:
    for a in t["chairs"]: q = math.radians(a); seats.append(["BarChair", t["x"] + .84 * math.sin(q), t["z"] + .84 * math.cos(q), (a + 180) % 360, .47])
BENCH = dict(x=[9.20, 11.95], z=[-5.92, -5.36], high=.47, back=1.12, seats=4)
for k in range(BENCH["seats"]): seats.append(["BarBench", BENCH["x"][0] + (k + .5) * (BENCH["x"][1] - BENCH["x"][0]) / BENCH["seats"], -5.55, 0., .47])
HEARTH = dict(x=14.00, half=.80, deep=.50, high=1.22, mouth=[.44, .62], step=[.98, .86, .07])

# ---- windows: [wall, middle along it, half width, sill, spring of its arch]
WINDOWS = [["south", 9.98, .46, 1.24, 2.22], ["south", 11.17, .46, 1.24, 2.22], ["east", -1.95, .50, .92, 2.16], ["east", -.55, .50, .92, 2.16], ["east", .85, .50, .92, 2.16], ["east", 2.60, .42, 1.10, 2.16],
           ["west", -4.95, .46, 1.02, 2.16], ["west", -3.70, .46, 1.02, 2.16], ["west", .90, .46, 1.02, 2.16], ["west", 2.25, .46, 1.24, 2.16], ["north", 16.45, .36, 1.36, 2.30]]

# ---- light. `lamps`: [name, x, y, z, colour, strength, how large, kind]; `real` says which of them the game lights with a lamp of its own, the rest is baked
warm, amber, moon, fire, neon = [1., .66, .34], [1., .54, .20], [.34, .52, 1.], [1., .42, .12], [.42, .86, 1.]
PENDANTS = [(10.30, 1.42), (11.44, 1.42), (12.58, 1.42), (13.72, 1.42), (14.86, 1.44), (15.52, 2.36)]
lamps = [["pendant", x, 2.02, z, warm, 1.75, .10, "down"] for x, z in PENDANTS]
lamps += [["shade over a table", t["x"], 2.10, t["z"], warm, 1.45, .10, "down"] for t in TABLES]
lamps += [["fire", HEARTH["x"], .34, S + .34, fire, 3.2, .20, "fire"]]
lamps += [["sconce", x, 1.98, z, amber, .60, .07, "wall"] for x, z in ((12.45, S + .14), (15.55, S + .14), (E - .14, .15 - 1.40), (E - .14, .15), (W + .14, -2.62), (W + .14, .10))]
lamps += [["candle", t["x"], .83, t["z"], amber, .085, .03, "wall"] for t in TABLES]
lamps += [["passage", (HALL_WALL + W) / 2, 2.20, sum(PASSAGE["z"]) / 2, warm, .62, .09, "wall"]]
real = [["counter west", 11.30, 2.25, 1.05, warm, 1.15, 4.2], ["counter east", 14.30, 2.25, 1.05, warm, 1.15, 4.2], ["hearth", HEARTH["x"], .75, S + .95, fire, 1.5, 4.6]]

# ---- what C's hands need: name, x, y, z, turn. On the worktop behind the counter (.90 high) unless another height is said
WORK = .90; top = BACK["high"]; tools = []
def tool(name, x, z, turn=0, y=None): tools.append([name, r3(x), r3(WORK if y is None else y), r3(z), turn])
for name, x, turn in (("shaker", 11.62, 0), ("mixing glass", 11.86, 0), ("jigger", 12.06, 20), ("strainer", 12.24, -35), ("bar spoon", 12.42, 8), ("muddler", 12.58, -12)): tool(name, x, 1.99, turn)
for name, x, z, turn in (("ice bucket", 13.02, 2.00, 0), ("ice block", 13.44, 2.00, 6), ("ice pick", 13.70, 2.02, 74), ("citrus board", 11.10, 2.00, 0), ("citrus press", 10.72, 2.00, -18), ("jars", 14.06, 2.00, 0)): tool(name, x, z, turn)
for name, x, z, turn in (("coasters", 13.86, 1.72, 0), ("napkins", 14.40, 1.66, 12), ("straws", 11.30, 1.74, 0), ("picks", 11.42, 1.74, 0), ("menu card", 12.13, 1.42, 180), ("tip jar", 12.62, 1.62, 0)): tool(name, x, z, turn, HIGH)
machines = [["till", 10.52, top, 3.565, 180], ["espresso machine", 9.66, top, 3.565, 180], ["soda siphon", 13.62, top, 3.56, 180], ["radio", 14.52, top, 3.565, 180], ["clock", W + .02, 2.88, -1.30, 90], ["gramophone", 16.45, .78, 3.58, 200], ["dart board", 16.98, 1.73, 1.72, 270]]
TAPS = [[13.12, HIGH, 1.70, 0], [13.24, HIGH, 1.70, 0], [13.36, HIGH, 1.70, 0]]
places = []
for k in range(24):
    s = .10 + (LENGTH[0] + LENGTH[1] * .9 - .10) * k / 23; x, z, nx, nz = along(s, .205); places.append([r3(x), HIGH, r3(z), r3(face(nx, nz))])

# ---- what is solid
boxes = []
def box(name, x0, x1, y0, y1, z0, z1, yaw=0): boxes.append(dict(name="Bar " + name, center=[r3((x0 + x1) / 2), r3((y0 + y1) / 2), r3((z0 + z1) / 2)], size=[r3(abs(x1 - x0)), r3(abs(y1 - y0)), r3(abs(z1 - z0))], yaw=r3(yaw)))
def turned(name, x, z, sx, sz, y0, y1, yaw): boxes.append(dict(name="Bar " + name, center=[r3(x), r3((y0 + y1) / 2), r3(z)], size=[r3(sx), r3(y1 - y0), r3(sz)], yaw=r3(yaw)))
P, D, O = PASSAGE, STREET, PORCH; FOOT = -.62; t = WALL
box("floor", W - t, E + t, -.26, 0, S - t, N + t); box("passage floor", 7.50, W - t, -.26, 0, P["z"][0] - .14, P["z"][1] + .14)
box("wall north", W - t, E + t, FOOT, EAVES, N, N + t); box("wall south", W - t, E + t, FOOT, EAVES, S - t, S)
box("wall west", W - t, W, FOOT, EAVES, S, P["z"][0]); box("wall west", W - t, W, FOOT, EAVES, P["z"][1], N); box("wall west", W - t, W, P["high"], EAVES, P["z"][0], P["z"][1])
box("wall east", E, E + t, FOOT, EAVES, S, D["z"][0]); box("wall east", E, E + t, FOOT, EAVES, D["z"][1], N); box("wall east", E, E + t, D["high"], EAVES, D["z"][0], D["z"][1])
box("ceiling", W - t, E + t, 3.76, 3.94, S - t, N + t)   # (higher than one sees it: whoever gets up from a stool is looked for from 3.67 downwards)
# The roof has two slopes with snow on them and its ridge from south to north; one may stand up there, a snowball stays there.
half, rise = (E - W) / 2 + t + .32, RIDGE - EAVES; pitch = math.degrees(math.atan2(rise, half)); ROOF = dict(half=r3(half), over=.32, pitch=r3(pitch))
for k in range(5): a = half * (1 - (k + 1) / 5.); y = EAVES + rise * (k + .5) / 5; box("roof", (W + E) / 2 - half * (1 - k / 5.), (W + E) / 2 + half * (1 - k / 5.), 3.76, y, S - t - .32, N + t + .32)
box("passage wall", HALL_WALL, W - t, FOOT, P["high"], P["z"][0] - .14, P["z"][0]); box("passage wall", HALL_WALL, W - t, FOOT, P["high"], P["z"][1], P["z"][1] + .14); box("passage roof", 7.42, W - t, P["high"], P["high"] + .16, P["z"][0] - .14, P["z"][1] + .14)
box("porch", O["x"][0] - .02, O["x"][1], -.40, O["y"], *O["z"]); box("porch step", O["x"][1], O["x"][1] + O["step"], -.45, (GROUND + O["y"]) / 2, *O["z"])
for z in O["z"]: q = z + (.09 if z < -4 else -.09); box("porch post", O["x"][1] - .18, O["x"][1] - .04, O["y"], 2.42, q - .07, q + .07); box("porch rail", O["x"][0], O["x"][1] - .18, O["y"], .80, q - .04, q + .04)
box("porch roof", O["x"][0], O["x"][1] + .22, 2.46, 2.62, O["z"][0] - .2, O["z"][1] + .2)
# Counter: the round end as a turned square and a narrower box, the straight run, four pieces round the bend, the run to the wall.
H = HALF - .03; box("counter", LINE["west"], LINE["bend"], 0, HIGH, LINE["z"] - H, LINE["z"] + H); turned("counter end", LINE["west"], LINE["z"], 2 * H * .765, 2 * H * .765, 0, HIGH, 45); box("counter end", LINE["west"] - H * .92, LINE["west"], 0, HIGH, LINE["z"] - H * .38, LINE["z"] + H * .38)
for k in range(4):
    a = (k + .5) * math.pi / 8; r = LINE["turn"]; L = 2 * (r + H) * math.tan(math.pi / 16); turned("counter bend", BEND[0] + r * math.sin(a), BEND[1] - r * math.cos(a), L, 2 * H, 0, HIGH, -math.degrees(a))
box("counter", EASTX - H, EASTX + H, 0, HIGH, BEND[1], N)
box("back bar", BACK["x"][0], BACK["x"][1], 0, BACK["high"], N - BACK["deep"], N); box("back bar shelves", BACK["x"][0], BACK["x"][1], BACK["high"], 2.86, N - .32, N)
for x, z, f in STOOLS: turned("stool", x, z, .36, .36, 0, .74, f)
for t_ in TABLES: k = t_["r"] * .765 * 2; turned("table", t_["x"], t_["z"], k, k, .70, .76, 0); turned("table", t_["x"], t_["z"], k, k, .70, .76, 45); turned("table foot", t_["x"], t_["z"], .30, .30, 0, .70, 0)
for kind, x, z, f, high in seats:
    if kind == "BarChair": q = math.radians(f); turned("chair", x, z, .46, .44, 0, high, f); turned("chair back", x - .22 * math.sin(q), z - .22 * math.cos(q), .44, .07, high, .92, f)
B = BENCH; box("bench", *B["x"], 0, B["high"], *B["z"]); box("bench back", *B["x"], B["high"], B["back"], S, S + .13)
h = HEARTH; box("hearth", h["x"] - h["half"], h["x"] + h["half"], 0, h["high"], S, S + h["deep"]); box("chimney breast", h["x"] - h["half"] + .1, h["x"] + h["half"] - .1, h["high"], CEIL, S, S + .30); box("hearth stone", h["x"] - h["step"][0], h["x"] + h["step"][0], 0, h["step"][2], S, S + h["step"][1])
box("chimney", h["x"] - .34, h["x"] + .34, 4.2, 5.75, S - .10, S + .46); box("gramophone table", 16.15, 16.75, 0, .78, 3.28, 3.88)

turned("signpost", 22.4, -7.0, .24, .24, GROUND, 2.5, 0)
# ---- what stood on the plot and goes elsewhere: [name of its box in the world, from x, z, to x, z, turned by]; the snowman becomes the doorman
MOVED = [["Grounds Bench", 11.20, .30, 17.72, -.55, 0], ["Grounds lamp post", 10.20, 3.00, 19.35, -5.55, 0], ["Tree trunk", 16.658, 3.531, 19.15, 4.55, 0], ["Tree trunk", 16.859, 4.90, 18.15, 6.95, 0], ["Tree trunk", 17.51, 4.141, 20.85, 5.95, 0]]
POST = [22.4, -7.0]                                                                # its signpost, where the ways from station and observatory meet
SNOWMAN = [13.4, -2.6, 19.30, -2.45, 285]
# Snow within these rectangles is pressed down to `y`, in world and mod by the same rule: every corner of a drift that lies in one of them and higher than `y`.
# Pillows of snow that lie on what stood here are part of one large mesh of the grounds: what of it is over the plot goes.
CLEAR = [dict(part="Grounds snow caps", x=[7.95, E + t + .5], y=[-.35, 5.5], z=[S - t - .2, N + t + .3])]
LEVEL = [dict(x=[HALL_WALL - .3, E + t + .06], z=[S - t - .06, N + t + .06], y=-.37), dict(x=[O["x"][0], 19.95], z=[O["z"][0] - .35, .95], y=-.37)]   # the second is the forecourt: shovelled from the porch to the bench under the windows

# ---- what others had here. The prison's cellar way came out of a pair of doors at the hall's glass wall, half of them under the bar's: they stand a little further north along the same wall now, in
# a hollow of the snow. And whoever falls from the High Road is steered to open ground: house, porch, forecourt and what was moved are none any more (sky_road.json: two letters a metre say the way).
escape = json.loads((ROOT / "Server/data/prison_escape.json").read_text())["shelf"]["door"]; CELLAR = dict(by=[0., 0., 3.95]); hatch = [escape[0], escape[2] + CELLAR["by"][2]]
LEVEL.append(dict(x=[7.24, hatch[0] + 1.75], z=[hatch[1] - 1.35, hatch[1] + 1.25], y=-.37))
def closed(x, z):
    if W - t - 1.3 <= x <= E + t + 1.4 and S - t - 1.3 <= z <= N + t + 1.4: return True
    if 7. <= x <= 20.9 and O["z"][0] - .9 <= z <= 1.4 or math.hypot(x - hatch[0], z - hatch[1]) < 2.2: return True
    return any(math.hypot(x - m[3], z - m[4]) < (2.1 if "trunk" in m[0] else 1.3) for m in MOVED) or math.hypot(x - SNOWMAN[2], z - SNOWMAN[3]) < 1.3 or math.hypot(x - POST[0], z - POST[1]) < 1.3
def road_rows():
    d = json.loads((ROOT / "Server/data/sky_road.json").read_text()); x0, z0 = d["corner"]; ch = lambda c: 92 if c == "~" else ord(c); rows, cols = len(d["land"]), len(d["ground"][0]); way = [[(ch(r[2 * c]) - 80, ch(r[2 * c + 1]) - 80) for c in range(cols)] for r in d["land"]]; shut = lambda r, c: closed(x0 + c + .5, z0 + r + .5); fine = [(r, c) for r in range(rows) for c in range(cols) if way[r][c] == (0, 0) and not shut(r, c)]; out = []
    for r in range(rows):
        land, low, new = [], list(d["ground"][r]), False
        for c in range(cols):
            a, b = way[r][c]
            if shut(r + b, c + a): q = min(fine, key=lambda f: ((f[0] - r) ** 2 + (f[1] - c) ** 2, f)); a, b, new = q[1] - c, q[0] - r, True; low[c] = d["ground"][q[0]][q[1]]
            land.append(chr(80 + a) + chr(80 + b))
        if new: out.append([r, "".join(land).replace("\\", "~"), "".join(low).replace("\\", "~")])
    return out
ROAD_ROWS = road_rows()

out = dict(schema=1, name=dict(ru="Полярная звезда", en="Polar Star"), room=dict(x=[W, E], z=[S, N], wall=WALL, ceiling=CEIL, beam=BEAM, eaves=EAVES, ridge=RIDGE, ground=GROUND), roof=ROOF, opening=OPENING, passage=PASSAGE, street=STREET, porch=PORCH,
    counter=dict(line=LINE, half=HALF, high=HIGH, worktop=WORK, length=[r3(v) for v in LENGTH], places=places, behind=dict(x=[W, EASTX - HALF], z=[LINE["z"] + HALF, N - BACK["deep"]])), back=BACK,
    stools=[[r3(x), .74, r3(z), r3(f)] for x, z, f in STOOLS], tables=TABLES, bench=BENCH, hearth=HEARTH, windows=WINDOWS, lamps=lamps, real=real, tools=tools, machines=machines, taps=TAPS,
    rail=dict(at=[[r3(10.62 + .17 * k), HIGH + .20, 1.835] for k in range(10)], faces=0), menu=[12.13, HIGH, 1.42, 180], jar=[12.62, HIGH, 1.62], grille=dict(x=BACK["x"], z=N - .36, y=[BACK["high"] + .02, 2.80]),
    seats=[dict(on=k, position=[r3(x), r3(high - .455), r3(z)], face=r3(f)) for k, x, z, f, high in seats], moved=MOVED, snowman=SNOWMAN, level=LEVEL, clear=CLEAR, post=POST, cellar=CELLAR, land=ROAD_ROWS, colliders=boxes)
if __name__ == "__main__":
    text = json.dumps(out, ensure_ascii=False, separators=(",", ":")) + "\n"
    for p in ("Authoring/Bar/bar.json", "Server/data/bar.json"): (ROOT / p).write_text(text)
    # Room for a body (0.2 m, and a hand's breadth): the ways nobody may be stuck in.
    ways = dict(behind=LINE["west"] - HALF - W, aisle=N - BACK["deep"] - LINE["z"] - HALF, stools_to_table=min(s[1] for s in STOOLS) - .18 - max(t["z"] for t in TABLES) - .40, niche=E - EASTX - HALF)
    print(len(text), "bytes,", len(boxes), "boxes,", len(seats), "seats,", len(lamps), "lamps,", len(real), "real; ways:", {k: round(v, 2) for k, v in ways.items()})
    estate = json.loads((ROOT / "Server/data/cabaret.json").read_text())["colliders"]
    for name, x, z, u, v, turn in MOVED: assert any(c["name"] == name and math.hypot(c["center"][0] - x, c["center"][2] - z) < .06 for c in estate), (name, x, z)
    taken = [(m[3], m[4], m[0]) for m in MOVED] + [(SNOWMAN[2], SNOWMAN[3], "snowman")]
    for x, z, name in taken:
        near = min((math.hypot(max(0, abs(x - c["center"][0]) - c["size"][0] / 2), max(0, abs(z - c["center"][2]) - c["size"][2] / 2)), c["name"]) for c in estate if c["size"][0] < 9 and c["center"][1] < 3 and not any(c["name"] == m[0] and math.hypot(c["center"][0] - m[1], c["center"][2] - m[2]) < .06 for m in MOVED) and not c["name"].endswith("Tree gap"))
        others = min(math.hypot(x - a, z - b) for a, b, n in taken if (a, b) != (x, z)); print("  %-18s to (%.2f, %.2f): %.2f m to %s, %.2f m to the next moved" % (name, x, z, near[0], near[1], others))
