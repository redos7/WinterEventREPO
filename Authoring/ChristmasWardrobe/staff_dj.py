"""Headphones and stage clothes fitted around the stock semibot dome and jacket."""
from math import cos, pi, sin, tau

from mens import arc_points, finish, moving_detail
from winter_men import disk_xz, finished_box, ring_xz


def diffuser(name, color, strength, channel=None):
    mat = finish(name, color, .06, .25)
    shader = mat.node_tree.nodes['Principled BSDF'].inputs
    shader['Emission Color'].default_value = mat.diffuse_color
    shader['Emission Strength'].default_value = strength
    if channel is not None:
        mat['beatChannel'] = channel
    return mat


def headphones(w, p, light, height, sections):
    # The widest part of the enamel head measures .554 in Head authoring space.
    w.socket = 'Head'
    if height is None:
        # Short slider rails disappear between the dome and the folded hat cuff.
        # The rest of the band is hidden under the knit.
        for side in (-1, 1):
            rail = [(side*x,.023,z) for x,z in [(.582,-.236),(.572,-.115),(.54,-.023),(.488,.057)]]
            w.cord('under-cap slider',rail,.028,p['trim'],10)
            w.cord('slider inlay',[(x,y-.027,z) for x,y,z in rail],.008,p['metal'],6)
    else:
        band = arc_points(37, lambda t: (.59*cos(pi*t), .027, -.31+height*sin(pi*t)))
        w.cord('padded studio band', band, .053, p['trim'], 12)
        w.cord('band piping', [(x, y-.05, z) for x,y,z in band], .013, p['metal'])
    for s in (-1, 1):
        w.orb('padded monitor', (s*.56,.023,-.315), (.093,.16,.183), p['dark'], 16)
        # Fitted speaker shell, metal retaining ring, and inset face.
        def cup(label, profile, mat):
            w.rings(label, [[(s*x, .023+r*cos(tau*j/sections), -.315+s*r*sin(tau*j/sections))
                             for j in range(sections)] for x,r in profile], mat, smooth=sections>8)
        cup('monitor shell', [(.585,.145),(.61,.163),(.678,.16),(.69,.135)], p['trim'])
        cup('milky light ring', [(.65,.162),(.674,.163),(.681,.156)], light[s] if isinstance(light, dict) else light)
        cup('brushed end cap', [(.679,.129),(.7,.112),(.702,.099)], p['dark'])
        cup('monitor badge', [(.702,.065),(.713,.057)], p['metal'])


def aurora(w, p):
    ice = diffuser('Aurora / ice glass', '76f4e7', 1.0)
    amber = diffuser('Aurora / honey glass', 'ffbe55', 1.2)
    pine = finish('Aurora / spruce yarn', '13535d', .03, .85)
    # Raised Fair Isle motifs are laid onto a curved band on both faces.
    w.lathe('spruce yoke', [(.31,.511,.413),(.37,.523,.423),(.445,.517,.418)], pine)
    for z,rx,ry in [(.312,.512,.414),(.445,.517,.418)]:
        w.cord('knitted yoke edge', arc_points(65, lambda t: (rx*sin(tau*t),-ry*cos(tau*t),z)), .008, p['trim'], 6)
    for j in range(24):
        a = tau*j/24
        tall = j % 2 == 0
        h = .05 if tall else .028
        points = [(.529*sin(a+da),-.43*cos(a+da),.377+dz)
                  for da,dz in [(0,-h),(.077,0),(0,h),(-.077,0)]]
        w.mesh('woven lozenge', points, [(0,1,2,3)], p['ivory'] if tall else p['metal'])
    def cable(a):
        return (.498*sin(a), -.405*cos(a), .125-.048*cos(2*a))
    w.cord('braided light string', arc_points(73,lambda t:cable(t*tau)), .009, pine, 6)
    for j in range(22):
        a = tau*j/22
        x,y,z = cable(a)
        w.orb('lamp ferrule', (x,y,z), (.014,.014,.019), p['metal'], 8)
        # Two continuous runs around the sweater keep the wave visible from either side.
        bulb = diffuser(f'Aurora / bulb {j:02d}', '76f4e7' if j%2 else 'ffbe55', 1, (j+5)%11)
        w.orb('pear light', (x*1.017,y*1.017,z-.023), (.024,.024,.032), bulb, 10)
    for s in (-1,1):
        w.orb('quaver', (s*.069-.026,-.407,.181), (.046,.021,.032), pine)
        w.cord('quaver stem', [(s*.069+.011,-.413,.18),(s*.069+.011,-.418,.295+s*.015)], .012, pine)
    w.cord('linked quavers', [(-.058,-.418,.28),(.08,-.418,.31)], .021, p['metal'])
    w.star('winter star', 0,-.453,.38,.063,.018,4,amber)
    headphones(w,p,ice,.585,24)
    w.cord('shearling head cushion', arc_points(21,lambda t:(.543*cos(pi*(.21+.58*t)),.026,-.31+.548*sin(pi*(.21+.58*t)))),.047,p['ivory'],10)
    for s in (-1,1):
        for k in range(6):
            a=k*tau/6
            w.cord('snow crystal spoke', [(s*.714,.023,-.315),
                        (s*.714,.023+.099*cos(a),-.315+.099*sin(a))],.009,p['ivory'],5)
    # Hang the wind chimes outside the cheek and the health display.
    pivot = (.667,-.032,-.461)
    w.orb('chime bracket',pivot,(.041,.04,.03),p['metal'],10)
    chimes=[w.cord('chime bridge',[(.593,-.126,-.49),pivot,(.741,.062,-.49)],.012,p['metal'])]
    for j,(x,y,bottom) in enumerate([(.593,-.126,-.671),(.667,-.032,-.744),(.741,.062,-.699)]):
        chimes.append(w.cord('silk chime hanger',[(x,y,-.485),(x,y,-.542)],.006,pine,5))
        chimes.append(w.cord('frosted crystal',[(x,y,-.53),(x,y,bottom+.036),(x,y,bottom)],
                            lambda t:.021 if t<1 else .004, ice if j==1 else amber, 6))
    moving_detail(chimes, 'Pendant', pivot, 'AuroraChimes')


def vinyl(w,p):
    copper = finish('Vinyl / oxblood leather', 'a54934', .14, .52)
    wax = finish('Vinyl / black lacquer','151222',.4,.24)
    groove = finish('Vinyl / pressed groove','58425f',.42,.31)
    stereo = {-1: diffuser('Vinyl / left meter','56f6d0',1,0),
               1: diffuser('Vinyl / right meter','ff9a47',1,1)}
    jade = diffuser('Vinyl / centre meter','fadd99',.9)
    # Braided racing stripes and a ribbed hem wrap round the bomber.
    for s in (-1,1):
        for a in (.83,pi-.83):
            for shift,mat,r in [(0,copper,.029),(.086,p['trim'],.009)]:
                angle = s*(a+shift)
                path=[(rx*sin(angle),-ry*cos(angle),z) for z,rx,ry in
                      [(.045,.483,.39),(.18,.492,.398),(.37,.52,.42),(.48,.506,.409)]]
                w.cord('raglan seam',path,r,mat)
    w.lathe('rib-knit hem', [(.003,.487,.393),(.044,.492,.396),(.07,.481,.389)],copper)
    w.lathe('knitted pinstripe', [(.021,.492,.398),(.036,.493,.399)],p['trim'])
    # Portable cassette deck, with a pair of visible tape hubs.
    finished_box(w,'cassette case',(.43,.074,.247),(0,-.408,.262),.028,p['trim'])
    finished_box(w,'cassette well',(.373,.03,.182),(0,-.45,.272),.014,wax)
    finished_box(w,'tape window',(.14,.013,.05),(0,-.471,.289),.005,copper)
    for s in (-1,1):
        center = (s*.104,-.468,.29)
        disk_xz(w,'take-up spool',center,[(0,.047),(.015,.044)],stereo[s],segments=16)
        disk_xz(w,'spindle',(s*.104,-.483,.29),[(0,.019),(.008,.017)],wax,segments=8)
    for i in range(5):
        finished_box(w,'deck key',(.045,.015,.02),((i-2)*.061,-.472,.216),.004,jade if i==2 else stereo[-1 if i<2 else 1])
    disk_xz(w,'turntable surround',(0,.364,.259),[(0,.212),(.052,.222),(.062,.213)],p['trim'],1)
    # Circular grooves stay on the fixed platter. A coloured sector makes spin readable.
    disk_xz(w,'platter',(0,.427,.259),[(0,.207),(.012,.203)],wax,1)
    for r in (.106,.143,.175,.196):
        ring_xz(w,'record groove',(0,.44,.259),r,.003,groove,sides=5)
    pivot = (0,.444,.259)
    record=[w.orb('vinyl label',pivot,(.083,.012,.081),p['metal'],20),
            w.orb('spindle',(0,.459,.259),(.018,.012,.018),wax,10)]
    for s,a in [(-1,.35),(1,pi+.35)]:
        for k in range(3):
            t=a+.087*k
            record.append(w.cord('specular streak',[(r*cos(t),.445,.259+r*sin(t)) for r in (.088,.19)],
                                 .009 if k==0 else .003, stereo[s] if k==0 else p['trim'],6))
    record.append(w.cord('label stripe',[(-.068,.459,.285),(.032,.459,.323)],.01,copper))
    moving_detail(record,'Disc',pivot,'VinylRecord',motionAxis=(0,1,0))
    w.orb('tonearm mount',(.226,.387,.37),(.044,.073,.042),p['trim'])
    w.cord('tonearm',[(.226,.459,.37),(.216,.475,.258),(.124,.475,.192)],.012,p['ivory'])
    finished_box(w,'stylus',(.052,.025,.024),(.125,.47,.192),.009,copper)
    w.socket='Head'
    w.lathe('watch cap',[(.01,.498,.429),(.18,.47,.387),(.309,.406,.335),(.411,.236,.195),(.462,.035,.027)],p['cloth'])
    w.lathe('folded cuff',[(.005,.509,.437),(.026,.53,.448),(.119,.529,.442),(.143,.505,.429)],copper)
    w.lathe('cuff stripe',[(.041,.534,.453),(.07,.534,.453)],p['trim'])
    for j in range(18):
        a=tau*j/18
        path=[(x*sin(a),-y*cos(a),z) for z,x,y in [(.128,.489,.401),(.183,.473,.39),(.311,.41,.339),(.412,.237,.196),(.455,.061,.051)]]
        w.cord('rib seam',path,.009,groove,5)
    finished_box(w,'woven badge',(.181,.025,.117),(.04,-.454,.09),.01,wax)
    for j,h in enumerate([.035,.064,.09,.047,.062]):
        w.cord('equalizer stitch',[(.04+.028*(j-2),-.473,.059),(.04+.028*(j-2),-.473,.059+h)],.008,jade if j==2 else stereo[-1 if j<2 else 1],5)
    headphones(w,p,stereo,None,28)


def prism(w,p):
    rgb = diffuser('Prism / white rim','ffffff',.95)
    blue = diffuser('Prism / glacier','39d9ff',1.12)
    violet = diffuser('Prism / ultraviolet','ed65fe',1.04)
    obsidian = finish('Prism / smoked quartz','21304a',.59,.26)
    for s in (-1,1):
        # Follow the barrel curvature instead of spanning it with straight chords.
        for side in (-1,1):
            for n,mat in enumerate((p['trim'],violet,blue)):
                start = .46 - .061*n
                path = arc_points(11,lambda t: (s*.508*sin(.94*t),side*.422*cos(.94*t),
                                               .155-.046*n+(start-.155+.046*n)*t))
                w.cord('spectral chevron',path,.015 if n==0 else .011,mat,6)
    w.cord('inset diamond',[(0,-.451,.45),(.169,-.451,.289),(0,-.451,.128),(-.169,-.451,.289),(0,-.451,.45)],.019,obsidian,6)
    disk_xz(w,'prism bearing',(0,-.397,.289),[(0,.11),(.062,.096)],obsidian,segments=8)
    pivot = (0,-.471,.289)
    core=[]
    for j,mat in enumerate((blue,p['metal'],violet)):
        a=tau*j/3
        start=(.096*cos(a),-.467,.289+.096*sin(a))
        end=(.096*cos(a+tau/3),-.467,.289+.096*sin(a+tau/3))
        core.append(w.mesh('cut crystal facet',[start,end,(0,-.531,.289),(0,-.457,.289)],
                           [(0,1,2),(0,3,1),(1,3,2),(2,3,0)],mat))
    moving_detail(core,'Rotor',pivot,'PrismCore',motionAxis=(0,-1,0))
    # Five discrete cells on each of seven bands. All share the jacket draw pass.
    for column,colour in enumerate(('32baff','38dcff','58f9ea','9ebaff','b58bff','e174fc','ff71cd')):
        x=(column-3)*.048
        for row in range(5):
            channel=column*5+row
            led=diffuser(f'Prism / spectrum {channel:02d}',colour,1,channel)
            finished_box(w,'spectrum cell',(.036,.013,.027),(x,.436,.278+.035*row),.003,led)
    headphones(w,p,violet,.58,6)
    # The visor follows the forehead above the measured top of both irises.
    for s in (-1,1):
        top=[(0,-.508,.106),(s*.234,-.451,.155),(s*.441,-.282,.217),(s*.564,-.046,.111)]
        low=[(0,-.508,-.012),(s*.234,-.451,.023),(s*.441,-.282,.048),(s*.564,-.046,-.084)]
        # Give each brow facet a return edge and real thickness at the temple.
        panels = []
        for (x,y,z), (_,_,bottom) in zip(top,low):
            corners = [(x,y,z),(x,y,bottom),(.94*x,.94*y,bottom),(.94*x,.94*y,z)]
            panels.append(corners if s > 0 else list(reversed(corners)))
        w.rings('split visor',panels,obsidian,smooth=False)
        w.cord('hinge', [low[-1],(s*.587,.02,-.20)],.03,obsidian,6)
        w.cord('visor edge',low,.019,blue,6)
        w.cord('visor brow',top,.014,p['trim'],6)
        for j in range(2):
            x=s*(.591+.055*j)
            fin=[(x,-.078,-.213),(x,.105,-.219),(x,.218+.04*j,.204-.135*j),(x,.049,.053-.092*j)]
            w.rings('swept monitor fin', [[(x+offset,y,z) for x,y,z in fin] for offset in (-.011,.011)],
                    p['metal'] if j==0 else obsidian, smooth=False)
            w.cord('fin edge',fin[1:],.016,blue if j==0 else rgb,6)


def dress(w, name, p):
    w.socket='Body'
    if name=='AuroraDJ':
        aurora(w,p)
    elif name=='VinylDJ':
        vinyl(w,p)
    else:
        prism(w,p)
