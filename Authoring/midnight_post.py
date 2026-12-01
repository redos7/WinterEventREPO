"""Midnight Post archive, stargazing room and their independently animated props."""
from math import cos, sin, pi
from random import Random
from meshio_cabaret import import_feature


def build_midnight_post(k, slab, wall, rug, furniture):
    rng=Random(2712)
    def moving(part, pos):
        k.prototype(part)
        k.instances.append((part.name,part.name,pos,0))

    import midwinter_rooms
    midwinter_rooms.observatory(k,slab)
    for x,material in [(-17,'Petrol')]:
        p=k.Part('21 | Postal archive shell' if x<0 else '22 | Observatory shell')
        slab(p,'Wing floor',(x,-10.75,-.12),(8,6.5,.24),'Oak')
        for i in range(19):
            k.block(p,(x,-13.83+i*.342,.001),(7.97,.333,.014),'Chestnut' if i%3 else 'Oak')
        outer=-21 if x<0 else 21
        midwinter_rooms.archive(k,p,slab,wall)
        wall(p,x-4,-7.50,x+4,-7.50,material)
        wall(p,x-4,-14,x+4,-14,material,x<0)
        rug(p,x,-10.75,4.3,3.65)
        # An exposed arched glass lantern covers the observatory. The archive has a boarded vault.
        roof=k.Part('23 | Archive roof' if x<0 else '24 | Observatory glass roof')
        for i in range(12):
            def point(j,y):
                angle=pi*j/12
                return (x+4.12*cos(angle),y,3.46+2.35*sin(angle))
            a,b,c,d=point(i,-14.1),point(i+1,-14.1),point(i+1,-7.4),point(i,-7.4)
            roof.shape([a,b,c,d],[(0,1,2,3),(3,2,1,0)],'Oak' if x<0 else 'WindowGlass')
            if x<0:
                roof.shape([(vx,vy,vz+.07) for vx,vy,vz in [a,b,c,d]],[(0,1,2,3),(3,2,1,0)],'Fresh snow')
            for y in [-14.10,-11.00,-7.4]:
                k.beam(roof,point(i,y),point(i+1,y),.087,'OakLight' if x<0 else 'Bronze',7)
            for y in [-14.09,-7.41]:
                top1,top2=point(i,y),point(i+1,y)
                roof.shape([top1,top2,(top2[0],y,3.43),(top1[0],y,3.43)],[(0,1,2,3),(3,2,1,0)],material if x<0 else 'WindowGlass')
            if i%3==0:k.beam(roof,a,d,.055,'Bronze',6)
        k.solid('Vault overhead',(x,-10.75,5.8),(8,6.5,.14))
        roof.finish();p.finish()

    p=k.Part('25 | Dead letter office')
    # Rows of pigeonholes, folded letters, brass handles, lamps and bound post ledgers.
    k.block(p,(-17.5,-7.85,1.78),(5.9,.47,2.9),'Walnut',bevel=.07)
    for row in range(4):
        for col in range(8):
            x=-20.05+col*.73;z=.65+row*.65
            k.block(p,(x,-8.12,z),(.66,.12,.52),'Ink')
            for n in range(rng.randrange(1,4)):
                k.block(p,(x+rng.uniform(-.05,.05),-8.17,z-.19+n*.046),(.44,.24,.040),rng.choice(['Ivory','Petrol','Honey']),bevel=.01)
            k.block(p,(x,-8.24,z-.285),(.16,.025,.046),'Brass')
    k.solid('Sorting cabinets',(-17.5,-7.91,1.5),(5.95,.72,3))
    furniture(p,'Post desk',(-19.35,-11.95,.55),(2.35,1.08,1.10),'Chestnut')
    k.block(p,(-19.35,-11.95,1.13),(2.46,1.22,.12),'OakLight',bevel=.045)
    for i in range(5):
        k.block(p,(-19.72,-11.84,1.21+i*.025),(.58,.4,.022),'Ivory',i*.035)
    k.jewel(p,(-19.78,-11.83,1.34),.07,'Ruby',(1,1,.32))
    k.lathe(p,(-18.55,-11.78,1.19),[(0,.19),(.075,.16),(.13,.06),(.52,.044)],'Brass',12)
    k.lathe(p,(-18.55,-11.78,1.69),[(0,.27),(.09,.25),(.29,.10)],'Lit pane',10)
    # The lock is housed in an inlaid walnut music chest with three physical seal buttons.
    cx,cy=-16.12,-9.30
    furniture(p,'Clockwork chest',(cx,cy,.59),(3.44,1.04,1.18),'Walnut')
    k.block(p,(cx,cy,1.19),(3.55,1.15,.09),'Bronze',bevel=.03)
    for dx in [-1.03,0,1.03]:
        k.lathe(p,(cx+dx,cy-.40,1.24),[(0,.21),(.035,.22),(.085,.17)],'Brass',12)
    for i,mat in enumerate(['Emerald','Ruby','Ivory']):
        xx=cx+(i-1)*1.03
        k.block(p,(xx,cy-.55,.85),(.74,.08,.48),mat,bevel=.04)
        if i==0:
            for j in range(2):k.lathe(p,(xx,cy-.63,.70+j*.12),[(0,.145-j*.024),(.21,.015)],'Brass',7)
        if i==1:
            k.lathe(p,(xx,cy-.63,.72),[(0,.15),(.045,.15),(.15,.07),(.21,.025)],'Brass',9)
        if i==2:k.jewel(p,(xx,cy-.64,.91),.13,'Brass',(1,.23,1))
    lid=k.Part('Music chest lid')
    k.block(lid,(0,-.30,.065),(2.84,.6,.13),'Chestnut',bevel=.04)
    k.block(lid,(0,-.30,.14),(2.65,.48,.05),'Petrol',bevel=.025)
    for dx in [-1.20,1.20]:k.block(lid,(dx,-.30,.17),(.055,.46,.018),'Brass')
    moving(lid,(cx,cy+.42,1.25))
    carousel=k.Part('Clockwork carousel')
    k.paint('Tripo painted carousel','ffffff',.12)
    import_feature(k.ROOT/'Tripo'/'Midnight-Post-Carousel.glb',carousel,'carousel')
    moving(carousel,(cx,cy+.08,1.27))
    k.garland(p,(-20.46,-8.26,3.22),(-14.65,-8.26,3.22),.24)
    k.light('Post desk lamp',(-19,-11.30,2.20),85,(1,.69,.37),.35,5.8)
    k.light('Postal cabinet glow',(-16.2,-9.8,2.83),104,(1,.64,.37),.5,6)
    p.finish()

    p=k.Part('26 | Astronomer instruments')
    # A star chart in brass wire, with one red reference star and a real height-adjusted tripod.
    k.block(p,(17.1,-7.65,1.94),(4.54,.16,2.52),'Bronze',bevel=.07)
    k.block(p,(17.1,-7.77,1.94),(4.34,.10,2.34),'Midnight',bevel=.04)
    marks=[(15.45,1.45),(15.86,2.40),(16.58,2.08),(17.31,2.68),(17.81,2.12),(18.55,2.40)]
    for j,(x,z) in enumerate(marks):
        k.star(p,(x,-7.86,z),.12 if j in (0,3) else .075,'Rose' if j==3 else 'Pearl',5)
        if j:
            lx,lz=marks[j-1];k.beam(p,(lx,-7.84,lz),(x,-7.84,z),.013,'Brass',5)
    for i in range(40):
        k.jewel(p,(rng.uniform(15.1,19.12),-7.84,rng.uniform(.9,2.93)),rng.uniform(.014,.029),'Frost star',n=5)
    tx,ty=17.35,-10.69
    for j in range(3):
        a=j*2*pi/3
        k.beam(p,(tx+.74*cos(a),ty+.74*sin(a),.06),(tx,ty,1.32),.067,'OakLight',7)
    k.lathe(p,(tx,ty,1.0),[(0,.12),(.19,.18),(.31,.23),(.41,.17)],'Brass',12)
    k.solid('Telescope tripod',(tx,ty,.66),(.99,.99,1.32))
    tube=k.Part('Turning telescope')
    k.paint('Tripo painted telescope','ffffff',.30)
    import_feature(k.ROOT/'Tripo'/'Midnight-Post-Telescope.glb',tube,'telescope')
    moving(tube,(tx,ty,1.49))
    # A paper star atlas below the chart.
    furniture(p,'Map case',(18.55,-8.46,.49),(2.33,.90,.98),'Petrol')
    k.block(p,(18.55,-8.46,1.01),(2.36,.94,.09),'OakLight')
    for dx in (-.38,.35):k.block(p,(18.55+dx,-8.47,1.07),(.7,.49,.035),'Ivory',dx*.1)
    k.star(p,(18.55,-8.51,1.26),.14,'Brass',5)
    k.light('Observatory chart',(17,-8.95,2.85),73,(.60,.77,1),.55,6.5)
    k.light('Observatory amber',(18.75,-11.87,2.15),66,(1,.67,.32),.45,5)
    p.finish()
    # Place a readable dispatch tag on the sleigh and give each shooting star its own pivot.
    p=k.Part('Sleigh dispatch tag')
    k.block(p,(4.5,-18.83,.81),(.49,.06,.31),'Ivory',bevel=.025)
    k.jewel(p,(4.50,-18.872,.84),.076,'Ruby',(1,.36,1))
    p.finish()
    for i in range(9):
        p=k.Part('Meteor '+str(i))
        k.beam(p,(-2.3,0,1.4),(0,0,0),.025,'Frost star',5,.083)
        k.jewel(p,(0,0,0),.105,'Pearl',n=6)
        moving(p,(-16+i*3.8,7+i%3*1.2,24+i%4*1.1))
    return dict(postClues=[[-19.52,1.26,-11.73],[4.50,.92,-18.87],[18.55,1.12,-8.58]],
                sealButtons=[[cx+dx,1.2,cy-.58] for dx in (-1.03,0,1.03)],
                telescope=[tx,1.4,ty],musicChest=[cx,1.33,cy-.55])
