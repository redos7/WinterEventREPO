"""Noël Express bodywork, articulated narrow-gauge chassis and coach lanterns."""
from math import sin,cos,pi
from meshio_cabaret import import_feature,Vector

def cut_below(part,height):
    """Clip the generated fixed running gear at the footplate and interpolate its UV seams."""
    faces=[]
    for face in part.f:
        result=[]
        for n,b in enumerate(face):
            a=face[n-1];za,zb=part.v[a][2],part.v[b][2]
            if (za>=height)!=(zb>=height):
                t=(height-za)/(zb-za)
                result.append(len(part.v))
                for values in (part.v,part.source_uv,part.source_normals):
                    v=Vector(values[a]).lerp(Vector(values[b]),t)
                    values.append(v.normalized() if values is part.source_normals else v)
            if zb>=height:result.append(b)
        faces.extend((result[0],result[i],result[i+1]) for i in range(1,len(result)-1))
    part.f=faces;part.mi=[0]*len(faces)

def wheel(k, coach=False):
    p=k.Part('Coach spoked wheel' if coach else 'Noel spoked driving wheel')
    radii=[(.349,-.070),(.397,-.078),(.441,-.058),(.441,.058),(.397,.078),(.349,.070)]
    for j,(r,x) in enumerate(radii):
        rr,xx=radii[(j+1)%len(radii)]
        for i in range(24):
            a,b=2*pi*i/24,2*pi*(i+1)/24
            p.shape([(ax,rad*cos(t),rad*sin(t)) for ax,rad,t in [(x,r,a),(xx,rr,a),(xx,rr,b),(x,r,b)]],[(0,1,2,3)],'Iron' if j in (1,2,3) else 'Ruby')
    for i in range(12):
        a=i*pi/6
        k.beam(p,(0,.09*cos(a),.09*sin(a)),(0,.361*cos(a),.361*sin(a)),.031,'Ruby',7,.021)
    k.beam(p,(-.103,0,0),(.103,0,0),.113,'Brass',12)
    for side in (-1,1):
        k.beam(p,(side*.050,.201,0),(side*.096,.201,0),.043,'Bronze',10)
    if coach:
        p.v=[tuple(c*.34/.441 for c in v) for v in p.v]
    return k.prototype(p)

def build(k,x):
    z0=.174;cy=-22.40;coach=-17.10
    p=k.Part('Excursion engine');k.paint('Tripo painted express','ffffff',.17)
    import_feature(k.ROOT/'Tripo/Starfall-Locomotive.glb',p,'express')
    cut_below(p,.925)
    from surface_cleanup import trim_painted_faces
    trim_painted_faces(p)
    p.v=[(a,b,z+.022) for a,b,z in p.v]
    k.prototype(p);k.instances.append((p.name,p.name,(x,cy,z0),pi/2))
    p=k.Part('Express fitted chassis')
    k.block(p,(0,0,.876),(1.58,5.03,.18),'Ruby',bevel=.045)
    for side in (-1,1):
        k.block(p,(side*.46,0,.725),(.135,4.79,.223),'Iron',bevel=.021)
        k.block(p,(side*.792,-.035,.925),(.022,4.79,.035),'Brass')
        for i in range(18):
            k.jewel(p,(side*.808,-2.22+i*.26,.862),.026,'Bronze',(.62,1,1),6)
        k.beam(p,(side*.54,-2.36,.49),(side*.54,-1.88,.49),.16,'Bronze',14)
    for end in (-2.56,2.55):
        k.block(p,(0,end,.71),(1.6,.18,.32),'Cranberry',bevel=.032)
        for side in (-.56,.56):k.beam(p,(side,end,.69),(side,end+(.15 if end>0 else -.15),.69),.127,'Iron',12)
    for j in range(9):
        lateral=(j-4)*.17
        k.beam(p,(lateral,-2.54,.63),(lateral*.82,-2.91+.23*abs(lateral),.28),.032,'Bronze',6)
    k.prototype(p);k.instances.append((p.name,p.name,(x,cy,z0),0))
    wh=wheel(k)
    for side in (-1,1):
        for i,off in enumerate((-1.67,-.55,.57,1.69)):
            k.instances.append((f'Express wheel {side} {i}',wh,(x+side*.59,cy+off,z0+.441),0))
        rod=k.Part('Express side rod '+str(side))
        k.beam(rod,(0,-1.67,0),(0,1.69,0),.043,'Bronze',8)
        for off in (-1.67,-.55,.57,1.69):
            k.beam(rod,(-.037,off,0),(.037,off,0),.069,'Brass',10)
        k.prototype(rod);k.instances.append((rod.name,rod.name,(x+side*.727,cy,z0+.441),0))
    p=k.Part('Express wreath and lamps')
    # A wreath and coach lamps face out, beyond the broadest section of the smokebox.
    for i in range(36):
        a=2*pi*i/36;r=.355
        c=(r*cos(a),-1.994,1.72+r*sin(a))
        k.jewel(p,c,.108,'Leaf' if i%3 else 'Fir',(1,.60,.86),6)
        if i%4==1:k.jewel(p,(c[0],c[1]-.074,c[2]),.036,'Berry',n=7)
    k.bow(p,(0,-2.089,1.40),.47)
    k.beam(p,(0,-1.81,2.14),(0,-2.06,2.14),.134,'Brass',14)
    k.beam(p,(0,-2.063,2.14),(0,-2.08,2.14),.104,'Filament pearl',14)
    for side in (-1,1):
        for j in range(15):
            y=-2.24+j*.306;z=.99+.055*cos(j*pi/4)
            k.jewel(p,(side*.808,y,z),.041,'Filament honey' if j%3 else 'Filament rose',n=8)
    k.prototype(p);k.instances.append((p.name,p.name,(x,cy,z0),0))
    k.light('Express headlamp',(x,cy-2.10,2.315),148,(1,.77,.45),.22,10)
    # Passenger deck, opposing padded benches and open entrances share the physics dimensions.
    p=k.Part('Excursion carriage')
    k.block(p,(0,0,.75),(1.72,4.48,.18),'Cranberry',bevel=.045)
    for j in range(17):
        k.block(p,(0,(j-8)*.255,.856),(1.61,.248,.035),'OakLight' if j%3 else 'Oak',bevel=.006)
    for side in (-1,1):
        k.block(p,(side*.49,0,.655),(.14,4.15,.16),'Iron',bevel=.025)
        for end in (-1,1):
            k.block(p,(side*.59,end*1.06,1.03),(.44,1.70,.30),'Oak',bevel=.035)
            k.block(p,(side*.59,end*1.06,1.205),(.46,1.72,.10),'Wine',bevel=.04)
            k.block(p,(side*.80,end*1.06,1.39),(.10,1.72,.43),'Emerald',bevel=.045)
            k.block(p,(side*.80,end*1.06,1.605),(.115,1.73,.034),'Brass',bevel=.012)
        k.block(p,(side*.94,0,.55),(.25,.60,.09),'OakLight',bevel=.016)
    for y in (-1.52,1.52):
        k.beam(p,(-.66,y,.34),(.66,y,.34),.058,'Iron',12)
    for y in (-2.14,2.14):
        k.block(p,(0,y,1.08),(1.67,.095,.42),'Cranberry',bevel=.025)
        k.block(p,(0,y,1.30),(1.69,.11,.035),'Brass',bevel=.012)
        k.beam(p,(0,y,.60),(0,y*1.16,.60),.085,'Bronze',10)
    k.prototype(p);k.instances.append((p.name,p.name,(x,coach,z0),0))
    rim=wheel(k,coach=True)
    for i in range(4):
        k.instances.append((f'Coach wheel {i}',rim,(x+(-.59 if i%2==0 else .59),coach+(-1.52 if i<2 else 1.52),.171+.34),0))
    p=k.Part('Express coach fairy lights')
    for side in (-1,1):
        xx=side*.85
        pts=[(xx,-2.04+j*.17,1.31-.13*sin(pi*j/12)**2) for j in range(25)]
        k.curve(p,pts,.017,'Fir',6)
        for j,(xx,y,z) in enumerate(pts):
            if j%2==0:k.jewel(p,(xx,y,z-.039),.042,('Filament pearl','Filament rose','Filament honey')[(j//2)%3],n=7)
        for end in (-1.98,1.98):
            k.beam(p,(xx,end,1.13),(xx,end,1.52),.031,'Bronze',6)
            k.jewel(p,(xx,end,1.59),.095,'AmberGlass',(.73,.73,1.2),8)
            k.lathe(p,(xx,end,1.67),[(0,.089),(.044,.06),(.064,.015)],'Brass',8)
    k.prototype(p);k.instances.append((p.name,p.name,(x,coach,z0),0))
    k.light('Express carriage lantern',(x,coach,1.98),45,(1,.58,.27),.2,3.0)
