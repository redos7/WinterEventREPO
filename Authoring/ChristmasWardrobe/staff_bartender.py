"""The bartender of the bar «Polar Star», in black and in wine red: waistcoat over a white shirt, bow tie, sleeve garters, a long apron with a
towel, a green visor with a sprig of spruce. On the measured staff fitting (staff.py); the presets are 62 and 63 and are never renumbered."""
from math import cos, pi, sin, tau

from footwear import cuff, relief_star, upper, welt, SOLE
from mens import Atelier, arc_points, finish
from staff_hosts import chest, enamel, panel
from winter_men import finished_box

#                    waistcoat  piping    metal     trousers  garters   apron
PALETTES = {
    "BartenderBlack": ("211e29", "b79a63", "d9b15e", "2c2a35", "9c2335", "f1ead9"),
    "BartenderWine":  ("761b30", "e2c48c", "dcb562", "2a2431", "1f5a43", "26242d"),
}


def shirt_and_waistcoat(w, p):
    w.socket = "Body"
    w.lathe("waistcoat", [(-.026,.468,.374),(-.008,.480,.387),(.07,.475,.382),(.18,.484,.391),(.33,.507,.410),(.42,.504,.406)], p["cloth"],
            lambda x, y, z, a: (x, y, z-.055*max(0, .06-z)/.086*max(0, cos(a))**6))
    w.lathe("shirt yoke", [(.405,.501,.403),(.46,.503,.404),(.52,.460,.366)], p["shirt"])
    w.lathe("stand collar", [(.462,.507,.409),(.482,.495,.399),(.536,.450,.360)], p["shirt"])
    w.lathe("hem piping", [(-.004,.482,.389),(.006,.484,.391),(.016,.481,.388)], p["trim"], lambda x, y, z, a: (x, y, z-.050*max(0, cos(a))**6))
    panel(w, "shirt front", [(.215,-.006,.006),(.33,-.085,.085),(.42,-.150,.150),(.50,-.205,.205)], p["shirt"], .012)
    for z in (.33,.395):
        w.orb("shirt stud", chest(0, z, .020), (.010,.007,.010), p["metal"], 8)
    for s in (-1, 1):
        lapel = [(.200,.004,.016),(.29,.058,.098),(.38,.120,.180),(.455,.172,.226)]
        panel(w, "satin lapel", [(z, min(s*a, s*b), max(s*a, s*b)) for z, a, b in lapel], p["satin"], .019)
        w.cord("lapel piping", [chest(s*a, z, .025) for z, a, b in lapel], .0055, p["trim"], 6)
        w.cord("welt pocket", [chest(s*x, z, .014) for x, z in ((.155,.150),(.215,.158),(.275,.150))], .010, p["satin"], 6)
        w.cord("pocket piping", [chest(s*x, z+.013, .017) for x, z in ((.155,.150),(.215,.158),(.275,.150))], .0045, p["trim"], 6)
        # The bow: two full loops and the short ends under them.
        w.orb("bow loop", (s*.082,-.440,.455), (.074,.034,.050), p["bow"], 14)
        w.orb("bow fold", (s*.046,-.462,.455), (.030,.018,.024), p["satin"], 10)
        w.orb("bow end", (s*.060,-.436,.408), (.036,.017,.030), p["bow"], 10)
    w.orb("bow knot", (0,-.470,.455), (.026,.020,.030), p["bow"], 12)
    for z in (.055,.105,.155):
        w.orb("waistcoat button", chest(0, z, .016), (.015,.009,.015), p["metal"], 10)
    # A watch on its chain, from the button to the pocket.
    w.cord("watch chain", arc_points(20, lambda t: chest(.012+.205*t, .108+.044*t-.050*sin(pi*t), .024)), .0065, p["metal"], 6)
    w.orb("chain charm", chest(.110, .058, .026), (.014,.008,.017), p["jewel"], 10)
    # Behind: the strap that draws the waistcoat in, and a star between the shoulders.
    w.cord("back strap", [(.33*sin(a)*1.42, .386*cos(a)+.012, .155) for a in [-.55+1.1*i/14 for i in range(15)]], .013, p["satin"], 6)
    finished_box(w, "back buckle", (.060,.016,.044), (0,.402,.155), .005, p["metal"])
    w.star("back star", 0, .424, .330, .062, .026, 8, p["metal"])


def sleeves(w, p):
    for side, name in ((1, "Left"), (-1, "Right")):
        w.socket = "Arm"+name
        def at(t, a, lift):
            r = .07053-t*.1092+lift
            return side*t, -r*cos(a), r*sin(a)
        def tube(label, rows, mat, ruffle=0):
            w.rings(label, [[at(t, tau*i/28, lift+ruffle*cos(9*tau*i/28)) for i in range(28)] for t, lift in rows], mat)
        # A full sleeve, gathered at the garter, turned back at the wrist.
        tube("shirt sleeve", [(.004,.004),(.030,.015),(.075,.021),(.112,.010),(.122,.006)], p["shirt"], .0016)
        tube("lower sleeve", [(.146,.006),(.160,.016),(.196,.018),(.226,.010)], p["shirt"], .0014)
        tube("garter", [(.118,.008),(.121,.0135),(.147,.0145),(.150,.009)], p["garter"])
        for t in (.1235,.1445):
            tube("garter edge", [(t-.0028,.0150),(t,.0172),(t+.0028,.0150)], p["metal"])
        x, y, z = at(.134, 0, .017)
        w.orb("garter clasp", (x, y, z), (.013,.007,.011), p["metal"], 8)
        tube("turned cuff", [(.222,.011),(.226,.018),(.252,.021),(.256,.014)], p["shirt"])
        x, y, z = at(.239, 0, .022)
        w.orb("cuff link", (x, y, z), (.008,.006,.008), p["jewel"], 8)


def waist(w, p):
    w.socket = "Waist"
    w.lathe("trousers", [(.007,.300,.300),(.019,.306,.306),(.152,.310,.310),(.245,.308,.308),(.279,.306,.306)], p["lower"])
    span, cols = 1.18, 22
    def cloth(a, h, lift=0.):
        # h: 1 at the band, 0 at the hem; it hangs in soft folds and swings out a little below.
        r = .318+.050*(1-h)+.010*(1-h)*cos(7*a+.5)+lift
        return r*sin(a), -r*cos(a), .232*h-.118*(1-h)+.012*(1-h)*cos(2*a)
    def sheet(label, rows, mat, lo=-span, hi=span, lift=0., n=cols):
        verts, faces = [], []
        for h in rows:
            i = len(verts); verts.extend(cloth(lo+(hi-lo)*j/n, h, lift) for j in range(n+1))
            if i: faces.extend((k-n-1, k-n, k+1, k) for k in range(i, i+n))
        w.mesh(label, verts, faces, mat, True)
    sheet("apron", [0,.08,.25,.45,.65,.85,1], p["apron"])
    sheet("apron hem", [.030,.052], p["trim"], lift=.004)
    sheet("apron pocket", [.40,.52,.66], p["apron"], -.40, .40, .009, 10)
    sheet("pocket edge", [.645,.675], p["trim"], -.40, .40, .012, 10)
    w.lathe("apron band", [(.222,.319,.319),(.228,.326,.326),(.258,.324,.324),(.264,.316,.316)], p["apron"])
    for s in (-1, 1):
        w.orb("tied bow", (s*.050,.338,.236), (.046,.020,.028), p["apron"], 10)
        w.cord("apron string", [(s*.018,.336,.226),(s*.040,.346,.150),(s*.030,.340,.070)], .008, p["apron"], 6)
    # Tools of the trade in the pocket, a towel over the band.
    w.cord("bar spoon", [cloth(.20,.60,.016), cloth(.17,.80,.018), cloth(.15,.98,.020)], .0055, p["metal"], 6)
    w.orb("spoon end", cloth(.148,1.01,.022), (.014,.007,.018), p["metal"], 8)
    sheet("towel", [.38,.55,.75,.95,1.06], p["towel"], -.92, -.60, .016, 6)
    for h in (.42,.47):
        sheet("towel stripe", [h,h+.022], p["garter"], -.92, -.60, .019, 6)


def shoes(w, p):
    for side, socket in ((1, "LegLeft"), (-1, "LegRight")):
        w.socket = socket
        welt(w, "stacked sole", .065, .155, .057, SOLE, p["dark"])
        upper(w, "polished shoe", [(-.538,.064,.15,.056,.005),(-.517,.062,.15,.054,.008),(-.497,.052,.113,.05),(-.455,.041,.047,.043),(-.393,.049,.05,.05),(-.325,.059,.061,.06)], p["shoe"])
        cuff(w, "spat", -.452, .070, .049, p["towel"], .007)
        for z in (-.432,-.405):
            w.orb("spat button", (side*.040,-.034,z), (.007,.007,.007), p["metal"], 8)
        cuff(w, "trouser hem", -.372, .050, .060, p["lower"], .006)


def visor(w, p):
    w.socket = "Head"
    w.lathe("visor band", [(.000,.476,.413),(.010,.486,.423),(.064,.484,.421),(.074,.472,.409)], p["satin"])
    for z in (.012,.056):
        w.lathe("band piping", [(z,.489,.426),(z+.010,.488,.425)], p["metal"])
    # The green peak: a crescent that leans down before the eyes, clear of them.
    span, n = 1.12, 20
    verts, faces = [], []
    for row, (out, z) in enumerate(((.0,.030),(.060,.024),(.125,.010),(.170,-.008))):
        i = len(verts)
        for j in range(n+1):
            a = -span+2*span*j/n; reach = out*max(0, cos(a*pi/2/span))**.55
            verts.append(((.482+reach)*sin(a), -(.419+reach*1.25)*cos(a), z-.010*row*(1-cos(a))))
        if i: faces.extend((k-n-1, k-n, k+1, k) for k in range(i, i+n))
    w.mesh("green peak", verts, faces, p["glass"], True)
    w.cord("peak edge", verts[-(n+1):], .008, p["metal"], 6)
    # A sprig of spruce with three berries, over the left temple.
    x, y = .395, -.262
    for k in range(7):
        a = -.9+.3*k
        w.cord("spruce twig", [(x,y,.040),(x+.030*sin(a)+.02,y-.020,.040+.062*cos(a)),(x+.055*sin(a)+.03,y-.026,.040+.115*cos(a))], .0085, p["spruce"], 5)
    for dx, dz in ((0,0),(.026,.010),(.008,.028)):
        w.orb("berry", (x+dx,y-.030,.040+dz), (.015,.015,.015), p["berry"], 10)


def build(name):
    cloth, trim, metal, lower, garter, apron = PALETTES[name]
    p = {k: finish(name+" / "+k, c, m, r) for k, c, m, r in (
        ("cloth",cloth,.03,.72),("trim",trim,.10,.50),("metal",metal,.70,.26),("lower",lower,.03,.72),("garter",garter,.05,.48),("apron",apron,.02,.80),
        ("shirt","f3efe4",.02,.70),("satin","15131c" if name == "BartenderBlack" else "4d0f20",.18,.30),("bow",garter if name == "BartenderBlack" else "17151e",.10,.38),
        ("towel","f6f2ea",.02,.84),("dark","20242b",.12,.48),("shoe","17141d",.25,.22),("glass","1e6b4c",.10,.16),("spruce","2c6a40",.03,.70))}
    p["jewel"], p["berry"] = enamel(w := Atelier(name), "polar jewel", "7fd4ff", .55), enamel(w, "berry", "d8283a", .20)
    shirt_and_waistcoat(w, p); sleeves(w, p); waist(w, p); shoes(w, p); visor(w, p)


BUILDERS = {name: (lambda n=name: build(n)) for name in PALETTES}
