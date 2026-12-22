"""Nine Winterglass interiors. Metres in the server frame, +Y up.
The base meshes still carry the structural walls, animated props and collision.
"""
from math import cos, sin, pi, tau, sqrt
from random import Random

# sRGB, metallic, self-illumination. Used by the client and Blender review.
FINISHES = {
    'fir': [0x12665f, .08, .26], 'lagoon': [0x21918a, .17, .28],
    'wine': [0x702034, .02, .24], 'scarlet': [0xcb3745, .02, .27],
    'coral': [0xf07b68, .05, .28], 'parchment': [0xffdfa6, .09, .33],
    'brass': [0xffb94f, .34, .37], 'copper': [0xbc673c, .32, .22],
    'oak': [0x80462e, .04, .20], 'coffee': [0x432634, .02, .15],
    'midnight': [0x172349, .06, .19], 'denim': [0x305596, .11, .24],
    'iris': [0x6677c9, .13, .32], 'blue': [0x358fc3, .18, .42],
    'polar': [0x80dfed, .16, .52], 'snow': [0xe3f3ff, .13, .62],
}
SIDES = (-1, 1)


def line(r, paint, pts, radius, sides=6):
    for a, b in zip(pts, pts[1:]):
        r.rod(paint, a, b, radius, sides=sides)


def floor(r, paint, x, z, w, d, y):
    r.panel(paint, (x-w/2,y,z-d/2), (x-w/2,y,z+d/2), (x+w/2,y,z+d/2), (x+w/2,y,z-d/2))


def star(r, colors, pos, radius, points=8, flat=False, ratio=.29):
    x,y,z = pos
    def at(i):
        a = pi*i/points
        size = radius*ratio if i%2 else radius*(.68 if i%4 and points==8 else 1)
        u,v = size*cos(a), size*sin(a)
        return (x+u,y,z+v) if flat else (x+u,y+v,z)
    for j in range(2*points):
        r.panel(colors[j%len(colors)],pos,at(j),at(j+1))


def carpet(r, x, z, w, d, color, border):
    # Replace the field of the old rug above the baked 29 mm pile. Sew two
    # rows of lozenges inside the piping, with clear space for the centrepiece.
    floor(r,color,x,z,w-.21,d-.21,.034)
    r.rim(border,x,.037,z,w-.25,d-.25,.041)
    r.rim(border,x,.037,z,w-.5,d-.5,.016)
    for sign in SIDES:
        for axis, length in enumerate([w,d]):
            n = int((length-.6)/.21)
            for i in range(n):
                t = (i-(n-1)/2)*(length-.6)/n
                u,v = (t,sign*(d/2-.2)) if axis==0 else (sign*(w/2-.2),t)
                a,b = (.072,.034) if axis==0 else (.034,.072)
                r.panel(border,(x+u-a,.04,z+v),(x+u,.04,z+v-b),(x+u+a,.04,z+v),(x+u,.04,z+v+b))


def dado(r, x, z, w, color, front=-1, side=False, height=3.29, n=4):
    """Recessed panels set against the solid wall segments only."""
    def block(paint, u, y, offset, length, h, depth):
        if side:
            r.box(paint,x+front*offset,y,z+u,depth,h,length)
        else:
            r.box(paint,x+u,y,z+front*offset,length,h,depth)
    block(color,0,height/2,.121,w,height,.038)
    for y,h,c in ((.12,.19,'coffee'),(.25,.033,'brass'),(height-.17,.19,'coffee'),(height-.28,.035,'brass')):
        block(c,0,y,.16,w,h,.056)
    for i in range(n):
        u = w*((i+.5)/n-.5)
        for sign in SIDES:
            block('gold',u+sign*(w/n/2-.075),height/2,.15,.021,height-.86,.028)
            block('gold',u,height/2+sign*(height/2-.43),.15,w/n-.13,.021,.028)


def beams(r, x, z, w, depth, ridge, color, inset):
    # Paired sloping liners, exposed purlins and a gilt ridge cap.
    for sign in SIDES:
        def point(dx,t):
            return (x+dx,ridge-(ridge-3.44)*t,z+sign*t*depth)
        for j in range(8):
            a,b = w*(j/8-.5),w*((j+1)/8-.5)
            r.panel(color,point(a,0),point(b,0),point(b,1),point(a,1))
            if j:
                r.rod(inset,point(a,0),point(a,1),.067,sides=6)
        for t in (.44,.9):
            r.box('gold',*point(0,t),w,.052,.064)
        r.box(inset,x,3.39,z+sign*(depth-.042),w,.22,.17)
        r.box('gold',x,3.27,z+sign*(depth-.05),w,.038,.19)
    r.box(inset,x,ridge-.036,z,w,.135,.23)


def front_bay(r, x, w, color):
    beams(r,x,-10.75,w-.12,3.16,4.58,color,'coffee')
    for side in SIDES:
        # A pair of pilasters flank each transverse opening.
        for dz in SIDES:
            a,z=x+side*(w/2-.19),-10.75+dz*1.54
            r.box(color,a,1.62,z,.20,3.24,.23)
            for y,h,c,d in ((.19,.38,'coffee',.295),(.42,.065,'brass',.26),(2.92,.06,'brass',.26),(3.10,.26,'coffee',.305)):
                r.box(c,a,y,z,d,h,d)
            r.box('gold',a-side*.11,1.67,z,.028,2.42,.046)
        r.box('brass',x+side*(w/2-.22),3.15,-10.75,.11,.065,3.2)
        dado(r,x+side*(w/4+.76),-14,w/2-1.58,color,1,height=.96,n=3)
        for off in (-1,1):
            dado(r,x+side*w/2,-10.75+off*2.39,1.43,color,-side,True,n=2)


def foyer(r):
    front_bay(r,0,10,'fir')
    carpet(r,0,-10.68,2.5,5.8,'fir','brass')
    for s in SIDES:
        dado(r,s*3.16,-7.5,3.44,'fir')
        for i in range(3):
            star(r,['brass','parchment'],(0,.043,-10.68+s*(1.12+i*.47)),.125,4,True)
        for z in (-7.764,-13.67):
            # Tied velvet drapes, flared toward the floor with a gold cord.
            for i in range(10):
                def pleat(j,k):
                    y,offset,span=[(.07,1.49,.75),(1.23,1.71,.31),(3.13,1.44,.86)][k]
                    return s*(offset+j*.1*span),y,z+(.062 if j%2 else -.062)
                for k in range(2):
                    r.panel('scarlet' if i%2 else 'wine',pleat(i,k),pleat(i+1,k),pleat(i+1,k+1),pleat(i,k+1))
            r.box('brass',s*1.87,1.22,z,.39,.10,.164)
            r.rod('brass',(s*1.74,1.21,z-.086),(s*1.63,.88,z-.10),.018)
            r.disc('brass',s*1.63,.72,z-.10,.06,.17,.023)
            r.rod('gold',(s*2.37,3.13,z),(0,3.13,z),.052)
            for j in range(10):
                def edge(i,y):
                    u=i/10
                    return s*u*2.31,y if y else 3.18-.20*sin(pi*u)**2,z-.075
                r.panel('wine',edge(j,3.31),edge(j+1,3.31),edge(j+1,0),edge(j,0))
                r.rod('brass',edge(j,0),edge(j+1,0),.026)
    star(r,['parchment','brass'],(0,.044,-10.68),.84,8,True)
    r.ring('brass',0,.046,-10.68,.89,.014,24)
    # Glazed sunburst suspended around the existing pendant.
    for i in range(16):
        a=i*tau/16
        x,z=1.12*cos(a),-10.66+1.12*sin(a)
        r.rod('brass',(0,3.72,-10.66),(x,3.27,z),.025)
        r.disc('honey' if i%2 else 'jade',x,3.05,z,.032,.22,.072)
    r.ring('gold',0,3.28,-10.66,1.12,.05)


def ribbons(r):
    front_bay(r,-9,8,'wine')
    dado(r,-9,-7.5,7.72,'fir',n=8)
    carpet(r,-9,-10.95,4.2,2.35,'wine','parchment')
    for s in SIDES:
        for j in range(3):
            floor(r,['scarlet','brass','fir'][j],-9+s*(1.2+.19*j),-10.95,[.20,.043,.16][j],1.82,.039)
        floor(r,'scarlet',-9,-10.95+s*.57,3.66,.17,.043)
        floor(r,'parchment',-9,-10.95+s*.41,3.66,.032,.045)
    star(r,['brass','parchment'],(-9,.05,-10.95),.35,8,True)
    colors=['scarlet','brass','lagoon','coral','parchment','fir']
    # Racks of wound silk and turned maple bobbins frame the animated loom.
    for s in SIDES:
        x=-9+s*2.78
        r.box('oak',x,1.65,-7.717,1.43,3.22,.14)
        for j in range(6):
            y=.51+.47*j
            r.box('coffee',x,y,-7.83,1.34,.41,.11)
            r.box('brass',x,y-.217,-7.92,1.43,.032,.28)
            for k in range(4):
                u=x+(k-1.5)*.313
                r.disc(colors[(j*2+k+s)%6],u,y-.148,-7.964,.117,.29)
                for h in (-.17,.141):
                    r.disc('parchment',u,y+h,-7.964,.14,.031)
        r.box('brass',x,3.225,-7.88,1.56,.10,.44)
    # Bicolour fabric strips crest over the walking lane.
    for s in SIDES:
        r.box('oak',-9+s*3.84,3.38,-11.22,.17,.54,4.12)
    for j in range(5):
        def ribbon(i,edge):
            t=i/24
            return (-12.79+7.58*t,3.53-.44*sin(2*pi*t+j*.55)**2,-12.87+.79*j+.26*sin(t*tau)+edge)
        for i in range(24):
            r.panel(colors[j],ribbon(i,-.11),ribbon(i,.11),ribbon(i+1,.11),ribbon(i+1,-.11))
            r.panel('brass',ribbon(i,.11),ribbon(i,.136),ribbon(i+1,.136),ribbon(i+1,.11))
    for x in (-10.35,-9.55,-8.72,-7.85):
        r.box('wine',x,.59,-9.16,.72,.78,.061)
        for y in (.25,.95):
            r.box('brass',x,y,-9.205,.70,.018,.026)


def hearth(r):
    front_bay(r,9,8,'wine')
    dado(r,9,-7.50,7.65,'wine',n=8)
    carpet(r,9,-10.95,4.4,2.3,'wine','brass')
    for i in range(5):
        star(r,['coral','brass'],(9+.74*(i-2),.042,-10.95),.34 if i%2 else .26,8,True)
    # Fluted brass organ rank rising behind the playable carillon.
    for j in range(-8,9):
        x=7.68+.192*j
        top=3.35-.11*abs(j)+.13*cos(j*1.56)
        r.disc('brass' if j%2 else 'copper',x,.36,-7.884,.083,top-.36)
        r.disc('gold',x,top-.052,-7.884,.102,.055)
        r.box('coffee',x,top-.21,-7.965,.11,.077,.026)
        r.disc('gold',x,.32,-7.884,.114,.18,.086)
    r.box('oak',7.68,.19,-7.85,3.46,.35,.43)
    r.box('brass',7.68,.38,-7.88,3.56,.07,.5)
    # Masonry hood and a radiant sun above the mantel.
    for j in range(8):
        y=2.2+.172*j
        for k in range(4):
            x=11.15+(k-1.5)*.401+(j%2-.5)*.19
            r.box('oak' if (k+j)%3 else 'copper',x,y,-8.28,.39,.16,.88)
    for y in (2.18,3.44):
        r.box('coffee',11.15,y,-8.3,2.02,.11,1.03)
        r.box('brass',11.15,y+.07,-8.3,1.98,.038,1.01)
    r.rod('wine',(11.15,2.83,-8.715),(11.15,2.83,-8.78),.49,sides=20)
    star(r,['honey','brass'],(11.15,2.83,-8.787),.44)
    for x in (6.07,9.38,10.15,12.15):
        r.box('copper',x,1.5,-7.956,.137,2.98,.185)
        r.box('brass',x,3.01,-7.956,.24,.10,.25)



def archive(r):
    carpet(r,-17,-10.75,4.3,3.65,'fir','brass')
    # Enamel postal seal on the reading carpet.
    for radius in (.64,.76):
        r.ring('brass',-17,.047,-10.75,radius,.013,24)
    floor(r,'parchment',-17,-10.75,.87,.52,.04)
    line(r,'coffee',[(-17.44,.05,-10.49),(-17,.05,-10.86),(-16.56,.05,-10.49)],.014)
    r.disc('scarlet',-17,.045,-10.86,.098,.013)
    # A midnight barrel vault, tied with curved ribs and brass stringers.
    def arc(i,z):
        a=pi*i/18
        return -17+3.89*cos(a),3.37+2.16*sin(a),z
    for i in range(18):
        r.panel('midnight' if i%2 else 'fir',arc(i,-13.88),arc(i+1,-13.88),arc(i+1,-7.61),arc(i,-7.61))
        r.rod('gold',arc(i,-13.88),arc(i,-7.61),.031,sides=5)
    for z in (-13.79,-11.88,-9.86,-7.78):
        line(r,'oak',[arc(i,z) for i in range(19)],.116)
        line(r,'brass',[(x,y-.098,z) for x,y,z in (arc(i,z) for i in range(19))],.025)
    for side in SIDES:
        r.box('oak',-17+side*3.83,3.27,-10.75,.26,.36,6.34)
        for h in (3.07,3.42):
            r.box('brass',-17+side*3.80,h,-10.75,.27,.051,6.34)
        dado(r,-13,-10.75+side*2.34,1.52,'fir',-1,True,n=2)
    dado(r,-17,-14,7.74,'fir',1,height=.94,n=8)
    dado(r,-21,-8.77,2.12,'fir',1,n=2)
    # Postal cancellations in the blind fanlight above the long window.
    r.box('fir',-17,3.14,-13.815,7.73,.55,.12)
    for j in range(11):
        star(r,['brass','parchment'],(-17+(j-5)*.65,3.14,-13.74),.18,4)
    for y in (2.88,3.4):
        r.box('brass',-17,y,-13.73,7.73,.048,.05)
    # Leather-bound parcel ledgers on two levels above the letter slots.
    rng=Random(124)
    for j,(y,w) in enumerate(((3.26,6.88),(3.90,6.56),(4.54,5.05))):
        r.box('coffee',-17,y,-7.9,w,.11,.49)
        r.box('brass',-17,y,-8.155,w,.031,.033)
        for i in range(int(w/.154)-1):
            x=-17-w/2+.152+i*.154
            h=rng.uniform(.38,.51)
            if (x+17)**2/15+(y+h-3.37)**2/4.66>.97:
                continue
            r.box(rng.choice(['wine','fir','oak','scarlet','denim']),x,y+.052+h/2,-7.94,.143,h,.34)
            r.box('brass',x,y+h-.048,-8.118,.133,.032,.017)
    for x in (-20.55,-14.44):
        r.box('oak',x,1.62,-7.94,.23,3.24,.49)
        for y in (.23,2.94,3.13):
            r.box('brass',x,y,-7.94,.28,.065,.54)
    # Continue the gallery into the raised annex. Keep the book and steps clear.
    dado(r,-23,-14,3.77,'wine',1,n=4)
    for i in range(8):
        x=-21.03-i*.27
        floor(r,'wine',x,-12.85,.269,1.22,(i+1)*.115+.008)
        for s in SIDES:
            floor(r,'brass',x,-12.85+s*.57,.269,.026,(i+1)*.115+.013)
    for x in (-24.72,-23.7,-22.68,-21.66):
        r.box('oak',x,3.28,-12,.12,.19,3.79)
        r.box('brass',x,3.17,-12,.053,.038,3.79)
    r.box('brass',-23.3,2.99,-10.43,3.36,.095,.63)
    for y in (.71,1.24,1.77,2.30):
        r.box('gold',-23.3,y,-10.76,3.34,.024,.044)


def observatory(r):
    x,z=17,-10.75
    corners=[(13,-12.12),(14.55,-14),(18.76,-14),(21,-12.4),
             (21,-9.12),(19.32,-7.50),(14.63,-7.50),(13,-9.38)]
    # The lining of the one dome (midwinter_rooms.observatory): inside the bronze ribs and against them, its hoops at
    # their courses. (To 2.34.43 it was a second cage a hand's breadth inside the first, and one saw between the two.)
    def dome(i,t,k=.984):
        a,b=corners[i%8]
        return x+(a-x)*k*cos(t),3.25+2.32*k*sin(t),z+(b-z)*k*cos(t)
    for i in range(8):
        line(r,'brass',[dome(i,j*pi/18) for j in range(10)],.05)
        for j in (0,2,6):
            r.rod('brass',dome(i,j*pi/18),dome(i+1,j*pi/18),.041)
        # The star frieze closes the foot of it, bent with the ribs; the meteors pass over it.
        for j in range(2):
            r.panel('denim',dome(i,j*pi/18),dome(i,(j+1)*pi/18),dome(i+1,(j+1)*pi/18),dome(i+1,j*pi/18))
        a,y,b=dome(i,0,.94)
        c,_,d=dome(i+1,0,.94)
        if i!=7:
            r.panel('midnight',(a,.07,b),(c,.07,d),(c,.92,d),(a,.92,b))
            for h in (.15,.83):
                r.rod('brass',(a,h,b),(c,h,d),.033)
        # A chain of constellations across the frieze (EstateStarlight.DomeLight has their places too).
        pts=[]
        for j in range(7):
            u=(j+.5)/7;t=.24+.10*sin(i*3+j*5)
            p,q=dome(i,t,.958),dome(i+1,t,.958)
            pts.append(tuple(m+(n-m)*u for m,n in zip(p,q)))
            r.disc('honey' if j==3 else 'ice',pts[-1][0],pts[-1][1]-.05,pts[-1][2],.048,.095,.016)
        line(r,'polar',pts,.009,4)
    for j in range(32):
        t=j*tau/32
        def pt(radius,angle):
            return x+radius*cos(angle),.021,z+radius*sin(angle)
        r.panel('denim' if j%2 else 'midnight',pt(1.9,t),pt(2.68,t),pt(2.68,t+tau/32),pt(1.9,t+tau/32))
        if j%2==0:
            star(r,['parchment','brass'] if j%4==0 else ['polar'],(x+2.27*cos(t),.03,z+2.27*sin(t)),.30 if j%4==0 else .15,4,True)
    r.ring('brass',x,.033,z,2.68,.018,32)


def tickets(r):
    beams(r,-9,-31.5,7.85,3.86,4.22,'wine','oak')
    dado(r,-9,-35.5,7.69,'wine',1,n=8)
    for s in SIDES:
        dado(r,-5,-31.5+2.74*s,2.19,'wine',-1,True,n=3)
        dado(r,-9+s*2.72,-27.5,2.25,'wine',height=.95,n=3)
    dado(r,-13,-31.5,7.68,'wine',1,True,.946,8)
    for z in (-33.39,-31.5,-29.61):
        r.box('oak',-12.82,2.07,z,.17,2.32,.12)
        r.box('brass',-12.728,2.07,z,.026,2.25,.06)
    carpet(r,-8.8,-31.5,3.5,3.8,'wine','brass')
    for j in range(4):
        z=-32.56+.69*j
        star(r,['parchment','brass'],(-8.8,.043,z),.28,4,True)
        for sign in SIDES:
            floor(r,'brass',-8.8+sign*.77,z,.81,.033,.045)
    # Layered lacquer and ivory fanlights behind the timetable boards.
    for x in (-11.9,-10.46,-9.03):
        for i in range(12):
            a=pi*i/12
            r.rod('brass',(x,2.75,-35.17),(x+.67*cos(a),2.75+.64*sin(a),-35.17),.028)
    for x in (-12.47,-7.8):
        r.disc('wine',x,.02,-34.01,.154,3.1)
        for y in (.23,1.22,2.57,3.06):
            r.disc('brass',x,y,-34.01,.19,.075)
    r.box('wine',-10.14,2.79,-34.01,4.95,.28,.29)
    for y in (2.64,2.95):
        r.box('brass',-10.14,y,-34.01,5,.043,.33)
    for j in range(17):
        if 4 <= j <= 12:
            continue
        r.rod('honey',(-12.43+j*.286,2.79,-33.86),(-12.43+j*.286,2.79,-33.803),.042)
    # Luggage bays and brass-buckled cases in the vacant end of the booth.
    for y in (.45,1.18,1.91,2.64):
        r.box('coffee',-6.47,y,-35.17,2.25,.12,.47)
        r.box('brass',-6.47,y,-34.924,2.25,.024,.042)
    for j,c in enumerate(['fir','oak','wine','denim','copper','scarlet','wine','fir']):
        x,y=-6.47+(j%2-.5)*1.04,.73+j//2*.73
        r.box(c,x,y,-35.16,.94,.44,.37)
        for s in SIDES:
            r.box('gold',x+s*.3,y,-35.16,.051,.46,.394)
            r.box('brass',x+s*.115,y+.27,-35.16,.026,.102,.037)
        r.box('brass',x,y+.32,-35.16,.252,.028,.037)



def station(r):
    beams(r,0,-31.5,9.83,3.93,5.16,'midnight','fir')
    for s in SIDES:
        dado(r,s*3.19,-35.5,3.34,'fir',1,n=4)
        for j in SIDES:
            dado(r,s*5,-31.5+2.76*j,2.18,'fir',-s,True,n=3)
        # Two through tracks inlaid in the broad tiled crossing.
        for off in (-.84,.84):
            floor(r,'brass',0,-31.5+off+s*.046,9.69,.047,.024)
        for i in range(12):
            u=(i+.5)*.401*s
            floor(r,'fir',u,-31.5,.39,1.54,.019)
            r.panel('parchment',(u-.16,.026,-31.5),(u,.026,-31.74),(u+.16,.026,-31.5),(u,.026,-31.26))
    # Riveted transverse arches and stepped corbels. The central aisle and
    # the moving screen into the keeper's room remain open.
    for z,top in ((-29.47,3.91),(-31.54,4.95),(-33.66,3.87)):
        def at(i,offset=0):
            a=pi*i/24
            return 4.78*cos(a),2.89+(top-2.89)*sin(a)+offset,z
        for j in range(24):
            r.panel('fir',at(j),at(j+1),at(j+1,.23),at(j,.23))
            r.rod('brass',at(j),at(j+1),.037)
            r.rod('fir',at(j,.23),at(j+1,.23),.086)
            x,y,_=at(j,.111)
            r.rod('honey',(x,y,z-.042),(x,y,z+.042),.037)
        for s in SIDES:
            r.box('fir',s*4.78,3.05,z,.31,.44,.34)
            if z!=-31.54:
                r.disc('fir',s*4.78,.02,z,.14,2.98)
                for h in (.08,.46,2.72):
                    r.disc('brass',s*4.78,h,z,.185,.115)
    # Snow-covered peaks between the moving engine and the station windows.
    for i in range(9):
        x=-3.44+i*.86
        y=1.59+.52*abs(sin(i*1.26))
        z=-27.77-.012*i
        r.panel('denim' if i%2 else 'iris',(x-.68,1.02,z),(x,y,z),(x+.68,1.02,z))
        r.panel('snow',(x-.206,y-.30*(y-1.02),z-.006),(x,y,z-.006),(x+.206,y-.30*(y-1.02),z-.006),(x,y-.14,z-.006))
        star(r,['honey'],(x+.32,2.16+.08*sin(i),z-.013),.049,4)
    # Station clock with radial hour markers and winged brass casing.
    for color,radius,z in [('fir',.59,-30.54),('brass',.545,-30.62),('parchment',.486,-30.70)]:
        r.rod(color,(0,3.78,z),(0,3.78,z-.084),radius,sides=24)
    for i in range(12):
        a=i*tau/12
        r.rod('midnight',(.36*cos(a),3.78+.36*sin(a),-30.795),(.445*cos(a),3.78+.445*sin(a),-30.795),.018)
    for dx,dy in ((.18,.18),(-.075,.34)):
        r.rod('midnight',(0,3.78,-30.805),(dx,3.78+dy,-30.805),.024)
    for s in SIDES:
        for j in range(3):
            w=2.82-j*.64
            r.box('brass',s*(.46+w/2),3.96-j*.17,-30.55,w,.076,.136)
            r.rod('fir',(s*(.46+w),3.96-j*.17,-30.55),(s*(.46+w),4.8,-30.55),.046)


def icehouse(r):
    rng=Random(17)
    # Strata follow the baked vault section for section, just inside it.
    def section(j):
        z=-35.38+j*.96
        edge=12.27-.34*sin(j*.92)
        return [(5.2,2.71,z),(5.5+.2*sin(j),3.18,z),(7.1+.65*cos(j*.58),3.61,z),
                (9.7+.34*sin(j),3.85,z),(11.55+.32*cos(j),3.28,z),(edge,2.04,z),(edge+.12,.09,z)]
    for j in range(8):
        a,b=section(j),section(j+1)
        for k in range(6):
            r.panel(['denim','blue','iris'][(j+k)%3],a[k],b[k],b[k+1])
            r.panel(['polar','denim','blue'][(j+2*k)%3],a[k],a[k+1],b[k+1])
        line(r,'polar',a,.037)
        for k in range(1,5):
            x,y,z=a[k]
            r.rod('ice' if k==3 else 'polar',(x,y+.02,z),(x-.064,max(2.68,y-rng.uniform(.19,.69)),z+.094),.137,.009,5)
    # Cut crystal rosette framed in dark blue, above the working light path.
    dado(r,9,-35.5,7.25,'midnight',1,n=6)
    for i in range(6):
        def flake(u,v=0):
            a=i*tau/6
            return 9+u*sin(a)+v*cos(a),1.96+u*cos(a)-v*sin(a),-35.239
        r.rod('ice',flake(.06),flake(1.18),.033)
        for s in SIDES:
            for h in (.44,.72):
                r.rod('polar',flake(h),flake(h+.235,s*.232),.04,.017)
            r.panel('blue',flake(.15),flake(.42,.16*s),flake(.758,.28*s),flake(.52,.07*s))
    for j in range(30):
        x=5.45+j*.23
        if abs(x-9)<1.26:continue
        r.rod('blue' if j%2 else 'polar',(x,.04,-35.16),(x-.14,1.28+.95*sin(j*4),-35.18),.19,.008,5)
    # Frost radiating between the existing inlaid plinths.
    for j in range(12):
        a=j*pi/6
        def pt(t,v):
            return 9+t*cos(a)-v*sin(a),.026,-31.5+t*sin(a)+v*cos(a)
        for s in SIDES:
            r.panel('polar' if j%2 else 'snow',pt(.21,0),pt(1.64,.093*s),pt(2.83,0))
            r.panel('blue',pt(1.67,.123*s),pt(2.03,.12*s),pt(2.34,.49*s))


def keeper(r):
    beams(r,0,-38.5,7.86,2.91,3.96,'midnight','denim')
    carpet(r,0,-38.7,5.24,4.25,'midnight','parchment')
    for s in SIDES:
        dado(r,s*4,-38.5,5.64,'denim',-s,True,n=5)
        dado(r,s*2.69,-35.5,2.34,'midnight',n=3)
        for j in range(7):
            star(r,['parchment','brass'],(s*1.98,.04,-38.7+(j-3)*.46),.16,4,True)
        for j in range(11):
            star(r,['parchment','brass'],((j-5)*.35,.04,-38.7+s*1.64),.106,4,True)
    # A layered cut-paper panorama echoes the tiny houses under the bell jar.
    r.box('midnight',0,1.74,-41.37,7.67,3.42,.06)
    r.rod('parchment',(-1.75,2.52,-41.33),(-1.75,2.52,-41.31),.53,sides=24)
    rng=Random(1957)
    for j in range(44):
        x,y=rng.uniform(-3.64,3.64),rng.uniform(1.7,3.29)
        if (x+1.75)**2+(y-2.52)**2>.36:
            star(r,['honey' if j%3 else 'ice'],(x,y,-41.30),rng.uniform(.025,.086),4)
    for j in range(7):
        x=-3+j
        y=1.67+.78*(.5+.5*cos(j*1.96))
        z=-41.28+.008*j
        a,b=max(-3.77,x-1.54),min(3.77,x+1.54)
        r.panel('denim' if j%2 else 'iris',(a,.04,z),(x,y,z),(b,.04,z))
        r.panel('snow',(x-.26*(x-a),.74*y+.01,z+.004),(x,y,z+.004),(x+.26*(b-x),.74*y+.01,z+.004),(x,y-.31,z+.004))
    for i in range(12):
        x=-3.41+i*.62
        h=rng.uniform(.46,1.01)
        z=-41.19+i*.006
        if i in (0,1,4,8,11):
            for k in range(3):
                y=.28+k*.41
                w=.39-k*.068
                r.panel('fir',(x-w,y,z+.005*k),(x,y+.82,z+.005*k),(x+w,y,z+.005*k))
            continue
        r.box('wine' if i%2 else 'oak',x,h/2,z,.514,h,.068)
        r.panel('snow',(x-.325,h,z+.042),(x,h+.40,z+.042),(x+.325,h,z+.042))
        for u in (-.112,.112):
            r.box('honey',x+u,h-.172,z+.043,.109,.172,.026)
    for y in (.21,3.35):
        r.box('gold',0,y,-41.03,7.71,.086,.12)
    wire=[]
    for j in range(33):
        x=-3.65+j*.227
        z=-38.5+1.6*sin(j*.25)
        y=3.86-.18*abs(z+38.5)
        r.disc('honey' if j%2 else 'ice',x,y-.205,z,.016,.163,.076)
        r.disc('brass',x,y-.041,z,.044,.166)
        wire.append((x,y+.02,z))
    line(r,'brass',wire,.021)


def furnish(rooms):
    for build in (foyer,ribbons,hearth,archive,observatory,tickets,station,icehouse,keeper):
        build(rooms[build.__name__])
