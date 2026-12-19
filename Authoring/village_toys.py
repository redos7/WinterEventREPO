"""The enamel songbirds and the skaters of the midnight village."""
from math import sin, cos, tau, pi, radians
from places import Shape, draw_parts, norm, r3, add, sub, cross, mul
from owlpost import GOLD, PINE, RED, LIT, turned
from stargate import NAVY, PEARL

IVORY='Porcelain cream'
GILT='Gilt'
EYE='Owl pupil'


def egg(s,f,m,p,r,tilt=0,yaw=0,n=12,h=7):
    """Indexed ellipsoid with analytic normals, pitched in profile then turned."""
    c,b=cos(radians(tilt)),sin(radians(tilt))
    a,d=cos(radians(yaw)),sin(radians(yaw))
    def move(x,y,z):
        u=x*c-y*b
        return (u*a+z*d,y*c+x*b,z*a-u*d)
    q=s.part(m)
    start=len(q['v'])
    for j in range(h+1):
        lat=pi*(j/h-.5)
        for i in range(n):
            ang=tau*i/n
            x,y,z=cos(lat)*cos(ang),sin(lat),cos(lat)*sin(ang)
            q['v'].append(r3(f.p(add(p,move(x*r[0],y*r[1],z*r[2])))))
            q['n'].append(r3(f.d(norm(move(x/r[0],y/r[1],z/r[2])))))
            q['uv'].append([0,0])
            if j:
                u=start+(j-1)*n+i
                v=start+(j-1)*n+(i+1)%n
                if j>1:q['t'].append([u,u+n,v])
                if j<h:q['t'].append([v,u+n,v+n])


def tube(s,f,col,path,width,n=7,loop=False):
    """Parallel-transport a profile along the centre of a key, a cord or a tail."""
    q=s.part(col)
    axis=(0,0,1)
    count=len(path)
    for j,p in enumerate(path):
        t=norm(sub(path[(j+1)%count if loop else min(j+1,count-1)],path[j-1 if j or loop else 0]))
        if abs(sum(a*b for a,b in zip(t,axis)))>.999:axis=(0,1,0)
        side=norm(cross(t,axis))
        axis=cross(side,t)
        w=width[j] if isinstance(width,list) else width
        base=len(q['v'])
        for i in range(n):
            a=i*tau/n
            v=add(mul(axis,cos(a)),mul(side,sin(a)))
            q['v'].append(r3(f.p(add(p,mul(v,w)))))
            q['n'].append(r3(f.d(v)))
            q['uv'].append([0,0])
            if j or loop:
                a,b=base+i,base+(i+1)%n
                prev=-n if j else (count-1)*n
                q['t'].extend([[a+prev,b+prev,a],[b+prev,b,a]])


def bird(f,i):
    s=Shape()
    coat=('Cranberry','Aurora blue','Spring enamel')[i]
    flight=('Ribbon',NAVY,'Evergreen')[i]
    def part(m,p,r,tilt=0,yaw=0,n=12,h=7):
        egg(s,f,m,p,r,tilt,yaw,n,h)
    def stud(m,p,r):
        part(m,p,(r,)*3,n=9,h=5)
    part(coat,(-.003,.025,0),(.251,.198,.192),7,n=20,h=13)
    part(IVORY,(.083,.004,0),(.184,.164,.174),6,n=18,h=10)
    part(coat,(.136,.199,0),(.177,.173,.176),n=20,h=13)
    part(IVORY,(.212,.163,0),(.112,.116,.148),n=16,h=9)
    for k in (-1,0,1):
        part(flight,(-.303,.119+.031*(k==0),.065*k),(.167,.037,.055),-32-9*(k==0),13*k)
        part(coat,(-.312,.138+.032*(k==0),.065*k),(.158,.029,.048),-32-9*(k==0),13*k)
    for k in (-1,1):
        part(IVORY,(.228,.207,.102*k),(.108,.096,.063),0,46*k,n=16,h=9)
        part(EYE,(.277,.222,.146*k),(.038,.044,.022),0,46*k)
        stud(PEARL,(.289,.239,.162*k),.011)
        stud(PEARL,(.301,.211,.149*k),.005)
        part('Peach',(.239,.16,.161*k),(.031,.016,.009),-8,46*k,n=9,h=5)
        part(flight,(-.076,.037,k*.164),(.161,.098,.049),-20)
        for j in range(3):
            part(coat if j!=1 else flight,(-.139+j*.029,.091-.048*j,k*(.188+.009*j)),
                 (.125-.013*j,.034,.023),-24+j*7,-9*k)
        part(GILT,(-.014,.054,.213*k),(.046,.026,.012),-22)
        stud(GOLD,(-.006,.056,.224*k),.013)
        s.log(GOLD,f,(-.008,-.111,k*.074),(-.008,-.199,k*.074),.016,9,GOLD)
        part(GILT,(.013,-.19,k*.074),(.057,.019,.032),10)
    part('Brioche',(.329,.159,0),(.058,.022,.047),7)
    part(GILT,(.333,.181,0),(.063,.027,.053),-5)
    # Finger key with a turned brass socket.
    for y,r,l,m in [(.131,.038,.097,GOLD),(.227,.026,.021,GILT),(.245,.013,.112,GOLD)]:
        s.log(m,f,(-.153,y,0),(-.153,y+l,0),r,12,m)
    for k in (-1,1):
        tube(s,f,GILT,[(-.153+.058*k+.056*sin(a*tau/18),.364+.057*cos(a*tau/18),0) for a in range(18)],.013,8,True)
    stud(GOLD,(-.153,.33,0),.023)
    if i==0:
        part(IVORY,(.113,.347,0),(.122,.048,.125),8)
        for j in range(5):
            a=j*tau/5
            part('Glaze',(.095+.069*sin(a),.395+.011*sin(a),.069*cos(a)),(.076,.063,.076),n=10)
        part('Glaze',(.095,.428,0),(.086,.061,.086))
    elif i==1:
        for y,l,r,m in [(.333,.024,.142,NAVY),(.351,.114,.098,NAVY),(.356,.031,.102,'Ribbon'),(.455,.012,.104,GILT)]:
            s.log(m,f,(.123,y,0),(.123,y+l,0),r,24,m)
        for k in (-1,1):stud(GILT,(.128,.37,k*.104),.018)
    else:
        part(NAVY,(.2,.341,0),(.146,.017,.142),-6)
        part('Evergreen',(.124,.369,0),(.144,.059,.14),-7)
        part(GOLD,(.137,.345,0),(.136,.013,.139),-5)
        part(GILT,(.258,.37,0),(.011,.027,.025))
    return draw_parts(s)

def foxes(f):
    s=Shape()
    for y,l,r,m in [(-.063,.051,.747,GOLD),(-.019,.02,.711,'Crystal glass'),(-.003,.009,.674,'Moonlit ice')]:
        s.log(m,f,(0,y,0),(0,y+l,0),r,48,m)
    for k in (-1,1):
        fur='Fox fur' if k>0 else 'Cream'
        scarf='Evergreen' if k>0 else 'Ribbon'
        def p(x,y,z=0):return k*x,y,k*z
        def part(m,x,y,z,r,tilt=0,yaw=0,n=12,h=7):
            egg(s,f,m,p(x,y,z),r,tilt*k,yaw,n,h)
        def dot(m,x,y,z,r):
            part(m,x,y,z,(r,)*3,n=9,h=5)
        # A curving brush, the two tips trailing the waltz in the same direction.
        tail=[p(*a) for a in [(.39,.254,0),(.463,.236,-.063),(.54,.237,-.104),(.593,.287,-.144),
                              (.63,.359,-.174),(.644,.424,-.179),(.626,.487,-.194),(.598,.534,-.208),(.575,.588,-.244)]]
        tube(s,f,fur,tail[:6],[.03,.074,.098,.12,.115,.095],12)
        tube(s,f,IVORY,tail[4:],[.104,.097,.077,.043,.001],12)
        part(fur,.389,.374,0,(.158,.239,.151),10,n=16,h=10)
        part(scarf,.38,.464,0,(.169,.176,.165),10,n=16,h=9)
        part(IVORY,.255,.469,0,(.066,.14,.109),-14)
        for y in (.39,.463,.52):dot(GOLD,.194,y,0,.019)
        for d in (-1,1):
            x=.397+.075*d
            z=.083*d
            part('Cocoa',x-.037*d,.189,z,(.052,.125,.056),21*d)
            part('Ink',x-.018,.092,z,(.104,.06,.063),-12)
            part('Cocoa',x,.133,z,(.065,.043,.062))
            part(IVORY,x,.16,z,(.068,.022,.067))
            tube(s,f,PEARL,[p(x+u,h,z) for u,h in [(.074,.046),(.064,.024),(-.094,.024),(-.124,.039),(-.13,.066)]],.012,6)
            for a in (-.079,.051):s.log(GOLD,f,p(x+a,.028,z),p(x+a,.068,z),.011,7,GOLD)
            part(scarf,.221,.469,.127*d,(.157,.058,.059),14,n=14)
            part(GILT,.113,.444,.127*d,(.021,.06,.061),14)
            part('Cocoa',.058,.434,.126*d,(.067,.049,.047),12)
            dot('Cocoa',.057,.464,.112*d,.026)
        part(scarf,.369,.601,0,(.197,.073,.181),-4,n=18)
        part(scarf,.36,.568,0,(.201,.048,.178),7,n=16)
        part(GILT,.356,.559,0,(.201,.019,.177),7,n=16)
        # Split embroidered scarf ends.
        for j in range(2):
            for u in range(7):
                def ribbon(v):
                    a=v/7
                    return p(.471+.201*a,.575-.103*a+.035*sin(tau*a)-j*.06,-.086-a*(.259-.084*j))
                s.plank(GILT if u==5 else scarf,f,ribbon(u),ribbon(u+1),.073,.027)
        part(fur,.367,.788,0,(.232,.198,.207),n=22,h=14)
        for d in (-1,1):
            # Outlined ears with inset pink velvet.
            for m,u,r,h in [('Cocoa',.416,.111,.231),(fur,.394,.101,.206),('Peach',.343,.067,.143)]:
                turned(s,f,p(u,.894,d*.122),[(0,r*.81,r,0,0),(.29*h,r*.781,r*.868,.016*k,.018*k*d),
                    (.81*h,r*.253,r*.337,.051*k,.052*k*d),(h,0,0,.061*k,.067*k*d)],12,m)
            part(IVORY,.301,.734,.136*d,(.154,.079,.082),8,-d*27,n=16)
            part(IVORY,.213,.727,.058*d,(.106,.078,.096),-3)
            part(EYE,.188,.818,.139*d,(.024,.039,.028),0,32*d)
            dot(PEARL,.173,.832,.155*d,.009)
            part('Peach',.211,.759,.182*d,(.032,.015,.014),-9,25*d)
            part(IVORY,.228,.88,.123*d,(.034,.013,.018),-25,26*d)
        part(IVORY,.165,.743,0,(.132,.066,.086),-4)
        part(EYE,.048,.768,0,(.037,.029,.039),6)
        dot(PEARL,.022,.78,.013,.007)
        part(fur,.298,.957,0,(.089,.039,.061),-24)
    return draw_parts(s)


def request_bell(f):
    s=Shape()
    turned(s,f,(0,0,0),[(y,r,r,0,0) for y,r in [(-.311,.161),(-.294,.168),(-.279,.164),
           (-.27,.149),(-.249,.129),(-.218,.113),(-.174,.099),(-.113,.092),(-.092,.085),
           (-.077,.068),(-.065,.032),(-.059,0)]],32,lambda j,k: GILT if k in (1,8) else GOLD)
    for y,r in [(-.252,.137),(-.139,.1),(-.119,.097),(-.092,.09),(-.061,.036)]:
        s.log(GILT,f,(0,y,0),(0,y+.01,0),r,32,GILT)
    s.log('Cocoa',f,(0,-.309,0),(0,-.312,0),.145,32,'Cocoa')
    s.log(GOLD,f,(0,.025,0),(0,-.337,0),.022,10,GOLD)
    egg(s,f,GILT,(0,-.335,0),(.047,.057,.047))
    for j in range(2):
        tube(s,f,'Ribbon' if j else IVORY,[(.009*sin(i*.47+j*pi),-.357-.005*i,.009*cos(i*.47+j*pi)) for i in range(46)],.011,6)
    tube(s,f,GILT,[(.067*sin(i*tau/24),-.66+.082*cos(i*tau/24),0) for i in range(24)],.013,8,True)
    for k in (-1,1):
        egg(s,f,'Ribbon',(.057*k,-.573,0),(.066,.042,.023),20*k)
        egg(s,f,RED,(.039*k,-.612,.014),(.019,.072,.013),29*k)
    egg(s,f,GILT,(0,-.582,.019),(.029,.027,.022))
    for j in range(10):
        a=j*tau/10
        egg(s,f,LIT,(.106*sin(a),-.194,.106*cos(a)),(.012,.029,.012),n=7,h=4)
    return s
