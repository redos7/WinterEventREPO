"""How far the train reaches out beside the rail (Mod/ScenicTrack.cs Coach and Frame, TrainDress, the engine's own mesh)."""
import math
from bisect import bisect_right
COACH=(1.52,1.07,2.20)          # half the axle base, half the width with lamps and eaves, half the length
ENGINE=(.55,.96,2.51);LEAN=.75
def sweep(points,s0,s1,step=.1):
    """Every `step` metres from s0 to s1: how far the bodies reach (tree side, mountain side), and a rider leaning out of a coach."""
    n=len(points);S=[0.]
    for i in range(n):S.append(S[-1]+math.dist(points[i],points[(i+1)%n]))
    def at(s):
        s%=S[-1];i=min(n-1,bisect_right(S,s)-1);t=(s-S[i])/(S[i+1]-S[i]);a,b=points[i],points[(i+1)%n];return a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t
    def reach(s,bodies):
        a,b=at(s-.55),at(s+.55);q=math.dist(a,b);tx,ty=(b[0]-a[0])/q,(b[1]-a[1])/q;x0,y0=at(s);lo=hi=0.
        for axle,w,l in bodies:
            u=s-4.
            while u<s+4.:
                f,r=at(u+axle),at(u-axle);m=((f[0]+r[0])/2,(f[1]+r[1])/2);q=math.dist(f,r);dx,dy=(f[0]-r[0])/q,(f[1]-r[1])/q
                c=[(m[0]+dx*i*l-dy*j*w,m[1]+dy*i*l+dx*j*w) for i,j in ((1,1),(1,-1),(-1,-1),(-1,1))]
                for p,k in zip(c,c[1:]+c[:1]):
                    e=(p[0]-x0)*tx+(p[1]-y0)*ty;g=(k[0]-x0)*tx+(k[1]-y0)*ty
                    if e*g>0 or e==g:continue
                    h=e/(e-g);o=(p[0]+(k[0]-p[0])*h-x0)*-ty+(p[1]+(k[1]-p[1])*h-y0)*tx
                    if abs(o)<5:lo,hi=max(lo,-o),max(hi,o)
                u+=.08
        return lo,hi
    count=round((s1-s0)/step)+1;where=[s0+step*k for k in range(count)]
    return [reach(s,(COACH,ENGINE)) for s in where],[reach(s,((COACH[0],COACH[1]+LEAN,COACH[2]),)) for s in where]
