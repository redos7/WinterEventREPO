"""Two performers with individually addressable glass inlays on the DJ lamp pass."""
from math import cos, pi, sin, tau

from mens import arc_points, finish, moving_detail
from staff_dj import diffuser, headphones
from staff_hosts import chest, panel
from winter_men import finished_box


def plaque(w, name, outline, center, depth, material, facing=-1):
    # Bevelled enamel cut-out with the finished face towards the listener.
    x, y, z = center
    area = sum(a*d-b*c for (a,b),(c,d) in zip(outline,outline[1:]+outline[:1]))
    if area*facing > 0:
        outline = outline[::-1]
    return w.rings(name, [[(x+u*k, y+facing*h*depth, z+v*k) for u,v in outline]
                   for h,k in ((0,.89),(.72,1),(1,.92))], material, smooth=False)


def heart(w, colors):
    # An arcade cabinet heart. Four nested glass strips have independent delays.
    outline = [(0,-.155),(.175,.018),(.175,.083),(.134,.127),
               (.071,.127),(0,.068),(-.071,.127),(-.134,.127),
               (-.175,.083),(-.175,.018)]
    plaque(w,'heart bezel',[(x*1.12,z*1.12) for x,z in outline],
           (0,-.385,.262),.056,finish('Nya / anodised bezel','7a4678',.62,.31))
    for k,mat in enumerate(colors[:4]):
        r=.25+.236*k
        if k==0:
            plaque(w,'heart core',[(x*r,z*r) for x,z in outline],(0,-.443,.262),.015,mat)
        else:
            w.cord('heart contour',[(r*x,-.448,.262+r*z) for x,z in outline+[outline[0]]],
                   .009 if k<3 else .012,mat,6)


def nape(w,base,highlight,wavy):
    # Stop well above the exposed charge display. The lower edge has either a
    # bobbed fringe or seven scallops with highlights swept over the parting.
    count=28
    def strand(a,t,lift=0):
        z=.09-t*(.43+.056*cos(7*a+.42) if wavy else .275+.036*cos(10*a))
        b=a+(.133 if wavy else .024)*sin(4*t+.26)
        curl=.016*cos(7*a+.42) if wavy else .007*cos(10*a)
        radius=.491+.083*sin(t*1.7)+curl+lift
        return radius*sin(b),.86*radius*cos(b),z
    verts=[strand((i/count-.5)*2.2,j/5) for j in range(6) for i in range(count+1)]
    faces=[(k,k+1,k+count+2,k+count+1) for j in range(5)
           for k in range(j*(count+1),j*(count+1)+count)]
    w.mesh('shaped nape',verts,faces,base,True)
    for i in range(-3,4):
        a=i*.29
        w.cord('combed lock',arc_points(8,lambda t:strand(a,.045+.915*t,.006)),
               lambda t:.005+.017*sin(pi*t),highlight if i in (-2,2) else base,6)


def nya(w,p):
    ink = finish('Nya / black cherry','21192e',.09,.38)
    mauve = finish('Nya / mauve streak','9a67b8',.22,.34)
    cherry = finish('Nya / rose velvet','cf407b',.1,.44)
    leds = [diffuser('Nya / pulse '+str(i),value,1,i)
            for i,value in enumerate(('fff2f7','ffa4d5','ff438d','bc80ff','ff75c5'))]
    w.socket='Body'
    for s in (-1,1):
        # Sailor collar, checked suspender clasps, and contrasting corset binding.
        panel(w,'sailor lapel',[(z,min(s*a,s*b),max(s*a,s*b)) for z,a,b in
              ((.225,.175,.179),(.38,.156,.33),(.491,.185,.392))], cherry,.016)
        w.cord('sailor piping',[chest(s*x,z,.030) for x,z in
               ((.17,.226),(.223,.327),(.315,.438),(.355,.49))],.009,p['trim'],6)
        w.cord('utility strap',[chest(s*x,z,.028) for x,z in
               ((.24,.024),(.246,.19),(.28,.306),(.365,.476))],.024,ink,6)
        for j in range(3):
            c=chest(s*(.251+.012*j),.20+.045*j,.047)
            w.orb('enamel rivet',c,(.016,.016,.016),p['metal'],8)
        for j in range(2):
            w.cord('laced ribbon',[chest(s*.235,.061+.046*j,.030),
                   chest(s*.324,.139-.046*j,.031)],.009,p['trim'],6)
    heart(w,leds)
    # A small hard case shaped like a black cat, stitched to the back of the jacket.
    for s in (-1,1):
        w.cord('case harness',[(s*.129,.405,.335),(s*.232,.367,.431),
               (s*.337,.305,.494)],.023,p['trim'])
        plaque(w,'mini cat ear',[(s*x,z) for x,z in ((-.083,-.066),(.087,-.04),(.037,.108))],
               (s*.14,.406,.332),.07,ink,1)
        plaque(w,'cat ear lining',[(s*x,z) for x,z in ((-.044,-.024),(.049,-.015),(.027,.063))],
               (s*.14,.476,.34),.01,cherry,1)
    finished_box(w,'cat backpack',(.456,.129,.264),(0,.416,.229),.076,ink)
    for s in (-1,1):
        w.cord('crescent cat eye',[(s*.052,.49,.222),(s*.094,.496,.26),
               (s*.138,.488,.222)],.013,leds[2],6)
        for j in (-1,1):
            w.cord('whisker',[(s*.149,.484,.181+j*.012),
                   (s*.222,.455,.176+j*.032)],.007,p['trim'],5)
    w.orb('nose',(0,.493,.203),(.022,.014,.014),leds[0],8)
    w.cord('kitten smile',[(-.04,.491,.175),(-.022,.493,.166),(0,.493,.182),
           (.022,.493,.166),(.04,.491,.175)],.007,p['ivory'],6)
    w.socket='Head'
    w.lathe('blunt fringe',[(.015,.518,.45),(.097,.495,.443),(.2,.418,.357),
            (.268,.269,.232),(.292,.047,.046)],ink)
    for j in range(-3,4):
        a=j*.271
        w.cord('swept bangs',[(rx*sin(a+b),-ry*cos(a+b),z) for rx,ry,z,b in
               ((.183,.18,.262,.35),(.412,.354,.187,.208),(.478,.423,.103,.08),
                (.512,.449,.02-.021*(j%2),0))],lambda t:.011+.05*sin(pi*(.03+t*.97)),
               mauve if j in (-2,-1) else ink,8)
    nape(w,ink,mauve,False)
    headphones(w,p,leds[4],.624,20)
    for s in (-1,1):
        # Reinforced cat ears straddle the band. Both sides have a lit inset.
        shape=[(s*x,z) for x,z in ((-.189,-.028),(.123,-.152),(.162,-.078),
                                   (.112,.239),(.082,.264),(.041,.241))]
        plaque(w,'cat ear',shape,(s*.367,.085,.193),.196,ink)
        for face in (-1,1):
            plaque(w,'rose ear inlay',[(x*.74,z*.74) for x,z in shape],
                   (s*.367,-.11 if face==-1 else .084,.193),.018,cherry,face)
            plaque(w,'neon ear centre',[(x*.49,z*.49) for x,z in shape],
                   (s*.367,-.127 if face==-1 else .101,.193),.009,leds[4],face)
        # Bunched twin tails stay at the temples, clear of the rear charge gauge.
        pivot=(s*.488,.229,-.115)
        w.orb('velvet hair tie',pivot,(.112,.108,.081),p['trim'],12)
        hair=[]
        for strand in range(3):
            path=[(s*(x+.044*strand),y+.042*strand,z-.036*strand) for x,y,z in
                  ((.453,.218,-.094),(.528,.252,-.195),(.548,.297,-.393),
                   (.532,.295,-.532),(.593,.258,-.666),(.626,.225,-.685))]
            hair.append(w.cord('twin tail',path,lambda t:.01+.071*(1-t**3),
                         (cherry,ink,mauve)[strand],10))
        moving_detail(hair,'Sway',pivot,'Bunch '+str(s))
    # Crossed pair of hair clips just above the eye line.
    for s in (-1,1):
        w.cord('cross clip',[(.215,-.433,.087+s*.039),(.302,-.385,.092-s*.039)],
               .012,p['trim'],6)


def siren(w,p):
    sea = finish('Siren / peacock silk','167783',.18,.36)
    deep = finish('Siren / indigo curl','192948',.16,.31)
    foam = finish('Siren / opal satin','79ccca',.19,.33)
    gold = finish('Siren / rose gold','e29b70',.65,.27)
    coral = finish('Siren / hibiscus','d7625d',.12,.41)
    colors=('459cca','5ad9da','8ae6d4','fff1ce','8ae6d4','5ad9da','459cca','ffd6b0')
    light=[diffuser('Siren / tide '+str(i),c,1,i) for i,c in enumerate(colors)]
    w.socket='Body'
    for s in (-1,1):
        # Pearl-edged, scalloped shoulders wrap around to the wave on the back.
        panel(w,'scalloped lapel',[(z,min(s*a,s*b),max(s*a,s*b)) for z,a,b in
              ((.092,.014,.029),(.253,.118,.258),(.405,.196,.421),(.484,.224,.382))],
              sea,.016)
        def swag(t):
            a=.35+2.43*t
            return s*.533*sin(a),-.44*cos(a),.431-.112*sin(2*pi*t)**2
        w.cord('pearl thread',arc_points(29,swag),.008,gold,6)
        for j in range(9):
            w.orb('saltwater pearl',swag((j+1)/10),(.02,.017,.021),p['ivory'],8)
    # Seven fluted pieces converge at the shell hinge. Each has a glass spine.
    for j in range(7):
        a=(j-3)*.355
        length=.311-.008*abs(j-3)
        def ray(d,offset=0):
            return d*sin(a)+offset*cos(a),.127+d*cos(a)-offset*sin(a)
        blade=[ray(radius*length,side) for radius,side in
               ((.02,.004),(.82,.049),(.95,.039),(1,0),(.95,-.039),(.82,-.049),(.02,-.004))]
        plaque(w,'fluted scallop',blade,(0,-.382,0),.064,foam if j%2==0 else gold)
        w.cord('radial glass',[(x,-.456,z) for x,z in
               [ray(.051),ray(.185),ray(.9*length)]],lambda t:.009+.01*t,light[j],7)
    w.orb('pearl clasp',(0,-.471,.142),(.066,.035,.061),gold,14)
    w.orb('luminous pearl',(0,-.499,.143),(.049,.028,.047),light[7],12)
    # A second bank of seven lit ribs rides a curved wave train on the cape.
    for j in range(7):
        a=(j-3)*.207
        def ripple(t):
            b=a+.124*sin(t*1.7*pi)
            return .517*sin(b),.422*cos(b),.087+.275*t+.046*sin(a*5)
        w.cord('back wave braid',arc_points(11,ripple),.022,deep,7)
        w.cord('back wave glass',[(x*1.046,y*1.056,z) for x,y,z in arc_points(11,ripple)],
               lambda t:.004+.008*sin(pi*t),light[j],6)
    w.socket='Head'
    w.lathe('marcel wave',[(.008,.525,.452),(.094,.504,.441),(.194,.432,.369),
            (.264,.316,.284),(.289,.146,.135),(.301,.035,.032)],deep)
    # Swept asymmetric finger waves. The last lock curls up clear of the iris.
    for j in range(4):
        path=[(x-.018*j,y+.055*j,z+.044*j) for x,y,z in
              ((-.491,-.198,-.047),(-.411,-.327,.069),(-.223,-.417,.113),
               (.015,-.426,.083),(.210,-.403,.099),(.364,-.332,.169),
               (.389,-.268,.231),(.351,-.244,.281),(.287,-.258,.272))]
        w.cord('ocean finger wave',path,lambda t:.017+.054*sin(pi*t)**.6,
               (deep,sea,deep,foam)[j],10)
    nape(w,deep,sea,True)
    headphones(w,p,light[7],.633,24)
    for s in (-1,1):
        # Outboard mother-of-pearl fins open above the headphone cups.
        for j in range(3):
            tip=.242+.087*j
            shape=[(s*x,z) for x,z in ((-.026,-.081),(.102,.096),(.103,tip*.79),
                   (.074,tip),(.025,tip*.8),(-.032,.07))]
            plaque(w,'opalescent fin',shape,(s*(.536-.047*j),-.03+.091*j,-.175+.074*j),
                   .06,(coral,gold,foam)[j])
        w.orb('pearl earring mount',(s*.667,-.025,-.445),(.032,.032,.035),gold,10)
        pivot=(s*.667,-.025,-.445)
        chain=[w.cord('link', [pivot,(s*.669,-.026,-.566)],.008,gold,6),
               w.orb('drop bead',(s*.667,-.026,-.514),(.024,.023,.024),foam,8),
               w.orb('drop pearl',(s*.669,-.026,-.598),(.041,.039,.055),light[7],12)]
        moving_detail(chain,'Pendant',pivot,'Pearl '+str(s))
    # Coral anemone at the parting, with a warm nacre centre.
    for j in range(5):
        a=tau*j/5
        w.orb('anemone petal',(-.365+.081*sin(a),-.337,.115+.078*cos(a)),
              (.074,.045,.065),coral,10)
    w.orb('anemone centre',(-.365,-.381,.115),(.061,.031,.055),light[7],10)


def dress(w,name,p):
    if name=='NyaDJ':
        nya(w,p)
    else:
        siren(w,p)
