"""Lumi's northern-lights oilskin and Alba's Christmas greenhouse workwear."""
from math import cos, pi, sin, tau

from mathutils import Vector

from footwear import SOLE, cuff, upper, welt
from mens import Atelier, finish, moving_detail
from womens import Meshwork, UP, elliptical, material, radial, spangle


def paints(swatches):
    for name, hex_color, metal, roughness in swatches:
        finish('Wardrobe • ' + name, hex_color, metal, roughness)


def contour(m, levels, style, sections=48):
    m.rings([[elliptical(rx, ry, i*tau/sections, z)
              for i in range(sections)] for rx,ry,z in levels], style)


def sector(m, point, angles, levels, style):
    """Double a cloth panel over its turning seams and stitch the edges closed."""
    outer, lining = [], []
    for t in levels:
        curve=[Vector(point(a,t)) for a in angles]
        outer.append([m.vertex(p) for p in curve])
        lining.append([m.vertex(p-Vector((p.x,p.y,0)).normalized()*.0025) for p in curve])
    for j in range(len(outer)-1):
        for i in range(len(angles)-1):
            paint = style(i,j) if callable(style) else style
            ordered=((j,i),(j,i+1),(j+1,i+1),(j+1,i))
            m.face(tuple(outer[y][x] for y,x in ordered),paint,True)
            m.face(tuple(lining[y][x] for y,x in reversed(ordered)),paint,True)
            for k,edge in enumerate((j==0,i==len(angles)-2,j==len(outer)-2,i==0)):
                if edge:
                    y,x=ordered[k]
                    yn,xn=ordered[(k+1)%4]
                    m.face((outer[yn][xn],outer[y][x],lining[y][x],lining[yn][xn]),paint)


def aurora_wave(m, path, widths, styles):
    """A folded streamer with a mint, cyan and violet selvage."""
    rings = []
    for p, width in zip(path, widths):
        p = Vector(p)
        rings.append([p + Vector((0,0,width)),
                      p + Vector((0,-.008*width/.06,.23*width)),
                      p + Vector((0,-.006*width/.06,-.30*width)),
                      p - Vector((0,0,width)), p + Vector((0,.008,0))])
    rings=[[ring[k] for k in (0,4,3,2,1)] for ring in rings]
    m.rings(rings, lambda i,j: styles[min(4-i,len(styles)-1)], True, True)


def hood():
    m = Meshwork()
    # A wind-blown peak sweeps toward one shoulder. The shell opening lifts at
    # the brow and drapes lower at the back to leave the jaw hinge free.
    rows = [(.49,.423,-.024,0,0),(.508,.436,.045,0,0),(.474,.405,.16,-.018,.010),
            (.386,.335,.273,-.065,.037),(.285,.247,.350,-.154,.080),
            (.204,.167,.375,-.283,.112),(.147,.106,.351,-.416,.145),
            (.083,.064,.295,-.528,.151),(.044,.031,.206,-.600,.147),
            (.012,.014,.144,-.635,.125)]
    # Turn the cross sections around the bend: the drooping point needs a
    # downward-facing cap and outward side normals even with one-sided shading.
    angles_by_row=dict(zip(rows,(0,0,0,.13,.40,.79,1.31,1.80,2.18,2.44)))
    def surface(i,row):
        rx,ry,z,dx,dy=row
        a=i*tau/48
        bend=angles_by_row[row]
        lateral=rx*sin(a)
        return Vector((dx+lateral*cos(bend),dy-ry*cos(a),
                       z+lateral*sin(bend)+.045*cos(a)*min(1,(rx/.45)**2)))
    m.rings([[surface(i,row) for i in range(48)] for row in rows],
            lambda i,j: 'Polar teal' if 6 <= i < 19 else 'Fjord wool' if 26 <= i < 34 else 'Storm petrol',
            True, True)
    for i in (6,19,34):
        m.tube([surface(i,row)+radial(tau*i/48)*.004 for row in rows[:-1]],
               [.010,.011,.010,.009,.008,.006,.0045,.003,.0022], 'Sea ice', 5)
    # Broad scalloped polar-fleece facing anchors the asymmetric crown.
    def rim(a,t):
        z = -.045 + .114*t + .048*cos(a) - .018*abs(sin(a))
        rx=.486 + .027*sin(pi*t)
        ry=.429 + .020*sin(pi*t)
        return elliptical(rx,ry,a,z+.005*cos(16*a))
    angles=[i*tau/64 for i in range(64)]
    m.rings([[rim(a,t) for a in angles] for t in (0,.11,.47,.84,1)],
            lambda i,j: 'Pale rime' if j!=2 or i%4<2 else 'Sea ice', True)
    m.tube([rim(a,.98) for a in angles],.012,'Glacial braid',6,True)
    m.tube([rim(a,.02) for a in angles],.008,'Pale rime',6,True)
    spangle(m,rim(.67,.52)+radial(.67)*.017,.67,.064,.066,'Burnished silver',6)
    spangle(m,rim(.67,.52)+radial(.67)*.031,.67,.045,.049,'Aurora mint',6)
    # The joined streamers face the audience and turn outwards behind the peak.
    aurora_wave(m,[(-.625,.130,.154),(-.664,.151,.107),(-.705,.177,.090),
                   (-.762,.209,.106),(-.843,.241,.181),(-.917,.265,.206)],
                [.012,.033,.048,.049,.035,.003],('Aurora mint','Glacial braid','Amethyst sky','Storm petrol'))
    aurora_wave(m,[(-.625,.130,.155),(-.646,.169,.084),(-.674,.218,.045),
                   (-.751,.262,.054),(-.820,.283,.111)],
                [.009,.021,.027,.017,.003],('Sea ice','Amethyst sky','Deep twilight'))
    m.bead((-.631,.130,.144),(.032,.039,.034),'Burnished silver',10)
    m.done('Lumi · wind-turned hood and aurora pennant', 'Head')


def polar_coat():
    m = Meshwork()
    angles = [i*tau/64 for i in range(64)]
    contour(m,[(.508,.415,-.038),(.512,.415,-.01),(.486,.396,.12),(.472,.391,.38),
               (.475,.387,.501)], lambda i,j: 'Fjord wool' if 20 < i < 31 else 'Deep twilight')
    # Sweep the woven aurora asymmetrically around the shoulders, front and back.
    def storm(a,t):
        hem=.195+.080*sin(a-.3)+.040*sin(2*a+.5)
        rx=.477+.046*(1-t)**.7
        ry=.390+.039*(1-t)**.7
        return elliptical(rx,ry,a,hem*(1-t)+.498*t)
    m.rings([[storm(a,t) for a in angles] for t in (0,.05,.11,.19,.36,.70,1)],
            lambda i,j: ('Pale rime','Aurora mint','Glacial braid','Amethyst sky',
                         'Polar teal','Storm petrol')[j], True)
    m.tube([storm(a,.985) for a in angles],.010,'Pale rime',6,True)
    for k in range(14):
        a=(k+.4)*tau/14
        spangle(m,storm(a,.54)+radial(a)*.008,a,.019 if k%2 else .030,
                .027 if k%2 else .044,'Pale rime')
    # Leather lamp-bearer's sash, silver rivets and a mounted hanging ring.
    path=[]
    for j in range(29):
        t=j/28; a=.88-t*1.58
        z=-.016+.512*t
        hem=.195+.080*sin(a-.3)+.040*sin(2*a+.5)
        mantle=max(0,min(1,(z-hem)/(.498-hem)))
        radius=.477+.046*(1-mantle)**.7
        depth=.390+.039*(1-mantle)**.7
        path.append(elliptical(radius+.007,depth+.009,a,z))
    for edge in (-.027,.027):
        m.tube([p+Vector((edge,0,0)) for p in path],.006,'Burnished silver',5)
    sector(m,lambda x,t: path[int(t)] + Vector((x,0,0)),[-.026,0,.026],range(29),'Sled leather')
    for t in (4,11,18,25):
        m.bead(path[t]+Vector((0,-.005,0)),(.011,.006,.012),'Burnished silver',8)
    # A compass clasp catches the sash, with an enamel north star in relief.
    hub = path[18] + Vector((0,-.018,0))
    m.bead(hub,(.080,.022,.078),'Burnished silver',16)
    m.bead(hub+Vector((0,-.014,0)),(.066,.018,.064),'Deep twilight',16)
    spangle(m,hub+Vector((0,-.035,0)),0,.052,.077,'Aurora mint')
    m.done('Lumi · northern-lights storm cape', 'Body')


def storm_hem():
    m=Meshwork()
    angles=[i*tau/64 for i in range(64)]
    def snow(a,t):
        r=.303+.026*t+.004*t*cos(8*a)
        # Split front panels keep the coat's edge above the moving ankles.
        z=.282-(.245+.035*(1-cos(a))+.011*cos(8*a))*t
        return elliptical(r,r+.006,a,z)
    m.rings([[snow(a,t) for a in angles] for t in (1,.975,.91,.70,.15,0)],
            lambda i,j: 'Sea ice' if j==0 else 'Polar teal' if j==1 else
            'Fjord wool' if 31<i<52 else 'Deep twilight',True)
    for a in (-.20,.08,2.58,3.05):
        m.tube([snow(a,t)+radial(a)*.003 for t in (0,.16,.44,.7,.92,1)],.004,'Glacial braid',5)
    # Two ribbons of polar light cross at the hem. Anchor both to the folds
    # so the constellation wraps continuously round the back of the coat.
    for phase,paint in ((0,'Aurora mint'),(1.6,'Amethyst sky')):
        m.tube([snow(a,.78+.060*sin(6*a+phase))+radial(a)*.005 for a in angles],
               .0055,paint,5,True)
    for k in range(18):
        a = k*tau/18-.06
        large = k%3==0
        spangle(m,snow(a,.43 if large else .54)+radial(a)*.006,a,
                .028 if large else .012,.052 if large else .021,
                'Pale rime' if large else 'Sea ice')
    # Terminate the shoulder sash in a leather tab on the waist. The pin and
    # the lantern pivot share the same socket as the coat turns.
    pin=Vector((.284,-.217,.246))
    m.tube([(.252,-.222,.296),(.264,-.221,.275),pin],.015,'Sled leather',8)
    m.bead(pin,(.021,.021,.021),'Burnished silver',12)
    m.done('Lumi · expedition coat tails','Waist')

    m=Meshwork()
    base=Vector((.321,-.248,.009))
    # Brass stays frame an amber six-sided glass chamber. Roof and pointed foot
    # extend past the glass, so the cage reads in silhouette under weak light.
    def prism(profile,paint):
        m.profile([(r,r,z) for z,r in profile],paint,base,sides=6,smooth=False)
    prism([(-.025,.009),(-.016,.044),(-.004,.066),(0,.071),(.010,.067),(.018,.049)],'Burnished silver')
    prism([(.013,.043),(.032,.051),(.093,.056),(.112,.051)], 'Lamp amber')
    prism([(.020,.027),(.060,.035),(.096,.018)],'Candleheart')
    prism([(.104,.060),(.110,.069),(.120,.070),(.137,.039),(.149,.021),(.156,.019)],'Storm petrol')
    prism([(.111,.070),(.114,.072),(.118,.071)],'Burnished silver')
    for k in range(6):
        a=k*tau/6
        m.tube([base+radial(a)*r+UP*z for r,z in ((.054,.008),(.060,.039),(.061,.098),(.058,.115))],
               [.005,.004,.004,.005], 'Burnished silver',6)
    for sign in (-1,1):
        m.tube([base+Vector((sign*x,0,z)) for x,z in ((.051,.118),(.053,.151),(.040,.182),
                                                       (.018,.197),(0,.197))],.005,'Burnished silver',6)
    m.tube([base+Vector((0,0,.191)),(.303,-.236,.222),pin],.010,'Sled leather')
    lantern=m.done('Lumi · six-pane solstice lantern','Waist')
    lantern['illuminated'] = True
    moving_detail([lantern],'pendant',pin,motionAxis=(pin.x,pin.y,0))


def parka_boot(socket):
    shoe=Atelier('Lumi / snow boot')
    shoe.socket=socket
    welt(shoe,'snow tread',.072,.155,.061,SOLE,material('Deep twilight'),.017)
    upper(shoe,'insulated sealskin',[
        (-.533,.069,.152,.059,.006),(-.516,.069,.152,.058,.008),(-.494,.064,.125,.055,.007),
        (-.477,.054,.09,.054),(-.452,.048,.056,.050),(-.411,.054,.056,.053),
        (-.351,.063,.063,.062),(-.309,.069,.070,.068)],material('Polar teal'))
    cuff(shoe,'shearling cuff',-.350,.046,.068,material('Pale rime'),.004)
    cuff(shoe,'cuff binding',-.349,.008,.071,material('Glacial braid'),.004)
    cuff(shoe,'boot quarter',-.446,.015,.051,material('Sled leather'))
    for j in range(3):
        z=-.444+j*.026
        r=.053+j*.003
        for sign in (-1,1):
            shoe.cord('cross lacing',[(sign*.030,-r*.81,z),(.002,-r*1.05,z+.005),
                                       (-sign*.030,-r*.82,z+.018)],.0033,material('Pale rime'),5)
            shoe.orb('lace eyelet',(sign*.030,-r*.81,z),(.005,.004,.005),material('Burnished silver'),8)


def build_lumi():
    paints([('Deep twilight','343c68',.05,.64),('Fjord wool','405f87',.03,.74),
            ('Polar teal','168d85',.05,.61),('Storm petrol','265f77',.05,.61),
            ('Pale rime','f7edd3',.02,.72),('Sea ice','a2d6cc',.09,.49),
            ('Glacial braid','3caaac',.15,.36),('Aurora mint','83e5aa',.10,.35),
            ('Amethyst sky','8e79bb',.10,.44),('Burnished silver','bdab83',.64,.32),
            ('Sled leather','624333',.05,.55),('Lamp amber','ffc551',.09,.26)])
    glass=material('Lamp amber').node_tree.nodes.get('Principled BSDF').inputs
    glass['Emission Color'].default_value=glass['Base Color'].default_value
    glass['Emission Strength'].default_value=.74
    hood()
    polar_coat()
    storm_hem()
    for socket in ('LegLeft','LegRight'):
        parka_boot(socket)


def bract(m, center, direction, across, normal, length, width, style, vein):
    """A pointed poinsettia bract with a pressed midrib and curved edges."""
    center,normal=Vector(center),Vector(normal)
    upper, underside, ridge = [], [], []
    for t,spread,lift in ((0,.04,0),(.23,.73,.038),(.46,1,.105),(.64,.84,.15),
                          (.79,.49,.17),(.91,.29,.18),(1,.025,.20)):
        p=center+direction*(t*length)+normal*(lift*length)
        folded=.11*width*sin(pi*t)
        top, bottom=[],[]
        for fraction in (-1,0,1):
            v=p+across*(fraction*width*spread)+normal*folded*(1-abs(fraction))
            thickness=width*(.040+.043*(1-abs(fraction))*sin(pi*t))
            top.append(m.vertex(v))
            bottom.append(m.vertex(v-normal*thickness))
        upper.append(top)
        underside.append(bottom)
        ridge.append(p+normal*folded)
    # Leaves on the mirrored stems may use either basis orientation. Establish
    # an outward front first, then join its returned edge to a thinner reverse.
    flip=direction.cross(across).dot(normal)<0
    for j in range(len(upper)-1):
        for k in range(2):
            path=[(j,k),(j+1,k),(j+1,k+1),(j,k+1)]
            if flip:
                path.reverse()
            m.face(tuple(upper[y][x] for y,x in path),style)
            m.face(tuple(underside[y][x] for y,x in reversed(path)),style)
            for i,(y,x) in enumerate(path):
                yn,xn=path[(i+1)%4]
                if (x==xn and x in (0,2)) or (y==yn and y in (0,len(upper)-1)):
                    m.face((upper[yn][xn],upper[y][x],underside[y][x],underside[yn][xn]),style)
    if vein:
        m.tube(ridge,[width*k for k in (.055,.071,.069,.060,.040,.022,.011)],vein,4)


def poinsettia(m, center, normal, size, red=True, twist=0, detailed=True):
    center=Vector(center)
    normal=Vector(normal).normalized()
    side=UP.cross(normal).normalized()
    vertical=normal.cross(side).normalized()
    colors=('Velvet bract','Scarlet bract','Red silk') if red else ('Garden parchment','Petal cream','Snow petal')
    for layer,(count,spread,offset) in enumerate(((7,1,.0),(5,.63,.5))):
        for i in range(count):
            a=tau*(i+offset)/count+twist
            reach=size*spread*(.92+.08*cos(i*2.15+layer))
            direction=vertical*cos(a)+side*sin(a)
            across=side*cos(a)-vertical*sin(a)
            bract(m,center+normal*size*layer*.075,direction,across,normal,
                  reach,reach*(.25 if layer==0 else .28),colors[(i+layer)%3],
                  ('Rose vein' if red else 'Willow straw') if layer==0 and detailed else None)
    hub=center+normal*size*.17
    for i in range(7):
        a=tau*i/7
        p=hub+(vertical*cos(a)+side*sin(a))*size*.108
        m.bead(p,(size*.053,size*.054,size*.057),'Pollen gold',8)
    m.bead(hub+normal*size*.022,(size*.071,)*3,'Pollen gold',8)


def florist_hat():
    m=Meshwork()
    angles=[i*tau/64 for i in range(64)]
    rows=[(.557,.491,-.034),(.583,.506,-.022),(.585,.507,-.003),(.547,.462,.015),
          (.481,.388,.055),(.453,.365,.106),(.423,.340,.188),(.360,.290,.263),
          (.278,.219,.305),(.160,.121,.327),(.008,.009,.330)]
    def cap(a,row):
        rx,ry,z=row
        return elliptical(rx,ry,a,z+(.052*sin(a)+.022*cos(a))*min(1,rx/.35)) + Vector((-.052*z,.055*z,0))
    m.rings([[cap(a,row) for a in angles] for row in rows],
            lambda i,j:'Woven willow' if j not in (1,4,5) else 'Willow straw' if j==1 else 'Velvet bract',True,True)
    for r in (1,3,8):
        m.tube([cap(a,rows[r]) for a in angles],.006 if r!=1 else .009,'Willow straw',5,True)
    for i in range(20):
        a=(i+.25)*tau/20
        m.tube([cap(a+offset,row)+radial(a)*.003 for offset,row in zip((0,.015,.038,.065),rows[6:10])],
               [.003,.004,.003,.001],'Willow straw',4)
    # Asymmetric spray secured at the hatband. Two upright bracted blooms
    # retain their star outline when viewed straight on or in profile.
    center=Vector((.248,-.340,.202))
    n=Vector((.39,-.83,.39)).normalized()
    for off,direction,across,sz in [
            ((0,0,0),(.78,.16,.61),(-.39,-.20,.83),.390),
            ((.01,.08,.0),(.80,.59,.15),(-.18,-.11,.90),.31),
            ((-.03,.0,.03),(.08,.33,.94),(.94,.16,-.13),.34)]:
        bract(m,center+Vector(off),Vector(direction).normalized(),Vector(across).normalized(),n,
              sz,sz*.22,'Garden laurel','Leaf silk')
    poinsettia(m,center+n*.035,n,.284,True,.10)
    poinsettia(m,(.419,-.190,.264),(.76,-.42,.49),.183,False,-.38)
    m.done('Alba · winter greenhouse millinery','Head')


def greenhouse_bib():
    m=Meshwork()
    contour(m,[(.505,.409,-.037),(.512,.417,-.008),(.493,.404,.119),(.481,.394,.365),
               (.469,.383,.495)],'Moss twill')
    def bib(a,t):
        return elliptical(.505+.016*(1-t),.419+.006*(1-t),a,
                          -.025+( .353+.056*cos(a*2))*t)
    angles=[-.69+1.38*k/18 for k in range(19)]
    sector(m,bib,angles,(0,.10,.47,.85,1),'Sprout canvas')
    for a in (angles[0], angles[-1]):
        m.tube([bib(a,t)+radial(a)*.002 for t in (0,.4,.8,1)],.006,'Leaf silk',5)
    m.tube([bib(a,1) for a in angles],.010,'Mulled binding',6)
    # Over-the-shoulder apron tapes and antique snaps extend from the bib.
    for sign in (-1,1):
        a=sign*.56
        for flank in (-.026,.026):
            edge=[]
            for i in range(12):
                t=i/11
                edge.append(elliptical(.510,.424,a+flank+sign*.24*t,.351+.142*t))
            m.tube(edge,.011,'Mulled binding',6)
        m.bead(bib(a,.95)+radial(a)*.013,(.026,.017,.026),'Pollen gold',10)
    # Echo the basket on the bib with a red bloom, laurel and cream berries.
    for sign in (-1,1):
        for a,z in ((.33,.273),(.40,.169)):
            stem=bib(sign*.13,.46)+radial(sign*.13)*.012
            tip=elliptical(.525,.438,sign*a,z)
            leaf=(tip-stem).normalized()
            bract(m,stem,leaf,radial(sign*.23).cross(leaf).normalized(),radial(sign*.23),
                  (tip-stem).length,.038,'Forest leaf','Leaf silk')
        for a,t in ((.38,.70),(.45,.60),(.34,.40)):
            m.bead(bib(sign*a,t)+radial(sign*a)*.012,(.014,)*3,'Snow petal',8)
    poinsettia(m,(0,-.443,.192),(0,-1,.08),.154,True,.14,False)
    m.done('Alba · moss linen and greenhouse bib','Body')


def flower_basket():
    m=Meshwork()
    # Basket is carried high in a harness; a flattened back hugs the rib cage.
    base=Vector((0,.426,.026))
    profile=[(.198,.113,0),(.224,.130,.012),(.266,.159,.082),(.305,.183,.185),
             (.320,.193,.279),(.328,.198,.302)]
    def ring(a,r,z):
        rx,ry=r
        return base+elliptical(rx,ry,a,z)
    m.rings([[ring(i*tau/32,(rx,ry),z) for i in range(32)] for rx,ry,z in profile],
            'Dark reed',True,True)
    for i in range(18):
        a=(i+.25)*tau/18
        m.tube([ring(a,(rx+.003,ry+.003),z) for rx,ry,z in profile],
               .009,'Woven willow',5)
    for rank in range(8):
        t=rank/7
        z=.02+.270*t
        lower,upper=next((a,b) for a,b in zip(profile,profile[1:]) if a[2]<=z<=b[2])
        f=(z-lower[2])/(upper[2]-lower[2])
        rx=lower[0]*(1-f)+upper[0]*f+.008
        ry=lower[1]*(1-f)+upper[1]*f+.008
        m.tube([ring(a,(rx+.005*cos(18*a+pi*rank),ry+.005*cos(18*a+pi*rank)),z)
                for a in [i*tau/72 for i in range(72)]],
               .010,'Willow straw' if rank%3==1 else 'Woven willow',5,True)
    for z in (.293,.310):
        m.tube([ring(i*tau/40,(.332,.200),z) for i in range(40)],.014,'Willow straw',6,True)
    # Arched bentwood handle rises between the cut flowers.
    m.tube([base+Vector((.317*cos(i*pi/24),.023,.291+.208*sin(i*pi/24)))
            for i in range(25)],.019,'Woven willow',7)
    blooms=[((-.215,.543,.443),(-.44,.81,.43),.147,True),
            ((.167,.533,.430),(.40,.82,.48),.140,False),
            ((.031,.584,.414),(.02,.92,.40),.110,True)]
    for i,(p,n,r,red) in enumerate(blooms):
        c=Vector(p)
        stem=c+Vector((-.04,-.06,-.14))
        bloom=Meshwork()
        bloom.tube([stem,c],.009,'Forest leaf',5)
        poinsettia(bloom,c,n,r,red,.33*i,False)
        flower=bloom.done(f'Alba · cut poinsettia {i}','Body')
        moving_detail([flower], 'bloom', stem, f'Bloom{i}', candleIndex=i)
    for i in range(10):
        a=i*tau/10
        start=ring(a,(.223,.126),.28)
        v=Vector((.61*sin(a),.54*cos(a),.65)).normalized()
        bract(m,start,v,Vector((cos(a),-sin(a),0)),UP,.10+.045*(i%3),.034,
              'Leaf silk' if i%3==0 else 'Garden laurel',None)
    m.done('Alba · willow creel of fresh poinsettias','Body')


def split_apron():
    m=Meshwork()
    angles=[i*tau/64 for i in range(64)]
    def under(a,t):
        r=.303+.027*t+.005*t*cos(8*a)
        return elliptical(r,r+.005,a,.282-(.262+.013*cos(8*a))*t)
    m.rings([[under(a,t) for a in angles] for t in (1,.985,.950,.6,.17,0)],
            lambda i,j: 'Mulled binding' if j==0 else 'Leaf silk' if j==1 else 'Moss twill',True)
    def apron(a,t):
        rx=.323+.030*t+.002*cos(6*a);ry=.329+.023*t
        return elliptical(rx,ry,a,.253-(.287+.018*cos(2*a)-.018*abs(a))*t)
    arc=[-1.33+2.66*i/36 for i in range(37)]
    sector(m,apron,arc,(1,.965,.51,.17,0),lambda i,j:'Leaf silk' if j==0 else 'Sprout canvas')
    # Follow the curved cut of the apron with contrasting woven tape.
    for t,paint in ((.94,'Mulled binding'),(.89,'Petal cream')):
        m.tube([apron(a,t)+radial(a)*.004 for a in arc],.005,paint,5)
    # Double patch pockets with contrasting welts, sized to take cut stems.
    for sign in (-1,1):
        center=sign*.63
        def pocket(a,t):
            base=apron(a,.71-.39*t+.088*((a-center)/.265)**2*(1-t))
            return base+radial(a)*(.009+.006*t)
        pocket_arc=[center-.27+.54*i/12 for i in range(13)]
        sector(m,pocket,pocket_arc,(0,.20,.85,.91,1),lambda i,j:'Mulled binding' if j==3 else 'Garden parchment')
        m.tube([pocket(a,1) for a in pocket_arc],.004,'Willow straw',5)
        for i in range(2):
            a=center-.10+i*.18
            m.bead(pocket(a,.91)+radial(a)*.004,(.004,.004,.004),'Pollen gold',7)
    # A folded grosgrain waist tie bridges the overlap between the bib and apron.
    contour(m,[(.324,.331,.247),(.328,.334,.251),(.327,.335,.270),(.323,.330,.276)],
            'Mulled binding')
    m.band(.328,.334,.255,.0027,'Willow straw')
    # A pair of cuttings peeks out of the outer pocket, pinned to the same hull.
    a=.65
    stem=pocket(a,1)+radial(a)*.008
    n=radial(a)
    side=Vector((cos(a),sin(a),0))
    for sign,height in ((-1,.053),(1,.074)):
        tip=stem+side*sign*.028+UP*height
        m.tube([stem-UP*.006,tip],.004,'Forest leaf',5)
        for j in range(3):
            t=.22+j*.24
            start=stem.lerp(tip,t)
            lean=(side*((-1)**j)*.69+UP*.72).normalized()
            bract(m,start,lean,side*.72-UP*.69,n,.031,.011,'Forest leaf',None)
        m.bead(tip,(.014,)*3,'Scarlet bract',8)
    # A tied rear bow leaves the two mitten-sized pockets free.
    for sign in (-1,1):
        m.tube([(0,.327,.228),(sign*.041,.336,.242),(sign*.095,.329,.251),
                (sign*.108,.315,.238),(sign*.093,.322,.219),(sign*.050,.341,.216),(0,.338,.227)],
               [.007,.011,.014,.014,.011,.009,.006],'Mulled binding',6)
    m.done('Alba · split gardeners apron and patch pockets','Waist')


def greenhouse_clog(socket):
    shoe=Atelier('Alba / potters clog')
    shoe.socket=socket
    side=1 if socket=='LegLeft' else -1
    welt(shoe,'turned willow sole',.071,.153,.059,SOLE,material('Woven willow'),.023)
    upper(shoe,'oxblood waxed leather',[
        (-.528,.070,.151,.058,.008),(-.516,.070,.152,.057,.012),(-.497,.067,.137,.055,.010),
        (-.480,.052,.103,.051,.007),(-.476,.045,.074,.046),(-.466,.043,.058,.043)],
          material('Mulled binding'))
    upper(shoe,'felted sheepswool sock',[
        (-.479,.043,.053,.043),(-.458,.043,.045,.042),(-.414,.050,.051,.051),
        (-.372,.056,.055,.056),(-.358,.056,.055,.056)],material('Sprout canvas'))
    cuff(shoe,'rolled wool top',-.379,.027,.058,material('Petal cream'),.003)
    for z in (-.375,-.360):
        cuff(shoe,'two-colour seed stitch',z,.004,.061,material('Leaf silk'),.003)
    shoe.cord('swinging quarter strap',[(side*.059,-.044,-.489),(side*.048,.019,-.467),
               (side*.021,.047,-.461),(0,.052,-.461),(-side*.029,.043,-.462),
               (-side*.050,.013,-.471),(-side*.059,-.044,-.489)],.005,material('Woven willow'),6)
    for s in (-1,1):
        shoe.orb('brass clog nail',(s*.060,-.048,-.490),(.006,.006,.006),material('Pollen gold'),8)


def build_alba():
    paints([('Woven willow','ad703f',.025,.65),('Willow straw','dab17a',.045,.60),
            ('Dark reed','80512f',.015,.73),('Velvet bract','9e2338',.04,.49),
            ('Scarlet bract','dc3846',.07,.42),('Red silk','bd2637',.08,.41),
            ('Rose vein','e36f68',.08,.47),('Pollen gold','e4b84e',.22,.38),
            ('Garden parchment','d6c8a0',.03,.70),('Petal cream','f1dcb3',.05,.55),
            ('Snow petal','fff1d4',.06,.50),('Forest leaf','26432d',.025,.63),
            ('Garden laurel','47783d',.042,.52),('Leaf silk','91aa67',.05,.55),
            ('Moss twill','324c38',.012,.76),('Sprout canvas','779060',.01,.78),
            ('Mulled binding','78373c',.07,.52)])
    florist_hat()
    greenhouse_bib()
    flower_basket()
    split_apron()
    for socket in ('LegLeft','LegRight'):
        greenhouse_clog(socket)
