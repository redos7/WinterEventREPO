"""The galleries, clockwork eclipse and sky beyond the hinged library vault."""
from math import sin, cos, pi, tau, tan
from random import Random

from places import Shape, add, mul, sub, cross, norm
from pocket_room import GOLD, GILT, DARK, NIGHT, LIT, GLASS, MOON, LOCAL, star
from winter_details import tube, loop, egg


def gallery():
    """One twelfth of a gallery. The books and glass are lit in this frame."""
    s = Shape()
    rand = Random(397)
    def box(m,x,y,z,w,h,d):
        s.box(m,LOCAL,(x,y,z),(w,h,d))
    # Front lip to rear edge. Radial ends fit the next bay without overlap.
    for m,y,h,r in [(NIGHT,0,.21,8.64),(GOLD,.21,.096,8.56),
                    (DARK,.306,.139,8.51),(LIT,.445,.036,8.55)]:
        def edge(d,b,k):
            return k*d*tan(pi/12),y+b*h,d
        for b in (0,1):
            a = 1-2*b
            s.quad(m,edge(r,b,-a),edge(r,b,a),edge(10,b,a),edge(10,b,-a))
        s.quad(m,edge(r,0,-1),edge(r,1,-1),edge(r,1,1),edge(r,0,1))
    # A scalloped, open arch frames the rotating nebula. Twin narrow stacks
    # on the piers silhouette the books against the glass.
    for k in (-1,1):
        x=k*1.94
        box(NIGHT,x,2.3,9.64,1.26,3.64,.39)
        for j in range(6):
            h=.516+j*.562
            box(GOLD if j%3==0 else DARK,x,h,9.31,1.24,.086,.485)
            for i in range(5):
                u=x+(i-2)*.211
                height=rand.uniform(.29,.473)
                m=rand.choice(['Wool','OakLight','Marigold','Polar blue','Forest cloth','Plum','Ruby'])
                box(m,u,h+.045+height/2,9.311,.19,height,.347)
                box(GILT,u,h+.097+height*.31,9.128,.186,.041,.021)
        for u in (1.321,2.511):
            box(GOLD,k*u,2.284,9.116,.097,3.61,.278)
            box(NIGHT,k*u,2.284,8.951,.116,3.61,.144)
        for h in (.56,3.971):
            box(GOLD,x,h,9.163,1.28,.136,.623)
        star(s,LOCAL,(x,3.732,8.884),.273,MOON)
        # Slim lanterns suspended below the gallery.
        box(GOLD,x,-.277,9.087,.032,.661,.032)
        egg(s,LOCAL,LIT,(x,-.686,9.087),(.112,.224,.112),n=6,h=4)
        box(GILT,x,-.898,9.087,.172,.066,.172)
    for m,r,w,z in [(GOLD,1.316,.091,9.018),(GLASS,1.206,.028,9.009)]:
        tube(s,LOCAL,m,[(r*cos(pi*i/16),2.737+r*sin(pi*i/16),z) for i in range(17)],w,6)
    box(GOLD,0,3.65,9.044,.027,.53,.027)
    star(s,LOCAL,(0,3.174,9.044),.384,GLASS)
    for j in range(11):
        box(GOLD,j*.411-2.055,.766,8.74,.048,.58,.046)
    box(GILT,0,1.068,8.74,4.67,.055,.094)
    return s, [(0,2,8.37,.34,.86,1,2.54,4),
               (-2,2.07,8.18,1,.524,.22,1.96,3),(2,2.07,8.18,1,.524,.22,1.96,3)]


def polar(a,r,h):
    return r*sin(a),h,r*cos(a)


def firmament():
    s = Shape()
    # Closed backdrop. The shader in village_bake samples the same celestial
    # direction everywhere along the join between wall and canopy.
    n = 48
    for i in range(n):
        def edge(k,h):
            return polar((i+k)*tau/n,13,h)
        # Leave the view from the exit back into the clearing unobstructed.
        s.quad('Cave sky',edge(0,3.2),edge(0,23),edge(1,23),edge(1,3.2))
        s.tri('Cave sky',(0,23,0),edge(1,23),edge(0,23),(0,0),(1,0),(1,1))
    # Close stars are little cut jewels. Their parallax and drift are independent
    # of the painted sky, the whale and both rows of lanterns.
    stars = Shape()
    rand = Random(130)
    for i in range(422):
        a = 2.399963*i
        p = polar(a,rand.uniform(6.75,11.7),rand.uniform(5.5,21.3))
        v = norm(sub((0,1.5,0),p))
        x = norm(cross((0,1,0),v))
        y = cross(v,x)
        r = .027+.131*rand.random()**4
        def point(j):
            return add(p,add(mul(x,r*.71*cos(j*pi/4)*(.23 if j%2 else 1)),
                             mul(y,r*sin(j*pi/4)*(.23 if j%2 else 1))))
        for j in range(8):
            stars.tri((MOON,GLASS,LIT)[i%3],add(p,mul(v,r*.26)),point(j),point(j+1),
                      (.5,.5),(1,0),(0,1))
    return s,stars


def eclipse():
    s = Shape()
    for m,r,w,y in [(LIT,2.716,.124,21.41),(MOON,2.599,.052,21.38),(GOLD,3.19,.045,21.42),
                    (GILT,4.37,.058,21.38),(GOLD,5.76,.076,21.37),(GLASS,5.98,.034,21.33),
                    (GILT,7.72,.108,21.38),(LIT,7.97,.045,21.37)]:
        loop(s,LOCAL,m,(0,y,0),r,w,steps=80)
    for i in range(96):
        a=i*tau/96
        s.tri('Moon shadow',(0,21.5,0),polar(a+tau/96,2.71,21.5),
              polar(a,2.71,21.5),(0,0),(1,0),(0,1))
        # Faceted sunburst and the twelve points of a compass.
        for k in (-1,1):
            base,tip=polar(a,2.79,21.37),polar(a,3.62+.514*(i%2),21.32)
            side=polar(a+k*.031,2.83,21.39)
            s.tri(LIT if k>0 else GOLD,base,side if k>0 else tip,tip if k>0 else side,
                  (0,0),(1,0),(1,1))
        s.plank(GILT if i%4 else MOON,LOCAL,polar(a,5.99,21.37),
                polar(a,6.24 if i%4 else 6.68,21.37),.057,.054)
        if i%8==0:
            for k in (-1,1):
                q=[polar(a,4.38,21.37),polar(a+k*.068,5.47,21.38),
                   polar(a,7.55,21.38),polar(a,5.47,21.05)]
                if k<0:q.reverse()
                s.quad(GLASS if k>0 else GILT,*q)
        if i%8==4:
            egg(s,LOCAL,'Celestial',polar(a,5.12,21.28),(.318,)*3,n=10,h=6)
    return s
