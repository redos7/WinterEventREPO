"""Expedition photographer and the mobile colour television unit."""
from math import cos, pi, sin, tau

from mens import arc_points, finish, moving_detail
from staff_operators import glowing, sling
from winter_men import disk_xz, finished_box, ring_xz


def polar(w, p):
    shearling = finish('Polar / wool', 'e7d5b9', .02, .95)
    suede = finish('Polar / suede', '673e2c', .05, .78)
    ocean = finish('Polar / coated glass', '115772', .55, .14)
    frost = glowing('Polar / lens glint', '83f7fb', .95)
    beacon = glowing('Polar / location light', 'ffb748', 1)
    w.socket = 'Body'
    # A quilted parka and crossed harness leave the focusing tube unobstructed.
    w.lathe('shearling collar', [(.417,.505,.409),(.452,.531,.432),(.49,.513,.418),
                                 (.525,.473,.379)], shearling)
    for z,rx,ry in ((.105,.481,.388),(.256,.501,.403),(.39,.516,.417)):
        w.lathe('quilt welt', [(z-.008,rx,ry),(z,rx+.005,ry+.005),(z+.008,rx,ry)],p['cloth'])
    for side in (-1,1):
        sling(w,p,(side*.302,.465),(side*.164,.28))
        sling(w,p,(side*.32,.457),(side*.212,.15),True)
        finished_box(w,'reflective tab',(.075,.032,.044),(side*.256,-.375,.389),.008,p['metal'])
    finished_box(w,'rubber camera grip',(.472,.136,.244),(0,-.407,.217),.028,p['lower'])
    finished_box(w,'pentaprism',(.151,.115,.076),(0,-.437,.359),.016,p['dark'])
    finished_box(w,'visor window',(.098,.018,.041),(0,-.495,.359),.007,ocean)
    for side in (-1,1):
        finished_box(w,'body guards',(.055,.076,.23),(side*.216,-.463,.214),.011,suede)
        w.orb('camera stud',(side*.216,-.502,.288),(.015,.009,.015),
              beacon if side==1 else p['metal'],8)
    # The front group retracts inside the white telephoto sleeve.
    disk_xz(w,'zoom ring',(0,-.462,.206),[(0,.151),(.071,.151),(.089,.14)],p['dark'],segments=24)
    disk_xz(w,'enamel objective',(0,-.54,.206),[(0,.144),(.027,.142),(.092,.128)],p['trim'],segments=24)
    ring_xz(w,'distance scale',(0,-.575,.206),.14,.009,p['cloth'],sides=5)
    focus = (0,-.625,.206)
    tube = w.rings('sliding hood', [[(r*cos(tau*j/24),focus[1]-d,focus[2]+r*sin(tau*j/24))
                     for j in range(24)] for d,r in ((-.037,.121),(.022,.122),(.043,.15),(.068,.15))],p['dark'])
    rim = w.cord('filter rim',arc_points(29,lambda t:(.145*cos(t*tau),-.694,.206+.145*sin(t*tau))),
                 .009,p['trim'],6)
    glass = w.orb('blue objective',(0,-.694,.206),(.131,.023,.131),ocean,18)
    iris = w.orb('aperture',(0,-.713,.206),(.07,.011,.07),p['dark'],14)
    reflex = w.cord('polar reflection',arc_points(9,lambda t:(.099*cos(1.62+t*1.23),-.72,
                    .206+.099*sin(1.62+t*1.23))),.012,frost,6)
    dot = w.orb('floating reflection',(.061,-.725,.154),(.019,.006,.019),p['ivory'],8)
    moving_detail([tube,rim,glass,iris,reflex,dot],'Lens',focus,'PolarFocus',motionAxis=(0,-1,0))

    # The canvas pack carries a rolled blanket, two leather straps and a mountain patch.
    finished_box(w,'expedition pack',(.475,.195,.369),(0,.439,.199),.045,p['lower'])
    finished_box(w,'waxed front pouch',(.406,.079,.237),(0,.533,.178),.032,suede)
    finished_box(w,'map patch',(.195,.019,.139),(0,.574,.187),.016,p['cloth'])
    for x,z,r in [(-.035,.173,.046),(.021,.187,.062)]:
        w.mesh('embroidered peak',[(x-r,.586,.146),(x,.586,z+r),(x+r,.586,.146)],[(0,1,2)],p['trim'])
    w.orb('midnight sun',(-.047,.589,.221),(.016,.004,.016),beacon,8)
    w.cord('rolled blanket',[(-.294,.473,.421),(.294,.473,.421)],.071,p['trim'],16)
    for side in (-1,1):
        x = side*.151
        w.cord('roll binding',[(x-.021,.473,.421),(x+.021,.473,.421)],.076,suede,14)
        finished_box(w,'shoulder strap',(.043,.036,.295),(x,.57,.225),.008,p['lower'])
        finished_box(w,'strap buckle',(.071,.019,.047),(x,.594,.209),.006,p['metal'])
        finished_box(w,'buckle tongue',(.038,.01,.021),(x,.605,.209),.003,suede)
        w.cord('blanket spiral',arc_points(25,lambda t:(side*.295,.473+(.061-.043*t)*cos(3*pi*t),
               .421+(.061-.043*t)*sin(3*pi*t))),.006,suede,5)

    w.socket='Head'
    w.lathe('expedition hat',[(-.033,.496,.414),(.102,.534,.449),(.241,.492,.409),
                              (.315,.405,.325),(.35,.229,.182),(.361,.057,.049)],p['cloth'])
    for side in (-1,1):
        seam = [(.254,.366,.209),(.246,.357,.241),(.203,.285,.315),(.115,.159,.35),(.03,.044,.362)]
        w.cord('crown seam',[(side*x,-y,z) for x,y,z in seam] +
               [(side*x,y,z) for x,y,z in reversed(seam)],.008,suede,6)
        # The ear flaps taper below the enamel dome and stand clear of the eyes.
        def ear(x,y,z,a):
            return x+side*(.515-.16*z),y+.026,z
        w.lathe('fur ear flap',[(-.507,.036,.063),(-.47,.074,.122),(-.354,.094,.17),
                (-.124,.099,.21),(.091,.079,.225),(.173,.042,.136)],shearling,ear,count=18)
        w.lathe('ear flap shell',[(-.434,.024,.072),(-.365,.048,.129),(-.1,.057,.177),
                (.119,.042,.172)],p['cloth'],lambda x,y,z,a:ear(x+.067*side,y,z,a),count=16)
        w.cord('tie cord',[(side*.594,.03,-.469),(side*.61,-.004,-.566)],.015,suede,6)
        w.orb('wooden toggle',(side*.61,-.005,-.572),(.031,.034,.041),p['metal'],8)
    # A softly scalloped fur turn-up follows the forehead.
    def fur(x,y,z,a):
        return x,y,z+.016*cos(14*a)+.023*cos(a)
    w.lathe('fur hat band',[(-.015,.497,.427),(.014,.555,.465),(.12,.566,.475),
            (.197,.555,.465),(.226,.519,.436)],shearling,fur,count=56)
    disk_xz(w,'snow badge',(0,-.462,.132),[(0,.093),(.032,.089)],p['lower'],segments=18)
    for j in range(6):
        a=tau*j/6
        w.cord('snowflake',[(0,-.497,.132),(.068*cos(a),-.497,.132+.068*sin(a))],.009,p['trim'],5)
    w.orb('badge centre',(0,-.502,.132),(.025,.012,.025),frost,8)


def signal(w, p):
    cyan = glowing('Signal / phosphor','58f4db',.9)
    ruby = glowing('Signal / tally','ff4b5b',1)
    yellow = glowing('Signal / yellow','ffd355',.9)
    pink = glowing('Signal / magenta','eb77c6',.97)
    violet = glowing('Signal / indigo','7189ff',1)
    coral = finish('Signal / lacquer','de513a',.17,.37)
    black = finish('Signal / monitor','0e1925',.17,.24)
    teal = finish('Signal / screen grid','2a7779',.12,.28)
    w.socket='Body'
    # The stripes wrap from the front around the shoulders to the scan unit.
    for side in (-1,1):
        for sign in (-1,1):
            for j,mat in enumerate((coral,p['trim'])):
                w.cord('racing stripes',arc_points(17,lambda t:(side*.52*sin(.33+t*1.16),
                       sign*.425*cos(.33+t*1.16),.312+.095*t+.046*j)),.023-j*.01,mat,6)
    w.lathe('tangerine piping',[(.067,.478,.39),(.084,.481,.392),(.095,.48,.39)],coral)
    finished_box(w,'studio television',(.568,.156,.329),(0,-.423,.231),.046,p['trim'])
    finished_box(w,'inset screen',(.407,.042,.263),(-.053,-.503,.231),.031,black)
    for i,mat in enumerate((p['ivory'],yellow,cyan,pink,ruby,violet)):
        x = -.212+i*.063
        finished_box(w,'colour bars',(.06,.016,.145),(x,-.527,.258),.004,mat)
        finished_box(w,'black level',(.06,.015,.036),(x,-.527,.156),.003,
                     (violet,black,pink,black,cyan,black)[i])
    for z in (.243,.332):
        disk_xz(w,'channel dial',(.212,-.498,z),[(0,.039),(.023,.036)],p['dark'],segments=12)
        w.cord('dial index',[(.21,-.523,z-.016),(.224,-.523,z+.019)],.006,p['metal'],5)
    for i in range(3):
        w.cord('speaker slit',[(.178,-.503,.125+.023*i),(.245,-.503,.125+.023*i)],.005,black,5)
    for side in (-1,1):
        sling(w,p,(side*.305,.473),(side*.214,.172),True)
    center = (0,.513,.245)
    disk_xz(w,'receiver shell',(0,.366,.245),[(0,.203),(.044,.232),(.129,.232),(.146,.219)],p['trim'],1,32)
    disk_xz(w,'round scope',center,[(0,.207),(.015,.202)],black,1,32)
    for radius in (.065,.123,.184):
        ring_xz(w,'grid circle',(0,.53,.245),radius,.004,teal,sides=5)
    for j in range(4):
        a=tau*j/4
        w.cord('graticule',[(0,.531,.245),(.195*cos(a),.531,.245+.195*sin(a))],.005,teal,5)
    for x,z in [(-.082,.085),(.104,.049),(.037,-.124)]:
        w.orb('signal dot',(x,.539,.245+z),(.015,.006,.015),yellow,8)
    pivot = (0,.546,.245)
    sweep = [w.cord('scope ray',[pivot,(.182*cos(a),.546,.245+.182*sin(a))],r,mat,6)
             for a,r,mat in [(0,.012,cyan),(.091,.008,teal),(.175,.006,teal)]]
    moving_detail(sweep,'Reel',pivot,'ScopeSweep',motionAxis=(0,1,0))
    w.orb('sweep pivot',pivot,(.026,.012,.026),coral,10)

    w.socket='Head'
    w.lathe('cream receiver helmet',[(-.018,.501,.411),(.122,.532,.449),(.216,.474,.396),
            (.293,.359,.297),(.336,.168,.147),(.34,.024,.022)],p['trim'])
    w.lathe('helmet binding',[(-.028,.491,.415),(-.006,.518,.436),(.034,.522,.444)],coral)
    w.lathe('monitor strap',[(.075,.535,.455),(.122,.547,.461),(.167,.521,.437),(.208,.493,.417)],p['lower'])
    finished_box(w,'stereo rig',(.666,.116,.217),(0,-.423,.148),.038,p['dark'])
    for side in (-1,1):
        x=side*.164
        disk_xz(w,'twin lens mount',(x,-.412,.155),[(0,.156),(.081,.159),(.105,.145)],coral,segments=22)
        disk_xz(w,'twin lens hood',(x,-.515,.155),[(0,.132),(.044,.125)],black,segments=22)
        ring_xz(w,'focusing guide',(x,-.565,.155),.095,.012,cyan if side<0 else pink, sides=6)
        w.orb('glass reflection',(x-.031,-.564,.19),(.024,.008,.026),p['ivory'],10)
        w.orb('hinge',(side*.525,.021,.102),(.054,.092,.096),p['metal'],10)
        foot=(side*.343,.078,.249)
        tip=(side*.573,.083,.523 if side>0 else .434)
        w.orb('whip bearing',foot,(.051,.05,.045),p['lower'],10)
        aerial = w.cord('telescoping aerial',[foot,tip],lambda t:.016-.007*t,p['metal'],8)
        lamp = w.orb('antenna tip',tip,(.042,.042,.042),ruby if side>0 else cyan,10)
        moving_detail([aerial,lamp],'Plume',foot,'SignalRight' if side>0 else 'SignalLeft')
    finished_box(w,'recording lamp',(.13,.037,.055),(0,-.449,.299),.012,ruby)


def dress(w, name, p):
    {'PolarOperator': polar, 'SignalOperator': signal}[name](w, p)
