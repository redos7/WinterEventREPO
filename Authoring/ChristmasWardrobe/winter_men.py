"""Otto's portable clock shop and Finn's carved Yule-stag regalia."""
from math import cos, pi, sin, tau

from mathutils import Vector

from footwear import SOLE, cuff, upper, welt
from mens import Atelier, arc_points, cylinder_point, fabric_panel, finish, front, moving_detail


def paints(name, specifications):
    return {key: finish(f'{name} / {key}', *values) for key, values in specifications.items()}


def ellipse(rx, ry, angle, z):
    return Vector((rx*sin(angle), -ry*cos(angle), z))


def ring_xz(w, label, center, radius, wire, mat, flatten=1, sides=8):
    x, y, z = center
    w.cord(label, [(x + radius*cos(i*tau/32), y, z + radius*flatten*sin(i*tau/32))
                   for i in range(33)], wire, mat, sides)


def disk_xz(w, label, center, profile, mat, direction=-1, segments=32):
    x, y, z = center
    w.rings(label, [[(x + radius*cos(a * tau/segments), y + direction * depth,
                      z - direction * radius*sin(a*tau/segments))
                     for a in range(segments)] for depth, radius in profile], mat)


def finished_box(w, name, span, center, corner, mat):
    # An eight-sided section retains the bevel after the GLB meshes are combined.
    x, y, z = center
    hw, hd, hh = (v*.5 for v in span)
    rows = []
    for height, inset in ((-hh, corner*.45), (-hh+corner*.4, 0),
                          (hh-corner*.4, 0), (hh, corner*.45)):
        a, b = hw-inset, hd-inset
        rows.append([(x+a1,y+b1,z+height) for a1,b1 in [
            (-a+corner,-b),(a-corner,-b),(a,-b+corner),(a,b-corner),
            (a-corner,b),(-a+corner,b),(-a,b-corner),(-a,-b+corner)]])
    w.rings(name, rows, mat, smooth=False)


def cog(w, center, radius, teeth, mat):
    x, y, z = center
    rims = []
    for depth, r in ((-.007, radius*.976), (-.004, radius), (.008, radius), (.011, radius*.976)):
        rim = []
        for i in range(teeth):
            for step, segment in ((0,.82),(.12,1),(.52,1),(.66,.82)):
                angle = (i+step)*tau/teeth
                rim.append((x + r*segment*cos(angle),y+depth,z-r*segment*sin(angle)))
        rims.append(rim)
    w.rings('cut brass gear', rims, mat, smooth=False)


def otto_hat(w, p):
    # Slouching, peaked workshop cap with an asymmetrical crown and a stiff visor.
    def drape(x,y,z,a):
        t = max(0,z)/.39
        return x-.147*t*t, y+.063*t, z+.026*t*cos(a+1.1)
    w.lathe('petrol herringbone crown', [(0,.458,.376),(.041,.489,.404),(.136,.528,.440),
            (.208,.526,.447),(.282,.482,.411),(.343,.383,.335),(.376,.22,.211),
            (.390,.050,.057)], p['petrol'], drape, 40)
    w.lathe('stitched leather sweatband', [(-.010,.473,.398),(.011,.482,.406),
            (.078,.481,.409),(.087,.474,.401)],p['saddle'])
    def peak(x,y,z,a):
        reach = max(0,cos(a))
        return x, y-.18*reach**2, z-.062*reach**2
    w.lathe('short polished visor', [(-.010,.47,.396),(.001,.502,.408),
            (.018,.502,.415),(.031,.471,.398)],p['oxblood'],peak,44)
    # A raised cluster of two inspection lenses leaves both native pupils visible.
    for cx,cy,cz,r in ((.115,-.419,.200,.146),(.333,-.360,.116,.092)):
        disk_xz(w,'stepped optical barrel',(cx,cy,cz),
                [(-.046,r*.79),(-.039,r*.94),(-.009,r),(.009,r*.93),
                 (.047,r*.99),(.059,r*.94)],p['copper'])
        disk_xz(w,'inset lens gasket',(cx,cy-.058,cz),[(0,r*.86),(.008,r*.85)],p['ink'])
        w.orb('convex blue-green lens',(cx,cy-.068,cz),(r*.737,.020,r*.737),p['glass'],20)
        ring_xz(w,'brass lens rim',(cx,cy-.057,cz),r*.934,.010,p['brass'])
        w.cord('reflected arc',arc_points(8,lambda t:(cx+r*.56*cos(1.70+t*.77),
               cy-.085,cz+r*.56*sin(1.70+t*.77))),.007,p['glint'],5)
    w.cord('folding hinge',[(.32,-.328,.065),(.403,-.261,.071),(.462,-.114,.102)],
           .023,p['brass'])
    for side in (-1,1):
        w.orb('cap hinge',(side*.473,-.053,.063),(.031,.043,.044),p['brass'])
    # Two pencils in the far temple loop are individually tipped in graphite.
    for n,wood in enumerate((p['red'],p['mustard'])):
        a=Vector((-.458-.026*n,-.029+.090*n,.051))
        b=a+Vector((-.129+.009*n,.022,.340+.094*n))
        d=(b-a).normalized()
        w.cord('lacquered toyshop pencil',[a,b],.022,wood,6)
        if n==0:
            for z in (.52,.69,.86):
                w.cord('candy-striped pencil barrel',[a+(b-a)*z,a+(b-a)*(z+.052)],
                       .0225,p['linen'],6)
        w.cord('sharpened cedar',[b,b+d*.040],lambda t:.022-.015*t,p['linen'],6)
        w.cord('graphite point',[b+d*.039,b+d*.053],lambda t:.007-.006*t,p['ink'],6)
    for a in (-2.17,-.86,.63,2.03):
        def seam(t):
            rx=.50*(1-t**1.4)+.053*t
            ry=.42*(1-t**1.4)+.052*t
            z=.20+.186*t
            return drape(rx*sin(a),-ry*cos(a),z,a)
        w.cord('crown panel seam',arc_points(10,seam),.0045,p['teal'],5)
    w.orb('covered cap button',(-.142,.060,.391),(.043,.038,.021),p['teal'])


def otto_jacket(w,p):
    w.lathe('teal waistcoat', [(-.024,.474,.382),(-.012,.481,.389),
            (.130,.474,.386),(.34,.498,.403),(.458,.504,.407),
            (.502,.467,.379),(.523,.438,.350)],p['petrol'])
    w.lathe('striped ribbed collar',[(.463,.498,.397),(.471,.504,.405),
            (.501,.476,.385),(.53,.445,.360)],p['red'])
    w.lathe('collar lining',[(.509,.468,.378),(.516,.467,.377),
            (.529,.450,.363)],p['linen'])
    # Cut lapels, a cream triangular plastron and little enamel buttons.
    def cloth(label, xz, mat, lift):
        vertices=[(x,front(x,.505,.405,lift),z) for x,z in xz]
        w.mesh(label,vertices,[tuple(range(len(vertices)))],mat)
    shirt=[]
    for z,span in ((.151,.003),(.215,.056),(.315,.118),(.405,.178),(.469,.217)):
        for i in range(9):
            x=span*(i/4-1)
            shirt.append((x,front(x,.505,.405,.014),z))
    w.mesh('cream shirtfront', shirt, [(r*9+i,r*9+i+1,(r+1)*9+i+1,(r+1)*9+i)
           for r in range(4) for i in range(8)], p['linen'],True)
    for s in (-1,1):
        cloth('silk faced lapel',[(s*.291,.463),(s*.211,.473),(s*.042,.211),
              (s*.016,.171),(s*.229,.317),(s*.175,.343),(s*.287,.393)],p['teal'],.025)
        w.cord('lapel piping',arc_points(11,lambda t:(s*(.212-.18*t),
            front(s*(.212-.18*t),.505,.405,.029),.466-.277*t)),.006,p['mustard'],5)
    for z in (.260,.325,.392):
        w.orb('enamel shirt stud',(0,-.429,z),(.012,.009,.012),p['copper'],10)
    for s in (-1,1):
        w.orb('bow tie wing',(s*.052,-.408,.461),(.062,.03,.038),p['red'],12)
    w.orb('tie knot',(0,-.432,.461),(.028,.022,.026),p['oxblood'])
    w.lathe('tool belt',[(.021,.474,.387),(.032,.488,.399),(.093,.488,.398),
            (.103,.478,.388)],p['saddle'])
    # Mechanical dial outside the vest pocket, secured to a brass fob chain.
    x, y, z = .213,-.390,.161
    disk_xz(w,'pocket chronometer',(x,y,z),[(-.012,.091),(0,.102),(.025,.103),
            (.037,.094)],p['copper'])
    disk_xz(w,'ivory clock dial',(x,y-.037,z),[(0,.086),(.004,.084)],p['linen'])
    ring_xz(w,'clock dial bezel',(x,y-.043,z),.088,.007,p['brass'])
    for i in range(12):
        a=i*tau/12
        w.cord('minute batons',[(x+r*sin(a),y-.045,z+r*cos(a))
               for r in (.060 if i%3==0 else .068,.076)],.004,p['ink'],5)
    for a,r in ((-.90,.047),(1.10,.062)):
        w.cord('blued clock hands',[(x,y-.049,z),(x+r*sin(a),y-.051,z+r*cos(a))],
               lambda t:.008-.005*t,p['ink'],6)
    w.orb('clock hand pivot',(x,y-.052,z),(.010,.006,.010),p['copper'],10)
    w.cord('gold fob chain',arc_points(21,lambda t:(-.270+.479*t,
        front(-.270+.479*t,.492,.406,.019),.179-.103*sin(pi*t)+.032*t)),.009,p['brass'],6)
    x,y,z=-.270,front(-.270,.492,.406,.019),.179
    w.orb('fob anchor and buttonhole',(x,y+.003,z),(.027,.015,.027),p['oxblood'],12)
    ring_xz(w,'gold anchor eyelet',(x,y-.010,z),.018,.006,p['brass'],sides=6)
    for s in (-1,1):
        for j in range(2):
            w.orb('belt rivet',(s*(.074+.05*j),-.400,.061),(.012,.013,.012),p['brass'],8)

    # A wind-up locomotive is packed vertically on a leather backboard. Its
    # exposed meshing wheels and bow key form a second recognizable silhouette.
    finished_box(w,'mahogany carrying board',(.525,.224,.464),(0,.413,.236),.047,p['saddle'])
    finished_box(w,'wind-up toy body',(.447,.112,.326),(0,.530,.256),.031,p['red'])
    finished_box(w,'enameled upper casing',(.365,.106,.084),(0,.531,.445),.024,p['petrol'])
    finished_box(w,'polished foot rail',(.532,.115,.055),(0,.505,.043),.015,p['copper'])
    for xx,zz,rad,n,material in ((-.103,.202,.105,12,p['brass']),(.089,.231,.096,11,p['copper']),
                                  (.017,.351,.057,8,p['brass'])):
        cog(w,(xx,.598,zz),rad,n,material)
        disk_xz(w,'recessed gear hub',(xx,.613,zz),[(0,rad*.57),(.005,rad*.57)],p['oxblood'],1)
        disk_xz(w,'hub pin',(xx,.620,zz),[(0,rad*.23),(.006,rad*.23)],p['brass'],1)
    disk_xz(w,'key escutcheon',(0,.590,.319),[(0,.042),(.024,.042)],p['copper'],1)
    w.cord('wind-up spindle',[(0,.597,.320),(0,.696,.379)],.026,p['brass'])
    bow=[]
    for s in (-1,1):
        bow.append(w.cord('butterfly winding key',arc_points(29,lambda t:(
            s*(.077-.076*cos(t*tau)),.699+.015*sin(t*tau),
            .387+.048*sin(t*tau)+.046*(1-cos(t*tau)))),.018,p['brass']))
    moving_detail(bow,'key',(0,.696,.379),motionAxis=(0,.099,.059))
    for s in (-1,1):
        finished_box(w,'brass-bound case edge',(.024,.028,.282),(s*.213,.583,.25),.006,p['brass'])


def otto_lower(w,p):
    w.socket='Waist'
    w.lathe('striped slate work trousers',[(.013,.301,.301),(.021,.307,.306),
            (.113,.309,.308),(.258,.307,.305),(.282,.305,.305)],p['teal'],count=48)
    for side in (-1,1):
        for a in (.22,.52,.84,1.14,1.47,1.8,2.12,2.44,2.77):
            center=side*a
            fabric_panel(w,'pinstripe',p['petrol'],.310,center-.018,center+.018,
                         lambda t:.021,lambda t:.26,3)
    for side,z in ((1,.121),(-1,.167)):
        angle=side*1.03
        fabric_panel(w,'waist tool pocket',p['saddle'],.321,angle-.294,angle+.294,
                     lambda t:z-.040+.027*(2*t-1)**4,lambda t:z+.050,14)
        w.cord('bound pocket lip',arc_points(13,lambda t:cylinder_point(
            angle+(t-.5)*.59,z+.050,.324)),.006,p['mustard'],6)
    for s in (-1,1):
        w.socket='LegLeft' if s==1 else 'LegRight'
        welt(w,'oilproof boot tread',.067,.153,.060,SOLE,p['ink'],.015)
        upper(w,'cobbler boot',[(-.538,.065,.150,.059,.005),(-.521,.067,.151,.059,.008),
              (-.504,.062,.129,.054,.005),(-.479,.044,.080,.046),(-.450,.041,.046,.044),
              (-.405,.046,.048,.048),(-.363,.052,.053,.053)],p['oxblood'])
        cuff(w,'wool ankle sock',-.382,.048,.054,p['petrol'],.003)
        cuff(w,'red stripe',-.359,.008,.058,p['red'],.003)
        cuff(w,'cream stripe',-.348,.005,.059,p['linen'],.003)
        for j in range(3):
            y=-.090+.018*j
            z=-.489+.012*j
            w.cord('fawn boot lacing',[(-.028,y+.008,z),(.002,y-.006,z+.001),(.028,y+.008,z)],
                   .0032,p['mustard'],6)


def build_otto():
    w=Atelier('Otto')
    p=paints('Otto',{'petrol':('17414a',.05,.70),'teal':('3b7171',.08,.54),
             'saddle':('8a4930',.09,.53),'oxblood':('552d31',.18,.38),
             'copper':('c77a4c',.64,.34),'brass':('e7b55a',.59,.30),
             'glass':('55b8bc',.44,.19),'glint':('d6ffea',.25,.20),
             'red':('bf3441',.13,.39),'mustard':('d19845',.06,.58),
             'linen':('f1dcaa',.04,.62),'ink':('252d34',.23,.40)})
    otto_hat(w,p)
    w.socket='Body'
    otto_jacket(w,p)
    otto_lower(w,p)


def antler(w, controls, base_radius, tip_radius, palette):
    # Ring sections follow the curvature. A highlighted longitudinal rib and
    # pale terminal growth pick out each tine against a dark game background.
    pts=[Vector(pt) for pt in controls]
    path=[]
    for i in range(len(pts)-1):
        a,b,c,d=pts[max(0,i-1)],pts[i],pts[i+1],pts[min(len(pts)-1,i+2)]
        for k in range(4):
            t=k/4
            path.append((2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+
                         (-a+3*b-3*c+d)*t*t*t)*.5)
    path.append(pts[-1])
    rings=[]
    for i,center in enumerate(path):
        t=i/(len(path)-1)
        tangent=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
        cross=tangent.cross(Vector((0,1,0))).normalized()
        binormal=tangent.cross(cross)
        r=tip_radius+(base_radius-tip_radius)*(1-t)**.75
        rings.append([center+r*(1+.05*cos(3*j*tau/9))*
                      (cross*cos(j*tau/9)+binormal*sin(j*tau/9)) for j in range(9)])
    obj=w.rings('tapered antler beam',rings,palette['walnut'])
    obj.data.materials.append(palette['antler'])
    obj.data.materials.append(palette['ivory'])
    for i,polygon in enumerate(obj.data.polygons[:(len(path)-1)*9]):
        ring,side=divmod(i,9)
        t=(ring+.5)/(len(path)-1)
        if t>.73+.055*cos(side*tau/9):
            polygon.material_index=2
        elif t>.21+.09*cos(side*tau/9):
            polygon.material_index=1
    obj.data.polygons[-1].material_index=2


def holly_spray(w, anchor, side, p):
    base=Vector(anchor)
    lateral=Vector((side,0,0))
    up=Vector((0,0,1))
    for reach,rise in ((.214,.043),(.155,.147),(-.061,.119)):
        delta=lateral*reach+up*rise
        across=Vector((delta.z,0,-delta.x)).normalized()
        widths=[(0,0),(.16,.024),(.23,.045),(.34,.024),(.46,.050),(.57,.026),(.72,.041),
                (.79,.019),(1,0),(.79,-.018),(.68,-.040),(.58,-.023),(.43,-.048),
                (.35,-.025),(.23,-.042),(.15,-.019)]
        outline=[]
        for t,k in widths:
            v=base+delta*t+across*k
            outline.append((v.x,v.z))
        if reach*side<0:
            outline.reverse()
        crest=base+delta*.5
        w.relief('spiny holly leaf',outline,p['leaf'],(crest.x,base.y-.014,crest.z))
        w.cord('leaf midrib',[base+Vector((0,-.015,0)),crest+Vector((0,-.019,0)),
               base+delta*.96+Vector((0,-.014,0))],.004,p['moss'],5)
    for x,z,r in ((-.023,.013,.032),(.019,.024,.028),(.001,.060,.025)):
        w.orb('lacquered holly berry',(base.x+side*x,base.y-.034,base.z+z),(r,r*.79,r),p['cherry'])


def finn_crown(w,p):
    # A narrow fur-lined forest cap seats the branching antlers on the dome.
    w.lathe('felt stag hood',[(-.010,.473,.396),(.014,.482,.404),(.120,.461,.388),
            (.207,.399,.336),(.254,.278,.220),(.267,.096,.080)],p['spruce'])
    def fur(x,y,z,a):
        return (x*(1+.010*cos(a*28)),y*(1+.010*cos(a*28)),z+.009*cos(a*28+.6))
    w.lathe('shearling headband',[(-.004,.480,.403),(.014,.493,.412),
            (.063,.482,.405),(.078,.469,.392)],p['ivory'],fur,84)
    w.lathe('cranberry braid',[(.065,.478,.400),(.073,.485,.406),(.110,.475,.398),
            (.117,.463,.388)],p['cranberry'])
    for side in (-1,1):
        # Broad outside beam, one forward brow tine and two upright inner tines.
        lift=.035 if side==-1 else 0
        def mirror(points):
            return [(side*x,y,z+lift*max(0,z-.22)) for x,y,z in points]
        base=(side*.311,-.016,.161)
        w.orb('polished antler burr',base,(.102,.117,.075),p['walnut'],18)
        antler(w,mirror([(.31,-.015,.155),(.39,.002,.305),(.53,.052,.424),
               (.696,.099,.562),(.776,.139,.698),(.779,.173,.802)]),.069,.003,p)
        antler(w,mirror([(.391,.005,.297),(.425,-.098,.401),
               (.434,-.172,.504),(.415,-.192,.569)]),.041,.002,p)
        antler(w,mirror([(.511,.050,.414),(.519,.083,.551),(.498,.102,.669),
               (.460,.108,.733)]),.045,.002,p)
        antler(w,mirror([(.655,.091,.530),(.637,.127,.657),(.606,.147,.763),
               (.602,.142,.810 if side==1 else .847)]),.034,.002,p)
        antler(w,mirror([(.718,.115,.596),(.810,.081,.636),
               (.866,.063,.708 if side==1 else .681)]),.028,.002,p)
        # Red leather ties and a single small suspended brass ornament per horn.
        sx=side*.408
        w.cord('antler band',[(sx-.040,-.005,.304),(sx-.022,-.039,.310),
               (sx+.019,-.036,.343),(sx+.035,.002,.350)],.012,p['cranberry'],7)
        x=side*.680
        w.cord('ornament string',[(x,.083,.548),(x,.070,.435)],.006,p['brass'],6)
        w.orb('red glass drop',(x,.070,.411),(.031,.031,.044),p['cherry'])
        w.orb('ornament cap',(x,.07,.452),(.014,.014,.010),p['brass'],10)
    holly_spray(w,(-.299,-.298,.129),-1,p)
    for side in (-1,1):
        a=side*2.30
        w.cord('felt crown seam',arc_points(13,lambda t:ellipse(.455*(1-t*.79),
               .385*(1-t*.79),a,.10+.161*sin(t*pi/2))),.006,p['moss'],5)


def cloak_point(angle,t,clearance=0):
    # The mantle ends lower at the rear. Gentle folds and serried edging cast
    # distinct shadows even after all of its materials are palette-packed.
    pleat=.011*t*cos(angle*10)
    rx=.450+.092*t+.027*sin(t*pi*.83)+pleat+clearance
    ry=.356+.089*t+.025*sin(t*pi)+pleat+clearance
    drop=.214+.078*(1-cos(angle))*.5+.017*cos(4*angle)
    return ellipse(rx,ry,angle,.535-drop*t)


def mantle_band(w,label,low,high,mat,clearance):
    n=80
    w.rings(label,[[cloak_point(i*tau/n,t,clearance) for i in range(n)]
            for t in (high,low)],mat,cap=False)


def finn_mantle(w,p):
    w.lathe('cranberry wool coat',[(-.023,.474,.386),(-.006,.484,.390),(.14,.481,.387),
            (.333,.493,.400),(.415,.485,.386),(.462,.466,.369),(.516,.441,.347)],p['cranberry'])
    w.lathe('birch leather belt',[(.010,.478,.385),(.020,.487,.395),
            (.072,.485,.395),(.081,.475,.384)],p['walnut'])
    n=80
    w.rings('spruce wool shoulder mantle',[[cloak_point(i*tau/n,t) for i in range(n)]
            for t in (1,.96,.77,.52,.25,0)],p['spruce'])
    mantle_band(w,'cranberry broadwoven hem',.736,1,p['cranberry'],.005)
    mantle_band(w,'cream warp near hem',.939,.971,p['ivory'],.009)
    mantle_band(w,'cream thread over border',.736,.762,p['ivory'],.009)
    mantle_band(w,'raised shawl collar',0,.164,p['leaf'],.012)
    # Large continuous Fair Isle lozenges with a cream selvedge.
    for i in range(24):
        a=tau*i/24
        pts=[cloak_point(a+da,t,.012) for da,t in
             ((-.100,.846),(0,.773),(.100,.846),(0,.930),(-.100,.846))]
        w.cord('woven lozenge',pts,.006,p['ivory'],5)
        if i%2==0:
            w.orb('lozenge seed',cloak_point(a,.848,.014),(.012,.012,.014),p['moss'],8)
    # A large rose snowflake appears on the back and left sleeve of the capelet.
    for origin in (pi,-1.18,1.18):
        for j in range(8):
            a=tau*j/8
            pts=[]
            for length,half_width in ((.10,0),(.55,.135),(.96,0),(.55,-.135),(.10,0)):
                u=length*cos(a)-half_width*sin(a)
                v=length*sin(a)+half_width*cos(a)
                pts.append(cloak_point(origin+.235*u,.447+.205*v,.009))
            w.cord('eight-petal Nordic rose',pts,.0065,p['ivory'],5)
    for s in (-1,1):
        w.cord('deerskin bell strap',arc_points(18,lambda t:cloak_point(
               s*(.73-.71*t),.095+.825*t,.017)),.022,p['walnut'])
        w.cord('whipstitched strap edge',arc_points(18,lambda t:cloak_point(
               s*(.75-.71*t),.095+.825*t,.029)),.004,p['brass'],5)
    # Hollow bell, rolled lip and independent clapper form the chest clasp.
    cx,cy,cz=0,-.469,.210
    rows=[(-.043,.084),(-.048,.096),(-.041,.111),(-.024,.113),(-.012,.092),
          (.035,.076),(.078,.069),(.104,.047),(.111,.024)]
    bell=w.rings('spun sleigh bell',[[Vector((cx+r*sin(i*tau/28),cy-r*cos(i*tau/28),cz+z))
             for i in range(28)] for z,r in rows],p['brass'],cap=False)
    clapper=w.orb('bell clapper',(cx,cy,cz-.043),(.029,.029,.045),p['walnut'],14)
    moving_detail([bell,clapper],'pendant',(0,-.452,.314))
    w.cord('bell hanger',[(0,-.452,.314),(0,-.463,.337),(0,-.444,.354)],.012,p['brass'])
    for s in (-1,1):
        a=s*.36
        for j in range(3):
            z=.116+.041*j
            w.cord('cross stitch on coat',[ellipse(.489,.398,a-.062,z+.010),
                   ellipse(.489,.398,a,z-.006),ellipse(.489,.398,a+.062,z+.010)],
                   .006,p['ivory'],5)
    w.orb('belt brooch',(0,-.4,.047),(.055,.018,.029),p['brass'],12)


def finn_lower(w,p):
    w.socket='Waist'
    w.lathe('forest wool trousers',[(.010,.300,.300),(.019,.307,.307),
            (.137,.309,.309),(.255,.308,.308),(.282,.305,.305)],p['spruce'],count=48)
    for side in (-1,1):
        center=pi+side*.59
        lo,hi=center-.54,center+.54
        def bottom(t):
            return .065+.072*abs(2*t-1)
        fabric_panel(w,'split cranberry hunting tabard',p['cranberry'],.316,lo,hi,
                     bottom,lambda t:.27,24)
        w.cord('brocaded tabard hem',arc_points(20,lambda t:cylinder_point(
            lo+(hi-lo)*t,bottom(t)+.012,.320)),.006,p['ivory'],6)
    fabric_panel(w,'cranberry woven lower border',p['cranberry'],.311,-pi,pi,
                 lambda t:.026,lambda t:.059,72)
    for side in (-1,1):
        for i in range(2):
            a=side*(.40+.66*i)
            base=.082+.009*i
            w.cord('embroidered fir trunk',[cylinder_point(a,base,.313),
                   cylinder_point(a,base+.106,.313)],.0045,p['moss'],5)
            for level,spread in ((.013,.123),(.038,.093),(.061,.066)):
                w.cord('embroidered fir bough',[cylinder_point(a-spread,base+level,.313),
                       cylinder_point(a,base+level+.034,.313),
                       cylinder_point(a+spread,base+level,.313)],.0054,p['ivory'],5)
    for s in (-1,1):
        w.socket='LegLeft' if s==1 else 'LegRight'
        welt(w,'dark cloven outsole',.068,.146,.057,SOLE,p['walnut'],.012)
        upper(w,'caribou hide spat',[(-.539,.066,.143,.055,.005),(-.519,.068,.141,.055,.008),
              (-.504,.061,.120,.054,.008),(-.486,.046,.078,.047,.004),
              (-.461,.039,.043,.042),(-.415,.046,.047,.047),(-.367,.053,.054,.054),
              (-.318,.060,.061,.061)],p['antler'])
        # Two dark polished toe caps have an actual groove between them.
        for t in (-1,1):
            w.orb('cloven toe cap',(t*.030,-.092,-.520),(.028,.062,.020),p['walnut'],16)
        cuff(w,'scarlet stocking cuff',-.352,.047,.060,p['cranberry'],.006)
        cuff(w,'shearling roll',-.330,.030,.065,p['ivory'],.006)
        cuff(w,'braided ankle strap',-.435,.013,.049,p['walnut'])
        w.orb('strap bell',(s*.046,-.025,-.426),(.010,.010,.012),p['brass'],10)


def build_finn():
    w=Atelier('Finn')
    p=paints('Finn',{'spruce':('214b43',.02,.78),'leaf':('42815a',.06,.58),
             'moss':('88a878',.04,.68),'cranberry':('a52c45',.04,.69),
             'cherry':('d9424d',.26,.23),'walnut':('72462e',.08,.53),
             'antler':('ba8c60',.08,.45),'ivory':('f1dbb5',.05,.64),
             'brass':('f4ba52',.35,.33)})
    finn_crown(w,p)
    w.socket='Body'
    finn_mantle(w,p)
    finn_lower(w,p)
