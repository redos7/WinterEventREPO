"""An annex stair, a faceted observing dome and an ice gallery, built at player scale."""
from math import atan2, cos, hypot, pi, sin

def archive(k,p,slab,wall):
    slab(p,'Wing floor',(-23,-12,-.12),(4,4,.24),'Oak')
    wall(p,-21,-10,-21,-7.5,'Petrol')
    wall(p,-25,-10,-21,-10,'Petrol',True)
    wall(p,-25,-14,-21,-14,'Petrol')
    wall(p,-25,-14,-25,-10,'Chestnut',True)
    k.block(p,(-23,-12,3.48),(4.08,4.1,.16),'Walnut')
    for i in range(8):
        x=-21.03-i*.27;h=(i+1)*.115
        k.block(p,(x,-12.85,h/2),(.269,1.68,h),'OakLight',bevel=.012)
        k.block(p,(x+.119,-12.85,h-.022),(.027,1.69,.022),'Bronze')
    landing=(-24.0,-12.85,.86)
    k.block(p,landing,(1.88,1.69,.12),'Chestnut')
    k.solid('Archive upper landing',landing,(1.88,1.69,.12))
    ramp=k.Part('Walk ramp archive')
    # Continuous walkable surface between the individual tread noses.
    ramp.shape([(-20.76,-13.68,.015),(-20.76,-12.02,.015),(-23.08,-12.02,.935),(-23.08,-13.68,.935)],[(0,1,2,3)],'Chestnut')
    ramp.finish()
    for y in [-13.71,-11.99]:
        pts=[(-20.89,y,.80),(-23.02,y,1.71),(-24.76,y,1.71)]
        k.curve(p,pts,.045,'Bronze',8)
        for i in range(7):
            x=-21.06-i*.56;h=min(.92,.115+(.0 if i==0 else i*.236))
            k.beam(p,(x,y,h),(x,y,h+.72),.044,'OakLight',7)
            k.solid('Archive rail post',(x,y,h+.37),(.085,.085,.74))
    for i in range(5):
        x=-24.66+i*.68
        k.block(p,(x,-10.37,1.53),(.61,.42,2.79),'Chestnut',bevel=.04)
        for j in range(5):
            k.block(p,(x,-10.61,.43+j*.53),(.52,.12,.40),'Petrol')
            for n in range(4):
                k.block(p,(x+(n-1.5)*.113,-10.69,.38+j*.53),(.088,.15,.25+.065*sin(i+j+n)),('Wine','OakLight','Emerald')[(i+j+n)%3])
    desk=(-24.48,-12.80,1.29)
    k.block(p,desk,(.60,1.16,.72),'Walnut',bevel=.055)
    k.solid('Ledger lectern',desk,(.60,1.16,.72))
    k.block(p,(-24.47,-12.8,1.72),(.75,1.29,.15),'OakLight',bevel=.04)
    for side in (-1,1):
        k.block(p,(-24.44,-12.8+side*.214,1.814),(.48,.402,.044),'Ivory',bevel=.014)
        for line in range(5):
            k.block(p,(-24.58+line*.064,-12.8+side*.215,1.840),(.009,.29-.035*(line%3),.005),'Bronze')
    k.block(p,(-24.42,-12.8,1.843),(.46,.033,.009),'Cranberry')
    k.lathe(p,(-24.44,-12.32,1.8),[(0,.097),(.05,.09),(.18,.04),(.24,.07)],'Brass',10)
    k.jewel(p,(-24.44,-12.32,2.11),.088,'Filament honey',(1,1,1.28))
    for x in (-24.3,-22.1):
        k.jewel(p,(x,-10.86,2.75),.079,'Filament honey',(1,1,1.22))
        k.light('Archive shelf '+str(x),(x,-11.34,2.34),38,(1,.72,.46),.18,3.2)
    k.light('Archive stair lamp',(-23.94,-12.57,2.59),59,(1,.67,.37),.28,4.2)

def observatory(k,slab):
    p=k.Part('22 | Octagonal observing chamber')
    cx,cy=17,-10.75
    outline=[(13,-12.12),(14.55,-14),(18.76,-14),(21,-12.40),(21,-9.12),(19.32,-7.50),(14.63,-7.50),(13,-9.38)]
    k.solid('Wing floor',(cx,cy,-.12),(8,6.5,.24))
    k.layers(p,[[(x,y,h) for x,y in outline] for h in (-.23,.006)],'TileC')
    for i,(x,y) in enumerate(outline):
        bx,by=outline[(i+1)%8]
        if i==7:continue
        angle=atan2(by-y,bx-x);span=hypot(bx-x,by-y);mx,my=(x+bx)/2,(y+by)/2
        k.block(p,(mx,my,.46),(span,.19,.92),'Petrol',angle)
        k.block(p,(mx,my,1.0),(span,.24,.12),'OakLight',angle,.025)
        k.solid('Observatory glazing',(mx,my,1.65),(span,.18,3.30),angle)
        if i==5:k.block(p,(mx,my,2.02),(span,.19,1.86),'Midnight',angle)
        else:
            k.block(p,(mx,my,2.08),(span,.035,2.02),'WindowGlass',angle)
            k.beam(p,(x,y,1.04),(bx,by,3.10),.034,'Bronze',7)
        k.beam(p,(x,y,.06),(x,y,3.35),.095,'Bronze',8)
        k.beam(p,(x,y,3.25),(bx,by,3.25),.094,'Oak',8)
    # Open the southeast wedge over the terrace. The remaining meridians curve above the telescope.
    def point(i,t):
        x,y=outline[i%8];return (cx+(x-cx)*cos(t),cy+(y-cy)*cos(t),3.25+2.32*sin(t))
    for i in range(8):
        arc=[point(i,j*pi/18) for j in range(10)]
        k.curve(p,arc,.077,'Bronze',8)
        for j in range(8):
            a,b=j*pi/18,(j+1)*pi/18
            if i not in (1,2):
                p.shape([point(i,a),point(i+1,a),point(i+1,b),point(i,b)],[(0,1,2,3)],'WindowGlass')
            if j in (3,6):k.beam(p,point(i,a),point(i+1,a),.034,'Bronze',7)
    for r in (1.14,1.27,1.85):
        k.curve(p,[(cx+r*cos(a*pi/24),cy+r*sin(a*pi/24),.024) for a in range(49)],.012,'Bronze',5)
    for i in range(32):
        a=i*pi/16;r=1.57 if i%4==0 else 1.72
        k.beam(p,(cx+r*cos(a),cy+r*sin(a),.027),(cx+1.82*cos(a),cy+1.82*sin(a),.027),.013,'Brass',5)
    k.jewel(p,(18.8,-8.52,1.43),.1,'Filament rose',(1,1,.8))
    k.light('Observatory reading lamp',(18.6,-8.85,1.71),46,(1,.50,.35),.17,3.6)
    p.finish()

def ice_gallery(k,p):
    # Successive asymmetric cross sections carve an icy passage around the existing working optics.
    rings=[]
    for j in range(9):
        y=-35.38+j*.96
        inset=.44+.34*sin(j*.92)
        section=[(5.16,y,2.44),(5.46+.2*sin(j),y,3.24),(7.1+.65*cos(j*.58),y,3.67),
                 (9.7+.34*sin(j),y,3.92),(11.55+.32*cos(j),y,3.34),(12.8-inset,y,2.08),
                 (12.92-inset,y,.09)]
        rings.append(section)
        if j in (1,4,7):k.curve(p,section[:-1],.08,'Frost tips',5)
    for j in range(8):
        for i in range(6):
            a,b,c,d=rings[j][i],rings[j+1][i],rings[j+1][i+1],rings[j][i+1]
            p.shape([a,b,c,d],[(0,2,1),(0,3,2)],('Glacier glass','Ice blue','Mountain')[int(i+j)%3])
    for j in [0,2,4,6]:
        y=-34.83+j*.96
        k.solid('Glacier face',(12.67,y,.93),(.84,1.92,1.86))
    k.light('Prism inspection lamp',(8.1,-30.6,2.55),53,(.68,.79,1),.27,4.2)
    k.light('Ice underlight',(12.0,-31.7,.36),39,(.24,.63,1),.22,3.2)
