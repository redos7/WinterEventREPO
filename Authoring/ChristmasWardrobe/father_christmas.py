"""Noël, Father Christmas. Five rigid fittings for the animated semibot rig."""
from math import cos, pi, sin, tau

from mathutils import Vector

from footwear import SOLE, cuff, upper, welt
from mens import Atelier, arc_points, moving_detail
from winter_men import ellipse, finished_box, paints


def cap(w,p):
    # A tapered, bent sleeve. The last four sections turn through almost 180°;
    # a tapered lathe would collapse the curled-over end into the crown.
    sections=[((0,0,.067),.467,.387),((-.009,.003,.132),.475,.399),
              ((-.030,.011,.242),.454,.386),((-.049,.016,.360),.409,.346),
              ((-.105,.018,.462),.350,.298),((-.205,.018,.548),.269,.240),
              ((-.322,.014,.586),.183,.180),((-.438,.004,.566),.133,.144),
              ((-.518,-.012,.505),.104,.119),((-.555,-.024,.425),.082,.095),
              ((-.569,-.033,.329),.052,.068),((-.578,-.047,.241),.028,.039),
              ((-.577,-.051,.193),.011,.015)]
    points=[Vector(pt) for pt,_,_ in sections]
    rows=[]
    for k,(center,rx,ry) in enumerate(sections):
        v=points[min(k+1,len(points)-1)]-points[max(k-1,0)]
        tangent=v.normalized()
        across=Vector((tangent.z,0,-tangent.x)).normalized()
        forward=across.cross(tangent).normalized()
        rim=[]
        for i in range(48):
            a=tau*i/48
            folds=1+.021*cos(6*a+.30*k)+.013*cos(3*a-.21*k)
            rim.append(points[k]+folds*(across*rx*sin(a)+forward*ry*cos(a)))
        rows.append(rim)
    w.rings('long oxblood velvet crown',rows,p['velvet'])
    # A stitched seam runs into the inside of the fold.
    for i in (8,31):
        w.cord('felled seam on velvet',[row[i] for row in rows[1:-1]],
               lambda t:.006*(1-.60*t),p['seam'],5)
    def fur(x,y,z,a):
        turn=(z+.015)/.195
        ripple=.013*cos(21*a+1.1*turn)+.006*sin(9*a-.7)
        return x*(1+ripple),y*(1+ripple),z+.008*cos(17*a+.8*turn)-.009*cos(a-.65)
    w.lathe('deep turned shearling brim',[(-.019,.462,.383),(-.015,.484,.407),
            (.004,.506,.420),(.047,.517,.427),(.105,.514,.422),(.147,.500,.413),
            (.164,.479,.399),(.168,.450,.374)],p['fur'],fur,96)
    # The hem has compressed scalloped bundles with slightly different lengths.
    for j in range(21):
        a=tau*j/21
        lamb=w.orb('fur lock',ellipse(.482,.400,a,.026+.006*cos(5*a)),
                   (.052,.039,.045+.006*sin(7*a)),p['fur'],10)
        # The orb vertices are authored in place. Rotate about their own centre.
        base=ellipse(.482,.400,a,.026+.006*cos(5*a))
        for v in lamb.data.vertices:
            dx,dy,dz=v.co-base
            v.co=base+Vector((dx*cos(a)-dy*sin(a),dx*sin(a)+dy*cos(a),dz))
    center=Vector((-.578,-.055,.145))
    pompom=[w.orb('wool pompom core',center,(.119,.127,.131),p['fur'],22)]
    for j in range(9):
        a=j*tau/9
        pompom.append(w.orb('pompom locks',center+Vector((.089*sin(a),-.091*cos(a),.028*cos(3*a))),
              (.040,.042,.063),p['fur'],10))
    pompom.append(w.orb('pompom tip',center+Vector((.003,.004,-.085)),(.059,.066,.060),p['fur'],12))
    moving_detail(pompom,'pendant',points[-1])


def trunk_radius(z):
    # This part tracks the upper hull. The skirt begins under the belt and is
    # independent so that the coat still reads as closed while the body tilts.
    rows=[(-.027,.477,.383),(.030,.491,.395),(.127,.488,.395),
          (.265,.491,.397),(.385,.509,.412),(.461,.506,.406),(.520,.453,.363)]
    if z<=rows[0][0]: return rows[0][1:]
    for low,high in zip(rows,rows[1:]):
        if z<=high[0]:
            t=(z-low[0])/(high[0]-low[0])
            return low[1]*(1-t)+high[1]*t,low[2]*(1-t)+high[2]*t
    return rows[-1][1:]


def sewn_front(w,name,levels,mat,depth):
    # Each strip follows the cylindrical jacket, including the thick edge of
    # the fur ribbon. Faces run bottom to top in the outward (-Y) direction.
    rings=[]
    for z,half_width in levels:
        rx,ry=trunk_radius(z)
        ring=[]
        for i in range(13):
            s=i/6-1
            a=s*half_width
            loft=.007+(1-s*s)*depth
            ring.append(ellipse(rx+loft,ry+loft,a,z))
        rings.append(ring)
    verts=[point for row in rings for point in row]
    faces=[(k*13+i,k*13+i+1,(k+1)*13+i+1,(k+1)*13+i)
           for k in range(len(rings)-1) for i in range(12)]
    w.mesh(name,verts,faces,mat,True)


def buckle(w,p):
    # Raised, radiused rectangular casting, a leather-filled opening and tongue.
    def perimeter(sx,sz,r):
        pts=[]
        for cx,cz,start in ((sx-r,sz-r,0),(-sx+r,sz-r,pi/2),
                            (-sx+r,-sz+r,pi),(sx-r,-sz+r,1.5*pi)):
            for i in range(5):
                a=start+i*pi/8
                pts.append((cx+r*cos(a),cz+r*sin(a)))
        return pts
    rows=[]
    for sx,sz,r,y in ((.098,.064,.015,-.409),(.102,.068,.018,-.421),(.100,.065,.017,-.433),
                        (.076,.043,.011,-.434),(.071,.039,.010,-.426),(.072,.041,.009,-.410)):
        rows.append([(x,y,.073+z) for x,z in perimeter(sx,sz,r)])
    w.rings('cast brass belt buckle',rows+[rows[0]],p['brass'],cap=False)
    w.cord('polished buckle prong',[(.070,-.436,.070),(.023,-.440,.074),(-.015,-.438,.074)],
           lambda t:.010-.004*t,p['bright brass'],8)


def jacket(w,p):
    w.socket='Body'
    w.lathe('broad velvet winter coat',[(z,*trunk_radius(z)) for z in
            (-.027,.030,.127,.265,.385,.461,.520)],p['velvet'],count=48)
    levels=[(.118,.100),(.145,.123),(.181,.116),(.217,.127),(.251,.118),(.290,.126),
            (.334,.119),(.370,.125),(.427,.114),(.475,.110),(.504,.107)]
    sewn_front(w,'fur front facing',levels,p['fur'],.020)
    for z in (.180,.273,.361):
        w.orb('antique brass buttons',(.062,-trunk_radius(z)[1]-.001,z),
              (.019,.014,.019),p['brass'],12)
    def collar_levels(a):
        fall=max(0,cos(a))**3
        return .397-.056*fall,.524-.004*fall
    def collar_lift(t):
        return .018+.018*sin(pi*t)
    n=64
    rows=[]
    for t in (0,.09,.31,.60,.87,1):
        ring=[]
        for i in range(n):
            a=tau*i/n
            bottom,top=collar_levels(a)
            z=bottom+(top-bottom)*t
            rx,ry=trunk_radius(z)
            lift=collar_lift(t)+.002*cos(20*a)*sin(pi*t)
            ring.append(ellipse(rx+lift,ry+lift,a,z))
        rows.append(ring)
    w.rings('soft ivory shoulder collar',rows,p['fur'])
    # Small chin ruff attached to the collar leaves the entire moving jaw clear.
    for x,z,rx,rz in [(-.096,.398,.054,.048),(.092,.399,.054,.051),
                      (-.049,.374,.057,.055),(.038,.373,.057,.058),(0,.354,.044,.051)]:
        y=-.406-.016*(1-abs(x)/.11)
        w.orb('scalloped collar ruff',(x,y,z),(rx,.032,rz),p['fur'],14)
    w.lathe('broad black bridle belt',[(.015,.483,.389),(.024,.497,.405),
            (.114,.497,.404),(.126,.485,.391)],p['leather'],count=64)
    buckle(w,p)
    # A narrow cross-body carrying strap joins the sack over the right shoulder,
    # leaving the white coat facing and the clasp readable in front view.
    n=38
    def shoulder(t,offset):
        a=.82+.75*t+.94*t*t
        z=.113+.082*t+.349*sin(pi*t)
        east=.46*(.75+1.88*t)
        rise=.082+.349*pi*cos(pi*t)
        length=(east*east+rise*rise)**.5
        a+=offset*rise/length/.46
        z-=offset*east/length
        rx,ry=trunk_radius(z)
        lift=.007
        bottom,top=collar_levels(a)
        if z>bottom-.025:
            ct=min(1,max(0,(z-bottom)/(top-bottom)))
            lift+=collar_lift(ct)*min(1,max(0,(z-bottom+.025)/.022))
        if z<.13:
            lift+=.013
        return ellipse(rx+lift,ry+lift,a,z)
    vertices=[shoulder(i/(n-1),d) for i in range(n) for d in (-.018,.018)]
    w.mesh('bag shoulder strap',vertices,[(2*i,2*i+1,2*i+3,2*i+2) for i in range(n-1)],
           p['strap'],True)
    for offset in (-.018,.018):
        w.cord('rounded strap edges',[shoulder(i/(n-1),offset) for i in range(n)],.0035,p['saddle'],5)
    w.orb('pressed brass strap rivet',shoulder(.035,0),(.010,.010,.010),p['brass'],10)


def hand_stitches(w, name, seam, material, number):
    for j in range(number):
        t=(j+.20)/number
        w.cord(name,[seam(t),seam(t+.48/number)],.0045,material,5)


def candy_cane(w,p):
    # The spiral stays continuous through the crook. Each face receives a
    # peppermint stripe rather than stacking red rings on a straight stick.
    points=[Vector((-.032,.536+.055*t,.471+.220*t)) for t in (0,.12,.24,.36,.48,.60,.72,.84,1)]
    for j in range(1,17):
        a=pi*j/16
        points.append(Vector((-.032-.071*(1-cos(a)),.591+.009*sin(a),.691+.071*sin(a))))
    points.extend([Vector((-.174,.591,.668)),Vector((-.174,.591,.644))])
    rows=[]
    for i,pt in enumerate(points):
        tangent=(points[min(i+1,len(points)-1)]-points[max(i-1,0)]).normalized()
        side=tangent.cross(Vector((0,1,0))).normalized(); depth=tangent.cross(side)
        rows.append([pt+.022*(side*cos(tau*j/12)+depth*sin(tau*j/12)) for j in range(12)])
    cane=w.rings('peppermint crook',rows,p['fur'])
    cane.data.materials.append(p['cherry'])
    for j,poly in enumerate(cane.data.polygons[:(len(points)-1)*12]):
        length,rim=divmod(j,12)
        if (rim+length*2)%12<5: poly.material_index=1


def gift(w,label,center,span,paper,ribbon):
    cx,cy,cz=center
    dx,dy,dz=span
    finished_box(w,label,span,center,.011,paper)
    finished_box(w,'ribbon around parcel',(.029,dy+.007,dz+.006),center,.003,ribbon)
    finished_box(w,'cross ribbon',(dx+.005,.032,dz+.008),center,.003,ribbon)
    for side in (-1,1):
        w.cord('loop on parcel',arc_points(17,lambda t:(cx+side*.055*sin(pi*t),
               cy+.013*sin(tau*t),cz+dz/2+.004+.031*sin(pi*t)+.012*sin(tau*t))),
               .008,ribbon,6)


def toy_sack(w,p):
    # Offset the sack toward one shoulder. The oval belly, five cloth gores and
    # gathered mouth are visible in silhouette from the opposite shoulder.
    sections=[(-.035,.092,.080),(-.020,.175,.123),(.022,.234,.162),(.104,.270,.191),
              (.227,.274,.202),(.324,.242,.192),(.389,.192,.158),(.433,.122,.106),
              (.469,.112,.102),(.509,.137,.123),(.549,.144,.133)]
    def envelope(angle,z,rx,ry,lift=0):
        fold=(.008+.012*max(0,(z-.32)/.24))*cos(9*angle+1.6*z)
        return Vector((.089-.077*z+(rx+lift+fold)*sin(angle),
                       .441+.132*z-(ry+lift+fold)*cos(angle),z+.008*cos(angle*3)*max(0,z/.55)))
    count=50
    rows=[[envelope(tau*i/count,z,rx,ry) for i in range(count)] for z,rx,ry in sections]
    sack=w.rings('quilted waxed toy sack',rows,p['sack'],cap=False)
    sack.data.materials.append(p['saddle']);sack.data.materials.append(p['oxblood'])
    for i,poly in enumerate(sack.data.polygons):
        lvl,seg=divmod(i,count)
        panel=seg//10
        if (panel+2*int(lvl>3))%5 in (1,3): poly.material_index=1
        if lvl in (0,1) or (panel==3 and lvl>4): poly.material_index=2
    # Several visible, contrasting saddle stitches carry two of the seams. A welt
    # covers each of the other edges and the rolled sack mouth.
    for j in range(5):
        a=j*tau/5
        edge=[envelope(a,z,rx,ry,.004) for z,rx,ry in sections[1:-2]]
        w.cord('sack gore welt',edge,.008,p['strap'],6)
        for k in range(1,len(edge)-1):
            a0=edge[k].lerp(edge[k+1],.22);a1=edge[k].lerp(edge[k+1],.64)
            side=Vector((cos(a),sin(a),0))*.011
            w.cord('sack hand-stitch',[a0+side,a1+side],.004,p['stitch'],5)
    z,rx,ry=sections[-1]
    lip=[envelope(tau*i/count,z,rx,ry,.001) for i in range(count+1)]
    w.cord('turned sack lip',lip,.012,p['strap'],7)
    # A darker, inset lining just below the presents closes the bag cavity.
    w.orb('dark inner lining',(.047,.505,.490),(.109,.086,.025),p['oxblood'],16)
    cord=[envelope(tau*i/50,.444,.119,.105,.015) for i in range(51)]
    w.cord('gold sack drawcord',cord,.013,p['cord'],7)
    for side in (-1,1):
        shape=[(.066,.635,.45),(.067+side*.035,.651,.417),(.062+side*.044,.659,.359)]
        w.cord('drawcord ends',shape,.010,p['cord'],7)
        x,y,z=shape[-1]
        w.orb('wooden end bead',(x,y,z),(.016,.015,.019),p['brass'],10)
    gift(w,'emerald gift box',(.122,.545,.569),(.173,.117,.137),p['pine'],p['bright brass'])
    gift(w,'small cranberry parcel',(-.008,.461,.610),(.126,.115,.105),p['cherry'],p['cord'])
    candy_cane(w,p)


def skirt_point(angle,t,extra=0):
    # t = 0 at the hem, 1 beneath the belt. The rear falls a little longer to
    # balance the toy sack. The open centre seam also reads in profile.
    r=.308+.031*(1-t)**1.7+(.002+.007*(1-t))*cos(12*angle+.24)+extra
    lower=-.014-.033*(1-cos(angle))*.5+.008*cos(6*angle)
    return ellipse(r,r+.006*(1-t),angle,lower+(.274-lower)*t)


def skirt(w,p):
    w.socket='Waist'
    angles=[tau*i/72 for i in range(72)]
    w.rings('flared velvet coat tails',[[skirt_point(a,t) for a in angles]
            for t in (0,.045,.18,.36,.60,.85,1)],p['velvet'])
    furrows=[]
    for t,lift in ((-.012,-.004),(0,.004),(.024,.011),(.093,.012),(.132,.008),(.149,0)):
        row=[]
        for a in angles:
            wave=.011*cos(22*a+1.9*t)+.006*sin(13*a)
            row.append(skirt_point(a,t+wave,lift))
        furrows.append(row)
    w.rings('shearling skirt hem',furrows,p['fur'])
    # Stitching follows the parted front edges and both pocket openings.
    for side in (-1,1):
        def front_edge(t):
            return skirt_point(side*(.034+.071*(1-t)**2),t,.003)
        w.cord('bound front overlap',arc_points(22,lambda t:front_edge(.13+.86*t)),.0042,p['seam'],5)
        def pocket(t,height):
            a=side*(.43+t*.65)
            return skirt_point(a,.48+.18*t+height,.008)
        pocket_rows=[[pocket(i/16,h-.14*sin(pi*i/16)**.65) for i in range(17)] for h in (-.08,.06)]
        # Positive angles move clockwise in plan from front to the right.
        verts=pocket_rows[0]+pocket_rows[1]
        quads=[(i,i+1,18+i,17+i) for i in range(16)]
        w.mesh('tailored pocket flaps',verts,quads if side>0 else [q[::-1] for q in quads],p['oxblood'],True)
        w.cord('ivory pocket piping',pocket_rows[1],.006,p['fur'],6)
        w.orb('pocket button',pocket(.52,-.10),(.011,.011,.011),p['brass'],10)
        hand_stitches(w,'lower pocket stitch',lambda t:pocket(t,-.065-.14*sin(pi*t)**.65),p['stitch'],6)
    # Two pointed vent leaves on the reverse are tucked below the sack's base.
    for side in (-1,1):
        w.cord('rear vent binding',arc_points(16,lambda t:skirt_point(pi+side*(.040+.14*(1-t)),
               .12+.71*t,.005)),.0042,p['seam'],5)


def boots(w,p):
    for side in (-1,1):
        w.socket='LegLeft' if side>0 else 'LegRight'
        welt(w,'black stacked winter tread',.070,.166,.060,SOLE,p['sole'],.015)
        upper(w,'polished Santa riding boot',[
            (-.538,.069,.165,.058,.005),(-.523,.070,.165,.057,.009),
            (-.513,.066,.151,.055,.009),(-.496,.054,.116,.051,.007),
            (-.478,.042,.074,.046,.003),(-.456,.041,.048,.045),
            (-.421,.045,.047,.046),(-.362,.055,.056,.055),
            (-.287,.068,.069,.069),(-.255,.073,.074,.074)],p['leather'])
        cuff(w,'ivory shearling boot cuff',-.304,.054,.070,p['fur'],.008)
        cuff(w,'crimson boot garter',-.309,.011,.069,p['velvet'],.008)
        cuff(w,'cross-ankle belt',-.451,.018,.046,p['strap'],.002)
        loop=[(side*.046,y,z) for y,z in ((-.017,-.449),(.004,-.449),(.008,-.447),
              (.008,-.433),(.004,-.430),(-.017,-.430),(-.020,-.434),(-.020,-.446),(-.017,-.449))]
        w.cord('gilt ankle buckle',loop,.0028,p['brass'],6)
        # A curved, incised line separates the toe cap from the boot vamp.
        w.cord('cap-toe seam',arc_points(13,lambda t:(.052*(2*t-1),-.105+.019*(2*t-1)**2,
               -.491-.010*(2*t-1)**2)),.0024,p['strap'],5)


def build_noel():
    p=paints('Noël',{'velvet':('b62d39',.035,.72),'seam':('da5357',.025,.63),
             'fur':('f7e5c7',.025,.78),'leather':('25232b',.17,.31),'sole':('30292c',.05,.58),
             'brass':('cc944a',.65,.31),'bright brass':('f0c878',.58,.31),
             'strap':('59302d',.10,.49),'oxblood':('812e38',.06,.64),
             'sack':('975344',.025,.73),'saddle':('b06b50',.025,.69),
             'cord':('dbad61',.13,.52),'stitch':('e6b781',.03,.56),
             'cherry':('c92d3e',.14,.39),'pine':('277553',.18,.37)})
    w=Atelier('Noël')
    cap(w,p)
    jacket(w,p)
    toy_sack(w,p)
    skirt(w,p)
    boots(w,p)
