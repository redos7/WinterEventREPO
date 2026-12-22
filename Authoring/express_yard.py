"""The Noël Express. Author coordinates are metres, Z up."""
from math import pi
from meshio_cabaret import import_feature
GLYPHS={
    'A':('010','101','111','101','101'), 'E':('111','100','110','100','111'),
    'F':('111','100','110','100','100'), 'H':('101','101','111','101','101'),
    'L':('100','100','100','100','111'), 'N':('1001','1101','1011','1001','1001'),
    'O':('010','101','101','101','010'), 'P':('110','101','110','100','100'),
    'R':('110','101','110','101','101'), 'S':('011','100','010','001','110'),
    'T':('111','010','010','010','010'), 'X':('101','101','010','101','101'),
}
def enamel_sign(k,p,title,x,y,z):
    glyphs=[GLYPHS.get(ch,('00',)*5) for ch in title]
    unit=.047;span=(sum(len(g[0])+1 for g in glyphs)-1)*unit
    k.block(p,(x,y,z),(span+.20,.12,.37),'Petrol',bevel=.035)
    left=x-span/2
    for glyph in glyphs:
        for j,row in enumerate(glyph):
            for i,pixel in enumerate(row):
                if pixel!='1':continue
                a=left+i*unit;b=z+(.5*len(glyph)-j)*unit
                p.shape([(a,y-.067,b-unit*.94),(a+.95*unit,y-.067,b-unit*.94),
                         (a+.95*unit,y-.067,b),(a,y-.067,b)],[(0,1,2,3)],'Pearl')
        left+=(len(glyph[0])+1)*unit


def build_express(k,slab):
    x=29.65
    p=k.Part('Noel Express permanent way')
    slab(p,'Wing floor',(23.5,-33.5,-.14),(20,39,.28),'Apron stone')
    # The public path follows the entire line for stops between terminals.
    for i in range(31):
        y=-52.24+i*1.24
        k.block(p,(27.02,y,.032),(2.55,1.214,.056),'TileB',bevel=.012)
        k.block(p,(28.19,y,.072),(.06,1.14,.012),'Brass')
    # A lit cross-walk leads directly from the garden gate to the boarding platform.
    for i in range(10):
        xwalk=14.24+i*1.27
        k.block(p,(xwalk,-20.34,.035),(1.25,1.45,.06),'TileB',bevel=.012)
        if i in (0,3,6,9):
            k.block(p,(xwalk,-21.15,.334),(.14,.14,.64),'Petrol',bevel=.025)
            k.jewel(p,(xwalk,-21.15,.69),.091,'Filament honey',n=7)
    posts=set()
    for x1,y1,x2,y2 in [(33.36,-46.5,33.36,-16),(13.66,-48,13.66,-27.43)]:
        n=round((abs(x2-x1)+abs(y2-y1))/2.1)
        for i in range(n+1):
            t=i/n
            point=(round(x1+(x2-x1)*t,4),round(y1+(y2-y1)*t,4))
            if point in posts:continue
            posts.add(point)
            k.block(p,(*point,.60),(.13,.13,1.18),'Petrol',bevel=.02)
        dx=(x2-x1)/max(abs(x2-x1),abs(y2-y1));dy=(y2-y1)/max(abs(x2-x1),abs(y2-y1))
        for z in (.44,.94):k.beam(p,(x1+.048*dx,y1+.048*dy,z),(x2-.048*dx,y2-.048*dy,z),.046,'Bronze',6)
        k.solid('Express yard fence',((x1+x2)/2,(y1+y2)/2,.57),(abs(x2-x1)+.13,abs(y2-y1)+.13,1.14))
    # (The second of these is no stop since 2.34.42. It stays in the GLB, whose hash is the map's identity: Mod/Trackside.cs
    # and Server/export_map.py take it out.)
    for y,title in [(-17.1,'NOEL EXPRESS'),(-42.7,'FROST HALT')]:
        # Platform lamps frame the call pedestal; the roof stops short of the carriage.
        for dy in (-2.22,2.22):
            k.block(p,(25.98,y+dy,1.46),(.16,.17,2.88),'Petrol',bevel=.02)
            k.beam(p,(26.0,y+dy,2.31),(27.38,y+dy,2.89),.058,'Bronze',6)
        k.block(p,(26.88,y,2.99),(2.32,5.05,.16),'Emerald',bevel=.044)
        k.block(p,(26.88,y,3.125),(2.38,5.08,.096),'Fresh snow',bevel=.033)
        enamel_sign(k,p,title,26.94,y-2.32,2.62)
        k.block(p,(26.42,y,.55),(.32,.32,1.06),'Petrol',bevel=.035)
        k.lathe(p,(26.42,y,1.068),[(0,.17),(.055,.175),(.074,.125)],'Brass',16)
        button=k.Part('Express platform button '+title)
        k.lathe(button,(0,0,0),[(0,.10),(.052,.11),(.095,.069)],'Filament amber',14)
        k.prototype(button);k.instances.append((button.name,button.name,(26.42,y,1.14),0))
        for corner in (-1,1):k.jewel(p,(26.42+corner*.117,y+.113,1.08),.022,'Iron',n=6)

        k.solid('Call pedestal',(26.42,y,.57),(.33,.33,1.14))
        k.light(title+' lantern',(27.23,y,2.56),98,(1,.58,.30),.5,6.5)
    p.finish()
    import starfall_express
    starfall_express.build(k,x)
    p=k.Part('Express reverser pedestal')
    k.block(p,(0,0,.48),(.44,.36,.96),'Petrol',bevel=.045)
    k.block(p,(0,0,.998),(.49,.41,.09),'Brass',bevel=.024)
    k.lathe(p,(0,0,1.035),[(0,.115),(.075,.105)],'Iron',12)
    k.prototype(p);k.instances.append((p.name,p.name,(x-.82,-19.86,.18),0))
    p=k.Part('Express reverser handle')
    k.beam(p,(0,0,0),(0,-.10,.34),.033,'Bronze',8)
    k.jewel(p,(0,-.10,.35),.085,'Cranberry',(1.26,1,1),9)
    k.prototype(p);k.instances.append((p.name,p.name,(x-.82,-19.86,1.29),0))
