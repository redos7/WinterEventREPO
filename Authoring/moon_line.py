"""The tabletop turnout, hidden Moon Halt and the station beyond the mural."""
from math import sin, cos, pi, tau
from places import Shape, draw_parts
from owlpost import GOLD, INK, DARK, PINE, LIT, RED, PAPER, turned, oval, light, letter, lantern
from stargate import NAVY, ICE, PEARL, SNOW

POSTCARD = ('Кузьма,\n\nТы говорил, что у игрушечного поезда не бывает настоящих пассажиров. '
            'А я сохранила оба билета до Луны.\n\nОдин твой. Второй оставь у окна. '
            'Я приду, когда часы пробьют двенадцать.\n\nВаря')
BLUE = 'Post blue'
GREEN = 'Signal green'
RADIUS, CURVE, LEAD = 1.37, 1.02, 1.06


def branch(side, distance, offset=0):
    # Side -1 is the facing turnout. Side +1 is the trailing turnout.
    # Use the same tangent lines and quarter circles as the train bogies.
    arc = min(pi/2, max(0, (distance-LEAD)/CURVE))
    run = max(0,distance-LEAD-CURVE*pi/2)
    x = RADIUS-CURVE+(CURVE+offset)*cos(arc)-run
    z = min(LEAD,distance)+(CURVE+offset)*sin(arc)
    return side*x,z,arc


def moon_line(p,block,x,y,z):
    s,f=p.shape,p.F
    data = p.route['miniature'] = dict(radius=RADIUS,curve=CURVE,lead=LEAD)
    lock = p.route['lock']['stars']['line'] = dict(
        lever=[x-.78,y+.13,z-1.68], bell=[x+.78,y+.33,z-1.68],
        wall=[1.16,-2.38,z], size=[.2,2.58,2.24],travel=2.74)
    # The mountain shelf reaches the back wall. Keep the two side aisles open.
    p.solid('station annex',(x,-3.155,z+1.48),(3.3,.99,2.96))
    s.box(PINE,f,(x,-3.286,z+1.48),(3.217,.728,2.96))
    for h,w,m in [(-.71,3.229,GOLD),(-.46,3.23,INK),(-.152,3.258,GOLD),
                  (-.109,3.28,DARK),(-.054,3.256,'Down')]:
        s.box(m,f,(x,y+h,z+1.48),(w,.06,2.94))
    half=LEAD+CURVE*pi/2+RADIUS-CURVE
    for side in (-1,1):
        for width in (-.093,.093):
            def rail(d):
                u,v,_=branch(side,d,width)
                return x+u,y+.02,z+v
            for i in range(32):
                s.log(GOLD,f,rail(half*i/32),rail(half*(i+1)/32),.016,5,GOLD)
        for i in range(3,21):
            u,v,a=branch(side,half*(i-.48)/20)
            s.box(DARK,f,(x+u,y,z+v),(.326,.04,.069),turn=-side*a*180/pi)
        # Two moveable switch tongues point along the selected pair of rails.
        for j in range(4):
            s.box(DARK,f,(x+side*1.338,y-.005,z+.062+j*.101),(.402,.036,.052))
        for j in range(5):
            oval(s,f,SNOW,(x+side*(.97+.144*cos(j)),y-.025,z+1.263+j*.098),(.153,.102,.105),sides=6)
    blade=Shape()
    for dx in (-.094,.094):
        blade.log('Orbit brass',f,(dx,.028,0),(dx,.028,.492),.014,6,GOLD)
    blade.box(INK,f,(0,.01,.402),(.245,.021,.036))
    data['blade']=draw_parts(blade)
    # Raised station facade and a short platform under the great moon.
    depot=Shape()
    data['platform']=[x,y-.02,z+2.571]
    for h,w,d,m in [(0,2.641,.642,INK),(.051,2.638,.602,GOLD),(.079,2.635,.582,DARK)]:
        depot.box(m,f,(0,h,0),(w,.054,d))
    for i in range(17):
        depot.box(PAPER,f,((i-8)*.15,.113,-.253),(.078,.018,.045))
    for k in (-1,1):
        depot.box(PINE,f,(k*.795,.355,.021),(.948,.487,.356))
        for j in range(3):
            dx=k*(.531+j*.266)
            depot.box(GOLD,f,(dx,.356,-.168),(.19,.326,.035))
            depot.box(LIT,f,(dx,.356,-.193),(.159,.278,.024))
            depot.box(INK,f,(dx,.39,-.211),(.158,.023,.012))
        depot.box(BLUE,f,(k*.784,.597,0),(1.114,.087,.49),top=SNOW)
        depot.box(SNOW,f,(k*.784,.656,0),(1.12,.042,.501))
    depot.box(RED,f,(0,.426,0),(.777,.63,.396))
    for k in (-1,1):
        depot.box(GOLD,f,(k*.341,.444,-.212),(.041,.669,.054))
        depot.plank(SNOW,f,(0,.988,0),(k*.494,.677,0),.579,.085)
        depot.box(DARK,f,(k*.086,.295,-.211),(.166,.36,.024))
        depot.box(LIT,f,(k*.086,.352,-.232),(.113,.138,.017))
    for i in range(4):
        depot.box(RED,f,(0,.752+.061*i,0),(.649-.162*i,.067,.389))
    for r,d,m in [(.154,-.224,GOLD),(.126,-.244,NAVY),(.093,-.263,PEARL)]:
        depot.log(m,f,(0,.708,d+.03),(0,.708,d),r,20,m)
    depot.log(NAVY,f,(.032,.729,-.26),(.032,.729,-.268),.079,18,NAVY)
    for k in (-1,1):
        for i in range(5):
            depot.box(GOLD,f,(k*(.441+.192*i),.515,-.211),(.021,.051,.032))
            oval(depot,f,LIT,(k*(.441+.192*i),.549,-.222),(.024,.025,.023),sides=5)
        for i in range(3):
            depot.box(INK,f,(k*(.531+.266*i),.359,-.212),(.017,.291,.013))
    data['depot']=draw_parts(depot)
    # The lever and departure bell are mounted on two small enamel consoles.
    for k in (-1,1):
        a=x+.78*k
        p.solid('control pedestal',(a,y-.285,z-1.655),(.475,.74,.371))
        for m,h,w,depth in [(INK,-.553,.439,.151),(GOLD,-.48,.452,.042),(PINE,-.236,.419,.473),
                            (GOLD,.012,.494,.047),(NAVY,.055,.452,.057)]:
            s.box(m,f,(a,y+h,z-1.648),(w,depth,.359))
        s.box(GOLD,f,(a,y-.221,z-1.838),(.354,.29,.021))
        s.box(NAVY,f,(a,y-.221,z-1.853),(.334,.27,.02))
        # A fork and a bell in ivory inlay face the aisle.
        if k<0:
            for j in (-1,1):
                s.log(PAPER,f,(a,y-.235,z-1.87),(a+j*.102,y-.129,z-1.87),.015,5,PAPER)
            s.log(PAPER,f,(a,y-.325,z-1.87),(a,y-.221,z-1.87),.015,5,PAPER)
        else:
            turned(s,f,(a,y-.287,z-1.869),[(0,.106,.017,0,0),(.048,.071,.017,0,0),(.139,.052,.013,0,0),(.172,0,0,0,0)],9,PAPER)
            oval(s,f,GOLD,(a,y-.303,z-1.875),(.033,)*3,sides=6)
    a,b,c=lock['lever']
    s.log(GOLD,f,(a,b,c-.069),(a,b,c+.058),.091,12,INK)
    lever=Shape()
    lever.log(GOLD,f,(0,0,0),(0,.264,0),.026,9,GOLD)
    lever.log(RED,f,(0,.246,-.087),(0,.246,.092),.064,12,GOLD)
    oval(lever,f,RED,(0,.246,-.089),(.058,.058,.028))
    a,b,c=lock['bell']
    for k in (-1,1):
        s.log(RED,f,(a+.179*k,b-.259,c),(a+.179*k,b+.054,c),.023,7,GOLD)
    s.log(GOLD,f,(a-.217,b+.044,c),(a+.217,b+.044,c),.031,9,GOLD)
    bell=Shape()
    turned(bell,f,(0,0,0),[(-.181,.139,.139,0,0),(-.144,.14,.14,0,0),(-.111,.105,.105,0,0),
           (-.033,.087,.087,0,0),(.017,.054,.054,0,0),(.047,.03,.03,0,0)],18,GOLD)
    oval(bell,f,LIT,(0,-.19,0),(.044,.052,.044))
    from celestial_details import controls
    controls(lever,bell,f)
    data['handle']=draw_parts(lever)
    data['chime']=draw_parts(bell)
    # Semaphore by the approach, route lamps along the snowy siding.
    data['mast']=[x-1.594,y+.662,z+.663]
    a,b,c=data['mast']
    s.log(INK,f,(a,y,c),(a,b,c),.034,8,GOLD)
    for i in range(4):
        s.log(PAPER,f,(a,y+.08+.142*i,c),(a,y+.143+.142*i,c),.037,8,PAPER)
    arm=Shape()
    arm.box(RED,f,(-.162,0,0),(.379,.089,.042))
    arm.box(PAPER,f,(-.29,0,0),(.06,.094,.045))
    arm.log(INK,f,(0,0,-.056),(0,0,.051),.087,10,GOLD)
    data['arm']=draw_parts(arm)
    for label,m in [('stop','Coals'),('clear',GREEN)]:
        lamp=Shape()
        oval(lamp,f,m,(0,0,-.065),(.059,.059,.033))
        data[label]=draw_parts(lamp)
    markers=Shape()
    for k in (-1,1):
        for i in range(7):
            u,v,_=branch(k,.43+i*.344,.203)
            oval(markers,f,ICE,(x+u,y+.089,z+v),(.025,.061,.025),sides=6)
    data['markers']=draw_parts(markers)
    station(p,block,data)


def station(p,block,data):
    """A human-sized version of the model, through the western mural."""
    s,f=p.shape,p.F
    z=-16.52
    from celestial_details import platform_trim,ticket_trim,press,heavens
    from midnight import fir
    door=Shape()
    door.box(NAVY,f,(0,0,0),(.2,2.58,2.24))
    for k in (-1,1):
        door.box(GOLD,f,(.106,0,k*1.036),(.032,2.48,.039))
        door.box(GOLD,f,(.106,k*1.185,0),(.032,.049,2.103))
    for i in range(36):
        def edge(j,r=.726):return (.123,r*cos(j*tau/36),r*sin(j*tau/36))
        door.log(GOLD,f,edge(i),edge(i+1),.018,5,GOLD)
        if i%3==0:oval(door,f,LIT,edge(i,.63),(.029,.034,.034),sides=6)
    for r,h,d,m,shift in [(.455,0,.126,PEARL,0),(.411,.095,.153,NAVY,.166)]:
        door.log(m,f,(.108,h,shift),(d,h,shift),r,36,m)
    for i in range(4):
        for k in (-1,1):
            door.box(GOLD,f,(.12,k*(.76+.085*i),k*(.746-.086*i)),(.021,.031,.039))
    heavens(door,f,(.113,0,0),0,.985,1.11,72)
    data['mural']=draw_parts(door)
    # The old west wall sits at x=1.16. The sill bridges its full thickness.
    block(p,'moon sill',GOLD,(1.16,-3.77,z),(.2,.24,2.24))
    block(p,'moon floor',INK,(-2.14,-3.77,z),(6.4,.24,5.82))
    block(p,'moon roof',NAVY,(-2.14,-.95,z),(6.4,.3,6.1))
    block(p,'moon backdrop','Starlit',(-5.44,-2.38,z),(.2,2.58,6.18))
    for i in range(25):
        s.box('Chestnut' if i%3 else DARK,f,(.932-.256*i,-3.646,z),(.247,.021,5.82))
    for k in (-1,1):
        if k<0:
            block(p,'moon side','Night pine',(-2.14,-2.38,z+3.01*k),(6.4,2.58,.2))
        else:
            for a,b in [(-5.34,-2.8),(.2,1.06)]:
                block(p,'platform jamb',PINE,((a+b)/2,-2.38,z+3.01),(b-a,2.58,.2))
            # Boarding moves a passenger to a fixed seat. Keep the track pit
            # inaccessible when the train is away, including to crawling players.
            p.solid('platform barrier',(-1.30,-2.38,z+3.01),(3,2.58,.16))
        for x in (.827,-.565,-1.957,-3.349,-4.741):
            if k>0 and -2.81<x<.21:continue
            s.box(DARK,f,(x,-2.381,z+2.81*k),(.154,2.55,.161))
            s.box(GOLD,f,(x,-1.179,z),(.062,.076,5.68))
            s.plank(GOLD,f,(x,-1.779,z+2.702*k),(x,-1.18,z+2.119*k),.055,.072)
            lantern(p,(x,-2.135,z+2.646*k))
        for d in (1.877,2.103):
            s.box(GOLD,f,(-1.68,-3.625,z+d*k),(5.42,.014,.042))
        for i in range(18):
            s.box(PAPER,f,(.764-.301*i,-3.623,z+k*1.994),(.178,.011,.062))
        for i in range(4):
            x=.692-.963*i
            s.box(LIT,f,(x,-3.627,z+k*.918),(.141,.023,.039))
    # A deep blue winter night behind the ticket windows.
    for i in range(63):
        oval(s,f,PEARL if i%4 else ICE,(-5.304,-2.129+.853*sin(i*2.312),z+2.825*cos(i*.992)),(.014,.024,.024),sides=5)
    for i in range(10):
        d=z-2.633+i*.589
        fir(s,f,-4.844,-3.56,d,1.623+.317*sin(i*3.813))
    platform_trim(s,f,z)
    block(p,'moon counter',PINE,(-3.56,-3.216,z),(.92,.862,5.82))
    s.box(DARK,f,(-3.548,-2.755,z),(.995,.099,5.75))
    s.box(GOLD,f,(-3.036,-2.76,z),(.031,.055,5.763))
    for k in (-1,1):
        for d in (.677,1.383,2.09,2.778):
            s.box(RED,f,(-3.382,-2.05,z+d*k),(.326,1.337,.132))
            s.box(GOLD,f,(-3.216,-2.054,z+d*k),(.023,1.31,.047))
        for j in range(3):
            d=z+k*(1.021+.698*j)
            s.box(GOLD,f,(-3.088,-3.214,d),(.062,.616,.596))
            s.box(NAVY,f,(-3.059,-3.214,d),(.028,.559,.541))
            oval(s,f,GOLD,(-3.027,-3.214,d),(.031,.09,.09))
            s.box(GOLD,f,(-3.36,-2.048,d),(.073,.057,.649))
        s.box(BLUE,f,(-3.274,-1.485,z+1.716*k),(.803,.299,2.181))
        s.box(SNOW,f,(-3.249,-1.312,z+1.716*k),(.871,.103,2.21))
        for j in range(8):
            d=z+k*(.873+.25*j)
            oval(s,f,LIT,(-2.836,-1.588,d),(.04,.054,.046),sides=6)
        lantern(p,(-3.213,-2.536,z+1.858*k))
        s.plank(GOLD,f,(-2.857,-1.106,z),(-2.857,-1.689,z+.932*k),.055,.101,(1,0,0))
        light(p,(-2.136,-1.894,z+1.5*k),1.49,3.1)
    block(p,'ticket clock','Rose siding',(-3.322,-1.955,z),(.491,1.505,1.317))
    for depth,r,m in [(-3.042,.562,INK),(-2.995,.511,GOLD),(-2.963,.466,NAVY)]:
        s.log(m,f,(-3.108,-1.931,z),(depth,-1.931,z),r,40,m)
    for i in range(12):
        def tick(r):return (-2.952,-1.931+r*cos(i*tau/12),z+r*sin(i*tau/12))
        s.log(LIT,f,tick(.349),tick(.434),.015,6,LIT)
    for h,d,r,dx,m in [(0,0,.273,-2.943,PEARL),(.067,.084,.237,-2.929,NAVY)]:
        s.log(m,f,(-2.962,-1.931+h,z+d),(dx,-1.931+h,z+d),r,30,m)
    # A gilded minute hand sweeps over the crescent when the room wakes up.
    hand=Shape()
    hand.log(GOLD,f,(0,-.107,0),(0,.374,0),.015,7,GOLD)
    hand.log(INK,f,(-.022,0,0),(.016,0,0),.052,10,GOLD)
    oval(hand,f,LIT,(.021,0,0),(.015,.03,.03),sides=7)
    for k in (-1,1):
        hand.log(GOLD,f,(0,.373,0),(0,.281,.037*k),.012,5,GOLD)
    data.update(hand=draw_parts(hand),clockAt=[-2.887,-1.931,z])
    # The porter’s bench and its winter parcel face the stacked cases.
    p.solid('porter bench',(-1.325,-3.39,z-2.478),(1.96,.516,.662))
    for i in range(4):
        s.box('OakLight',f,(-1.325,-3.152,z-2.735+.169*i),(1.96,.076,.156))
    for k in (-1,1):
        a=-1.325+.808*k
        for u in (-.221,.221):
            s.box(INK,f,(a,-3.417,z-2.478+u),(.091,.461,.099))
        s.box(INK,f,(a,-2.877,z-2.725),(.081,.612,.083))
        s.box(GOLD,f,(a,-2.936,z-2.48),(.096,.05,.582))
        s.box(INK,f,(a,-3.053,z-2.213),(.076,.203,.065))
    for j in range(3):
        s.box(RED if j==1 else DARK,f,(-1.325,-3.025+j*.179,z-2.672),(1.945,.144,.072))
    s.box(BLUE,f,(-1.628,-2.962,z-2.413),(.471,.305,.346))
    s.box(GOLD,f,(-1.628,-2.962,z-2.413),(.476,.314,.046))
    s.box(GOLD,f,(-1.628,-2.962,z-2.413),(.059,.314,.351))
    # Warm pendant lamps around the platform, on fine chains clear of the walkway.
    for k in (-1,1):
        for i in range(6):
            a,d=-2.841+i*.647,z+1.667*k
            h=-1.389-.183*sin(i*.639)
            s.log(GOLD,f,(a,-1.095,d),(a,h,d),.011,6,GOLD)
            s.log(INK,f,(a,h+.044,d),(a,h-.033,d),.062,8,GOLD)
            oval(s,f,LIT,(a,h-.093,d),(.062,.113,.062),sides=8)
    # Brass-trimmed luggage, two punched tickets and the final postcard.
    for i in range(2):
        a,b,d=.615+i*.047,-3.438+i*.387,z+2.323
        if not i: p.solid('luggage',(a,-3.254,d),(.693,.791,.946))
        s.box(RED if i else 'Hemp',f,(a,b,d),(.679,.373,.953))
        for k in (-1,1):
            s.box(GOLD,f,(a,b,d+.349*k),(.69,.385,.043))
        s.box(INK,f,(a+.343,b,d),(.063,.093,.223))
    # Cantilever the velvet writing shelf toward the visitor, clear of the clock.
    block(p,'ticket ledge',DARK,(-2.871,-2.729,z),(.614,.106,1.772))
    s.box(GOLD,f,(-2.862,-2.687,z),(.636,.038,1.788))
    s.box('Wool',f,(-2.851,-2.654,z),(.585,.036,1.737))
    for k in (-1,1):
        s.plank(GOLD,f,(-3.081,-3.064,z+.742*k),(-2.638,-2.768,z+.742*k),.087,.075)
        s.box(GOLD,f,(-2.857,-2.633,z+.831*k),(.556,.011,.018))
        s.box(GOLD,f,(-2.857+k*.241,-2.633,z),(.016,.011,1.655))
    data['tickets']=[]
    for i in range(2):
        d=z-.641+i*.244
        ticket=Shape()
        class Ticket:
            @staticmethod
            def p(v):return [v[0]+2.838,v[1]+2.629,v[2]-d]
        ticket.box(PAPER,Ticket,(-2.838,-2.629,d),(.357,.013,.184))
        for j in range(4):
            ticket.box(RED,Ticket,(-2.982+j*.007,-2.619,d-.064+j*.041),(.035,.005,.025))
            ticket.box(INK,Ticket,(-2.793,-2.62,d-.051+j*.034),(.103,.005,.007))
        for j in range(5):
            ticket.box('Hemp',Ticket,(-2.707,-2.621,d-.067+j*.033),(.006,.004,.019))
        ticket.log(NAVY,Ticket,(-2.904,-2.623,d),(-2.904,-2.617,d),.047,12,NAVY)
        ticket.log(PAPER,Ticket,(-2.919,-2.616,d+.013),(-2.919,-2.614,d+.013),.039,12,PAPER)
        ticket_trim(ticket,f,i)
        data['tickets'].append(dict(at=[-2.838,-2.629,d],paper=draw_parts(ticket)))
    letter(p,(-2.844,-2.63,z+.057),POSTCARD)
    p.notes[-1].update(along=[-1,0,0],size=[.392,.407])
    # The stationmaster’s handled punch.
    s.box(INK,f,(-2.83,-2.59,z+.571),(.254,.091,.274))
    handle=Shape()
    handle.box(GOLD,f,(0,0,0),(.231,.033,.25))
    turned(handle,f,(0,.025,0),[(0,.101,.101,0,0),(.074,.058,.058,0,0),
           (.146,.044,.044,0,0),(.181,.078,.078,0,0),(.21,.059,.059,0,0)],10,RED)
    press(handle,f)
    data['punch']=draw_parts(handle)
    from midnight import night_train
    night_train(p,data)
    light(p,(-2.327,-1.92,z),1.374,2.8)
    light(p,(-4.629,-1.991,z),2.42,3.72)
    p.lamps[-1]['colour']=[.212,.53,1]
    light(p,(-.417,-1.883,z),1.69,4.)
    p.lamps[-1]['colour']=[.374,.672,1]
