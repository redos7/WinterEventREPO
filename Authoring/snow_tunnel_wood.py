"""The snow tunnel's sheet of wood (Mod/Grounds/TunnelWood.png), drawn by rule: eight strips, each a board's face along its
length. 0 to 2 browns of the estate's oak and chestnut, 3 weathered grey, 4 dark beam, 5 beam with frost, 6 board with frost,
7 cut ends. Needs numpy and Pillow.    python3 Authoring/snow_tunnel_wood.py"""
import pathlib
import numpy as np
from PIL import Image
W,H,ROWS=1024,512,8;R=H//ROWS;rng=np.random.default_rng(2027)
def noise(w,h,cx,cy):
    """Smooth noise that repeats along the board (x)."""
    g=rng.random((cy+2,cx));x=np.arange(w)/w*cx;y=np.arange(h)/h*cy;i=np.floor(x).astype(int);j=np.floor(y).astype(int);fx=x-i;fy=(y-j)[:,None];fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy)
    a=g[j][:,i%cx]*(1-fx)+g[j][:,(i+1)%cx]*fx;b=g[j+1][:,i%cx]*(1-fx)+g[j+1][:,(i+1)%cx]*fx;return a*(1-fy)+b*fy
BASE=[(116,78,50),(98,63,46),(142,101,72),(120,108,98),(72,49,39),(78,56,46),(112,80,56),(150,112,78)]
sheet=np.zeros((H,W,3))
for r,base in enumerate(BASE):
    y=np.linspace(0,1,R)[:,None]*np.ones((1,W));bend=.10*(noise(W,R,5,2)-.5)
    knots=[(rng.random()*W,.2+.6*rng.random(),rng.uniform(9,17)) for _ in range(4 if r<4 else 2)];x=np.arange(W)[None,:];push=np.zeros((R,W));dark=np.zeros((R,W))
    for kx,ky,size in knots:
        dx=(x-kx+W/2)%W-W/2;dy=(y-ky)*R;d=np.sqrt((dx/2.1)**2+dy**2)/size;push+=.16*np.exp(-d*d*.8)*np.sign(dy+.01)*np.minimum(1,np.abs(dy)/size);dark+=np.exp(-(d*1.5)**4)*.55+.22*np.exp(-((d-1)/.25)**2)
    v=y+bend+push;grain=.5+.5*np.sin(v*2*np.pi*(7+r%3)+5*noise(W,R,3,3));fine=noise(W,R,24,R//2);coarse=noise(W,R,7,3)
    lum=.80+.20*grain**1.5+.20*(fine-.5)+.26*(coarse-.5)-dark
    crack=noise(W,R,9,5);lum-=.42*np.clip((np.abs(((v*3.1)%1)-.5)<.028)*(crack>.58),0,1)
    edge=np.minimum(np.arange(R),np.arange(R)[::-1])[:,None];lum*=1-.42*np.exp(-edge/1.6);lum+=.10*np.exp(-((np.arange(R)-4.)/1.6)**2)[:,None]      # a worn upper edge, a dark seam
    c=np.array(base)[None,None,:]*lum[...,None];c[...,0]*=1+.05*(coarse-.5);c[...,2]*=1-.08*(coarse-.5)
    if r==3:c=c*.9+12
    if r==7:
        rings=.5+.5*np.sin(np.hypot((x%128-64)*.9,(np.arange(R)[:,None]-32)*1.)*.75);c=np.array(base)[None,None,:]*(.72+.30*rings+.12*(fine-.5))[...,None]
    if r in(5,6):
        # Rime, not paint: a soft lip of snow along the upper edge, thinning into single crystals; the grain shows through it.
        up=np.linspace(1,0,R)[:,None] if r==6 else .5+.5*np.abs(np.linspace(-1,1,R))[:,None];f=noise(W,R,9,3)*.55+noise(W,R,31,9)*.3+noise(W,R,97,23)*.15;lip=np.clip(up*1.55-.95+(f-.5)*.9,0,1)**1.4
        speck=np.where(rng.random((R,W))>.86,.30*up*np.clip(f*1.5,0,1),0);speck=(speck+np.roll(speck,1,1)+np.roll(speck,1,0))/2;m=np.clip(lip*.62+speck,0,.72)[...,None];c=c*(1-m)+np.array([176,194,216])[None,None,:]*(.80+.20*lum)[...,None]*m
    for nail in (22,W//2+18) if r in(0,1,2,3,6) else ():
        for ny in (.27,.73):
            d=np.hypot(x-nail,np.arange(R)[:,None]-ny*R);c*=(1-.62*np.exp(-(d/2.6)**2))[...,None]
    sheet[r*R:(r+1)*R]=c
Image.fromarray(np.clip(sheet,0,255).astype(np.uint8)).save(pathlib.Path(__file__).resolve().parents[1]/'Mod/Grounds/TunnelWood.png',optimize=True)
