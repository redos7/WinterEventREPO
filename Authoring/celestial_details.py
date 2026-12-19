"""The brass planetarium, model railway, and Moon Halt's ticket office."""
from math import cos, sin, pi, tau
from places import add
from winter_details import egg, tube, bead, loop, bow, swag, cylinder, GILT, SILVER, COPPER
from owlpost import PINE, PAPER, DARK, GOLD, INK, RED, LIT, SNOW, turned
from stargate import NAVY,PEARL

def sparkle(s,f,pos,r,axis=2,m=GILT):
    for i in range(4):
        t=tau*i/4
        a=list(pos)
        a[(axis+1)%3]+=r*cos(t)
        a[(axis+2)%3]+=r*sin(t)
        s.log(m,f,pos,a,.079*r,5,m)
    bead(s,f,m,pos,.239*r,6)

def heavens(s,f,p,axis,span,h,number):
    """Scatter fine four-point stars without placing marks on the orbit tracks."""
    for j in range(number):
        u=list(p)
        u[2-axis]=span*.959*sin(j*4.161)+p[2-axis]
        u[1]+=h*.935*cos(j*1.417)
        if j%6==1:
            sparkle(s,f,u,.031+.032*abs(cos(j)),axis,PEARL)
        else:bead(s,f,'Mint glass' if j%3 else LIT,u,.006+.005*abs(sin(j)),6)

def sun(s,f,p,r):
    egg(s,f,'Celestial',p,(r,)*3,n=22,h=14)
    for i in range(16):
        a=i*tau/16
        def q(b):return add(p,(b*r*sin(a),b*r*cos(a),0))
        s.log(GILT,f,q(.913),q(1.45 if i%2 else 1.63),.009,6,LIT)
        bead(s,f,LIT,q(1.44 if i%2 else 1.62),.011,6)
    loop(s,f,LIT,p,r*1.103,.008,2,36)

def observatory_trim(s,f,hoops,door,centre):
    x,y,z=centre
    # Mark the eight detents with cut gemstones and the northern bearing with twin gold arrows.
    for i in range(8):
        a=tau*i/8
        bead(hoops,f,'Mint glass' if i==0 else GILT,(.962*sin(a),.962*cos(a),-.011),.027)
        for j in range(1,5):
            t=a+j*tau/40
            bead(hoops,f,'Frosted silver',(.989*sin(t),.989*cos(t),-.002),.009,6)
    for r in (1.047,1.082):
        loop(s,f,GOLD,(x+.029,y,z),r,.013,0,64)
    for j in range(101):
        a=tau*j*.3819
        r=.235+.74*((.3234*j)%1)
        if min(abs(r-t) for t in (.34,.604,.88))<.038:continue
        point=(x+.016,y+r*sin(a),z+r*cos(a))
        if j%8==0:sparkle(s,f,point,.033,0,PEARL)
        else:bead(s,f,'Icicle' if j%3 else PEARL,point,.008,6)
    # A separate lunar calendar faces the reading desk. Keep the eight
    # positions on the playable face clear of the phase illustrations.
    rear=(x+.201,y,z)
    cylinder(s,f,rear,(1,0,0),1.07,.034,GOLD,'Starlit',64)
    for r in (1.098,1.012,.704,.655):
        loop(s,f,GOLD,(x+.222,y,z),r,.013,0,56)
    for j in range(12):
        a=tau*j/12
        def back(r,angle=a):return (x+.248,y+r*cos(angle),z+r*sin(angle))
        # A brass astrolabe with a ring of stars and a crescent moon.
        sparkle(s,f,back(.858),.107 if j%3==0 else .068,0,PEARL if j%3==0 else GILT)
        for k in (1,2,3):
            bead(s,f,GOLD,back(.969,a+k*tau/48),.013,6)
        for k in (-1,1):
            s.log(GILT,f,back(.506 if j%2 else .65),back(.358,a+k*tau/24),.01,6,GOLD)
    cylinder(s,f,(x+.249,y,z),(1,0,0),.314,.046,GOLD,PEARL,48)
    cylinder(s,f,(x+.28,y+.061,z+.069),(1,0,0),.261,.029,NAVY,NAVY,48)
    sparkle(s,f,(x+.304,y+.083,z+.086),.115,0,GILT)
    # Rose compass on the stone floor and enamel inlay around the instrument stand.
    for r in (.76,1.097,1.702,1.957):
        loop(s,f,GOLD,(x,-3.628,z),r,.009,1,64)
    for j in range(16):
        t=tau*j/16
        def ground(a,r):return (x+r*cos(a),-3.617,z+r*sin(a))
        for d in (-1,1):
            s.plank(GILT if j%2 else COPPER,f,ground(t+d*.09,.906),ground(t,1.158 if j%2 else 1.535),.022,.011)
        bead(s,f,'Mint glass' if j%4==0 else GOLD,ground(t,1.691),.021)
    for k in (-1,1):
        for j in range(6):
            r=.836+j*.031
            cylinder(door,f,(k*(.824-.093*j),r,-.112),(0,0,1),.026,.037,GOLD,PEARL,n=8)
        for h in (-.974,.974):
            sparkle(door,f,(.734*k,h,-.135),.096)
            door.box(GOLD,f,(0,h,-.11),(1.063,.013,.026))
    # Mouldings on the crystal beds, gilded ribs and a vaulted starry ceiling.
    for k in (-1,1):
        for a,b in ([(1.635,3.295),(5.585,6.725)] if k>0 else [(1.635,6.725)]):
            for h in (-2.726,-3.51):s.box(GOLD,f,((a+b)/2,h,z+k*1.923),(b-a,.044,.054))
            for j in range(round((b-a)/.415)):
                u=a+.209+.407*j
                s.box(PINE,f,(u,-3.12,z+k*1.939),(.359,.633,.066))
                sparkle(s,f,(u,-3.121,z+1.889*k),.123,2,'Gilt')
    for j in range(5):
        u=2.027+j*1.086
        for k in (-1,1):
            s.plank(GOLD,f,(u,-1.121,z+k*1.792),(u,-1.481,z+k*2.307),.063,.057)
        s.box('Night steel',f,(u,-1.112,z),(.089,.036,3.581))
    for j in range(5):
        v=z-.978+j*.092
        for h in (-2.568,-2.38):s.box(GOLD,f,(6.393,h,v),(.021,.027,.079))
        s.box('Cream',f,(6.389,-2.471,v),(.012,.093,.041))
    for i in range(3):
        s.box('Tanned leather' if i%2 else NAVY,f,(6.432,-2.663+i*.073,z+.501),(.413,.068,.294),turn=4*i)
        s.box('Cream',f,(6.413,-2.662+i*.073,z+.501),(.392,.039,.295),turn=4*i)

def miniature_train(s,f,engine):
    for k in (-1,1):
        for z in (-.18,0,.18):
            cylinder(s,f,(k*.145,.067,z),(1,0,0),.061,.013,'Night steel',n=16)
            loop(s,f,GILT,(k*.157,.067,z),.055,.006,0,16)
            for i in range(6):
                t=tau*i/6
                s.log(RED,f,(k*.155,.067,z),(k*.155,.067+.05*sin(t),z+.05*cos(t)),.006,5,GOLD)
            cylinder(s,f,(k*.158,.067,z),(1,0,0),.016,.021,GOLD,n=10)
        s.box(SILVER,f,(k*.168,.049,0),(.013,.018,.381))
        s.box(GILT,f,(k*.132,.127,0),(.023,.019,.544))
        if engine:
            for z in (-.219,-.169,-.118):s.box(GILT,f,(k*.137,.292,z),(.018,.106,.009))
            for h in (.208,.354,.387):s.box(GILT,f,(k*.128,h,-.165),(.025,.011,.214))
            s.log(GOLD,f,(k*.12,.201,-.061),(k*.12,.201,.225),.011,7,GOLD)
            s.box(RED,f,(k*.067,.097,.297),(.129,.061,.035))
            bead(s,f,SILVER,(k*.085,.097,.321),.021)
        else:
            for i in range(4):
                s.box('Cream trim',f,(k*.131,.247,-.184+i*.123),(.011,.098,.01))
            for h in (.194,.296):s.box(GOLD,f,(k*.125,h,0),(.022,.011,.508))
            s.box('Chestnut',f,(0,.213,k*.263),(.115,.179,.016))
            s.box(LIT,f,(0,.244,k*.276),(.073,.088,.013))
            for j in range(6):bead(s,f,GOLD,(k*.137,.157,-.211+.084*j),.008,6)
    if engine:
        for y in (.35,.387,.424):loop(s,f,GILT,(0,y,.133),.049,.004,1,14)
        loop(s,f,GILT,(0,.228,.293),.061,.009,2,20)
        egg(s,f,LIT,(0,.228,.298),(.047,.047,.024))
        egg(s,f,SNOW,(0,.416,-.171),(.157,.021,.121))

def tiny_house(s,f,a,y,b,w,h):
    for k in (-1,1):
        # Roof drifts, separately lit panes and a door visible from either aisle.
        for j in range(5):
            u=k*(j+.5)*w*.125
            egg(s,f,SNOW,(a+u,y+h+.23-.043*j,b-.281),(.059,.035,.042),-32*k,n=8,h=4)
        for d in (-1,1):
            s.box('Cream trim',f,(a+k*.121,y+h*.611,b+.245*d),(.111,.012,.018))
            s.box('Chestnut',f,(a+k*.121,y+h*.624-.077,b+.248*d),(.133,.011,.034))
            s.box('Cream trim',f,(a+k*(w*.5+.017),y+h*.62,b),(.016,.012,.117))
            s.box(GOLD,f,(a+k*(w*.5+.017),y+h*.607,b),(.016,.125,.015))
        s.box('Chestnut',f,(a,y+.092,b+.24*k),(.094,.184,.016))
        bead(s,f,GILT,(a+.031,y+.079,b+.25*k),.008)
        egg(s,f,SNOW,(a+.143*k,y+.02,b-.235),(.103,.044,.065),n=8,h=4)
    s.box('Stove brick',f,(a-.107,y+h+.253,b+.122),(.11,.151,.094))
    s.box(SNOW,f,(a-.107,y+h+.34,b+.122),(.123,.031,.113))

def rail_trim(s,f,x,y,z):
    heavens(s,f,(x,-2.339,-13.583),2,3.03,1.151,84)
    for k in (-1,1):
        swag(s,f,(x+k*.847,-1.26,-13.73),(x+k*2.96,-1.26,-13.73),.279,.83,14)
        bow(s,f,(x+k*1.887,-1.567,-13.83),.123)
        for i in range(4):
            u=x+k*(1.247+i*.522)
            egg(s,f,SNOW,(u,-3.122,-13.707),(.473,.097,.216),n=8,h=5)
        for j in range(3):
            u=x+k*.78+(j-1)*.138
            s.box('Gilt',f,(u,y+.09,z-1.797),(.015,.021,.019))
            bead(s,f,GILT,(u,y+.092,z-1.54),.013,6)
    for i in range(3):
        u=x+2.831
        s.box('Tanned leather' if i%2 else PINE,f,(u,-2.759+.055*i,z-.526),(.362,.056,.266),turn=7*i-9)
        s.box(PAPER,f,(u-.012,-2.764+.055*i,z-.526),(.367,.031,.251),turn=7*i-9)
    for i in range(18):
        a=tau*i/18
        if i in (0,1,17):continue
        bead(s,f,'Mint glass' if i%2 else LIT,(x+1.621*sin(a),y-.067,z+1.621*cos(a)),.021,7)


def platform_trim(s,f,z):
    # The platform clock has a seconds track, enamel frame and raised escutcheons.
    for r,m in [(.305,GILT),(.449,COPPER),(.496,GILT),(.542,GOLD)]:
        loop(s,f,m,(-2.951,-1.931,z),r,.009,0,60)
    for i in range(60):
        a=tau*i/60
        if i%5:
            s.log(GOLD,f,(-2.948,-1.931+.409*cos(a),z+.409*sin(a)),
                  (-2.948,-1.931+.438*cos(a),z+.438*sin(a)),.006,5,GOLD)
        else:bead(s,f,GILT,(-2.945,-1.931+.479*cos(a),z+.479*sin(a)),.017)
    for k in (-1,1):
        v=z+k*.567
        for h in (-2.583,-1.323):
            sparkle(s,f,(-3.056,h,v),.061,0)
        for j in range(3):
            d=z+k*(1.021+.698*j)
            # Clipped corners on the counter panels, and sash bars on the windows.
            for a in (-1,1):
                for b in (-1,1):
                    s.log(GOLD,f,(-3.034,-3.214+.22*a,d+b*.158),(-3.034,-3.214+.149*a,d+b*.234),.012,6,GOLD)
                s.box('Cream trim',f,(-3.283,-2.082,d+.119*a),(.066,.95,.022))
            s.box('Cream trim',f,(-3.273,-1.824,d),(.062,.022,.635))
            cylinder(s,f,(-2.987,-3.214,d),(1,0,0),.071,.029,'Night steel',GOLD,n=18)
            bead(s,f,'Cranberry',(-2.963,-3.214,d),.03)
        for i in range(10):
            d=z+k*(.731+.226*i)
            egg(s,f,SNOW,(-2.846,-1.311,d),(.114,.071+.025*sin(i*1.84),.185),n=8,h=5)
        swag(s,f,(-2.774,-1.401,z+.782*k),(-2.774,-1.401,z+2.685*k),.131,.87,16)
        bow(s,f,(-2.673,-1.565,z+1.718*k),.116)
        for d in (.672,1.386,2.09,2.775):
            for h in (-1.652,-2.061,-2.544):
                s.box(GOLD,f,(-3.319,h,z+k*d),(.269,.049,.167))
    # A padded seat, a ribbon bow on the parcel, and plates at the feet.
    for j in range(3):
        u=-1.941+.616*j
        s.box('Wool',f,(u,-2.864,z-2.613),(.596,.398,.066))
        for k in (-1,1):
            bead(s,f,GOLD,(u+k*.151,-2.846,z-2.568),.017)
            s.box('Tanned leather',f,(u+k*.287,-2.855,z-2.571),(.019,.377,.021))
    bow(s,f,(-1.628,-2.769,z-2.413),.093)
    s.box('Cream',f,(-1.51,-2.942,z-2.232),(.091,.086,.016))
    bead(s,f,'Cranberry',(-1.511,-2.93,z-2.221),.023)
    # Two travel cases with leather piping, brass corners and hanging luggage labels.
    for i in range(2):
        x,y,d=.615+i*.047,-3.438+i*.387,z+2.323
        for k in (-1,1):
            for j in (-1,1):
                s.box('Cocoa',f,(x+.341*k,y+.141*j,d),(.018,.029,.955))
                for h in (-1,1):
                    egg(s,f,GOLD,(x+.324*k,y+.151*j,d+.45*h),(.047,.052,.051),n=8,h=5)
            s.box('Cocoa',f,(x,y+.157,d+.271*k),(.704,.074,.051))
            s.box('Tanned leather',f,(x-.344,y,d+.271*k),(.034,.361,.048))
            s.box(GOLD,f,(x-.363,y-.034,d+k*.267),(.028,.083,.096))
            bead(s,f,'Night steel',(x-.381,y-.039,d+.269*k),.019)
        tube(s,f,'Cocoa',[(x-.347,y+.064,d-.112),(x-.425,y+.064,d-.112),
             (x-.442,y+.061,d-.079),(x-.442,y+.064,d+.079),(x-.425,y+.064,d+.112),(x-.347,y+.064,d+.112)],.019,8)
        s.box('Cream',f,(x-.41,y-.032,d-.111),(.019,.153,.117))
        cylinder(s,f,(x-.422,y-.046,d-.111),(1,0,0),.033,.015,RED,n=12)
    for j in range(4):
        u=-3.26
        v=z-1.14
        s.box((PAPER,'OakLight','Cream','Tanned leather')[j],f,(u,-2.68+.041*j,v),(.281,.04,.397),turn=j*4-7)
    s.box('Ribbon',f,(-3.256,-2.613,z-1.14),(.041,.194,.435))
    s.box('Ribbon',f,(-3.256,-2.613,z-1.14),(.341,.186,.04))
    lantern_pos=(-3.249,-2.647,z+1.136)
    cylinder(s,f,lantern_pos,(0,1,0),.124,.093,NAVY,GOLD)
    egg(s,f,GOLD,add(lantern_pos,(0,.051,0)),(.1,.124,.101))
    bead(s,f,'Ruby',add(lantern_pos,(0,.179,0)),.032)
    heavens(s,f,(-5.283,-2.207,z),0,2.684,.947,66)
    for x in (-1.76,-.517):
        s.box('Starlit',f,(x,-1.956,z-2.874),(.926,.93,.055))
        for k in (-1,1):
            s.box(GOLD,f,(x+.473*k,-1.956,z-2.845),(.031,.986,.041))
            s.box(GOLD,f,(x,-1.956+.473*k,z-2.845),(.971,.031,.041))
        heavens(s,f,(x,-1.956,z-2.837),2,.421,.401,21)
        loop(s,f,GOLD,(x,-1.956,z-2.815),.311,.009,2,30)
        sparkle(s,f,(x,-1.956,z-2.801),.201,2,PEARL)

def ticket_trim(s,f,i):
    for k in (-1,1):
        for d in (-1,1):
            s.box('Tanned leather',f,(k*.17,.009,d*.063),(.006,.004,.052))
        s.box('Copper',f,(0,.009,.083*k),(.332,.005,.005))
    for j in range(7):
        s.box('Night steel',f,(-.002,.011,-.068+j*.022),(.004,.003,.008))
    for j in range(i+1):
        bead(s,f,'Ruby',(.042+j*.034,.009,-.065),.01,7)
    loop(s,f,GOLD,(-.066,.014,0),.054,.004,1,20)
    sparkle(s,f,(-.05,.018,.008),.016,1,'Ruby')

def controls(lever,bell,f):
    for k in (-1,1):
        for z in (.038,.073):
            loop(lever,f,GILT,(0,.246,z*k),.064,.006,2,18)
        cylinder(lever,f,(0,.246,.116*k),(0,0,1),.027,.02,GOLD,PEARL,14)
    for y in (.031,.118,.151):cylinder(lever,f,(0,y,0),(0,1,0),.034,.013,'Night steel',n=12)
    for y,r in [(-.163,.142),(-.145,.141),(-.071,.102),(-.051,.094),(-.011,.078)]:
        loop(bell,f,GILT,(0,y,0),r,.007,1,23)
    for j in range(12):
        a=tau*j/12
        egg(bell,f,'Cranberry' if j%2 else 'Mint glass',(.106*cos(a),-.094,.106*sin(a)),(.009,.015,.009),n=7,h=4)

def press(s,f):
    for y,r in [(.036,.102),(.101,.059),(.15,.049),(.196,.079)]:
        loop(s,f,GILT,(0,y,0),r,.006,1,18)
    egg(s,f,'Cranberry',(0,.221,0),(.086,.057,.086))
    cylinder(s,f,(0,.273,0),(0,1,0),.037,.012,GOLD,n=16)
    sparkle(s,f,(0,.282,0),.025,1,'Cream')
    for k in (-1,1):
        for d in (-1,1):
            bead(s,f,'Night steel',(.097*k,.016,.106*d),.012,6)
