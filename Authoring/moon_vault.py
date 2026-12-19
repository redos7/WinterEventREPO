"""The Winterglass counterweight passage and the keeper's hidden orrery."""
from math import tau, sin, cos
from places import Shape, draw_parts
from owlpost import GOLD, DARK, INK, PINE, LIT, RED, oval, lantern, light, letter, turned

LOG = ('Варя,\n\nТеперь у нас две луны. Одна ходит вокруг лампы, другая — над станцией. '
       'Поднимись к подзорной трубе над катком. Я оставил её наведённой на место, где упала звезда.\n\nКузьма')


def mechanism(p, wheel, brick, stone):
    f=p.F
    # Each moving part is authored about its real pivot. The same measurements
    # go to the server for reach checks and the moving wall.
    p.route['lock'] = dict(valves=[[-5.674,-2.42,-23.1],[-3.486,-2.42,-23.1]],
                           wall=[-2.49,-2.38,-23.48],size=[.19,2.58,1.88],travel=2.06)
    w=Shape()
    wheel(w,f,(0,0,0),.317,(0,0,-1),RED)
    w.log(GOLD,f,(0,.299,0),(0,.299,-.117),.049,9,INK)
    w.box(LIT,f,(0,.299,-.124),(.053,.06,.018))
    p.route['wheel']=draw_parts(w)
    for x,y,z in p.route['lock']['valves']:
        # Curved brass collars at both ends of the vertical pipe behind the wheel.
        for k in (-1,1):
            p.shape.log(GOLD,f,(x,y+.24*k,z+.42),(x,y+.302*k,z+.42),.124,10,GOLD)

    door=Shape()
    door.box(brick,f,(0,0,0),(.19,2.58,1.88))
    for i in range(9):
        y=-1.132+i*.271
        door.box(stone,f,(-.095,y,0),(.017,.022,1.88))
        for j in range(3):
            z=-.876+j*.76+(i%2)*.38
            if abs(z)<.93:door.box(stone,f,(-.095,y+.13,z),(.017,.27,.016))
    # Brass inlay, a sun with two small satellites.
    for side in (-1,1):
        for i in range(16):
            def at(j,r):
                return (.11*side,r*sin(j*tau/16),r*cos(j*tau/16))
            door.log(GOLD,f,at(i,.29),at(i+1,.29),.019,5,GOLD)
            if i%2==0:door.log(GOLD,f,at(i,.079),at(i,.202 if i%4 else .267),.028,5,GOLD)
        door.log(GOLD,f,(.097*side,0,0),(.124*side,0,0),.081,12,LIT)
    p.route['panel']=draw_parts(door)


def vault(p, block, stone, copper):
    f,s=p.F,p.shape
    z=-23.48
    # A guarded arched gangway with ice beneath it, ending in a round instrument pit.
    for x,length,width in [(-.5,4.2,1.88),(4.2,5.2,5.2)]:
        block(p,'vault floor',stone,(x,-3.765,z),(length,.23,width))
        block(p,'vault ceiling','Starlit',(x,-.964,z),(length,.271,width+.4))
        for k in (-1,1):
            if k==1 and width>3:
                for a,b in [(1.60,3.44),(5.44,6.8)]:
                    block(p,'vault sides',stone,((a+b)/2,-2.38,-20.78),(b-a,2.58,.2))
            else:
                block(p,'vault sides',stone,(x,-2.38,z+k*(width/2+.1)),(length,2.58,.2))
    for k in (-1,1):
        block(p,'vault returns',stone,(1.5,-2.38,z+1.87*k),(.2,2.58,1.86))
    block(p,'vault end',PINE,(6.9,-2.38,z),(.2,2.58,5.61))
    for j in range(5):
        x=-2.335+.96*j
        for k in (-1,1):
            s.box(PINE,f,(x,-2.404,z+k*.887),(.128,2.49,.109))
            s.plank(copper,f,(x,-1.89,z+k*.857),(x,-1.19,z+k*.296),.123,.074)
            s.box('Grotto ice deep',f,(x,-2.27,z+k*.819),(.056,.173,.043))
        s.box(PINE,f,(x,-1.163,z),(.131,.127,.967))
    for k in (-1,1):
        s.log(GOLD,f,(-2.35,-2.794,z+k*.75),(1.58,-2.794,z+k*.75),.036,8,GOLD)
        for j in range(4):
            s.box('Grotto ice',f,(-1.86+.969*j,-3.645,z+k*.73),(.95,.018,.4))
    for j in range(15):
        s.box(DARK if j%2 else 'Chestnut',f,(-2.253+.265*j,-3.641,z),(.249,.03,1.19))
    s.box(GOLD,f,(-2.492,-3.639,z),(.239,.021,1.87))
    # Light the two sides differently so the passage silhouette reads in the opening.
    light(p,(-.42,-1.84,z),1.81,3.2)
    p.lamps[-1]['colour']=[.16,.72,1]
    for k in (-1,1):
        for j in range(8):
            if k>0 and 2<=j<=6:continue
            height=.65+.74*(1+sin(j*2.637+k))
            turned(s,f,(1.99+j*.622,-3.65,z+k*(2.25+.081*cos(j))),
                   [(0,.387,.359,0,0),(height*.8,.224,.21,.081,-.155*k),
                    (height,0,0,.13,-.21*k)],6,lambda i,n:'Grotto ice deep' if (i+n)%2 else 'Grotto ice')
        for a,b in ([(1.635,3.295),(5.585,6.725)] if k>0 else [(1.635,6.725)]):
            block(p,'ice shelf',INK,((a+b)/2,-3.172,z+k*2.257),(b-a,.949,.644))
        lantern(p,(1.776,-2.13,z+1.334*k))
        light(p,(4.63,-1.96,z+1.49*k),1.31,3.84)
        p.lamps[-1]['colour']=[.27,.62,1]
        for j in range(7):
            x=2.07+j*.703
            s.log(GOLD,f,(x,-1.1,z+1.47*k),(x,-1.331-.143*cos(j),z+1.47*k),.009,5,GOLD)
            oval(s,f,LIT,(x,-1.354-.143*cos(j),z+1.47*k),(.038,.079,.038),sides=5)
    for i in range(26):
        def rim(j,r):return (4.44+r*cos(j*tau/26),-3.633,z+r*sin(j*tau/26))
        s.plank(GOLD,f,rim(i,1.785),rim(i+1,1.785),.041,.016)
        s.plank(GOLD,f,rim(i,1.63),rim(i,1.91 if i%2 else 2.012),.021,.016)
    # A dial on the far wall, aligned with the little sun when seen from the gallery.
    for i in range(48):
        def tick(j,r):
            return (6.773,-2.19+r*sin(j*tau/48),z+r*1.718*cos(j*tau/48))
        s.log(GOLD,f,tick(i,.922),tick(i+1,.922),.015,5,GOLD)
        s.log(GOLD,f,tick(i,.88),tick(i,.732 if i%4==0 else .822),.012,5,GOLD)
        if i%4==0:oval(s,f,LIT,tick(i,.704),(.019,.042,.042),sides=6)
    # Concentric turned brass plinth and a sun suspended inside the planetary rings.
    x=4.44
    p.solid('planetarium',(x,-2.77,z),(1.31,1.76,1.31))
    for h,r,m in [(0,.77,INK),(.125,.67,GOLD),(.172,.595,PINE),(.24,.574,GOLD),(.301,.48,INK)]:
        s.log(m,f,(x,-3.65+h,z),(x,-3.524+h,z),r,20,m)
    s.log(GOLD,f,(x+.123,-3.287,z),(x+.123,-2.273,z),.061,10,GOLD)
    for i in range(8):
        t=tau*i/8
        oval(s,f,LIT,(x+.563*cos(t),-3.332,z+.563*sin(t)),(.041,.034,.041),sides=5)
    from celestial_details import sun,heavens
    # The mechanism faces down the negative X axis. Turn the local sun to match.
    class Dial:
        @staticmethod
        def p(v):return (x+v[2],-2.31+v[1],z-v[0])
        @staticmethod
        def d(v):return (v[2],v[1],-v[0])
    sun(s,Dial,(0,0,0),.138)
    heavens(s,f,(4.19,-2.12,z-2.587),2,2.516,1.013,93)
    light(p,(x-.48,-2.24,z),.87,3.5)
    from stargate import observatory
    observatory(p,block,(x,-2.31,z))
    # The last piece of the correspondence is on the far side of the model.
    block(p,'archive desk',DARK,(6.444,-3.2,z),(.69,.9,2.721))
    s.box(GOLD,f,(6.444,-2.765,z),(.724,.042,2.78))
    s.box(PINE,f,(6.443,-2.725,z),(.694,.047,2.74))
    for k in (-1,1):
        s.box(PINE,f,(6.091,-3.14,z+.65*k),(.063,.602,1.254))
        s.box(GOLD,f,(6.055,-3.072,z+.62*k),(.034,.046,.198))
    letter(p,(6.304,-2.695,z),LOG)
    p.notes[-1]['along']=[1,0,0]
    lantern(p,(6.39,-2.519,z+.875))
    light(p,(6.051,-2.041,z+.421),1.24,2.63)
    for i in range(5):
        s.box(RED if i%2 else 'Post blue',f,(6.54,-2.468,z-.978+i*.092),(.284,.45-.024*i,.079))
