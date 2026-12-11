"""Nyx wears split-dye ponies, neon reindeer clips and a pleated tartan skirt."""
from math import cos, sin, pi, tau
import bpy
from footwear import SOLE, cuff, upper, welt
from mens import Atelier, moving_detail
from staff_dj import diffuser
from winter_men import paints, finished_box, ring_xz


def pixel_heart(w, x, y, z, unit, pigment):
    for i, row in enumerate(('.##.##.', '#######', '#######', '.#####.', '..###..', '...#...')):
        for j, c in enumerate(row):
            if c == '#':
                finished_box(w,'pixel heart',(unit*.97,unit*.54,unit*.97),
                             (x+(j-3)*unit,y,z+(2.5-i)*unit),unit*.06,pigment)


def split_dye(w,p):
    w.lathe('black roots',[(0,.506,.427),(.117,.516,.441),(.246,.42,.36),
            (.324,.27,.228),(.356,.105,.093),(.362,.022,.022)],p['ink'])
    for j in range(-5,6):
        a=j*.282
        w.cord('nape',[(r*sin(a+o),d*cos(a+o),z) for r,d,z,o in [
            (.21,.185,.299,.12),(.48,.401,.137,.09),(.546,.463,-.054,0),
            (.561,.475,-.22,-.041),(.585,.494,-.288-.062*cos(3*a),.068)]],
            lambda t:.018+.076*sin(pi*t)**.66,p['plum'] if j%3 else p['ink'],9)
    for index,(s,dye,light) in enumerate([(-1,p['berry'],p['pink']),(1,p['aqua'],p['ice'])]):
        # Ragged two-tone bangs part over the native eyes. Keep the pupils clear.
        for i in range(5):
            a=.077+.273*i
            w.cord('parted fringe',[(s*r*sin(a+o),-d*cos(a+o),z) for r,d,z,o in [
                (.145,.151,.323,.16),(.326,.292,.27,.134),(.482,.412,.154,.1),
                (.54,.465,.066,0),(.538,.46,-.044+.022*(i%2)-.08*(i==4),-.11)]],
                lambda t:.013+.082*sin(pi*t)**.7,dye if i in (0,1,4) else p['ink'],10)
        for i in (-1,1):
            w.cord('cross barrette',[(s*.246,-.44,.097+i*.04),(s*.36,-.376,.097-i*.04)],.014,p['silver'],7)
        # Each lacquered reindeer clip carries a miniature chain of fairy lights.
        w.cord('antler',[(s*x,-.027,z) for x,z in ((.208,.235),(.259,.404),(.415,.50),
              (.427,.621),(.469,.709))],lambda t:.049-.029*t,p['wine'],9)
        for branch in [[(.272,.403),(.195,.506),(.19,.596)],[(.424,.526),(.542,.553),(.584,.647)]]:
            w.cord('tine',[(s*x,-.027,z) for x,z in branch],lambda t:.034-.017*t,p['wine'],8)
        bulbs=[(.188,.595),(.265,.473),(.334,.473),(.425,.61),(.51,.574),(.58,.644)]
        w.cord('fairy wire',[(s*x,-.078,z) for x,z in bulbs],.008,p['silver'],6)
        for j,(x,z) in enumerate(bulbs):
            w.orb('fairy lamp',(s*x,-.082,z),(.027,)*3,light if j%2 else p['snow'],9)
        w.star('treetop star',s*.47,-.061,.717,.067,.03,5,p['snow'])
        pivot=(s*.494,.077,.117)
        w.orb('bauble tie',pivot,(.132,.131,.131),p['wine'],14)
        w.star('snow clip',s*.545,-.052,.149,.08,.025,6,light)
        before=set(bpy.context.scene.objects)
        for j in range(5):
            a=tau*j/5
            w.cord('ponytail',[(s*(x+.062*cos(a)),y+.074*sin(a),z+.036*cos(a)) for x,y,z in
                  ((.479,.074,.12),(.621,.119,.217),(.753,.157,.173),(.812,.114,-.044),
                   (.793,.071,-.29),(.858,.022,-.455),(.951,.039,-.433-.067*sin(a)))],
                   lambda t:.014+.093*sin(pi*t)**.72,dye if j in (0,3,4) else p['ink'],10)
        moving_detail(set(bpy.context.scene.objects)-before,'Pigtail',pivot,'Pigtail'+str(index),
                      motionAxis=(0,-1,0),candleIndex=index)
        # Studded liner follows the outside corner of the eye.
        w.cord('winged liner',[(s*.365,-.481,-.097),(s*.438,-.451,-.129),
               (s*.539,-.412,-.093)],lambda t:.005+.018*sin(pi*t),p['ink'],7)
        pixel_heart(w,s*.38,-.416,-.432,.013,light)


def nyx():
    w=Atelier('Nyx')
    p=paints(w.name,{'ink':('141221',.14,.39),'plum':('34233f',.18,.37),
        'wine':('99163e',.14,.28),'berry':('ff246e',.12,.34),'aqua':('20c9cb',.18,.32),
        'silver':('c4cedf',.73,.23),'cream':('fae8df',.02,.64)})
    p['pink']=diffuser('Nyx / hot punch','ff328c',1.14)
    p['ice']=diffuser('Nyx / blue raspberry','51faff',1.18)
    p['snow']=diffuser('Nyx / starlight','ffedd5',1.06)
    split_dye(w,p)
    w.socket='Body'
    w.lathe('biker jacket',[(-.033,.482,.39),(.099,.489,.401),(.307,.523,.423),
            (.431,.53,.433),(.51,.478,.388)],p['ink'])
    w.lathe('ribbed hem',[(-.03,.487,.395),(.015,.494,.403),(.064,.494,.402)],p['plum'])
    w.lathe('choker',[(.399,.534,.437),(.438,.537,.441),(.491,.509,.418),
            (.516,.484,.395)],p['wine'])
    ring_xz(w,'silver O-ring',(0,-.457,.412),.066,.013,p['silver'],.96)
    for s,bulb in ((-1,p['pink']),(1,p['ice'])):
        for j in range(1,6):
            a=.279*j
            w.orb('choker spike',(s*.536*sin(a),-.445*cos(a),.446),(.021,.021,.024),p['silver'],7)
        for j in range(2):
            w.cord('tinsel chain',[(s*(.018+.391*t),-.448+.153*t*t,
                   .372+.038*j-.149*sin(pi*t)+.002*t) for t in [i/14 for i in range(15)]],
                   .008,p['silver'],6)
        w.cord('zipper',[(s*.17,-.39,.029),(s*.226,-.388,.233),(s*.414,-.29,.408)],.012,p['silver'])
        for j in range(3):
            w.cord('candy stripe',[(s*(.29+.031*j),-.332+.022*j,.063),
                   (s*(.38+.025*j),-.30+.032*j,.205)],.013,bulb if j==1 else p['wine'],6)
    pixel_heart(w,0,-.444,.198,.037,p['pink'])
    for j in range(6):
        a=tau*j/6
        w.cord('frost patch',[(r*sin(a),.444,.259+r*cos(a)) for r in (.017,.185)],.015,p['ice'],6)
        for sign in (-1,1):
            w.cord('frost barb',[(.105*sin(a),.444,.259+.105*cos(a)),
                   (.162*sin(a+.292*sign),.444,.259+.162*cos(a+.292*sign))],.011,p['ice'],6)
    pixel_heart(w,0,.461,.258,.019,p['pink'])
    w.socket='Waist'
    def pleat(a,t,d=0):
        r=.315+t*(.075+.013*cos(16*a))+d
        return (r*sin(a),-r*cos(a),.222-.232*t+.008*t*cos(16*a))
    for j in range(16):
        def panel(lo,hi,first,last,lift,mat):
            verts=[pleat((j+lo+(hi-lo)*i/6)*tau/16,t,lift) for t in (last,first) for i in range(7)]
            w.mesh('tartan',verts,[(i,i+1,i+8,i+7) for i in range(6)],mat)
        panel(0,1,0,1,0,p['wine'] if j%2 else p['plum'])
        panel(.17,.28,0,1,.002,p['cream'])
        panel(.44,.82,0,1,.002,p['ink'])
    for hi,lo,mat in ((.81,.66,p['ink']),(.902,.869,p['cream']),(1,.962,p['ink'])):
        w.rings('bias tape',[[pleat(tau*i/96,t,.005) for i in range(96)] for t in (hi,lo)],mat,cap=False)
    w.lathe('studded belt',[(.176,.331,.331),(.223,.338,.338),(.261,.314,.314)],p['ink'])
    for i in range(20):
        a=tau*i/20
        w.orb('stud',(.34*sin(a),-.34*cos(a),.202),(.01,)*3,p['silver'],7)
    finished_box(w,'buckle',(.106,.025,.06),(0,-.343,.207),.01,p['silver'])
    finished_box(w,'inset',(.081,.025,.036),(0,-.349,.207),.006,p['ink'])
    for s,w.socket,tone in ((-1,'LegRight',p['berry']),(1,'LegLeft',p['aqua'])):
        w.lathe('knit thigh high',[(-.42,.046,.046),(-.21,.078,.078),(-.008,.111,.111)],p['ink'])
        for j in range(4):
            z=-.266+.054*j
            cuff(w,'striped sock',z,.025,.116+.16*z,tone if j%2 else p['cream'])
        welt(w,'platform',.086,.167,.079,SOLE,p['ink'],.045)
        welt(w,'light sole',.087,.168,.08,SOLE+.024,tone,.009)
        upper(w,'stomper',[(-.51,.084,.163,.076,.005),(-.465,.08,.149,.07,.012),
              (-.417,.065,.078,.059),(-.305,.076,.076,.076)],p['plum'])
        for i in range(2):
            cuff(w,'boot strap',-.406+.061*i,.031,.078,p['ink'])
            finished_box(w,'boot clasp',(.057,.018,.033),(0,-.08,-.39+.061*i),.005,p['silver'])
