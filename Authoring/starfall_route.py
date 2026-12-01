"""Three trackside landmarks. All portal sections sample the graded rail centreline."""
from math import sin,cos,pi,hypot
from scenic_line import POINTS

def build(k):
    def at(i,offset,height):
        x,y,z=POINTS[i];a,b=POINTS[i-1],POINTS[(i+1)%len(POINTS)]
        dx,dy=b[0]-a[0],b[1]-a[1];length=hypot(dx,dy)
        return x-offset*dy/length,y+offset*dx/length,z+height
    p=k.Part('Lantern snow shed')
    for i in range(76,96,3):
        for side in (-1,1):
            base=at(i,side*3.53,0);top=at(i,side*3.53,4.54)
            k.beam(p,base,top,.155,'Oak',8)
            k.solid('Snow shed pier',(base[0],base[1],base[2]+2.25),(.30,.30,4.50))
            k.beam(p,at(i,side*3.53,3.18),at(i,side*2.17,4.72),.103,'Chestnut',8)
            k.beam(p,top,at(i,0,5.69),.14,'Bronze',8)
            if i<94:
                for a,b in [(3.74,1.93),(1.93,0)]:
                    coords=[at(j,side*off,5.84-off*.304) for j,off in [(i,a),(i+3,a),(i+3,b),(i,b)]]
                    order=(3,2,1,0) if side>0 else (0,1,2,3)
                    p.shape(coords,[order],'Fresh snow')
                # Narrow, separately fitted boards form the visible timber ceiling.
                for plank in range(11):
                    lo=plank*.34+.006;hi=(plank+1)*.34-.006
                    underside=[at(j,side*off,5.69-off*.304) for j,off in [(i,lo),(i+3,lo),(i+3,hi),(i,hi)]]
                    p.shape(underside,[order],('Oak','OakLight','Chestnut')[(plank+i)%3])
                for off in (0,1.92,3.72):
                    if side<0 and off==0:continue
                    k.beam(p,at(i,side*off,5.59-off*.304),at(i+3,side*off,5.59-off*.304),.058,'Chestnut',8)
            if i%2==0:
                q=at(i,side*3.29,2.78)
                k.lathe(p,(q[0],q[1],q[2]-.18),[(0,.13),(.045,.145),(.077,.096)],'Iron',8)
                k.lathe(p,(q[0],q[1],q[2]+.14),[(0,.14),(.03,.16),(.10,.06)],'Bronze',8)
                for j in range(4):
                    xx=q[0]+.11*cos(j*pi/2);yy=q[1]+.11*sin(j*pi/2)
                    k.beam(p,(xx,yy,q[2]-.11),(xx,yy,q[2]+.15),.014,'Bronze',5)
                k.jewel(p,q,.116,'Filament honey',(.83,.83,1.17),8)
                k.light('Snow shed oil lamp '+str((i,side)),q,55,(1,.61,.31),.20,4.6)
    p.finish()
    p=k.Part('Blue ice arcade')
    k.paint('Clear blue fracture','4ba5b8',.17,.42)
    k.paint('Ice edge','9be0e7',.12,.52)
    for n,i in enumerate((167,170,174,179,182)):
        pts=[at(i,3.55*cos(t*pi/10),.02+(5.21+.24*sin(n))*sin(t*pi/10)) for t in range(11)]
        k.curve(p,pts,.19,'Glacier glass',6)
        for j in (0,1,8,9):
            q=pts[j];r=pts[j+1]
            k.beam(p,(q[0]+.115,q[1]-.08,q[2]),(r[0]+.115,r[1]-.08,r[2]),.033,'Clear blue fracture',5)
        for side in (-1,1):
            for j in range(5):
                # Separate fracture planes lean across the verge; the train envelope is clear.
                off=side*(3.26+.19*j);base=at(i,off,0);height=.70+.28*((n*3+j)%6)
                tip=at(i+((j%3)-1),off+side*(.18+.085*j),height)
                k.beam(p,base,tip,.21 if j%2 else .27,'Clear blue fracture' if j%2 else 'Glacier glass',5,.016)
                if j%2==0:k.beam(p,(base[0]+.2,base[1],base[2]),tip,.041,'Ice edge',5,.003)
        for j in (2,3,7,8):
            q=pts[j];k.beam(p,q,(q[0]+.07,q[1],q[2]-.46-.105*(j%3)),.095,'Ice edge',5,.009)
        if n in (0,2,4):
            q=at(i,3.68,1.35);k.light('Ice arcade uplight '+str(n),q,72,(.34,.74,.97),.22,6)
    p.finish()
    p=k.Part('Solstice bell crossing')
    for i in (239,247,256):
        for side in (-1,1):
            foot=at(i,side*3.6,-.04);cap=at(i,side*3.6,4.77)
            k.beam(p,foot,cap,.091,'Petrol',8)
            k.jewel(p,cap,.17,'Brass',(1,1,1.24),8)
        points=[at(i,3.6*j/12,4.83-.45*cos(pi*j/24)) for j in range(-12,13)]
        k.curve(p,points,.023,'Bronze',6)
        for j,q in enumerate(points):
            if j%2==0:k.jewel(p,(q[0],q[1],q[2]-.05),.065,'Filament rose' if j%4 else 'Filament honey',n=7)
        q=at(i,0,4.43);bell=k.Part('Crossing bell '+str(i));k.lathe(bell,(0,0,-.36),[(0,.32),(.04,.33),(.10,.25),(.31,.17),(.36,.105)],'Brass',14)
        k.jewel(bell,(0,0,-.39),.073,'Bronze',n=8)
        k.prototype(bell);k.instances.append((bell.name,bell.name,q,0))
        k.light('Bell crossing '+str(i),at(i,0,3.93),64,(1,.68,.40),.18,6.3)
    p.finish()
