"""Layered northern sky, with a separate cratered lunar surface and drifting veils."""
from math import sin, cos, pi, exp, sqrt, asin, atan2
from random import Random
import struct, zlib

MOON_BEARING, MOON_ELEVATION = 1.21, 1.09

def png(w,h,pixels,channels):
    def chunk(tag,b):
        return struct.pack('>I',len(b))+tag+b+struct.pack('>I',zlib.crc32(tag+b))
    stride=w*channels
    scan=b''.join(b'\0'+pixels[i:i+stride] for i in range(0,len(pixels),stride))
    return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2 if channels==3 else 6,0,0,0))+chunk(b'IDAT',zlib.compress(scan,8))+chunk(b'IEND',b'')

def panorama(w=2560,h=896,baked_stars=True):
    pix=bytearray(w*h*3);rng=Random(3517)
    angles=[-pi+2*pi*(i+.5)/w for i in range(w)]
    glows=[cos(a-MOON_BEARING) for a in angles]
    for row in range(h):
        e=pi/2-(row+.5)*1.72/h
        haze=exp(-max(0,e)*6.1)
        for i,a in enumerate(angles):
            dot=cos(e)*cos(MOON_ELEVATION)*glows[i]+sin(e)*sin(MOON_ELEVATION)
            halo=exp(-sqrt(max(0,2-2*dot))*14)*42
            band=.5+.5*cos(2*a+e*3)
            # A broad, broken winter star river runs between cloud windows.
            lat=e-(.59+.34*sin(a-.85)+.14*sin(2*a+.72))
            cloud=exp(-(lat/.16)**2)*(.48+.52*(.5+.5*cos(3*a+8*e+1.6*sin(7*a))))
            dust=exp(-((lat-.025*sin(8*a))/.037)**2)
            grain=rng.random()*1.5+cloud*(6+7*rng.random())*(1-.8*dust)
            j=(row*w+i)*3
            pix[j:j+3]=bytes(int(v+halo+grain) for v in (8+33*haze+band,14+34*haze+2*band,30+40*haze+3*band))
    for _ in range(2300 if baked_stars else 0):
        x=rng.randrange(w);y=rng.randrange(3,int(h*.88))
        power=rng.randrange(38,165);size=1 if power>100 else 0
        for dy in range(-size,size+1):
            for dx in range(-size,size+1):
                ix=((y+dy)*w+(x+dx)%w)*3
                for c in range(3):pix[ix+c]=min(255,int(pix[ix+c]+power*(.83+.08*c)/(1+5*(dx*dx+dy*dy))))
    return png(w,h,pix,3)

def lunar_texture(n=768):
    rng=Random(8841);field=bytearray(n*n)
    maria=[(-.31,.35,.33,.20),(-.43,.02,.20,.32),(.04,.19,.23,.20),(.37,.18,.22,.19),(.24,-.09,.13,.16),(-.11,-.43,.15,.13)]
    for y in range(n):
        v=1-2*(y+.5)/n
        for x in range(n):
            u=2*(x+.5)/n-1;nz=sqrt(max(0,1-u*u-v*v))
            light=max(0,.57*u+.15*v+.8*nz)
            mariaShade=sum(39*exp(-((u-a)/rx)**2-((v-b)/ry)**2) for a,b,rx,ry in maria)
            rough=6*sin(u*22+3*sin(v*12))*cos(31*v)+2.6*sin(84*v+4*sin(15*u))+rng.uniform(-2,2)
            # A bright southern ray crater and faint ejecta streaks across the highlands.
            dx,dy=u-.11,v+.62;dist=sqrt(dx*dx+dy*dy);theta=atan2(dy,dx)
            rays=(.5+.5*cos(19*theta+2*sin(7*theta)))**16
            rough+=21*rays*exp(-dist*3)+15*exp(-((dist-.033)/.008)**2)
            field[y*n+x]=int(max(0,min(255,71+139*light+.19*light*32-mariaShade+rough)))
    for _ in range(900):
        cx,cy=rng.uniform(.06,.94)*n,rng.uniform(.06,.94)*n;r=rng.uniform(1.6,12)**1.14
        if ((cx-n/2)**2+(cy-n/2)**2)>(n*.496-r)**2:continue
        for y in range(max(0,int(cy-r*1.4)),min(n,int(cy+r*1.4)+1)):
            for x in range(max(0,int(cx-r*1.4)),min(n,int(cx+r*1.4)+1)):
                dx,dy=(x-cx)/r,(y-cy)/r;d=sqrt(dx*dx+dy*dy)
                delta=-14*exp(-3*d*d)+(11+20*dx-6*dy)*exp(-((d-.91)*6)**2)
                i=y*n+x;field[i]=int(max(0,min(248,field[i]+delta)))
    rgb=bytearray()
    for v in field:rgb.extend((min(255,v+8),min(255,v+8),min(255,v+9)))
    return png(n,n,rgb,3)

def veil(kind,w=1024,h=256):
    pixels=bytearray()
    for y in range(h):
        e=pi/2-y*1.72/h
        for x in range(w):
            a=x*2*pi/w-pi
            if kind=='Aurora':
                ridge=.52+.13*sin(2*a)+.08*cos(5*a+.4)
                d=e-ridge;fold=.36+.64*(.5+.5*cos(52*a+4*sin(9*a)+d*3))**2
                alpha=(exp(-max(d,0)*9+min(d,0)*48)*fold*(.55+.45*cos(a-1.4))*158)
                pixels.extend((61+int(35*max(0,min(d*3,1))),146,149,min(255,max(0,int(alpha)))))
            else:
                warp=.065*sin(3*a+.5)+.044*cos(7*a)
                puff=sin(23*(e-warp)+1.8*cos(3*a))+ .52*sin(44*e+6*a+2*sin(9*a))+.23*cos(77*e+11*a)
                alpha=max(0,puff-.29)*39*exp(-((e-.35)/.31)**2)
                pixels.extend((45,54,77,min(58,int(alpha))))
    return png(w,h,pixels,4)

def shell(k,label,material,radius,texture):
    p=k.Part(label);p.source_uv=[];p.source_normals=[]
    name=k.paint(material,'ffffff');p.baked_texture=(name,'image/png',texture)
    for j in range(28):
        for i in range(96):
            points=[]
            for u,v in [(i/96,j/28),((i+1)/96,j/28),((i+1)/96,(j+1)/28),(i/96,(j+1)/28)]:
                a=-pi+2*pi*u;e=pi/2-v*1.72
                x,y,z=cos(a)*cos(e),sin(a)*cos(e),sin(e)
                points.append((radius*x,radius*y,radius*z))
                p.source_normals.append((-x,-y,-z));p.source_uv.append((u,v))
            p.shape(points,[(0,2,3)] if j==0 else [(0,1,2,3)],name)
    k.prototype(p);k.instances.append((label,label,(0,-15,0),0))

def build_sky(k):
    shell(k,'Moon and aurora sky','Midwinter sky',148,panorama())
    shell(k,'Auroral curtains','Sky aurora',132,veil('Aurora'))
    shell(k,'Passing cirrus','Sky cirrus',107,veil('Cloud'))
    stars(k)
    a,e=MOON_BEARING,MOON_ELEVATION
    d=(cos(a)*cos(e),sin(a)*cos(e),sin(e));right=(-sin(a),cos(a),0);up=(-cos(a)*sin(e),-sin(a)*sin(e),cos(e))
    p=k.Part('Lunar mare');p.source_uv=[];p.source_normals=[]
    mat=k.paint('Lunar surface','ffffff');p.baked_texture=(mat,'image/png',lunar_texture())
    for ring in range(32):
        for j in range(96):
            pts=[]
            for i,sector in ((ring,j),(ring+1,j),(ring+1,j+1),(ring,j+1)):
                phi=pi*.5*i/16;theta=2*pi*sector/96
                u,v=sin(phi)*cos(theta),sin(phi)*sin(theta);nz=cos(phi)
                norm=[u*r+v*h-nz*f for r,h,f in zip(right,up,d)]
                pts.append(tuple(f*129+10.1*n for f,n in zip(d,norm)))
                p.source_normals.append(norm);p.source_uv.append(((u+1)/2,(1-v)/2))
            p.shape(pts,[(0,2,1)] if ring==0 else [(0,3,1)] if ring==31 else [(0,3,2,1)],mat)
    k.prototype(p);k.instances.append((p.name,p.name,(0,-15,0),0))

def stars(k):
    rng=Random(7419)
    p=k.Part('Winter star field')
    for bank in range(12):
        mat=k.paint('Stellar '+str(bank),('ccdffc','fff0cf','dcecff','e3ddff')[bank%4],0,1.8)
        for j in range(46):
            a=rng.random()*2*pi;e=asin(rng.uniform(.075,.994))
            radius=142;size=rng.uniform(.22,.49)*(1.55 if j%7==0 else 1)
            centre=(radius*cos(a)*cos(e),radius*sin(a)*cos(e),radius*sin(e))
            right=(-sin(a),cos(a),0);up=(-cos(a)*sin(e),-sin(a)*sin(e),cos(e))
            shape=[]
            for n in range(8):
                theta=pi*n/4;arm=size*(.47 if n%2 else 1)
                shape.append(tuple(v+arm*(r*cos(theta)+h*sin(theta)) for v,r,h in zip(centre,right,up)))
            p.shape([centre]+shape,[(0,(j+1)%8+1,j+1) for j in range(8)],mat)
    k.prototype(p);k.instances.append((p.name,p.name,(0,-15,0),0))
