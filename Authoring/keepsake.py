"""Bake the rotating globe in Blender with --background --factory-startup --python Authoring/keepsake.py.

Model in the player's metre frame (Y up, +Z towards the viewer). Store soft
occlusion and the warm spill from lamps in two coordinates on a paint ramp.
No runtime mesh generation or lightmap unwrap is required for this miniature.
"""
import hashlib
import json
from math import cos, sin, tau, pi, sqrt
from pathlib import Path
import random
import struct
import zlib

from mathutils import Vector
from mathutils.bvhtree import BVHTree
import numpy as np

OUT = Path(__file__).resolve().parents[1] / 'Mod/TreeDecor/KeepersStation.glb'
rng = random.Random(1935)
rand = rng.uniform
# Shadow, enamel in daylight, enamel in lantern light
PAINT = {
    'snow': ('46568b','afc4e2','eadabb'), 'ice': ('345478','a7d5ee','f8dbbc'),
    'slate': ('0e152a','324865','594358'), 'iron': ('060c18','222738','503236'),
    'wood': ('241322','75412e','ab5024'), 'log': ('411c22','aa4e2e','df7433'),
    'plum': ('321126','821d32','af2528'), 'red': ('500d25','df3134','f54720'),
    'gold': ('803821','ffca58','ffe786'), 'cream': ('915035','ffe5a0','ffedbf'),
    'brass': ('48272c','d98b35','ffb932'), 'jade': ('0a1d28','106354','268160'),
    'pine': ('0b1a2b','1a5349','487038'), 'leaf': ('103036','298262','739341'),
    'pane': ('f46b21','ffdf7c','fff0a6'), 'light': ('ffbd42','fff3b0','fff8cb'),
    'berry': ('7a0e19','e21a25','ff4d30'), 'teal': ('102937','277280','638079'),
}
O=Vector((0,0,0))
X,Y,Z=(Vector(a) for a in [(1,0,0),(0,1,0),(0,0,1)])
def v(x,y,z):
    return Vector((x,y,z))
def radial(a):
    return v(sin(a),0,cos(a))
def clamp(x):
    return min(1,max(0,x))


class Part:
    def __init__(self,name):
        self.name=name
        self.vertices=[]
        self.normals=[]
        self.paint=[]
        self.faces=[]
        self.lights=[]
        self.special=[]
        self.ids={}
        parts.append(self)

    def face(self,paint,points,normal,normals=None):
        n=(points[1]-points[0]).cross(points[2]-points[0]).normalized()
        reverse=n.dot(normal)<0
        if reverse:
            n=-n
        indices=[]
        for i,p in enumerate(points):
            direction=normals[i] if normals else n
            key=(paint,tuple(p),tuple(direction))
            if key not in self.ids:
                self.ids[key]=len(self.vertices)
                self.vertices.append(p)
                self.normals.append(direction)
                self.paint.append(paint)
            indices.append(self.ids[key])
        if reverse:
            indices.reverse()
        for i in range(1,len(indices)-1):
            self.faces.append((indices[0],indices[i],indices[i+1]))

    def bulb(self,pos,r,colour='light',bloom=0):
        ball(colour,pos,r,r,r,7,4)
        if bloom:
            self.lights.append([*pos,bloom])


def box(p,c,w,h,d,u=X,b=Y,f=Z):
    axes=[u*(w/2),b*(h/2),f*(d/2)]
    for j in range(3):
        a,e,g=axes[j:]+axes[:j]
        for sign in [-1,1]:
            q=c+a*sign
            m.face(p,[q-e-g,q+e-g,q+e+g,q-e+g],a*sign)


def beam(p,a,b,w,depth=None,f=Z):
    u=(b-a).normalized()
    e=f.cross(u).normalized()
    box(p,(a+b)*.5,(b-a).length,w,depth or w,u,e,u.cross(e))


def spun(p,c,profile,n=12,axis=Y,u=X,closed=True):
    # Straight sections with hard transitions, blended around the circumference.
    f=axis.cross(u)
    dirs=[u*cos(i*tau/n)+f*sin(i*tau/n) for i in range(n)]
    for (a,r),(b,s) in zip(profile,profile[1:]):
        ns=[(q*(b-a)+axis*(r-s)).normalized() for q in dirs]
        for i,q in enumerate(dirs):
            t=dirs[i-1]
            m.face(p,[c+axis*a+q*r,c+axis*b+q*s,c+axis*b+t*s,c+axis*a+t*r],
                   ns[i],[ns[i],ns[i],ns[i-1],ns[i-1]])
    if closed:
        for (a,r),sign in [(profile[0],-1),(profile[-1],1)]:
            m.face(p,[c+axis*a+q*r for q in dirs],axis*sign)


def rod(p,a,b,r,s=None,n=8):
    axis=(b-a).normalized()
    u=axis.cross(X if abs(axis.x)<.8 else Y).normalized()
    spun(p,a,[(0,r),((b-a).length,r if s is None else s)],n,axis,u)


def ball(p,c,w,h,d,n=9,rings=5):
    def ring(j):
        if j==0 or j==rings:
            a=Y*(1 if j else -1)
            return [(c+a*h,a)]*n
        a=pi*(j/rings-.5)
        answer=[]
        for i in range(n):
            x,y,z=radial(i*tau/n)*cos(a)+Y*sin(a)
            answer.append((c+v(x*w,y*h,z*d),v(x/w,y/h,z/d).normalized()))
        return answer
    prev=ring(0)
    for j in range(1,rings+1):
        nxt=ring(j)
        for i in range(n):
            vertices=[prev[i],nxt[i],nxt[i-1],prev[i-1]]
            if j==1:
                vertices.pop()
            if j==rings:
                vertices.pop(1)
            pts,ns=zip(*vertices)
            m.face(p,pts,sum(ns,O.copy()),ns)
        prev=nxt


def strip(p,rows,wrap=True):
    # Smooth rolled edges and uneven snow banks.
    for j in range(1,len(rows)):
        a,b=rows[j-1:j+1]
        for i in range(0 if wrap else 1,len(a)):
            pts,ns=zip(a[i-1],a[i],b[i],b[i-1])
            m.face(p,pts,sum(ns,O.copy()),ns)


def star(p,c,r,points=5,u=X,f=Z):
    def tip(j):
        a=j*pi/points
        return c+(u*sin(a)+Y*cos(a))*r*(.45 if j%2 else 1)
    for i in range(points*2):
        for side in (-1,1):
            m.face(p,[tip(i),tip(i+1),c+f*(side*r*.31)],side*f)


def snowfield():
    spun('ice',O,[(.005,.932),(.046,.968),(.095,.946),(.127,.902)],96)
    spun('snow',O,[(.095,.947),(.126,.924),(.131,.899)],96,closed=False)
    rows=[]
    for j in range(1,23):
        r=j*.041
        row=[]
        for i in range(96):
            x,_,z=radial(tau*i/96)*r
            h=.131+clamp((.81-r)*18)*(.022+.013*sin(z*9+x*2)*cos(x*13)+.008*sin(z*25-x*17))
            if z>.22 and -.44<x<.43:
                h=.131+clamp((.81-r)*18)*.024
            row.append((v(x,h,z),v(.11*sin(13*x),1,.1*cos(12*z)).normalized()))
        rows.append(row)
    strip('snow',rows)
    m.face('snow',[p for p,_ in rows[0]],Y)
    for i in range(13):
        a=1.16+i*.32
        c=radial(a)*rand(.547,.635)
        ball('snow',c+Y*.149,rand(.112,.156),rand(.045,.092),.125,11,6)


def tree(x,z,h,r,decorated=False):
    c=v(x,.145,z)
    rod('wood',c,c+Y*h*.82,r*.145,n=8)
    tiers=5 if decorated else 4
    for j in range(tiers):
        t=j/tiers
        width=r*(1-.81*t)
        y=(.11+t*.79)*h
        lift=(.385-.09*t)*h
        n=40 if decorated else 24
        for cap in [False,True]:
            rows=[]
            for k in range(5):
                line=[]
                for i in range(n):
                    a=i*tau/n
                    lobe=.4*sin(7*a+j*2)+.51*cos(10*a+1.35*j)
                    f=[.69,1,.91,.6,.055][k]
                    y0=[.035,0,.14,.41,1][k]
                    if cap:
                        y0+=.18-.041*lobe
                        f*=.91
                    rr=width*f*(1+.092*lobe)
                    pos=c+radial(a)*rr+Y*(y+lift*y0-f*.042*h*lobe)
                    normal=-Y if k==0 else (radial(a)+Y*[0,-.19,.72,.76,.94][k]).normalized()
                    line.append((pos,normal))
                rows.append(line)
            strip('snow' if cap else ('pine' if j%2==0 else 'leaf'),rows)
        if decorated:
            prev=None
            for i in range(33):
                a=i*tau/32
                b=c+radial(a)*(width*1.045)+Y*(y+.011+.022*sin(4*a+j))
                if prev is not None:
                    rod('brass',prev,b,.0028,n=4)
                prev=b
                if i==32:continue
                if i%4==0:
                    m.bulb(b-Y*.012,.018 if j<3 else .012,'berry' if (i//4+j)%2 else 'gold')
                elif i%2==0:
                    m.bulb(b,.009,'light',.054 if i%8==2 else 0)
    if decorated:
        a=c+Y*(h*1.105)
        star('gold',a,.079)
        star('light',a,.055,5,Z,X)
        m.lights.append([*a,.18])


def fence(a,b,n):
    v1=(b-a).normalized()
    for i in range(n+1):
        c=a.lerp(b,i/n)
        box('log',c,.035,.137,.035,v1,Y,v1.cross(Y))
        ball('snow',c+Y*.071,.027,.013,.027,7,4)
    for y in [-.025,.023]:
        beam('wood',a+Y*y,b+Y*y,.021,.016,v1.cross(Y))
    rod('snow',a+Y*.035,b+Y*.035,.008)


def lantern(p):
    spun('iron',p,[(0,.033),(.018,.033),(.032,.019),(.153,.011),(.168,.042)],10)
    spun('light',p,[(.168,.032),(.238,.039)],8)
    for j in range(4):
        a=radial(j*pi/2+pi/4)
        rod('brass',p+a*.035+Y*.166,p+a*.042+Y*.24,.004,n=5)
    spun('iron',p,[(.238,.05),(.25,.05),(.282,.012)],8)
    spun('snow',p,[(.25,.05),(.261,.044),(.286,.013)],8)
    m.bulb(p+Y*.288,.012,'gold')
    m.lights.append([*(p+Y*.2),.23])
    m.special.append([*(p+Y*.2),.30])


def wreath(c,r,u=X,f=Z):
    for i in range(12):
        a=i*tau/12
        b=c+(u*cos(a)+Y*sin(a))*r
        ball('pine' if i%2 else 'leaf',b,.33*r,.33*r,.33*r,5,3)
        if i%3==0:m.bulb(b+f*(.33*r),r*.14,'berry')
    for s in [-1,1]:
        ball('red',c+u*(s*r*.27)+Y*r+f*(.36*r),.34*r,.23*r,.16*r,6,4)
    m.bulb(c+Y*r+f*(.54*r),r*.14,'gold')


def window(c,w,h,f=Z,shutters=False):
    u=Y.cross(f)
    def slab(p,offset,a,b,depth):
        box(p,c+f*offset,a,b,depth,u,Y,f)
    slab('wood',.006,w+.032,h+.031,.024)
    slab('cream',.019,w+.016,h+.012,.009)
    slab('pane',.025,w,h,.009)
    slab('log',.031,w,.009,.008)
    slab('log',.031,.008,h,.008)
    box('wood',c+f*.024-Y*(h*.5+.017),w+.05,.019,.055,u,Y,f)
    ball('snow',c+f*.044-Y*(h*.5+.007),*( (w*.62,.012,.018) if abs(f.z)>.1 else (.018,.012,w*.62)),9,4)
    if shutters:
        for side in (-1,1):
            at=c+u*((w*.5+.039)*side)
            box('jade',at+f*.012,.036,h+.021,.02,u,Y,f)
            for k in [-1,1]:
                box('leaf',at+f*.023+Y*(h*.32*k),.038,.009,.005,u,Y,f)
            m.bulb(at+f*.025,.007,'gold')
    m.special.append([*(c+f*.047),w*1.8])
    m.lights.append([*(c+f*.044),w*1.26])


def gable(x,z,w,d,eaves,height,front):
    # Both eaves bow slightly under a soft cap of accumulated snow.
    top=v(x,eaves+height,z)
    rod('snow',top+Y*.034-Z*(d/2+.096),top+Y*.034+Z*(d/2+.096),.042,n=14)
    for side in [-1,1]:
        base=v(x,eaves,z+d/2*side)
        m.face('log',[base-X*(w/2),base+X*(w/2),base+Y*height],Z*side)
        for j in range(-3,4):
            length=height*(1-abs(j)*.239)
            box('wood',base+v(j*w*.114,length*.49,.008*side),.016,length,.014)
        box('wood',base+Z*(.014*side),w,.023,.039)
        peak=top+Z*(side*(d/2+.068))
        for k in (-1,1):
            beam('log',peak,peak+v(k*(w/2+.064),-height-.046,0),.057,.034)
            beam('cream',peak+Z*(.019*side),peak+v(k*(w/2+.064),-height-.046,.019*side),.014,.006)
        if front:
            window(base+Y*.092,.093,.098,Z*side)
            star('gold',base+v(0,.197,side*.025),.035)
    length=sqrt((w/2+.064)**2+(height+.046)**2)
    for side in [-1,1]:
        slope=v(side*(w/2+.064),-height-.046,0).normalized()
        normal=v(-slope.y*side,abs(slope.x),0)
        box('slate',top+slope*(length*.50),length,.051,d+.13,slope,normal,Z)
        # Roll the snow cap over both gables using the same vertices at
        # the crease. Vary the length of the overhang along the bargeboard.
        rows=[]
        profile=[(-.04,.037,-.54)]
        profile.extend((j/24,.067-.019*(j/24)**2,.07) for j in range(25))
        profile.extend([(1.041,.032,1.5),(1.047,.009,4)])
        for i,(t,h,tilt) in enumerate(profile):
            row=[]
            for j in range(-13,14):
                u=max(-9,min(9,j))
                sign=1 if j>0 else -1
                a=max(0,abs(j)-9)*pi/6
                depth=.008*cos(u*1.47+side)+.005*sin(u*3.8)
                b=top+slope*(t*length+depth*t*t)+Z*(u/9*(d/2+.07))
                # Wind-blown ridges on the slope and melt along the edges.
                snow=h+.009*sin(t*13+u*.78)+.005*cos(t*24+u)
                drip=.007*(1+cos(i*1.32+side))**2
                b+=normal*(snow-(.029+.45*drip)*(1-cos(a)))+Z*(sign*.038*sin(a))
                n=(normal*cos(a)+Z*(sign*sin(a))+slope*(tilt-.16*cos(t*13+u*.78))).normalized()
                row.append((b,n))
            rows.append(row)
        strip('snow',rows,False)
        for sign in [-1,1]:
            for j in range(11):
                t=(j+.43)/11
                c=top+slope*(length*t)+Z*(sign*(d*.5+.073))
                if j%3==2:
                    q=c+Z*(sign*.024)+normal*.016
                    rod('ice',q,q-Y*rand(.033,.078),.008,.0008,6)
                if j%2==1:
                    m.bulb(c-normal*.03+Z*(sign*.019),.011,'light',.062)


def station():
    # Steep front gable, lower waiting room and a gold-trimmed clock tower.
    x=-.113
    z=.015
    box('wood',v(x,.353,z),.53,.434,.447)
    for j in range(11):
        box('plum' if j%2 else 'red',v(x,.185+.035*j,z),.535,.033,.453)
    for side in [-1,1]:
        f=Z*side
        origin=v(x,0,z)+f*.228
        for k in (-1,1):
            box('log',origin+X*(.247*k)+Y*.361,.034,.416,.041)
            window(origin+X*(.164*k)+Y*.364,.081,.142,f)
        box('gold',origin+Y*.52,.54,.013,.036)
        if side>0:
            for i,(p,r) in enumerate([('wood',.085),('cream',.071),('jade',.059)]):
                a=origin+Y*.354+f*(.013+i*.014)
                rod(p,a-f*.018,a+f*.012,r,n=20)
                box(p,a-Y*.097,2*r,.194,.027)
            box('pane',origin+v(0,.372,.055),.082,.072,.012)
            box('wood',origin+v(0,.372,.065),.008,.072,.01)
            m.bulb(origin+v(-.037,.26,.066),.009,'gold')
            for j in range(3):
                box('ice',origin+v(0,.161+.019*j,.127-.039*j),.205-j*.013,.023,.069)
            wreath(origin+v(0,.477,.054),.043)
        else:
            window(origin+Y*.337,.11,.179,f)
            wreath(origin+Y*.488+f*.039,.051,X,f)
    for j in (-1,1):
        window(v(x-.27,.343,z+j*.106),.1,.158,-X,True)
    gable(x,z,.53,.447,.565,.259,True)
    box('wood',v(.338,.301,-.064),.329,.314,.352)
    box('cream',v(.338,.324,-.064),.337,.23,.36)
    for f in (Z,-Z):
        for j in range(2):
            window(v(.288+j*.127,.318,-.064)+f*.182,.079,.114,f)
    window(v(.51,.323,-.064),.127,.135,X,True)
    gable(.338,-.064,.337,.36,.459,.153,False)
    # Slender chimney on the ridge, opposite the tower.
    c=v(-.259,.743,-.076)
    box('wood',c,.084,.338,.087)
    for i in range(6):
        box('log',c+Y*(.04+.024*i),.089,.022,.091)
    box('plum',c+Y*.159,.114,.034,.115)
    ball('snow',c+Y*.182,.076,.022,.074,11,5)
    tower=v(.164,0,-.012)
    box('plum',tower+Y*.586,.229,.861,.253)
    for j in (-1,1):
        for k in (-1,1):
            box('log',tower+v(j*.107,.62,k*.115),.035,.787,.037)
    for h,d,p in [(.668,.261,'gold'),(.697,.295,'wood'),(.719,.302,'snow'),
                  (.751,.263,'brass'),(.995,.269,'gold'),(1.023,.314,'wood')]:
        box(p,tower+Y*h,d,.024,d+.016)
    for i in range(4):
        f=radial(i*pi/2)
        u=Y.cross(f)
        c=tower+Y*.873+f*(.129 if i%2==0 else .12)
        rod('wood',c-f*.009,c+f*.023,.112,n=28)
        rod('gold',c+f*.024,c+f*.036,.104,n=32)
        rod('slate',c+f*.036,c+f*.04,.091,n=32)
        for j in range(12):
            a=tau*j/12
            r=u*sin(a)+Y*cos(a)
            beam('cream',c+f*.044+r*(.061 if j%3==0 else .071),c+f*.044+r*.086,.009,.005,f)
        rod('light',c+f*.043,c+f*.054,.013,n=8)
        window(tower+Y*.607+f*(.13 if i%2==0 else .12),.064,.119,f)
    for i in range(4):
        a=tower+Y*1.032
        d1=radial((i+.5)*pi/2)
        d2=radial((i+1.5)*pi/2)
        rows=[]
        for y,r in [(0,.256),(.027,.229),(.082,.151),(.163,.072),(.241,.026)]:
            n=(d1+d2+Y*(1.48-y*4.4)).normalized()
            rows.append([(a+Y*y+q*r,n) for q in [d1,d2]])
        strip('teal',rows,False)
        for j in range(4):
            p=rows[j][0][0]
            rod('gold',p,rows[j+1][0][0],.009,n=6)
        rod('snow',rows[0][0][0],rows[0][1][0],.019,n=8)
    spun('snow',tower,[(1.191,.067),(1.213,.055),(1.278,.024)],8)
    rod('brass',tower+Y*1.265,tower+Y*1.342,.009)
    m.bulb(tower+Y*1.297,.029,'gold')
    star('gold',tower+Y*1.365,.069,8)
    star('light',tower+Y*1.365,.048,8,Z,X)
    m.lights.append([*(tower+Y*1.365),.185])


def village():
    snowfield()
    station()
    tree(-.499,.236,.69,.19,True)
    for x,z,h,r in [(-.464,-.24,.47,.137),(-.29,-.499,.32,.119),(.49,-.382,.41,.108),
                    (.57,.187,.31,.107),(.122,-.513,.55,.155)]:
        tree(x,z,h,r)
    for x in [-.24,.054]:
        lantern(v(x,.152,.481))
    for x,z in [(-.353,.478),(.269,.437)]:
        ball('snow',v(x,.151,z),.121,.044,.106,13,6)
    for i in range(5):
        p=v(-.107+.029*cos(i),.155,.461+i*.068)
        ball('ice',p,.072,.008,.031,10,4)
    fence(v(-.235,.207,-.681),v(.243,.207,-.681),6)
    for side in (-1,1):
        fence(v(.418*side,.207,.557),v(.197*side,.207,.692),4)
    wreath(v(.505,.432,-.06),.045,Z,X)
    for j in range(3):
        c=v(.348+.064*j,.176,.294+.046*(j%2))
        h=.071 if j!=1 else .096
        box(['jade','red','teal'][j],c,.058,h,.066)
        box('gold',c,.012,h+.006,.069)
        box('gold',c,.061,h+.005,.012)
        m.bulb(c+Y*(h*.5+.009),.013,'red' if j!=1 else 'jade')


def track():
    for i in range(76):
        a=tau*i/76
        r=radial(a)
        box('wood',r*.852+Y*.133,.023,.009,.104,Y.cross(r),Y,r)
    for r in [.819,.885]:
        spun('brass',O,[(.135,r+.006),(.142,r+.005),(.142,r-.005),(.135,r-.006)],120,closed=False)


def express(engine):
    box('iron',Y*.047,.228,.022,.089)
    box('gold',Y*.058,.23,.006,.105)
    for k in [-1,1]:
        box('red',X*(.115*k)+Y*.044,.009,.029,.108)
        rod('iron',Y*.038+X*(.115*k),Y*.038+X*(.128*k),.008)
    if engine:
        c=Y*.107
        spun('plum',c,[(-.041,.044),(.062,.044),(.077,.041)],16,X,Y)
        for x in [-.027,.015,.055]:
            rod('gold',c+X*x,c+X*(x+.006),.046,n=16)
        rod('iron',c+X*.077,c+X*.099,.043,n=16)
        rod('brass',c+X*.099,c+X*.108,.039,n=16)
        rod('iron',c+X*.108,c+X*.111,.031,n=16)
        m.bulb(c+X*.112,.018,'light',.115)
        stack=v(.067,.136,0)
        spun('iron',stack,[(0,.015),(.027,.016),(.053,.029),(.059,.029)],12)
        rod('brass',stack+Y*.053,stack+Y*.061,.032,n=12)
        rod('iron',stack+Y*.061,stack+Y*.063,.023,n=12)
        ball('gold',Y*.151-X*.003,.018,.027,.018)
        box('jade',v(-.075,.107,0),.082,.102,.094)
        for k in (-1,1):
            c=v(-.075,.132,k*.051)
            box('gold',c,.055,.051,.01)
            box('pane',c+Z*(k*.007),.041,.037,.005)
            box('wood',c+Z*(k*.011),.005,.041,.005)
            rod('brass',v(-.039,.076,.044*k),v(.08,.076,.044*k),.008)
        box('red',v(-.075,.169,0),.106,.019,.122)
        ball('snow',v(-.075,.18,0),.067,.014,.082,10,4)
        for i in range(-3,4):
            beam('red',v(.118,.048,i*.014),v(.145,.012,i*.016),.009,.008)
    else:
        box('red',Y*.098,.21,.076,.097)
        box('plum',Y*.118,.212,.041,.102)
        for j in range(-2,3):
            box('brass',v(j*.038,.113,0),.032,.045,.108)
            box('pane',v(j*.038,.113,0),.024,.035,.111)
        box('jade',Y*.148,.231,.023,.117)
        ball('snow',Y*.158,.129,.017,.071,12,5)
        for k in [-1,1]:
            box('gold',v(0,.079,k*.05),.203,.004,.004)
            star('gold',v(0,.08,k*.055),.015)


def wheels():
    for k in [-1,1]:
        a=Z*(k*.035)
        rod('iron',a-Z*.009,a+Z*.009,.031,n=16)
        rod('brass',a+Z*(k*.009),a+Z*(k*.011),.027,n=16)
        rod('red',a+Z*(k*.011),a+Z*(k*.012),.023,n=16)
        a+=Z*(k*.014)
        for j in range(4):
            b=Y*cos(j*pi/4)+X*sin(j*pi/4)
            beam('gold',a-b*.023,a+b*.023,.003,.003)
        m.bulb(a+Y*.011,.006,'cream')


def hand():
    beam('cream',-Y*.016,Y*.052,.009,.004)
    box('gold',Y*.053,.012,.012,.007)


def bake(part):
    vertices=part.vertices
    bounds=BVHTree.FromPolygons(vertices,part.faces,all_triangles=True)
    light=v(.3,.9,.32).normalized()
    rays=[radial(k*2.39996)*sqrt(1-z*z)+Y*z for k in range(28) for z in [(k+.5)/14-1]]
    reach=getattr(part,'reach',.17 if part.name=='Village' else .036)
    ao={}
    uv=[]
    sparks=[(Vector(a[:3]),a[3]) for a in part.special]
    for p,n,key in zip(vertices,part.normals,part.paint):
        assert n.length>.98 and n.length<1.02,(part.name,tuple(p),key)
        glow=key in ('light','pane')
        cache=tuple(round(x,4) for x in (*p,*n))
        if not glow and cache not in ao:
            hit=total=0
            a=p+n*.00046
            for ray in rays:
                dot=n.dot(ray)
                if dot<.04:continue
                distance=bounds.ray_cast(a,ray,reach)[3]
                total+=dot
                if distance is not None:hit+=dot*(1-distance/reach)
            ao[cache]=hit/total
        value=.75+.23*n.dot(light)-ao.get(cache,0)*.78
        if key=='snow' and part.name=='Village':
            if p.y<.212:
                # Shadows of the two figures, animated separately by the player.
                for x,z in [(-.353,.478),(.269,.437)]:
                    value-=.46*clamp(1-((p.x-x)**2+(p.z-z)**2)/.009)**2
                value-=.19*clamp(1-abs(sqrt(p.x*p.x+p.z*p.z)-.852)/.071)
            elif p.y>.43:
                value-=.065+.045*sin(p.y*39+p.z*12)
        fire=max((clamp(1-(p-q).length/r)**2 for q,r in sparks),default=0)
        if glow:
            value=1 if key=='light' else .78+.17*sin(51*p.y)
            fire=.73
        u=.018+.965*clamp(value+fire*.3)
        row=list(PAINT).index(key)
        uv.append((u,(row+.08+min(1,fire*1.68)*.84)/len(PAINT)))
    return uv


def pigment(emission=False):
    # Two-dimensional paint swatches. Each strip runs dark to light, with
    # warm reflected colour towards its lower edge.
    def rgb(s):
        return np.array(list(bytes.fromhex(s)),float)
    def chunk(code,data):
        return struct.pack('>I',len(data))+code+data+struct.pack('>I',zlib.crc32(code+data))
    rows=[]
    u=np.linspace(0,1,256)[:,None]
    for name,(shadow,bright,warm) in PAINT.items():
        for t in np.linspace(0,1,16):
            ink=rgb(bright)*(1-t)+rgb(warm)*t
            colours=rgb(shadow)*(1-u)+ink*u
            if emission:
                if name=='pane':
                    colours=np.tile([255,142,37],(256,1))
                elif name=='light':
                    colours=np.tile([255,192,79],(256,1))
                else:
                    colours=colours*.34
            rows.append(b'\0'+np.rint(colours).astype('uint8').tobytes())
    return (b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',256,len(rows),8,2,0,0,0))
            +chunk(b'IDAT',zlib.compress(b''.join(rows),9))+chunk(b'IEND',b''))


def assembly(doc):
    # Also expose the assembled model at rest in any glTF viewer. Unity
    # reuses the same six meshes with the railway clock as its time source.
    def piece(name,point=O,yaw=0,roll=0,scale=(1,1,1),parent=None):
        a,b=-yaw*pi/360,roll*pi/360
        q=[sin(a)*sin(b),sin(a)*cos(b),cos(a)*sin(b),cos(a)*cos(b)]
        node=dict(name=name,mesh=next(i for i,p in enumerate(parts) if p.name==name),
                  translation=[point.x,point.y,-point.z],rotation=q,scale=scale)
        group=doc['scenes'][0]['nodes'] if parent is None else parent.setdefault('children',[])
        group.append(len(doc['nodes']))
        doc['nodes'].append(node)
        return node
    house=piece('Village')
    piece('Rails')
    for i in range(4):
        normal=radial(i*pi/2)
        base=v(.164,.873,-.012)+normal*(.165 if i%2 else .174)
        piece('Hand',base,90*i,-54,parent=house)
        piece('Hand',base+normal*.008,90*i,61,(1.4,.69,1),parent=house)
    for i in range(3):
        yaw=-7-17.4*i
        carriage=piece('Coach' if i else 'Engine',radial(yaw*pi/180)*.852+Y*.142,yaw)
        for x in [-.074,.074]:
            piece('Wheelset',v(x,.031,0),parent=carriage)


def write(layout=assembly, extra_images=(), title='Keeper’s Station'):
    data=bytearray()
    doc={'asset':{'version':'2.0','generator':'Starlight Cabaret • '+title},
         'scene':0,'scenes':[{'nodes':[]}],'nodes':[],'meshes':[],
         'accessors':[],'bufferViews':[],'textures':[{'source':0,'sampler':0}],
         'samplers':[dict(magFilter=9729,minFilter=9729,wrapS=33071,wrapT=33071)],
         'materials':[dict(name='Painted tin',pbrMetallicRoughness=dict(
             baseColorTexture={'index':0},metallicFactor=.1,roughnessFactor=.52))]}
    def view(blob):
        i=len(doc['bufferViews'])
        doc['bufferViews'].append(dict(buffer=0,byteOffset=len(data),byteLength=len(blob)))
        data.extend(blob)
        data.extend(bytes(-len(data)%4))
        return i
    def attr(a,kind):
        index=kind=='SCALAR'
        a=np.asarray(a,dtype='<u4' if index else '<f4')
        spec=dict(bufferView=view(a.tobytes()),componentType=5125 if index else 5126,type=kind,count=len(a))
        if not index:
            spec.update(min=a.min(axis=0).tolist(),max=a.max(axis=0).tolist())
        doc['accessors'].append(spec)
        return len(doc['accessors'])-1
    doc['images']=[dict(bufferView=view(pigment(flag)),mimeType='image/png') for flag in [False,True]]
    doc['textures'].append({'source':1,'sampler':0})
    doc['materials'][0].update(emissiveTexture={'index':1},emissiveFactor=[1,1,1])
    for image in extra_images:
        doc['images'].append(dict(bufferView=view(image),mimeType='image/png'))
    layout(doc)
    for part in parts:
        print('Baking',part.name,len(part.vertices),'vertices',len(part.faces),'triangles',flush=True)
        uv=bake(part)
        position=np.array(part.vertices)*[1,1,-1]
        normals=np.array(part.normals)*[1,1,-1]
        indices=np.array(part.faces)[:,[0,2,1]]
        a,b,c=position[indices].transpose(1,0,2)
        area=np.cross(b-a,c-a)
        assert np.all(np.linalg.norm(area,axis=1)>1e-11),part.name
        attrs=dict(POSITION=attr(position,'VEC3'),NORMAL=attr(normals,'VEC3'),TEXCOORD_0=attr(uv,'VEC2'))
        prim=dict(attributes=attrs,indices=attr(indices.flatten(),'SCALAR'),material=0)
        mesh=dict(name=part.name,primitives=[prim])
        if part.lights:
            mesh['extras']={'glows':part.lights}
        doc['meshes'].append(mesh)
    doc['buffers']=[{'byteLength':len(data)}]
    head=json.dumps(doc,separators=(',',':')).encode()
    head+=b' '*(-len(head)%4)
    payload=struct.pack('<4sIII4s',b'glTF',2,len(head)+len(data)+28,len(head),b'JSON')+head+struct.pack('<I4s',len(data),b'BIN\0')+data
    OUT.write_bytes(payload)
    print('Baked',len(payload),'bytes',hashlib.sha256(payload).hexdigest())


parts=[]
if __name__ == '__main__':
    m=Part('Village')
    village()
    m=Part('Rails')
    track()
    m=Part('Engine')
    express(True)
    m=Part('Coach')
    express(False)
    m=Part('Wheelset')
    wheels()
    m=Part('Hand')
    hand()
    write()
