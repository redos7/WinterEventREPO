"""The clock above the old town. Bake with python3 -B Authoring/midnight_chimes.py.

Russian winter miniatures in enamel and gold leaf. Ink-blue depth, green
copper roofs, vermilion masonry, pearl snow and evergreen needles, with
warm beeswax lights on both sides of midnight. The sky is the cold key.
The colours here belong to the moonlit scene, before the firework cues.
"""
from math import sin, cos, pi, tau, exp
from pathlib import Path
from random import Random

from midnight_geo import (STONE,BRASS,ENAMEL,SNOW,ROOF,FIR,CLOTH,GLASS,WINDOW,finish,material,
                          V,O,X,Y,Z,sun,ray,mix,rgb,piece,vert,tri,bridge,face,rect,
                          block,profile,gem,tube,line,plane,band,shine,lights,write)

rng=Random(181225)
rand,choose=rng.uniform,rng.choice
ink,night,blue,sea,malachite,pine,leaf,ice,slate,snow,pearl=map(rgb,
    '0a1029 172449 203b68 155068 188379 07424b 119277 6bb9e7 617fae b8dbff ecf6ff'.split())
brick,ruby,red,berry,peach,brass,bronze,gold,amber,wax,cream=map(rgb,
    '9b3e42 c83245 fc3343 632743 ffad85 a16334 553241 f8b454 ff932d ffda75 fff1bd'.split())
candy=[rgb(x) for x in 'ff5260 38edf2 ffbc4d 97eeac e78cff ffec95'.split()]

finish(BRASS,bronze,brass,gold,wax,cream,amber)
finish(SNOW,snow,pearl)
finish(FIR,pine,leaf)
finish(GLASS,ruby,red,malachite)

def star(p,r,c,lo,points=5,u=X,v=Y,g=.7,inner=.435):
    # A ridged, faceted jewel instead of a flat emblem.
    apex=p+v.cross(u)*(.17*r)
    edges=[p+(u*sin(a*pi/points)+v*cos(a*pi/points))*r*(inner if a%2 else 1) for a in range(points*2)]
    for a,q in enumerate(edges):
        face(apex,edges[a-1],q,None,(c if a%2 else lo)*(.93+.13*cos(a*1.14)),g,material(c),out=v.cross(u))

def point(p,d,s,h,w,c,alt,g=.2,k=None):
    a,b,q=p-d*h,p+d*h,p+s*w
    face(a,b,q,None,c,g,k)
    face(a,b,p-s*w,None,alt,g,k)

def stroke(a,b,w,c,facing,g=0,k=None):
    side=facing.cross(b-a).unit()*w*.5
    face(a-side,a+side,b+side,b-side,c,g,k,out=facing)

def numeral(pos,num,h,u,v,faceout,col,glow=.55):
    # Roman figures in an engraved serif type. The broader dark shadow is
    # laid down first; each stroke on the clock reads from the centre out.
    word=('XII','I','II','III','IV','V','VI','VII','VIII','IX','X','XI')[num]
    lengths=[.265 if ch=='I' else .642 for ch in word]
    def mark(a,b,w):
        for t,thick,colour,lit in [(0,.066,bronze,.08),(1,0,col,glow)]:
            offset=faceout*(t*h*.0038)
            stroke(a+offset,b+offset,h*(w+thick),colour,faceout,lit)
    cursor=-sum(lengths)*.5
    for ch,width in zip(word,lengths):
        q=pos+u*((cursor+width*.5)*h)
        cursor+=width
        m=q-v*(.49*h)
        t=q+v*(.49*h)
        dx=u*(.237*h)
        if ch=='I':
            mark(t,m,.127)
            bases=[t,m]
        elif ch=='V':
            mark(t-dx,m,.123)
            mark(t+dx,m,.073)
            bases=[t-dx,t+dx]
        else:
            mark(t-dx,m+dx,.115)
            mark(t+dx,m-dx,.067)
            bases=[t-dx,t+dx,m+dx,m-dx]
        for z in bases: mark(z-u*(h*.106),z+u*(h*.106),.048)

def beads(a,b,sag,n,dia=.054,brightness=1,wire=True):
    points=[]
    for j in range(n+1):
        t=j/n
        p=mix(a,b,t)-Y*(sag*4*t*(1-t))
        points.append(p)
        if j%2: continue
        c=candy[(j//2+rng.randrange(3))%len(candy)]
        q=p-Y*dia*.86
        gem(q,dia,c,1,5,h=dia*1.18)
        shine(q,dia*6.9,c*(.51*brightness),.57)
    if wire: tube(points,dia*.24,brass,3)

def lantern(p,s=1):
    def section(h,r,c): return (h*s,r*s,c)
    profile(p,[section(*a) for a in [
        (0,.185,bronze),(.05,.18,gold),(.11,.138,brass),(.37,.21,brass),
        (.415,.238,gold),(.445,.211,slate),(.49,.198,snow),(.595,.082,pearl),
        (.624,.052,gold),(.735,0,brass)]],8)
    profile(p,[section(*a) for a in [(.086,.144,amber),(.23,.189,cream),(.38,.212,wax)]],8,1,k=WINDOW)
    for j in range(4):
        d=ray(j*pi/2+pi/4)
        line(p+(d*.146+Y*.086)*s,p+(d*.222+Y*.4)*s,.016*s,bronze,4)
    shine(p+Y*.22*s,.92*s,rgb('ee7131')*.51,.41)

def jewel(p,d,u,h,w,col,metal,lift):
    # Lozenge-cut stones in a raised gold setting. A small crown makes
    # specular flashes travel from one facet to the next as you walk.
    for shape,scale,tint,kind,dy in [(0,1,metal,BRASS,0),(1,.77,col,GLASS,lift*.3)]:
        b=p+Y*dy
        corners=[b+q*scale for q in [d*h,u*w,-d*h,-u*w]]
        top=b+Y*(lift if shape else lift*.49)
        for i,pt in enumerate(corners):
            face(top,pt,corners[i-1],None,tint*(1-.077*i),.24,kind,out=Y)

def chase(p,d,s):
    # Two fine foliate scrolls, modelled like the engraving on a pocket
    # watch. They stay outside the playable circle under the minute marks.
    for side in [-1,1]:
        u=s*side
        pts=[]
        for j in range(17):
            a=j*.326
            r=.315-.014*j
            pts.append(p+u*(.535-r*cos(a))+d*(.054+r*sin(a))+Y*.011)
        tube(pts,.014,brass,5,.26)
        q=pts[-1]
        gem(q,.041,gold,.31,6,k=BRASS)
        for i in [0,1]:
            f=(u+d*(.62-i*.32)).unit()
            jewel(p+u*(1.18+i*.47)+d*(-.142+i*.29)+Y*.012,
                  f,f.cross(Y),.17,.054,malachite,brass,.017)

def dial():
    piece('The enamel dial')
    # The playable surface stays nearly flush. All relief inside the two
    # guiding circles is less than 30 mm high.
    profile(O,[(-12,7.8,ink),(-3,10.9,blue),(-2.7,11.4,brass),(-2.5,11.56,night),
               (-1.5,12,sea),(-.9,12.25,bronze),(-.6,12.24,gold),(-.44,12.2,night),
               (-.06,12.1,brass),(.0,12.04,gold)],120)
    plane(O-Y*.004,12.07,night,192,k=ENAMEL)
    # Hammered metal rim, hairlines and fine concentric inlays.
    # Soft contact shadows on the rim, densest where a foot or parcel
    # touches the enamel. This changes the stain, not the surface normal.
    def contact(q,a,r):
        dist2=(r-11.8)**2 + (11.8*r/144)*sin(a*12-pi/2)**2
        ao=1-.68*exp(-dist2/.108)
        if q[0]<-2.8 and q[2]<-8.15:
            ao*=1-.51*exp(-((q[0]+4.4)**2+(q[2]+9.55)**2)/.249)
            ao*=1-.49*exp(-((q[0]+4.71)**2+(q[2]+10.22)**2)/.589)
        return ao
    def arc(r,w,c,g=0,inside=None,y=0):
        kind=BRASS if material(c)==BRASS else ENAMEL
        # Three planes of inlay. Stop each bevel short of the next lip.
        edge=min(.0024,w*.042) if kind==BRASS and w>=.042 else 0
        band(Y*y,r,w,c,384 if r>=11 else 192,g,inside=inside,k=kind,
             bevel=edge,ao=contact if r>=10 else None,
             slices=5 if r>=11 and w>.45 else 1)
    for r,width,c,shade in [(12,.55,slate,blue),(11.45,.27,brass,bronze),
            (11.18,1.19,blue,night),(9.99,.31,bronze,brass),
            (9.70,.25,brass,bronze),(9.45,2.43,rgb('103855'),ink),
            (7.02,.24,brass,bronze),(6.78,1.56,rgb('193659'),rgb('1b4864')),
            (5.22,2.94,rgb('163556'),sea),(2.28,1.56,ink,blue)]:
        arc(r,width,c,0,shade)
    for r,w,c,g in [(11.68,.06,wax,.6),(11.48,.03,brass,0),(11.36,.075,gold,.4),(11.19,.02,wax,.3),
            (10.08,.032,brass,.3),(9.99,.039,gold,.28),(9.73,.021,gold,.72),
            (9.67,.134,gold,.65),(9.49,.024,wax,.45),(9.35,.02,ice,.1),
            (7.13,.025,gold,.3),(7.02,.03,brass,.4),(6.9,.056,gold,.42),(6.78,.02,wax,.36),
            (5.28,.02,ice,.07),(5.19,.034,slate,.14),(2.56,.023,brass,.22),
            (2.47,.146,gold,.7),(2.25,.026,wax,.25),(2.07,.036,brass,.18),(.98,.08,gold,.26)]:
        arc(r,w,c,g,y=.005)
    for r in (2.4,9.6): arc(r+.028,.055,cream,.88,y=.010)
    # Applied minute indices, alternating faceted mounts and seed pearls.
    for i in range(60):
        angle=i*tau/60
        d,s=ray(angle),ray(angle+pi/2)
        hour=i%5==0
        h=.49 if hour else .29
        q=d*(9.33-h*.5)+Y*.008
        rect(q,s,d,.17 if hour else .059,h,gold if hour else brass,.52)
        rect(q+Y*.004,s,d,.059 if hour else .027,h*.95,cream if hour else gold,.75)
        if hour:
            numeral(d*7.995+Y*.012,i//5,1.206,s,d,Y,wax,.64)
            jewel(d*10.605+Y*.007,d,s,.396,.186,malachite,gold,.062)
            chase(d*10.57,d,s)
        else:
            point(d*10.21+Y*.008,s,d,.15,.048,brass,bronze)
        # Fine milled edge.
        for k in range(3):
            a=(i+k/3)*tau/60
            rect(ray(a)*11.04+Y*.011,ray(a+pi/2),ray(a),.042,.145,brass,.3)
    for i in range(12):
        a=i*tau/12
        d,s=ray(a),ray(a+pi/2)
        f,u=ray(a+pi/12),ray(a+pi/12+pi/2)
        point(f*8.0+Y*.009,f,u,.49,.14,malachite,sea,k=ENAMEL)
        point(f*8.0+Y*.012,f,u,.23,.064,gold,brass,.38)
        # The faint blue wheel woven into the centre is deliberately quieter
        # than both the numbers and the moving hand.
        for side in [-1,1]:
            root=d*2.56+Y*.005
            m=d*4.57+s*.64*side+Y*.005
            tip=d*6.63+Y*.005
            face(root,m,tip,None,(sea if side<0 else blue)*.88,k=ENAMEL)
            for j,(start,end) in enumerate([(root,m),(m,tip)]):
                stroke(start+Y*.003,end+Y*.003,.033,slate if side<0 else sea,Y,.08,k=ENAMEL)
            v=f*5.37+u*.31*side+Y*.005
            stroke(m+Y*.006,v+Y*.006,.033,malachite,Y)
            stroke(v+Y*.006,f*6.44+Y*.011,.033,malachite,Y)
            stroke(v+Y*.006,f*3.46+Y*.011,.021,slate,Y,k=ENAMEL)
        point(d*5.46+Y*.016,d,s,.85,.12,slate,sea,.17,ENAMEL)
        point(f*5.23+Y*.014,f,u,.34,.13,malachite,ice,.12,ENAMEL)
        point(d*1.48+Y*.015,d,s,.66,.24,gold,brass,.29)
        point(d*1.51+Y*.019,d,s,.39,.10,blue,sea,.26,ENAMEL)
    # A snow-dusted brass balustrade with openwork lozenges.
    piece('Winter balcony')
    for y,r,w,c in [(.15,11.8,.036,bronze),(.19,11.8,.014,gold),(.74,11.8,.048,brass),
                      (.78,11.8,.026,gold),(.825,11.8,.043,snow)]:
        tube([ray(j*tau/144)*r+Y*y for j in range(145)],w,c,6)
    for j in range(24):
        a=(j+.5)*tau/24;d=ray(a)
        q=d*11.8
        profile(q,[(0,.183,ink*.48),(.07,.186,gold),(.13,.126,sea),(.24,.13,blue),
                   (.28,.117,gold),(.32,.087,brass),(.64,.075,brass),(.71,.12,gold),
                   (.76,.16,sea),(.84,.148,brass),(.87,.159,pearl),(.91,0,snow)],8)
        if j%3==1:
            lantern(q+Y*.88,1.05)
        else: gem(q+Y*.955,.111,gold,.28,k=BRASS)
        b=a+tau/24
        for m in range(5):
            t=a+(b-a)*(m+.5)/5
            v,u=ray(t),ray(t+pi/2)
            centre=v*11.8+Y*.46
            tube([centre+v1 for v1 in [Y*.28,u*.24,-Y*.28,-u*.24,Y*.28]],.022,brass,4)
            point(centre,v.cross(Y),Y,.127,.09,gold,sea,.27)
        beads(q+Y*.745,ray(b)*11.8+Y*.745,.27,13,.045,.63)

def disk_window(p,u,w,h,c,g=1,arch=True):
    # Upright arched window silhouette. Position is at sill level.
    y=h-.5*w if arch else h
    kind=WINDOW if g>.5 or c==night else material(c)
    rect(p+Y*y*.5,u,Y,w,y,c,g,kind)
    if arch:
        crown=p+Y*y
        arc=[crown+(u*cos(t*pi/8)+Y*sin(t*pi/8))*w*.5 for t in range(9)]
        for a,b in zip(arc,arc[1:]):face(crown,a,b,None,c,g,kind)

def window(p,u,d,w,h,light=True,trim=True):
    c=choose([amber,wax,peach]) if light else night
    disk_window(p,u,w*1.3,h*1.075,brass if light else slate,.1)
    disk_window(p+d*.025,u,w*1.12,h*1.035,ink,0)
    disk_window(p+d*.045+Y*.022,u,w,h,c,1 if light else 0)
    rect(p+d*.065+Y*(.5*h),u,Y,w*.071,h,bronze)
    rect(p+d*.067+Y*(.62*h),u,Y,w,.045*h,bronze)
    if trim:
        block(p+d*.035,w*1.44,.102,.19,snow,u,d)
        line(p+d*.078+Y*h,p+d*.078+Y*(h+.12),.045,ice,5)
        if light:shine(p+d*.078+Y*h*.54,w*1.41,amber*.19)
    if h>1.6:
        rect(p+d*.061+Y*h*.3,u,Y,w,h*.045,bronze)

def spire(p,r,h,col,n=8,ribs=True):
    # Profile of a Russian tented roof under a cap of fresh snow.
    rows=[(0,1.09,ink),(.03,1.12,col),(.045,1.1,snow),(.06,.986,snow),
          (.105,.86,col),(.82,.192,col),(.846,.169,brass),(.869,.196,gold),
          (.886,.148,ice),(.9,.16,pearl),(.96,.07,slate),(1,0,gold)]
    profile(p,[(a*h,b*r,c) for a,b,c in rows],n,rot=pi/n,
            k=(ROOF,SNOW,SNOW,ROOF,ROOF,BRASS,BRASS,SNOW,SNOW,ROOF,BRASS))
    if ribs:
        for i in range(n):
            d=ray((i+.5)*tau/n)
            a=p+d*r*.87+Y*h*.104
            b=p+d*r*.192+Y*h*.82
            line(a,b,r*.012,brass,4)
            v=d.cross(Y)*(-1)
            # Snow clings in staggered flutes, between the copper seams.
            face(a+d*.048*r,mix(a,b,.19)+v*r*.115,b+d*.035*r,
                 mix(a,b,.27)-v*r*.045,ice,.14,SNOW,out=d)
    gem(p+Y*h,.098*r,gold,.52,n=8,k=BRASS)

def clock():
    piece('The chiming tower')
    base=V(0,0,30)
    # Four facades with white limestone pilasters and a vermilion core.
    block(base-Y*6.98,8.41,36.8,8.41,brick)
    for j in range(4):
        d=ray((j+2)*pi/2)
        u=d.cross(Y)
        p=base+d*4.21
        if j==1:continue
        for side in [-1,1]:
            for x,w,h,c in [(3.92,.42,.14,slate),(3.76,.082,.18,pearl),(4.04,.13,.2,snow)]:
                block(p+u*x*side+Y*6.5+d*h*.5,w,9.12,h,c,-u,d)
            for x in [1.71,2.02,3.44]:
                block(p+u*x*side-Y*5.3+d*.089,.14,13.7,.18,brick*.82,-u,d)
        for k in range(-2,3):
            for off in [-4.02,-9.24,-14.46]:
                window(p+u*(k*1.48)+Y*off,u,d,.87,3.43,k%3!=1,True)
        # A few bands of alternating brickwork where the face catches light.
        for k in range(23):
            for ix in range(12):
                x=(ix-5.5+(k%2)*.45)*.621
                y=2.36+k*.378
                if x*x+(y-6.8)**2<13:continue
                rect(p+u*x+Y*y+d*.012,u,Y,.56,.286,brick*rand(.76,1.13))
    for y,w,h,c in [(-5.21,8.7,.32,slate),(-4.96,8.86,.18,snow),(.72,8.77,.42,bronze),
            (1.01,9.02,.23,slate),(1.28,9.35,.32,pearl),(1.49,9.62,.129,snow),
            (1.73,8.8,.32,blue),(2.01,8.9,.26,snow),(10.83,8.76,.22,brass),
            (11.07,9.15,.27,blue),(11.23,9.28,.12,wax),(11.38,9.55,.22,snow)]:
        block(base+Y*y,w,h,w,c,g=.56 if c==wax else 0)
    # Curved gilded corners, ceramic rosettes and decorative dentils.
    for j in [0,1,2,3]:
        d=ray(j*pi/2)
        u=d.cross(Y)
        for k in range(-7,8):
            block(base+Y*10.61+d*4.226+u*(k*.56),.27,.31,.34,pearl,-u,d)
            block(base+Y*.26+d*4.238+u*(k*.56),.22,.63,.29,snow,-u,d)
        for k in range(-4,5):
            q=base+d*4.19+u*(k*.96)+Y*11.48
            block(q+Y*.35,.81,.7,.77,brick,-u,d)
            block(q+Y*.78,.92,.19,.85,pearl,-u,d)
            block(q+Y*.93,.65,.15,.65,slate,-u,d)
            point(q+d*.4+Y*.4,Y,u,.215,.157,gold,brass,.48)
        if j==2:
            for x in [-1,1]:
                for y in [-1,1]:
                    q=base+d*4.26+X*(x*3.25)+Y*(6.71+3.38*y)
                    band(q,.604,.056,snow,30,.18,X,Y)
                    star(q+d*.012,.519,wax,gold,8,X,Y,.62,.53)
                    gem(q+d*.122,.115,ruby,.53)
            # Small arc lamps nested in the cornice.
            for x in [-3.68,-2.6,2.6,3.68]:
                lantern(base+d*4.54+X*x+Y*1.55,1.31)
    # The painted astronomical clock and its raised brass edge.
    c=V(0,6.8,25.58)
    profile(c, [(-.267,3.83,bronze),(-.174,3.948,gold),(-.139,3.98,pearl),
                (-.075,3.981,ice),(-.051,3.922,gold),(-.028,3.859,brass),
                (.056,3.81,wax),(.072,3.74,gold),(.00,3.62,brass)],84,.26,0,X,Y,-Z)
    plane(c,3.8,ink,108,0,X,Y,k=ENAMEL)
    for r,w,tint,glow in [(3.693,.05,wax,.84),(3.38,.014,gold,.7),(2.6,.048,gold,.78),
                          (2.52,.019,wax,.43),(2.415,.029,brass,.33),(1.73,.025,brass,.12),(.54,.045,gold,.54)]:
        band(c-Z*.014,r,w,tint,108,glow,X,Y,bevel=.004)
    for j in range(60):
        a=j*tau/60
        d=Y*cos(a)+X*sin(a)
        u=X*cos(a)-Y*sin(a)
        long=j%5==0
        rect(c+d*3.52-Z*.032,d,u,.184 if long else .137,.085 if long else .036,wax,.91)
        if long:
            numeral(c+d*2.982-Z*.042,j//5,.63,u,d,-Z,cream,1)
            point(c+d*1.47-Z*.023,d,u,.91,.143,brass,bronze,.28)
            point(c+d*2.09-Z*.026,d,u,.204,.079,wax,gold,.65)
        elif j%5==2:
            gem(c+d*1.985-Z*.027,.046,ice,.29,5)
    # The belfry is open. A long bronze tongue hangs in the warm recess
    # of each arch. The spire is flanked by four smaller tented turrets.
    for k in range(4):
        a=k*pi/2+pi/4
        p=base+ray(a)*5.51+Y*11.54
        profile(p,[(0,.64,brick),(.81,.64,brick),(.93,.74,snow),(1.02,.74,pearl)],8)
        spire(p+Y*.98,.79,3.29,malachite,8)
        gem(p+Y*4.38,.134,amber,1)
        shine(p+Y*4.38,.68,amber*.57,.85)
    profile(base,[(11.45,3.96,ink),(12.08,3.79,sea),(12.16,3.9,gold),
                 (12.31,4.04,pearl),(12.47,3.71,snow),(12.57,0,night)],8,rot=pi/8)
    for j in range(8):
        d,u=ray(j*pi/4),ray(j*pi/4+pi/2)
        q=base+Y*12.54+d*3.086
        b=q+u*1.299
        profile(b,[(0,.34,slate),(.19,.35,snow),(.28,.24,brick),(1.75,.24,brick),(1.82,.29,wax),
                   (2.03,.32,snow),(2.75,.39,brick),(2.85,.39,brick)],8)
        block(b+d*.237+Y*1.08,.12,1.5,.083,pearl,u,d)
        pts=[q+(u*cos(t*pi/12)+Y*sin(t*pi/12))*1.12+Y*1.59 for t in range(13)]
        tube(pts,.183,pearl,6)
        tube([p+d*.14+Y*.011 for p in pts],.053,amber,5,.82)
        # Lit bell in the arch.
        bell=q-d*.48
        profile(bell,[(.51,.28,bronze),(.56,.69,brass),(.6,.7,wax),(.73,.63,gold),
                (.81,.49,brass),(1.52,.367,gold),(1.7,.28,wax),(1.81,.13,brass)],12,.36)
        line(bell+Y*1.74,bell+Y*2.94,.07,brass)
        gem(bell+Y*.43,.128,gold,.45,k=BRASS)
        shine(bell+Y*1.16+d*.53,1.23,amber*.26,.21)
    profile(base,[(14.96,3.45,brick),(15.21,3.71,brick),(15.29,3.86,ice),(15.47,3.83,pearl)],8,rot=pi/8)
    spire(base+Y*15.44,3.64,7.2,malachite,8)
    for i in range(8):
        d=ray(i*tau/8)
        q=base+Y*16.86+d*2.63
        disk_window(q,d.cross(Y),.56,1.18,pearl,.24)
        disk_window(q+d*.032+Y*.05,d.cross(Y),.396,.90,wax,.99)
        shine(q+d*.06+Y*.38,.83,amber*.42,.36)
    hero=base+Y*23.79
    line(hero-Y*1.55,hero,.069,gold)
    star(hero,1.36,wax,amber)
    star(hero-Z*.084,1.174,red,ruby,5,X,Y,1)
    shine(hero-Z*.29,3.29,red*.58,.73)
    shine(hero-Z*.34,.98,cream*.64,1)

def hands():
    # Both begin at twelve, long side up. The game drives these about +Z
    # at (0,6.8,25.36), independently of the second hand under the guests.
    for name,h,w,z in [('Hour',2.19,.152,0),('Minute',3.24,.076,-.062)]:
        piece(name)
        origin=Z*z
        stroke(origin-Y*.73,origin+Y*(h-.46),w*1.37,gold,-Z,.89)
        point(origin+Y*(h-.45)-Z*.021,Y,X,.461,w*1.61,cream,gold,.85)
        point(origin+Y*(h-.45)-Z*.027,Y,X,.248,w*.61,bronze,ruby,.04)
        band(origin-Y*.638-Z*.026,.236,.07,wax,24,.85,X,Y)
        if name=='Minute':
            profile(origin,[(0,.287,brass),(.084,.311,gold),(.118,.278,wax),
                            (.149,.177,ruby),(.20,.125,red),(.213,0,cream)],18,.66,0,X,Y,-Z)

def parcel(p,s,c,wrap=gold,angle=0,aspect=.84,quality=0):
    u,v=ray(angle+pi/2),ray(angle)
    h=s*aspect
    def box(a,w,y,d,tint,g=0): block(a,w,y,d,tint,u,v,g,BRASS if g else CLOTH)
    box(p+Y*h*.43,s,h*.85,s*.91,c)
    box(p+Y*h*.8,s*1.018,.046*s,s*.94,c*.5)
    box(p+Y*h*.90,s*1.052,.205*h,s*.97,c*1.18)
    box(p+Y*h*.982,s*1.056,.023*s,s*.975,wrap,.34)
    for i,d in enumerate([u,v]):
        across=d.cross(Y)
        reach=(.5 if i==0 else .455)*s
        for side in [-1,1]:
            rect(p+d*reach*1.057*side+Y*h*.505,across,Y,s*.14,h,wrap,.43,BRASS,out=d*side)
            if quality:
                for k in [-1,1]:
                    rect(p+d*reach*1.064*side+across*(k*s*.055)+Y*h*.506,across,Y,s*.009,h,cream,.66,BRASS,out=d*side)
                for k in range(4):
                    a=p+d*reach*1.009*side+Y*h*(.24+.3*(k//2))+across*s*(.258*(1-2*(k%2)))
                    star(a,.071*s,wax,gold,4,across*side,Y)
        rect(p+Y*(h+.009*s+i*.004),u,v,(.14 if i else 1.055)*s,(.97 if i else .14)*s,wrap,.58,BRASS,out=Y)
    q=p+Y*(h+s*.035)
    # A pair of full hollow satin loops with contrasting piping.
    for side in [-1,1]:
        d=u*side
        bow=[(0,0),(.12,.176),(.255,.257),(.37,.242),(.403,.164),(.362,.076),(.19,.023),(0,.024)]
        pts=[q+(d*x+Y*y+v*(.24*y*side))*s for x,y in bow]
        for j,(a,b) in enumerate(zip(pts,pts[1:])):
            off=v*(.083*s)
            face(a+off,b+off,b-off,a-off,wrap*(.88+.3*cos(j*2.32)),.38,BRASS,out=(a+b-q*2)*1.2-d*.16*s)
        if quality:
            for k in [-1,1]:tube([a+v*(k*.079*s) for a in pts],.009*s,cream,4,.61)
        point(q+v*.255*s+d*.13*s,(v+d*.49).unit(),(d-v*.49).unit(),.235*s,.093*s,wrap,wrap*.81,k=BRASS)
    gem(q+Y*.07*s,.126*s,wrap,.5,8,k=BRASS)
    if quality:
        for sign in [-1,1]:
            star(q+v*.118*s*sign+Y*.077*s,.098*s,cream,wax,6,-sign*u,Y,.94)
            shine(q+v*.14*s*sign+Y*.078*s,.42*s,amber*.37,.83)

def fir(p,height,radius,tiers,rich=True):
    s=height/12
    profile(p,[(0,radius*.17,bronze),(height*.25,radius*.13,brass),(height*.93,0,pine)],9,k=CLOTH)
    # Branches droop first, then curl up at the tip. The separate caps of
    # snow leave a dark fringe and occasional gashes of green below them.
    for j in range(tiers):
        t=j/tiers
        r=radius*(1-.982*t)**.84
        step=height/tiers
        y=height*.079+j*step*.86
        step=min(step,(height-y)*.44)
        count=int(12+6*(1-t)) if rich else 11
        b=p+Y*y
        profile(b,[(0,r*.73,pine*.67),(.25*step,r*.881,pine),(1.83*step,r*.38,leaf)],count,k=FIR)
        for k in range(count):
            a=(k+j*.52+rand(-.08,.08))*tau/count
            d,u=ray(a),ray(a+pi/2)
            length=r*rand(.93,1.1)
            width=r*3.74/count
            start=b+Y*rand(-.12*s,.26*s)
            tint=mix(pine,leaf,rand(.06,.67))
            def bough(rows,lift,colour,kind):
                # Average the two drooping shoulders at the spine. Split
                # the folded tips where snow curls back on itself.
                samples=[]
                normals=[]
                triangles=[]
                for i,(x,h,w,value) in enumerate(rows):
                    for m in [-1,0,1]:
                        q=start+d*(x*length)+u*(m*width*w)+Y*(step*(h-lift*abs(m))+.016*s)
                        samples.append((q,colour*(value*(1-.15*abs(m)+.048*m))))
                        normals.append([])
                    if not i: continue
                    for j in (3*i,3*i+1):
                        for cells in [(j-3,j,j+1),(j-3,j+1,j-2)]:
                            a,b,c=(samples[z][0] for z in cells)
                            n=(b-a).cross(c-a).unit()
                            if n[1]<0: n=-n
                            triangles.append((cells,n))
                            for z in cells: normals[z].append(n)
                for cells,n in triangles:
                    corners=[]
                    for z in cells:
                        q,col=samples[z]
                        smooth=sum((v for v in normals[z] if n.dot(v)>.58),O).unit()
                        corners.append(vert(q,col,smooth,k=kind))
                    tri(*corners)
            rise=rand(.03,.23)
            bough([(.13,1.78,.53,.57),(.56,.79,.97,.9),(.81,.35,1,1),
                   (.95,.26,.64,1.19),(1,rise+.2,.026,1.37)],.21,tint,FIR)
            for side in [-1,1]:
                for f in range(3 if rich else 2):
                    x=.61+.105*f
                    at=start+d*length*x+u*(width*.69*side)+Y*(.51-.17*f)*step
                    a1=at+u*width*.55*side-d*.06*length
                    a2=at+d*length*.173+u*width*.69*side-Y*step*.21
                    face(at,a1,a2,at+d*.11*length,tint*(1.13+.12*f),k=FIR,out=Y)
            if rng.random()<.72:
                white=mix(ice,snow,rand(.25,.95))
                bough([(.25,1.85,.42,.57),(.56,1.,.75,.89),(.798,.51,.82,1),
                       (.919,.423,.56,1.15),(.97,rise+.273,.08,1.07)],.17,white,SNOW)
            if not rich or (k+j)%2:
                a=start+d*length*.99+Y*rise*step
                color=choose([red,wax,amber,candy[1],ruby,gold])
                size=rand(.107,.204)*s if rich else .192*s
                line(a+Y*(size*2.55),a+Y*size,size*.058,brass,3)
                gem(a,size,color,.58,10 if rich else 7)
                gem(a+(Y*.58-Z*.79)*size,.185*size,cream,.93,4)
                if k%3==0: band(a,size*1.028,.06*size,cream,10,.72,Y,X)
                shine(a,size*2.07,color*.36,.1)
        if j%2==0 or not rich:
            turns=10 if rich else 7
            n=turns*(9 if rich else 7)
            pts=[]
            for i in range(n+1):
                a=tau*i/n
                q=b+ray(a)*(r*(1.019+.043*sin(3*a+.65*j)))+Y*step*(.51+.23*cos(a*turns+j))
                pts.append(q)
                if i<n:
                    color=candy[(i+2*j)%len(candy)]
                    rr=min(.072*s,r*.041) if rich else .082*s
                    gem(q,rr,color,1,5)
                    shine(q,rr*5.13,color*.48,.58)
            tube(pts,.021*s,gold,4,.74)
    peak=p+Y*height
    line(peak-Y*s*1.53,peak,.051*s,brass)
    for normal in [X,-X]:
        star(peak,1.03*s,cream,gold,5,normal,Y,.78)
        star(peak+Y*.002*s-normal[0]*Z*s*.083,.81*s,wax,amber,5,normal,Y,1)
    shine(peak,2.37*s,amber*.76,.87)
    shine(peak-Z*.19*s,.84*s,cream*.7,1)

def gifts():
    piece('Gift')
    parcel(O,.595,ruby,wax,.17,.845,1)
    lights('Gift')

def tree():
    piece('The festive fir')
    p=V(-12.6,-.84,8.1)
    profile(p,[(-17,2.86,night),(-1.22,3.29,sea),(-.88,4.35,brass),
               (-.43,4.54,blue),(-.22,4.67,gold),(-.16,4.69,slate),
               (.01,4.64,pearl),(.04,0,snow)],48)
    fir(p,12.58,3.92,10)
    for j in range(22):
        a=(j+rand(-.14,.14))*tau/22
        q=p+ray(a)*rand(3.78,4.06)+Y*.032
        size=rand(.59,1.06)
        aspect=rand(.84,1.51)
        parcel(q,size,choose([ruby,malachite,sea,berry]),choose([wax,gold,ice]),a,aspect)
        if j%4==1:
            parcel(q+Y*(size*aspect+.055),size*.64,red,gold,a+.42)
    # A much smaller sister of the great fir, at the way home.
    q=V(-4.4,0,-9.55).unit()*11.256
    fir(q,2.47,.70,6,False)
    for sign in [-1,1]:
        parcel(q+V(-.91,0,.419)*.78*sign,.41,malachite if sign<0 else berry,amber,.46,1.27)
    lights('Fir lights')

def onion(p,r,c,twist,detail=True):
    # Each pleat is raised at the seam. A narrow highlight travels up it.
    n=12 if detail else 8
    section=[(0,.62),(.11,.81),(.42,.994),(.65,1),(.88,.88),
             (1.11,.64),(1.32,.32),(1.56,.125),(1.78,.038)]
    prev=None
    for j,(h,w) in enumerate(section):
        row=[]
        for i in range(n*3):
            a=i*tau/(n*3)+twist*h
            d=ray(a)
            angle=i%3
            q=p+(d*w*(1 if angle==1 else .965)+Y*h)*r
            val=.79+.4*max(0,sun.dot(d))
            tint=c if i//3%2==0 else mix(c,brass,.13)
            if angle==0:tint=tint*.68
            if angle==1:tint=tint*1.26
            if j>4:tint=mix(tint,snow,(j-4)/4*.84)
            # Inclination of the rolled copper and the two sides of a rib
            # both matter to reflections especially near the crown.
            lo=section[max(0,j-1)]
            hi=section[min(j+1,len(section)-1)]
            u=ray(a+pi/2)
            along=Y+d*((hi[1]-lo[1])/(hi[0]-lo[0]))+u*(w*twist)
            normal=(u+d*((1-angle)*.19)).cross(along).unit()
            row.append(vert(q,tint*(.4*val+.6),normal,.18,ROOF))
        if prev:bridge(prev,row)
        prev=row
    if detail:
        for i in range(n):
            wire=[p+(ray((i+.32)*tau/n+twist*h)*w*1.011+Y*h)*r for h,w in section]
            tube(wire,.013*r,gold,3,.48)
    profile(p,[(-.072*r,.72*r,brass),(.016*r,.732*r,wax),(.056*r,.696*r,gold)],n)
    line(p+Y*r*1.71,p+Y*r*2.36,r*.032,gold,5,.65)
    gem(p+Y*r*1.85,.109*r,gold,.76,k=BRASS)
    if detail:
        star(p+Y*r*2.185,.247*r,wax,brass,6,X,Y,.79)
        shine(p+Y*r*2.185,.61*r,wax*.43,.89)

def chapel(p,r,c,twist,detail=True):
    # p is the spring of the dome.
    profile(p,[(y*r,w*r,t) for y,w,t in [
        (-8,.847,night),(-4,.84,slate),(-3,.83,brick),(-2.6,.825,brick),(-2.52,.866,snow),
        (-2.43,.89,snow),(-2.11,.61,sea),(-1.97,.64,gold),(-1.93,.68,pearl),
        (-1.79,.574,slate),(-.23,.564,snow),(-.11,.65,blue),(.0,.697,gold)]],12,rot=pi/12,
            k=(STONE,STONE,STONE,SNOW,SNOW,ROOF,BRASS,SNOW,STONE,STONE,ROOF,BRASS))
    for i in range(12):
        d=ray(i*pi/6)
        v=p+(-Y*1.56+d*.563)*r
        disk_window(v,d.cross(Y),r*.19,r*1.16,sea,.19,detail)
        if (i%5) or detail:disk_window(v+d*.018*r+Y*r*.063,d.cross(Y),r*.112,r*.961,amber,.91,detail)
        if detail:
            q=p+(-Y*2.56+d*.773)*r
            a=d.cross(Y)
            face(q-a*r*.217,q+Y*r*.47,q+a*r*.217,None,pearl)
            gem(q+Y*r*.176,.056*r,ruby,1,6)
            window(p+d*r*.828-Y*r*4.08,a,d,.256*r,.85*r,i%3==1,False)
    onion(p,r,c,twist,detail)

def pavilion(p,r,hue):
    # Open columned lanterns frame the square. Their copper tiles turn
    # to green at the edges; little beads hang from the scalloped eaves.
    n=8
    s=r/3
    profile(p,[(h*s,w*r,c) for h,w,c in [(-25,.77,night),(-5.5,.77,brick),
        (-2.1,.77,brick),(-1.76,.81,slate),(-1.54,.9,snow),(-1.23,.91,sea),
        (-.66,.99,blue),(-.32,1.064,gold),(-.14,1.081,pearl),(.05,1.08,snow),(.06,0,slate)]],n,rot=pi/n)
    for j in range(n):
        d=ray(j*tau/n)
        u=d.cross(Y)
        a=p+ray((j-.5)*tau/n)*.94*r
        b=p+ray((j+.5)*tau/n)*.94*r
        window(p+d*.719*r-Y*4.62*s,u,d,.89*s,2.09*s,j%3!=1)
        profile(a,[(h*s,w*s,c) for h,w,c in [(0,.29,blue),(.49,.24,brass),(.53,.265,gold),
                (.58,.209,ruby),(2.82,.16,brick),(2.89,.181,wax),(3.01,.232,ice),
                (3.13,.312,pearl),(3.51,.34,blue)]],8)
        for shift in [-.12,.12]:
            line(a+Y*.53*s+(d*.165+u*shift)*s,a+(d*.144+u*.091*(1 if shift>0 else -1))*s+Y*2.92*s,.023*s,wax,4,.64)
        q=mix(a,b,.5)
        pts=[q+(u*cos(i*pi/12)+Y*sin(i*pi/12)*.825)*(r*.336)+Y*2.38*s for i in range(13)]
        tube(pts,.091*s,ice,5)
        beads(a+Y*2.88*s,b+Y*2.88*s,.96*s,9,.064*s)
        if j%2==1:
            line(q+Y*2.09*s,q+Y*1.58*s,.024*s,gold)
            star(q+Y*1.36*s,.376*s,cream,gold,6,u,Y,1)
            shine(q+Y*1.36*s,.93*s,amber*.53,.6)
    profile(p,[(h*s,w*r,c) for h,w,c in [(3.18,.98,blue),(3.37,1.067,gold),(3.54,1.16,pearl),
            (3.72,1.14,snow),(4.07,.751,hue),(4.57,.57,hue),(4.65,.54,brass),
            (4.92,.41,wax),(5.14,.46,snow)]],n,rot=pi/n,
            k=(BRASS,SNOW,SNOW,ROOF,ROOF,BRASS,BRASS,SNOW))
    for i in range(n):
        d=ray((i+.5)*tau/n)
        a=p+d*r*1.14+Y*3.63*s
        b=p+d*r*.417+Y*4.91*s
        line(a,b,.088*s,snow,5)
    onion(p+Y*5.06*s,1.58*s,hue,.38)
    # Brass drum and suspended candle in the middle of the pavilion.
    profile(p,[(0,.67,bronze),(.28,.68,gold),(.5,.32,blue),(.64,.49,amber),(.72,.41,cream)],12)
    lantern(p+Y*.695,2.14*s)

def ensemble():
    piece('Snow square')
    pavilion(V(13.58,-.46,8.76),3.53,ruby)
    pavilion(V(-14.3,-1.71,17.32),3.36,malachite)
    for side in [-1,1]:
        pavilion(V(side*16.1,-2.08,-11.33),2.68,gold if side==1 else sea)
        # Gate towers to the sides of the great clock.
        b=V(side*9.65,1.73,26.32)
        block(b-Y*10.16,4.44,23.7,4.44,brick*.87)
        for sign in [-1,1]:
            block(b+X*1.94*sign-Z*2.25-Y*.68,.24,4.63,.26,snow)
        for k in range(-1,2):window(b+X*1.04*k-Z*2.24-Y*2.12,X,-Z,.61,2.6,True)
        block(b+Y*1.781,4.81,.34,4.81,snow)
        spire(b+Y*1.944,2.98,6.85,sea,8)
        star(b+Y*9.27,.62,gold,red)
        shine(b+Y*9.27,1.72,amber*.56,.77)
        # Three graceful garlands sweep away from the clock without crossing
        # its face. The dark gaps are as important as the bulbs at night.
        for y in [0,.8]:
            a=V(side*4.36,4.14+y,25.97)
            beads(a,b-Z*2.17+Y*1.3,.92+y*.46,19,.096)
        a=V(side*9.65,3.42,24.14)
        beads(a,V(13.58,3.41,8.76) if side==1 else V(-14.3,2.13,17.32),1.83,31,.112)
        # A crenellated wall along the far bank.
        center=V(side*13.37,-9.89,30.63)
        block(center,19.17,19.3,2.2,brick*.78)
        block(center+Y*9.55,19.2,.36,2.43,snow)
        for j in range(-7,8):
            q=center+X*(j*1.265)+Y*9.73
            block(q+Y*.38,.89,.76,1.89,brick)
            block(q+Y*.85,.96,.18,2.03,pearl)
            window(q-Y*3.91-Z*1.12,X,-Z,.46,2.57,j%4==1,False)
    # Copper domes silhouetted against the pale eastern sky.
    for j,(x,z,y,r,c) in enumerate([
        (-18.72,30,7,2.47,ruby),(-15.1,32,4.4,1.76,malachite),(-21.61,32,4.17,1.92,wax),
        (17.5,32.3,6.56,2.14,gold),(20.8,29.83,4.32,1.62,malachite),
        (23.3,34.6,8.23,2.11,ruby),(14.3,34.4,3.58,1.62,blue),
        (-3.44,-26.55,5.5,2.2,sea),(0,-30.66,8.3,3.52,ruby),(3.43,-26.48,5.39,2.28,malachite),
        (-6.73,-29.58,7.43,1.78,gold),(6.77,-29.86,7.41,1.78,gold),
        (-28.6,2.71,5.4,2.17,sea),(28.6,-.9,4.74,2.32,ruby)]):
        chapel(V(x,y,z),r,c,.61 if j%2 else -.46)
    lights('Chimes and candles')

def house(p,u,d,w,h,layer):
    # p is the ridge's projection at snow-gutter level. Only the window
    # faces seen from the dial are painted. Fewer small details in the mist.
    dep=w*rand(.64,.89)
    c=choose([blue,sea,berry,brick,bronze,slate])
    shadow=mix(night,c,.58 if layer<2 else .25)
    wall=mix(c,night,min(1,.27+.12*layer))
    bottom=Y*19
    block(p-bottom*.5,w,19,dep,wall,u,d)
    front=p-d*(dep*.5+.03)
    c=choose([ice,snow,slate])
    snowcap=mix(c,blue,min(.9,layer*.16))
    if layer==0 or rng.random()<.78:
        # Pitched roofs: alternate which side presents its gable.
        if rng.random()<.52:a,b,span,run=u,d,w,dep
        else:a,b,span,run=d,u,dep,w
        ridge=p+Y*h
        for side in [-1,1]:
            base=p+b*side*(run*.53)
            apex=ridge+b*side*(run*.53)
            face(base-a*(span*.536),base+a*(span*.536),apex,None,shadow)
            x=p+a*(side*span*.556)
            e=b*run*.561
            tint=snowcap*(.76+.32*max(0,a.dot(sun)*side))
            face(x-e,x+e,ridge+e,ridge-e,tint,k=SNOW,out=Y)
            if layer<2:rect(x-Y*.064,b,Y,run*1.126,.155,snowcap,k=SNOW)
        # Recessed gable lights and little dormers break the roof silhouettes.
        light=mix(wax,peach,(.17*layer))
        glow=light*(1-layer*.118)
        if b==d:
            q=p-d*run*.541
            r=min(h*.208,.56)
            plane(q+Y*h*.386,r*1.22,slate,12,0,u,Y)
            plane(q+Y*h*.386-d*.031,r,glow,12,.8,u,Y,k=WINDOW)
            for side in [-1,1]:
                stroke(q+u*span*.526*side,q+Y*h,.16,snowcap*1.26,-d,k=SNOW)
            if layer<3:
                for x,y in [(u,Y),(Y,u)]:
                    rect(q+Y*h*.386-d*.064,x,y,.067,r*2,shadow)
        else:
            for side in [-1,1]:
                q=p+u*w*.24*side-d*span*.44+Y*h*.214
                rise=min(1.17,h*.382)
                rect(q+Y*rise*.5,u,Y,1.02,rise,shadow)
                top=q+Y*rise
                peak=top+Y*.45
                face(top-u*.52,top+u*.52,peak,None,shadow)
                for k in [-1,1]:
                    edge=top+u*.625*k
                    face(edge-d*.075,peak-d*.075,peak+d*1.86,edge+d*1.86,snowcap*(.95+.26*k),k=SNOW,out=Y)
                    face(edge,edge+d*1.64,edge+d*1.64-Y*rise,edge-Y*rise,shadow)
                rect(q+Y*rise*.595-d*.038,u,Y,.63,rise*.681,glow,.86,WINDOW)
                rect(q+Y*rise*.583-d*.049,u,Y,.053,rise*.71,shadow)
        if layer<3:
            # A copper chimney, snow on its cap.
            q=p+u*w*.23+d*dep*.17+Y*h*.88
            block(q,.455,h*1.014,.62,shadow,u,d)
            block(q+Y*h*.536,.53,.16,.69,snowcap,u,d,k=SNOW)
    else:
        profile(p,[(0,w*.668,shadow),(.19*h,w*.61,snowcap),(.968*h,w*.23,snowcap),(h,0,ice)],8,rot=.393,k=SNOW)
    cols=max(3,int(w/1.22))
    rows=[4,4,3,2,2][layer]
    for floor in range(rows):
        for j in range(cols):
            x=((j+.5)/cols-.5)*w*.928
            q=front+u*x-Y*(1.82+floor*1.88)
            lit=rng.random()<.64
            if not lit and layer>1:continue
            # Distant windows are fewer, cooler and less radiant.
            bulb=choose([amber,peach,wax,amber,cream]) if layer<2 else choose([peach,ice,amber,wax])
            light=bulb*rand(.66,1) if lit else ink
            if layer==0 and floor==0:
                window(q,u,-d,.58,1.16,lit)
            else:
                rect(q+Y*.54,u,Y,.579,1.076,light*(1-.109*layer),(.83 if lit else 0),WINDOW)
                if layer<2:
                    rect(q+Y*.55-d*.022,u,Y,.055,1.1,shadow)
                    rect(q+Y*.72-d*.024,u,Y,.59,.056,shadow)
                    rect(q-d*.047,u,Y,.83,.083,snowcap,k=SNOW)
                    if lit and j%3==0: shine(q+Y*.54-d*.07,.93,bulb*.24)
    if not layer:
        rect(front-Y*.26,u,Y,w+.13,.35,snowcap,k=SNOW)
        if rng.random()<.52:
            beads(front-u*w*.47-d*.1-Y*.37,front+u*w*.47-d*.1-Y*.37,.37,20,.075)

def city():
    piece('The snowy town')
    for layer,(radius,n) in enumerate([(20,15),(28,23),(38,31),(51,42),(63,53)]):
        for i in range(n):
            a=tau*(i+.213*layer+.042)/n
            center=ray(a)*(radius+rand(-.68,.68))
            x,_,z=center
            # Leave the square, fir and domes clear of the nearest roofline.
            if layer==0 and (z>6 or (abs(x)>13 and z< -6)):continue
            if layer==1 and (z>19 or (abs(x)<12 and z< -18) or abs(z)<4):continue
            altitude=rand(-8.9,-5.67) if not layer else rand(-5.48,2.63)+layer*.53
            p=center+Y*altitude
            angle=a+rand(-.14,.14)
            w=tau*radius/n*rand(.815,1.028)
            if layer>=2 and rng.random()<.20:
                chapel(p+Y*rand(3,6.4),rand(1.08,2.0),choose([brass,ruby,malachite,slate]),.61,False)
            else:
                house(p,ray(angle+pi/2),ray(angle),w,rand(1.52,4.32),layer)
    # Tall flecks of silhouette on the outer ridges, alternately a steeple
    # or a rounded onion. The quiet gap in the middle frames the star.
    for j in range(21):
        a=tau*(j+.5)/21
        if abs(sin(a))<.31:continue
        p=ray(a)*rand(65,72)+Y*rand(5,10)
        r=rand(1.14,2.21)
        if j%3==1:
            chapel(p,r,choose([gold,malachite,ruby]),.44,False)
        else:
            profile(p,[(-18,r*.85,night),(-.43,r*.85,slate),(0,r*.95,snow)],8)
            spire(p,r,rand(4.52,8.37),choose([blue,malachite]),8,False)
            for k in range(4):
                d=ray(a+(k-1.5)*.76)
                rect(p-d*r*.865-Y*1.72,d.cross(Y),Y,.42,1.85,amber*.786,.76,WINDOW)
    # The last street recedes into the haze.
    plane(-Y*14.9,76,night,76)
    lights('Window light')

def night_sky():
    piece('@Night')
    # Low winter twilight with a broad curtain of blue-green auroral light.
    top,horizon,shimmer=rgb('060d29'),rgb('6765ae'),rgb('0b97aa')
    last=None
    for j in range(55):
        a=pi*(j/54-.5)
        h=sin(a)
        row=[]
        for i in range(112):
            b=tau*i/112
            p=ray(b)*cos(a)+Y*h
            base=mix(top,rgb('192965'),max(0,1-abs(h-.18)*1.35))
            base=mix(base,horizon,exp(-((h-.035)*4.57)**2)*.86)
            base=mix(base,rgb('ff8a92'),exp(-((h-.018)*10.6)**2)*(.17+.094*cos(6*b)))
            stream=.32+.11*sin(b*4)+.072*cos(7*b+.6)+.028*sin(13*b)
            glint=(.48+.21*cos(b*2)+.17*sin(13*b)+.095*cos(17*b))*exp(-((h-stream)*8.42)**2)
            col=mix(base,shimmer,.47*glint)
            if h<0:col=mix(col,rgb('20295d'),min(1,-h*3.3))
            row.append(vert(p*90,col,Y,1))
        if last: bridge(last,row)
        last=row

if __name__=='__main__':
    dial()
    lights('Clock lights')
    clock()
    ensemble()
    tree()
    gifts()
    hands()
    city()
    night_sky()
    write(Path(__file__).resolve().parents[1]/'Mod/Places/midnight.bin')
