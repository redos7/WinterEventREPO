"""Shoes fitted to the animated semibot's left and right leg sockets, in metres."""
from math import cos, pi, sin, tau

from mens import Atelier, finish
from womens import material

# The tip of the original leg sits 0.5487 m below its pivot.
SOLE = -.549
SIDES = 28


def foot_ring(z, width, front, heel, rocker=0, squareness=.88):
    """Broader at the ball, narrower at the heel, raised slightly at the toe."""
    result = []
    for i in range(SIDES):
        a = tau*i/SIDES
        s, c = sin(a), cos(a)
        x = width * (1 if s >= 0 else -1) * abs(s)**squareness
        y = -(front if c >= 0 else heel) * c
        x *= 1 + .10*c
        result.append((x, y, z + rocker*max(0, c)**3))
    return result


def upper(shoe, name, rows, mat):
    shoe.rings(name, [foot_ring(*row) for row in rows], mat)


def welt(shoe, name, width, toe, heel, z, mat, thickness=.012):
    upper(shoe, name, [
        (z, width*.94, toe*.965, heel*.95, .005),
        (z+.003, width, toe, heel, .005),
        (z+thickness-.002, width, toe, heel, .005),
        (z+thickness, width*.965, toe*.985, heel*.97, .005)], mat)


def shaft_radius(z):
    # Measured cross-sections of the stock leg between ankle and knee.
    return .10552 + z*.1603


def cuff(shoe, name, z, height, radius, mat, crest=0):
    rows = []
    for dz, extra in ((0, -.002), (.002, .001), (height-.002, .0015), (height, -.001)):
        row = []
        for i in range(SIDES):
            a = tau*i/SIDES
            r = radius + extra + dz*.16
            row.append((r*sin(a), -r*cos(a), z+dz+crest*cos(a)))
        rows.append(row)
    shoe.rings(name, rows, mat)


def relief_star(shoe, x, y, z, width, height, mat):
    front = [(x + width*sin(i*pi/4)*(1 if i%2 == 0 else .35),
              y, z + height*cos(i*pi/4)*(1 if i%2 == 0 else .35)) for i in range(8)]
    verts = front + [(x, y-.003, z), (x, y+.002, z)]
    faces = [(8,(i+1)%8,i) for i in range(8)] + [(9,i,(i+1)%8) for i in range(8)]
    shoe.mesh('stamped guiding star', verts, faces, mat)


def parade_boot(shoe):
    black = finish('Kaspar / patent leather','251f2b',.28,.30)
    gold = finish('Wardrobe / satin old gold','dfaa51',.64,.34)
    wine = finish('Kaspar / claret shadow','66192c',.12,.48)
    welt(shoe,'stacked black outsole',.065,.155,.057,SOLE,black)
    upper(shoe,'polished parade boot',[
        (-.538,.063,.154,.055,.005),(-.526,.064,.154,.055,.007),
        (-.512,.060,.142,.052,.006),(-.494,.050,.106,.048,.005),
        (-.476,.042,.065,.045),(-.455,.039,.045,.042),
        (-.415,.046,.047,.047),(-.341,.058,.059,.059),
        (-.291,.065,.065,.065),(-.281,.066,.067,.067)],black)
    cuff(shoe,'folded cavalry cuff',-.323,.044,.066,wine,.006)
    cuff(shoe,'cuff braid',-.288,.008,.073,gold,.006)
    cuff(shoe,'heel strap',-.453,.010,.0445,wine)
    # Metal buckle and strap on the outer quarter.
    side = 1 if shoe.socket == 'LegLeft' else -1
    loop = [(side*.0455,y,z) for y,z in [(-.012,-.453),(.004,-.453),
            (.006,-.450),(.006,-.443),(.003,-.441),(-.011,-.441),
            (-.014,-.444),(-.014,-.450),(-.012,-.453)]]
    shoe.cord('quarter buckle',loop,.002,gold,5)


def bakery_clog(shoe):
    ginger = finish('Bram / baked gingerbread','b26339',.015,.78)
    holly = finish('Bram / holly twill','28584d',.015,.74)
    dough = finish('Bram / vanilla cotton','f3dec0',.0,.78)
    plum = finish('Bram / cranberry tape','953041',.025,.58)
    wood = finish('Bram / honey beech','bc8051',.02,.56)
    upper(shoe,'holly knit gaiter',[
        (-.492,.037,.038,.038),(-.457,.043,.044,.044),
        (-.415,.047,.048,.048),(-.377,.052,.053,.053)],holly)
    cuff(shoe,'rolled stocking',-.397,.028,.052,dough)
    cuff(shoe,'cranberry stocking stripe',-.387,.006,.055,plum)
    welt(shoe,'beech clog sole',.071,.159,.060,SOLE,wood,.022)
    upper(shoe,'gingerbread clog',[
        (-.528,.069,.157,.058,.005),(-.514,.070,.158,.056,.010),
        (-.496,.068,.146,.054,.010),(-.484,.060,.122,.051,.007),
        (-.474,.048,.089,.048,.003),(-.466,.043,.064,.043),
        (-.460,.041,.048,.041)],ginger)
    # Fluted cream piping across the toes, like an iced gingerbread biscuit.
    pts=[]
    for i in range(21):
        t = i/20
        a = (2*t-1)*.86
        x = .069*(1 if sin(a)>=0 else -1)*abs(sin(a))**.88*(1+.10*cos(a))
        pts.append((x,-.150*cos(a),-.495+.010*cos(a)**3+.0018*cos(t*tau*3)))
    shoe.cord('piped biscuit vamp',pts,.003,dough,6)
    for side in (-1,1):
        shoe.orb('copper clog tack',(side*.056,-.062,-.488),(.004,.0035,.0035),wood,8)


def choir_boot(shoe):
    boot = finish('Lucía / midnight kidskin','24364c',.09,.42)
    sole = finish('Lucía / inked sole','20212c',.02,.52)
    gold = material('Champagne')
    welt(shoe,'inked outsole',.060,.141,.052,SOLE,sole)
    upper(shoe,'chapel ankle boot',[
        (-.536,.059,.139,.052,.006),(-.526,.060,.138,.052,.007),
        (-.510,.056,.124,.049,.007),(-.496,.049,.106,.045),
        (-.479,.041,.067,.043),(-.458,.039,.044,.040),
        (-.420,.044,.046,.045),(-.387,.049,.050,.050),
        (-.366,.052,.052,.052)],boot)
    cuff(shoe,'scalloped kid facing',-.398,.033,.050,boot,.006)
    cuff(shoe,'gilt facing line',-.373,.005,.054,gold,.006)
    relief_star(shoe,0,-.050,-.403,.010,.017,gold)


def ballet_slipper(shoe):
    rose, peony, satin = material('Rose satin'), material('Peony'), material('Marzipan')
    suede = finish('Sylvie / soft suede sole','88575f',.01,.76)
    welt(shoe,'suede sole patch',.053,.131,.046,SOLE,suede,.007)
    upper(shoe,'pleated satin slipper',[
        (-.544,.052,.130,.047,.004),(-.536,.056,.136,.049,.004),
        (-.524,.057,.134,.049,.005),(-.511,.052,.123,.047,.004),
        (-.499,.046,.102,.044),(-.491,.041,.073,.042),
        (-.486,.038,.051,.039),(-.484,.037,.041,.037)],rose)
    # Two continuous satin tapes cross in front and disappear behind the ankle.
    # Each ribbon has a shallow pressed ridge and a hem thick enough to stay visible.
    for winding in (-1,1):
        rings=[]
        for i in range(39):
            t=i/38
            z=-.495 + .133*t
            angle=winding * (-1.15 + tau*1.24*t)
            r=shaft_radius(z)+.0045 + .009*max(0,1-t*5) + (winding+1)*.0007
            dc,ds=cos(angle),sin(angle)
            w=.009
            rings.append([
                (r*ds,-r*dc,z-w),( (r+.0015)*ds,-(r+.0015)*dc,z),
                (r*ds,-r*dc,z+w),((r-.001)*ds,-(r-.001)*dc,z)])
        # Winding changes the tangent direction of the ribbon.
        if winding == 1:
            rings=[list(reversed(ring)) for ring in rings]
        shoe.rings('cross-wound satin ribbon',rings,satin)
    cuff(shoe,'ribbon ankle binding',-.372,.013,.053,satin)
    # Flattened bow loops meet directly above the crossover.
    for end in (-1,1):
        sections=[]
        for t in (0,.14,.28,.43,.57,.72,.87,1):
            x=end*.024*sin(pi*t)
            y=-.053 + .004*abs(x)/.024 - .003*sin(pi*t)
            z=-.361 + .006*sin(pi*t) + .005*sin(tau*t)
            sections.append([(x,y,z-.003),(x,y-.0015,z),
                             (x,y,z+.003),(x,y+.001,z)])
        shoe.rings('pressed satin bow loop',sections,peony)
    shoe.orb('ribbon knot',(0,-.054,-.361),(.006,.004,.004),rose,8)


def build_footwear(key):
    maker = {'kaspar': parade_boot, 'bram': bakery_clog, 'lucia': choir_boot,
             'sylvie': ballet_slipper}[key]
    for socket in ('LegLeft','LegRight'):
        shoe=Atelier(f'{key.title()} | {socket}')
        shoe.socket=socket
        maker(shoe)
