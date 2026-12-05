"""Iskra. Acid-dyed quiff, asymmetric biker jacket and segmented stage lights."""
from math import cos, pi, sin, tau

from mens import arc_points, finish, moving_detail
from staff_dj import diffuser, headphones
from staff_dj_duo import nape, plaque
from staff_hosts import chest, panel
from winter_men import ring_xz


def jacket(w, p, led, leather, grape):
    w.socket = 'Body'
    panel(w, 'lilac mesh tee', [(.183,-.021,.011),(.411,-.172,.195),(.50,-.24,.244)], grape)
    for s in (-1, 1):
        # The zip rises across the chest into the wider of two folded lapels.
        shape = [(.137,.054,.059),(.268,.122,.271),(.348,.16,.357),
                 (.375,.178,.273),(.435,.213,.376),(.493,.244,.323)]
        panel(w,'notched leather lapel',[(z,min(a*s,b*s),max(a*s,b*s))
              for z,a,b in shape],leather,.023)
        w.cord('lapel binding',[chest(s*b,z,.033) for z,a,b in shape],.008,
               p['trim'] if s<0 else p['metal'],6)
        for x,z in ((.287,.414),(.239,.301),(.205,.266)):
            w.orb('chrome pyramid stud',chest(s*x,z,.035),(.018,.015,.019),p['metal'],8)
        w.cord('shoulder tab',[chest(s*x,z,.023) for x,z in
               ((.32,.48),(.38,.45),(.437,.42))],.024,leather,6)
    # A choker, ring and mini lightning charm.
    w.cord('rivet choker',[chest(x,.462+.014*abs(x)/.2,.037)
           for x in (-.2,-.11,0,.11,.2)],.021,p['dark'],7)
    ring_xz(w,'steel O ring',(0,-.468,.423),.047,.011,p['metal'],sides=6)
    plaque(w,'lightning charm',[(.003,.086),(-.071,-.01),(-.015,-.005),(-.04,-.091),
           (.068,.02),(.017,.012),(.055,.086)],(0,-.445,.298),.016,led[5])
    def seam(t):
        return chest(-.154+.317*t,.044+.303*t,.043)
    w.cord('diagonal zip',arc_points(11,seam),.015,p['dark'],6)
    for i in range(15):
        x,y,z=seam(i/15)
        w.cord('zip teeth',[(x-.012,y-.013,z+.012),(x+.012,y-.013,z-.012)],
               .005,p['metal'],5)
    x,y,z=seam(.79)
    w.cord('zip pull',[(x,y-.01,z),(x+.014,y-.024,z-.068)],.012,p['trim'],5)
    # Interlocking curb chain on the opposite half of the jacket.
    for j in range(12):
        t=j/11
        x,y,z=chest(.111+.275*t,.113+.126*t-.079*sin(t*pi),.037)
        points=[(x+.023*cos(a),y+.01*sin(a)*(-1)**j,z+.015*sin(a)+.021*cos(a)*(t*1.8-.39))
                for a in (tau*i/9 for i in range(10))]
        w.cord('curb chain',points,.0058,p['metal'],5)
    # Three separately addressed strokes make a single broken lightning bolt.
    for s in (-1,1):
        for i in range(3):
            w.cord('wing patch',[(s*.162,.413,.308-.05*i),(s*.265,.367,.342-.057*i),
                   (s*(.408-.033*i),.28+.018*i,.427-.073*i)],.016,
                   p['metal'] if i!=1 else grape,6)
    path=[(.093,.433),(-.105,.252),(.096,.264),(-.097,.063)]
    for i in range(3):
        x,z=path[i]
        u,v=path[i+1]
        w.cord('bolt mount',[(x,.422,z),(u,.422,v)],.048,leather,8)
        a=.025 if i==0 else .085
        b=.98 if i==2 else .92
        w.cord('electric bolt',[(x+(u-x)*t,.467,z+(v-z)*t) for t in (a,b)],
               lambda t:.031*(1-.83*t) if i==2 else .029,led[i],6)
    for s in (-1,1):
        w.cord('kidney panel seam',[(s*.212,.349,.036),(s*.274,.342,.177),
               (s*.401,.274,.338)],.008,grape,6)


def crest(w,p,led,ink,violet):
    w.socket = 'Head'
    w.lathe('velvet undercut',[(.008,.524,.451),(.113,.495,.433),(.207,.415,.358),
            (.268,.303,.262),(.307,.108,.104),(.309,.03,.03)],ink)
    nape(w,ink,violet,False)
    def lit_dye(dye, part, index, strength):
        material = dye.copy()
        material.name = f'Iskra / {part} {index}'
        material['beatChannel'] = 6+index
        shader = material.node_tree.nodes['Principled BSDF'].inputs
        shader['Emission Color'].default_value = led[index%3].diffuse_color
        shader['Emission Strength'].default_value = strength
        return material

    # The fan leans away from the shaved temple. Each lock has a broad heel,
    # a shaped ridge and a sharp tip, so it also reads edge-on.
    for i,(x,y,h) in enumerate([(-.296,-.375,.411),(-.229,-.246,.474),
                                  (-.118,-.109,.603),(.015,.01,.674),
                                  (.156,.167,.574),(.248,.307,.446),(.286,.421,.226)]):
        base=.239-.145*(y/.42)**2
        anchor=(x*.19,y*.78,base)
        rings=[]
        for t,rx,ry in ((0,.127,.112),(.37,.103,.089),(.73,.065,.054),(1,.008,.007)):
            cx=anchor[0]+(x-anchor[0])*t**1.4+.047*sin(pi*t)
            cy=anchor[1]+(y-anchor[1])*t+.039*sin(pi*t)
            z=base+(h-base)*t
            rings.append([(cx+rx*sin(a),cy-ry*cos(a),z)
                          for a in (tau*j/8 for j in range(8))])
        # One channel per lock, ordered from forehead to nape. The original
        # dye shows through when the glow over the lock and its edges fades.
        dye = violet if i%2 else ink
        w.rings('razor-cut crest',rings,lit_dye(dye,'lock',i,.42),smooth=True)
        edge = lit_dye(ink,'stripe',i,1)
        for side in (-1,1):
            w.cord('fluorescent hair stripe',[ring[side*2] for ring in rings],
                   lambda t:.014-.01*t,edge,5)

    # Side-swept fringe, longer on the temple opposite the metal clips.
    for i in range(4):
        path=[(x-.048*i,y+.009*i,z+.043*i) for x,y,z in
              ((.25,-.304,.184),(.115,-.397,.157),(-.087,-.431,.114),
               (-.258,-.421,.073),(-.412,-.321,.019),(-.498,-.225,-.139))]
        w.cord('side swept fringe',path,lambda t:.012+.058*sin(pi*t)**.7,
               (ink,violet,p['trim'],ink)[i],9)
    for j in range(3):
        x=.255+.059*j
        w.cord('temple barrette',[(x,-.41+.036*j,.027),(x+.049,-.368+.036*j,.094)],
               .011,p['metal'],6)
    monitoring={-1:led[3],1:led[4]}
    headphones(w,{**p,'trim':ink},monitoring,None,20)
    for s in (-1,1):
        for k in range(5):
            a=tau*k/5+.18
            w.cord('headphone stud',[(s*.697,.023+.097*cos(a),-.315+.097*sin(a)),
                   (s*.764,.023+.115*cos(a),-.315+.115*sin(a))],
                   lambda t:.028-.025*t,p['metal'],7)
        w.cord('cup slash',[(s*.719,-.018,-.382),(s*.719,.066,-.248)],
               .013,monitoring[s],6)
    # A long asymmetric side lock and a star on a swinging earring.
    pivot=(-.468,.205,-.132)
    locks=[]
    for j in range(3):
        path=[(x-.032*j,y+.043*j,z-.022*j) for x,y,z in
              ((-.46,.205,-.13),(-.513,.238,-.247),(-.522,.246,-.445),
               (-.534,.204,-.641),(-.572,.131,-.762),(-.639,.096,-.798))]
        locks.append(w.cord('long razor lock',path,lambda t:.008+.068*(1-t**3),
                            (ink,violet,p['trim'])[j],8))
    moving_detail(locks,'Sway',pivot,'Sidecut')
    pivot=(.669,-.041,-.453)
    stud=w.orb('drop stud',pivot,(.026,.024,.023),p['metal'],8)
    chain=w.cord('drop chain',[pivot,(.672,-.04,-.579)],.009,p['metal'],6)
    star=w.star('drop star',.672,-.045,-.62,.093,.038,5,led[4])
    moving_detail([stud,chain,star],'Pendant',pivot,'Amp star')


def dress(w,name,p):
    leather=finish('Iskra / oil leather','423956',.27,.34)
    grape=finish('Iskra / power mesh','874eaf',.1,.61)
    ink=finish('Iskra / ink','20162f',.12,.39)
    violet=finish('Iskra / ultra violet','a241d3',.13,.42)
    led=[diffuser('Iskra / circuit '+str(i),c,1,i)
         for i,c in enumerate(('c8ff2d','f1ff9c','95ff35','c6ff3e','dc6cff','d6ff44'))]
    jacket(w,p,led,leather,grape)
    crest(w,p,led,ink,violet)
