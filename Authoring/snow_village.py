"""The singing birds at the request stop. Geometry and interaction anchors share one frame."""
from math import sin, cos, tau, pi
from places import Shape, draw_parts
from village_toys import egg, tube, bird, foxes, request_bell
from owlpost import GOLD, INK, DARK, PINE, LIT, RED, PAPER, turned, oval, light
from midnight import SNOW, GLASS, FROST, VELVET, STAR, fir, NAVY, PEARL

BRASS='Orbit brass'
WOOD='Chestnut'
BLUE='Post blue'
FLOOR=-3.65
X=-1.3
HOUSES=((-7.27,-2.36),(-1.30,-6.70),(4.67,-2.36))
COLOURS=(VELVET,BLUE,PINE)


def stop(p,data,track):
    f=p.F
    birds=[[x,-2.335,round(z-1.33,3)] for x,z in HOUSES]
    track['village']=dict(platform=[X,-2.8,3.47],birds=birds,globe=[X,-2.52,-1.45])
    s=Shape()
    def block(name,m,pos,size):
        p.solid('village '+name,pos,size)
        s.box(m,f,pos,size)
    # The ice shelf is continuous under the three houses and station.
    block('island','Village snow',(X,-3.85,-2.57),(17.72,.4,14.14))
    s.box('Grotto ice deep',f,(X,-5.846,-2.57),(17.54,3.601,13.99))
    for k in (-1,1):
        for j in range(22):
            x=X+(j-10.5)*.818
            z=-2.57+k*6.88
            h=1.62+.87*cos(3.713*j)
            oval(s,f,SNOW,(x,-3.941,z),(.665,.263,.414),sides=6)
            turned(s,f,(x,-4.012,z+k*.12),[(-h,0,0,0,0),(0,.526,.336,0,0)],6,
                   lambda a,l:GLASS if a==j%6 else FROST if a%2 else 'Grotto ice deep')
        # High invisible lip above each low railing prevents vaulting onto the line.
        p.solid('north south guard',(X,-2.44,-2.57+6.99*k),(17.72,2.65,.14))
        p.solid('east west guard',(X+8.79*k,-2.44,-2.57),(.14,2.65,14))
        for axis,count in ((0,16),(1,14)):
            def edge(j,y):
                return ((X+1.081*(j-8),y,-2.57+k*6.886) if axis==0 else (X+k*8.645,y,-2.57+.984*(j-7)))
            for j in range(count+1):
                if axis==0 and k==1 and abs(j-8)<2:continue
                s.box(PINE,f,edge(j,-3.276),(.121,.78,.121))
                s.box(BRASS,f,edge(j,-2.898),(.177,.076,.177))
                if j%2==0:oval(s,f,STAR,edge(j,-2.795),(.078,.098,.078),sides=6)
                if j==count or (axis==0 and k==1 and j==6):continue
                for h in (-3.37,-2.99):
                    s.plank(DARK,f,edge(j,h),edge(j+1,h),.084,.088)
    # Windblown snow against the railings and a festoon on each side of the square.
    for k in (-1,1):
        for i in range(15):
            u=X+k*(2.72+i*.404)
            for j in (-1,1):
                oval(s,f,SNOW,(u,-3.646,-2.57+j*6.717),(.426,.125+.051*cos(1.87*i),.366),sides=7)
        def garland(i):
            # Route the eastern strand from the tall spruce, clear of the star postbox.
            if k == 1:
                t = i/12
                return (X+4.26-.374*t, -1.846+.523*t-.306*sin(t*pi), 3.448-3.658*t)
            return (X+k*(1.894+1.992*i/12),-1.323-.366*sin(i*pi/12),4.25-4.46*i/12)
        for i in range(12):
            s.log(PINE,f,garland(i),garland(i+1),.023,6,PINE)
            if i%2:
                u,h,v=garland(i)
                s.log(GOLD,f,(u,h,v),(u,h-.09,v),.021,6,GOLD)
                oval(s,f,LIT if i%3 else GLASS,(u,h-.128,v),(.047,.079,.047),sides=6)
    for i in range(27):
        u=X+8.12*sin(i*2.44)
        v=-2.41+5.95*cos(i*3.72)
        if any(abs(u-a)<2.45 and abs(v-b)<2.29 for a,b in HOUSES) or abs(u-X)<2.93:continue
        for j in range(3):
            a=j*pi/3
            s.plank(SNOW,f,(u-.162*sin(a),-3.634,v-.162*cos(a)),(u+.162*sin(a),-3.634,v+.162*cos(a)),.033,.009)
    # Boardwalk and its brass inlaid path.
    for j in range(16):
        s.box(WOOD if j%2 else DARK,f,(X,-3.649,2.293+j*.137),(4.64,.038,.131))
    for k in (-1,1):
        s.box(GOLD,f,(X+1.91*k,-3.618,3.32),(.054,.031,2.17))
    paving(s,f)
    for k in (-1,1):
        for j,(a,b,h) in enumerate([(8.07,2.8,2.32),(7.31,3.44,1.46),(4.26,3.448,1.817),
                (3.136,3.79,1.184),(8.001,-6.938,2.25),(6.08,-8.1,1.561),(3.91,-7.04,2.04),
                (3.121,-3.536,1.412),(3.087,-2.461,1.95)]):
            u=X+k*a
            fir(s,f,u,FLOOR,b,h)
            p.solid('spruce',(u,-3,b),(.32,1.33,.32))
            oval(s,f,SNOW,(u,FLOOR,b),(.557,.154,.583),sides=7)
            oval(s,f,LIT,(u,FLOOR+.992*h,b),(.059,.083,.059),sides=6)
        # The station can be found from the square by its twin striped posts.
        u=X+k*1.906
        for j in range(9):
            s.log(VELVET if j%2 else SNOW,f,(u,FLOOR+.214*j,4.286),(u,FLOOR+.214*(j+1),4.286),.073,8,GOLD)
        s.log(GOLD,f,(u,-1.744,4.286),(u,-1.644,4.286),.157,8,GOLD)
        oval(s,f,LIT,(u,-1.495,4.286),(.141,.185,.141),sides=8)
        s.box(PINE,f,(u,-1.301,4.286),(.315,.085,.315))
    for j in range(17):
        s.box(GOLD,f,(X+.227*(j-8),-3.613,4.298),(.181,.032,.098))
    for i,(x,z) in enumerate(HOUSES):
        cottage(p,s,block,x,z,i)
    # Carousel in the square. The cover lifts into the canopy as the foxes rise.
    z=-1.45
    p.solid('music box',(X,-2.65,z),(1.57,2.06,1.57))
    for a,b,r,m in [(0,.14,.985,INK),(.14,.206,.94,BRASS),(.206,.601,.856,PINE),(.6,.682,.938,GOLD),
                    (.682,.756,.891,NAVY),(.756,.792,.805,FROST),(2.172,2.237,.965,BRASS)]:
        s.log(m,f,(X,FLOOR+a,z),(X,FLOOR+b,z),r,32,m)
    turned(s,f,(X,-1.42,z),[(0,1,1,0,0),(.278,.204,.204,0,0),(.314,0,0,0,0)],16,
        lambda j,k:'Cranberry' if j%2 else NAVY)
    for j in range(16):
        a=tau*j/16
        s.box(GOLD,f,(X+.855*sin(a),-3.225,z+.855*cos(a)),(.036,.329,.038))
    for k in (-1,1):
        s.log(GOLD,f,(X+.84*k,-2.941,z),(X+.84*k,-1.424,z),.048,8,GOLD)
    light(p,(X,-1.72,z+.1),1.747,3.97)
    p.lamps[-1]['colour']=[.462,.747,1.]
    light(p,(X,-1.61,2.85),1.04,4.23)
    shade=Shape()
    shade.log(NAVY,f,(0,-.68,0),(0,.68,0),.769,32,NAVY)
    for h in (-.64,.586):
        shade.log(BRASS,f,(0,h,0),(0,h+.05,0),.793,32,BRASS)
    for j in range(16):
        a=tau*j/16
        for h in (-.51,.501):
            oval(shade,f,LIT,(.762*sin(a),h,.762*cos(a)),(.039,.039,.039),sides=5)
    for k in (-1,1):
        for d,m,r,x,y in [(.778,BRASS,.462,0,0),(.794,BLUE,.42,0,0),(.808,PEARL,.327,0,0),(.819,BLUE,.291,.139,.087)]:
            shade.log(m,f,(x,y,k*(d-.025)),(x,y,k*d),r,24,m)
    # The visible on-board bell has a separate, pivoted yoke.
    filigree(s,shade,f,z)
    bell=request_bell(f)
    data['village']=dict(town=draw_parts(s),shade=draw_parts(shade),bell=draw_parts(bell),
        dance=foxes(f),birds=[bird(f,i) for i in range(3)])


def cottage(p,s,block,x,z,i):
    f=p.F
    colour=COLOURS[i]
    siding=('Rose siding','Blue siding','Spruce siding')[i]
    def box(m,u,h,v,w,t,d):
        s.box(m,f,(x+u,FLOOR+h,z+v),(w,t,d))
    def disc(m,u,h,v,r):
        s.log(m,f,(x+u,FLOOR+h,z+v-.031),(x+u,FLOOR+h,z+v),r,18,m)
    # A clock with a moon phase dial, seen from Moon Halt across the water.
    if i==1:
        def back(m,u,h,v,r):
            s.log(m,f,(x+u,FLOOR+h,z-v+.04),(x+u,FLOOR+h,z-v),r,36,m)
        for m,v,r in [(DARK,2.216,1.031),(GOLD,2.249,.97),(NAVY,2.272,.921),(BRASS,2.29,.746),(BLUE,2.318,.712)]:
            back(m,0,1.195,v,r)
        back(PEARL,0,1.195,2.345,.564)
        back(BLUE,.223,1.354,2.363,.508)
        for j in range(12):
            a=tau*j/12
            back(LIT,.828*sin(a),1.195+.828*cos(a),2.301,.048 if j%3 else .068)
        for j in range(8):
            a=tau*j/8
            s.log(STAR,f,(x+.246,FLOOR+1.355,z-2.383),
                  (x+.246+.192*sin(a),FLOOR+1.355+.192*cos(a),z-2.383),.015,6,LIT)
        for j in range(21):
            u=(j-10)*.224
            oval(s,f,LIT,(x+u,FLOOR+2.394-.167*abs(u),z-2.433),(.047,.073,.047),sides=6)
    # Wide flush thresholds. The tied roof beams sit above a standing guest.
    block('rear wall',siding,(x,-2.545,z-2.07),(4.58,2.21,.146))
    block('ceiling',DARK,(x,-1.374,z),(4.58,.112,4.294))
    for j in range(16):
        box(WOOD if j%3 else DARK,0,0,1.93-j*.254,4.43,.029,.249)
    for k in (-1,1):
        block('side',siding,(x+k*2.195,-2.545,z),(.152,2.21,4.13))
        block('façade',siding,(x+k*1.576,-2.545,z+2.07),(1.37,2.21,.144))
        box(WOOD,.864*k,1.03,2.094,.141,2.06,.274)
        box(GOLD,.864*k,1.045,2.233,.038,2.088,.038)
        for v in (-2.054,2.054):
            box(DARK,2.202*k,1.112,v,.239,2.248,.257)
            box(BRASS,2.202*k,.279,v,.263,.076,.275)
            # Shuttered windows face the passing train as well as the square.
            face=1 if v>0 else -1
            box(DARK,1.527*k,1.178,face*2.158,.96,1.096,.096)
            box('Window glass',1.527*k,1.178,face*2.217,.771,.884,.04)
            box(GOLD,1.527*k,1.178,face*2.246,.067,.936,.056)
            box(GOLD,1.527*k,1.262,face*2.246,.826,.058,.056)
            box(SNOW,1.527*k,.649,face*2.235,1.093,.113,.25)
            for j in range(4):
                box(DARK,1.519*k,.224+j*.108,face*2.144,1.136,.021,.041)
        for j in range(4):
            box(GOLD,2.106*k,1.104,-1.83+j*1.196,.081,2.128,.064)
        box(DARK,2.089*k,.208,0,.135,.328,4.06)
        box(BRASS,2.047*k,.409,0,.073,.054,4.004)
        # Paned side windows.
        for side in (-1,1):
            u=(2.29 if side==1 else 2.093)*k
            box(DARK,u,1.306,.928,.053,1.134,1.48)
            box('Moonlit ice' if side<0 else 'Window glass',u+.042*k*side,1.306,.928,.045,.977,1.278)
            for j in (-1,0,1):
                box(GOLD,u+.083*k*side,1.306,.928+j*.406,.045,1.018,.038)
            box(GOLD,u+.084*k*side,1.284,.928,.056,.045,1.34)
        # Frames soften the window edges and carry snow on the exterior sills.
        box(SNOW,2.293*k,.717,.928,.31,.106,1.624)
        for h in (.731,1.936):
            box(WOOD,2.327*k,h,.928,.145,.102,1.587)
        for h in (.622,1.51):
            box(WOOD,1.909*k,h,-1.055,.417,.075,1.62)
            box(GOLD,1.692*k,h,-1.055,.029,.026,1.62)
            stock(s,f,x,z,k,i,h,box)
        for d in (-1,1):
            box(DARK,1.926*k,.814,-1.07+d*.834,.431,1.63,.064)
            box(GOLD,1.718*k,.837,-1.07+d*.834,.054,1.674,.031)
        box(WOOD,1.907*k,.296,-1.07,.394,.54,1.62)
        p.solid('cupboard',(x+k*1.902,-2.82,z-1.07),(.431,1.641,1.717))
        for v in (-2.14,2.14):
            s.plank(WOOD,f,(x,FLOOR+2.505,z+v),(x+2.483*k,FLOOR+2.091,z+v),.518,.156)
        s.plank(SNOW,f,(x,FLOOR+2.614,z),(x+2.51*k,FLOOR+2.19,z),4.893,.089)
    box(DARK,0,2.161,2.062,2.084,.21,.278)
    for j in range(21):
        u=(j-10)*.224
        if abs(u)>.48:
            egg(s,f,LIT,(x+u,FLOOR+2.394-.167*abs(u),z+2.435),(.043,.069,.043),n=8,h=5)
    dress_shop(s,f,x,z,i,box)
    for k in (-1,1):
        box(DARK,2.049*k,2.107,0,.177,.16,4.132)
    for j in range(4):box(WOOD,0,2.173,-1.91+j*1.166,4.29,.091,.092)
    # A contrasting gilded arch behind each mechanical bird.
    box(NAVY,0,1.553,-1.982,1.289,1.121,.089)
    disc(NAVY,0,1.598,-1.919,.614)
    for k in (-1,1):
        box(BRASS,.643*k,1.307,-1.913,.047,.672,.051)
    for j in range(12):
        def arch(n):
            a=(n-6)*pi/12
            return x+.648*sin(a),-2.373+.642*cos(a),z-1.909
        s.log(BRASS,f,arch(j),arch(j+1),.026,6,GOLD)
    # Runner, embroidered border and a winding bench.
    box(colour if i else VELVET,0,.027,.067,1.234,.018,3.447)
    for k in (-1,1):box(GOLD,.519*k,.04,.067,.044,.015,3.38)
    for j in range(5):
        box(BRASS,0,.044,.192+j*.336,.179,.011,.179)
        box(colour,0,.052,.192+j*.336,.118,.011,.118)
    block('workbench',WOOD,(x,-3.211,z-1.483),(3.18,.881,.833))
    box(GOLD,0,.789,-1.046,3.108,.045,.035)
    box(DARK,0,.911,-1.471,3.367,.079,.933)
    for u in (-1.11,-.375,.375,1.11):
        box(colour,u,.426,-1.05,.66,.482,.047)
        disc(BRASS,u,.431,-1.009,.051)
    for k in (-1,1):
        u=k*1.121
        if i==0:
            # Braided loaves, iced buns and rows of copper pans.
            for j in range(3):
                t=x+u-.243+.234*j
                egg(s,f,'Brioche',(t,-2.583,z-1.38),(.113,.109,.257),n=16,h=10)
                for q in range(3):
                    egg(s,f,'Cream',(t,-2.486+.014*(q==1),z-1.487+.111*q),(.082,.012,.026),yaw=24,n=9,h=5)
            box(WOOD,u,.967,-1.37,.829,.043,.627)
            box('Cream trim',u,.996,-1.066,.819,.064,.047)
            for j in (-1,1):
                disc('Copper',u+.23*j,1.65,-1.918,.203)
                disc('Gilt',u+.23*j,1.65,-1.892,.176)
                disc('Cocoa',u+.23*j,1.65,-1.874,.152)
                disc('Copper',u+.23*j,1.65,-1.862,.129)
                box(GOLD,u+.23*j,1.955,-1.893,.072,.268,.073)
        elif i==1:
            # Two brass pendulum clocks.
            box(DARK,u,1.542,-1.893,.758,1.216,.173)
            disc(BRASS,u,1.793,-1.775,.312)
            disc('Cream',u,1.793,-1.75,.265)
            for j in range(12):
                a=j*tau/12
                box(INK,u+.218*sin(a),1.793+.218*cos(a),-1.714,.028,.04,.031)
            box(INK,u,1.88,-1.69,.036,.19,.028)
            box(INK,u+.067*k,1.793,-1.69,.154,.037,.027)
            box(GOLD,u,1.352,-1.76,.033,.42,.032)
            disc(BRASS,u,1.164,-1.702,.121)
            disc('Gilt',u,1.164,-1.683,.087)
            disc('Cranberry',u,1.793,-1.653,.038)
            for d in (-1,1):
                box('Cream trim',u+.342*d,1.486,-1.781,.037,1.023,.063)
            for h in (1.021,2.064):
                box(BRASS,u,h,-1.759,.781,.041,.107)
            star(s,f,BLUE,(x+u,FLOOR+1.164,z-1.667),.064)
        else:
            # Parcels, red seals and pigeonholes.
            for j in range(3):
                box(DARK,u,1.196+j*.327,-1.809,.93,.061,.34)
                for d in (-1,1):
                    box(PAPER,u+.223*d,1.362+j*.327,-1.78,.408,.242,.18)
                    disc(RED,u+.223*d,1.362+j*.327,-1.662,.056)
            box('Porch boards',u,1.072,-1.331,.557,.221,.373)
            for d in (-1,1):
                egg(s,f,'Ribbon',(x+u+d*.055,FLOOR+1.215,z-1.314),(.079,.035,.049),d*28)
                box(GOLD,u+d*.409,1.714,-1.798,.043,1.062,.367)
            egg(s,f,'Gilt',(x+u,FLOOR+1.221,z-1.306),(.031,)*3)
            box(RED,u,1.08,-1.331,.061,.244,.389)
            box(RED,u,1.08,-1.331,.57,.061,.391)
            for j in range(3):
                for d in (-1,1):
                    h=FLOOR+1.462+.327*j
                    center=(x+u+.223*d,h-.112,z-1.671)
                    s.log(DARK,f,center,(x+u+.224*d-.183,h,z-1.671),.008,5,DARK)
                    s.log(DARK,f,center,(x+u+.224*d+.183,h,z-1.671),.008,5,DARK)
    for h,r,m in [(0,.335,BRASS),(.047,.299,NAVY),(.112,.256,GOLD)]:
        s.log(m,f,(x,-2.699+h,z-1.33),(x,-2.631+h,z-1.33),r,18,m)
    for j in range(16):
        a=tau*j/16
        egg(s,f,LIT,(x+.304*sin(a),-2.615,z-1.33+.304*cos(a)),(.018,)*3,n=7,h=4)
    for k in (-1,1):
        for j in range(5):
            star(s,f,PEARL if j%2 else BRASS,(x+k*(.449+.06*sin(j*1.713)),-2.525+.139*j,z-1.868),
                .062 if j%2 else .041)
        for j in range(4):
            egg(s,f,'Gilt',(x+.547*k,FLOOR+.056,z-.344+j*.474),(.016,.006,.039),n=7,h=4)
    for j in range(13):
        a=(j-6)*pi/12
        oval(s,f,STAR,(x+.623*sin(a),-2.373+.627*cos(a),z-1.856),(.034,.041,.037),sides=6)
    light(p,(x,-1.875,z-.386),1.525,3.82)
    light(p,(x,-1.67,z+2.632),.735,3.064)

def paving(s,f):
    # Individual frost-rimmed stones follow two narrow paths and the carousel.
    def cobble(x,z,w,d,j,a=0):
        n=10
        def rim(u,q,h):
            t=tau*u/n
            r=q*(1+.066*cos(3*t+j))
            dx,dz=r*w*cos(t),r*d*sin(t)
            return f.p((x+dx*cos(a)+dz*sin(a),FLOOR+h,z+dz*cos(a)-dx*sin(a)))
        for u in range(n):
            s.quad('Frost flagstone',rim(u,1,-.006),rim(u,.86,.021),rim(u+1,.86,.021),rim(u+1,1,-.006))
            s.tri('Footpath',rim(u,.86,.021),f.p((x,FLOOR+.021,z)),rim(u+1,.86,.021),(0,0),(1,0),(0,1))
    for k in (-1,1):
        for j in range(11):
            cobble(X+k*(.603+j*.566),1.108+.072*cos(j),.271,.361,j,j*.047)
            cobble(X+k*(2.126+.051*sin(j)),.48-j*.544,.383,.258,j,-j*.032)
    for j in range(32):
        a=tau*j/32
        cobble(X+1.482*sin(a),-1.45+1.482*cos(a),.132,.284,j,a)
    for h in (1.016,1.141):
        tube(s,f,'Gilt',[(X+h*sin(tau*j/64),FLOOR+.008,-1.45+h*cos(tau*j/64)) for j in range(64)],.018,5,True)


def sign(s,f,x,z,i):
    # Readable from the street, each sign repeats the colour of its songbird.
    def p(u,v,d):return x+u,FLOOR+2.191+v,z+2.57+d
    def disc(m,d,r):s.log(m,f,p(0,0,d-.041),p(0,0,d),r,30,m)
    for d,r,m in [(0,.312,DARK),(.028,.302,'Gilt'),(.049,.271,NAVY),(.067,.247,COLOURS[i])]:
        disc(m,d,r)
    for k in (-1,1):
        egg(s,f,'Evergreen',p(.367*k,.011,0),(.187,.068,.079),17*k,n=8,h=4)
        egg(s,f,'Fir tip',p(.396*k,-.054,0),(.191,.052,.057),-10*k,n=8,h=4)
        egg(s,f,RED,p(.327*k,-.038,.071),(.052,)*3,n=8,h=4)
    if i==0:
        egg(s,f,'Brioche',p(0,0,.083),(.218,.104,.063),23,n=16)
        for k in (-1,0,1):
            egg(s,f,'Glaze',p(k*.083,.036*k,.141),(.017,.055,.011),-11,n=9,h=5)
    elif i==1:
        disc('Cream',.078,.206)
        for j in range(12):
            a=j*tau/12
            egg(s,f,GOLD,p(.174*sin(a),.174*cos(a),.088),(.016,)*3,n=6,h=4)
        for u,v in [(-.084,.069),(.09,.125)]:s.log(NAVY,f,p(0,0,.093),p(u,v,.093),.015,6,NAVY)
        egg(s,f,RED,p(0,0,.109),(.024,)*3,n=8,h=5)
    else:
        s.box('Cream',f,p(0,0,.091),(.359,.244,.042))
        for k in (-1,1):s.log(GOLD,f,p(.17*k,.112,.116),p(0,-.027,.116),.011,6,GOLD)
        s.log(RED,f,p(0,-.027,.118),p(0,-.027,.153),.047,12,RED)


def dress_shop(s,f,x,z,i,box):
    sign(s,f,x,z,i)
    def berry(m,u,h,v,r):
        egg(s,f,m,(x+u,FLOOR+h,z+v),(r,)*3,n=7,h=4)
    for k in (-1,1):
        u=1.527*k
        # Deep painted mouldings, fanlights, little striped valances and candle boxes.
        for d in (-1,1):
            box('Cream trim',u+.43*d,1.178,2.244,.047,1.066,.102)
            box('Cream trim',u+.219*d,1.447,2.251,.019,.35,.042)
            for v in (.305,1.551):
                box('Cream trim',k*2.362,1.306,v,.082,1.064,.066)
            box('Cream trim',u,1.178+.51*d,2.244,.936,.057,.111)
            for h in (.787,1.826):box('Cream trim',2.372*k,h,.928,.079,.065,1.335)
        for j in range(7):
            m=['Cranberry',NAVY,PINE][i] if j%2==0 else 'Cream'
            a=x+u+(j-3)*.155
            s.plank(m,f,(a,FLOOR+1.837,z+2.175),(a,FLOOR+1.696,z+2.57),.159,.052)
            egg(s,f,m,(a,FLOOR+1.692,z+2.567),(.08,.079,.034),n=8,h=5)
        for j in range(7):
            a=u+(j-3)*.139
            h=.686+.038*sin(j*4)
            egg(s,f,'Fir tip' if j%3 else 'Evergreen',(x+a,FLOOR+h,z+2.387),(.144,.095,.116),
                17*cos(j*2.78),n=8,h=4)
            berry('Cranberry' if j%2 else LIT,a,h+.018,2.484,.041)
        for j in range(3):
            a=u+(j-1)*.197
            h=.883+.093*(j%2)
            box('Cream',a,(h+.71)*.5,2.352,.068,h-.71,.073)
            egg(s,f,LIT,(x+a,FLOOR+h+.046,z+2.352),(.023,.054,.023),n=6,h=4)
        box(WOOD,u,.537,2.307,1.176,.136,.196)
        box(GOLD,u,.556,2.412,1.113,.024,.039)
        for j in range(12):
            a=(j+.5)*.207
            h=2.588-.17*a
            egg(s,f,SNOW,(x+a*k,FLOOR+h,z+2.445),(.182,.079+.041*sin(2.71*j),.137),-9*k,n=9,h=5)
            if j%3:
                turned(s,f,(x+a*k,FLOOR+h-.018,z+2.501),[(-.12-.101*cos(j*3),0,0,0,0),(0,.043,.04,0,0)],6,GLASS)
        # Snow overhang along the sides. Small gold drops brighten the side facing the carousel.
        for j in range(16):
            v=2.219-j*.296
            egg(s,f,SNOW,(x+2.484*k,FLOOR+2.16,z+v),(.166,.086+.043*sin(j*3.74),.237),n=8,h=4)
            if j%2:berry(LIT,k*2.458,2.003,v,.045)
        for j in range(9):
            h=.196+j*.219
            a=k*(.938+.033*cos(j))
            for d in (-1,1):
                egg(s,f,'Evergreen' if j%2 else 'Fir tip',(x+a+.053*d,FLOOR+h,z+2.308),(.066,.161,.085),-34*d,n=8,h=4)
            berry(LIT if j%3==0 else 'Cranberry',a,h,2.405,.055)
            if j%3:berry('Gilt',a+.072*k,h+.042,2.382,.033)
        # Capped plinths, diagonal corbels, and drifts at the foundations.
        for h,w,t,m in [(.16,.34,.316,WOOD),(.318,.347,.063,'Cream trim'),(1.856,.302,.075,GOLD)]:
            box(m,k*2.199,h,2.06,w,t,w)
        for j in range(6):
            egg(s,f,SNOW,(x+(1.22+.183*j)*k,FLOOR-.019,z+2.441+.092*sin(j)),
                (.37,.118+.127*sin(.69*j),.393),n=10,h=5)
        for j in range(6):
            egg(s,f,SNOW,(x+2.43*k,FLOOR-.013,z-1.84+j*.723),(.314,.116+.083*sin(1.71*j),.587),n=10,h=5)

def star(s,f,m,pos,r,turn=0):
    """Domed four-point enamel star on a vertical surface."""
    c,b=cos(turn),sin(turn)
    def p(x,y,z):
        return f.p((pos[0]+x*c+z*b,pos[1]+y,pos[2]+z*c-x*b))
    def edge(j):
        a=tau*j/8
        t=r*(.3 if j%2 else 1)
        return p(.74*t*sin(a),t*cos(a),0)
    for j in range(8):
        s.tri(m,p(0,0,.23*r),edge(j+1),edge(j),(0,0),(1,0),(0,1))


def filigree(s,shade,f,z):
    def p(a,h,r):return X+r*sin(a),FLOOR+h,z+r*cos(a)
    for j in range(16):
        a=j*tau/16
        b=(j+.5)*tau/16
        tube(s,f,'Gilt',[p(a,2.219,1.001),p(a,2.34,.673),p(a,2.494,.21)],.016,6)
        for u in (-1,1):
            tube(s,f,BRASS,[p(a+u*tau*i/192,2.188-.109*sin(i*pi/12),.968) for i in range(7)],.017,5)
        s.log(NAVY,f,p(b,2.051,.941),p(b,2.209,.941),.028,8,'Gilt')
        egg(s,f,LIT,p(b,2.003,.941),(.044,.068,.044),n=9,h=6)
        egg(s,f,'Cranberry',p(b,.424,.847),(.099,.123,.099),n=10,h=6)
        star(s,f,'Gilt',p(b,.425,.948),.073,b)
        for h in (.25,.569):
            egg(s,f,'Gilt',p(a,h,.867),(.028,)*3,n=7,h=4)
    for h,r in [(.093,.979),(.217,.879),(.595,.907),(.701,.899),(2.197,.968),(2.219,.994)]:
        tube(s,f,'Gilt',[p(j*tau/64,h,r) for j in range(64)],.017,6,True)
    # Curved pole stripes and turned feet.
    for k in (-1,1):
        for h,t,r,m in [(.71,.107,.092,NAVY),(.81,.081,.073,GOLD),(.884,.042,.064,'Gilt'),
                         (1.96,.047,.063,'Gilt'),(2.003,.087,.073,GOLD),(2.089,.099,.101,NAVY)]:
            s.log(m,f,(X+k*.84,FLOOR+h,z),(X+k*.84,FLOOR+h+t,z),r,12,m)
        tube(s,f,'Ribbon',[(X+.84*k+.047*cos(.415*j),FLOOR+.918+j*.011,z+.047*sin(.415*j)) for j in range(97)],.014,6)
    for j in range(28):
        a=tau*j/28
        for k in (-1,1):
            h=k*(.424+.026*cos(a*12))
            star(shade,f,BRASS,(.778*sin(a),h,.778*cos(a)),.051,a)
        if abs(sin(a))>.56:
            star(shade,f,PEARL if j%2 else 'Gilt',(.775*sin(a),.204*cos(4*a),.775*cos(a)),.079 if j%2 else .119,a)
            star(shade,f,GOLD,(.775*sin(a),-.214*cos(4*a),.775*cos(a)),.042,a)
    for k in (-1,1):
        tube(shade,f,'Gilt',[(.375*sin(tau*j/48),.375*cos(tau*j/48),k*.802) for j in range(48)],.009,5,True)
        for x,h,r in [(.072,.194,.091),(.198,.065,.067),(.045,.013,.047),(.13,-.113,.041)]:
            star(shade,f,'Gilt',(x,h,.829*k),r,(1-k)*pi/2)


def stock(s,f,x,z,k,i,h,box):
    # Shelf goods are grouped in threes with space around the larger pieces.
    for j in range(5):
        v=-1.671+j*.312
        def p(a,b,c=0):return x+a*k,FLOOR+h+b,z+v+c
        if i==1:
            r=(.117,.087,.123,.096,.112)[j]
            y=r+.069
            m=(RED,PINE,BLUE,BRASS,'Cranberry')[j]
            s.log(m,f,p(1.972,y),p(1.815,y),r,16,'Cream')
            s.log(GOLD,f,p(1.828,y),p(1.804,y),r*.914,16,'Glaze')
            for angle in (pi*.08,j*1.97+1.36):
                s.log(NAVY,f,p(1.792,y),p(1.792,y+.71*r*cos(angle),.71*r*sin(angle)),.008,5,NAVY)
            for d in (-1,1):
                egg(s,f,GOLD,p(1.908,y+r,.061*d),(.05,.033,.049),n=8,h=4)
                s.log(DARK,f,p(1.897,.042,.058*d),p(1.888,y-r*.73,.036*d),.016,6,DARK)
        elif i==2:
            height=.182+.038*((j+k)%4)
            m=[RED,'Cream',BLUE,'Chestnut',PINE][j]
            box(m,1.903*k,h+.039+height/2,v,.263,height,.253)
            box('Gilt',1.903*k,h+.043+height/2,v,.274,height+.017,.027)
            box('Gilt',1.903*k,h+.051+height/2,v,.279,.019,.258)
            box('Cream',1.759*k,h+.057+height*.68,v+.066,.017,.061,.075)
            s.log(RED,f,p(1.766,height*.5+.051),p(1.731,height*.5+.051),.029,8,RED)
        elif j%2:
            # Strawberries and preserves under checked fabric lids.
            s.log('Cranberry',f,p(1.889,.041),p(1.889,.267),.101,12,DARK)
            s.log('Cream',f,p(1.889,.111),p(1.889,.204),.104,12,'Cream')
            s.log(PAPER,f,p(1.889,.244),p(1.889,.291),.116,12,GOLD)
            s.log('Cranberry',f,p(1.78,.161),p(1.766,.161),.034,9,RED)
        else:
            egg(s,f,'Brioche',p(1.885,.114),(.151,.088,.131))
            egg(s,f,'Glaze',p(1.885,.156),(.139,.074,.117))
            for d in (-1,1):
                egg(s,f,'Cranberry',p(1.876,.228,.026*d),(.029,)*3,n=8,h=5)
