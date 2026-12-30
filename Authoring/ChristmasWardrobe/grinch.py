"""Гринч. A split forelock, cocked eyebrow, pulsing heart and stolen gifts."""
from math import cos, exp, pi, sin, tau

import bpy
from mathutils import Matrix, Vector

from footwear import cuff
from mens import Atelier, arc_points, finish, moving_detail
from newyear_wild import band, blade, lerp_rows, rounded
from social_cozy import heart
from staff_dj import diffuser
from winter_men import finished_box, paints


class Tailor(Atelier):
    """Trace ornaments in metres, then fit them to the enamel shell at export."""
    def local(self, point):
        x, y, z = point
        if self.socket == 'Head':
            return x/.457, y/.550, (z-.933)/.54
        if self.socket == 'Body':
            return x/.632, y/.790, (z-.180)/.652
        return point

    def mesh(self, label, vertices, faces, material, smooth=False):
        return super().mesh(label, [self.local(v) for v in vertices], faces, material, smooth)


# Leave the enamel shell and both spherical eyes visible between the
# crest and the smile. The pivot of the hinge sits at the back of the head.
CROWN = [(.81,.265),(.854,.255),(.888,.238),(.917,.226),(.949,.215),
         (.979,.188),(1.014,.151),(1.043,.108),(1.065,.058),(1.074,.012)]


def smooth(t):
    t = min(1,max(0,t))
    return t*t*(3-2*t)


def hood(a,t,d=0):
    s,c = sin(a),cos(a)
    edge = .878+max(c,0)**4*(-.039*exp(-(s/.28)**2)+.047*s)
    z = edge+(1.074-edge)*t
    r = lerp_rows(CROWN,z)[0]+d
    return r*s,-r*c,z


def face(w,p):
    angles = [j*tau/80 for j in range(80)]
    def row(t,d):
        return [hood(a,t,d) for a in angles]
    rings = [row(0,-.031),row(0,-.009),row(.025,-.002)]
    rings += [row(i/21,0) for i in range(1,22)]
    w.rings('fitted crest',rings,p['lime'])
    # A narrow rubber lining follows the metal dome.
    path = [hood(a,0,-.01) for a in angles+[tau]]
    w.cord('hood welt',path,.011,p['ink'],8)
    muzzle(w,p)
    crown_fur(w,p['cheek_shades'])
    nape_fur(w,p['cheek_shades'])
    w.orb('button nose',(0,-.301,.743),(.033,.026,.022),p['nose'],20)
    for s in (-1,1):
        w.orb('nostril',(s*.013,-.322,.736),(.005,.003,.003),p['brow'],10)


def crown_fur(w,shades):
    # Measure outwards from the cowlick. The power curve gives the roots
    # more room along the shallow slope at the top of the shell.
    def strand_point(a,u,loft):
        tilt = min(1,u)*pi/2
        x,y,z = hood(a,1-u**1.72,loft*sin(tilt))
        return (x,y,z+loft*cos(tilt))

    # Interleave the hairline with a shorter, raised layer that sweeps
    # out from the crown. Each parting has its own direction and length.
    for layer,count in enumerate((56,36,18)):
        for i in range(count):
            phase = 2.4*i+layer*1.2
            a = tau*(i+.45*layer+.12*sin(phase))/count
            drift = .12*sin(5*a-.8)+.047*sin(phase)
            if layer==2:
                start = .015
                stop = .363+.075*cos(phase)+.045*sin(3*a)
            elif layer==1:
                start = .048+.024*cos(phase)
                stop = .61+.11*sin(phase)+.06*cos(7*a)
            else:
                start = .42+.09*cos(phase)
                front = smooth((cos(a)-.28)/.52)
                stop = 1.015+.046*sin(phase)+.025*cos(8*a)-.107*front+.048*exp(-(sin(a)/.38)**2)*front
            width = .0135+.0017*cos(1.3*phase)-.0015*layer
            tone = round(5+2.5*sin(phase)+1.6*cos(4*a))
            for fine in (False,True):
                if fine and layer==2:
                    continue
                path = []
                steps = 5 if fine or layer==2 else 6
                for j in range(steps+1):
                    t = j/steps
                    # Ease the tips outward so their ends turn clear of
                    # the black welt and the pair of glass eyes.
                    u = start+(stop-start)*(t+.115*t*t*(1-t)*4)
                    u -= (.018+.02*cos(phase*1.9))*t**5
                    angle = a-(.285+drift)*(1-t)+drift*sin(pi*t)
                    angle += .022*sin(phase+.2)*sin(tau*t)+.078*sin(phase*.8)*t**4
                    lift = -.008*(1-t)**3+.009*sin(pi*t)+(.017+.007*sin(1.6*phase))*t**3
                    if layer==2:
                        lift += (.003+.007*sin(phase))*t**3
                    if fine:
                        u += .046*cos(phase*1.7)*t*t
                        angle += (.043 if i%3 else -.043)*t+.024*sin(phase)*sin(pi*t)
                        lift += .008*sin(.75*pi*t)+.004*t**3
                    if not layer:
                        # Taper into the narrow widow's peak between the brows.
                        lift -= front*.010*t**4
                    path.append(strand_point(angle,u,lift))
                b = width*(.36 if fine else 1)
                blade(w,'crown wisp' if fine else 'crown tuft',path,
                      [(0,.25*b,.22*b),(.34,.88*b,.62*b),(.6,b,.68*b),
                       (.82,.57*b,.42*b),(1,.00038,.0003)],
                      shades[tone+4 if fine else tone],(cos(a),sin(a),0),5 if fine else 7)


def nape_fur(w,shades):
    # Work down the back of the moving shell. The angle is measured
    # from the hinge, with zero directly above the health display.
    profile = [(.678,.253),(.797,.244),(.896,.219),(.976,.170)]
    for row,count in enumerate((59,57,53,49)):
        for i in range(count):
            phase = 2.4*i+4.13*row
            a = ((i+.23*sin(phase)+.36*(row%2))/(count-1)-.5)*3.31
            temple = smooth((abs(a)-1.24)/.42)
            wave = sin(8*a-.47*row)
            # Part over the hinge, curling out into the two cheek fans.
            hem = .697+.015*exp(-(a/.23)**2)+.032*temple+.009*wave-.008*sin(3*a)**2
            end = hem+row*.042+.009*cos(phase*1.11)+.004*row*sin(phase)
            length = min(.973-end,.131+.020*sin(phase*1.26))
            flow = .149*sin(1.7*a)-.052*row+.071*wave
            width = .0117+.0019*cos(phase*1.52)+.0006*row
            tone = round(3.9+.59*row+1.8*sin(phase)+1.8*cos(6*a-.42*row))
            for fine in (False,True):
                path = []
                for j in range(6):
                    t = j/5
                    z = end+length*(1-t)+.005*sin(phase+.1)*sin(pi*t)
                    angle = a-flow*(1-t)+.068*sin(5*a+.3*row)*sin(pi*t)
                    angle += .014*cos(phase)*sin(tau*t)+.045*sin(phase*1.23)*t**3
                    lift = -.009*(1-t)**3+.013*sin(.83*pi*t)+(.011+.006*cos(phase))*t**3
                    lift += .014*smooth((z-.819)/.062)*sin(pi*t)+.012*temple*t*t
                    lift += (.005*wave+.006*sin(3*a)**2)*t*t
                    if fine:
                        angle += .045*cos(phase*.8)*t+.021*sin(phase*.93)*sin(pi*t)
                        z += .011*sin(phase*1.7)*t*t
                        lift += .008*sin(.76*pi*t)+.009*t**4
                    z = max(z,.676+.026*exp(-(angle/.25)**2))
                    r = lerp_rows(profile,z)[0]+.006*sin(2*angle)**2+lift
                    path.append((r*sin(angle),r*cos(angle),z))
                b = width*(.32 if fine else 1)
                blade(w,'nape wisp' if fine else 'nape tuft',path,
                      [(0,.3*b,.26*b),(.38,b,.64*b),(.64,.86*b,.61*b),
                       (.82,.49*b,.37*b),(1,.00038,.0003)],
                      shades[tone+4 if fine else tone],(cos(a),-sin(a),0),5 if fine else 6)


def mouth(a):
    # Offset the low point toward the raised eyebrow.
    # Each half climbs at a different rate to its cheek dimple.
    s = sin(a)
    x = .29*s-.026
    u = abs(x)/(.185 if x>0 else .198)
    lift = .126 if x>0 else .096
    tip = exp(-((u-1.018)/.09)**2)
    reach = smooth((1.375-abs(a))/.55)
    end = smooth((1.58-abs(a))/.30)
    # Round the join so the corners turn back without a sharp point.
    bend = min(u,1)
    if .91<u<1.09:
        bend = 1-(1.09-u)**2/.36
    z = .598+lift*(.85*bend**2+.15*bend**6)+.004*tip
    r = .244+(.035+.016*cos(a)**3-.006*tip)*end
    return r,.662+(z-.662)*reach,u


def muzzle(w,p):
    # Keep the whole grin on the upper shell as it pivots open.
    def profile(a):
        s,c = sin(a),max(0,cos(a))
        r,z,u = mouth(a)
        gap = .00115+.0024*smooth((1.09-u)/.21)
        # Reduce the depth near the mounting screws.
        taper = smooth((1.38-abs(a))/.32)
        h = .695+.069*exp(-(s/.296)**2)+.096*exp(-((abs(s)-.834)/.2)**2)
        h = max(h,z+.035)
        h = .718+(h-.718)*smooth((1.58-abs(a))/.30)
        b = z+gap
        # Turn the upper fold under the muzzle, just outside the
        # cylinder swept by the lower jaw as the lid opens.
        out = [(.222,.675),(.236,.665),(min(r-.006,.256),.665),
               (r-.004,b+.001),(r,b)]
        nose = exp(-(s/.286)**2)
        cheek = exp(-((abs(s)-.807)/.185)**2)*taper
        dimple = exp(-((u-1.01)/.114)**2)
        top = .239+.015*taper+.041*nose+.029*cheek
        bulge = .004+.005*taper+.011*c**5+.019*cheek
        for k in range(1,15):
            t = k/14
            depth = r+(top-r)*t+bulge*sin(pi*t)**.79
            # Pinch the corners into the cheek and roll the edge
            # back out above each crease, like a pair of dimples.
            depth -= .009*dimple*sin(pi*t)*cos(pi*t)
            depth += .007*cheek*sin(pi*t)**2
            out.append((depth,b+(h-b)*t))
        out += [(top-.01,h+.002),(.221,h-.007)]
        return [(d*s,-d*c,v) for d,v in out]

    n = 144
    rows = [profile(1.58*(1-2*i/n)) for i in range(n+1)]
    shell = w.rings('smiling muzzle',rows,p['lime'])
    shell.data.materials.append(p['ink'])
    shell.data.materials.append(p['leaf'])
    for i in range(1,25):
        color = ''.join('%02x'%round(a+(b-a)*i/24)
                        for a,b in ((124,204),(186,238),(12,57)))
        shell.data.materials.append(finish(f'Grinch / cheek {i:02}',color,0,.69))
    p['cheek_shades'] = list(shell.data.materials)[3:]
    for j,poly in enumerate(shell.data.polygons[:-2]):
        i,k = divmod(j,len(rows[0]))
        a = 1.58*(1-2*(i+.5)/n)
        _,_,u = mouth(a)
        if k<4:
            poly.material_index = 1 if u<.982 or k<3 else 2
        else:
            f = max(0,cos(a))**1.32
            crease = exp(-((u-1.01)/.115)**2-((k-6)/6)**2)
            shade = f*(1-crease*.86)
            poly.material_index = 3+round(23*shade)

    # A warm sliver of lip tucks into the green at the corners.
    edge = finish('Grinch / lip','955337',0,.72)
    path = []
    for i in range(81):
        a = -.683+1.517*i/80
        r,z,_ = mouth(a)
        path.append(((r+.0006)*sin(a),-(r+.0006)*cos(a),z+.0036))
    w.cord('smile edge',path,lambda t:.00035+.0031*sin(pi*t)**.88,edge,8)
    muzzle_fur(w,p['cheek_shades'],rows)


def muzzle_fur(w,shades,rows):
    # Sample the same curved surface as the lip. The first coordinate is
    # distance around the face in mm, the second runs from grin to eyes.
    def point(q,v,lift):
        a = q/290
        i = (1-a/1.58)*(len(rows)-1)/2
        j = 4+14*min(.96,max(.04,v))
        k,h = int(i),int(j)
        def sample(row):
            return Vector(row[h]).lerp(Vector(row[h+1]),j-h)
        pos = sample(rows[k]).lerp(sample(rows[k+1]),i-k)
        # Sink the outermost fibres into the folds below the eyes.
        if lift>0:
            outer = smooth((abs(q)-118)/43)
            lift *= 1-.96*outer*smooth((v-.52)/.22)
            nose = 1-smooth((abs(q)-21)/10)
            lift *= 1-.98*nose*smooth((pos.z-.710)/.010)
        return pos+Vector((sin(a),-cos(a),0))*lift

    # The root of each strand sits under the shell. A shallow arch
    # lifts the middle from the coat, then tapers to a soft point.
    def strand(start,end,bend,height,width,lift,shade):
        q,v = end
        dx = q-start[0]
        dz = (v-start[1])*height
        length = (dx*dx+dz*dz)**.5
        across,up = -dz/length,dx/length
        vertices,faces = [point(*start,-.0016)],[]
        for k,(t,scale,depth) in enumerate(((.26,.84,.32),(.56,1,.77),(.8,.48,1))):
            curl = bend*sin(pi*t)
            for x in (-1,-.52,0,.52,1):
                shift = width*scale*x+curl
                d = (depth*lift+.5)*(1-x*x)-.5
                vertices.append(point(q-dx*(1-t)+across*shift,
                                      v+(up*shift-dz*(1-t))/height,d*.001))
            if k:
                for j in range(5*k-4,5*k):
                    faces.append((j,j+5,j+6,j+1))
        faces.extend((0,j,j+1) for j in range(1,5))
        vertices.append(point(q,v,lift*.00106))
        faces.extend((j,16,j+1) for j in range(11,15))
        w.mesh('muzzle down',vertices,faces,shades[shade],True)

    # Feather the short nap out from the bridge, turning upwards at
    # the dimples. Stagger adjacent tips clear of the warm lip line.
    for i in range(50):
        q = (i-24.5)*9.15
        height = 1000*(point(q,1,0).z-point(q,0,0).z)
        count = max(2,round((height-15)/11.8))
        for j in range(count):
            phase = i*2.4+j*4.61
            end = q+3.8*sin(phase)
            spread = smooth((abs(end)-15)/155)
            margin = (8+5*spread)/height
            v = margin+(.79+.04*cos(end/35)-margin)*(j+.48+.34*sin(phase*1.48))/count
            if abs(end)<29 and point(end,v,0).z>.716:
                continue
            centre = end-20*(1-v)
            dx = centre/(centre**2+66**2)**.5
            reach = .92+.21*sin(phase*1.64)
            sweep = (39*dx+6*cos(phase))*reach
            fall = (.235+.05*cos(phase*1.9)-.155*spread)*reach
            start = min(.81,v+fall)
            if abs(end-sweep)<28:
                start = min(.715,start)
            if start<v+.025 and abs(sweep)<12:
                continue
            width = 4.85+1.2*sin(phase*2.11)
            lift = 2.45+.84*cos(phase*2.72)+.65*spread
            tone = round(20.5+2.2*sin(phase*1.14)-6*spread)
            strand((end-sweep,start),(end,v),3.5*cos(phase),height,width,lift,tone)

    # Fine curls bridge the edges of the nose to the longer cheek fur.
    for side in (-1,1):
        for i,(x,v,u,t) in enumerate([
                (31,.95,48,.86),(29,.92,58,.82),(27,.86,64,.75),
                (24,.82,49,.75),(22,.78,56,.66),(16,.74,41,.65),
                ( 9,.72,24,.62),(36,.92,74,.80),(48,.91,85,.74)]):
            height = 1000*(point(side*u,1,0).z-point(side*u,0,0).z)
            strand((side*x,v),(side*u,t),side*(1.8+sin(i+side)),
                   height,3.9+.9*sin(i),2.5+.65*cos(2*i),16+i%6)
        for i in range(10):
            q = side*(69+9*i)
            v = .785+.055*sin(2.4*i+side)
            height = 1000*(point(q,1,0).z-point(q,0,0).z)
            strand((q-side*(30+4*sin(i)),.87),(q,v),1.7*side,height,
                   3.8+.8*sin(i+side),2.1+.5*sin(i*3.4),18+i%4)


def cheek_folds(w,p):
    # Return the dimples to the underside of the moving lid. Keep the
    # lower jaw clear so the original enamel shows right up to its rim.
    def section(a):
        r,z,_ = mouth(a)
        t = smooth((z-.656)/.017)
        outer = .249+(r-.25)*t
        h = .6655
        height = max(.005,z-.002-h)
        out = [(.228,h+.004),(.245,h+.0005),
               (outer-.007*t,h+.001),(outer-.003*t,h+min(.003,height*.35)),
               (outer,h+.52*height),(outer,h+height-.002),
               (outer-.002,h+height),(.238,h+.014)]
        return [(d*sin(a),-d*cos(a),v) for d,v in out]
    for side,start in [(-1,.43),(1,.54)]:
        angles = [side*(start+(1.38-start)*i/64) for i in range(65)]
        rows = [section(a) for a in sorted(angles,reverse=True)]
        fold = w.rings('smile corner',rows,p['lime'])
        fold.data.materials.append(p['ink'])
        fold.data.materials.append(p['leaf'])
        for i,poly in enumerate(fold.data.polygons[:-2]):
            if i%8<2:
                poly.material_index = 1
            elif i%8==2:
                poly.material_index = 2


def cheek_locks(w,p,side,guides):
    # Cubic guides in millimetres, from the embedded root to the swept tip.
    # Give each lock a finer companion which peels away near its end.
    shades = p['cheek_shades']
    for i,(a,b,c,d,width,tint) in enumerate(guides):
        phase = 2.43*i+.6*side
        for fine in (False,True):
            path = []
            reach = .91+.106*sin(phase*1.42) if fine else 1
            for j in range(7):
                t = j/6*reach
                u = 1-t
                x,y,z = (u**3*start+3*u*u*t*mid+3*u*t*t*bend+t**3*end
                         for start,mid,bend,end in zip(a,b,c,d))
                # Stagger the outline between cheeks. The finer strands
                # catch the light along the exposed side of the curve.
                x += 3*sin(phase)*t*t
                z += (2*sin(1.7*phase)+1.5*side)*t*t
                z += (1.2+2.0*sin(phase*1.22))*min(width/10,1)*sin(tau*t)
                if fine:
                    x += (3*sin(phase+.8)+1)*t
                    y -= width*.94*sin(.84*pi*t)
                    z += width*(.61 if i%3 else -.65)*t+4*sin(phase)*sin(pi*t)
                path.append((side*x*.001,y*.001,z*.001))
            r = width*(.00037 if fine else .001)
            depth = r*(.8 if fine else 1.18)
            blade(w,'cheek wisp' if fine else 'cheek tuft',path,
                  [(0,r*.42,depth*.38),(.29,r,depth),(.54,r*.87,depth*.79),
                   (.8,r*.49,depth*.42),(1,.00032,.00028)],
                  shades[tint+5 if fine else tint],(0,0,1),5 if fine else 7)


def cheek(w,p,s):
    # Bury the outer fan behind the cheekbone. Turn the ends up by the
    # eyes and curl them down towards the brass mount at the bottom.
    cheek_locks(w,p,s,[
        ((204,-132,777),(240,-120,787),(276, -99,844),(301,-73,841),10,7),
        ((214,-143,771),(251,-142,808),(296,-100,839),(318,-69,825),13,4),
        ((221,-121,781),(264,-111,817),(278, -35,799),(310, -5,831),12,9),
        ((210,-140,770),(267,-161,799),(298,-114,824),(316,-74,812),11,9),
        ((220,-136,762),(262,-133,785),(310, -72,802),(335,-30,818),14,5),
        ((227,-105,763),(260, -93,790),(296, -46,812),(312,  5,790),12,3),
        ((218,-160,759),(273,-168,800),(313,-102,805),(337,-65,777),12,8),
        ((232,-108,754),(282,-110,783),(311, -39,794),(328, -9,758),13,5),
        ((214,-145,744),(281,-146,777),(302,-104,777),(332,-58,755),11,3),
        ((229,-124,735),(263,-131,762),(296,-114,771),(314,-80,744),10,9),
        ((232,-124,733),(270,-116,757),(299, -76,761),(299,-37,741), 8,4)])

    # Shallow wisps cross the cheekbone into the back-swept fan.
    # The smile rises higher on the right.
    dz = 17 if s>0 else 0
    cheek_locks(w,p,s,[
        ((220,-164,757),(246,-214,781),(265,-165,797),(295,-127,812), 9,10),
        ((206,-187,734),(242,-237,758),(270,-179,794),(304,-116,784),10, 5),
        ((213,-194,719+dz),(241,-232,746+dz),(264,-192,762+dz),(290,-131,743+dz),9,10),
        ((201,-205,707+dz),(227,-238,724+dz),(256,-209,740+dz),(286,-143,718+dz),8, 7),
        ((190,-214,707+dz),(215,-234,716+dz),(254,-187,728+dz),(267,-137,708+dz),7, 5),
        ((209,-192,707+dz),(230,-215,714+dz),(243,-169,701+dz),(254,-138,692+dz),6,10),
        ((179,-214,678+dz),(203,-223,688+dz),(228,-196,686+dz),(245,-166,674+dz),6, 8),
        ((198,-197,677+dz),(225,-192,677+dz),(247,-149,681+dz),(267,-109,677+dz),5, 4)])
    cheek_stud(w,p,s,Vector((s*.263,-.054,.723)))


def cheek_stud(w,p,s,c):
    axis = Vector((s*.985,-.173,0)).normalized()
    u = Vector((.173,.985*s,0)).normalized()
    v = Vector((0,0,1))
    for key,offset,r in [('ink',.01,.024),('gilt',.015,.019),('steel',.018,.015)]:
        rings = [[c+axis*(offset+d)+radius*(u*cos(j*tau/16)+v*sin(j*tau/16))
                  for j in range(16)] for d,radius in [(-.008,r),(.001,r),(.004,r*.82)]]
        w.rings('cheek stud',rings,p[key])
    w.cord('screw slot',[c+axis*.022+(u+v*.6)*d for d in (-.008,.008)],.0024,p['ink'],6)


def brow(w,p,s):
    # One brow lies low over the eye. Its partner climbs steeply away
    # from the original hinge at the bridge and fans out at the temple.
    high = s>0
    pivot = (.01,-.261,.828)
    low_arch = [(8,263,824),(46,270,829),(89,268,850),(133,253,869),
                (177,222,877),(213,181,873),(243,129,870)]
    high_arch = [(10,261,828),(48,265,838),(88,254,871),(129,230,915),
                 (163,199,956),(194,161,993),(228,119,986)]
    arch = rounded(high_arch if high else low_arch)
    curve = [(i/(len(arch)-1),*point) for i,point in enumerate(arch)]
    before = set(bpy.context.scene.objects)
    shades = [p['brow'],p['pine'],p['moss'],p['fern'],p['olive'],p['leaf']]

    def position(t,out=0,rise=0):
        x,d,z = lerp_rows(curve,t)
        return (s*(x+out*t*.8)*.001,-(d+out*(1-.45*t))*.001,(z+rise)*.001)

    # Bury a slim, dark underlayer in the crown. Keep its lower edge
    # smooth so that the pupils remain visible during the eyebrow lift.
    base = [position(.91*i/18,-6) for i in range(19)]
    blade(w,'brow root',base,[(0,.004,.007),(.2,.012,.016),(.52,.016,.022),
          (.73,.016,.019),(.89,.009,.010),(1,.0006,.0004)],p['brow'],(0,0,1),9)

    # Each guide sets the start and end along the arch, root, bend and
    # tip heights, half-width in millimetres, and shade. The fine hairs
    # split from the darker tufts at slightly different angles.
    locks = [
        (.00,.26,  0, -9, -5, 5,0), (.02,.35,  1,  9, 17, 6,2),
        (.06,.41,  0, -5,  6, 8,1), (.12,.49, -3,-12,-12, 6,0),
        (.14,.48,  3, 16, 22, 7,2), (.19,.55,  0,  3, 17, 8,1),
        (.24,.61, -3, -6, -9, 7,0), (.28,.66,  5, 21, 29, 7,3),
        (.32,.72, -4,-11,-15, 7,1), (.36,.76,  0,  1, 11, 8,2),
        (.41,.80,  5, 22, 27, 7,2), (.46,.86, -2, -9, -6, 8,1),
        (.53,.89,  0, 13, 10, 8,2), (.54,.94, -4,-15,-25, 6,0)]
    if high:
        locks += [
            (.59,.84,  4, 26, 43, 7,3), (.61,.97,  3, 39, 22, 8,4),
            (.66,.96, -3,-20,-17, 7,2), (.71,.96,  0, 19,  3, 8,3),
            (.73,.90,  6, 36, 44, 5,4), (.77,1.,   4, 30, 15, 5,3)]
    else:
        locks += [
            (.58,.79,  5, 23, 34, 6,2), (.62,.92, -3,-17,-18, 7,1),
            (.64,.91,  3, 18, 24, 7,3), (.68,1.,   0,  6, -4, 8,2),
            (.72,.97,  5, 17,  9, 5,3)]
    # Loose hairs at the bridge and the upper edge soften the outline
    # where the brow meets the lime fringe.
    locks += [
        (.01,.21,  2, 14, 24, 4,1), (.09,.31,  6, 18, 22, 5,2),
        (.17,.38,  5, 24, 15, 4,3), (.39,.59,  5, 21, 31, 5,2),
        (.51,.74,  3, 17, 32, 4,3)]
    if high:
        locks += [(.65,.98, -4,  4, -8, 7,2), (.74,.92,  0, 11,  5, 6,3),
                  (.50,.76,  5, 28, 40, 4,3)]
    for i,(start,stop,root,bend,tip,width,tint) in enumerate(locks):
        phase = 2.39*i+.6*s
        for fine in (False,True):
            path = []
            for j in range(7):
                t = j/6
                a = start+(stop-start)*t
                z = (1-t)**2*root+2*t*(1-t)*bend+t*t*tip
                z += 3.5*sin(phase)*sin(tau*t)
                out = 1+(13+4*sin(phase))*sin(.76*pi*t)+8*sin(phase*1.3)*t**3
                if width<=5:
                    out += (6+3*sin(phase))*sin(pi*t)
                if fine:
                    out += width*.90*sin(.67*pi*t)+4*t**3
                    z += (6 if i%3 else -5)*t+5*sin(phase)*t*t
                    a += .045*sin(1.7*phase)*t*t
                path.append(position(a,out,z))
            b = width*(.00037 if fine else .001)
            mat = shades[tint+1 if fine else tint]
            blade(w,'brow wisp' if fine else 'brow lock',path,
                  [(0,.45*b,.38*b),(.32,b,.95*b),(.61,b*.8,b*.75),
                   (.83,.46*b,.38*b),(1,.00032,.00025)],mat,(0,0,1),5 if fine else 7)

    if high:
        moving_detail(set(bpy.context.scene.objects)-before,'Brow',
                      w.local(pivot),'Arch',motionAxis=(0,1,0))


def cowlick(w,p):
    before = set(bpy.context.scene.objects)
    root = (-.006,-.003,1.053)
    for i,(pts,r,key) in enumerate((
        ([(-.015,1.11883),(-.084,1.17013),(-.095,1.21545),(-.063,1.26846),(-.09,1.29838)],.022,'lime'),
        ([(-.002,1.13593),(-.041,1.18809),(-.02,1.22656),(.073,1.2411),(.098,1.2847)],.019,'pear'),
        ([(-.042,1.11541),(-.118,1.14363),(-.135,1.18809),(-.124,1.22058)],.013,'leaf'),
        ([(.002,1.12054),(.05,1.1556),(.09,1.16843),(.126,1.14363)],.015,'pear'),
        ([(-.017,1.13422),(.02,1.17355),(.031,1.21032)],.011,'lime'),
        ([(.013,1.10601),(.05,1.11969),(.081,1.10515)],.009,'leaf'))):
        # The fine tips fork off along each moving curl, sharing its
        # root and hinge so the whole crest sways together.
        guide = rounded([root]+[(x,.022*sin(j*.9+x*32),z) for j,(x,z) in enumerate(pts)])
        blade(w,'spring curl',guide,
              [(0,r,.86*r),(.27,r*.81,r*.56),(.72,r*.41,r*.37),(1,.001,.001)],
              p[key],(1,0,0),8)
        for side in (-1,1):
            path = []
            phase = 1.7*i+.9*side
            for j in range(16):
                t = j/15
                q = (.04+t*(.76+.13*sin(phase)))*(len(guide)-1)
                k = int(q)
                point = Vector(guide[k]).lerp(Vector(guide[k+1]),q-k)
                tangent = Vector(guide[min(k+2,len(guide)-1)])-Vector(guide[max(0,k-1)])
                across = Vector((tangent.z,0,-tangent.x)).normalized()
                point += across*side*r*(.51*sin(.9*pi*t)+(.35+.22*sin(phase))*t*t)
                point.y += r*(.65*cos(phase)-.25)*sin(pi*t)+.016*t**2*sin(phase*1.5)
                point.z += .007*t**3*cos(1.42*phase)
                path.append(point)
            b = r*(.36+.075*cos(phase))
            blade(w,'crest wisp',path,[(0,.002,.002),(.25,b,b*.72),
                  (.64,b*.62,b*.54),(.82,b*.36,b*.3),(1,.00034,.0003)],
                  p['cheek_shades'][6+(3*i+side)%9],(0,1,0),5)

    # Let short flyaways lift off the crown and gather into the tall curls.
    for j in range(11):
        a = tau*j/11
        path = []
        for k in range(7):
            t = k/6
            angle = a+.47*t+.22*sin(3*a)*sin(pi*t)
            radius = .010+.016*sin(pi*t)+(.026+.020*cos(4*a))*t**3
            path.append((radius*sin(angle)-.011*t,-radius*cos(angle),
                         1.053+(.067+.027*sin(3*a))*t+.018*sin(pi*t)))
        b = .006+.001*sin(4*a)
        blade(w,'crest down',path,[(0,b*.52,b*.42),(.35,b,b*.84),
              (.64,b*.72,b*.53),(1,.00035,.0003)],
              p['cheek_shades'][4+j%9],(cos(a),sin(a),0),6)
    moving_detail(set(bpy.context.scene.objects)-before,'Plume',w.local(root),'Cowlick',motionAxis=(0,1,0))


def fur_arc(w,mat,side,profile,width):
    # Comb the fur around the shell. Angles start at the front of the jaw.
    path = [(side*r*sin(a),-r*cos(a),z) for a,r,z in rounded(profile,1)]
    blade(w,'swept fur',path,[(0,.003,.003),(.33,width,.009),
          (.58,width*.93,.008),(.84,width*.45,.004),(1,.0006,.0005)],mat,(0,0,1),9)


def cheek_blend(w,p):
    # Follow the dimples into the cheek, above the opening seam.
    for side in (-1,1):
        lift = .014 if side>0 else 0
        fur_arc(w,p['lime'],side,[(.68,.275,.678+lift),
                (.77,.285,.681+lift),(.89,.286,.68+lift*.75),
                (1.01,.285,.677+lift*.4),(1.115,.286,.672)],.008)
        fur_arc(w,p['pear'],side,[(.94,.293,.728+lift),(1.05,.301,.724+lift*.7),
                (1.15,.294,.727+lift*.35),(1.22,.29,.735),(1.32,.299,.749),
                (1.41,.316,.749)],.011)


def jaw_blend(w,p):
    # Curve back towards the studs, staying near the lip of the shell
    # to keep a band of metal between the fur and the lower cheek pads.
    for side in (-1,1):
        fur_arc(w,p['lime'],side,[(.59,.268,.641),(.75,.271,.647),
                (.9,.267,.65),(1.04,.265,.651),(1.17,.265,.645),
                (1.25,.27,.632),(1.31,.275,.623)],.011)
        fur_arc(w,p['pear'],side,[(.73,.269,.645),(.86,.273,.642),
                (.98,.275,.641),(1.1,.274,.635),(1.2,.278,.634)],.007)
        fur_arc(w,p['lime'],side,[(1.04,.261,.644),(1.125,.268,.642),
                (1.215,.274,.637),(1.29,.277,.636),(1.4,.29,.644)],.008)
        offset = .032*side
        fur_arc(w,p['pear'],side,[(.36+offset,.278,.605),(.48+offset,.283,.615),
                (.59+offset,.281,.627),(.7+offset,.281,.637),
                (.81+offset,.284,.637)],.008)


def smile_fur(w,p):
    # The dimples are above the hinge. Lift these locks with the smile.
    # Their tapered inner ends sit in front of the fixed jaw at rest.
    for start,corner in [(-.451,-.683),(.554,.834)]:
        path = []
        for i in range(21):
            t = i/20
            a = start+(corner-start)*t
            r,z,_ = mouth(a)
            # Ease the taper into the centre of the smile cord's end cap.
            dr,dz = lerp_rows([(0,-.003,-.008),(.25,-.002,-.010),(.50,-.001,-.011),
                               (.70,.001,-.012),(.84,.002,-.008),(.95,.001,-.001),
                               (1,.0006,.0036)],t)
            path.append(((r+dr)*sin(a),-(r+dr)*cos(a),z+dz))
        blade(w,'dimple sweep',path,[(0,.0006,.0004),(.28,.006,.0035),(.64,.009,.006),
              (.82,.008,.005),(.95,.003,.002),(1,.0005,.0004)],p['lime'],(0,0,1),10)

    for path in [
        [(-.15,-.233,.671),(-.162,-.236,.671),(-.179,-.227,.681),
         (-.201,-.212,.684),(-.225,-.189,.675)],
        [(.17,-.218,.671),(.183,-.22,.675),(.2,-.209,.69),
         (.218,-.192,.703),(.241,-.165,.694)]]:
        blade(w,'dimple curl',rounded(path,1),[(0,.004,.003),(.4,.009,.008),
              (.7,.006,.005),(1,.0005,.0004)],p['pear'],(0,0,1),9)


def jaw_flicks(w,p):
    # Continue the chin fur beneath each dimple, leaving a silver band
    # below the locks and a clear gap at the moving seam.
    for path,key,width in [
        ([(-.106,-.247,.624),(-.127,-.242,.639),(-.15,-.231,.65),
          (-.173,-.216,.653),(-.195,-.196,.65)],'lime',.009),
        ([(.135,-.234,.625),(.153,-.227,.64),(.175,-.214,.65),
          (.198,-.194,.652),(.216,-.174,.655)],'lime',.009),
        ([(-.099,-.25,.619),(-.119,-.249,.626),(-.138,-.241,.636),
          (-.157,-.23,.64),(-.177,-.215,.635)],'pear',.006),
        ([(.116,-.247,.614),(.14,-.238,.628),(.16,-.226,.636),
          (.184,-.208,.64),(.202,-.193,.637)],'pear',.006)]:
        blade(w,'jaw flick',rounded(path,1),[(0,.004,.003),(.4,width,.006),
              (.68,width*.8,.005),(1,.0005,.0004)],p[key],(0,0,1),9)


def chin_tuft(w,p):
    # Keep the roots in the metal shell. Track the two halves of the grin
    # separately and ease the tips away from the hinge as the lip turns up.
    profile = [(0,.245,.016),(.18,.262,.004),(.40,.267,-.003),
               (.66,.271,-.005),(.88,.274,-.005),(1,.277,-.011)]
    for start,end in [(-.04,-.507),(.14,.603)]:
        path = []
        for i in range(21):
            t = i/20
            a = start+(end-start)*t
            r,z,_ = mouth(a)
            x = r*sin(a)
            radius,dz = lerp_rows(profile,t)
            path.append((x,-(radius*radius-x*x)**.5,z+dz))
        blade(w,'chin sweep',path,[(0,.006,.004),(.20,.013,.008),(.62,.011,.007),
              (.85,.007,.004),(1,.0005,.0004)],p['lime'],(0,0,1),10)

    # Alternate long tapered locks with shorter flicks. The tips on the
    # raised side of the smile reach a little further around the shell.
    for path,key,width in [
        ([(-.004,-.243,.611),(-.016,-.261,.596),(-.038,-.271,.587),
          (-.064,-.273,.591),(-.094,-.267,.603),(-.115,-.257,.623)],'pear',.012),
        ([(.038,-.241,.61),(.049,-.257,.596),(.067,-.267,.588),
          (.093,-.266,.592),(.121,-.258,.606),(.138,-.246,.626)],'pear',.012),
        ([(-.062,-.254,.61),(-.085,-.261,.609),(-.111,-.257,.623),
          (-.13,-.248,.633),(-.151,-.235,.633)],'pear',.007),
        ([(.086,-.245,.61),(.111,-.251,.608),(.136,-.247,.621),
          (.155,-.233,.633),(.17,-.222,.637)],'pear',.007),
        ([(-.024,-.267,.586),(-.045,-.276,.581),(-.066,-.273,.581),
          (-.083,-.27,.589),(-.101,-.265,.59)],'lime',.007),
        ([(.048,-.26,.59),(.071,-.27,.582),(.09,-.268,.583),
          (.108,-.26,.588),(.118,-.257,.597)],'lime',.008),
        ([(-.058,-.266,.598),(-.077,-.269,.599),(-.099,-.264,.608),
          (-.118,-.256,.616),(-.133,-.246,.617)],'lime',.005),
        ([(.092,-.256,.597),(.111,-.258,.602),(.125,-.252,.611),
          (.138,-.246,.614),(.152,-.236,.615)],'lime',.005)]:
        blade(w,'chin wisp',rounded(path,1),[(0,width*.48,.003),(.38,width,width*.7),
              (.62,width*.85,width*.53),(.84,width*.38,.0025),(1,.0005,.0004)],
              p[key],(0,0,1),9)

    chin_fringe(w,p)


def chin_fringe(w,p):
    # Comb across the curved jaw in millimetres. Each guide sets the root,
    # the middle of the curl, the tip, and the width and tint of the lock.
    guides = [
        (-166,646,-204,632,-250,635, 7, 7),
        (-142,640,-175,630,-217,623, 8,12),
        (-120,624,-150,618,-185,618, 8, 5),
        (-100,615,-135,601,-171,611,10,11),
        ( -84,609,-104,594,-148,594,10, 7),
        ( -64,600, -88,581,-126,592,11,14),
        ( -53,596, -72,578,-100,574, 9, 6),
        ( -35,597, -49,570, -84,577,12,10),
        ( -24,593, -34,575, -66,564,10, 4),
        ( -10,595, -20,569, -47,568,11,13),
        (   1,596,  -1,571, -25,563,10, 8),
        (  14,593,  16,570,   0,561,11,12),
        (  24,594,  23,571,  39,568,10, 6),
        (  34,594,  41,568,  64,564,11,11),
        (  46,593,  56,572,  83,575,10, 5),
        (  56,595,  78,572, 104,571,11,14),
        (  71,596,  90,582, 125,582, 9, 7),
        (  86,600, 112,582, 147,597,10,12),
        ( 103,606, 128,596, 166,599,11, 5),
        ( 120,616, 155,602, 189,619,10,11),
        ( 137,625, 170,618, 208,618, 9, 6),
        ( 159,637, 196,626, 230,635, 8,12),
        ( 185,646, 222,630, 262,629, 7, 8)]

    # Bridge the two sweeps behind the fringe when the mouth opens.
    undercoat = [(-.053,-.24,.611),(-.028,-.257,.61),(.011,-.261,.604),
                 (.048,-.256,.607),(.075,-.24,.611)]
    blade(w,'chin undercoat',rounded(undercoat,1),[(0,.003,.003),(.3,.011,.009),
          (.5,.016,.011),(.74,.012,.009),(1,.003,.002)],p['lime'],(0,0,1),10)

    shades = p['cheek_shades']
    for i,(x,z,m,h,u,v,b,tint) in enumerate(guides):
        # Sink the roots into the existing coat, lift the middles out and
        # let the wispy tips turn back. Vary the loft along the grin.
        side = 1 if u>20 else -1
        outer = smooth((abs(u)-95)/115)
        z += 8*(1-smooth(abs(x-12)/70))
        radius = 286+3*sin(2.4*i)-8*outer
        # A few short flyaways split off on the opposite edge.
        for strand in range(3 if i in (1,4,6,8,10,13,16,17,20) else 2):
            fine = strand!=0
            offset = (1 if i%3 else -1)*b*.51 if fine else 0
            width = b*(.31+.06*sin(1.5*i) if fine else .94)
            if strand==2:
                width = b*.23
                offset *= -1.45
            path = []
            for j in range(8):
                t = j/7*(.81 if strand==2 else 1)
                s = 1-t
                q = s*s*x + 2*t*s*m + t*t*u
                y = s*s*z + 2*t*s*h + t*t*v
                # Roll some tips upward, others outward. The finer fibres
                # peel off at different heights along their parent locks.
                y += (1.3+sin(2*i))*sin(tau*t)
                q += side*2.4*sin(i*2.8)*sin(pi*t)
                if fine:
                    q += side*(offset*t+7*sin(i*3.4)*t*t)
                    y += offset*t + 4*sin(pi*t)*sin(i*1.8)
                y += 3*t*smooth((abs(u)-58)/84)
                angle = q/280
                r = radius-23*s**3+(3*sin(i*1.3)-2)*t*t
                if fine:
                    r += b*(.58+.12*sin(pi*t+i))
                    if strand==2:
                        r += 3*t
                path.append((r*sin(angle)*.001,-r*cos(angle)*.001,y*.001))
            a = width*.001
            mat = shades[tint+(-2,4,6)[strand]]
            blade(w,'chin fringe',path,[(0,.4*a,.26*a),(.3,a,.69*a),(.56,.86*a,.58*a),
                  (.8,.38*a,.29*a),(1,.00032,.00025)],mat,
                  (1,0,-side*min(2.5,.1+abs(u-12)/60)),6 if fine else 8)


def jaw_side(w,p,s):
    # Two tapered cheek mounts hug the lower shell. Each stops before
    # the health display, with a gap of bare metal before the chin tuft.
    def shell(a,r,z):
        return (s*r*sin(a),-r*cos(a),z)

    arc = [(.715,.562,.001),(.90,.57,.006),(1.08,.585,.015),
           (1.24,.596,.024),(1.4,.605,.033),(1.57,.605,.031),
           (1.72,.605,.023),(1.96,.592,.001)]
    def panel(a,h,d):
        z,width = lerp_rows(arc,a)
        scale = min(1,width/.011)
        return [shell(a,.252+depth*scale,z+up*width*h)
                for depth,up in [(-.009,-1),(d-.005,-1),(d,-.76),(d+.002,0),
                                 (d,.76),(d-.005,1),(-.009,1)]]
    angles = [arc[0][0]+(arc[-1][0]-arc[0][0])*i/40 for i in range(41)]
    if s>0:
        angles.reverse()
    for key,h,d in [('pine',1.08,.013),('lime',.95,.019)]:
        w.rings('swept jaw pad',[panel(a,h,d) for a in angles],p[key])

    # The locks comb back around the lower stud and fan out below
    # the upper cheek fur. Keep them short of the top of the metal rim.
    for path,key,width in [
        ([(.166,-.196,.563),(.20,-.174,.567),(.23,-.147,.579),
          (.249,-.112,.589),(.251,-.073,.59)],'pear',.008),
        ([(.221,-.123,.58),(.246,-.09,.582),(.268,-.048,.578),
          (.283,-.014,.572),(.298,.043,.559)],'leaf',.01),
        ([(.218,-.14,.594),(.248,-.095,.621),(.268,-.052,.633),
          (.29,-.018,.634),(.309,.035,.641)],'pear',.011)]:
        pts = rounded([(s*x,y,z) for x,y,z in path],1)
        blade(w,'jaw lock',pts,[(0,.001,.001),(.4,width,.012),
              (.65,width*.83,.009),(1,.0007,.0006)],p[key],(0,0,1),8)

    # Split the ends around the jaw stud. Follow the upper rim back to
    # the chin fringe, keeping the open crescent of silver below it.
    cheek_locks(w,p,s,[
        ((252,-24,607),(278,-19,627),(300, 19,629),(318,55,632), 9, 6),
        ((255,-33,614),(284,-15,616),(309, 17,630),(332,54,616),10,10),
        ((254,-22,599),(282, -5,612),(300, 45,605),(311,83,620),10, 4),
        ((263,-30,600),(284,-15,611),(310, 38,613),(328,67,596),10, 7),
        ((251,-38,591),(284,-23,594),(301, 12,605),(324,49,583),10, 3),
        ((255,-22,591),(274,  6,586),(308, 54,600),(319,88,578), 9, 8),
        ((249,-44,586),(286,-13,579),(300, 43,576),(311,63,578), 8, 5),
        ((238,-84,615),(257,-83,642),(276,-34,641),(309, 8,647), 6, 9),
        ((217,-136,641),(243,-126,654),(268,-84,641),(293,-44,639),6, 5),
        ((196,-181,641),(233,-163,648),(251,-125,635),(276,-97,641),7,10),
        ((177,-206,643),(213,-186,654),(233,-152,631),(259,-122,634),6, 5),
        ((155,-230,642),(191,-215,640),(209,-185,637),(238,-156,635),6, 8),
        ((149,-225,641),(178,-222,649),(203,-207,657),(226,-181,644),6, 4)])
    # Short curls follow the edges of the cheek pad in front of the stud.
    cheek_locks(w,p,s,[
        ((259,-59,594),(251,-119,576),(218,-174,570),(192,-186,571),5, 7),
        ((263,-55,600),(257,-125,579),(231,-148,592),(212,-172,578),6,10),
        ((256,-75,609),(262,-115,597),(232,-139,602),(223,-161,589),5, 5)])
    cheek_stud(w,p,s,Vector((s*.263,-.054,.605)))


def collar(w,p):
    # Narrow stitched scarf tucked under a knot just above the right shoulder.
    def drape(x,y,z,a):
        return x,y,z-.037*max(0,cos(a+.38))**3+.009*sin(a)
    w.lathe('velvet neckerchief',[(.492,.285,.285),(.497,.306,.306),(.514,.313,.313),
            (.542,.306,.306),(.553,.283,.283),(.546,.258,.258)],p['velvet'],drape,56)
    for r,z,rad,key in ((.306,.498,.004,'gilt'),(.312,.53,.006,'berry')):
        path = [drape(r*sin(a),-r*cos(a),z,a) for a in (i*tau/56 for i in range(57))]
        w.cord('piping',path,rad,p[key],6)

    # Loose, overlapping folds in the silk, cut to the same drape as the collar.
    for a0,a1,z0,slope,key in ((-1.95,.651,.523,.014,'berry'),
                               (.64,2.03,.522,-.013,'velvet')):
        def fold(t):
            a = a0+(a1-a0)*t
            r = .305+.007*sin(pi*t)**.7
            return drape(r*sin(a),-r*cos(a),z0+slope*(t-.5)*2-.006*sin(pi*t),a)
        w.cord('folded silk',arc_points(24,fold),lambda t:.001+.006*sin(pi*t),p[key],6)

    for j,pts in enumerate((
        [(.184,-.249,.497),(.181,-.26,.444),(.151,-.265,.414),(.132,-.281,.335)],
        [(.185,-.246,.497),(.212,-.223,.446),(.236,-.206,.422),(.255,-.19,.385)])):
        path = rounded(pts)
        band(w,'scarf end',path,(.77,.63,0),lambda t:.02+.019*t,.009,p['berry' if not j else 'velvet'])
        for k in (-6,-3):
            along = (Vector(path[k+1])-Vector(path[k-1])).normalized()
            a = Vector((.77,.63,0))
            a = (a-along*along.dot(a)).normalized()
            c = Vector(path[k])+along.cross(a)*.009
            w.cord('woven stripe',[c+u*a for u in (-.031,0,.031)],.003,p['cream'],6)
    blade(w,'knot',[(.2,-.24,.464),(.193,-.248,.479),(.185,-.251,.51),(.173,-.244,.53)],
          [(0,.032,.018),(.48,.049,.038),(1,.029,.017)],p['berry'],(.76,.65,0),14)

    # Two little veined leaves and berries pin the ends to the knot.
    def brooch(x,d,z):
        return Vector((.187+.79*x+.61*d,-.25+.61*x-.79*d,.494+z))
    for side in (-1,1):
        pts = [brooch(side*x,d,z) for x,d,z in
               ((0,.028,-.009),(.022,.043,.002),(.04,.038,.01),(.063,.023,.029))]
        blade(w,'holly pin',pts,[(0,.005,.004),(.4,.019,.008),(.75,.015,.006),(1,.001,.001)],
              p['pine'],(0,0,1),8)
        w.cord('leaf vein',[v+Vector((.004,-.005,0)) for v in pts[:3]],.002,p['pear'],5)
    for x,z in ((-.013,0),(.012,.003),(.001,-.017)):
        w.orb('berry setting',brooch(x,.043,z),(.015,)*3,p['gilt'],8)
        w.orb('winterberry',brooch(x,.05,z),(.012,)*3,p['berry'],8)


def harness(w,p):
    # Hug the metal body all the way to the mouth of the bag.
    path = rounded([(-.103,.355,.355),(-.181,.258,.444),(-.297,.132,.488),
            (-.327,-.028,.49),(-.272,-.167,.445),(-.197,-.228,.389),
            (-.122,-.274,.343),(-.044,-.295,.3),(.063,-.291,.238),
            (.165,-.248,.175),(.273,-.148,.151),(.321,-.015,.138),
            (.301,.13,.142),(.222,.232,.145),(.155,.343,.149)])
    def across(t):
        return (.52*max(0,cos((t-.46)*tau)),0,1)
    for offset,half,key in ((1,.027,'ink'),(1.02,.023,'gilt'),(1.041,.018,'leather')):
        band(w,'sack sling',[(x*offset,y*offset,z) for x,y,z in path],across,half,.007,p[key])
    for i in range(5,len(path)-4,3):
        x,y,z = path[i]
        w.orb('rivet',(1.061*x,1.061*y,z),(.0047,)*3,p['gilt'],8)

    # Space the saddle stitches by distance along the curved leather,
    # with a brass keeper on each side of the heart.
    ribbon = [Vector((x*1.041,y*1.041,z)) for x,y,z in path]
    def seam(i):
        t = i/(len(ribbon)-1)
        along = (ribbon[i+1]-ribbon[i-1]).normalized()
        a = Vector(across(t))
        up = (a-along.dot(a)*along).normalized()
        return ribbon[i]+.008*along.cross(up),up
    for i in (19,35):
        c,u = seam(i)
        w.cord('keeper',[c+x*u for x in (-.025,0,.025)],.0065,p['gilt'],8)
    for s in (-1,1):
        last = None
        skip = 0
        for i in range(14,43):
            c,u = seam(i)
            next_pt = c+s*.0125*u
            if last is not None:
                seg = next_pt-last
                while skip+.009 <= seg.length:
                    direction = seg.normalized()
                    centre = last+direction*(skip+.0045)
                    if (centre-Vector((-.064,-.32,.313))).length>.07:
                        w.cord('saddle stitch',[centre+direction*x for x in (-.0045,.0045)],.0019,p['cream'],4)
                    skip += .018
                skip = max(0,skip-seg.length)
            last = next_pt

    # The moving clasp scales from its centre, independent of the strap.
    before = set(bpy.context.scene.objects)
    x,z = -.064,.313
    for r,y,key in ((.069,-.309,'ink'),(.062,-.32,'gilt'),(.052,-.329,'berry'),(.044,-.34,'ruby')):
        heart(w,(x,y,z),r,p[key])
    w.orb('glint',(x-.018,-.353,z+.022),(.007,.004,.005),p['cream'],8)
    moving_detail(set(bpy.context.scene.objects)-before,'Heartbeat',
                  w.local((x,-.32,z)),'Heart',motionAxis=(0,1,0))


def body_fur(w,p,lower=False):
    # Independent chest and waist tufts follow the two telescoping sections.
    # z measures metres from the avatar origin. The waist pivot is 102 mm lower.
    shades = p['coat']
    def point(a,z,lift):
        # Approximate the faceted shell, with extra room on the diagonals.
        base = .291+.03*(z-.06) if lower else .279-.025*max(0,z-.35)
        r = base+.007*sin(2*a)**2-.005*abs(sin(8*a))+lift
        if not lower and lift>0:
            r += .009*smooth((.222-z)/.043)
        return (r*sin(a),-r*cos(a),z+.102 if lower else z)

    def lock(a,z,length,sweep,curve,width,loft,tone):
        start = z+length
        verts = [point(a-sweep,start,-.007)]
        faces = []
        for i,(t,wide,tuft) in enumerate(((.19,.74,.25),(.48,1,.78),(.78,.48,1))):
            angle = a-sweep*(1-t)+curve*sin(pi*t)
            for s in (-1,-.52,0,.52,1):
                x = s*width*wide
                lift = loft*tuft*(1-.84*s*s)-.0015*s*s
                verts.append(point(angle+x/.29,start-length*t+x*.29*sweep/length,lift))
            if i:
                for k in range(i*5-4,i*5):
                    faces.append((k,k+5,k+6,k+1))
        faces.extend((0,j,j+1) for j in range(1,5))
        verts.append(point(a,z,loft*.96))
        faces.extend((j,16,j+1) for j in range(11,15))
        w.mesh('belly down' if lower else 'chest locks',verts,faces,shades[tone],True)

    # A pale, soft bib below the scarf. Shorter, darker flanks recede
    # behind the strap, so the chain and clasp stay on top of the nap.
    n = 61 if lower else 59
    rows = 4 if lower else 7
    for row in range(rows):
        for col in range(n):
            phase = row*4.716+col*2.413
            a = (col-(n-1)*.5+.28*sin(phase)+.45*(row%2))*.043
            edge = smooth((abs(a)-.71)/.59)
            if col==n-1 and row%2: continue
            if lower:
                z = .030+.032*row+.01*edge+.009*sin(phase*1.16)
                hem = min(.174,.110+.063*max(0,1.30-a)**1.72)
                length = min(hem-z,.076+.023*cos(phase*.79))
                shine = .34+.24*cos(a*1.7)+.056*sin(phase)
                loft = .012+.003*sin(phase*1.88)+.004*row/3
            else:
                z = .181+row*.039+.015*edge+.012*sin(phase*1.16)
                length = min(.497-z,.095+.026*cos(phase*.79))
                shine = .26+.64*exp(-((a-.04)/.81)**2-((z-.38)/.16)**2)
                loft = .014+.003*sin(phase*1.88)+.006*shine
                # Flatten the pile along the chest sling.
                seam = .275-.17*a
                loft *= .48+.52*smooth((abs(z-seam)-.015)/.053)
                if row == 0:
                    z = .164+.013*sin(phase*1.5)+.021*edge
                    length = .126+.022*cos(phase*.79)
                    loft = .031+.004*cos(phase*1.88)-.012*edge
                    under = smooth((a-.15)/.21)
                    loft *= 1-.68*under
                    z += .037*under
                elif row == 1:
                    loft += .006
            if length<.019: continue
            spread = sin(1.8*a)
            reach = length/.085
            sweep = (.096*spread+.032*sin(phase*1.47))*reach
            curve = (.031*cos(phase*.77)-.029*spread)*reach
            width = .0118+.0036*cos(phase*2.14)
            tone = min(6,max(0,round(6*shine+1.12*cos(phase*2.73))))
            lock(a,z,length,sweep,curve,width,loft,tone)

    # Sweep the hair out from under the sack in a continuous fan. Short
    # rows on the waist clear its rounded base and the low right strap.
    for i in range(61):
        for j in range(4 if lower else 7):
            phase = 2.39*i+4.11*j
            a = (i-30+.31*sin(phase)+.46*(j%2))*.042
            edge = smooth((abs(a)-1.01)/.26)
            flow = sin(2*a)
            if lower:
                z = .024+.034*j+.008*sin(phase*1.71)+.006*edge
                top = .079+.025*smooth((abs(a)-.19)/.19)+.063*smooth((-a-.48)/.18)
                length = min(top-z,.079+.017*cos(phase*1.11))
                loft = .016+.004*sin(phase*.73)
            else:
                z = .189+j*.041+.014*cos(phase*1.61)+.018*edge
                length = min(.493-z,.101+.021*sin(phase))
                loft = .017+.005*sin(phase*.73)
                # Elongate the loose ends on the unstrapped flank; lay
                # the nap flat behind the leather and the gift sack.
                if j == 0 and a<-.58:
                    z -= .026
                    length += .026
                    loft += .013
                loft *= .46+.54*smooth((abs(a)-.31)/.23)
            if length<.018: continue
            sweep = -.078*flow+.039*sin(phase*1.54)
            bend = .032*flow+.026*cos(phase*.87)
            tone = round(3.24+1.42*sin(phase*1.31)+.65*cos(4*a))
            width = .0117+.0028*cos(phase*1.51)
            lock(pi-a,z,length,sweep,bend,width,loft,tone)


def fairy_chain(w,p):
    # Clip one end under the heart and the other to the shoulder sling.
    # Keep the hanging bulbs on the upper socket, clear of the belt.
    def cable(t):
        a = -1.07+.845*t
        r = .304+.018*cos(pi*t)**4
        z = .442-.146*t-.109*sin(pi*t)
        return Vector((r*sin(a),-r*cos(a),z))
    w.cord('fir cord',arc_points(27,cable),.0045,p['pine'],6)
    for t in (0,1):
        w.orb('string clasp',cable(t),(.010,)*3,p['gilt'],8)
    for i,t in enumerate((.149,.279,.431,.622,.816)):
        root = cable(t)
        a = -1.07+.845*t
        end = root+Vector((.013*sin(a),-.013*cos(a),-.032+.004*sin(4*i)))
        w.cord('lamp collar',[root,root.lerp(end,.58)],.008,p['gilt'],6)
        w.orb('tree light',end,(.013,.013,.018),
              p[('spark','aqua','ruby','spark','aqua')[i]],10)


def gift_belt(w,p):
    # The lower shell telescopes independently. All of the belt hardware,
    # including the parcel and sleigh bell, travels with this waist socket.
    def polar(a,r,z):
        return Vector((r*sin(a),-r*cos(a),z))
    def rim(z,rad,thick,mat):
        w.cord('belt welt',arc_points(49,lambda t:polar(tau*t,rad,z)),thick,mat,6)
    profile = [(.003,.293),(.006,.310),(.013,.315),(.063,.315),
               (.070,.310),(.071,.293),(.003,.293)]
    rows = [[polar(i*tau/48,r,z) for i in range(48)] for z,r in profile]
    w.rings('cranberry sash',rows,p['leather'],cap=False)
    for z in (.009,.067):
        rim(z,.312,.004,p['gilt'])
    for a in (-1.18,-.425,.334,1.12,1.95,2.74,3.53,4.33):
        band(w,'velvet keeper',[polar(a,r,z) for r,z in
             ((.299,.073),(.313,.073),(.319,.066),(.319,.009),(.313,.003),(.299,.003))],
             (cos(a),sin(a),0),.014,.004,p['velvet'])
        w.orb('belt stud',polar(a,.324,.051),(.0065,)*3,p['gilt'],8)
    # Rounded open buckle with an inset keeper and a brass tongue.
    finished_box(w,'reinforced end',(.13,.019,.077),(0,-.316,.038),.008,p['ink'])
    path = []
    for i,(x,z) in enumerate(((.035,.060),(-.035,.060),(-.035,.016),(.035,.016))):
        for j in range(5):
            a = (i+j/4)*pi/2
            path.append((x+.016*cos(a),-.333,z+.016*sin(a)))
    w.cord('buckle frame',path+[path[0]],.009,p['gilt'],8)
    finished_box(w,'tucked leather',(.094,.013,.042),(0,-.33,.038),.005,p['leather'])
    w.orb('buckle hole',(.017,-.337,.038),(.012,.003,.012),p['ink'],10)
    w.cord('brass tongue',[(-.053,-.34,.038),(-.038,-.344,.038),(.017,-.343,.038),(.017,-.331,.038)],.005,p['gilt'],7)
    w.orb('rivet',(-.051,-.339,.038),(.01,.006,.01),p['gilt'],8)

    # A teal parcel pulled from the sack. Build in its own tangent frame.
    before = set(bpy.context.scene.objects)
    finished_box(w,'tiny parcel',(.12,.075,.107),(0,0,0),.007,p['teal'])
    finished_box(w,'parcel lid',(.13,.083,.024),(0,0,.045),.006,p['ocean'])
    finished_box(w,'parcel silk',(.02,.087,.121),(0,0,.002),.003,p['gilt'])
    finished_box(w,'parcel ribbon',(.123,.08,.017),(0,0,-.009),.002,p['gilt'])
    for side in (-1,1):
        def loop(t):
            a = t*tau
            return (side*(1-cos(a))*.025,.005*side*sin(a),.069+.018*sin(a)+.011*(1-cos(a)))
        band(w,'bow',arc_points(13,loop),(0,1,0),.012,.0026,p['cream'])
        w.cord('streamer',[(0,0,.07),(side*.025,-.019,.062),
                           (side*.034,-.042,.057),(side*.029,-.044,.036)],.005,p['cream'],6)
    w.orb('knot',(0,0,.069),(.015,.014,.013),p['gilt'],10)
    pose = Matrix.Translation(polar(-.796,.344,.028)) @ Matrix.Rotation(-.796,4,'Z') @ Matrix.Rotation(-.125,4,'Y')
    for obj in set(bpy.context.scene.objects)-before:
        obj.data.transform(pose)

    # Small flared bell tied through the left belt loop with red velvet.
    before = set(bpy.context.scene.objects)
    band(w,'bell loop',[(0,.014,.066),(0,-.011,.057),(0,-.026,.038),(0,-.031,.01)],
         (1,0,0),.008,.004,p['berry'])
    w.orb('gold bail',(0,-.031,.011),(.012,.009,.011),p['gilt'],9)
    def shift(x,y,z,a):
        return x,y-.031,z
    w.lathe('sleigh bell',[(-.043,.037,.037),(-.038,.038,.038),(-.029,.03,.03),
            (-.018,.026,.026),(-.008,.024,.024),(.003,.019,.019),(.008,.008,.008)],
            p['gilt'],shift,16)
    w.orb('bell shadow',(0,-.031,-.043),(.034,.034,.003),p['ink'],12)
    w.orb('clapper',(0,-.031,-.047),(.013,)*3,p['gilt'],10)
    w.cord('flared rim',arc_points(21,lambda t:(.036*sin(t*tau),-.031-.036*cos(t*tau),-.041)),
           .004,p['cream'],6)
    pose = Matrix.Translation(polar(-.425,.326,-.003)) @ Matrix.Rotation(-.425,4,'Z') @ Matrix.Rotation(-.13,4,'Y')
    for obj in set(bpy.context.scene.objects)-before:
        obj.data.transform(pose)


def clip(w,p):
    # A single brass clip hooks over the lower lip on the wearer's left.
    a = .739
    def local(x,d,z):
        return ((.299+d)*sin(a)+x*cos(a),-(.299+d)*cos(a)+x*sin(a),z)
    # Tuck a striped peppermint cane into the clip on the waist socket.
    side = Vector((cos(a),sin(a),0))
    path = [local(.16*(z-.048),.03,z) for z in (-.008,.042,.092,.14)]
    path += [local(.016-.041*(1-cos(t)),.03,.14+.041*sin(t))
             for t in (pi*i/20 for i in range(1,23))]
    w.cord('peppermint',path,.013,p['cream'],12)
    w.orb('sugar tip',path[-1],(.013,)*3,p['cream'],12)
    w.orb('sugar tip',path[0],(.013,)*3,p['cream'],12)
    # Wind the red stripe along a parallel frame so it follows the hook.
    centers = [Vector(v) for v in path]
    spiral = []
    length = 0
    for i,(v,b) in enumerate(zip(centers,centers[1:])):
        tangent = (b-v).normalized()
        across = (side-side.dot(tangent)*tangent).normalized()
        normal = tangent.cross(across)
        steps = max(3,round((b-v).length/.0027))
        for k in range(steps):
            theta = tau*(length+(b-v).length*k/steps)/.037
            spiral.append(v.lerp(b,k/steps)+.011*(cos(theta)*across+sin(theta)*normal))
        length += (b-v).length
    w.cord('candy stripe',spiral,.005,p['berry'],6)
    band(w,'leather loop',[local(0,d,z) for d,z in
         ((-.023,.081),(-.022,.002),(-.009,-.008),(.041,-.004),(.05,.076),(-.015,.079))],
         side,.03,.007,p['leather'])
    for d,r,key in ((.052,.021,'gilt'),(.063,.015,'ink'),(.071,.01,'mint')):
        w.orb('snap',local(0,d,.047),(r,)*3,p[key],12)
    seam = ((-.023,.040),(-.021,.051),(.021,.051),(.023,.040))
    w.cord('stitch',[local(x,d,.015) for x,d in seam],.003,p['gilt'],6)


def limb_fur(w,p,side,arm):
    """Comb tapered locks down each limb in its own socket coordinates."""
    # The arm points out along X and the leg down along Z. Keep the rounded
    # joints, grabber tips, ankle ornaments and polished feet uncovered.
    radius, taper = (.07053,.1092) if arm else (.10552,.1603)
    batches = [([],[]) for _ in p['coat']]

    def pos(t,a,lift):
        r = radius-t*taper+lift
        out, front = r*sin(a),-r*cos(a)
        return (side*t,front,out) if arm else (side*out,front,-t)

    def tuft(start,length,a,sweep,bend,width,loft,tone,fine=False):
        verts,faces = batches[tone]
        # Blend the roots into the enamel. Broader locks have an extra
        # pair of ridges to round their highlights, wisps need only one.
        cross = (-1,0,1) if fine else (-1,-.38,.38,1)
        n = len(cross)
        start = max(.016 if arm else .002,start)
        root = len(verts)
        verts.append(pos(start,a,-.004))
        for i,(u,fan,height) in enumerate(((.23,.68,.27),(.51,1,.79),(.8,.44,1))):
            t = start+length*u
            angle = a+sweep*u+bend*sin(pi*u)
            spread = width*fan/(radius-t*taper)
            for s in cross:
                lift = height*loft*(1-.84*s*s)-.001*s*s
                verts.append(pos(t-s*.12*width,angle+s*spread,lift))
            for k in range(root+1+n*i,root+n+n*i):
                faces.append((root,k,k+1) if not i else (k-n,k,k+1,k-n+1))
        tip = len(verts)
        verts.append(pos(start+length,a+sweep,loft*(1.02+.14*sin(a*5))))
        faces.extend((k,tip,k+1) for k in range(tip-n,tip-1))

    rows = 9 if arm else 8
    for j in range(rows):
        v = j/(rows-1)
        t = .029+.287*v if arm else .009+.235*v
        count = round(tau*(radius-t*taper)/.0098)
        for i in range(count):
            phase = 2.39*i+4.14*j+side*.83
            a = tau*(i+.46*j+.3*sin(phase))/count
            outside = .5+.5*sin(a)
            # Leave the inner arm smooth where the sling passes beneath it.
            if arm and sin(a)<-.022:
                continue
            start = t+.013*sin(phase*1.78)+.008*cos(3*a+v)+.008*cos(4*a-3*v)
            length = (.086+.021*cos(phase*2.17))*(.92+.21*outside)
            limit = .386 if arm else .312
            length = min(length,limit-start+.019*sin(phase*.91)+.020*outside+.014*cos(3*a+.27*side))
            if length<.027: continue
            if arm:
                a += .091*cos(a)
            width = (.0087+.0016*cos(phase*1.75))*(1-.21*v)
            lift = (.011+.003*sin(phase*2.81))*(1-.14*v)*(.77+.48*outside)
            sweep = (.171*cos(a)+.128*sin(phase*.87)+.09*cos(8*v))*(1+.25*v)
            bend = .078*cos(phase*1.57)-.047*cos(a)
            tone = round(3.1+.7*cos(a)+.86*outside-1.18*v+1.42*sin(phase*1.26))
            tuft(start,length,a,sweep,bend,width,lift,min(6,max(0,tone)))

            # Fine raised flyaways curve away from the direction of the
            # main locks. Their staggered tips break up the silhouette.
            if cos(phase*2.87) > .09:
                offset = .006*sin(phase*2.7)
                length = min(length*(1+.21*cos(phase*2.16)),limit+.041-start-offset)
                tuft(start+offset,length,a+.041,sweep+.16*sin(phase),bend*.54,
                     width*.44,lift*1.56,min(6,max(1,tone+1)),fine=True)

    for (verts,faces),shade in zip(batches,p['coat']):
        if verts:
            if side<0:
                faces = [f[::-1] for f in faces]
            w.mesh('limb fur',verts,faces,shade,True)


def foot(w,p):
    # Thin ankle rings keep the full length and tip of each tapered leg.
    cuff(w,'velvet cuff',-.45,.041,.04,p['velvet'])
    cuff(w,'top braid',-.416,.007,.048,p['gilt'])
    cuff(w,'gilt edge',-.45,.007,.042,p['gilt'])
    w.orb('berry bezel',(0,-.048,-.428),(.018,.012,.018),p['gilt'],10)
    w.orb('berry',(0,-.055,-.428),(.013,.01,.013),p['berry'],10)
    for s in (-1,1):
        blade(w,'holly',[(0,-.047,-.425),(s*.019,-.044,-.414),(s*.033,-.036,-.396)],
              [(0,.006,.005),(.5,.012,.007),(1,.001,.001)],p['lime'],(0,0,1),8)


def stolen_sack(w):
    """A slouching sack, two parcels and a bauble, all on the upper body."""
    p = paints('Stolen presents', {
        'velvet': ('c91631',.04,.64), 'fold': ('8e0c29',.05,.62),
        'piping': ('ee3341',.05,.52), 'lining': ('580e20',.01,.74),
        'gold': ('f7b632',.64,.28), 'silk': ('ffdc76',.43,.30),
        'paper': ('057b79',.18,.38), 'berry': ('ad226e',.14,.39),
        'spruce': ('144941',.22,.38), 'glass': ('009b97',.52,.15)})
    p['warm'] = diffuser('Parcel / candlelight','ffcf54',1.1)
    p['ice'] = diffuser('Parcel / mint light','48ffe0',.97)
    p['pink'] = diffuser('Parcel / ruby light','ff546b',.84)

    # Each level carries an offset centre line, two radii and a pleat depth.
    levels = [(-.154,-.041,.524,.091,.081,.007),(-.139,-.039,.526,.204,.148,.009),
              (-.102,-.035,.526,.289,.188,.011),(-.048,-.031,.523,.346,.214,.010),
              (.038,-.021,.518,.366,.221,.007),(.103,-.009,.520,.347,.211,.010),
              (.158,.007,.529,.295,.183,.016),(.207,.030,.540,.227,.142,.021),
              (.226,.041,.543,.224,.139,.012),(.250,.042,.540,.246,.156,.010),
              (.289,.047,.535,.273,.164,.022)]
    def cloth(a, z, d=0):
        x,y,rx,ry,g = lerp_rows(levels,z)
        pleat = g*(cos(9*a)+.42*cos(15*a+6*z))
        a += .33*z
        lip = max(0,(z-.246)/.043)
        return Vector((.947*(x+(rx+d+pleat)*sin(a)),y-(ry+.76*(d+pleat))*cos(a),
                       z+lip*(.016*sin(5*a)+.013*cos(a)+.009*sin(a))))
    count = 60
    rows = [[cloth(i*tau/count,row[0]) for i in range(count)] for row in levels]
    rows.append([cloth(i*tau/count,.289,-.022) for i in range(count)])
    rows.append([cloth(i*tau/count,.240,-.021) for i in range(count)])
    bag = w.rings('gathered velvet',rows,p['velvet'])
    bag.data.materials.append(p['fold'])
    bag.data.materials.append(p['lining'])
    for i,poly in enumerate(bag.data.polygons):
        level,seg = divmod(i,count)
        if level >= 11:
            poly.material_index = 2
        elif level < 2 or cos(9*tau*(seg+.5)/count) < -.74:
            poly.material_index = 1
    for i in (-1,1):
        w.cord('panel seam',[cloth(pi+i*.99+row[0]*.55,row[0],.003) for row in levels[:9]],
               .008,p['piping'],6)
    for name,z,d,r,mat in [('rolled lip',.289,.002,.012,'piping'),('drawstring',.224,.008,.014,'gold')]:
        w.cord(name,arc_points(count+1,lambda t:cloth(t*tau,z,d)),r,p[mat],6)

    def present(center, size, angle, paper):
        # Work in box coordinates, including the loops, so the ribbon stays
        # aligned when the parcel leans out over the lip of the sack.
        before = set(bpy.context.scene.objects)
        x,y,z = size
        lid = z*.5
        finished_box(w,'wrapped present',size,(0,0,0),.010,p[paper])
        finished_box(w,'lid',(x+.011,y+.011,.037),(0,0,lid-.011),.008,p[paper])
        finished_box(w,'vertical ribbon',(.032,y+.016,z+.020),(0,0,0),.003,p['gold'])
        finished_box(w,'crossed ribbon',(x+.017,.032,z+.022),(0,0,0),.003,p['gold'])
        for s in (-1,1):
            def loop(t):
                a = tau*t
                reach = (1-cos(a))*.5
                return (s*x*.39*reach, s*.013*sin(a), lid+.026+.025*reach+.026*sin(a))
            band(w,'gold satin loop',arc_points(15,loop),(0,1,0),.017,.004,p['silk'])
            tail = [(0,.005,lid+.023),(s*.041,.045,lid+.017),
                    (s*.060,y*.5+.006,lid+.012),(s*.064,y*.5+.014,lid-.008),
                    (s*.046,y*.5+.018,lid-.043)]
            band(w,'loop tail',tail,(1,0,0),.011,.004,p['silk'])
        w.orb('ribbon knot',(0,0,lid+.029),(.025,.021,.020),p['gold'],10)
        pose = Matrix.Translation(center) @ Matrix.Rotation(angle,4,'Y') @ Matrix.Rotation(-angle*.57,4,'Z')
        for obj in set(bpy.context.scene.objects)-before:
            obj.data.transform(pose)
    present((-.056,.527,.300),(.194,.130,.201),-.242,'paper')
    present((.144,.540,.300),(.158,.126,.155),.365,'berry')

    # A loose string of fairy lights dips across the bulging front.
    def wire(t):
        return cloth(pi+(t-.5)*3.68, .102+.055*t-.198*sin(pi*t),.012)
    w.cord('festoon cable',arc_points(45,wire),.006,p['spruce'],5)
    for side in (0,1):
        pin=wire(side)
        w.orb('gilt pin',pin,(.020,.017,.020),p['gold'],10)
        w.orb('pin jewel',pin+Vector((.012 if not side else -.012,0,0)),(.012,)*3,p['spruce'],8)
    for i in range(11):
        t=(i+.55)/11
        root=wire(t)
        a=pi+(t-.5)*3.68
        tip=root+Vector((.023*sin(a),-.023*cos(a),-.038))
        w.cord('ferrule',[root,root.lerp(tip,.43)],.011,p['gold'],6)
        w.orb('bulb',tip,(.019,.016,.025),p[('warm','ice','pink')[i%3]],8)

    # Small crosses pick out the stitched stars on the velvet.
    for sign in (-1,1):
        for j in range(3):
            a = pi + sign*(.42+.169*j)
            z = .129-.096*(j%2)
            for da,dz in ((.061,0),(0,.027)):
                w.cord('star stitch',[cloth(a+t*da,z+t*dz,.004) for t in (-1,0,1)],
                       lambda t:.0015+.007*sin(pi*t),p['silk'],5)
    # Hoisted on a gold cord, the ornament swings well outside the folds.
    pivot = Vector((.048,.737,.226))
    w.cord('drawstring loop',[cloth(pi-.09,.224),(.058,.701,.224),
           pivot,(.025,.701,.224),cloth(pi+.09,.224)],.011,p['gold'],7)
    w.orb('rope knot',pivot,(.026,.021,.024),p['silk'],10)
    before=set(bpy.context.scene.objects)
    center=Vector((.048,.807,.076))
    w.cord('suspension',[pivot,(.048,.781,.187),center+Vector((0,0,.074))],.007,p['gold'],6)
    w.orb('bauble',center,(.077,.061,.075),p['glass'],18)
    w.orb('gold cap',center+Vector((0,0,.077)),(.029,.024,.019),p['gold'],10)
    for s in (-1,1):
        def wave(t):
            a=t*tau
            return center+Vector((.074*sin(a),-.059*cos(a),s*(.023+.009*cos(6*a))))
        w.cord('bauble filigree',arc_points(37,wave),.0045,p['silk'],5)
    w.orb('emerald lamp',center+Vector((0,.056,0)),(.025,.012,.025),p['ice'],10)
    moving_detail(set(bpy.context.scene.objects)-before,'BagCharm',pivot,'StolenBauble',motionAxis=(0,1,0))


def grinch():
    w = Tailor('Grinch')
    p = paints(w.name,{'lime':('89c714',0,.69),'pear':('a1d61b',0,.66),'steel':('96a3aa',.76,.34),
        'leaf':('639f0a',0,.68),'pine':('264612',.04,.55),
        'nose':('386514',.01,.61),
        'moss':('315916',0,.76),'fern':('426c1b',0,.74),'olive':('588424',0,.77),
        'brow':('133312',0,.67),'gilt':('ffb441',.67,.28),'cream':('ffebbc',.04,.51),
        'velvet':('bf1127',0,.56),'berry':('e51d32',.03,.49),
        'teal':('047b7a',.19,.36),'ocean':('12a8a1',.16,.36),
        'leather':('6d2122',.16,.42),'ink':('20242a',.23,.41)})
    p['spark'] = diffuser('Grinch / lantern','ffcc62',1.04)
    p['aqua'] = diffuser('Grinch / ice light','4effe2',.95)
    p['ruby'] = diffuser('Grinch / heart','fc1c26',.62)
    p['mint'] = diffuser('Grinch / indicator','beff4d',.81)
    p['coat'] = [finish(f'Grinch / coat {i}',col,0,.77) for i,col in enumerate(
        ('548e16','629e17','71ad17','7fb918','8cc51b','9ad220','addd2b'))]
    face(w,p)
    for s in (-1,1):
        cheek(w,p,s)
        brow(w,p,s)
    cheek_folds(w,p)
    smile_fur(w,p)
    cheek_blend(w,p)
    cowlick(w,p)
    w.socket = 'Body'
    for s in (-1,1):
        jaw_side(w,p,s)
    chin_tuft(w,p)
    jaw_flicks(w,p)
    jaw_blend(w,p)
    body_fur(w,p)
    collar(w,p)
    harness(w,p)
    fairy_chain(w,p)
    # The bag uses the upper body socket scale. The rest of the gear is cut in metres.
    pack = Atelier(w.name)
    pack.socket = 'Body'
    before = set(bpy.context.scene.objects)
    stolen_sack(pack)
    # Flatten the bag towards its contact plane. Transform the charm pivot
    # as well as its mesh so the bauble still swings from the drawstring.
    contact = Matrix.Translation((0,.345,0))
    snug = contact @ Matrix.Diagonal((.89,.63,.91,1)) @ contact.inverted()
    for part in set(bpy.context.scene.objects)-before:
        part.data.transform(snug)
        if 'motionPivot' in part:
            part['motionPivot'] = tuple(snug @ Vector(part['motionPivot']))
    w.socket = 'Waist'
    body_fur(w,p,lower=True)
    before = set(bpy.context.scene.objects)
    gift_belt(w,p)
    clip(w,p)
    # Leave a narrow band of green enamel below the belt.
    for piece in set(bpy.context.scene.objects)-before:
        piece.data.transform(Matrix.Translation((0,0,.054)))
    for side,name in ((-1,'Right'),(1,'Left')):
        w.socket = 'Leg'+name
        foot(w,p)
        limb_fur(w,p,side,arm=False)
        w.socket = 'Arm'+name
        limb_fur(w,p,side,arm=True)
