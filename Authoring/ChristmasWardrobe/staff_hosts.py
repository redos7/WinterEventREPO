"""The cabaret hosts — three distinct evening silhouettes on the measured staff fitting."""
from math import cos, pi, sin, tau

from mathutils import Vector

from mens import arc_points, finish, front, moving_detail
from winter_men import disk_xz, ring_xz


def enamel(w, label, color, strength):
    mat = finish(w.name + ' / ' + label, color, .12, .24)
    shader = mat.node_tree.nodes['Principled BSDF'].inputs
    shader['Emission Color'].default_value = mat.diffuse_color
    shader['Emission Strength'].default_value = strength
    return mat


def chest(x, z, lift=.008):
    t = min(1, max(0, (z - .11) / .26))
    return x, front(x, .483 + .028*t, .39 + .023*t, lift), z


def panel(w, label, rows, mat, lift=.01):
    # Horizontal pattern rows follow the curved shirt instead of bridging it flat.
    verts, faces = [], []
    for z, left, right in rows:
        i = len(verts)
        verts.extend(chest(left + (right-left)*j/8, z, lift) for j in range(9))
        if i:
            faces.extend((k-9, k-8, k+1, k) for k in range(i, i+8))
    w.mesh(label, verts, faces, mat, True)


def gala(w, p):
    jet = finish('Gala / midnight satin', '0b252b', .28, .32)
    jade = enamel(w, 'cut emerald', '49d1a4', .58)
    gold = p['metal']
    panel(w, 'pleated ivory shirt', [(.15,-.012,.012),(.38,-.14,.14),(.5,-.21,.21)], p['ivory'])
    for s in (-1, 1):
        shawl = [(.085,.004,.013),(.21,.045,.11),(.39,.128,.259),(.465,.18,.26),(.5,.204,.228)]
        panel(w, 'curved shawl lapel', [(z, min(s*a,s*b), max(s*a,s*b)) for z,a,b in shawl], jet, .018)
        w.cord('champagne braid', [chest(s*a,z,.025) for z,a,b in shawl], .007, gold, 6)
        w.orb('velvet butterfly', (s*.069,-.442,.433),(.076,.029,.048),jet,12)
    w.orb('bow pin', (0,-.472,.433),(.031,.014,.03),jade,10)
    for z in (.263,.32,.37):
        w.orb('shirt stud', chest(0,z,.019),(.011,.008,.011),gold,8)
    # A stationary pocket chronometer with a separately driven hand.
    x, z = .222, .189
    disk_xz(w,'polished watch case',(x,-.317,z),[(0,.075),(.091,.09),(.104,.081)],gold)
    disk_xz(w,'ebony dial',(x,-.421,z),[(0,.074),(.006,.074)],jet)
    ring_xz(w,'rolled bezel',(x,-.427,z),.077,.007,gold)
    for j in range(12):
        a = tau*j/12
        w.orb('luminous hour index',(x+.061*cos(a),-.432,z+.061*sin(a)),
              (.008,.004,.008), jade if j%3==0 else p['ivory'],8)
    w.cord('minute hand',[(x,-.433,z),(x-.038,-.433,z+.017)],.006,p['ivory'],6)
    pivot = (x,-.443,z)
    hand = w.cord('sweeping second hand',[(x,-.443,z-.017),(x,-.443,z+.057)],.005,gold,6)
    moving_detail([hand], 'Clock', pivot, 'Second hand', motionAxis=(0,-1,0))
    w.orb('pivot jewel',(x,-.45,z),(.011,.005,.011),gold,8)
    w.cord('watch chain',arc_points(18,lambda t:chest(.222+.155*t,.28+.06*t-.045*sin(pi*t),.032)),
           .008,gold,6)
    for s in (-1,1):
        for offset in (0,.059):
            def swag(t):
                angle = s*1.23*t
                return .525*sin(angle), .428*cos(angle), .34+offset+.066*t-.123*sin(pi*t)
            w.cord('back shoulder chain',arc_points(18,swag),.008,gold,6)
    w.star('back sunburst',0,.42,.364,.076,.036,8,gold)
    w.orb('jade clasp',(0,.458,.364),(.035,.014,.043),jade,12)
    w.socket = 'Head'
    w.lathe('curved evening toque',[(0,.47,.4),(.05,.484,.411),(.16,.461,.394),
            (.222,.395,.328),(.259,.235,.205),(.27,.065,.054)],p['cloth'])
    w.lathe('satin hatband',[(.015,.478,.41),(.031,.492,.418),(.087,.49,.415),
            (.103,.481,.408)],jet)
    w.lathe('gold hatband edge',[(.088,.491,.417),(.105,.488,.416)],gold)
    # The side comb forms a stepped Art Deco fan, with one suspended emerald drop.
    for j in range(-3,4):
        angle = -.26 + j*.295
        length = .297-.036*abs(j)
        u = Vector((sin(angle),0,cos(angle)))
        v = Vector((cos(angle),0,-sin(angle)))
        base = Vector((-.283,-.352,.072))
        tip = base + u*length
        w.relief('fan blade',[(pt.x,pt.z) for pt in (base,tip+v*.035,tip+u*.03,tip-v*.035)],
                 gold if j%2==0 else p['trim'], base+u*.6*length)
    w.orb('comb boss',(-.28,-.36,.078),(.059,.033,.057),jade,12)
    pivot = (-.485,-.094,.064)
    w.orb('drop hinge',pivot,(.037,.034,.037),gold,10)
    drop = [w.cord('pendant hook',[pivot,(-.564,-.094,.009),(-.586,-.094,-.109)],.012,gold,6),
            w.orb('emerald pendant',(-.586,-.094,-.14),(.044,.039,.071),jade,10)]
    moving_detail(drop,'Pendant',pivot,'Emerald drop')


def ringmaster(w, p):
    gold, ink = p['metal'], p['trim']
    scarlet = finish('Ringmaster / cardinal ribbon','b3323e',.10,.42)
    ruby = enamel(w,'garnet','ff4e43',.72)
    panel(w,'navy bib',[(.044,-.085,.085),(.24,-.155,.155),(.482,-.238,.238)],ink)
    for s in (-1,1):
        w.cord('regalia braid',[chest(s*x,z,.021) for z,x in ((.045,.086),(.24,.155),(.482,.239))],.012,gold)
        w.orb('shoulder board',(s*.405,-.146,.47),(.148,.157,.042),gold)
        for j in range(9):
            t = j*pi/8
            x, y = s*(.406+.132*cos(t)), -.146-.139*sin(t)
            w.cord('bullion fringe',[(x,y,.47),(x*1.023,y-.012,.36+.027*cos(t))],.01,gold,6)
    for j in range(4):
        z, wide = .116+j*.08, .157+j*.029
        w.cord('braided frogging',arc_points(15,lambda t:chest((2*t-1)*wide,z-.031*sin(pi*t),.032)),.009,gold,6)
        for s in (-1,1):
            w.orb('domed fastening',chest(s*wide,z,.036),(.021,.017,.022),gold,10)
    for s in (-1,1):
        w.orb('satin bow',(s*.079,-.441,.44),(.088,.037,.05),scarlet)
    w.orb('bow clasp',(0,-.478,.439),(.04,.018,.038),gold)
    w.orb('cravat garnet',(0,-.495,.439),(.023,.009,.025),ruby,10)
    # A pleated court bow, with split ribbon ends moving from the waist clasp.
    ribbons = []
    for s in (-1,1):
        w.cord('rear coat seam',arc_points(14,lambda t:(s*(.117+.213*t),.39-.072*t*t,.085+.364*t)),.011,gold)
        w.orb('bow loop',(s*.115,.407,.076),(.13,.055,.064),scarlet)
        strip = []
        for z, x, y, width in ((.074,.025,.452,.024),(-.07,.082,.48,.06),
                              (-.28,.16,.5,.081),(-.36,.202,.514,.079)):
            strip.append([(s*x+dx,y+dy,z+dz) for dx,dy,dz in
                          ((-width,0,-s*.022),(0,.021,.013),(width,0,s*.022),
                           (width,-.016,s*.022),(0,.003,.013),(-width,-.016,-s*.022))])
        ribbons.append(w.rings('forked silk tail',strip,scarlet))
        ribbons.append(w.cord('sash braid',[row[1] for row in strip],.009,gold,6))
    pivot = (0,.452,.074)
    w.orb('sash buckle',pivot,(.052,.036,.068),gold,12)
    moving_detail(ribbons,'Sway',pivot,'Scarlet tails')
    w.socket = 'Head'
    def curl(x,y,z,a):
        return x,y,z+.063*sin(a)**4
    w.lathe('curled black brim',[(0,.585,.48),(.018,.621,.501),(.048,.611,.501),(.065,.542,.439)],p['dark'],curl)
    w.lathe('rolled gold edge',[(.018,.623,.505),(.035,.624,.506)],gold,curl)
    w.lathe('silk top hat',[(.042,.46,.373),(.173,.434,.353),(.31,.44,.359),(.513,.5,.412),
                            (.548,.51,.419),(.567,.484,.4)],p['dark'])
    w.lathe('cardinal grosgrain',[(.081,.461,.38),(.162,.444,.365),(.192,.446,.363)],scarlet)
    w.lathe('gold crown binding',[(.501,.50,.413),(.519,.507,.42)],gold)
    w.star('sunburst badge',0,-.405,.152,.093,.052,8,gold)
    w.orb('badge cabochon',(0,-.415,.152),(.043,.025,.043),ruby)
    pivot = Vector((.422,-.176,.17))
    w.orb('ostrich plume socket',pivot,(.06,.045,.079),gold,12)
    feathers=[]
    for i,(sweep,rise,mat) in enumerate(((.28,.32,scarlet),(.239,.508,p['ivory']),(.15,.603,scarlet))):
        def spine(t):
            return pivot+Vector((sweep*(1.35*t-.35*t*t)+.05*sin(pi*t),-.047*i*t-.058*t,rise*(1.4*t-.4*t*t)))
        rings=[]
        for j in range(17):
            t=j/16
            width=.002+.064*sin(pi*t)**.73*(.82 if j%3==0 else 1)
            rings.append([spine(t)+Vector((width*cos(a),.015*sin(a),-.34*width*cos(a))) for a in (0,pi/2,pi,3*pi/2)])
        feathers.append(w.rings('ostrich fan',rings,mat))
        feathers.append(w.cord('quill',[r[3] for r in rings],lambda t:.008-.006*t,gold,5))
    moving_detail(feathers,'Plume',pivot,'Ostrich fan')


def starlight(w,p):
    gold = p['metal']
    velvet = finish('Starlight / indigo velvet','26345a',.08,.68)
    star = enamel(w,'starlight','ffe9a0',.85)
    ice = enamel(w,'pole star','b1e9ff',.72)
    panel(w,'indigo plastron',[(.052,-.006,.006),(.275,-.119,.119),(.493,-.228,.228)],velvet)
    for s in (-1,1):
        w.cord('piped front edge', [chest(s*x,z,.023) for x,z in ((.005,.052),(.119,.275),(.228,.493))],.012,gold)
        w.cord('celestial collar',arc_points(20,lambda t:chest(s*.43*t,.414-.114*sin(pi*t)+.032*t,.021)),.016,gold)
        w.star('lapel diamond',s*.263,-.39,.301,.067,.024,4,star)
    w.star('polaris clasp',0,-.469,.361,.114,.047,8,gold)
    w.star('pole star',0,-.483,.361,.075,.022,4,ice)
    # A midnight back panel carries an actual seven-star dipper.
    def cloak(t,u):
        a=(t-.5)*(2.42+.39*u)
        fall=.59+.088*cos(a*2.5)
        return ((.513+.04*u)*sin(a),(.425+.059*u+.012*sin(5*pi*t))*cos(a),.468-u*fall)
    rows=7
    verts=[cloak(j/32,i/rows) for i in range(rows+1) for j in range(33)]
    faces=[(k,k+1,k+34,k+33) for i in range(rows) for k in range(i*33,i*33+32)]
    w.mesh('night sky cape',verts,faces,velvet,True)
    for edge in (0,1):
        w.cord('gold cape selvedge',arc_points(20,lambda u:cloak(edge,u)),.013,gold)
        w.cord('gold cape braid',arc_points(36,lambda t:cloak(t,edge)),.013,gold)
    def constellation(t,u):
        x,y,z=cloak(t,u)
        return x,y+.013,z
    points=[constellation(t,u) for t,u in ((.21,.28),(.31,.33),(.39,.45),(.48,.53),(.64,.49),(.70,.29),(.53,.27))]
    w.cord('dipper tracing',points+[points[3]],.006,gold,6)
    for i,pt in enumerate(points):
        w.orb('constellation pin',pt,(.022,.02,.022),ice if i==0 else star,10)
    w.socket='Head'
    w.lathe('celestial diadem',[(0,.474,.411),(.067,.48,.416),(.115,.46,.395)],velvet)
    for z in (.007,.1):
        w.lathe('gold piping',[(z,.482,.421),(z+.018,.48,.419)],gold)
    for j in range(-3,4):
        a=j*.44
        x,y=.467*sin(a),-.409*cos(a)
        h=.138+.09*cos(a)
        w.cord('crown ray',[(x,y,.096),(x,y,h)],.012,gold,6)
        w.star('diadem light',x,y-.015,h,.054,.022,4,star)
    # Equatorial band, north/south trunnions and offset satellites on an inclined ecliptic.
    center = Vector((0,0,.43))
    ring_xz(w,'fixed meridian',center,.282,.015,gold)
    w.star('guiding star',0,-.024,.43,.158,.058,8,gold)
    w.star('polaris core',0,-.044,.43,.103,.029,4,ice)
    w.cord('polar spindle',[(0,0,.18),(0,0,.706)],.011,gold)
    # Compensate for the anisotropic Head fitting so the orbit stays circular
    # and normal to its axle in the exported mesh.
    tangent = Vector((.368,0,.104))
    scale_x, scale_y, scale_z = .457, .55, .54
    radius = Vector((tangent.x*scale_x,0,tangent.z*scale_z)).length
    axle = (-tangent.z*scale_z/scale_x,0,tangent.x*scale_x/scale_z)
    def orbit(a):
        return center + tangent*cos(a) + Vector((0,radius*sin(a)/scale_y,0))
    satellites = [w.cord('ecliptic',arc_points(41,lambda t:orbit(t*tau)),.009,gold,6)]
    for a,r,mat in ((0,.054,ice),(pi,.038,star),(2.1,.023,star)):
        satellites.append(w.orb('planet',orbit(a),(r,r,r),mat,12))
    moving_detail(satellites,'Orbit',center,'Planets',motionAxis=axle)


def dress(w, name, p):
    {'GalaHost': gala, 'RingmasterHost': ringmaster, 'StarlightHost': starlight}[name](w,p)
