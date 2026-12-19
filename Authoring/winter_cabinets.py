"""Blender --background --factory-startup --python Authoring/winter_cabinets.py
The scene is built in metres in the local frame of each interactive case.
Repeated parts are instanced by EstateCabinets. The named groups are pivots.
"""
from pathlib import Path
from math import sin, cos, pi, tau, sqrt
import sys
import struct
import zlib
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parent))
import keepsake as k
from keepsake import v, X,Y,Z,O, rod, spun, box, beam, ball, star, radial, rand

k.OUT=k.OUT.with_name('WinterCabinets.glb')
k.PAINT.update({
    'walnut':('160e1f','683329','8b4126'), 'caramel':('5e2216','cc7534','ec8532'),
    'velvet':('250f1d','951533','c3202c'), 'satin':('26113c','964479','cf3c56'),
    'lapis':('08132a','204277','466682'), 'aqua':('063440','5ac7cb','badaaf'),
    'frost':('1a4280','81d1f3','ecf8fd'), 'sugar':('ac6953','ffedc7','ffe6aa'),
    'ruby':('470f18','c51f29','ee4c17'), 'ink':('050615','1e2636','403b49'),
    'pearl':('755153','f3d9b5','fbe6c4'), 'ochre':('5b2112','ed9a3e','ffbe47'),
})
# Four kinds of relief. The second UV set is projected in metres on import.
groups=[['wood','log','walnut','caramel'],['velvet','jade','lapis','pine','satin','plum','red','teal','ruby'],
        ['gold','brass','iron','cream','ochre']]
families=[next((i for i,g in enumerate(groups) if key in g),3) for key in k.PAINT]


def textures():
    def png(pixels):
        def chunk(tag,data):
            return struct.pack('>I',len(data))+tag+data+struct.pack('>I',zlib.crc32(tag+data))
        h,w,n=pixels.shape
        raw=b''.join(b'\0'+row.tobytes() for row in np.uint8(np.clip(pixels,0,255)))
        return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2 if n==3 else 6,0,0,0))+chunk(b'IDAT',zlib.compress(raw,8))+chunk(b'IEND',b'')
    rng=np.random.default_rng(482)
    n=512
    y,x=np.mgrid[:n,:n]/n
    a,b=tau*x,tau*y
    noise=lambda:rng.normal(0,1,x.shape)
    knot=np.cos(3*b+np.sin(a))+np.sin(9*b+2*np.cos(a))
    walnut=13*np.sin(13*b+knot)+6*np.sin(46*b+knot*3)+4*noise()
    # Woven diamond jacquard with embroidered rosettes.
    u=(x*5+.5)%1-.5
    t=(y*5+.5)%1-.5
    r=np.hypot(u,t)
    theta=np.arctan2(u,t)
    silk=6*np.sin(96*(a+b))+5*np.sin(96*(a-b))+5*np.cos(10*a)
    silk+=24*(np.abs(abs(u)+abs(t)-.47)<.018)+20*(abs(r-.2-.055*np.cos(8*theta))<.022)+28*(r<.041)
    metal=np.cos(90*b+np.sin(a*5))*3+4*noise()+8*np.cos(5*b)+12*(abs(np.sin(7*a)*np.cos(7*b))>.9)
    ice=2.5*noise()+7*np.sin(3*a+np.sin(5*b))+5*np.sin(5*(a-b))+.9*np.abs(np.cos(13*a+np.sin(6*b)))**12
    grain=np.block([[walnut,silk],[metal,ice]])
    colour=png(np.stack([128+grain,128+grain,128+grain*.91],axis=2))
    dy,dx=np.gradient(grain)
    normal=png(np.stack([128-2*dx,128+2*dy,255+dx*0,255+dx*0],axis=2))
    reflect=[]
    for key,i in zip(k.PAINT,families):
        metal,gloss=[(9,98),(3,69),(155,165),(4,104)][i]
        if key in ('ice','aqua','frost'):gloss=196
        if key=='snow':gloss=40
        reflect.extend([[[metal,0,0,gloss]]*8]*8)
    return colour,normal,png(np.array(reflect))


def begin(name,reach=.17):
    global m
    m=k.m=k.Part(name)
    m.reach=reach
    return m


def arc(a):
    return X*cos(a)+Y*sin(a)


def ring(c,r,width,paint='gold',z=.01,n=40):
    spun(paint,c,[(-z,r-width),(-z,r),(.35*z,r),(z,r-width*.22),(z,r-width),(-z,r-width)],n,Z,X,False)


def stud(c,r=.026,paint='light',halo=0):
    ball(paint,c,r,r,r*.84,8,4)
    if halo:
        m.lights.append([*(c+Z*r),halo])
        if len(m.special)<12:m.special.append([*c,halo*1.65])


def strand(p,pts,r):
    for a,b in zip(pts,pts[1:]):
        rod(p,a,b,r,n=6)


def pane(p,c,w,h,d,b=.016):
    # Chamfered relief panel with a raised face and eased corners.
    b=min(b,w*.2,h*.2,d*.39)
    def points(inset,z):
        a,e=w*.5-inset,h*.5-inset
        q=min(a*.5,e*.5,b*1.7)
        return [c+v(x,y,z) for x,y in [(a,e-q),(a-q,e),(-a+q,e),(-a,e-q),(-a,-e+q),(-a+q,-e),(a-q,-e),(a,-e+q)]]
    loops=[points(b,-d/2),points(0,b-d/2),points(0,d/2-b),points(b,d/2)]
    m.face(p,loops[0],-Z)
    m.face(p,loops[-1],Z)
    for front,back in zip(loops,loops[1:]):
        for j in range(8):
            a=front[j]-front[j-1]
            m.face(p,[front[j-1],front[j],back[j],back[j-1]],a.cross(Z))


def holly(c,w=1):
    for j in [-1,1]:
        for i in range(3):
            d=v(j*(.7+.15*i),.74-i*.55,.15).normalized()
            a=c+d*(.17*w)
            b=d.cross(Z)*(.044*w)
            outline=[c,c+d*.064*w+b,a-d*.054*w+b*.68,a,a-d*.054*w-b*.68,c+d*.064*w-b]
            for t in range(6):
                m.face('leaf' if i%2 else 'pine',[outline[t-1],outline[t],c+d*(.09*w)+Z*.032*w],Z)
            rod('gold',c+Z*.028*w,a,.003*w,n=4)
    for j in range(3):
        stud(c+(.032*arc(j*tau/3)+.041*Z)*w,.031*w,'berry')


def fluted(c,h,r,p='jade'):
    spun(p,c,[(0,r*1.12),(.08*h,r),(.19*h,r*.81),(.79*h,r*.8),(.91*h,r),(h,r)],12)
    for frac,w in [(0,1.28),(.1,1.1),(.79,.97),(.87,1.07),(.95,1.29)]:
        rod('gold',c+Y*frac*h,c+Y*(frac+.033)*h,w*r,n=14)
    for j in range(-2,3):
        pt=c+radial(j*.61)*r*.8
        rod('brass',pt+Y*h*.2,pt+Y*h*.76,.065*r,n=5)


def lamp(c,s=1):
    def turn(p,profile):
        spun(p,c,[(a*s,b*s) for a,b in profile],8)
    turn('brass',[(-.19,.014),(-.14,.069),(-.115,.097),(-.095,.074)])
    turn('pane',[(-.1,.065),(.087,.09)])
    turn('iron',[(.082,.107),(.115,.11),(.19,.026)])
    turn('gold',[(.102,.116),(.116,.116)])
    for j in range(8):
        d=radial(j*tau/8)
        rod('brass',c+(d*.07-Y*.105)*s,c+(d*.091+Y*.11)*s,.006*s,n=5)
    stud(c+Y*.19*s,.027*s,'gold')
    m.lights.append([*(c+Z*.086*s),.41*s])
    m.special.append([*c,.52*s])


def cabin(c,w,p='red'):
    def pt(x,y,z=0):
        return c+v(x,y,z)*w
    box('log',pt(0,.31),w*.89,.62*w,.52*w)
    for i in range(6):
        box(p,pt(0,.063+i*.095),w*.91,w*.087,w*.533)
    for z in [-.26,.26]:
        m.face('wood',[pt(-.48,.57,z),pt(.48,.57,z),pt(0,1.01,z)],Z*z)
    for j in [-1,1]:
        beam('walnut',pt(0,1.009),pt(.57*j,.494),.115*w,w*.745)
        beam('snow',pt(.014*j,1.077),pt(.59*j,.559),.111*w,w*.804)
        beam('cream',pt(0,1.017,.38),pt(.569*j,.502,.38),.022*w,.024*w)
        for i in range(4):
            stud(pt((.05+i*.147)*j,.952-i*.136,.402),.021*w,'light',.12*w if i==2 else 0)
        q=pt(.265*j,.32,.266)
        pane('wood',q,.246*w,.295*w,.063*w)
        pane('pane',q+Z*.028*w,.18*w,.21*w,.032*w)
        box('log',q+Z*.047*w,.016*w,.23*w,.017*w)
        box('log',q+Z*.047*w,.18*w,.018*w,.022*w)
        ball('snow',q+v(0,-.133,.044)*w,.143*w,.036*w,.078*w,8,4)
        m.lights.append([*(q+Z*.065*w),.4*w])
    box('wood',pt(0,.192,.279),.215*w,.416*w,.061*w)
    box('jade',pt(0,.182,.31),.164*w,.364*w,.034*w)
    stud(pt(-.055,.165,.333),.018*w,'gold')
    stud(pt(0,.731,.274),.08*w,'pane',.24*w)
    ring(pt(0,.731,.314),.093*w,.019*w,'brass',.022*w,18)
    box('log',pt(.296,.91,-.124),.126*w,.42*w,.15*w)
    box('snow',pt(.296,1.12,-.124),.17*w,.052*w,.177*w)
    ball('snow',pt(0,1.076),.087*w,.064*w,.432*w,9,6)


def wheel(name,r,n,inner=.64):
    begin(name,.05)
    ring(O,.9*r,(.9-inner)*r,'brass',r*.067,48)
    ring(Z*r*.069,.819*r,.028*r,'gold',.006,48)
    for i in range(n):
        a=arc(i*tau/n)
        box('gold',a*.916*r,.164*r,.86*pi*r/n,.111*r,a,Z.cross(a))
    for j in range(6):
        a=arc(j*pi/3)
        beam('brass',a*.16*r,a*(inner+.04)*r,.099*r,.084*r)
        stud(a*.753*r+Z*.058*r,r*.038,'gold')
    rod('walnut',-Z*.08*r,Z*.12*r,r*.27,n=18)
    stud(Z*.133*r,r*.145,'gold')


def arch(c,r,thick,paint='velvet',rise=1):
    for i in range(24):
        a,b=pi*i/24,pi*(i+1)/24
        def pt(theta,radius,z):
            return c+v(radius*cos(theta),rise*radius*sin(theta),z)
        for lo,hi,p,z in [(0,thick,paint,0),(0,.015,'gold',.017),(thick-.017,thick,'gold',.017)]:
            f=lambda t,x:pt(t,r+x,z)
            m.face(p,[f(a,lo),f(a,hi),f(b,hi),f(b,lo)],Z)
        for d in [0,thick]:
            m.face('brass',[pt(a,r+d,-.09),pt(a,r+d,.016),pt(b,r+d,.016),pt(b,r+d,-.09)],arc(a)*(1 if d else -1))
        if i%2==0:stud(pt(a+.064,r+thick*.5,.028),thick*.17,'light',thick*1.38)


def drums():
    begin('Bandstand')
    c=v(0,-1.19,-.72)
    # A clockwork music box on an octagonal foot.
    spun('walnut',c,[(0,.605),(.047,.61),(.08,.553),(.19,.546),(.214,.52)],32)
    for y,r in [(.046,.613),(.19,.563)]:
        rod('gold',c+Y*y,c+Y*(y+.022),r,n=32)
    for sign in [-1,1]:
        p=c+v(sign*.664,.012,-.16)
        fluted(p,2.47,.081,'velvet')
        lamp(p+v(0,1.47,.16),.85)
        rod('brass',p+Y*1.591,p+v(0,1.591,.169),.017)
        holly(p+v(0,2.28,.086),.92)
        for i in range(5):
            top=p+v(-sign*(.037*i),2.43+.056*i,-.037)
            bot=p+v(-sign*(.037*i),1.67+.16*i,-.037)
            rod('red' if i%2 else 'velvet',bot,top,.051,n=8)
            stud(bot,.049,'gold')
    arch(c+v(0,2.44,-.139),.599,.135,'jade',.9)
    stud(c+v(0,3.035,-.089),.123,'velvet')
    star('gold',c+v(0,3.032,.033),.15,8)
    begin('March drum')
    for i in range(32):
        a=i*tau/32
        p=radial(a)*.559
        d=Y.cross(radial(a))
        for j in [-1,1]:
            beam('gold',p-Y*.049,p+Y*.049+d*.046*j,.012,.015,radial(a))
        stud(p,.017,'light' if i%2 else 'berry')
    begin('Cymbal')
    spun('gold',O,[(-.032,.034),(-.027,.056),(-.009,.11),(.005,.215),(.016,.217),(.005,.115),(.046,.035)],32)
    rod('walnut',-Y*.058,Y*.065,.016)
    stud(Y*.06,.035,'berry')
    begin('Compass')
    ring(O,.635,.12,'walnut',.046,56)
    for a in [.533,.637]:ring(Z*.05,a,.021,'gold',.011,56)
    for i in range(24):
        a=i*tau/24
        c=arc(a)
        star('gold' if i%3 else 'pane',c*.586+Z*.051,.043,4)
        if i%3==0:
            stud(c*.58+Z*.071,.017,'light',.14)
            star('gold',c*.68,.084,4)
    holly(v(0,-.594,.089),1.46)
    for sign in [-1,1]:
        for i in range(3):
            top=v(sign*(.39+i*.086),-.443,.002)
            b=top-Y*(.33-.047*i)
            rod('brass',top,b,.009)
            star('gold',b,.062,5)


def silk():
    begin('Loom')
    for sign in [-1,1]:
        x=sign*.495
        p=v(x,-1.117,-.406)
        fluted(p,1.08,.086,'walnut')
        fluted(p+Y*1.069,1.015,.046,'jade')
        rod('gold',p+Y*2.01,p+Y*2.126,.027)
        lamp(p+Y*2.21,.66)
        for i,pig in enumerate(['ruby','aqua','ochre']):
            at=p+Y*(1.154+.202*i)
            rod(pig,at,at+Y*.144,.084,n=20)
            for j in range(6):rod(pig if j%2 else 'brass',at+Y*.024*j,at+Y*(.024*j+.004),.086,n=14)
            for h in [0,.143]:rod('walnut',at+Y*h,at+Y*(h+.017),.102,n=18)
        beam('brass',p+Y*.371,v(0,-.519,-.275),.058,.071)
        holly(v(x,.90,-.291),.69)
    pane('jade',v(.016,-.77,-.241),1.216,.651,.585,.043)
    for j in range(3):
        c=v(.016,-.556-.21*j,.071)
        pane('walnut',c,1.129,.193,.062)
        pane('wood',c+Z*.029,1.018,.125,.032)
        pane('brass',c+Z*.055,.176,.067,.022)
        stud(c+Z*.074,.032,'gold')
    for y in [-1.064,-.454,.129]:
        pane('walnut',v(.015,y,-.231),1.252,.069,.668)
        # Only the nosing is gilt, leaving a dark surface under the parcel.
        pane('gold',v(.015,y+.014,.097),1.255,.018,.036)
        pane('jade',v(.015,y+.035,-.231),1.175,.008,.612)
    # Bent-wire guide and wrapped machine feet.
    strand('brass',[v(-.49,.919,-.43),v(-.35,1.091,-.43),v(.35,1.091,-.43),v(.49,.919,-.43)],.027)
    for j in range(9):
        x=(j-4)*.085
        stud(v(x,1.091,-.398),.021,'light',.106)
    wheel('Winder',.143,14)
    # Broad silk loops, each a continuous folded double-sided ribbon with a gilt selvedge.
    for i,col in enumerate(['ruby','aqua','gold']):
        begin('Bow'+str(i),.08)
        for sign in [-1,1]:
            for back in (False,True):
                rows=[]
                for j in range(21):
                    a=j*tau/20
                    x=(1-cos(a))*(.128 if back else .113)
                    c=v(sign*x,.079*sin(a)+x*.47,-.05-.26*x if back else x*.37)
                    b=v(-sign*.17,.24*sin(a),1).normalized()*(.042+.011*sin(a))
                    rows.append([c-b,c+b])
                for (a,b),(d,e) in zip(rows,rows[1:]):
                    n=(d-a).cross(b-a)
                    m.face(col,[a,b,e,d],n)
                    m.face(col,[a,b,e,d],-n)
                    if not back:rod('cream',b,e,.0035,n=4)
            a=O
            for j in range(1,10):
                u=j/9
                c=v(sign*(.145*u+.028*sin(u*tau)),.051*sin(u*pi)-.168*u,.17*u+.012)
                beam(col,a,c,.051,.015)
                a=c
        ball(col,O,.062,.051,.072)
        stud(Z*.076,.026,'light')
    begin('Haberdashery')
    # Cotton swatches, tailor's shears and twine at the central work counter.
    for sign in [-1,1]:
        c=v(-3.12+sign*.874,.032,-.58)
        for i,col in enumerate(['jade','red','cream','satin']):
            pane(col,c+Y*(.029+i*.065),.394,.062,.334,.024)
        rod('gold',c+v(0,.26,-.022),c+v(0,.59,-.022),.018)
        rod('pine',c+v(0,.31,-.022),c+v(0,.527,-.022),.112,n=24)
        for h in [.28,.525]:rod('brass',c+v(0,h,-.022),c+v(0,h+.026,-.022),.128,n=20)
        for j in range(9):rod('jade',c+Y*(.318+j*.023)-Z*.022,c+Y*(.331+j*.023)-Z*.022,.117,n=16)
        holly(c+v(0,.147,.201),.95)
    for off in [-1,1]:
        c=v(-3.12+off*.1,.097,-.695)
        ring(c,.099,.024,'brass',.016)
        beam('gold',c+Y*.062,c+v(-off*.21,.293,0),.028,.016)
    stud(v(-3.12,.264,-.672),.028,'gold')


def sweets():
    begin('Patisserie')
    # A matching fretted pediment over the three existing bells.
    for j in range(3):
        b=v(5.01-j*.92,1.312,-.512)
        arch(b,.367,.081,'velvet',.59)
        holly(b+Y*.253+Z*.035,.76)
        star('gold',b+v(0,-.085,.022),.091,6)
        for s in [-1,1]:stud(b+X*.285*s,.031,'light',.167)
    for s in [-1,1]:
        fluted(v(4.09+s*1.56,-1.02,-.568),2.224,.077,'walnut')
    for typ,col in enumerate(['velvet','jade']):
        begin('Stocking'+str(typ),.11)
        # Scalloped cuff, turned heel and sewn snow star.
        rod(col,-Y*.302,-Y*.042,.096,.118,n=14)
        ball(col,v(.026,-.318,0),.121,.111,.099,12,7)
        ball(col,v(.117,-.344,0),.136,.083,.09,12,6)
        ball('snow',v(.203,-.344,0),.077,.076,.089)
        ball('cream',v(-.049,-.329,0),.056,.074,.092)
        rod('snow',-Y*.092,O,.125,n=16)
        for i in range(12):
            ball('snow',radial(i*tau/12)*.103-Y*.078,.036,.038,.032,6,4)
        for j in range(6):
            a=arc(j*pi/3)
            beam('cream',v(0,-.205,.111),v(0,-.205,.111)+a*.067,.01,.007)
        stud(v(0,-.203,.117),.02,'gold')
        holly(v(0,-.044,.124),.59)
    # Retain the random sequence of the subsequent cabinets in this atlas.
    for _ in range(2*2*71*2):rand(0,1)


def mail():
    begin('Postmaster')
    c=v(0,.621,-.008)
    # Snow ledge, dual chutes with acanthus trim, airmail diagonal inlay.
    for j in [-1,1]:
        p=v(j*.689,-1.325,-.014)
        fluted(p,1.962,.073,'jade')
        lamp(p+Y*2.237,.91)
        arch(v(j*.451,.189,.027),.108,.042,'lapis',.71)
        holly(v(j*.548,.522,.074),.785)
        for i in range(5):
            q=v(.532*j,-1.046+.26*i,.023)
            star('gold',q,.062,4)
            stud(q+Z*.02,.018,'light',.109)
        for n in range(3):
            a=v(j*(.164+.092*n),-.291,.035)
            b=a+v(.131*j,.145-.034*n,.019)
            rod('gold',a,b,.041,.006,n=9)
    pane('walnut',c,1.65,.097,.229)
    pane('snow',c+v(0,.062,0),1.68,.061,.24)
    for i in range(15):
        p=c+v((i-7)*.111,.072,.089)
        ball('snow',p,.086,.036+.028*sin(i*1.79)**2,.06,7,4)
        if i%2:rod('ice',p,p-Y*rand(.081,.153),.021,.001,n=6)
    for i in range(14):
        a=v(-.428+i*.064,.216,.002)
        beam('cream' if i%2 else 'jade',a,a+v(.034,.045,0),.046,.028)
    ring(v(0,-.278,.05),.125,.032,'brass',.017)
    stud(v(0,-.278,.047),.099,'velvet')
    star('gold',v(0,-.125,.136),.076,6)
    pane('walnut',v(0,-1.278,-.029),1.589,.156,.26)
    pane('gold',v(0,-1.227,-.018),1.571,.026,.26)
    begin('Letter flap')
    pane('brass',v(0,-.071,0),.897,.142,.033,.01)
    pane('jade',v(0,-.069,.019),.84,.101,.017)
    for i in range(7):star('gold',v((i-3)*.113,-.069,.033),.034,4)
    begin('Quills')
    for i in range(6):
        a=v(0,.074-i*.029,0)
        b=v(.513-i*.055,.387-i*.114,.023)
        prev=None
        for j in range(14):
            u=j/13
            p=a.lerp(b,u)+Y*(.072*sin(u*pi))+Z*(.028*sin(u*pi))
            w=(.056-.003*i)*(.12+.88*sin(u*pi)**.7)
            l=p+Y*w-Z*.01
            r=p-Y*w-Z*.01
            if prev:
                old,t,h=prev
                for up,down,ink in [(t,l,'snow'),(h,r,'pearl')]:
                    pts=[old,up,down,p]
                    for f in [Z,-Z]:m.face(ink,pts,f)
                rod('gold',old,p,.004,n=4)
            prev=p,l,r
        stud(a+Z*.029,.031,'gold')
    begin('Sorting desk')
    # The reading desk and lamp face across the aisle, towards the post boxes.
    for i in range(5):
        p=v(.723,-.168+i*.046,6.469)
        pane(['velvet','wood','cream','jade','walnut'][i],p,.402,.043,.526)
        for sign in [-1,1]:box('gold',p+v(0,0,.159*sign),.407,.036,.013)
    lamp(v(.723,.221,6.469),1.08)
    for j in range(6):
        # File drawers below the hanging letters on the opposite shelf.
        p=v(4.72,-1.117,1.941+j*.745)
        pane('walnut',p,.12,.249,.635)
        box('brass',p-X*.066,.02,.091,.286)
        box('pearl',p-X*.078,.014,.062,.241)
        rod('gold',p-X*.065-Y*.079,p-X*.113-Y*.079,.027,n=10)


def stars():
    begin('Ephemeris')
    c=v(0,.997,-.114)
    # Twin meridian pillars and a graduated sextant arc.
    for s in [-1,1]:
        p=v(1.276*s,-1.104,-.109)
        fluted(p,2.046,.092,'lapis')
        lamp(p+Y*2.21,.72)
        pane('walnut',p+Y*.118,.388,.195,.397)
        holly(p+v(0,.56,.118),.95)
        rod('brass',p+Y*1.31,p+v(-s*.234,1.43,0),.031)
        for i in range(3):
            q=p+v(-s*(.19+.241*i),.366,.021)
            ring(q,.105,.017,'gold',.019,18)
            stud(q,.065,'aqua')
    for r in [1.324,1.37]:
        strand('gold',[c+arc(pi*(.079+.842*j/40))*r for j in range(41)],.014)
    for j in range(31):
        a=arc(pi*(.08+.84*j/30))
        rod('cream',c+a*1.325,c+a*(1.39 if j%3 else 1.433),.008,n=5)
    star('gold',c+Y*1.411,.163,8)
    stud(c+Y*1.411+Z*.038,.054,'light',.31)
    ring(c+Z*.088,1.032,.013,'brass',.007,80)
    begin('Saturn')
    ball('ochre',O,.159,.152,.159,24,14)
    for i in range(-4,5):
        y=i*.029
        r=.16*sqrt(1-(y/.155)**2)
        rod('caramel' if i%2 else 'cream',Y*(y-.005),Y*(y+.005),r+.002,n=24)
    for r,thick,col in [(.24,.049,'gold'),(.27,.009,'cream'),(.298,.02,'brass')]:
        spun(col,O,[(-.006,r-thick),(-.006,r),(.006,r),(.006,r-thick),(-.006,r-thick)],36,closed=False)
    begin('Luna')
    ball('pearl',O,.126,.126,.126,24,12)
    for i in range(18):
        a=i*2.39996
        t=(i+.5)/9-1
        d=radial(a)*sqrt(1-t*t)+Y*t
        rod('cream',d*.117,d*.127,rand(.012,.032),n=9)
    begin('Stargazer')
    # Inlaid tripod braces and brass eyepiece rack on the atlas stand.
    for n in range(3):
        d=radial(pi-n*tau/3)
        p=v(.06,-1.112,3.16)+d*.737
        rod('brass',p,p+Y*.095,.137,.105,n=12)
        rod('gold',p+Y*.095,p+Y*.125,.104,n=12)
        rod('brass',p+Y*.197-d*.091,v(.06,-.061,3.16),.013,n=8)
    for i in range(3):
        q=v(2.061,-.046+i*.057,2.416)
        pane(['velvet','jade','walnut'][i],q,.496,.056,.359)
    lamp(v(2.066,.266,2.416),1.06)


def booking():
    begin('Printworks')
    for s in [-1,1]:
        c=v(.872*s,-.823,.022)
        fluted(c,2.362,.071,'velvet')
        lamp(c+Y*2.48,.73)
        holly(c+Y*.932+Z*.084,.89)
        for j in range(5):
            t=v(s*.77,.287+.249*j,.017)
            stud(t,.028,'light',.139)
        # Brass corners stop just short of the artwork.
        for sign in [-1,1]:
            p=v(s*.724,.796+.489*sign,.047)
            m.face('gold',[p,p-X*.089*s,p-Y*.089*sign],Z)
    for y in [.267,1.331]:
        pane('brass',v(0,y,.018),1.612,.046,.081)
        pane('gold',v(0,y,.062),1.643,.016,.016)
    pane('walnut',v(0,1.795,.013),2.112,.116,.261)
    # Scalloped striped valance and brass edging.
    for i in range(13):
        x=(i-6)*.128
        ink='velvet' if i%2 else 'sugar'
        box(ink,v(x,1.708,.072),.128,.132,.133)
        rod(ink,v(x,1.642,.014),v(x,1.642,.142),.064,n=16)
        stud(v(x,1.641,.146),.021,'light',.12)
    holly(v(0,1.785,.173),1.46)
    pane('walnut',v(0,-.928,-.105),2.08,.229,.297)
    pane('gold',v(0,-.965,.046),2.058,.036,.019)
    pane('walnut',v(0,-1.08,-.097),2.15,.128,.358)
    for sign in [-1,1]:
        c=v(.568*sign,-.451,.147)
        rod('gold',c,c+Y*.206,.023)
        pane('velvet',c,.114,.26,.088)
        star('gold',c+Z*.067,.048)
    begin('Shutter')
    pane('jade',O,1.449,.974,.026)
    for j in range(10):
        box('brass',v(0,(j-4.5)*.094,.014),1.42,.009,.007)
    pane('gold',Y*.48,1.478,.045,.055)
    begin('Print roller')
    rod('walnut',-X*.486,X*.486,.057,n=18)
    for i in [-1,1]:
        rod('brass',X*(i*.344),X*(i*.46),.064,n=18)
    for i in range(6):
        offset=v(0,cos(i*tau/6),sin(i*tau/6))*.058
        rod('gold',offset-X*.327,offset+X*.327,.006,n=6)
    begin('Cancellation')
    ring(O,.128,.013,'ruby',.007,40)
    ring(O,.102,.007,'ruby',.006,40)
    star('ruby',O,.084,8)
    for i in range(3):
        strand('ruby',[v(.104+j*.018,.049*(i-1)+.012*sin(j*.62),0) for j in range(14)],.006)
    begin('Booking hall')
    # Looking towards the counter from the queue.
    for j in range(5):
        c=v(-11.91+j*.86,.596,-33.761)
        pane('jade',c,.68,.72,.085)
        for side in [-1,1]:
            pane('brass',c+Y*side*.314+Z*.048,.598,.024,.019)
            pane('brass',c+X*side*.292+Z*.048,.024,.636,.019)
        ring(c+Z*.057,.171,.016,'gold')
        star('gold',c+Z*.074,.139,8)
        stud(c+Z*.106,.034,'light',.162)
    for j,x in enumerate([-12.135,-10.786,-8.096]):
        p=v(x,1.245,-33.993)
        fluted(p,1.379,.079,'jade')
        lamp(p+Y*1.592,1.03)
        holly(p+v(0,1.298,.109),1.233)
    for j in range(3):
        p=v(-11.315,1.245+j*.18,-34.507)
        pane(['velvet','wood','jade'][j],p+Y*.087,.664,.169,.432,.041)
        for s in [-1,1]:box('brass',p+X*.196*s+Y*.087,.038,.174,.445)
        pane('gold',p+v(0,.09,.225),.101,.063,.027)


def alpine():
    begin('Swiss carving')
    # Curved snow and intricately notched bargeboards.
    for s in [-1,1]:
        a=v(0,2.233,.19)
        b=v(1.067*s,1.49,.19)
        beam('walnut',a,b,.211,.114)
        beam('gold',a+Z*.069,b+Z*.069,.019,.018)
        beam('snow',a+Y*.119,b+Y*.119,.079,.225)
        for j in range(10):
            c=a.lerp(b,(j+.36)/10)
            ball('snow',c+Y*.144,.099,.065+.019*cos(j),.139,8,4)
            stud(c+v(0,-.055,.061),.024,'light',.139 if j%2 else 0)
            if j%3==0:rod('ice',c+v(0,.128,.129),c+v(0,-.036,.129),.02,.001,n=6)
        holly(b+Z*.075,1.05)
        # Two weights with overlapping gilded scales.
        for j in range(7):
            h=(j-3)*.041
            for i in range(5):
                p=v(.56*s,-.782+h,0)+radial((i+j*.5)*tau/5)*(.083*(1-34*h*h))
                ball('brass' if j%2 else 'caramel',p,.033,.052,.037,6,4)
    ring(v(0,.584,-.007),.609,.038,'walnut',.015,72)
    for j in range(36):
        p=v(0,.584,.015)+arc(j*tau/36)*.593
        stud(p,.014,'gold')
    holly(v(0,1.87,.036),1.45)
    star('gold',v(0,2.066,.112),.118,8)
    begin('Fir')
    k.tree(0,0,.78,.195)
    begin('Robin',.068)
    ball('walnut',v(0,.012,-.01),.123,.132,.159,18,12)
    ball('pearl',v(0,-.037,.036),.115,.087,.133,16,9)
    ball('ruby',v(0,.008,.081),.118,.101,.104,20,12)
    ball('wood',v(0,.136,.076),.129,.129,.124,20,14)
    ball('caramel',v(0,.116,.134),.116,.091,.079,16,9)
    for i in range(5):
        p=v((i-2)*.022,.227,.07)
        rod('wood',p,p+v(.018,.064-.011*abs(i-2),-.091),.021,.003,n=7)
        p=v((i-2)*.021,.024,-.1)
        rod('walnut' if i%2 else 'iron',p,p+v((i-2)*.024,.069,-.163),.027,.006)
    for sign in [-1,1]:
        eye=v(sign*.067,.149,.188)
        ball('pearl',eye,.038,.044,.023)
        ball('ink',eye+Z*.012,.029,.036,.023,12,7)
        stud(eye+v(.008,.011,.032),.008,'light')
        rod('brass',v(sign*.046,-.065,.028),v(sign*.046,-.16,.071),.012)
        for j in range(3):
            rod('brass',v(sign*.046,-.156,.071),v(sign*.046+.018*(j-1),-.166,.109),.006)
    rod('gold',v(0,.105,.195),v(0,.091,.266),.032,.003)
    rod('brass',v(-.234,-.176,.076),v(.234,-.176,.076),.021)
    pane('walnut',v(0,-.188,-.103),.116,.046,.43)
    spun('jade',v(0,0,.048),[(.047,.122),(.058,.148),(.077,.143),(.082,.125)],22)
    stud(v(.078,.053,.17),.019,'gold')
    begin('Beak',.021)
    rod('ochre',O,v(0,0,.058),.023,.002)
    begin('Feathers',.054)
    for j in range(6):
        a=v(0,.04-.014*j,.053-.021*j)
        b=v(.139-.011*j,-.119,-.101-.023*j)
        rod('walnut' if j%2 else 'iron',a,b,.033,.013,n=9)
        p=b.lerp(a,.213)
        rod('cream',p,p.lerp(a,.125),.018,.021,n=8)
        ball('wood',a,.039,.055,.039)
    begin('Rail village',.21)
    # This assembly uses platform coordinates to face the track.
    for j in range(5):
        x=(j-2)*1.316
        start=len(m.vertices)
        glows=len(m.lights)
        c=v(x,1.049,-28.034)
        cabin(c,[.47,.636,.52,.611,.444][j],['red','jade','lapis'][j%3])
        # Face the platform. Rotate the geometry and the lamp anchors together.
        for t in range(start,len(m.vertices)):
            p=m.vertices[t]-c
            m.vertices[t]=c+v(-p.x,p.y,-p.z)
            n=m.normals[t]
            m.normals[t]=v(-n.x,n.y,-n.z)
        for t in range(glows,len(m.lights)):
            a,b,d,r=m.lights[t]
            m.lights[t]=[2*c.x-a,b,2*c.z-d,r]
        for k2 in range(3):
            ball('snow',v(x+(k2-1)*.246,1.07,-28.267),.219,.05+.042*rand(0,1),.083,7,4)
    for x in (-3.185,3.185):
        lamp(v(x,1.452,-28.202),1.044)
        rod('brass',v(x,1.057,-28.202),v(x,1.37,-28.202),.033)
    for i in range(7):
        q=v((i-3)*1.15,.503,-29.687)
        for s in [-1,1]:holly(q+X*(s*.343),.702)
    begin('Rail fir')
    k.tree(0,0,.973,.275)


def ice():
    begin('Frost chapel')
    for s in [-1,1]:
        p=v(s*1.32,-.959,-.141)
        fluted(p,1.579,.102,'lapis')
        for j in range(6):
            x=(j+.5)*.209
            h=.802+.854*cos(x*1.14)
            c=v(x*s,.184,-.245)
            # Cut crystal pipes with a black mouth, lip and chased brass bands.
            spun('frost',c,[(0,.046),(.165,.079),(.21,.089),(h-.06,.089),(h,.096)],10)
            for y in [.179,.261,h-.08,h]:
                rod('brass',c+Y*y,c+Y*(y+.021),.092,n=12)
            pane('lapis',c+v(0,.226,.081),.103,.067,.018)
            box('aqua',c+v(0,.255,.101),.107,.011,.011)
            rod('ice',c+Y*h,c+Y*(h+.12),.088,.001,n=6)
            stud(c+v(0,h-.102,.089),.021,'light',.148)
        # Flared foot and scrolling braces beneath the keyboard.
        pane('lapis',v(s*.716,-.796,-.146),1.437,.28,.204)
        for y in [-.935,-.691]:pane('gold',v(s*.726,y,-.044),1.47,.032,.044)
        for i in range(5):
            star('aqua',v(s*(.152+i*.279),-.816,-.037),.073,6)
    begin('Rosette')
    # A pierced snow star over midnight enamel, with a raised crystal centre.
    rod('lapis',-Z*.053,-Z*.009,.532,n=48)
    ring(O,.538,.019,'gold',.014,48)
    ring(O,.474,.009,'aqua',.014,48)
    for i in range(6):
        d=arc(pi/2+i*pi/3)
        n=Z.cross(d)
        for a,b in [(.053,.344),(.348,.45)]:
            rod('frost',d*a+Z*.026,d*b+Z*.026,.024,.012)
        for s in [-1,1]:
            for j in range(2):
                p=d*(.194+j*.116)+Z*.029
                rod('aqua' if j==0 else 'snow',p,p+n*(s*.091)+d*.078,.017,.009,n=6)
        stud(d*.435+Z*.021,.027,'light')
        p=arc(i*pi/3)*.336+Z*.011
        star('frost',p,.053,4)
        stud(p+Z*.032,.018,'aqua')
    star('gold',Z*.053,.146,6)
    stud(Z*.088,.065,'aqua')
    begin('Ice chime')
    rod('brass',-Y*.371,O,.01,n=7)
    spun('aqua',O,[(0,.074),(.042,.071),(.096,.043),(.151,.004)],8)
    rod('gold',Y*.022,Y*.043,.081,n=16)
    star('snow',v(0,.071,.057),.044,6)
    begin('Crystal pendant')
    for j in range(3):
        r=.149-j*.041
        ring(O,r,.009,'frost' if j!=1 else 'gold',.006,24)
    for j in range(6):
        a=arc(j*tau/6)
        rod('frost',a*.056,a*.235,.018,.002,n=6)
        stud(a*.158,.024,'aqua',.12)
    stud(O,.047,'light',.275)
    begin('Mirror plinth')
    for y,r in [(.057,.424),(.212,.396),(.735,.318)]:
        rod('brass',Y*y,Y*(y+.032),r,n=20)
    for j in range(10):
        a=radial(j*tau/10)
        p=a*.387+Y*.249
        rod('ice',p,p+Y*.204-a*.026,.039,.003,n=6)
        stud(p,.029,'frost')



def fitouts():
    # Lacquered cupboard panels for the ribbon counter. Stage coordinates
    # point towards the visitor, so all the pierced pulls face the aisle.
    begin('Draper')
    for i in range(4):
        x=-3.12+(i-1.5)*.879
        c=v(x,-.593,-.266)
        pane('walnut',c,.861,.885,.109,.021)
        for j in range(2):
            d=c+Y*(j-.5)*.416+Z*.069
            pane('velvet' if (j+i)%2 else 'jade',d,.789,.372,.061,.024)
            for s in [-1,1]:
                box('brass',d+v(0,s*.156,.032),.739,.015,.006)
                box('brass',d+v(.361*s,0,.032),.014,.322,.006)
                stud(d+v(s*.279,0,.045),.022,'gold')
            pane('brass',d+Z*.037,.139,.087,.031)
            ring(d+v(0,-.037,.066),.049,.013,'gold',.009,16)
    for sign in [-1,1]:
        fluted(v(-3.12+sign*1.821,-1.119,-.265),1.029,.112,'walnut')
    # A frieze of holly, brass studs and cut velvet on the return door.
    begin('Cloakroom')
    for i in [-1,1]:
        c=v(.687*i,.024,0)
        fluted(c,2.466,.067,'jade')
        lamp(c+Y*2.55,.856)
        holly(c+v(0,2.35,.104),1.24)
    arch(v(0,2.454,.017),.617,.128,'velvet',.56)
    ring(v(0,1.835,.023),.346,.028,'gold')
    for j in range(18):
        p=v(0,1.835,.055)+arc(j*tau/18)*.321
        stud(p,.019,'gold')
    pane('walnut',v(0,.49,.003),1.164,.673,.039)
    pane('jade',v(0,.49,.027),1.113,.61,.038)
    for i in range(4):
        c=v((i-1.5)*.267,.49,.052)
        pane('brass',c,.202,.521,.014)
        pane('jade',c+Z*.013,.172,.486,.017)
        star('gold',c+Z*.033,.071,4)
    begin('Banquette')
    # Upholstered rolls, piping, tufted back and buttoned cushions.
    for i in [-1,1]:
        p=v(.359*i,.022,0)
        pane('walnut',p+v(0,.281,.387),.718,.545,.086,.029)
        pane('velvet',p+v(0,.296,.419),.658,.436,.065,.025)
        pane('velvet',p+Y*.687,.706,.138,.797,.048)
        box('gold',p+v(0,.669,.402),.637,.009,.015)
        pane('velvet',p+v(0,.929,-.253),.706,.545,.204,.074)
        ring(p+v(0,.253,.476),.107,.019,'gold',.009,24)
        star('gold',p+v(0,.253,.482),.071,8)
        for j in range(3):
            stud(p+v((j-1)*.17,1.013,-.141),.024,'brass')
        c=p+v(i*.041,.921,.052)
        ball('jade',c,.236,.214,.121,14,9)
        star('cream',c+Z*.124,.139,8)
        stud(c+Z*.141,.033,'gold')
    for i in [-1,1]:
        c=v(.691*i,.79,0)
        rod('walnut',c-Z*.322,c+Z*.361,.089,n=14)
        rod('brass',c+Z*.342,c+Z*.389,.096,n=14)
        stud(c+Z*.384,.059,'gold')
    begin('Bindery')
    # Gilded pigeonholes, leather spines and clerks' lamps.
    for i in range(8):
        z=6.66-i*.73
        for j in range(4):
            p=v(4.674,-.73+j*.65,z)
            for s in [-1,1]:
                box('wood',p+v(0,.294*s,0),.164,.073,.754)
                box('brass',p+v(-.086,.304*s,0),.012,.016,.746)
            box('walnut',p+Z*.358,.167,.612,.063)
            box('gold',p+v(-.084,0,.358),.012,.611,.014)
            box('gold',p+v(-.096,-.268,0),.034,.086,.234)
            box('pearl',p+v(-.116,-.268,0),.009,.057,.196)
            if (j+i)%3==1:
                for m2 in range(4):
                    h=rand(.287,.47)
                    a=p+v(-.029,-.226+h/2,(m2-1.5)*.134)
                    box(['jade','velvet','lapis','wood'][(i+m2)%4],a,.214,h,.124)
                    for f in [-.38,-.27,.26,.38]:
                        box('brass',a+v(-.11,h*f,0),.011,.014,.123)
                    stud(a-X*.116,.026,'gold')
        if i in (1,4,7):
            c=v(4.276,1.329,z+.357)
            rod('brass',c+X*.41,c,.019)
            lamp(c-Y*.106,.98)
            holly(v(4.517,1.245,z+.355),.918)
    for i in range(3):
        p=v(3.086,-.507,2.73+(i-1)*1.03)
        for s in [-1,1]:
            box('brass',p+v(0,s*.244,0),.083,.028,.788)
            box('brass',p+v(0,0,s*.38),.081,.473,.029)
            stud(p+v(-.041,s*.211,s*.34),.022,'gold')
    begin('Prism frame')
    for s in [-1,1]:
        p=Y*.019+Z*.074*s
        for j in [-1,1]:
            # Black enamel and double milled brass edges around the glass.
            pane('lapis',p+X*.355*j,.072,.522,.047)
            pane('gold',p+X*.33*j+Z*s*.024,.014,.457,.016)
            pane('lapis',p+Y*.219*j,.731,.057,.056)
            pane('gold',p+Y*.201*j+Z*s*.021,.643,.01,.026)
            for i in range(7):
                stud(p+v((i-3)*.098,j*.223,.041*s),.014,'aqua')
            for i in [-1,1]:
                c=p+v(j*.357,i*.222,.046*s)
                star('gold',c,.068,4)
                stud(c+Z*s*.016,.02,'frost')
        for i in range(3):
            x=i*.082-.202
            beam('ice',p+v(x-.104,-.169,s*.004),p+v(x+.108,.166,s*.004),.009 if i!=1 else .024,.006)
    for s in [-1,1]:
        p=X*.418*s
        fluted(p-Y*.287,.36,.038,'teal')
        stud(p+Y*.079,.044,'gold')
        beam('brass',p-Y*.24,v(.172*s,-.271,0),.044,.079)
    begin('Astrolabe stand')
    # Chased brass saddle follows the rotating brass barrel's vertical axis.
    c=v(.06,0,3.16)
    for h,r,ink in [(-.82,.153,'brass'),(-.379,.259,'gold'),(.067,.224,'gold'),(.212,.188,'brass')]:
        spun(ink,c,[(h,r-.016),(h+.019,r),(h+.048,r),(h+.062,r-.011)],28)
    for i in range(28):
        a=radial(i*tau/28)
        p=c+a*.226-Y*.28
        rod('brass',p,p+Y*.268-a*.017,.021,.014,n=7)
        if i%4==0:stud(p+Y*.14,.033,'aqua')
    for i in range(3):
        u=radial(pi-i*tau/3)
        p=c+u*.74-Y*1.07
        q=c+u*.139+Y*.061
        rod('wood',p,q,.093,.072,n=12)
        for j in [.11,.17,.74,.83]:
            a=p.lerp(q,j)
            rod('gold',a,p.lerp(q,j+.037),.098 if j<.5 else .082,n=12)
    begin('Frost finial')
    for i in range(7):
        a=radial(i*tau/7)
        p=a*.203
        rod('frost',p,p+Y*(.17+.044*cos(i*2.2)),.046,.008,n=5)
        stud(p,.035,'gold')
    ring(v(0,.198,0),.28,.017,'gold',.012,32)
    star('aqua',v(0,.498,.005),.099,6)



def fireside():
    # Built in the parlour frame. z=0 is the key plane, +z faces the room.
    # The lip encloses the original stone step. Keep the arch clear for handheld props.
    begin('Winter mantel',.29)
    for y,w,h,d,p in [
        (.062,2.54,.116,1.615,'walnut'),(.131,2.48,.032,1.58,'brass'),
        (.229,2.45,.174,1.56,'jade'),(.315,2.49,.024,1.59,'gold'),(.353,2.56,.062,1.61,'iron')]:
        pane(p,v(0,y,-.616),w,h,d,.022)
    for j in range(-6,7):
        pt=v(.184*j,.226,.166)
        pane('pine',pt,.174,.126,.023,.006)
        star('brass',pt+Z*.017,.045,4)
    for i in range(12):
        pane('slate' if i%2 else 'ink',v((i-5.5)*.209,.381,-.6),.205,.024,1.555,.006)
    # Staggered courses, a black mortar bed and a deep cast iron throat.
    box('ink',v(0,1.158,-1.102),1.72,1.536,.452)
    for j in range(9):
        for i in range(-2,3):
            c=v(.319*(i+.49*(j%2)),.467+.158*j,-.856)
            pane(['walnut','iron','ink','iron'][(i+3*j+j//2)%4],c,.311,.15,.068,.014)
    for s in [-1,1]:
        pane('walnut',v(.958*s,1.16,-.77),.458,1.57,1.051,.031)
        for j in range(5):
            y=.461+j*.144
            pane('iron',v(.746*s,y,-.533),.196,.14,.718)
            pane('jade' if j!=4 else 'brass',v(.746*s,y,-.164),.192,.134,.107)
        for y,h,w,p in [(.486,.184,.36,'jade'),(.59,.056,.354,'brass'),(1.789,.145,.354,'jade'),(1.903,.101,.372,'brass')]:
            pane(p,v(.994*s,y,-.212),w,h,.377)
        fluted(v(s*.991,.58,-.152),1.235,.136,'jade')
        for j in range(7):
            pt=v(1.157*s,.697+.148*j,-.218)
            stud(pt,.022,'gold')
    # Voussoirs. Each stone is splayed into the chimney and the archivolt
    # is inlaid with a brass fillet and blue-green enamel.
    def wedge(a,b,r,w,back,front,p,bevel):
        def profile(d,z):
            return [v(cos(t)*rad,1.11+sin(t)*rad,z) for t,rad in
                    ((a+d,r+d),(a+d,r+w-d),(b-d,r+w-d),(b-d,r+d))]
        loops=[profile(0,back),profile(0,front-bevel),profile(bevel,front)]
        m.face(p,loops[0],-Z)
        m.face(p,loops[-1],Z)
        for f,g in zip(loops,loops[1:]):
            for i in range(4):
                m.face(p,[f[i-1],f[i],g[i],g[i-1]],(f[i]-f[i-1]).cross(Z))
    for i in range(17):
        a=pi*i/17+.003
        b=pi*(i+1)/17-.003
        key=i==8
        wedge(a,b,.644,.193,-.908,-.162,'iron',.008)
        wedge(a,b,.646 if not key else .607,.189 if not key else .272,-.18,-.084,'jade' if not key else 'brass',.014)
        for r in [.658,.805]:wedge(a,b,r,.019,-.104,-.069,'gold',.003)
        c=v(0,1.11,-.064)+arc((a+b)/2)*.743
        if key:
            star('gold',c,.072,6)
            stud(c+Z*.026,.034,'ruby')
        else:
            stud(c,.021,'brass')
    # Fill the spandrels down to the curve without blocking the opening.
    for i in range(34):
        a=pi*i/34
        b=pi*(i+1)/34
        p,q=[v(0,1.11,-.211)+arc(t)*.8 for t in (a,b)]
        m.face('walnut',[p,q,v(q.x,1.96,q.z),v(p.x,1.96,p.z)],Z)
    for s in [-1,1]:
        star('brass',v(s*.687,1.752,-.171),.149,8)
        star('gold',v(s*.687,1.752,-.148),.101,4)
        stud(v(s*.687,1.752,-.119),.042,'berry')
    # Crown mouldings, carved dentils, chimney breast and recessed clock panel.
    for y,w,h,d,p in [(1.972,2.4,.094,1.24,'walnut'),(2.017,2.426,.026,1.277,'gold'),
                     (2.094,2.49,.137,1.303,'wood'),(2.167,2.574,.035,1.375,'brass'),(2.218,2.62,.081,1.41,'walnut')]:
        pane(p,v(0,y,-.627),w,h,d,.024)
    for j in range(-11,12):
        pane('walnut',v(.102*j,2.095,.029),.067,.114,.052,.009)
    pane('walnut',v(0,2.865,-1.04),1.47,1.23,.794,.035)
    for i in range(-4,5):
        pane('jade',v(.149*i,2.858,-.639),.143,1.21,.063)
    for s in [-1,1]:
        fluted(v(.704*s,2.25,-.594),1.159,.053,'walnut')
    for y,w,h,p in [(3.356,1.53,.059,'brass'),(3.411,1.63,.08,'wood'),(3.465,1.714,.052,'walnut')]:
        pane(p,v(0,y,-.941),w,h,.89)
    clock=v(0,2.832,-.457)
    spun('walnut',clock,[(-.235,.341),(-.06,.322),(-.03,.364),(.012,.36),(.037,.326)],48,Z,X)
    rod('ink',clock,clock+.052*Z,.305,n=48)
    for r in [.206,.289,.332,.357]:
        ring(clock+Z*.052,r,.012,'gold')
    for i in range(60):
        u=arc(i*tau/60)
        p=clock+Z*.062+u*.268
        if i%5==0:
            beam('cream',p,p-u*.05,.013,.012)
            stud(p,.015,'light',.061)
        else:
            stud(p,.005,'gold')
    star('teal',clock+Z*.067,.183,12)
    star('ink',clock+Z*.079,.152,12)
    stud(clock+Z*.125,.03,'gold')
    # Turned candlesticks. Wick tips are lit by FireFx at runtime.
    for s in (-1,1):
        for i in range(3):
            c=v(s*(.749+.174*i),2.254,-.186-.12*(i%2))
            h=[.364,.495,.293][i]
            spun('brass',c,[(0,.089),(.022,.09),(.049,.044),(.085,.024),(.135,.024),(.167,.077),(.187,.075)],14)
            rod('cream',c+Y*.182,c+Y*h,.052,n=16)
            for j in range(6):
                ball('sugar',c+Y*(h-.02)+radial(j*.889)*.047,.01,.023+.042*rand(0,1),.01,6,4)
            rod('ink',c+Y*(h-.001),c+Y*(h+.032),.005,n=5)
    # Curved fireplace dogs with finials, cross rails and tines.
    for i in range(-4,5):
        a=v(i*.11,.426,-.468)
        beam('iron',a-Z*.26,a+Z*.26,.028,.024,Y)
        beam('iron',a+Z*.253,a+Z*.318+Y*.132,.031,.023,X)
    for s in [-1,1]:
        c=v(.518*s,.386,-.141)
        beam('iron',c,c-Z*.555,.055,.061,Y)
        spun('iron',c,[(.002,.092),(.051,.061),(.092,.036),(.21,.035),(.24,.052),(.259,.037)],12)
        rod('gold',c+Y*.221,c+Y*.254,.058,n=12)
        ball('brass',c+Y*.295,.065,.068,.065,14,8)
        stud(c+Y*.369,.024,'gold')
    for y in [.436,.497]:
        rod('iron',v(-.523,y,-.164),v(.523,y,-.164),.025,n=10)
    begin('Split oak',.11)
    seams=[]
    for j,(a,b,r) in enumerate([
        (v(-.475,.504,-.295),v(.455,.548,-.364),.091),
        (v(.408,.492,-.591),v(-.399,.512,-.57),.087),
        (v(-.43,.596,-.561),v(.247,.66,-.276),.079),
        (v(.428,.579,-.533),v(-.231,.636,-.311),.066)]):
        axis=(b-a).normalized()
        u=axis.cross(Y).normalized()
        rod('iron',a,b,r,n=12)
        for i in range(12):
            q=axis.cross(u)*cos(i*tau/12)+u*sin(i*tau/12)
            c=a+q*r*.964
            side=axis.cross(q)
            # Scaly bark split lengthwise with irregular live fissures.
            end=0
            for n in range(6):
                start=end
                end=(n+1)/6+(rand(-.058,.058) if n<5 else 0)
                x=c+(b-a)*(start+.004)
                y=c+(b-a)*(end-.003)
                beam(('ink','walnut','iron','ink','iron')[int(rand(0,5))],x,y,r*rand(.411,.51),rand(.012,.021),q)
                if rand(0,1)<.63:
                    pt=x+q*.011+side*rand(-.009,.009)
                    mid=pt+(y-x)*rand(.3,.7)+side*.008
                    seams.append((pt,mid,y+q*.011+side*.004,side))
        for q,t in [(a,-axis),(b,axis)]:
            for n,p in enumerate(['wood','walnut','log','walnut','caramel','wood']):
                rod(p,q+t*.001*n,q+t*.001*(n+1),r*(.93-.142*n),n=12)
    for i in range(63):
        pt=v(rand(-.47,.47),rand(.414,.451),rand(-.779,-.228))
        ball('iron' if i%2 else 'walnut',pt,.052,.043,.064,6,4)
    begin('Ember fissures',.052)
    for a,b,c,u in seams:
        for tip in [a,c]:
            m.face('pane',[tip,b-u*.004,b+u*.003],(b-tip).cross(u))
        rod('red',b,b+u*.011,.0035,.001,n=4)
    begin('Holly garlands',.138)
    def sprays(c,u,i):
        e=Z.cross(u)
        for j in [-2,-1,0,1,2]:
            d=(u+e*(.826*j)+Z*rand(-.2,.53)).normalized()
            tip=c+d*rand(.115,.169)
            half=Z.cross(d).normalized()*.041
            fold=(c+tip)*.5+Z*.024
            for s in [-1,1]:
                for pt in [c,tip]:m.face(['pine','leaf','jade'][(i+j)%3],[pt,(c+tip)*.5+s*half,fold],Z)
        if i%3==0:
            stud(c+Z*.079,.044 if i%2 else .032,'ruby' if i%2 else 'gold')
        if i%2==0:stud(c+Z*.095+e*(.046*cos(i)),.014,'light',.12)
    for i in range(44):
        a=i*tau/44
        sprays(clock+arc(a)*.444-Z*.028,arc(a+pi/2),i)
    for i in range(47):
        x=(i-23)/19
        sprays(v(x,2.184+.066*cos(x*pi*2.4),.1),X if x<0 else -X,i)
    for x in [-.876,0,.876]:
        c=v(x,2.211,.222)
        for s in [-1,1]:
            # Gathered velvet ribbons with a gold selvage.
            u=v(s,.252,0).normalized()
            rod('velvet',c,c+u*.152,.031,.093,n=10)
            rod('gold',c+u*.144,c+u*.153,.094,n=10)
            rod('plum',c+u*.151,c+u*.155,.081,n=10)
            d=v(s*.46,-1,-.3).normalized()
            beam('red',c,c+d*.209,.065,.017)
        stud(c+Z*.056,.059,'ruby')
        stud(c+Z*.11,.018,'gold')
    for i in range(2):
        begin('Clock pointer'+str(i),.025)
        h=.149+.081*i
        beam('gold',-Y*.044,Y*h,.016,.012)
        rod('cream',Y*h*.61,Y*h,.022,.001,n=6)
        ball('cream',-Y*.047,.019,.019,.009)



def scene(doc):
    # Individual named assets arranged for easy inspection outside the player.
    doc['extras']={'finishes':families}
    for i,p in enumerate(k.parts):
        doc['scenes'][0]['nodes'].append(i)
        doc['nodes'].append(dict(name=p.name,mesh=i,translation=[(i%7)*10,0,(i//7)*12]))


drums()
silk()
sweets()
mail()
stars()
booking()
alpine()
ice()
fitouts()
fireside()
k.write(scene,textures(),'Eight winter parlours')
