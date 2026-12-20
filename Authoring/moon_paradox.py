"""A study on its wall and a counter-rotating clock passage."""
from math import cos, sin, pi, tau
from places import Shape, add
from pocket_room import Panel, LOCAL, NIGHT, DARK, GOLD, GILT, LIT, GLASS, MOON, TEAL, window, bookcase, star
from winter_details import egg, loop, cylinder


def sideways(s,lamps):
    from moon_desk import desk, planets
    from moon_furnishings import reading_nook, tall_clock, telescope
    from moon_tree import tree
    # Build the study standing up and rotate the entire assembly, including
    # lamps, onto its right wall. The jetty curls up to meet the carpet.
    room, lights = Shape(), []
    # The edge of the writing desk clears the brass rail of the bend.
    # Keep the projecting corners inside the desk's existing footprint.
    desk(room,lights)
    for part in room.parts.values():
        for v in part['v']:v[2]+=.15
    lights=[(x,y,z+.15,*light) for x,y,z,*light in lights]
    for prop in (reading_nook,telescope,tree):
        prop(room, lights)
    # The upper clock animates its own submeshes. In the sideways study
    # capture them together at 10:10, partway through a pendulum swing.
    moving=tall_clock(room,lights)
    moving.update(planets())
    for name,angle,x,h,z in [('hour',-55,2.74,1.89,7.048),('minute',60,2.74,1.89,7.016),
                             ('pendulum',7,2.74,1.405,7.143),
                             ('vermilion',0,.271,1.31666,6.32626),('azure',180,.271,1.31666,6.32626)]:
        a=angle*pi/180
        def rotate(x,y,z):
            return (x*cos(a)+y*sin(a),y*cos(a)-x*sin(a),z)
        for m,part in moving[name].parts.items():
            dest=room.part(m)
            offset=len(dest['v'])
            dest['v'].extend(add((x,h,z),rotate(*v)) for v in part['v'])
            dest['n'].extend(rotate(*n) for n in part['n'])
            dest['uv'].extend(part['uv'])
            dest['t'].extend([offset+i for i in tri] for tri in part['t'])
    f=Panel((0,7.86),180)
    for k in (-1,1):
        room.box(TEAL,LOCAL,(k*3.72,3.63,5.1),(.15,7.4,5.52))
        room.box(GOLD,LOCAL,(k*3.63,.164,5.1),(.082,.29,5.53))
        bookcase(room,Panel((-k*3.643,4.2),-k*90),0,k+2)
        window(room,f,k*2.32,3.91,1.014)
    room.box('Night pine',LOCAL,(0,3.624,7.92),(7.48,7.35,.124))
    window(room,f,0,3.86,1.197)
    for j in range(18):
        room.box('Chestnut' if j%3 else DARK,LOCAL,((j-8.5)*.41,-.06,5.1),(.408,.12,5.52))
    room.box('Wine velvet',LOCAL,(0,.012,4.893),(3.68,.02,4.3))
    for r in (1.4,1.58):
        loop(room,LOCAL,GOLD,(0,.037,4.893),r,.027,steps=48)
    # Woven compass on the wall that was the floor. Two shades of silk
    # meet on the spine of every petal, like an eight-point mariner's star.
    def knot(i,r):
        a=tau*i/32
        return (r*sin(a),.029,4.893+r*cos(a))
    for i in range(32):
        room.quad(TEAL,knot(i,.317),knot(i,1.31),knot(i+1,1.31),knot(i+1,.317))
        room.quad('Honey silk' if i%2 else DARK,knot(i,1.412),knot(i,1.559),
                  knot(i+.5,1.559),knot(i+.5,1.412))
        if i%2:continue
        for side,m in ((-1,'Soft gold'),(1,'Honey silk')):
            tri=[knot(i,.211),knot(i,1.228 if i%4==0 else .862),knot(i+side*.982,.474)]
            room.tri(m,*[(x,.034,z) for x,_,z in (tri if side>0 else tri[::-1])],(0,0),(1,0),(0,1))
    room.box(GILT,LOCAL,(0,.035,4.893),(.304,.012,.304),turn=45)
    for k in (-1,1):
        room.box(GOLD,LOCAL,(1.743*k,.028,4.893),(.039,.02,4.1))
        room.box(GILT,LOCAL,(0,.028,4.893+2.018*k),(3.48,.024,.041))
    for h in (5.28,5.49,6.64):
        room.box(GOLD,LOCAL,(0,h,7.78),(7.36,.047,.113))
    for j in range(31):
        x=-3.38+j*.226
        room.box(GLASS if j%2 else GILT,LOCAL,(x,5.942+.092*cos(j*.72),7.78),(.086,.538,.097),turn=45)

    def turn(x,y,z):return (z+9.35,x-10.32,y-9.24)
    for m,part in room.parts.items():
        group=s.part(m)
        offset=len(group['v'])
        group['v'].extend(turn(*v) for v in part['v'])
        group['n'].extend((z,x,y) for x,y,z in part['n'])
        group['uv'].extend(part['uv'])
        group['t'].extend([offset+i for i in t] for t in part['t'])
    lamps.extend((*turn(x,y,z),*light) for x,y,z,*light in lights)
    lamps.extend([(14.36,-10.42,-6.85,1,.562,.263,6.34,6.88),
                  (15.1,-8.44,-5.03,.241,.778,1,5.62,5.76),
                  (16.06,-12.31,-4.04,.573,.48,1,4.55,5.73)])

    # Ninety degrees of twist. The same strip of gold tracks one corner
    # from the horizontal entrance to the sideways floor at the far end.
    def corner(t,k,r):
        a=pi*(.25+k*.5+t*.5)
        return (5.89+5.61*t,-10.62+r*sin(a),-4.5+r*cos(a))
    for j in range(13):
        t=j/12
        for k in range(4):
            p,q=corner(t,k,2.43),corner(t,k+1,2.43)
            s.log(DARK,LOCAL,p,q,.108,7,DARK)
            s.log(GOLD if k!=2 else GLASS,LOCAL,corner(t,k,2.32),corner(t,k+1,2.32),.034,6,GOLD)
            if j<12:
                s.log(GILT,LOCAL,p,corner(t+1/12,k,2.43),.058,6,GOLD)
            if j%3==0:
                egg(s,LOCAL,LIT,p,(.139,)*3,n=7,h=4)
        if j%3==0:lamps.append((5.89+5.61*t,-9.87,-4.5,1,.539,.212,2.54,3.91))


def wall_walk(s=None,boxes=None,lamps=None):
    """Bend the runner from the horizontal jetty to the actual study floor.
    Local +Y on each tread points to the common centre of curvature.
    """
    from math import hypot
    from winter_details import tube
    radius,steps=2.34,20
    def point(x,i,h=0):
        a=pi*i/(steps*2)
        return 14.1+x,-9.66-(radius-h)*cos(a),-6.9-(radius-h)*sin(a)
    def plate(x,i,h,width,thick,length):
        if boxes is not None:
            boxes.append((point(x,i,h),(width,thick,length),0,i*pi/(2*steps)))
    for i in range(steps):
        # The surface is the chord between consecutive samples.
        half=pi/(4*steps)
        plate(0,i+.5,radius*(1-cos(half))-.09,2.4,.18,2*radius*sin(half)+.004)
        if not s:continue
        def band(m,x,u,h):
            s.quad(m,point(x,i,h),point(u,i,h),point(u,i+1,h),point(x,i+1,h))
        band('Wine velvet',-.94,.94,0)
        band(NIGHT,1.2,-1.2,-.18)
        for k in (-1,1):
            for l,r,m in ((.94,.977,GILT),(.977,1.121,TEAL),(1.121,1.2,DARK),(.833,.846,GOLD)):
                band(m,min(l*k,r*k),max(l*k,r*k),.003)
            x=k*1.2
            s.quad(GOLD,point(x,i),point(x,i+1),point(x,i+1,-.18),point(x,i,-.18))
    # Continuous side panels guard the whole bend including a jump. The wall
    # carpet leads on past the glass posts into the furnished reading nook.
    if boxes is not None:
        def box(p,size):boxes.append((p,size,0,0))
        for k in (-1,1):
            box((14.1+k*1.2,-10.86,-8.1),(.07,2.4,2.4))
        box((14.1,-8.175,-9.33),(4.8,2.97,.18))
        for x in (11.7,16.5):box((x,-8.175,-8.03),(.1,2.97,2.6))
        for x in (12.3,15.9):box((x,-9.66,-8.03),(1.2,.063,2.6))
        box((14.1,-6.83,-8.03),(4.8,.24,2.6))
        # Wing chair and side table, then the clock and desk on the right.
        box((13.07,-7.47,-8.34),(2.06,1.40,1.8))
        box((16.42,-7.55,-8.05),(.67,.99,2.38))
        box((15.79,-9.38,-8.64),(.9,.76,1.2))
    if not s:return
    for k in (-1,1):
        for y,r,m in ((.092,.068,TEAL),(.194,.022,GILT),(.67,.014,GLASS),(.95,.047,'Rail brass')):
            tube(s,LOCAL,m,[point(1.17*k,j,y) for j in range(steps+1)],r,8)
        for j in range(0,steps+1,4):
            p=point(1.17*k,j,.95)
            s.log(GOLD,LOCAL,point(1.17*k,j),p,.026,7,GOLD)
            egg(s,LOCAL,LIT,p,(.068,)*3,n=10,h=6)
            if j%8==0:lamps.append((*point(k*.973,j,1.07),1,.61,.26,1.143,1.926))
        for j in (2,6,10,14,18):
            s.plank(MOON,LOCAL,point(.271*k,j-.42,.016),point(0,j+.37,.016),.054,.014,
                    up=(0,cos(j*pi/40),sin(j*pi/40)))
        # Visible returns along the two otherwise open edges on the wall.
        for y in (-9.66,):
            for x in (1.2,2.4):
                at=(14.1+x*k,y,-8.29)
                s.log(GOLD,LOCAL,(at[0],y,-9.24),at,.037,8,GOLD)
                egg(s,LOCAL,LIT,at,(.067,)*3,n=8,h=5)
            start=16.255 if k==1 else 14.1+k*1.2
            s.log('Rail brass',LOCAL,(start,y,-8.29),(14.1+k*2.4,y,-8.29),.047,8,GOLD)
        for j in range(3):
            s.plank(MOON,LOCAL,(14.1+.26*k,-11.975,-5.55-j*.39),
                    (14.1,-11.975,-5.72-j*.39),.048,.017)
    # Terminate the right rail against the clock rather than cutting
    # through the pendulum. The cabinet already guards this part of the edge.
    for x,start,end,n in [(11.7,-9.66,-6.83,6),(16.5,-9.66,-8.042,4),(16.5,-7.118,-6.83,1)]:
        s.log(GOLD,LOCAL,(x,start,-8.29),(x,end,-8.29),.046,8,GOLD)
        for i in range(n):
            y=start+(end-start)*(i+.5)/n
            s.log(GILT,LOCAL,(x,y,-9.24),(x,y,-8.29),.023,7,GILT)
    lamps.append((15.1,-8.07,-7.23,.36,.74,1,3.31,3.54))


def gear():
    # This mesh is instanced on either side of the bridge and three times
    # across it. The teeth turn outside the headroom of the walkway.
    g=Shape()
    for r,w,m in [(2.07,.043,GLASS),(2.19,.103,NIGHT),(2.32,.061,GOLD),(2.56,.035,GILT)]:
        loop(g,LOCAL,m,(0,0,0),r,w,axis=2,steps=72)
    def p(a,r,z=0):return (r*sin(a),r*cos(a),z)
    for i in range(36):
        a=tau*i/36
        x,y=p(a,2.422)[:2]
        axes=((cos(a),-sin(a),0),(sin(a),cos(a),0),(0,0,1))
        g.box(GOLD,LOCAL,(x,y,0),(.202,.488,.194),turn=axes)
        g.box(LIT if i%3==0 else GILT,LOCAL,(x,y,0),(.089,.359,.213),turn=axes)
        for k in (-1,1):
            g.log(GOLD,LOCAL,p(a,2.21),p(a+.08*k,2.55),.019,5,GOLD)
    return g


def clock(s,lamps):
    f=Panel((4.5,17.416),0)
    zaxis=(0,0,1)
    # A clock large enough to walk through. The gilded Roman numerals
    # sit outside the wind rose so the rotating dial can pass beneath.
    for r,z,h,m in [(3.95,.19,.231,NIGHT),(3.713,.06,.124,'Patina'),
                    (3.463,-.031,.128,'Starlit'),(2.89,-.123,.082,TEAL),
                    (2.226,-.201,.079,NIGHT)]:
        cylinder(s,f,(0,-25.17,z),zaxis,r,h,m,n=72)
        loop(s,f,GILT,(0,-25.17,z-h*.5),r,.064,axis=2,steps=80)
    for i in range(60):
        a=i*tau/60
        big=i%5==0
        def mark(r,z):return (r*sin(a),-25.17+r*cos(a),z)
        s.plank(GLASS if big else GOLD,f,mark(2.97 if big else 3.21,-.145),
                mark(3.391,-.145),.111 if big else .042,.055,up=zaxis)
        if big:
            egg(s,f,LIT,mark(2.561,-.224),(.129,.129,.085),n=10,h=6)
            s.plank(MOON,f,mark(1.957,-.278),mark(2.1,-.278),.061,.044,up=zaxis)
            roman=('XII','I','II','III','IV','V','VI','VII','VIII','IX','X','XI')[i//5]
            width={'I':.119,'V':.205,'X':.203}
            left=-sum(width[c] for c in roman)/2
            def stroke(x,y,u,v,w=.036):
                def place(t,r):
                    return t*cos(a)+r*sin(a),-25.17+r*cos(a)-t*sin(a),-.26
                s.plank('Soft gold',f,place(x,y),place(u,v),w,.028,up=zaxis)
            for c in roman:
                mid=left+width[c]*.5
                if c=='I':
                    stroke(mid,1.521,mid,1.884,.051)
                else:
                    for sign in (-1,1):
                        stroke(mid-.076*sign*(c=='X'),1.521,mid+.076*sign,1.884,.033 if sign<0 else .049)
                for y in (1.52,1.883):
                    half=.044 if c=='I' or c=='V' and y<1.8 else .102
                    stroke(mid-half,y,mid+half,y,.016)
                left+=width[c]
    cylinder(s,f,(0,-25.17,-.577),zaxis,.219,.497,GOLD,n=24)
    for r,z,h,m in ((.281,-.814,.066,GILT),(.246,-.858,.031,TEAL),(.19,-.888,.04,GOLD)):
        cylinder(s,f,(0,-25.17,z),zaxis,r,h,m,n=24)
    egg(s,f,'Polar blue',(0,-25.17,-.911),(.167,.167,.094),n=16,h=9)
    star(s,f,(0,-25.17,-1.001),.122,LIT)
    for k in (-1,1):
        for j in range(3):
            p=(4.5+k*(3.53+.46*j),-25.54-j*1.1,15.98-.61*j)
            s.log(GOLD,LOCAL,add(p,(0,5.58,0)),p,.042,7,GOLD)
            egg(s,LOCAL,'Planet vermilion' if j==1 else GILT,p,(.56,)*3,n=16,h=10)
            loop(s,LOCAL,GLASS,p,.578,.031,steps=30)
        lamps.append((4.5+2.31*k,-24.71,15.61,1,.618,.29,7.66,6.03))
    for i in range(4):
        lamps.append((4.5+(-1)**i*.91,-25.17,6.14+i*2.31,.157,.797,1,3.15,4.38))
    lamps.append((4.5,-25.03,14.05,.4,.74,1,4.91,6.22))


def paradox():
    s,lamps=Shape(),[]
    sideways(s,lamps)
    wall_walk(s,lamps=lamps)
    clock(s,lamps)
    hand=Shape()
    hand.box(GILT,LOCAL,(0,.809,0),(.096,2.81,.077))
    hand.box(MOON,LOCAL,(0,.886,-.045),(.033,2.594,.019))
    loop(hand,LOCAL,LIT,(0,2.26,0),.183,.046,axis=2)
    hand.box(GOLD,LOCAL,(0,-.499,0),(.253,.363,.119))
    cylinder(hand,LOCAL,(0,-.672,0),(0,0,1),.131,.109,GOLD,TEAL,16)
    star(hand,LOCAL,(0,-.671,-.062),.092,GLASS)
    for k in (-1,1):
        hand.plank(GILT,LOCAL,(.084*k,1.924,0),(0,1.553,0),.031,.052,up=(0,0,1))
        hand.plank(GILT,LOCAL,(.084*k,1.924,0),(0,2.069,0),.031,.052,up=(0,0,1))
    star(hand,LOCAL,(0,2.26,0),.143,MOON)
    return s,lamps,gear(),hand
