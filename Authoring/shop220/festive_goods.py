"""Build the four small, metre-scale shop props and their short mono Foley. Python stdlib only."""
import json
import math
import random
import struct
import wave
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TAU = math.tau

# sRGB colours, metallic and perceptual roughness. The loader and the preview use the same GLB.
PAINT = {
    'cranberry': ('a32a42', .12, .50), 'foil': ('f2c574', .52, .30),
    'ivory': ('f5e2ad', .1, .50), 'pull': ('6d1832', .04, .65),
    'wire': ('c7a791', .52, .38), 'grit': ('797064', .24, .85), 'mica': ('c0a992', .38, .75),
    'blue': ('457692', .09, .48), 'fold': ('25475f', .12, .49), 'frost': ('d9f4ed', .10, .44),
    'birch': ('b68150', .02, .78), 'bark': ('7d513a', .02, .75),
    'sugar': ('fff2de', .00, .90), 'dimple': ('f6e3c9', .00, .88)
}

def lin(v):
    x = int(v, 16) / 255.
    return x / 12.92 if x < .04045 else ((x+.055)/1.055)**2.4

def sub(a,b): return tuple(x-y for x,y in zip(a,b))
def cross(a,b): return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def unit(a):
    norm = math.sqrt(sum(x*x for x in a))
    return tuple(x/norm for x in a) if norm else (0.,1.,0.)

class Model:
    def __init__(self,name):
        self.name, self.v, self.norm, self.tris = name, [], [], defaultdict(list)

    def skin(self, rings, paints):
        # Rings circle +Y, CCW seen from below. Seam vertices are shared so lighting crosses it.
        base, n = len(self.v), len(rings[0])
        for j,r in enumerate(rings):
            for i,v in enumerate(r):
                tangent = sub(r[(i+1)%n],r[(i-1)%n])
                rise = sub(rings[min(j+1,len(rings)-1)][i],rings[max(0,j-1)][i])
                self.v.append(v)
                self.norm.append(unit(cross(rise,tangent)))
        for j,paint in enumerate(paints):
            for i in range(n):
                a = base+j*n+i; b = base+j*n+(i+1)%n
                self.tris[paint].extend([a,a+n,b, b,a+n,b+n])
        for j,sign,paint in [(0,-1,paints[0]),(len(rings)-1,1,paints[-1])]:
            r=rings[j]; p=len(self.v); norm=unit(cross(sub(r[2],r[1]),sub(r[1],r[0])))
            rise=sub(rings[-1][0],rings[0][0])
            if sum(a*b for a,b in zip(norm,rise))*sign<0: norm=tuple(-x for x in norm)
            self.v.extend(r); self.norm.extend([norm]*n)
            for i in range(1,n-1):
                self.tris[paint].extend([p,p+i+1,p+i] if sign==1 else [p,p+i,p+i+1])

    def lathe(self,profile,paints,n=20,shape=None):
        rings=[]
        for j,(y,r) in enumerate(profile):
            ring=[]
            for i in range(n):
                a = TAU*i/n
                ring.append(shape(y,r,a,j) if shape else (r*math.cos(a),y,r*math.sin(a)))
            rings.append(ring)
        self.skin(rings, paints if isinstance(paints,list) else [paints]*(len(rings)-1))

    def rod(self,p,q,r,paint,n=8):
        axis=unit(sub(q,p))
        u=unit(cross(axis, (0,0,1) if abs(axis[2])<.8 else (1,0,0)))
        v=cross(u,axis)
        rings=[[tuple(end[d]+r*(u[d]*math.cos(i*TAU/n)+v[d]*math.sin(i*TAU/n)) for d in range(3)) for i in range(n)] for end in [p,q]]
        self.skin(rings,[paint])

    def write(self):
        data=bytearray(); views=[]; access=[]; prim=[]; mats=[]
        def acc(rows,typ,fmt,bounds=False):
            while len(data)%4: data.append(0)
            start=len(data); count=len(rows)
            for row in rows: data.extend(struct.pack('<'+fmt,*row))
            views.append(dict(buffer=0,byteOffset=start,byteLength=len(data)-start))
            a=dict(bufferView=len(views)-1,componentType=5123 if fmt=='H' else 5126,count=count,type=typ)
            if bounds: a.update(min=list(map(min,zip(*rows))),max=list(map(max,zip(*rows))))
            access.append(a); return len(access)-1
        attr=dict(POSITION=acc(self.v,'VEC3','fff',True),NORMAL=acc(self.norm,'VEC3','fff'),
                  TEXCOORD_0=acc([(0.,0.)]*len(self.v),'VEC2','ff'))
        for i,(key,idx) in enumerate(self.tris.items()):
            hexcol,metal,rough=PAINT[key]; rgb=[lin(hexcol[i:i+2]) for i in (0,2,4)]
            mats.append(dict(name=key,pbrMetallicRoughness=dict(baseColorFactor=rgb+[1.],metallicFactor=metal,roughnessFactor=rough)))
            prim.append(dict(attributes=attr,indices=acc([(v,) for v in idx],'SCALAR','H'),material=i))
        while len(data)%4: data.append(0)
        doc=dict(asset=dict(version='2.0'),scene=0,scenes=[dict(nodes=[0])],nodes=[dict(mesh=0,name=self.name)],
                 meshes=[dict(name=self.name,primitives=prim)],materials=mats,accessors=access,bufferViews=views,buffers=[dict(byteLength=len(data))])
        j=json.dumps(doc,separators=(',',':')).encode()
        j+=b' '*(-len(j)%4)
        (ROOT/'Mod/StageProps'/f'Festive{self.name}.glb').write_bytes(struct.pack('<4sII',b'glTF',2,len(data)+len(j)+28)+struct.pack('<I4s',len(j),b'JSON')+j+struct.pack('<I4s',len(data),b'BIN\x00')+data)

def popper():
    m=Model('Popper')
    m.lathe([(-.045,.025),(-.04,.030),(-.029,.030),(-.027,.028),(.042,.038),(.047,.039),(.121,.053),(.128,.055),(.138,.055),(.140,.050)],
            ['foil','foil','foil','cranberry','foil','cranberry','foil','foil','ivory'],24)
    def sash(y,r,a,j):
        y+=.015*math.sin(a*2.)
        r=.028+(y+.027)*.155+.0012
        return (r*math.cos(a),y,r*math.sin(a))
    m.lathe([(.073,.043),(.079,.043)],'ivory',32,sash)
    cord=[(0,-.043,0),(.004,-.061,0),(.016,-.068,0),(.013,-.082,0)]
    for p,q in zip(cord,cord[1:]):m.rod(p,q,.0026,'ivory')
    m.lathe([(-.092,.003),(-.088,.007),(-.084,.007),(-.082,.003)],'pull',12,lambda y,r,a,j:(.013+r*math.cos(a),y,r*math.sin(a)))
    m.write()

def sparkler():
    m=Model('Sparkler')
    m.lathe([(-.044,.0032),(.103,.0032),(.106,.006),(.116,.006)],['wire','foil','foil'],12)
    def granular(y,r,a,j):
        rr=r*(1+.07*math.cos(3*a+j)+.06*math.cos(5*a-j))
        return (rr*math.cos(a),y,rr*math.sin(a))
    profile=[(.114,.005),(.117,.009)]+[(.12+j*.007,.009) for j in range(28)]+[(.315,.007),(.318,.003)]
    m.lathe(profile,'grit',14,granular)
    rng=random.Random(181)
    for _ in range(36):
        a=rng.random()*TAU; y=.12+.187*rng.random()
        x,z=math.cos(a)*.009,math.sin(a)*.009
        m.rod((x,y,z),(x,y+.0019,z),.0009,'mica',5)
    m.write()

def confetti():
    m=Model('Confetti')
    def pouch(y,r,a,j):
        x=math.copysign(abs(math.cos(a))**.53,math.cos(a))
        z=math.copysign(abs(math.sin(a))**.72,math.sin(a))
        depth=[.006,.009,.027,.032,.031,.012,.007,.005][j]
        return (r*x,y+(.003*math.cos(a*8) if j==7 else 0),z*depth)
    m.lathe([(-.055,.047),(-.045,.047),(-.035,.045),(.013,.049),(.058,.047),(.073,.043),(.081,.049),(.094,.051)],
            ['fold','frost','blue','blue','blue','frost','fold'],24,pouch)
    for s in [-1,1]:
        for j in range(6):
            a=j*TAU/6; dx,dy=math.cos(a),math.sin(a)
            def pt(t,v=0):
                return (dx*t-dy*v,.014+dy*t+dx*v,s*(.0335-.0005*t/.02))
            m.rod(pt(0),pt(.024),.0015,'frost',6)
            for v in [-.006,.006]:m.rod(pt(.013),pt(.019,v),.0013,'frost',6)
    m.write()

def marshmallow():
    m=Model('Marshmallow')
    m.lathe([(-.052,.004),(-.049,.007),(.013,.007),(.025,.0055),(.26,.0039),(.35,.0025)],['bark','birch','bark','birch','birch'],14)
    def pillow(y,r,a,j):
        rr=r*(1+.026*math.cos(a*3+.5)+.021*math.sin(a*2-.8))
        return (.003+rr*math.cos(a),y+.0017*math.sin(a*2+.35*j),rr*math.sin(a)*.96)
    m.lathe([(.245,.024),(.249,.035),(.257,.045),(.268,.049),(.287,.051),(.310,.050),(.324,.047),(.332,.040),(.337,.027),(.338,.012)],
            'sugar',32,pillow)
    # Small caramel spots project off the same curved side as the sugar and darken during roasting.
    rng=random.Random(29)
    for i in range(18):
        a=TAU*rng.random();y=.273+rng.random()*.033
        rr=.0505*(1+.026*math.cos(a*3+.5)+.021*math.sin(a*2-.8))
        centre=(.003+rr*math.cos(a),y,rr*math.sin(a)*.96)
        tangent=(-math.sin(a),0,math.cos(a))
        p=len(m.v);normal=(math.cos(a),0,math.sin(a));m.v.append(centre);m.norm.append(normal)
        size=rng.uniform(.002,.0045)
        for k in range(8):
            t=k*TAU/8
            m.v.append(tuple(centre[d]+size*math.cos(t)*tangent[d]+(size*.65*math.sin(t) if d==1 else 0) for d in range(3)))
            m.norm.append(normal)
        for k in range(8):m.tris['dimple'].extend([p,p+1+(k+1)%8,p+1+k])
    m.write()

def foley(name, seconds, pulses, airy):
    rate=24000; rng=random.Random(name); low=band=0.; samples=[]
    for i in range(int(rate*seconds)):
        t=i/rate
        env=sum(strength*min(1,(t-at)*450)*math.exp(-(t-at)/decay) for at,strength,decay in pulses if t>at)
        white=rng.uniform(-1,1);low+=(white-low)*(.34 if airy else .17);band+=(low-band)*.08
        edge=min(1,t/.005,(seconds-t)/.012)
        samples.append(edge*env*((low-band)*.85+white*.10 if airy else low*.85+band*.35))
    gain=.65/max(abs(s) for s in samples)
    with wave.open(str(ROOT/'Audio'/f'shop-{name}.wav'),'wb') as out:
        out.setparams((1,2,rate,0,'NONE','not compressed'))
        out.writeframes(struct.pack('<'+'h'*len(samples),*(round(32767*gain*s) for s in samples)))

if __name__=='__main__':
    popper(); sparkler(); confetti(); marshmallow()
    foley('paper', .46, [(0,1,.043),(.047,.55,.047),(.13,.32,.09),(.24,.14,.065)],True)
    foley('toast', .42, [(0,.38,.08),(.07,1,.011),(.12,.5,.027),(.20,.42,.020),(.27,.24,.026)],True)
    foley('bite', .31, [(0,.9,.037),(.065,.55,.045),(.15,.22,.054)],False)
