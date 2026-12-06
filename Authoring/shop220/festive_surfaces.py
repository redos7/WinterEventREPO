"""Bake seamless festive material tiles, including tangent-space normals and Unity's metallic/smoothness packing.
Run with Python 3 (standard library). These small mipmapped maps are shared by props, HUD icons and stall models.
"""
import binascii
import math
import random
import struct
import zlib
from functools import lru_cache
from pathlib import Path

OUT = Path(__file__).resolve().parents[2] / "Mod" / "FestiveSurfaces"
N = 128
TAU = math.tau
STAGES = 16
def sat(v): return min(1.0, max(0.0, v))
def ease(v):
    t = sat(v)
    return t*t*(3-2*t)
def mix(a,b,t): return a+(b-a)*t

@lru_cache(None)
def grid(w,h,seed):
    rng=random.Random(seed)
    return [rng.random() for _ in range(w*h)]

def noise(u,v,w,h,seed):
    x,y=u*w,v*h; i,j=math.floor(x),math.floor(y)
    dx,dy=ease(x-i),ease(y-j); g=grid(w,h,seed)
    a,b,c,d=(g[((j+jj)%h)*w+(i+ii)%w] for jj,ii in ((0,0),(0,1),(1,0),(1,1)))
    return mix(mix(a,b,dx),mix(c,d,dx),dy)

def cells(u,v,k,seed):
    x,y=u*k,v*k; i,j=math.floor(x),math.floor(y)
    a,b,xtra=grid(k,k,seed),grid(k,k,seed+1),grid(k,k,seed+2)
    best=second=10.; tag=0.
    for jj in range(j-1,j+2):
        for ii in range(i-1,i+2):
            q=(jj%k)*k+ii%k
            d=math.hypot(ii+.18+.64*a[q]-x,jj+.18+.64*b[q]-y)
            if d<best: second,best,tag=best,d,xtra[q]
            elif d<second: second=d
    return best,second-best,tag

def flake(u,v):
    # Six stems and paired side branches, stamped in the pearl wrap.
    x,y=u-.5,v-.5; a=math.atan2(y,x); d=math.hypot(x,y)
    sector=round(a/(TAU/6))*(TAU/6); p=d*math.cos(a-sector); w=abs(d*math.sin(a-sector))
    spine=w+max(0.,p-.275)
    branch=abs(w-(p-.10)*.79)+max(0.,.10-p)+max(0.,p-.19)
    short=abs(w-(p-.18)*.80)+max(0.,.18-p)+max(0.,p-.24)
    return ease(1.-min(spine,branch,short)/.014)

def tile(kind,u,v):
    fine=noise(u,v,61,61,71); cloud=noise(u,v,4,4,23)
    if kind=='paper':
        fiber=noise(u+v+.032*cloud,v,49,22,33); weave=noise(u-v+.024*cloud,u,29,16,81)
        # Small printed lozenges and a cross at their centres.
        x,y=abs(u-.5),abs(v-.5)
        stamp=ease(1-abs(x+y-.33)/.013)*.36 + ease(1-min(x,y)/.009)*ease(1-max(x,y)/.08)
        h=.40*cloud+.13*fiber+.09*weave+.07*stamp
        return .865+.080*fiber+.041*weave+.07*stamp,h,.035+.15*stamp,.27+.12*cloud+.20*stamp,0.
    if kind=='foil':
        p=u*3+v*2+.16*math.sin(TAU*(v+.15*math.sin(TAU*u)))
        q=u*2-v*3+.20*math.cos(TAU*u)
        crease=(1-abs(math.sin(TAU*p)))**6
        intersect=(1-abs(math.sin(TAU*q)))**12
        brush=noise(u+.03*cloud,v,4,54,74)
        h=.60*cloud-.27*crease-.12*intersect+.06*brush
        return .85+.13*cloud-.05*crease+.04*brush,h,.83+.09*brush,.72+.20*cloud-.30*crease-.13*intersect,0.
    if kind=='steel':
        scratch=noise(u+.012*cloud,v,54,3,87)
        band=.5+.5*math.sin(TAU*(u*8+.3*cloud))
        return .80+.16*scratch+.04*band,.3*cloud+.14*scratch,.89+.05*band,.64+.24*scratch,0.
    if kind=='grit':
        d,edge,tag=cells(u,v,21,11)
        ridged=ease(edge/.23);grain=(1.-ease(d/.65))*(.35+.65*tag)
        chip=1. if tag>.84 else 0.
        return .61+.21*tag+.09*ridged+.08*chip+.04*fine, .46*grain+.19*ridged+.14*fine,.12+.53*chip,.12+.20*tag+.36*chip,tag
    if kind=='pearl':
        stamp=flake(u,v)
        facet=.5+.5*math.cos(TAU*(3*u-2*v+.12*math.sin(TAU*(2*v+u))))
        h=.25*cloud+.24*stamp+.07*facet+.055*fine
        return .80+.08*cloud+.07*facet+.09*stamp,h,.16+.25*stamp+.06*facet,.36+.17*facet+.23*stamp,stamp
    if kind=='wood':
        drift=noise(u,v,2,3,94); p=u+.1*drift+.018*math.sin(TAU*v)
        ring=(.5+.5*math.sin(TAU*(6*p+.4*cloud)))**6
        fiber=noise(p,v,35,3,98);split=(1.-fiber)**6
        return .94-.14*ring-.25*split+.045*fiber,.31*cloud+.10*fiber-.14*ring-.18*split,.006,.23+.10*ring,0.
    if kind=='sugar':
        d,edge,tag=cells(u+.021*cloud,v,16,39)
        # A few larger open air pockets, many very shallow pores. Vary diameter and
        # depth separately; equally deep cells make a toasted sweet look like a golf ball.
        pocket=(1-ease(d/(.12+.20*tag)))*ease((tag-.48)/.41)
        small,_,seed=cells(u,v,31,139)
        pore=.38*pocket+.22*(1-ease(small/(.14+.13*seed)))*(.18+.82*seed)
        powder=noise(u+v,v,38,43,177)
        heat=sat(.11+.49*cloud+.34*noise(u,v,2,3,112)+.10*pore)
        return .966+.032*cloud-.10*pore-.019*(1-fine),.40*cloud-.31*pore+.045*fine+.05*powder,0.,.19+.085*cloud+.12*pore,heat
    raise ValueError(kind)

def chunks(tag,b):
    return struct.pack('>I',len(b))+tag+b+struct.pack('>I',binascii.crc32(tag+b)&0xffffffff)
def png(name,channels,px):
    # Sub filter keeps the procedural gradients small.
    raw=bytearray()
    for y in range(N):
        row=px[y*N*channels:(y+1)*N*channels];raw.append(1)
        raw.extend((x-(row[i-channels] if i>=channels else 0))&255 for i,x in enumerate(row))
    (OUT/(name+'.png')).write_bytes(b'\x89PNG\r\n\x1a\n'+chunks(b'IHDR',struct.pack('>2I5B',N,N,8,2 if channels==3 else 6,0,0,0))+chunks(b'IDAT',zlib.compress(raw,9))+chunks(b'IEND',b''))
def byte(x):return round(sat(x)*255)
def bake(kind):
    data=[tile(kind,(x+.5)/N,(y+.5)/N) for y in range(N) for x in range(N)]
    def height(x,y):return data[(y%N)*N+(x%N)][1]
    # Signed texel slopes, with green flipped from PNG's downward row direction.
    strength={'foil':3.4,'paper':1.0,'wood':1.85,'pearl':1.8,'sugar':1.7,'steel':1.5,'grit':2.05}[kind]
    albedo=bytearray();normal=bytearray();finish=bytearray()
    raw=(1.,.956,.875) if kind=='sugar' else (1.,1.,1.)
    for y in range(N):
        for x in range(N):
            val,h,metal,smooth,aux=data[y*N+x]
            dx=(height(x-1,y)-height(x+1,y))*strength
            dy=(height(x,y+1)-height(x,y-1))*strength
            length=math.sqrt(dx**2+dy**2+1)
            normal.extend(byte(.5+.5*k/length) for k in (dx,dy,1))
            albedo.extend(byte(val*c) for c in raw)
            finish.extend((byte(metal),byte(aux),0,byte(smooth)))
    png(kind+'_colour',3,albedo);png(kind+'_normal',3,normal);png(kind+'_finish',4,finish)
    if kind=='sugar':
        for step in range(1,STAGES+1):
            cooked=bytearray()
            for val,_,_,_,heat in data:
                t=step/STAGES; warm=ease((t*(.56+.62*heat)-.03)/.89);crust=ease((t*heat-.36)/.56)
                cooked.extend(byte(val*base*mix(1,g,warm)*mix(1,b,crust)) for base,g,b in zip(raw,(.95,.76,.49),(.67,.54,.49)))
            png('sugar_roast_'+str(step),3,cooked)
if __name__=='__main__':
    OUT.mkdir(exist_ok=True)
    for kind in ('paper','foil','steel','grit','pearl','wood','sugar'):bake(kind)
