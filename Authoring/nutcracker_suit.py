"""Midnight Sentinel, a clockwork nutcracker. Run with Python 3 + numpy.
The guest keeps their eyes and jaw. All dimensions in metres, +Z forward.
"""
import json
from math import cos, sin, pi, tau
import struct
import zlib

import numpy as np

import firebird_suit as f
from firebird_suit import (HEAD, CHEST, SIDES, SURF, OUT, UP, FRONT, emit, chain,
                           lathe, setting, rot, unit, plume, rgb)

WORDS = {
    'name': ('Страж полуночи', 'Midnight Sentinel'),
    'role': ('Заводной щелкунчик', 'Clockwork Nutcracker'),
    'card': ('Страж полуночи', 'Midnight Sentinel'),
    'take': ('Надеть мундир Стража полуночи', 'Wear the Midnight Sentinel’s uniform'),
    'plate': ('Двенадцать ударов, две искры под каблуками. Теперь у полуночи есть свой страж.',
              'Twelve chimes, two sparks underfoot. Midnight has its sentinel.'),
    'other': ('Ваш костюм уже нашёл вас. Этот мундир ждёт другого гостя.',
              'You already have a costume of your own. This uniform awaits another guest.'),
}

KEY, BEARING, QUILL, HAND = 'Winding Key', 'Winding Bearing', 'Plume Head Top', 'Hand Head Top'
AXLE = np.array((0,.962,-.475))
WATCH = np.array((0,1.815,.327))
HOUSING = np.array((0,.962,-.312))                               # the bearing under the key: a hinge of its own, it draws in when he leans back
REST = {k:v for k,v in f.REST.items() if not k.startswith('Wing')}
REST.update({KEY:(AXLE,0), BEARING:(HOUSING,0), HAND:(WATCH,0), QUILL:((0,1.956,.255),0)})
GOLD, BRASS, LIGHT, ICE = 'ffc655', 'c47025', 'fff0a3', '41f2fc'
NAVY, INK, SABLE, RUBY, RED = '162752', '0e1228', '271329', '890e28', 'df1322'
WHITE = 'fff5e3'
chunks = []


def ring(p,r,w,col=GOLD,mat='gold',face=FRONT,segments=24):
    across = unit(np.cross(UP,face))
    chain([p+r*(across*sin(a)+UP*cos(a)) for a in np.linspace(0,tau,(segments if not f.lod else 14)+1)],
          w,col,mat,face)


def ray(p,d,length,width,colour=GOLD,mat='gold',face=FRONT):
    """Folded metal spearhead, also used for the inset diamonds on the cuffs."""
    side = np.cross(face,d)
    emit([[p + d*(t*length) + side*(k*w*width) + face*((1-abs(k))*w*width*.45)
           for k in (-1,0,1)] for t,w in [(0,.04),(.42,1),(1,.02)]],mat,colour,face)


def dial():
    p = WATCH
    setting(p-FRONT*.014,.126,GOLD,segments=32,thickness=.14)
    setting(p,.111,INK,'silk',segments=32,thickness=.055)
    ring(p,.117,.009,BRASS)
    ring(p+FRONT*.007,.105,.006,GOLD)
    for i in range(12):
        d = rot(i*30) @ UP
        ray(p+FRONT*.007+d*.098,-d,.037 if i%3==0 else .023,.009,LIGHT,'flame')
    for a,l in [(-3,.062),(-30,.084)]:
        d = rot(a) @ UP
        ray(p+FRONT*.012,d,l,.011,WHITE,'gem')
    f.socket = HAND
    center = p+FRONT*.019
    chain([center-UP*.036,center+UP*.088],.0045,RED,'gem')
    setting(center+FRONT*.004,.015,GOLD)
    setting(center+FRONT*.011,.009,ICE,'flame')
    ray(center+UP*.058,UP,.034,.008,RED,'gem')
    f.socket = HEAD


def shako():
    lathe([(1.598,.18),(1.613,.261),(1.662,.268),(1.936,.312),(1.975,.304),
           (1.988,.274),(1.995,.002)],NAVY,'velvet',segments=40)
    lathe([(1.59,.218,.257,.01),(1.61,.283,.347,.043),(1.625,.286,.346,.042),
           (1.655,.267,.279,.009)],INK,segments=42)
    lathe([(1.608,.284,.348,.043),(1.615,.289,.35,.043),(1.621,.288,.348,.043)],
          GOLD,'gold',segments=40)
    lathe([(1.905,.308),(1.966,.315)],RED,'velvet',segments=40)
    for y,r,w in [(1.66,.274,.012),(1.901,.31,.01),(1.966,.318,.017)]:
        lathe([(y-w,r-.005),(y,r+.007),(y+w,r-.004)],GOLD,'gold',segments=40)
    for i in range(12):
        a = i*pi/6
        d = np.array((sin(a),0,cos(a)))
        setting(d*.315+UP*1.934,.013,LIGHT,'gem',face=d,segments=7)
        if not f.lod:
            chain([d*.271+UP*1.66,d*.308+UP*1.903],.005,BRASS,normal=d)
            if 3 <= i <= 8:
                # Little eight-point stars in the panels at the back of the shako.
                d = np.array((sin(a+pi/12),0,cos(a+pi/12)))
                p = d*.294 + UP*1.783
                x = np.cross(UP,d)
                for k in range(8):
                    v = x*sin(k*pi/4)+UP*cos(k*pi/4)
                    ray(p,v,.056 if not k%2 else .031,.009,GOLD,face=d)
                setting(p+d*.003,.012,ICE,'gem',face=d,segments=6)
    dial()
    for s,_ in SIDES:
        # Tasseled cords run from the cockade to each ear.
        for row in range(2):
            def cord(t):
                a = .37+1.29*t
                return (s*sin(a)*.305,1.815-.091*sin(t*pi)+.015*t-.029*row,cos(a)*.305)
            chain([cord(t) for t in np.linspace(0,1,17)],.009,GOLD,normal=UP)
            if not f.lod:
                for t in np.linspace(.07,.95,9):
                    x,y,z = cord(t)
                    d = unit((x,0,z))
                    setting(cord(t),.012,LIGHT,'gold',face=d,segments=6)
        d = np.array([s,0.,0.])
        p = d*.29+UP*1.79
        setting(p,.051,GOLD,face=d)
        setting(p+d*.024,.032,RED,'gem',face=d)
        # Powdered curls on the temples. The cheek and eyes themselves stay bare.
        for k in range(3):
            x = s*(.229-.033*k)
            y = 1.534-.005*k
            z = -.005-.084*k
            lathe([(-.163,.031),(-.12,.058),(-.033,.064),(.08,.056)],WHITE,'silk',(x,y,z),14)
            if not f.lod:
                for t in (-.115,-.066,-.017,.032):
                    lathe([(t-.019,.055),(t,.067),(t+.022,.058)],'ffe5be','silk',(x,y,z),14)
        # Waxed moustache curling up at each tip. Taper each stroke along the spiral.
        path = np.array([(s*x,y,z) for x,y,z in [
            (.002,1.35,.267),(.037,1.343,.278),(.083,1.321,.272),(.126,1.311,.263),
            (.171,1.317,.246),(.197,1.343,.235),(.2,1.364,.224),(.188,1.377,.228),(.174,1.368,.237)]])
        tangent = unit(np.gradient(path,axis=0))
        side = unit(np.cross(tangent,FRONT))
        emit([[pt+r*(cos(a)*FRONT*.77+sin(a)*v) for a in np.linspace(0,tau,11 if not f.lod else 6)]
              for pt,r,v in zip(path,[.012,.032,.033,.029,.022,.016,.012,.008,.001],side)],'silk',SABLE)
        if not f.lod:
            chain([path[i]+FRONT*w+UP*.009 for i,w in enumerate([.01,.022,.024,.021,.018,.012])],.0025,'663837','silk')
    setting((0,1.35,.285),.025,'c77841','silk',height=.89,thickness=.76)
    # White ostrich spray with a carmine underplume and gilt shafts.
    f.socket = QUILL
    for k in range(6):
        a = k/5
        palette = ['bb1825','ec2536','ffbf65'] if k==5 else ['f2aa43','ffdca5','fff5da','ffffff']
        plume((0,1.948,.267),(-.065+.504*a,2.364-.084*a-.234*a*a,.26-.245*a),
              .06+.004*k,palette,(.15,.15,1),(.031-.094*a,.135*a,.083-.181*a))
    f.socket = HEAD
    setting((0,1.969,.302),.056,GOLD,height=1.15)
    setting((0,1.97,.326),.039,RED,'gem',height=1.2)
    setting((0,1.97,.343),.018,LIGHT,'flame',segments=6)


def windup():
    # A toothed bearing underneath a rotating, openwork double-loop key.
    back = -FRONT
    p = HOUSING
    f.socket = BEARING
    setting(p,.159,BRASS,face=back,thickness=.26,segments=26)
    ring(p+back*.033,.133,.016,GOLD,face=back)
    setting(p+back*.043,.121,INK,'silk',face=back,thickness=.12,segments=26)
    if not f.lod:
        for i in range(16):
            d = rot(i*22.5)@UP
            ray(p+back*.042+d*.12,d,.067,.021,GOLD,face=back)
    for i in range(8):
        d = rot(i*45)@UP
        ray(p+back*.058+d*.069,d,.04,.011,ICE,'gem',back)
    for r,a,b,c in [(.063,.046,.087,GOLD),(.038,.080,.187,BRASS),(.056,.132,.164,GOLD)]:
        chain([p+back*a,p+back*b],r,c,normal=UP)
    f.socket = KEY
    for s,_ in SIDES:
        v = np.array((s,0.,0.))
        hub = AXLE+v*.157
        ring(hub,.126,.027,GOLD,face=back,segments=30)
        ring(hub,.10,.009,BRASS,face=back)
        if not f.lod:
            ring(hub+back*.024,.13,.005,LIGHT,face=back)
            for k in (-1,1):
                d = unit(v+k*UP)
                setting(hub+d*.126+back*.025,.016,ICE,'gem',face=back,segments=8)
        ray(hub+v*.058+back*.028,v,.129,.033,GOLD,face=back)
        ray(hub+v*.08+back*.044,v,.076,.016,RED,'gem',back)
    for i in range(4):
        ray(AXLE+back*.02,rot(i*90)@UP,.128,.028,GOLD,face=back)
    for r,z,c,m in [(.071,.005,GOLD,'gold'),(.055,.036,NAVY,'silk'),(.038,.059,ICE,'gem')]:
        setting(AXLE+back*z,r,c,m,face=back)
    f.socket = CHEST


def tails(s):
    # Tailcoat with a split open back and a pointed double border on each panel.
    ts = np.linspace(0,1,14 if not f.lod else 7)
    def length(v):
        return .48-.24*abs(v-.47)
    def row(t,v):
        a = .048+.99*v+.043*t
        r = .303+.15*t+.033*sin(t*pi)+.014*cos(v*tau)
        return (s*r*sin(a),.653-t*length(v), -r*cos(a)-.08*t)
    vs = [0,.055,.115,.175,.35,.5,.65,.825,.885,.945,1]
    colours = np.array([rgb(c) for c in [GOLD,GOLD,NAVY,RED,RUBY,RED,RED,RED,NAVY,GOLD,GOLD]])
    emit([[row(t,v) for v in vs] for t in ts],'silk',colours,-FRONT,drape=True)
    emit([[np.array(row(t,v)) + (s*.004,0,-.006) for v in vs] for t in [.916,.951,.987]],'gold',GOLD,-FRONT,drape=True)
    if f.lod:
        return
    # A woven North Star. Every thread samples the same cone and cloth
    # weights as its backing to stay sewn down while the fishtail sways.
    def sew(v,t,m=.009):
        return np.array(row(t*length(.5)/length(v),v)) + unit([s*.54,0,-1])*m
    for i in range(8):
        a = i*pi/4
        def spoke(t,v):
            return sew(.5+v*cos(a)+t*sin(a),.61+.84*(v*sin(a)-t*cos(a)))
        r = .282 if not i%2 else .19
        emit([[spoke(t,v*w) for v in (-1,0,1)] for t,w in [(0,.002),(.09,.054),(r,.002)]],
             'gold',GOLD,-FRONT,drape=True)
    for radius,c,m in [(.075,NAVY,.014),(.046,ICE,.018)]:
        emit([[sew(.5+r*sin(a),.61-.84*r*cos(a),m) for a in np.linspace(0,tau,9)]
              for r in [radius,.001]],'gem' if c==ICE else 'silk',c,-FRONT,drape=True)
    for k in (-1,1):
        emit([[sew(.5+k*(.255-.225*t)+v, .22+.122*sin(t*pi)) for v in (-.012,.012)]
              for t in np.linspace(0,1,11)], 'gold', GOLD, -FRONT, drape=True)


def sash():
    stops = [-1,-.82,-.63,-.53,0,.53,.63,.82,1]
    colours = np.array([rgb(c) for c in [GOLD,GOLD,NAVY,'488ed2',NAVY,'488ed2',NAVY,GOLD,GOLD]])
    def at(t,v):
        a = .88-1.8*t+.224*v
        r = .317 if .02 < t < .98 else .307
        return (r*sin(a), .724+.48*t, r*cos(a))
    emit([[at(t,v) for v in stops] for t in np.linspace(0,1,22)],'silk',colours,FRONT)
    d = unit(np.array(at(.852,0))*(1,0,1))
    p = at(.852,0)+d*.022
    setting(p-d*.016,.055,NAVY,'velvet',face=d,thickness=.32)
    setting(p,.053,RUBY,'velvet',face=d,thickness=.24)
    ring(p+d*.008,.05,.007,GOLD,face=d,segments=14)
    across = np.cross(UP,d)
    for i in range(8):
        a = i*pi/4
        ray(p+d*.019,across*sin(a)+UP*cos(a),.073 if not i%2 else .044,.015,GOLD,face=d)
    setting(p+d*.023,.027,ICE,'gem',face=d)


def tunic():
    lathe([(.519,.235),(.546,.307),(.632,.314),(.712,.301),(.91,.307),(1.137,.313),
           (1.193,.299),(1.22,.24),(1.253,.213)],RED,'silk',segments=40)
    for y,r,w in [(.548,.31,.011),(.682,.316,.057),(1.213,.274,.036)]:
        lathe([(y-w,r-.005),(y,r+.011),(y+w,r)],NAVY,'velvet',segments=36)
        for h in (y-w,y+w):
            lathe([(h-.009,r-.004),(h,r+.008),(h+.009,r-.002)],GOLD,'gold',segments=36)
    setting((0,.68,.328),.09,GOLD,height=.78,thickness=.19,segments=8)
    setting((0,.68,.344),.07,INK,'velvet',height=.72,thickness=.17,segments=8)
    for i in range(8):
        ray(np.array((0,.68,.358)),rot(i*45)@UP,.048 if i%2 else .059,.01)
    setting((0,.68,.364),.017,ICE,'gem')
    sash()
    for s,_ in SIDES:
        chain([(s*.018,.749,.308),(s*.018,1.199,.311)],.008,BRASS)
        for i in range(4):
            y = .798+i*.101
            def at(t,h=0):
                a = t*(.507+.071*i)
                return (s*.322*sin(a), y+.028*t-.024*sin(t*pi)+h, .322*cos(a))
            chain([at(t) for t in np.linspace(.02,1,12)],.012,GOLD)
            if not f.lod:
                chain([at(t,-.022) for t in np.linspace(.065,1,12)],.005,LIGHT)
            d = unit(np.array(at(1))*(1,0,1))
            p = at(1)+d*.008
            setting(p,.029,GOLD,face=d,thickness=.61)
            if not f.lod:
                setting(p+d*.018,.012,LIGHT,'gem',face=d,segments=7)
            setting(at(.11),.018,BRASS,thickness=.65)
        tails(s)
    setting((0,1.173,.31),.047,GOLD,height=1.1)
    setting((0,1.173,.331),.031,ICE,'gem',height=1.1)
    windup()


def boots(s):
    center = np.array([s*.12924,0,0])
    lathe([(.335,.093),(.501,.122),(.587,.119)],WHITE,'silk',center,18)
    lathe([(.002,.0004,.0006,.035),(.002,.092,.143,.035),(.014,.098,.16,.039),(.041,.098,.157,.035),
           (.05,.092,.151,.029)],INK,'velvet',center,20)
    lathe([(.039,.094,.154,.037),(.077,.094,.152,.034),(.103,.086,.117,.022),
           (.158,.084,.088,0),(.241,.094,.096,0),(.335,.105,.104,0),(.37,.106,.106,0)],INK,'silk',center,20)
    lathe([(.332,.108),(.361,.119),(.401,.116),(.403,.102)],RUBY,'silk',center,18)
    for y,r in [(.331,.108),(.399,.119),(.153,.089)]:
        lathe([(y-.009,r-.004),(y,r+.009),(y+.009,r-.001)],GOLD,'gold',center,18)
    lathe([(.04,.098,.161,.037),(.053,.1,.159,.036)],GOLD,'gold',center,20)
    setting(center+(0,.154,.094),.035,GOLD,height=.74,segments=8)
    setting(center+(0,.154,.109),.023,RED,'gem',height=.71,segments=8)
    ray(center+(0,.301,.118),UP,.127,.026)
    if not f.lod:
        chain([center+(s*.116,.399,0),center+(s*.132,.57,.001)],.011,RED,'silk')
        for j in range(3):
            setting(center+(s*.064,.217+j*.032,.075),.009,GOLD,face=(s,0,1),segments=6)


def sleeve(s):
    origin = np.array([s*.26264,1.13077,0])
    angle = s*14.5
    arm = rot(angle)
    def part(profile,c,mat='silk'):
        lathe(profile,c,mat,origin,18,angle)
    part([(-.543,.0004),(-.54,.023),(-.524,.059),(-.467,.072),(-.399,.065),(-.361,.054)],WHITE)
    part([(-.375,.088),(-.273,.084),(-.122,.109),(.003,.124),(.081,.071)],RED)
    part([(-.422,.069),(-.398,.099),(-.366,.104),(-.283,.096),(-.262,.085)],NAVY,'velvet')
    for y,r in [(-.397,.1),(-.287,.099)]:
        part([(y-.011,r-.007),(y,r+.007),(y+.011,r)],GOLD,'gold')
    for j in range(4):
        d = arm @ np.array((s*sin(.826*j-.54),0,cos(.826*j-.54)))
        ray(origin+d*.107-arm@UP*.39,arm@UP,.095,.02,GOLD,face=d)
    # Domed shoulder scale with a fringe around the outside of the upper arm.
    part([(-.021,.117),(-.017,.144),(.033,.149),(.071,.123),(.105,.068),(.119,.004)],GOLD,'gold')
    part([(.029,.149),(.043,.151),(.069,.13),(.096,.085),(.113,.025)],NAVY,'velvet')
    part([(.032,.151),(.042,.155),(.052,.147)],BRASS,'gold')
    for t in np.linspace(-.16,pi+.16,14 if not f.lod else 8):
        v = arm @ np.array([s*sin(t),0,cos(t)])
        length = .116+.046*sin(t)
        p = origin+v*.131-arm@UP*.008
        tip = p+v*.014-arm@UP*length
        chain([p,p+v*.013-arm@UP*.034,tip],.015 if not f.lod else .022,GOLD,normal=v)
        setting(tip,.017,GOLD,height=1.22,face=v,segments=7)
        if not f.lod:
            setting(p+v*.013,.011,LIGHT,face=v,segments=6)
    if not f.lod:
        for j in range(4):
            t = .44+.752*j
            v = arm @ np.array([s*sin(t),0,cos(t)])
            normal = unit(v+arm@UP)
            p = origin+arm@UP*.067+v*.129
            setting(p,.018,GOLD,face=normal,segments=8)
            setting(p+normal*.007,.011,RED,'gem',face=normal,segments=8)


def form():
    # Clock-face plinth and the shared brass reading plate at eye-down height.
    lathe([(0,.446),(.01,.481),(.052,.483),(.088,.447),(.10,.416),(.10,.002)],NAVY,'velvet',segments=40)
    for y,r in [(.017,.483),(.081,.458)]:
        lathe([(y-.009,r),(y,r+.007),(y+.009,r-.002)],GOLD,'gold',segments=40)
    for i in range(24):
        a = i*tau/24
        d = np.array([sin(a),0,cos(a)])
        setting(d*.479+UP*.049,.017,LIGHT if i%2 else RED,'gem',face=d,segments=6)
        ray(d*(.31 if not i%2 else .35)+UP*.101,d,.108 if not i%2 else .068,.017,GOLD,face=UP)
    lathe([(.08,.039),(.61,.039),(.65,.15),(.728,.244),(1.278,.263),(1.342,.105),(1.395,.091),
           (1.433,.211),(1.55,.229),(1.66,.204),(1.727,.155),(1.791,.028)],GOLD,'gold',segments=27)
    lathe([(1.36,.194),(1.4,.232),(1.47,.238),(1.59,.242),(1.66,.224),(1.728,.188)],
          'faac64','silk',segments=32)
    for s,_ in SIDES:
        lathe([(.11,.053),(.52,.085),(.663,.114)],NAVY,'silk',(s*.129,0,0),14)
        d = unit((s*.51,0,1))
        p = d*.237+UP*1.567
        setting(p,.076,WHITE,'silk',face=d,height=1.15)
        setting(p+d*.033,.043,NAVY,'silk',face=d,height=1.25)
        setting(p+d*.053+UP*.014,.012,ICE,'flame',face=d)
        setting((s*.174,1.48,.17),.031,RED,'silk',face=(s,0,1))
        chain([p+d*.014+UP*.101,p+d*.007+(s*.071,.119,-.049)],.012,SABLE,'silk',normal=d)
    chain([(0,.101,.23),(0,.495,.503),(0,.56,.565)],.016,GOLD)
    setting((0,.56,.565),.151,GOLD,height=.47,face=(0,.55,1),thickness=.09,segments=28)
    setting((0,.57,.579),.133,NAVY,height=.40,face=(0,.55,1),thickness=.08,segments=28)
    setting((0,.58,.588),.022,ICE,'flame',face=(0,.55,1))


def generate():
    chunks.clear()
    f.chunks = chunks
    for f.lod in (0,2):
        f.socket = HEAD
        shako()
        f.socket = CHEST
        tunic()
        for s,name in SIDES:
            f.socket = 'Arm '+name
            sleeve(s)
            f.socket = 'Leg '+name
            boots(s)
    f.lod, f.socket = 0, 'Stand'
    form()


def pack():
    def sized(data):
        return struct.pack('<i', len(data)) + data
    words = {k: dict(ru=ru, en=en) for k, (ru, en) in WORDS.items()}
    out = bytearray(b'SUIT' + struct.pack('<i', 2))
    out += sized(json.dumps(words, ensure_ascii=False).encode())
    out += struct.pack('<i', len(REST))
    for name, (offset, angle) in REST.items():
        a = angle * pi / 360
        out += sized(name.encode()) + struct.pack('<7f', *offset, 0, 0, sin(a), cos(a))

    keys = sorted(set((s, detail) for s, detail, *_ in chunks))
    out += struct.pack('<i', len(keys))
    for name, detail in keys:
        offset, angle = REST.get(name, ((0,0,0),0))
        verts, tris, count = [], [], 0
        for s, level, p, normal, colour, mat, cloth, w, uv, t in chunks:
            if (s, level) != (name, detail):
                continue
            uv0 = np.tile(SURF[mat], (len(p), 1))
            uv1 = np.tile([0,0,0,int(cloth)], (len(p), 1))
            # The tails start at the belt. Keep every layer there pinned
            # when the cloth springs sweep right out on a jump.
            if cloth:
                w = np.clip((.62 - p[:,1]) / .44, 0, 1)
            uv2 = np.column_stack((np.tile([0,0,1], (len(p), 1)), w))
            verts.append(((p-offset) @ rot(angle), normal @ rot(angle), colour, uv0, uv1, uv2, uv))
            tris.append(t + count)
            count += len(p)
        idx = np.concatenate(tris)
        assert count < 65536 and idx.max() < count and idx.min() >= 0
        print(name, 'LOD', detail, count, 'vertices', len(idx), 'triangles')
        out += sized(name.encode()) + struct.pack('<4i', detail, 0, count, idx.size)
        for k, col in enumerate(zip(*verts)):
            v = np.concatenate(col)
            assert np.isfinite(v).all()
            out += np.uint8(v.round().clip(0, 255)).tobytes() if k == 2 else v.astype('<f4').tobytes()
        out += idx.astype('<u2').tobytes()
    compressor = zlib.compressobj(9, zlib.DEFLATED, -15)
    (OUT / 'kin6.bin').write_bytes(compressor.compress(out) + compressor.flush())


if __name__ == '__main__':
    generate()
    pack()
