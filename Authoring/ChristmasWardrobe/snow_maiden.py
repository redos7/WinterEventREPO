"""Yelena's snow-crystal kokoshnik, embroidered sleigh coat and steel skates."""
from math import cos, pi, sin, tau

from mathutils import Vector

from footwear import SOLE, cuff, upper, welt
from mens import Atelier, moving_detail
from winter_women import contour, paints
from womens import Meshwork, UP, elliptical, material, radial


def snowflake(m, center, normal, radius, style, heart, detailed=False):
    """Six branched, solid silver rays supported by a cabochon in the middle."""
    n=Vector(normal).normalized()
    center=Vector(center)
    across=UP.cross(n).normalized()
    rise=n.cross(across)
    for i in range(6):
        a=tau*i/6
        direction=rise*cos(a)+across*sin(a)
        branch=across*cos(a)-rise*sin(a)
        m.tube([center+direction*radius*t+n*radius*.025*(1-t) for t in (.09,.48,.83,1)],
               [radius*k for k in (.090,.060,.047,.019)],style,6)
        junctions=(.45,.68) if detailed else (.59,)
        for t in junctions:
            off=(.18 if t>.60 else .22)*radius
            origin=center+direction*radius*t
            for sign in (-1,1):
                tip=origin+(direction*.82+branch*(.66*sign))*off
                m.tube([origin,tip],[radius*.052,radius*.018],style,5)
    m.bead(center+n*radius*.045,(radius*.15,)*3,heart,8)


def fan_point(u,t):
    """A curved forehead socket opens into a winged, high central gable."""
    w=abs(u)
    base=.026-.040*w*w
    height=.120+.325*(max(0,1-w*w)**.70)+.178*max(0,1-w*2.55)+.032*cos(3*pi*u)
    x=u*(.438+.150*sin(t*pi*.55))
    y=-.357+.348*w**1.7+.102*t+.010*(1-cos(6*pi*u))*sin(t*pi)
    return Vector((x,y,base+(height-base)*t))


def headdress():
    m=Meshwork()
    m.circlet([(.444,.362,-.035),(.477,.398,-.034),(.487,.410,.007),
               (.476,.403,.071),(.438,.370,.077),(.421,.351,.045)],'Kokoshnik velvet')
    m.band(.483,.405,-.005,.011,'Moon silver')
    m.band(.472,.396,.058,.010,'Snow pearl')
    # A velvet povoynik covers the rear of the enamel dome under the fan.
    cap_rows=[(.466,.385,.040),(.444,.370,.104),(.371,.298,.181),
              (.288,.234,.238),(.180,.146,.277),(.076,.060,.294),(.008,.007,.298)]
    cap_rows=[(rx,ry*.68,z) for rx,ry,z in cap_rows]
    m.profile(cap_rows,'Glacier damask',(0,.125,0),sides=36)
    for i in range(7):
        a=pi+(i-3)*.39
        m.tube([elliptical(rx+.004,ry+.004,a,z)+Vector((0,.125,0)) for rx,ry,z in cap_rows[:-1]],
               [.006,.005,.004,.003,.002,.001],'Ice filigree',5)
    xs=[-1+2*i/48 for i in range(49)]
    ts=(0,.05,.16,.44,.70,.91,.96,1)
    face,lining=[],[]
    # The fan is a solid quilted board. The returned edges and satin lining
    # carry the silhouette all the way around the head when the jaw moves.
    for t in ts:
        front=[];back=[]
        for u in xs:
            p=fan_point(u,t)
            front.append(m.vertex(p))
            back.append(m.vertex(p+Vector((0,.028+.012*(1-t),0))))
        face.append(front);lining.append(back)
    for j in range(len(ts)-1):
        for i in range(len(xs)-1):
            loop=((j,i),(j,i+1),(j+1,i+1),(j+1,i))
            color='Moon silver' if j in (0,6) else 'Snow pearl' if j==5 else (
                'Glacier damask' if (i//4)%2 else 'Frost blue')
            m.face(tuple(face[y][x] for y,x in loop),color,True)
            m.face(tuple(lining[y][x] for y,x in reversed(loop)),'Kokoshnik velvet',True)
            for k,edge in enumerate((j==0,i==47,j==len(ts)-2,i==0)):
                if edge:
                    y,x=loop[k];yn,xn=loop[(k+1)%4]
                    m.face((face[yn][xn],face[y][x],lining[y][x],lining[yn][xn]),'Moon silver')
    for t,diameter,paint in ((.055,.013,'Moon silver'),(.936,.009,'Kokoshnik velvet'),(1,.016,'Snow pearl')):
        m.tube([fan_point(u,t)+Vector((0,-.004,0)) for u in xs],diameter,paint,7)
    for u in (-.82,-.48,0,.48,.82):
        collar=.58 if abs(u)<.6 else .47
        p=fan_point(u,collar)
        n=Vector((u*.82,-1,0)).normalized()
        r=.143 if u==0 else .097 if abs(u)<.6 else .057
        snowflake(m,p+n*.024,n,r,'Snow pearl','Sapphire glass',r>.09)
        # Smaller silver reverse embroidery is inset into the back damask.
        snowflake(m,p+Vector((0,.057,0)),-n,r*.82,'Ice filigree','Snow pearl')
    for i in range(19):
        u=-.94+1.88*i/18
        p=fan_point(u,.10)+Vector((0,-.016,0))
        m.bead(p,(.012,.010,.013),'Snow pearl',8)
    # A central ice peak and its two smaller pinnacles leave daylight between
    # their branching tips and the crown. Each stem is pinned through the rim.
    for u,r in ((-.53,.080),(0,.124),(.53,.080)):
        p=fan_point(u,1)
        root=p+Vector((0,.009,r*.46))
        snowflake(m,root,(u*.44,-1,0),r,'Ice filigree','Sapphire glass',True)
        m.bead(p,(.020,.018,.023),'Snow pearl',8)
    # Winter-blond three-strand plaits hang outside the back shell. Their
    # alternating strands maintain independent ridges down to each silk tie.
    for sign in (-1,1):
        count=28
        braid=Meshwork()
        def braid_center(t):
            return Vector((sign*(.433+.041*sin(t*pi)+.019*t),.195+.081*t,
                           .022-.453*t))
        for strand in range(3):
            path=[]
            for i in range(count):
                t=i/(count-1)
                a=tau*(strand/3+1.52*t)
                p=braid_center(t)
                path.append(p+Vector((.034*cos(a),.022*sin(a),0))*(1-.42*t))
            braid.tube(path,[.030-.015*i/(count-1) for i in range(count)],
                       ('Wheat braid','Pale flax','Wheat braid')[strand],7)
        end=braid_center(1)
        braid.bead(end,(.036,.027,.025),'Sapphire glass')
        braid.bead(end-UP*.038,(.021,.020,.052),'Pale flax',10)
        plait=braid.done(f'Yelena · flax braid {sign}','Head')
        moving_detail([plait], 'braid', braid_center(0), f'Braid{sign}', candleIndex=int(sign>0))
    m.done('Yelena · frostwork kokoshnik','Head')


def winter_coat():
    m=Meshwork()
    contour(m,[(.494,.400,-.038),(.505,.416,-.009),(.487,.398,.118),
               (.486,.397,.352),(.472,.386,.483)],'Frost blue',48)
    angles=[i*tau/60 for i in range(60)]
    # Broad white collar descends in two lapels, framing a row of frog closures.
    def collar(a,t):
        hem=.337+.054*cos(2*a)-.084*max(0,1-abs((a+pi) % tau-pi-.43)*2.5)
        hem-=.084*max(0,1-abs((a+pi)%tau-pi+.43)*2.5)
        fold=(1-t)*.003*cos(16*a)
        return elliptical(.472+.030*(1-t)+fold,.386+.033*(1-t)+fold,a,
                          .495*t+(hem+.007*cos(16*a))*(1-t))
    m.rings([[collar(a,t) for a in angles] for t in (0,.06,.22,.63,.90,1)],
            lambda i,j:'Moon silver' if j==0 else 'Snow pearl' if j==1 else 'Swan down',True)
    m.tube([collar(a,.065) for a in angles],.006,'Ice filigree',6,True)
    # Silver buttonholes and matching cut-glass toggles on the placket.
    for z in (.018,.120,.221,.321):
        depth=.428 if z<.10 else .414
        for sign in (-1,1):
            pts=[(0,-depth,z),(sign*.044,-depth+.001,z+.010),(sign*.070,-depth+.006,z+.024),
                 (sign*.100,-depth+.010,z+.019),(sign*.102,-depth+.009,z+.003),
                 (sign*.077,-depth+.005,z-.009),(sign*.040,-depth,z-.007),(0,-depth,z)]
            m.tube(pts,.006,'Moon silver',6)
        m.bead((0,-depth-.009,z),(.021,.013,.018),'Sapphire glass',10)
    for a in (-1.16,1.16,2.28,pi,4.00):
        p=elliptical(.495,.409,a,.171 if a!=pi else .197)
        snowflake(m,p+radial(a)*.008,radial(a),.063 if a!=pi else .106,'Ice filigree','Sapphire glass')
    m.done('Yelena · silver-frogged brocade jacket','Body')


def sleigh_skirt():
    m=Meshwork()
    angles=[i*tau/72 for i in range(72)]
    def silk(a,t):
        flare=.052*t**1.23
        fold=(.002+.007*t)*(.5+.5*cos(a*10))
        r=.307+flare+fold
        z=.276-(.346+.037*(1-cos(a))+.005*cos(10*a))*t
        return elliptical(r,r+.010*t,a,z)
    levels=(1,.984,.925,.901,.867,.834,.75,.50,.17,0)
    def stripe(i,j):
        if j in (0,2,4):
            return 'Moon silver'
        if j==1:
            return 'Swan down'
        if j==3:
            return 'Kokoshnik velvet'
        return 'Glacier damask' if i//6%3==2 else 'Frost blue'
    m.rings([[silk(a,t) for a in angles] for t in levels],stripe,True)
    for angle in (-.046,.046):
        m.tube([silk(angle,t)+radial(angle)*.004 for t in (0,.22,.55,.75,.88,1)],.005,'Moon silver',6)
    for k in range(9):
        a=(k+.5)*tau/9
        p=silk(a,.67)+radial(a)*.006
        snowflake(m,p,radial(a),.022 if k%2 else .034,'Snow pearl','Sapphire glass')
    for t,thickness in ((.912,.005),(.980,.006)):
        m.tube([silk(a,t) for a in angles],thickness,'Snow pearl',6,True)
    m.done('Yelena · long embroidered sleigh coat','Waist')


def steel_runner(m):
    # YZ profile with a rounded rocker. Both toe and raised tail extend clear
    # of the leather sole. A steel web encloses the native foot at its tip.
    outline=[(-.177,.022),(-.161,.016),(-.135,.008),(-.094,.003),
             (-.042,0),(.020,0),(.044,.002),(.066,.009),(.083,.020),
             (.085,.032),(.080,.038),(.072,.031),(.061,.022),(.037,.013),
             (-.071,.013),(-.113,.016),(-.144,.025),(-.167,.036),(-.174,.035)]
    # Positive signed area in the YZ plane faces towards +X.
    area=sum(y*z2-y2*z for (y,z),(y2,z2) in zip(outline,outline[1:]+outline[:1]))
    if area<0:
        outline.reverse()
    left=[m.vertex((-.007,y,SOLE+z)) for y,z in outline]
    right=[m.vertex((.007,y,SOLE+z)) for y,z in outline]
    m.face(tuple(right),'Skate silver')
    m.face(tuple(reversed(left)),'Skate silver')
    for i in range(len(outline)):
        j=(i+1)%len(outline)
        m.face((left[i],left[j],right[j],right[i]),'Blade edge')
    # Polished central heel socket is wide enough for the tip of the native leg.
    m.profile([(.014,.014,.003),(.021,.023,.013),(.028,.031,.038),(.027,.033,.050)],
              'Blade edge',(0,0,SOLE),16)
    for y in (-.122,.049):
        m.profile([(.009,.013,.015),(.010,.009,.022),(.012,.010,.040),(.019,.017,.048)],
                  'Skate silver',(0,y,SOLE),12)


def ice_skate(socket):
    shoe=Atelier('Yelena / '+socket)
    shoe.socket=socket
    welt(shoe,'raised boot outsole',.058,.150,.064,SOLE+.044,material('Cobalt kidskin'),.012)
    upper(shoe,'pearl kidskin boot',[
        (-.496,.057,.147,.061,.006),(-.489,.058,.148,.060,.008),(-.474,.054,.134,.057,.008),
        (-.464,.049,.104,.054,.004),(-.452,.046,.071,.051),(-.431,.047,.053,.049),
        (-.380,.054,.057,.055),(-.333,.061,.064,.062),(-.302,.066,.067,.066)],material('Snow pearl'))
    cuff(shoe,'soft winter cuff',-.328,.034,.067,material('Swan down'),.005)
    cuff(shoe,'cobalt binding',-.328,.008,.069,material('Kokoshnik velvet'),.004)
    for k in range(4):
        z=-.428+.022*k
        d=.054+.0033*k
        for sign in (-1,1):
            shoe.cord('braided blue skate lace',[(sign*.025,-d*.90,z),(0,-d*1.035,z+.007),
                                                (-sign*.025,-d*.90,z+.016)],
                      .0031,material('Kokoshnik velvet'),5)
    m=Meshwork()
    steel_runner(m)
    m.done('Yelena · rockered steel runner',socket)


def build_yelena():
    paints([('Frost blue','75accb',.045,.52),('Glacier damask','5799bf',.06,.56),
            ('Kokoshnik velvet','31567f',.025,.70),('Sapphire glass','3977ad',.30,.23),
            ('Moon silver','acbcca',.58,.31),('Ice filigree','d3e9ed',.35,.33),
            ('Snow pearl','eee9db',.18,.38),('Swan down','fff2d9',.0,.82),
            ('Wheat braid','bc8b52',.05,.54),('Pale flax','e3bb7f',.04,.55),
            ('Cobalt kidskin','374c62',.08,.51),('Blade edge','718591',.65,.32),
            ('Skate silver','c6dbdd',.72,.22)])
    headdress()
    winter_coat()
    sleigh_skirt()
    for socket in ('LegLeft','LegRight'):
        ice_skate(socket)
