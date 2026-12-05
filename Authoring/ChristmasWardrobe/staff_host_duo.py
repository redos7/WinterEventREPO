"""Carnival and concert dress. Leave the moving eyeballs and the rear battery gauge clear."""
from math import cos, pi, sin, tau

from mathutils import Vector

from mens import arc_points, finish, moving_detail
from staff_hosts import chest, enamel, panel
from winter_men import finished_box


def masquerade(w, p):
    gold, grape = p['metal'], p['cloth']
    lagoon = finish('Masquerade / peacock satin', '116273', .19, .42)
    mulberry = finish('Masquerade / damson silk', '842f60', .13, .54)
    ink = finish('Masquerade / black lace', '23182e', .1, .55)
    opal = enamel(w, 'lagoon opal', '49efda', .95)
    w.socket = 'Body'
    # Harlequin front cut on the bias. Every diamond follows the rib cage.
    for i in range(-3, 4):
        x = .103*i
        for j in range(2 if i%2 else 1):
            z = .224 + ((j-.5)*.157 if i%2 else 0)
            paint = lagoon if not i%2 else mulberry
            outline = [(x,z-.08),(x+.101,z),(x,z+.08),(x-.101,z)]
            ring = [chest(a,b,.024) for a,b in outline]
            w.mesh('quilted satin', [chest(x,z,.041)]+ring,
                   [(0,1+k,1+(k+1)%4) for k in range(4)],paint)
            w.cord('gilt diamond seams',ring+[ring[0]],.0065,gold,5)
            if not i%2:
                w.orb('crystal stud',chest(x,z,.046),(.022,.013,.026),opal,8)
    # Fluted ruff with a scalloped gold edge, falling into a point at the front.
    for layer,mat in enumerate((lagoon,grape)):
        def collar(a,t):
            r = .508+t*(.052+.019*cos(24*a))-.003*layer
            z = .51-.061*t-.107*t*max(0,cos(a))**3+.039*layer+.019*t*cos(24*a)
            return r*sin(a),-.828*r*cos(a),z
        rows = [[collar(a,t) for t in (0,.5,1)] for a in (tau*i/96 for i in range(97))]
        w.mesh('pleated carnival ruff',[pt for row in rows for pt in row],
               [(i,i+1,i+4,i+3) for i in range(288) if i%3!=2],mat)
        w.cord('ruff piping',[row[-1] for row in rows],.009,gold,5)
    w.star('ruff brooch',0,-.495,.37,.083,.049,8,gold)
    w.orb('star sapphire',(0,-.508,.37),(.045,.021,.057),opal,10)
    # A folded half-mantle with a contrasting lining and a hanging cut stone.
    def cape(t,u):
        a = (t-.5)*(2.5 + .3*u)
        r = .526 + .045*u + .017*cos(6*a)*u
        return r*sin(a), .85*r*cos(a), .465-u*(.36+.205*cos(a)**4)
    for k,mat in enumerate((mulberry,grape,lagoon,grape,mulberry)):
        rows=[[cape((k+j/6)/5,u) for j in range(7)] for u in (0,.38,.72,1)]
        w.mesh('cape gore',[v for row in rows for v in row],
               [(i,i+1,i+8,i+7) for i in range(21) if i%7!=6],mat,True)
        w.cord('scalloped cape hem',rows[-1],.012,gold,6)
    for side in (-1,1):
        for depth in (.14,.24):
            def swag(t):
                a=side*t*1.18
                return .572*sin(a),.492*cos(a),.39-.13*(1-t)-depth*sin(pi*t)
            w.cord('swag of silk',arc_points(16,swag),.009,gold,6)
    pivot=(0,.507,.259)
    w.orb('mantle clasp',pivot,(.067,.029,.056),gold,10)
    w.orb('cabochon',(0,.536,.259),(.04,.017,.037),opal,10)
    drop=[w.cord('drop chain',[pivot,(0,.543,.145)],.012,gold,6),
          w.rings('pendant crystal',[[(r*sin(a),.545+r*.52*cos(a),z) for a in (i*tau/8 for i in range(8))]
                  for z,r in ((.01,.004),(.084,.058),(.143,.009))],opal,smooth=False)]
    moving_detail(drop,'Pendant',pivot,'Opal drop')
    w.socket='Head'
    w.lathe('damask head wrap',[(.005,.472,.417),(.059,.49,.43),(.152,.455,.395),
            (.244,.344,.29),(.289,.148,.142),(.291,.02,.018)],grape)
    w.lathe('braided fillet',[(.038,.492,.435),(.062,.494,.436)],gold)
    # An open Venetian domino. The bridge and temples sit outside the eye sockets.
    for s in (-1,1):
        top=[(0,-.522,.083),(.143,-.52,.128),(.327,-.466,.132),
             (.493,-.37,.155),(.693,-.256,.23),(.594,-.251,-.057),
             (.549,-.264,-.208),(.506,-.302,-.349)]
        bottom=[(0,-.544,-.185),(.116,-.529,-.056),(.293,-.48,-.026),
                (.401,-.427,-.082),(.463,-.385,-.145),(.483,-.371,-.214),
                (.482,-.372,-.28),(.466,-.382,-.357)]
        def mirror(points):
            return [(s*x,y,z) for x,y,z in points]
        rows=[[(s*x,y,z),(s*a,b,c),(s*a,b+.028,c),(s*x,y+.028,z)]
              for (x,y,z),(a,b,c) in zip(top,bottom)]
        w.rings('lacquer mask wing',rows,ink,smooth=False)
        w.cord('gilt brow',mirror(top),.016,gold,6)
        w.cord('turquoise eye line',mirror(bottom),.013,lagoon,6)
        w.cord('temple ribbon',mirror([(.568,-.32,.061),(.566,-.066,-.016),(.514,.158,.025),(.423,.255,.046)]),.034,grape)
        for i,(x,y,z) in enumerate(top[1:5]):
            w.orb('mask opal',(s*x,y-.017,z-.035),(.025,.017,.025),opal if i%2==0 else gold,8)
    w.star('bridge rosette',0,-.548,.032,.086,.049,6,gold)
    w.orb('bridge jewel',(0,-.564,.023),(.04,.023,.054),opal,10)
    # Peacock train on a single spring mount. Each vane has its own coloured eye.
    pivot=Vector((-.33,-.338,.124))
    fan=[]
    for i,angle in enumerate((-.99,-.61,-.27,.066,.401)):
        direction=Vector((sin(angle),.1,cos(angle)))
        across=Vector((cos(angle),0,-sin(angle)))
        length=(.437,.56,.607,.52,.405)[i]
        def spine(t):
            return pivot + direction*length*t + Vector((-.046*t*t,.09*t*t,0))
        rows=[]
        for j in range(13):
            t=j/12
            width=.002+.09*sin(pi*t**1.42)**.68
            rows.append([spine(t)+across*(width*cos(a))+Vector((0,.02*sin(a),0))
                         for a in (0,pi/2,pi,3*pi/2)])
        fan.append(w.rings('peacock feather',rows,lagoon if i%2==0 else mulberry))
        fan.append(w.cord('gold quill',[r[3] for r in rows[:10]],.007,gold,5))
        for dy,r,mat in ((-.021,.058,gold),(-.029,.046,ink),(-.038,.029,opal)):
            fan.append(w.orb('peacock eye',spine(.76)+Vector((0,dy,0)),(r,.012,r),mat,8))
    moving_detail(fan,'Plume',pivot,'Peacock train')
    w.orb('feather clasp',pivot,(.088,.058,.072),gold,12)


def maestro(w,p):
    w.socket='Body'
    gold,ivory=p['metal'],p['trim']
    jet=finish('Maestro / ebony','101320',.25,.28)
    red=finish('Maestro / red velvet','a42737',.08,.57)
    silver=finish('Maestro / powdered silver','cbc7bd',.08,.75)
    light=enamel(w,'footlights','ffba58',.9)
    redlight=enamel(w,'ruby','ff6950',.79)
    panel(w,'crimson waistcoat',[(.074,-.178,.178),(.281,-.201,.201),(.49,-.247,.247)],red)
    panel(w,'starched bib',[(.238,-.01,.01),(.486,-.167,.167)],ivory,.016)
    for s in (-1,1):
        lapel=[(.18,.136,.169),(.323,.156,.29),(.376,.161,.328),(.401,.171,.264),(.482,.188,.289)]
        panel(w,'notched satin lapel',[(z,min(s*a,s*b),max(s*a,s*b)) for z,a,b in lapel],jet,.024)
        w.cord('lapel cord',[chest(s*a,z,.03) for z,a,b in lapel],.009,gold,6)
        for i in range(3):
            w.orb('brass button',chest(s*.119,.203+.067*i,.027),(.017,.013,.017),gold,8)
        w.orb('black velvet bow',(s*.075,-.454,.448),(.082,.033,.048),jet,12)
    w.orb('tie stud',(0,-.478,.448),(.03,.025,.03),redlight,10)
    # A golden G clef in relief, with the scroll crossing the upright.
    curve=[(-.026,.196),(.018,.183),(.044,.206),(.036,.265),(-.012,.345),(-.019,.385),
           (.004,.415),(.024,.389),(.012,.355),(-.047,.301),(-.065,.268),(-.051,.235),
           (-.01,.223),(.051,.245),(.065,.282),(.043,.305),(.008,.304),(-.019,.28),(-.007,.259)]
    w.cord('treble clef',[(x,-.458,z) for x,z in curve],.014,gold,7)
    w.orb('clef terminal',(-.026,-.462,.196),(.022,.015,.021),light,8)
    # Keyboard cut to the curved belly. Sharps sit proud of the ivory.
    for i in range(14):
        a=(i-7)*.125
        for sharp in (False,True):
            if sharp and i%7 in (0,3):continue
            start,end=(a-.036,a+.036) if sharp else (a+.004,a+.121)
            radius=.525 if sharp else .503
            w.rings('raised key' if sharp else 'ivory key',
                [[(r*sin(b),-.808*r*cos(b),z) for b,r in
                  ((start,radius-.024),(end,radius-.024),(end,radius),(start,radius))]
                 for z in ((.099,.164) if sharp else (.041,.157))],jet if sharp else ivory,smooth=False)
    for z in (.033,.17):
        w.cord('keyboard rail',arc_points(25,lambda t:(.514*sin(1.75*(t-.5)),-.417*cos(1.75*(t-.5)),z)),.009,gold,6)
    # A pyramidal wooden metronome with a brass scale and a sliding counterweight.
    wood=finish('Maestro / mahogany','773626',.15,.38)
    for s in (-1,1):
        w.cord('coat seam',[(s*.145,.379,.05),(s*.235,.383,.32),(s*.361,.325,.465)],.012,gold,6)
    def pyramid(z,half,depth):
        return [(-half,.372,z),(-half,depth,z),(half,depth,z),(half,.372,z)]
    w.rings('metronome case',[pyramid(.055,.198,.498),pyramid(.105,.187,.498),
            pyramid(.443,.088,.47),pyramid(.468,.067,.47)],wood,smooth=False)
    finished_box(w,'brass plinth',(.418,.146,.044),(0,.439,.065),.009,gold)
    w.rings('dial plate',[pyramid(.105,.16,.501),pyramid(.431,.068,.501)],jet,smooth=False)
    for s in (-1,1):
        w.cord('bevel inlay',[(s*.169,.504,.109),(s*.076,.504,.438)],.009,gold,6)
        for i in range(8):
            x=.112-i*.007
            z=.158+i*.034
            w.cord('tempo mark',[(s*x,.509,z),(s*(x-.027),.509,z)],.005,ivory,5)
    pivot=(0,.528,.134)
    marker=[w.cord('tempo rod',[(0,.528,.111),(0,.528,.401)],.01,gold,6),
            w.orb('sliding weight',(0,.535,.311),(.041,.017,.032),light,10)]
    moving_detail(marker,'Metronome',pivot,'Metronome',motionAxis=(0,1,0))
    w.orb('pendulum pivot',(0,.542,.134),(.03,.02,.03),redlight,10)
    w.socket='Head'
    # Powdered concert wig with a centre part, rolled side curls and a low ribbon.
    w.lathe('powdered wig',[(0,.476,.41),(.103,.516,.452),(.217,.462,.415),(.327,.286,.31),(.35,.06,.073)],silver)
    for s in (-1,1):
        w.orb('swept forelock',(s*.198,-.194,.19),(.281,.284,.206),ivory,18)
        for j in range(3):
            z=.114-j*.144
            x=s*(.477+j*.03)
            w.cord('rolled wig',[(x,-.238,z),(x+s*.015,.023,z+.034),(x*.83,.28,z+.035)],.094,silver,12)
            def roll(t):
                a=t*tau*1.53
                r=.096-.083*t
                return x+s*r*cos(a),-.239-.022*t,z+r*sin(a)
            w.cord('ivory spiral',arc_points(23,roll),.018,ivory,6)
        for j in range(5):
            a=.12+j*.242
            w.cord('powdered wave',[(s*.078*sin(a),.072*cos(a),.333),(s*.325*sin(a),.327*cos(a),.289),
                    (s*.458*sin(a),.437*cos(a),.129),(s*.487*sin(a),.424*cos(a),-.028)],.058,ivory,8)
        w.orb('queue ribbon',(s*.091,.472,.008),(.111,.047,.059),red,12)
        # Laurel follows the front curls, above the eye line.
        def brow(t):
            x=.431*t
            z=.056+.068*t*t
            # Follow the bulge of the two front curls.
            y=-.194-.284*max(0,1-((x-.198)/.281)**2-((z-.19)/.206)**2)**.5
            return Vector((s*x,min(y-.033,-.49+.095*t*t),z))
        w.cord('laurel stem',arc_points(17,brow),.012,gold,6)
        for i in range(6):
            base=brow(.105+i*.145)
            tip=base+Vector((s*.063,-.024,.079))
            w.rings('laurel leaf',[[base+Vector((.002*cos(t),.002*sin(t),0)) for t in (0,pi/2,pi,3*pi/2)],
                     [(base+tip)/2+Vector((s*.028*cos(t),.013*sin(t),-.02*cos(t))) for t in (0,pi/2,pi,3*pi/2)],
                     [tip+Vector((.002*cos(t),.002*sin(t),0)) for t in (0,pi/2,pi,3*pi/2)]],gold)
    w.orb('queue knot',(0,.516,.01),(.054,.034,.054),gold,10)
    w.orb('laurel bezel',(0,-.488,.07),(.063,.038,.073),gold,10)
    w.orb('laurel garnet',(0,-.518,.069),(.045,.029,.052),redlight,10)


def dress(w,name,p):
    {'MasqueradeHost':masquerade,'MaestroHost':maestro}[name](w,p)
