"""Fit architectural detail to the two *existing* maps, without rebaking either atlas.
Run after quest_wing.py. Coordinates follow the server (metres, Y up).
"""
import json
from math import cos, sin, tau, pi, dist, sqrt
from pathlib import Path
from meshio_cabaret import read_glb
from estate.interiors import FINISHES, furnish

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / 'Mod/Venue/rooms.json'
LAYOUT = json.loads((ROOT / 'Authoring/quest/layout.json').read_text())


class Room:
    def __init__(self):
        self.parts = []

    def box(self, paint, x, y, z, w, h, d):
        assert min(w, h, d) > .001
        self.parts.append([paint, x, y, z, w, h, d])

    def rod(self, paint, a, b, radius, end=None, sides=8):
        assert dist(a, b) > .002 and radius > 0
        self.parts.append([paint, *a, *b, radius, radius if end is None else end, sides])

    def disc(self, paint, x, y, z, r, h, end=None):
        self.rod(paint, (x, y, z), (x, y+h, z), r, end, 12)

    def ring(self, paint, x, y, z, radius, gauge, sides=16):
        def at(i):
            return x+radius*cos(tau*i/sides), y, z+radius*sin(tau*i/sides)
        for i in range(sides):
            self.rod(paint, at(i), at(i+1), gauge, sides=6)

    def rim(self, paint, x, y, z, w, d, t=.032):
        for sign in (-1, 1):
            self.box(paint, x, y, z+sign*(d-t)/2, w, .009, t)
            self.box(paint, x+sign*(w-t)/2, y, z, t, .009, d-2*t)

    def panel(self, paint, a, b, c, d=None):
        self.parts.append([paint, *a, *b, *c, *(d or c)])

    def pendant(self, x, y, z, top, glow):
        # Fluted metal shade, opal diffuser, finial, stem and stepped ceiling rose.
        self.disc('wood', x, top-.062, z, .19, .065, .24)
        self.disc('gold', x, top-.09, z, .095, .03, .17)
        self.disc('iron', x, y+.20, z, .021, top-y-.28)
        self.disc('gold', x, y+.15, z, .115, .12, .046)
        self.disc('iron', x, y+.028, z, .315, .17, .10)
        self.disc('gold', x, y+.009, z, .325, .034)
        self.disc(glow, x, y-.15, z, .13, .16, .249)
        self.disc('gold', x, y-.19, z, .075, .04, .144)
        self.disc('iron', x, y-.25, z, .018, .062, .066)
        for i in range(6):
            dx, dz = cos(i*pi/3), sin(i*pi/3)
            self.rod('gold', (x+.137*dx, y-.15, z+.137*dz), (x+.26*dx, y+.014, z+.26*dz), .011, sides=5)

    def truss(self, x, y, z, span, rise, along_x, metal):
        def at(t, dy):
            return (x+t, y+dy, z) if along_x else (x, y+dy, z+t)
        self.box('wood', x, y, z, span if along_x else .125, .14, .125 if along_x else span)
        self.rod(metal, at(0, 0), at(0, rise), .052)
        for sign in (-1, 1):
            self.rod(metal, at(sign*span*.39, 0), at(0, rise*.78), .037)
            for t in (.17, .39):
                self.box('gold', *at(sign*span*t, 0), .075 if along_x else .14, .156, .14 if along_x else .075)


def estate():
    doc, _ = read_glb(ROOT / 'Map/StarlightCabaret.glb')
    lights = {n['name']: n['translation'] for n in doc['nodes'] if 'mesh' not in n}
    rooms = {}
    for name, x, width, lamp in [('ribbons', -9, 8, 'Workshop pendant'), ('foyer', 0, 10, 'Cloakroom lamp'),
                                 ('hearth', 9, 8, 'Bell room lamp')]:
        r = rooms[name] = Room()
        lx, ly, nz = lights[lamp]
        r.pendant(lx, ly, -nz, 4.77-.338*abs(nz-10.75), 'honey')
        for side in (-1, 1):
            r.truss(x+side*width*.40, 3.55, -10.75, 6.52, 1.15, False, 'iron')
            # Close the daylight slit between the wall plate and sloping soffit.
            r.box('wood', x, 3.54, -10.75+side*3.25, width, .20, .165)
        r.box('wood', x, 3.36, -14, 2.83, .33, .16)
        # The shop emblems hang from two rods in front of the gable tie.
        for dx in (-.52, .52):
            r.rod('iron', (x+dx, 3.38, -14.97), (x+dx, 3.38, -14.44), .033)
        r.rod('gold', (x, 3.78, -14.98), (x, 3.78, -14.82), .047)
    # Tie the four side lintels into the gables, including the two end bays.
    for x in (-13, -5, 5, 13):
        r = rooms['ribbons' if x < 0 else 'hearth']
        r.box('wood', x, 3.325, -10.75, .17, .266, 2.78)
        r.box('gold', x, 3.22, -10.75, .182, .028, 2.68)
    # The hooks, bells and wrapping star used to end just short of their supports.
    for x in (-4.26, -3.22):
        rooms['foyer'].rod('gold', (x, 1.72, -7.98), (x, 1.86, -7.98), .026)
    for i in range(3):
        x = 6.75+.92*i
        rooms['hearth'].disc('gold', x, 1.88+.095*i, -8.38, .04, .205-.08*i)
    rooms['ribbons'].disc('gold', -9, 1.195, -8.82, .084, .036, .032)
    rooms['ribbons'].disc('iron', -9, 1.23, -8.82, .019, .37)
    r = rooms['conservatory'] = Room()
    # Brass fanlight inside the existing arrival transom. Keep 2.94 m clear below.
    for side in (-1, 1):
        for k in range(1, 5):
            r.rod('gold', (0, 3.30, -7.42), (side*.31*k, 4.04, -7.42), .019)
    r.box('wood', 0, 3.35, -7.51, 2.75, .13, .145)
    for z in (-3.66, 0, 3.66):
        r.disc('gold', 0, 6.66, z, .11, .09, .21)
        r.ring('gold', 0, 6.65, z, .36, .024)
        for sign in (-1, 1):
            r.rod('gold', (0, 6.72, z), (sign*.36, 6.65, z), .022)
    r = rooms['archive'] = Room()
    x, y, nz = lights['Postal cabinet glow']
    r.pendant(x, y, -nz, 3.46+2.35*sqrt(1-((x+17)/4.12)**2), 'honey')
    # Foot the five shelving units and carry their two existing floating shelf lights.
    r.box('wood', -23.3, .072, -10.37, 3.3, .144, .41)
    for x in (-24.3, -22.1):
        r.rod('gold', (x, 2.64, -10.50), (x, 2.64, -10.86), .026)
        r.disc('gold', x, 2.64, -10.86, .045, .037, .093)
    for name, x, w, h, lamp in [('tickets', -9, 8, 4.40, 'Ticket office pendant'), ('station', 0, 10, 5.35, 'Platform apron'),
                                ('keeper', 0, 8, 4.15, 'Keepsake glow')]:
        r = rooms[name] = Room()
        z, half = (-38.5, 3.04) if name == 'keeper' else (-31.5, 4.12)
        lx, ly, nz = lights[lamp]
        # Leave air above the bell jar finial at the keeper's table.
        rise = {'keeper': .34, 'tickets': .49}.get(name, 0)
        r.pendant(lx, ly+rise, -nz, h-.045-(h-3.47)*abs(nz+z)/half, 'honey')
        for side in (-1, 1):
            r.truss(x+side*w*.44, 3.46, z, half*2-.10, h-3.56, False, 'gold')
    rooms['tickets'].box('wood', -9, 3.34, -27.5, 2.84, .31, .155)
    for x in (-11.9, -10.46, -9.03):
        for y in (1.55, 2.55):
            rooms['tickets'].box('wood', x, y, -35.37, .94, .10, .22)
    # Axle between the two sides of the ticket press.
    rooms['tickets'].rod('iron', (-9.29, 1.8, -34.32), (-9.09, 1.8, -34.32), .022)
    # The sleigh's rear crossbar sits beyond the sides of the body.
    for z in (-18.77, -17.71):
        rooms['foyer'].rod('gold', (5.65, .72, z), (5.89, .635, z), .027)
    # A leather loop through the dispatch tag, tied to the sleigh's raised back.
    for x in (4.32, 4.68):
        rooms['foyer'].rod('wood', (x, .94, -18.83), (4.81, 1.06, -18.81), .019)
    # The exhibition engine's wheel gauge is narrower than the painted rails.
    for z in (-28.88, -28.62):
        rooms['station'].box('iron', 0, 1.13, z, 8.28, .07, .046)
    r = rooms['icehouse'] = Room()
    for x, z in ((8, -32.8), (8, -29.5), (11, -29.5)):
        r.disc('gold', x, .78, z, .085, .29, .058)
    r.box('wood', 9, 3.34, -27.5, 2.84, .31, .155)
    # Graduated collars distinguish the three turning plinths from the two fixed ends.
    for lamp, (x, y, nz) in lights.items():
        if lamp.startswith('Ice well '):
            r.disc('gold', x, .204, -nz, .385, .043, .374)
            r.disc('ice', x, .249, -nz, .371, .019, .366)
            r.disc('iron', x, .27, -nz, .365, .032, .36)
    r = rooms['observatory'] = Room()
    # Telescope foot pads meet the polygonal floor and the reading lamp sits on the atlas desk.
    for i in range(3):
        x, z = 17.35+.74*cos(i*tau/3), -10.69+.74*sin(i*tau/3)
        r.disc('iron', x, .005, z, .112, .065, .086)
        r.disc('gold', x, .07, z, .085, .025, .069)
    r.disc('gold', 18.8, 1.053, -8.52, .106, .054, .053)
    r.disc('iron', 18.8, 1.107, -8.52, .031, .25)
    r.disc('gold', 18.8, 1.355, -8.52, .09, .029, .097)
    r.disc('gold', 18.55, 1.052, -8.51, .033, .12)
    furnish(rooms)
    return rooms


def fittings(r, shell, items, edits):
    cx, _, cz = shell['center']
    w, h, d = shell['size']
    name = shell['room']
    glow = {'photolab': 'red', 'greenhouse': 'jade', 'mirrors': 'ice', 'belfry': 'ice'}.get(name, 'honey')
    metal = 'iron' if shell['trim'] == 'iron' else 'gold'
    # Beam shoes and paired diagonal knee braces. Keep the glass partition and
    # gallery sight lines open and avoid the high map and ladder in the tall rooms.
    count = max(2, round(d/2.4))
    for i in range(count):
        z = cz-d/2+d*(i+.5)/count
        for side in (-1, 1):
            x = cx+side*w/2
            r.box(metal, x-side*.205, h-.116, z, .105, .234, .207)
            if h >= 4 and name not in ('floor', 'library') and not (name == 'belfry' and i == count-1):
                r.rod('wood', (x, h-.66, z), (x-side*.70, h-.18, z), .069)
                r.box(metal, x-side*.054, h-.638, z, .112, .18, .196)
    for node, kind, pos, size in items:
        x, y, z = pos
        width, height, depth = size
        # Keep the feet outside the skirting and the uprights clear of wall posts.
        if name == 'library' and kind == 'step_ladder':
            edits[node] = [-.10, 0, 0, 1, 1, 1]
            for dz in (-.3, .3):
                r.box('iron', 223.92, 2.93, z+dz, .16, .065, .06)
        elif name == 'library' and kind == 'bookshelf':
            edits[node] = [0, 0, -.056, 1, 1, 1]
        elif name == 'library' and kind == 'candelabra_stand' and x < 216.5 and abs(z+49) < .1:
            edits[node] = [.07, 0, 0, 1, 1, 1]
        elif name == 'floor' and kind == 'leather_armchair' and x < 157:
            edits[node] = [-.145, 0, 0, 1, 1, 1]
        elif name == 'belfry' and kind == 'step_ladder':
            edits[node] = [0, 0, -.04, 1, 1, 1]
        elif name == 'telegraph' and kind == 'hand_truck':
            edits[node] = [0, 0, .07, 1, 1, 1]
        elif name == 'telegraph' and kind == 'grandfather_clock':
            edits[node] = [0, 0, -.04, 1, 1, 1]
        elif name == 'wardrobe' and kind == 'steamer_trunk_stack':
            edits[node] = [0, 0, .06, 1, 1, 1]
        elif name == 'chest' and kind == 'wooden_crate':
            edits[node] = [-.05, 0, 0, 1, 1, 1]
        elif name == 'snowman' and kind == 'fir_decorated':
            edits[node] = [.15, 0, 0, .78, 1, .78]
        elif name == 'snowman' and kind == 'open_barrel':
            edits[node] = [-.12, 0, 0, 1, 1, 1]
        elif kind == 'speaking_horn' and name == 'safe':
            # Opposite bell mouths had been buried halfway inside the partition.
            direction = 1 if x > 249 else -1
            edits[node] = [direction*(depth/2-.022), 0, 0, 1, 1, 1]
            r.rod('gold', (x, 2.05, z), (x+direction*.20, 2.05, z), .066)
        elif kind == 'sled' and name == 'snowman':
            # A decorative wall rack above the snowdrift, clear of the server's walkable floor.
            edits[node] = [0, .94, -.19, .91, .67, .86]
            for dx in (-.38, .38):
                r.box('iron', x+dx, 1.36, 9.67, .048, .058, .65)
                r.box('wood', x+dx, 1.55, 9.94, .093, .57, .112)
        elif kind == 'persian_rug':
            # Leave the existing QuestFloor.HideRug behaviour in charge of the moving grid.
            edits[node] = [0, -y-.001, 0, 1, .016/height, 1]
        elif kind == 'armoire':
            # The original is a 14 cm facade in an 80 cm solid. Extend its case to the back wall.
            edits[node] = [0, 0, -.31, .87, 1, 1]
            r.box('wood', x, 1.095, z+.094, 1.67, 2.19, .67)
            r.box('gold', x, 2.19, z+.094, 1.71, .034, .68)
        elif kind == 'potted_palm':
            # Keep the pots on their authored axes. Compact the crowded north-west pair.
            spread = min(1, 1.45/width)
            if x < cx-2 and z > cz+2.9:
                spread = .65 if height > 1 else 1
            if spread < 1:
                edits[node] = [0, 0, 0, spread, 1, spread]
        elif kind == 'pendant_lamp':
            # The same glass shade was stretched uniformly to fit every drop.
            # Fit its cap to the nearest beam underside and keep a constant shade width.
            beam = min(abs(z-(cz-d/2+d*(i+.5)/count)) for i in range(count))
            top = h-(.22 if beam < .09 else 0)
            edits[node] = [0, 0, 0, .39/width, (top-y+.002)/height, .39/depth]
            r.disc(metal, x, top-.044, z, .131, .046, .185)
            r.disc('gold', x, top-.069, z, .071, .028, .123)
            r.ring(glow, x, y+.32*(top-y), z, .158, .017, 12)
        elif kind in ('landscape_painting', 'railway_map', 'notice_board', 'gilded_frame', 'clock_face', 'wall_gauge', 'tool_rack', 'brass_gear'):
            # The face of a board must stay behind the live writing and the wardrobe photo.
            # Inset deep backs and fasten the thin ones on cleats, without moving their fronts out.
            if name == 'safe' and kind == 'wall_gauge':
                # This gauge faces the records room, on the partition at x=249.
                edits[node] = [depth/2-.022, 0, 0, 1, 1, 1]
                continue
            side_wall = w/2-abs(x-cx) < d/2-abs(z-cz)
            nx = (1 if x < cx else -1) if side_wall else 0
            nz = 0 if side_wall else (1 if z < cz else -1)

            def rail(u, level, offset, length, thick, deep, paint):
                r.box(paint, x+nx*offset+nz*u, level, z+nz*offset+nx*u,
                      deep if side_wall else length, thick, length if side_wall else deep)
            # Keep the pair of decorative wheels legible, and the smallest print
            # at the same scale as the neighbouring gallery's frames.
            if kind == 'brass_gear' and width < .6:
                edits[node] = [0, 0, 0, .6/width, .6/width, 1]
            if kind == 'landscape_painting' and width < 1.54:
                edits[node] = [0, 0, 0, 1.54/width, 1.54/width, 1]
            gap = (w/2-abs(x-cx) if side_wall else d/2-abs(z-cz)) - depth/2
            if kind == 'tool_rack' and name in ('kitchen', 'range'):
                # Bridge the projecting beam with mounting blocks at the ends.
                offset = .15-gap
                edits[node] = [nx*offset, 0, 0, 1, 1, 1]
                for end in (-.55, .55):
                    rail(end, y+height*.74, offset-depth/2-.075, .09, .09, .15, 'wood')
            elif gap < 0:
                edits[node] = [-nx*gap, 0, -nz*gap, 1, 1, 1]
            elif gap > .003:
                for frac in (.26, .74):
                    rail(0, y+height*frac, -(depth+gap)/2, width*.55, min(.068, height*.14), gap+.006, 'wood')
            if kind == 'notice_board' and name not in ('cellar', 'warehouse'):
                # A hooded picture light above the existing board, never over the text.
                level = y+height+.073
                if name == 'wardrobe':
                    # The photograph uses most of the board. Give its three lines of
                    # instructions their own header below the light, clear of the gilt frame.
                    rail(0, 2.97, .066, 2.38, .705, .105, 'iron')
                    for edge in (-1, 1):
                        rail(0, 2.97+edge*.347, .125, 2.4, .03, .022, 'gold')
                    level = 3.41
                if level+.05 < h-.16:
                    for t in (-.43, .43):
                        rail(t, level, .069, .04, .047, .285, metal)
                    rail(0, level, .207, 1.28, .09, .105, metal)
                    rail(0, level-.052, .206, 1.18, .021, .071, glow)


def features(r, shell):
    name = shell['room']
    x, _, z = shell['center']
    w, h, d = shell['size']
    for obj in LAYOUT['solids']:
        if obj['room'] != name:
            continue
        a, b, c = obj['center']
        u, v, t = obj['size']
        top = b+v/2
        kind = obj['name']
        if kind in ('plate', 'bin_mat', 'desk', 'platform', 'counter', 'pedestal', 'axle_mat', 'tub_band'):
            r.rim('iron' if kind in ('plate', 'platform') else 'gold', a, top+.003, c, u-.014, t-.014)
            if name in ('mail', 'workshop', 'library') and kind in ('bin_mat', 'axle_mat', 'desk'):
                # Fit the labels behind the delivery zones, supported from the shelf or wall.
                # QuestRooms places its text on the near side of the same brass-edged plates.
                level = 1.46 if name == 'mail' else 1.75
                rear = c+t/2
                r.box('iron', a, level, rear+.077, u, .424, .056)
                for side in (-1, 1):
                    r.box('gold', a, level+side*.209, rear+.046, u, .023, .019)
                    r.box('gold', a+side*(u/2-.01), level, rear+.046, .02, .418, .019)
                    # In the library stop at the face of the bookcase.
                    depth = .24 if name == 'library' else z+d/2-rear-.10
                    r.box('wood', a+side*u*.33, level, rear+.10+depth/2, .048, .052, depth)
            if kind == 'axle_mat':
                r.ring('gold', a, top+.005, c, .446, .009, 24)
            if kind in ('desk', 'counter'):
                r.box('wood', a, b, c-t/2, .86*u, v*.69, .034)
                r.box('gold', a, top-.063, c-t/2-.019, .94*u, .026, .026)
                for sign in (-1, 1):
                    r.box('gold', a+sign*u*.41, b, c-t/2-.021, .023, v*.71, .009)
        elif kind == 'barrier':
            for side in (-1, 1):
                r.box('gold', a, top-.036, c+side*t/2, u-.08, .052, .019)
                for dx in (-2.5, -1.25, 0, 1.25, 2.5):
                    r.box('iron', a+dx, b, c+side*(t/2+.012), .09, v, .025)
        elif kind == 'pit':
            for sign in (-1, 1):
                # Separate the raised lip, the two recessed plank seats and the actual drop.
                edge = c+sign*t/2
                r.box('gold', a, -.117, edge+sign*.05, u-.04, .012, .09)
                r.box('iron', a, -.225, edge-sign*.02, u-.04, .21, .043)
                for i in range(-4, 5):
                    r.box('honey', a+i*.635, -.19, edge-sign*.043, .31, .039, .014)
                    r.box('gold', a+i*.635, .003, c+sign*2.36, .43, .009, .065)
                # Side returns close the open slit down the wall at both shelf ends.
                for side in (-1, 1):
                    r.box('iron', a+side*(u/2-.015), -.08, edge+sign*.55, .035, .16, 1.105)
        elif kind in ('glass', 'gallery_glass'):
            # Edge channels outline real dividers without a bar at eye level.
            for side in (-1, 1):
                if u < t:
                    r.box('iron', a, b, c+side*(t/2-.11), u+.038, v, .072)
                    r.box('gold', a, b+side*(v/2-.16), c, u+.021, .039, t)
                else:
                    r.box('iron', a+side*(u/2-.12), b, c, .086, v, t+.04)
                    r.box('gold', a, b+side*(v/2-.09), c, u, .046, t+.022)
        elif kind == 'cabinet':
            for i in range(5):
                r.box('gold', a-3+i*1.5, b, c-t/2, .032, v-.12, .04)
            for i in range(4):
                for j in range(4):
                    # Leave the brass pull clear. The letter is on the left half of the drawer.
                    r.box('iron', a-2.25+i*1.5-.36, .65+j*.6, c-t/2-.038, .39, .40, .014)
        elif kind == 'pipe_board':
            for sign in (-1, 1):
                r.box('gold', a, b+sign*(v/2-.048), c-t/2, u, .052, .049)
    if name in ('telegraph', 'photolab', 'floor', 'library'):
        # Only a light was present underneath the two readers' balconies.
        if name in ('floor', 'library'):
            r.disc('gold', x, 2.446, z-d/2+1.1, .256, .056)
            r.disc('honey', x, 2.38, z-d/2+1.1, .147, .071, .214)
        else:
            for sign in (-1, 1):
                for i in range(-3, 4):
                    r.box('gold', x+sign*.062, .96, z+i, .009, .039, .22)
    if name in ('belfry', 'warehouse'):
        for side in (-1, 1):
            r.truss(x, h-1.03, z+side*d*.25, w-.03, .995, True, 'iron')
    if name == 'warehouse':
        # A pair of bolted iron guides leads up the blank brick to the high button.
        for sign in (-1, 1):
            a = x+sign*.62
            r.box('iron', a, 3.26, z+3.945, .098, 4.38, .115)
            for level in (1.2, 2.25, 3.3, 4.35, 5.34):
                r.rod('gold', (a,level,z+3.9), (a,level,z+3.86), .033)
            r.rod('gold', (a,5.35,z+3.863), (x+sign*.28,5.21,z+3.863), .028)
    if name == 'boiler':
        for sign in (-1, 1):
            for level in (3.54, 3.74):
                r.rod('gold', (x+sign*3.79, level, z-4), (x+sign*3.79, level, z+4), .066)
                for dz in (-3.5, -1.5, 1.5, 3.5):
                    r.rod('iron', (x+sign*3.79, level, z+dz-.05), (x+sign*3.79, level, z+dz+.05), .085)
                    r.rod('iron', (x+sign*3.79, level, z+dz), (x+sign*4, level, z+dz), .032)


# The six brass pads and plinth are baked into the room mesh. Fit them and
# their frame together in the wall bay to the left of the moving gate.
RACK_X, RACK_SCALE = 192.35, .78


def supports(rooms):
    # The replacement halls already have baked fixtures. Close the gap between
    # each shade, its brass collar and the bottom of its ceiling rod.
    lamps = {
        'mailrush': [(199.8, 4.7, z) for z in (-6.6, -3.2, .2, 3.6)] +
                    [(192.1, 2.7, 6.45), (187.5, 2.6, -7.5), (195, 4.6, -5), (201, 4.4, -1)],
        'scales': [(200, 6.8, -34.5), (200, 5.2, -45.7), (194, 4.2, -31)]
    }
    for name, points in lamps.items():
        for x, y, z in points:
            rooms[name].disc('gold', x, y+.15, z, .039, .27, .021)
    # Wall bolts at both ends of the five bunting strings.
    for i in range(5):
        for x, z, dx in ((269.05, -50.5, -.07), (274.95, -49.9, .07)):
            z += 5.5*i
            rooms['curling'].rod('iron', (x, 4.15, z), (x+dx, 4.15, z), .035)
    yard = rooms['snowman']
    # Lantern loops, mitten ties and the backing under the gallery blueprint.
    for x, z in ((244.34, 7.4), (255.66, 8.2)):
        yard.disc('iron', x, 2.50, z, .021, .115)
    for z in (2.7, 2.82):
        yard.rod('wood', (244.12, 1.72, z), (244.12, 1.83, 2.7), .013)
    yard.box('wood', 247.6, 3.15, -1.935, 2.53, 1.7, .07)
    # Stand the instructions on the front edge of the cabinet so its lip
    # cannot hide the bottom line from a player standing at the controls.
    rooms['safe'].box('iron', 244.75, 2.64, -25, .14, .66, 2.65)
    rooms['warehouse'].box('iron', 159.4, 5.2, -3.93, .41, .41, .20)
    # Seat the hall lettering and order sheet on the walls behind them.
    for room, x, y, z, w, h in (('mailrush', 181.5, 4.7, 4.97, 7.76, 1.86),
                                ('scales', 202, 5.6, -29.03, 8.26, 2.06)):
        r = rooms[room]
        r.box('iron', x, y, z, w, h, .11)
        for side in (-1, 1):
            r.box('gold', x, y+side*(h/2-.05), z-.06, w-.09, .023, .016)
    rooms['mailrush'].box('wood', 187.5, 1.95, -8.935, 2.16, 1.32, .043)
    rooms['mailrush'].box('iron', 187.5, 2.91, -8.96, 2.56, .48, .12)
    rooms['mailrush'].box('iron', 192.5, 3.25, 5.055, 3.85, .54, .11)
    # The parcel stack stands on a little two-wheeled hand truck.
    mail = rooms['mailrush']
    mail.box('iron', 188, .079, 4.20, .93, .065, .43)
    for x in (187.63, 188.37):
        mail.rod('wood', (x-.04, .085, 4.38), (x+.04, .085, 4.38), .09)
        mail.box('iron', x, .67, 4.387, .044, 1.21, .055)
    mail.box('wood', 188, 1.265, 4.387, .81, .052, .062)
    # Two continuous ledgers carry the six pads of the weights rack.
    scales = rooms['scales']
    for y in (.25, .48):
        scales.box('wood', RACK_X, y, -29.32, 4.87*RACK_SCALE, .09, .52)
    for dx in (-2.25, 0, 2.25):
        x = RACK_X + dx*RACK_SCALE
        scales.box('iron', x, .24, -29.21, .105, .48, .45)


def design():
    rooms = estate()
    estate_rooms = list(rooms)
    # Retired props remain in the original atlas. Only dress the live shells.
    replacements = json.loads((ROOT/'Authoring/quest/replace_layout.json').read_text())['rooms']
    shells = LAYOUT['shells'] + [dict(v, room=k, trim='iron') for k, v in replacements.items()]
    docs = [read_glb(path)[0] for path in sorted((ROOT/'Map').glob('QuestWing*.glb'))]
    edits = {}
    for shell in shells:
        name = shell['room']
        r = rooms[name] = Room()
        items = []
        for doc, n in ((d, node) for d in docs for node in d['nodes']):
            if n.get('extras', {}).get('room') != name:
                continue
            mesh = doc['meshes'][n['mesh']]
            if not mesh['name'].startswith('Asset.') or n['name'].startswith('Prop.'):
                continue
            a = doc['accessors'][mesh['primitives'][0]['attributes']['POSITION']]
            size = [(hi-lo)*s for lo, hi, s in zip(a['min'], a['max'], n.get('scale', [1]*3))]
            x, y, z = n['translation']
            items.append((n['name'], mesh['name'][6:].split('.')[0], (x, y, -z), size))
        fittings(r, shell, items, edits)
        features(r, shell)
    supports(rooms)
    return {
        'estate': estate_rooms,
        'finishes': FINISHES,
        'rack': [RACK_X, RACK_SCALE],
        'fit': {k: [round(v, 6) for v in vs] for k, vs in edits.items()},
        'rooms': {k: [[p[0]]+[round(x, 5) for x in p[1:]] for p in r.parts] for k, r in rooms.items()}
    }


if __name__ == '__main__':
    data = design()
    OUTPUT.write_text(json.dumps(data, separators=(',', ':'))+'\n')
    print(len(data['rooms']), 'room batches,', len(data['fit']), 'adjusted instances')
