"""Press photographer, silent-film director and live TV engineer."""
from math import cos, pi, sin, tau

from mens import arc_points, finish, front, moving_detail
from winter_men import disk_xz, finished_box, ring_xz


def glowing(name, color, strength):
    mat = finish(name, color, .06, .23)
    shader = mat.node_tree.nodes['Principled BSDF'].inputs
    shader['Emission Color'].default_value = mat.diffuse_color
    shader['Emission Strength'].default_value = strength
    return mat


def sling(w, p, start, end, rear=False):
    """Lay a flat shoulder strap along the curved shell, with piping on both edges."""
    sign = 1 if rear else -1
    x0, z0 = start
    x1, z1 = end
    rows = []
    for j in range(13):
        t = j / 12
        z = z0 + t * (z1 - z0)
        x = x0 + t * (x1 - x0)
        taper = min(1, max(0, (z - .07) / .30))
        rows.append([(u, -sign * front(u, .474 + .037*taper, .380 + .033*taper, .010), z)
                     for u in (x - .034, x + .034)])
    faces = [(2*i, 2*i+1, 2*i+3, 2*i+2) for i in range(12)]
    w.mesh('webbing', [v for row in rows for v in row], faces if not rear else [q[::-1] for q in faces],
           p['dark'], True)
    for side in (0, 1):
        w.cord('bound edge', [row[side] for row in rows], .005, p['trim'], 5)


def reporter(w, p):
    leather = finish('Field / saddle hide', '8c4c2f', .02, .57)
    glass = finish('Field / coated glass', '155b66', .50, .17)
    amber = glowing('Field / meter ready', 'ffb542', .9)
    for side in (-1, 1):
        sling(w, p, (.308*side, .48), (.153*side, .254))
        sling(w, p, (.308*side, .48), (.192*side, .265), True)
        finished_box(w, 'field pocket', (.126, .085, .180), (.302*side, -.313, .182), .019, leather)
        finished_box(w, 'pocket flap', (.137, .045, .063), (.302*side, -.351, .251), .013, p['trim'])
        w.orb('press stud', (.302*side, -.375, .24), (.014, .008, .014), p['metal'], 8)

    # The inner lens barrel slides inside a fixed outer sleeve.
    finished_box(w, 'leather camera', (.377, .137, .211), (0, -.433, .198), .026, p['dark'])
    finished_box(w, 'brushed top plate', (.371, .136, .048), (0, -.434, .292), .012, p['metal'])
    finished_box(w, 'finder housing', (.142, .112, .066), (0, -.441, .332), .017, p['dark'])
    finished_box(w, 'finder glass', (.088, .023, .034), (0, -.497, .335), .006, glass)
    finished_box(w, 'shutter', (.055, .060, .025), (.131, -.437, .325), .007, leather)
    w.orb('exposure lamp', (-.141, -.506, .292), (.018, .009, .013), amber, 10)
    disk_xz(w, 'outer sleeve', (0, -.493, .202), [(0, .109), (.036, .109), (.043, .103)], p['trim'], segments=24)
    focus = (0, -.528, .202)
    barrel = w.rings('focusing barrel', [
        [(r*cos(tau*j/24), focus[1]-depth, focus[2]+r*sin(tau*j/24)) for j in range(24)]
        for depth, r in [(-.026,.093), (.026,.093), (.032,.089), (.041,.089)]], p['dark'])
    rim = w.cord('brass filter rim', [(.086*cos(tau*j/24), -.568, .202+.086*sin(tau*j/24))
                                      for j in range(25)], .008, p['metal'], 6)
    lens = w.orb('convex objective', (0, -.566, .202), (.078, .023, .078), glass, 16)
    glint = w.cord('lens reflection', arc_points(8, lambda t: (.056*cos(1.72+t*.92), -.583, .202+.056*sin(1.72+t*.92))),
                   .006, p['ivory'], 5)
    moving_detail([barrel, rim, lens, glint], 'Lens', focus, 'Focus', motionAxis=(0,-1,0))

    # Two film canisters peek out from under the strap of the leather shoulder bag.
    finished_box(w, 'camera satchel', (.498, .184, .321), (0, .423, .182), .043, leather)
    finished_box(w, 'waxed flap', (.504, .092, .163), (0, .485, .268), .030, p['trim'])
    for side in (-1, 1):
        x = side*.151
        w.cord('film canister', [(x,.452,.334), (x,.452,.417)], .058, p['dark'], 12)
        w.cord('film cap', [(x,.452,.409), (x,.452,.430)], .062, p['metal'], 12)
        finished_box(w, 'satchel strap', (.064,.044,.214), (x,.524,.197), .012, p['dark'])
        finished_box(w, 'buckle', (.09,.029,.056), (x,.545,.16), .009, p['metal'])
        finished_box(w, 'buckle tongue', (.053,.014,.022), (x,.562,.16), .005, leather)

    w.socket = 'Head'
    crown = [(-.011,.462,.388),(.034,.493,.407),(.14,.475,.389),(.217,.386,.302),
             (.276,.226,.166),(.293,.068,.056)]
    w.lathe('six-panel field cap', crown, p['cloth'])
    for j in range(6):
        a = (j+.5)*tau/6
        w.cord('cap seam', [(rx*sin(a), -ry*cos(a), z) for z,rx,ry in crown], .006, p['trim'], 5)
    w.orb('cap button', (0,0,.294), (.052,.042,.025), leather, 10)
    def brim(x,y,z,a):
        reach = max(0, cos(a))**2
        return x, y-.219*reach, z-.036*reach
    w.lathe('curved sun peak', [(-.009,.482,.396),(.009,.501,.407),(.031,.485,.390)], leather, brim)
    w.cord('bill piping', arc_points(21, lambda t: brim(.501*sin((t-.5)*2.7), -.407*cos((t-.5)*2.7),
                                                      .009, (t-.5)*2.7)), .008, p['trim'], 6)
    # A press pass tucked into the hatband.
    finished_box(w, 'cream press card', (.231,.04,.143), (-.088,-.394,.121), .014, p['ivory'])
    finished_box(w, 'pass photo', (.059,.016,.075), (-.148,-.416,.121), .006, leather)
    for z in (.105,.143):
        w.cord('pass print', [(-.091,-.419,z),(-.011,-.419,z)], .009, p['cloth'], 5)


def film_reel(w, side, p):
    x, y, z = side*.132, .520, .397
    disk_xz(w, 'roll of film', (x,y-.077,z), [(0,.115),(.067,.115)], p['dark'], 1, 24)
    plate = w.rings('spool rim', [[(x+r*cos(tau*j/24), y+depth, z-r*sin(tau*j/24)) for j in range(24)]
                                  for depth,r in [(-.014,.121),(.003,.124),(.012,.120)]], p['metal'])
    pieces = [plate]
    for j in range(5):
        a = tau*j/5
        pieces.append(w.orb('spool well', (x+.074*sin(a),y+.012,z+.074*cos(a)),
                            (.030,.006,.030), p['dark'], 10))
    pieces.append(w.orb('reel witness', (x,y+.014,z+.109), (.012,.006,.012), p['red'], 8))
    moving_detail(pieces, 'Reel', (x,y,z), 'ReelFeed' if side < 0 else 'ReelTakeup', motionAxis=(0,1,0))
    disk_xz(w, 'spindle', (x,y+.012,z), [(0,.028),(.020,.023)], p['trim'], 1, 12)


def director(w, p):
    p = dict(p, red=finish('Noir / oxblood silk', 'b23a43', .05, .40))
    for side in (-1,1):
        sling(w, p, (side*.307,.475), (side*.15,.234), True)
    w.lathe('silk muffler', [(.413,.503,.411),(.435,.521,.422),(.484,.514,.412),(.515,.475,.389)],
            p['red'], lambda x,y,z,a:(x, y, z+.024*sin(a)))
    for side in (-1,1):
        w.cord('folded silk', [(side*.091,-.411,.45), (side*.04,-.428,.38), (side*.08,-.416,.30)],
               lambda t:.044-t*.013, p['red'], 8)
    w.orb('ascot knot', (0,-.432,.393), (.062,.045,.053), p['red'])
    # The hinged slate reads in silhouette against a dark waistcoat.
    finished_box(w, 'slate', (.406,.061,.182), (0,-.406,.155), .011, p['dark'])
    for z in (.112,.165):
        w.cord('chalk line', [(-.174,-.439,z),(.174,-.439,z)], .006, p['ivory'], 5)
    w.cord('scene and take', [(-.027,-.44,.074),(-.027,-.44,.168)], .005, p['ivory'], 5)
    for rise in (0,.083):
        def mark(t, height):
            return -.204+.408*t, -.446, .209+height+rise*t
        w.cord('hinged clapper', [mark(0,.025),mark(1,.025)], .029, p['dark'], 8)
        for j in range(4):
            start = j*.236+.062
            corners = [mark(start+u,h) for u,h in ((0,0),(.117,0),(.157,.05),(.04,.05))]
            w.mesh('ivory diagonal', [(x,-.475,z) for x,_,z in corners], [(0,1,2,3)], p['ivory'])
    w.orb('slate hinge', (-.193,-.473,.233), (.028,.009,.028), p['metal'], 10)
    # A miniature silent-film camera, on a leather carrying harness.
    lamp = glowing('Noir / film gate', 'ff9250', .94)
    w.orb('film advance lamp', (.013,.537,.179), (.017,.009,.017), lamp, 10)
    finished_box(w, 'cine body', (.432,.160,.235), (0,.433,.19), .023, p['dark'])
    finished_box(w, 'brushed backplate', (.373,.029,.147), (0,.513,.17), .011, p['trim'])
    for side in (-1,1):
        film_reel(w, side, p)
    w.cord('objective barrel', [(-.18,.446,.179),(-.259,.446,.179)], .060, p['metal'], 14)
    w.cord('matte hood', [(-.249,.446,.179),(-.340,.446,.179)], lambda t:.058+.047*t, p['dark'], 12)
    for j in range(4):
        x = -.132 + .052*j
        w.cord('cooling louvre', [(x,.528,.133),(x+.033,.528,.21)], .009, p['dark'], 5)
    disk_xz(w, 'winding knob', (.118,.528,.172), [(0,.045),(.027,.040)], p['metal'], 1, 14)

    w.socket='Head'
    def tilt(x,y,z,a):
        return x+.55*z, y+.041*z, z+sin(a)*min(.077,.4*z)
    w.lathe('asymmetric beret', [(.006,.463,.384),(.064,.547,.451),(.137,.595,.494),
            (.215,.527,.420),(.274,.333,.282),(.297,.074,.071)], p['cloth'], tilt)
    w.lathe('beret binding', [(-.007,.470,.385),(.014,.49,.405),(.041,.498,.41)], p['trim'])
    w.cord('felt stem', [(.166,.009,.287),(.213,.012,.394)], .022, p['cloth'], 8)
    for j in range(3):
        w.cord('silk rosette', [(-.284,-.367,.135),(-.347+.048*j,-.377,.192+.045*(j%2))],
               lambda t:.029-.011*t, p['red'], 6)
    w.orb('rosette pin', (-.284,-.380,.135), (.032,.024,.032), p['metal'], 10)


def broadcast(w, p):
    tally = glowing('Broadcast / live tally', 'fd3c28', 1.0)
    signal = glowing('Broadcast / oscilloscope', '52d4dd', .76)
    for side in (-1,1):
        sling(w,p,(side*.293,.48),(side*.238,.02))
        sling(w,p,(side*.293,.48),(side*.181,.159),True)
        w.cord('coral shoulder tape', [(side*.145,-.409,.461),(side*.284,-.347,.439),(side*.388,-.260,.358)],
               .023,p['metal'],6)
    finished_box(w, 'meter body', (.41,.102,.29), (0,-.422,.218), .030,p['dark'])
    finished_box(w, 'meter face', (.342,.031,.162), (0,-.478,.255), .013,p['ivory'])
    pivot=(0,-.505,.203)
    for j in range(-4,5):
        angle=j*.169
        w.cord('scale tick', [(r*sin(angle),-.496,.203+r*cos(angle)) for r in (.094,.117)],
               .005,p['metal'] if j>2 else p['dark'],5)
    needle=w.cord('level needle',[pivot,(0,-.505,.309)],lambda t:.008-.004*t,tally,6)
    moving_detail([needle], 'Needle', pivot, 'Meter', motionAxis=(0,-1,0))
    w.orb('meter hinge',pivot,(.017,.012,.017),p['dark'],10)
    for j in range(4):
        finished_box(w,'channel key',(.050,.035,.039),((j-1.5)*.077,-.477,.120),.008,tally if j==3 else p['trim'])
    finished_box(w,'transmitter',(.427,.195,.418),(0,.451,.246),.042,p['dark'])
    finished_box(w,'radio face',(.378,.049,.352),(0,.542,.240),.020,p['trim'])
    finished_box(w,'waveform monitor',(.321,.036,.154),(0,.565,.288),.014,p['cloth'])
    w.cord('audio trace',[(x,.587,.281+z) for x,z in [(-.140,0),(-.082,0),(-.058,.037),(-.025,-.041),
            (.015,.055),(.048,-.018),(.063,0),(.141,0)]], .007,signal,6)
    for j in range(3):
        w.cord('speaker vent',[(-.139,.571,.113+j*.027),(.045,.571,.113+j*.027)],.008,p['dark'],6)
    disk_xz(w, 'rear tally socket', (.109,.565,.146), [(0,.047),(.023,.043)],p['dark'],1,14)
    w.orb('rear tally',(.109,.590,.146),(.033,.013,.033),tally,10)
    # Route the antenna outside the health gauge on the back of the native shell.
    base=(-.292,.423,.485)
    finished_box(w,'aerial bracket',(.137,.097,.084),(-.244,.423,.383),.015,p['dark'])
    w.cord('aerial socket',[(-.292,.423,.406),base],.033,p['trim'],10)
    tip=(-.462,.475,.822)
    aerial=w.cord('flexible radio aerial',[base,tip],lambda t:.014-.006*t,p['dark'],8)
    cap=w.orb('aerial cap',tip,(.018,.018,.024),p['metal'],8)
    moving_detail([aerial,cap],'Plume',base,'Aerial')

    w.socket='Head'
    for y in (-.075,.107):
        w.cord('monitor arch',[(.601*cos(pi*j/28),y,-.277+.598*sin(pi*j/28)) for j in range(29)],
               .029,p['trim'],8)
    w.cord('overhead padding',[(.597*cos(a),.016,-.293+.598*sin(a)) for a in [.70+1.74*i/18 for i in range(19)]],
           .083,p['dark'],10)
    for side in (-1,1):
        w.orb('studio monitor cup',(side*.574,.004,-.303),(.110,.172,.220),p['dark'],16)
        w.orb('monitor shell',(side*.642,.004,-.303),(.089,.150,.178),p['trim'],14)
        w.orb('ear grille',(side*.693,.004,-.303),(.054,.118,.145),p['cloth'],14)
        w.cord('tally strip',[(side*.699,-.098,-.383),(side*.723,-.069,-.290),(side*.696,-.095,-.236)],
               .015,tally,6)
    # Keep the boom below the eyes and outside the jaw even in profile.
    w.cord('gooseneck',[(.650,-.069,-.388),(.625,-.203,-.519),(.463,-.398,-.556),(.266,-.517,-.563)],
           .017,p['dark'],8)
    w.orb('windscreen',(.248,-.521,-.563),(.081,.044,.044),p['dark'],12)
    w.orb('mic indicator',(.195,-.551,-.563),(.018,.012,.017),tally,8)


def dress(w, name, p):
    builders = {'FieldOperator': reporter, 'NoirOperator': director, 'BroadcastOperator': broadcast}
    builders[name](w, p)
