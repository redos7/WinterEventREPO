"""Fixture geometry shares four filament materials and three profiles of volumetric flame."""
from math import pi, sin, cos, atan2, hypot, exp

FILAMENTS = ('Filament honey', 'Filament pearl', 'Filament rose', 'Filament amber')

def materials(k):
    for name, color in zip(FILAMENTS, ('ffc477','fff3cb','ff8196','ffa44a')):
        k.paint(name,color,0,2.1)
    for i,hexcolor in enumerate(('ffc17a','fff2c9','ec9179','ffdda0','98caba','ffe2b0','e58884','fff0c4')):
        k.paint('Tree lamp '+str(i),hexcolor,0,2.4)
    for name,color,power in [('Ember skin','bf3b15',.9),('Golden flame','ff9229',1.30),('Wick light','ffe29a',1.46),('Flame edge','e96926',1.05)]:
        k.paint(name,color,0,power)

def bulb(k,p,point,index,radius,material=None):
    x,y,z=point
    k.beam(p,(x,y,z+.65*radius),(x,y,z+1.62*radius),radius*.46,'Bronze',6)
    k.jewel(p,point,radius,material or FILAMENTS[index%4],(.77,.77,1.16),7)

def flame_texture(candle):
    from night_sky import png
    w,h=96,192;pixels=bytearray()
    for row in range(h):
        t=1-row/(h-1)
        for col in range(w):
            ang=2*pi*col/w
            core=exp(-((t-.25)/(.42 if candle else .33))**2)*(.66+.34*cos(2*ang+2.2*t+.5*sin(4*ang-5*t)))
            blue=max(0,1-t/.18)**1.5 if candle else 0
            pixels.extend((int(245-135*blue+9*core),int(94+135*core+8*blue-34*t),int(20+122*core+142*blue)))
    return png(w,h,pixels,3)

def make_flame(k,name,point,radius,height,phase):
    p=k.Part(name);candle=name.startswith('Candle')
    mat=k.paint('Wick radiance' if candle else 'Fire radiance','ffffff')
    p.source_uv=[];p.source_normals=[]
    if name in ('Candle wick 01','Hearth tongue 00'):p.baked_texture=(mat,'image/png',flame_texture(candle))
    rings=[];levels=[(0,.34),(.10,.79),(.23,1),(.42,.86),(.60,.62),(.78,.38),(.92,.16),(1,.014)]
    for t,r in levels:
        lean=.22 if candle else 1
        cx=radius*lean*(.86*sin(phase+5*t)*t+.72*t*t)
        rings.append([(cx+radius*r*cos(j*pi/4),radius*r*.8*sin(j*pi/4)+radius*.43*lean*t*t,height*t) for j in range(8)])
    for j,(a,b) in enumerate(zip(rings,rings[1:])):
        for i in range(8):
            uv=[(i/8,1-levels[j][0]),((i+1)/8,1-levels[j][0]),((i+1)/8,1-levels[j+1][0]),(i/8,1-levels[j+1][0])]
            p.source_uv.extend(uv)
            p.source_normals.extend([(cos(2*pi*u),sin(2*pi*u),.15) for u,v in uv])
            p.shape([a[i],a[(i+1)%8],b[(i+1)%8],b[i]],[(0,1,2,3)],mat)
    k.prototype(p);k.instances.append((name,name,point,phase))

def fire(k,p,location,prefix,radius):
    x,y,z=location
    for i in range(10):
        a=i*2.39996;r=radius*(i/10)**.5
        px=x+r*cos(a);py=y+r*sin(a)*(.4 if prefix=='Hearth' else 1)
        k.jewel(p,(px,py,z-.019),.09,'Ember skin',(1,.77,.3),7)
        make_flame(k,f'{prefix} tongue {i:02}',(px,py,z),.075+.071*(1-i/10),(.19+.55*(1-i/10)+.075*sin(a))*(.87 if prefix=='Hearth' else 1),a)
    spark=k.Part(prefix+' spark mesh')
    k.jewel(spark,(0,0,0),.014,'Golden flame',(.7,.7,1.5),5)
    k.prototype(spark)
    for i in range(8):
        a=i*2.4
        k.instances.append((f'{prefix} spark {i:02}',spark.name,(x+radius*.62*cos(a),y+radius*.55*sin(a),z+.20),0))

def tree(k,mesh,center,angle):
    p=k.Part('Cabaret tree light spiral')
    points=[]; bulbs=132
    for i in range(bulbs):
        t=i/(bulbs-1);a=t*10*pi;h=.73+3.18*t
        bucket=[hypot(x,y) for x,y,z in mesh.v if abs(z-h)<.125 and cos(atan2(y,x)-a)>.972]
        r=(max(bucket) if bucket else 1.35*(1-h/4.23))+.072
        point=(center[0]+r*cos(a+angle),center[1]+r*sin(a+angle),h+center[2])
        points.append(point);bulb(k,p,point,i,.049 if i%5 else .058,'Tree lamp '+str((i//3)%8))
    k.curve(p,[(x,y,z+.043) for x,y,z in points],.009,'Fir',5)
    for i in range(46):
        # Place each metal cap at a visible branch tip and hang its ornament below.
        a=i*2.39996;h=.92+(i%13)/13*2.77
        tips=[(hypot(x,y),x,y,z) for x,y,z in mesh.v if abs(z-h)<.105 and cos(atan2(y,x)-a)>.949]
        if not tips:continue
        _,x,y,z=max(tips);px=center[0]+x*cos(angle)-y*sin(angle);py=center[1]+x*sin(angle)+y*cos(angle);z+=center[2]
        r=.052+.036*(1-h/4);drop=.085+.018*(i%3)
        k.beam(p,(px,py,z),(px,py,z-drop),.008,'Brass',5)
        k.lathe(p,(px,py,z-drop-.029),[(0,.028),(.027,.023)],'Brass',9)
        k.jewel(p,(px,py,z-drop-r-.022),r,('Ruby','Honey','Bronze','Emerald','Cranberry')[i%5],(1,1,1.44 if i%4==0 else 1),10)
    for rad,z in [(.138,4.12),(.087,4.27)]:
        k.jewel(p,(center[0],center[1],z),rad,'Brass',(1,1,1.4),10)
    k.star(p,(center[0],center[1],4.49),.265,'Tree lamp 1',8)
    k.star(p,(center[0],center[1]-.062,4.49),.177,'Brass',8)
    p.finish()
