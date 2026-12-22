"""Snow lying on things and ice hanging off them (2.25 drifts-b), for Authoring/snow_grounds.py: parts for terrain.json.
  - caps: soft rounded snow on the tops of the courtyard's garden rails, the express yard's fences,
    the benches, the sleds, the sleigh, the signpost, the woodpile and the freight. Each thing's own triangles
    (the estate model's, or the prop's GLB where Grounds.Place stands it) are rasterised from above; the cap follows
    their top, thickest in the middle of a surface, rounded at its edges and curling a little over them; it is not
    laid across a step (a rail's top and a post's are capped apart). Snow on the hall arches, the observatory
    and the archive's annex roof follows their profiles (snow_frames). Visual only: nothing collides with it.
  - icicles: thin cones under the eaves of the estate's buildings (roof edges with a drop of more than a metre and a
    half under them), at uneven spacing and length; where an eave has a lip of snow (below) they hang from the lip.
  - eaves (2.25 drifts-c): the snow on the estate's roofs and the platform canopy grows thicker towards each eave and
    ends in a soft rounded lip that hangs over it; the ledges, cornices and sills open to the sky (the clock tower's,
    the windows') get a cap. From one raster of the whole estate seen from above, so only what snow can fall on is
    capped. Visual only. `eaves_for(node names)` is the call for new buildings (agent "places").
"""
import math,random
import snow_world as W
import snow_frames

def _raster(tris,x0,z0,rx,rz,nx,nz,ymin,mats=None):
    top={};what={}
    for q,(a,b,c) in enumerate(tris):
        ux,uy,uz=b[0]-a[0],b[1]-a[1],b[2]-a[2];vx,vy,vz=c[0]-a[0],c[1]-a[1],c[2]-a[2]
        n=(uy*vz-uz*vy,uz*vx-ux*vz,ux*vy-uy*vx);L=math.sqrt(n[0]**2+n[1]**2+n[2]**2) or 1
        if abs(n[1])/L<.35 or max(a[1],b[1],c[1])<ymin:continue
        d=(b[2]-c[2])*(a[0]-c[0])+(c[0]-b[0])*(a[2]-c[2])
        if abs(d)<1e-12:continue
        i0=max(0,int((min(a[0],b[0],c[0])-x0)/rx));i1=min(nx-1,int((max(a[0],b[0],c[0])-x0)/rx)+1)
        j0=max(0,int((min(a[2],b[2],c[2])-z0)/rz));j1=min(nz-1,int((max(a[2],b[2],c[2])-z0)/rz)+1)
        for j in range(j0,j1+1):
            pz=z0+(j+.5)*rz
            for i in range(i0,i1+1):
                px=x0+(i+.5)*rx
                l1=((b[2]-c[2])*(px-c[0])+(c[0]-b[0])*(pz-c[2]))/d;l2=((c[2]-a[2])*(px-c[0])+(a[0]-c[0])*(pz-c[2]))/d;l3=1-l1-l2
                if l1<-.02 or l2<-.02 or l3<-.02:continue
                y=l1*a[1]+l2*b[1]+l3*c[1]
                if y>=ymin and y>top.get((i,j),-1e9):
                    top[(i,j)]=y
                    if mats is not None:what[(i,j)]=mats[q]
    return (top,what) if mats is not None else top

def cap(tris,thick,seed,cell=.035,ymin=-1e9,verts=None,faces=None):
    """A cap over the up-facing tops of `tris` (appends to verts/faces). Long thin things get long cells along them."""
    xs=[p[0] for t in tris for p in t];zs=[p[2] for t in tris for p in t]
    if not xs:return 0
    X0,X1,Z0,Z1=min(xs)-.08,max(xs)+.08,min(zs)-.08,max(zs)+.08
    rx=rz=cell
    if X1-X0>6*(Z1-Z0):rx=min(.12,cell*3.5)
    elif Z1-Z0>6*(X1-X0):rz=min(.12,cell*3.5)
    nx=int((X1-X0)/rx)+1;nz=int((Z1-Z0)/rz)+1
    top=_raster(tris,X0,Z0,rx,rz,nx,nz,ymin)
    if not top:return 0
    return cap_cells(top,X0,Z0,rx,rz,thick,seed,verts,faces)

def cap_cells(top,X0,Z0,rx,rz,thick,seed,verts,faces):
    """The cap over raster cells {(i,j): height} (cell centres X0+(i+.5)*rx, Z0+(j+.5)*rz)."""
    # distance (m) in from the edge of each flat top: an edge is an empty cell or a step of more than 4 cm
    INF=1e9;dist={k:INF for k in top};front=[]
    for (i,j),y in top.items():
        for di,dj in ((1,0),(-1,0),(0,1),(0,-1)):
            q=top.get((i+di,j+dj))
            if q is None or abs(q-y)>.04:dist[(i,j)]=min(rx,rz)*.5;front.append((i,j));break
    while front:
        nxt=[]
        for (i,j) in front:
            for di,dj,s in ((1,0,rx),(-1,0,rx),(0,1,rz),(0,-1,rz)):
                k=(i+di,j+dj)
                if k in dist and abs(top[k]-top[(i,j)])<=.04 and dist[(i,j)]+s<dist[k]:dist[k]=dist[(i,j)]+s;nxt.append(k)
        front=nxt
    rnd=random.Random(seed)
    def noise(i,j):
        return .82+.36*((math.sin(i*rx*5.1+seed)*math.cos(j*rz*4.3-seed*.7))*.5+.5)
    R=max(min(rx,rz)*1.5,min(.07,thick*1.3))
    y={}
    for k,t in top.items():
        e=min(1.,dist[k]/R);y[k]=t+thick*noise(*k)*(1-(1-e)**2)
    # the lip: one ring of cells round each top, curling down over its edge
    ring={}
    for (i,j),t in top.items():
        if dist[(i,j)]>min(rx,rz):continue
        for di,dj in ((1,0),(-1,0),(0,1),(0,-1)):
            k=(i+di,j+dj)
            if k in top:continue
            v=t-thick*.55
            if v>ring.get(k,-1e9):ring[k]=v
    y.update(ring)
    base=len(verts);index={}
    for (i,j),v in y.items():
        index[(i,j)]=len(verts);verts.append([round(X0+(i+.5)*rx,3),round(v+.004,3),round(Z0+(j+.5)*rz,3)])
    n=0
    for (i,j) in list(y):
        q=[(i,j),(i+1,j),(i+1,j+1),(i,j+1)]
        if not all(k in y for k in q):continue
        hs=[y[k] for k in q]
        if max(hs)-min(hs)>.09:continue
        if all(k in ring for k in q):continue
        a,b,c,d=[index[k] for k in q]
        faces+=[[a,d,c],[a,c,b]];n+=2
    return n

def icicles(tris,verts,faces,seed,cell=.1,limit=420,avoid=None,covered=None):
    """Icicles under eaves: roof edges (up-facing tops above 2.3 m) with nothing under them for 1.5 m."""
    xs=[p[0] for t in tris for p in t];zs=[p[2] for t in tris for p in t]
    X0,Z0=min(xs)-.2,min(zs)-.2;nx=int((max(xs)-X0+.2)/cell)+1;nz=int((max(zs)-Z0+.2)/cell)+1
    top=_raster(tris,X0,Z0,cell,cell,nx,nz,-1e9)
    rnd=random.Random(seed);spots=[]
    for (i,j),y in top.items():
        if y<2.3:continue
        for di,dj in ((1,0),(-1,0),(0,1),(0,-1)):
            q=top.get((i+di,j+dj))
            if q is None or q<y-1.5:spots.append((i,j,di,dj,y));break
    spots.sort(key=lambda s:(s[0]*7919+s[1]*104729)%1000003)
    taken=[];n=0
    for i,j,di,dj,y in spots:
        x=X0+(i+.5+di*.45)*cell;z=Z0+(j+.5+dj*.45)*cell
        if any((x-a)**2+(z-b)**2<(.16+.3*rnd.random())**2 for a,b in taken):continue
        if avoid and (round(x/.4),round(z/.4)) in avoid:continue    # this eave has a lip: its icicles hang from that
        if covered and covered(x,z,y):continue                       # under another roof, glass or canopy: indoors
        if len(taken)>=limit:break
        taken.append((x,z));L=.16+.55*rnd.random()**1.5;r=.03+.025*rnd.random()+L*.05
        _icicle(verts,faces,x,y-.06,z,L,r,rnd);n+=1
    return n

def _icicle(verts,faces,x,top_y,z,L,r,rnd):
        """One icicle: 5 vertices round its root, then its tip (SnowShedding counts them in sixes)."""
        sides=5;ang=rnd.random()*6.28
        base=len(verts)
        for s in range(sides):
            t=ang+s*2*math.pi/sides;verts.append([round(x+math.cos(t)*r,3),round(top_y,3),round(z+math.sin(t)*r,3)])
        tipx,tipz=x+(rnd.random()-.5)*.02,z+(rnd.random()-.5)*.02
        verts.append([round(tipx,3),round(top_y-L,3),round(tipz,3)])
        for s in range(sides):
            f=[base+s,base+(s+1)%sides,base+sides];A,B,C=[verts[k] for k in f]
            u=[B[k]-A[k] for k in range(3)];v=[C[k]-A[k] for k in range(3)];nrm=[u[1]*v[2]-u[2]*v[1],u[2]*v[0]-u[0]*v[2],u[0]*v[1]-u[1]*v[0]]
            out=[(A[0]+B[0])/2-x,(A[2]+B[2])/2-z]
            # (a front face is clockwise seen from outside, so its right-handed normal points out; 2.25 b had them inside out)
            faces.append(f if nrm[0]*out[0]+nrm[2]*out[1]>0 else [f[0],f[2],f[1]])

# ---- eaves (2.25 drifts-c)
SNOW_PAINTS=('Fresh snow','Snow')
ROOFS=('15 | ','23 | ','32 | ','Lantern snow shed','Noel Express permanent way')
BUILDINGS=('15','21','22','23','25','31','32','36')

def _select(estate,names,pad):
    """Every estate triangle near the named nodes (anything can roof a cell), with (node, paint) for each."""
    xs=[p[0] for n in names for _,t in estate[n] for p in t];zs=[p[2] for n in names for _,t in estate[n] for p in t]
    x0,x1,z0,z1=min(xs)-pad,max(xs)+pad,min(zs)-pad,max(zs)+pad
    tris,tags=[],[]
    for n,tr in estate.items():
        for m,t in tr:
            if max(p[0] for p in t)<x0 or min(p[0] for p in t)>x1 or max(p[2] for p in t)<z0 or min(p[2] for p in t)>z1:continue
            tris.append(t);tags.append((n,m))
    return tris,tags,x0,x1,z0,z1

def _chains(segs):
    """Directed boundary segments (a, b, height), inside on the left, joined into runs; closed runs repeat no point."""
    start={}
    for k,s in enumerate(segs):start.setdefault(s[0],[]).append(k)
    ends={s[1] for s in segs};used=[False]*len(segs);out=[]
    order=sorted(range(len(segs)),key=lambda k:(segs[k][0] in ends,k))      # open runs first from their own ends
    for k0 in order:
        if used[k0]:continue
        run=[k0];used[k0]=True
        while True:
            nxt=[k for k in start.get(segs[run[-1]][1],[]) if not used[k]]
            if not nxt:break
            used[nxt[0]]=True;run.append(nxt[0])
        closed=segs[run[-1]][1]==segs[run[0]][0]
        pts=[segs[run[0]][0]]+[segs[k][1] for k in run]
        ys=[segs[run[0]][2]]+[(segs[run[i]][2]+segs[run[i+1]][2])/2 for i in range(len(run)-1)]+[segs[run[-1]][2]]
        if closed:pts,ys=pts[:-1],[(ys[0]+ys[-1])/2]+ys[1:-1]
        out.append((pts,ys,closed))
    return out

def _smooth(P,closed,times=3):
    for _ in range(times):
        Q=[];n=len(P)
        rng=range(n) if closed else range(n-1)
        if not closed:Q.append(P[0])
        for i in rng:
            a,b=P[i],P[(i+1)%n]
            Q.append(tuple(.75*a[k]+.25*b[k] for k in range(3)));Q.append(tuple(.25*a[k]+.75*b[k] for k in range(3)))
        if not closed:Q.append(P[-1])
        P=Q
    return P

def _resample(P,closed,step):
    seq=P+[P[0]] if closed else P
    d=[0.]
    for i in range(1,len(seq)):d.append(d[-1]+math.hypot(seq[i][0]-seq[i-1][0],seq[i][2]-seq[i-1][2]))
    total=d[-1];n=max(2,int(round(total/step)));out=[];j=0
    for s in range(n if closed else n+1):
        t=total*s/n
        while j<len(d)-2 and d[j+1]<t:j+=1
        f=0 if d[j+1]==d[j] else (t-d[j])/(d[j+1]-d[j])
        out.append(tuple(seq[j][k]+(seq[j+1][k]-seq[j][k])*f for k in range(3)))
    return out,total

def cover_map(estate,cell=.25):
    """covered(x, z, y, own=None): whether some other part of the estate lies over (x, z) higher than y + 0.3 m (a
    roof, the hall's glass, a canopy): the 2.25 b icicles hung under the conservatory glass, in the hall."""
    tops={}
    for n,tr in estate.items():
        tris=[t for _,t in tr]
        if not tris:continue
        xs=[p[0] for t in tris for p in t];zs=[p[2] for t in tris for p in t]
        if max(xs)-min(xs)>150:continue
        X0=math.floor(min(xs)/cell)*cell;Z0=math.floor(min(zs)/cell)*cell
        top=_raster(tris,X0,Z0,cell,cell,int((max(xs)-X0)/cell)+2,int((max(zs)-Z0)/cell)+2,-1e9)
        g0,h0=round(X0/cell),round(Z0/cell)
        for (i,j),y in top.items():
            d=tops.setdefault((g0+i,h0+j),{})
            if y>d.get(n,-1e9):d[n]=y
    def covered(x,z,y,own=None):
        for di in (-1,0,1):
            for dj in (-1,0,1):
                for n,t in tops.get((math.floor(x/cell)+di,math.floor(z/cell)+dj),{}).items():
                    if n!=own and t>y+.3 and (own is None or not n.startswith(own.split(' | ')[0]+' ')):
                        if di==0 and dj==0 or t>y+.8:return True
        return False
    return covered

def eaves(estate,verts,faces,ice_v,ice_f,cap_v,cap_f,seed=11,roofs=None,ledges=None,cell=.1,T=.13,icicle_limit=520,covered=None):
    """Lips of snow on the eaves of `roofs` (estate node names whose roof is snow-painted), caps on the ledges and sills
    of `ledges` (node names) open to the sky; icicles under the lips (appended to ice_v/ice_f). Returns a summary and
    the set of 0.4 m squares the lips run through (old-style icicles keep out of them)."""
    roofs=roofs if roofs is not None else [n for n in estate if n.startswith(ROOFS)]
    ledges=ledges if ledges is not None else [n for n in estate if n.split(' | ')[0] in BUILDINGS and ' | ' in n]
    rnd=random.Random(seed);summary={};lipsq=set();iced=0;done=set()
    for n in roofs:
        tris,tags,x0,x1,z0,z1=_select(estate,[n],.8)
        X0=math.floor(x0/cell)*cell;Z0=math.floor(z0/cell)*cell;nx=int((x1-X0)/cell)+2;nz=int((z1-Z0)/cell)+2
        top,what=_raster(tris,X0,Z0,cell,cell,nx,nz,-1e9,tags)
        S={k:y for k,y in top.items() if what[k][0]==n and what[k][1] in SNOW_PAINTS and y>2.3}
        segs=[]
        for (i,j),y in S.items():
            g=(round(X0/cell)+i,round(Z0/cell)+j)
            if g in done:continue
            done.add(g)
            for di,dj in ((1,0),(-1,0),(0,1),(0,-1)):
                q=top.get((i+di,j+dj))
                if (i+di,j+dj) in S or (q is not None and q>y-.45):continue
                c=lambda a,b:(round(X0+a*cell,3),round(Z0+b*cell,3))
                if (di,dj)==(1,0):a,b=c(i+1,j),c(i+1,j+1)
                elif (di,dj)==(-1,0):a,b=c(i,j+1),c(i,j)
                elif (di,dj)==(0,1):a,b=c(i+1,j+1),c(i,j+1)
                else:a,b=c(i,j),c(i+1,j)
                segs.append((a,b,y))
        def roof_at(x,z,dflt):
            k=(int((x-X0)/cell),int((z-Z0)/cell));return S.get(k,dflt)
        tri0=len(faces)
        for pts,ys,closed in _chains(segs):
            P=[(p[0],y,p[1]) for p,y in zip(pts,ys)]
            if len(P)<4:continue
            P=_smooth(P,closed);P,length=_resample(P,closed,.22)
            if length<.6:continue
            m=len(P);ring=[]
            prof=[(-.55,.0,1),(-.3,.55,1),(-.09,.95,0),(.05,.88,0),(.13,.52,0),(.16,.04,0),(.13,-.42,0),(.06,-.62,0),(-.05,-.5,0)]
            for s in range(m):
                a=P[s-1] if (closed or s>0) else P[s];b=P[(s+1)%m] if (closed or s<m-1) else P[s]
                tx,tz=b[0]-a[0],b[2]-a[2];L=math.hypot(tx,tz) or 1;tx/=L;tz/=L
                ox,oz=tz,-tx                                        # outward: the right of the run
                th=T*(.78+.44*(math.sin(s*.9+seed)*.5+.5)*(math.cos(s*.37-seed)*.5+.5))
                if not closed:th*=min(1.,.45+.55*min(s,m-1-s)/2.5)    # runs that meet a wall thin out into it
                x,y0,z=P[s];row=[]
                for o,u,onroof in prof:
                    base=roof_at(x+ox*o,z+oz*o,y0) if onroof else y0
                    if onroof and base<y0-.05:base=y0
                    row.append(len(verts));verts.append([round(x+ox*o,3),round(base+u*th+.006,3),round(z+oz*o,3)])
                ring.append(row)
                for q in range(-1,2):lipsq.add((round((x+ox*.1)/.4)+q,round((z+oz*.1)/.4)))
                for q in range(-1,2):lipsq.add((round((x+ox*.1)/.4),round((z+oz*.1)/.4)+q))
            # icicles off the lip's underside, unevenly
            gap=0.
            for s in range(m):
                gap-=length/m
                if gap>0 or iced>=icicle_limit:continue
                gap=.16+.34*rnd.random()
                if rnd.random()<.22:continue
                x,y0,z=verts[ring[s][6]];Lc=.16+.6*rnd.random()**1.5;r=.03+.025*rnd.random()+Lc*.05
                if covered and covered(x,z,y0,n):continue
                _icicle(ice_v,ice_f,x,y0+.01,z,Lc,r,rnd);iced+=1
            last=m if closed else m-1
            for s in range(last):
                A,B=ring[s],ring[(s+1)%m]
                for p in range(len(prof)-1):
                    a,b,c,d=A[p],B[p],B[p+1],A[p+1]
                    # a front face is clockwise seen from outside: its right-handed normal points in (see icicles)
                    va,vb,vc=verts[a],verts[b],verts[c]
                    u=[vb[k]-va[k] for k in range(3)];v=[vc[k]-va[k] for k in range(3)]
                    nr=[u[1]*v[2]-u[2]*v[1],u[2]*v[0]-u[0]*v[2],u[0]*v[1]-u[1]*v[0]]
                    # the profile runs clockwise (roof, nose, underneath): its outward normal is its step turned left
                    do,du=prof[p+1][0]-prof[p][0],(prof[p+1][1]-prof[p][1])*T
                    xo,zo=verts[A[5]][0]-verts[A[2]][0],verts[A[5]][2]-verts[A[2]][2];lo=math.hypot(xo,zo) or 1
                    away=[xo/lo*(-du),do,zo/lo*(-du)]
                    # a front face is clockwise seen from outside: its right-handed normal points out (as the caps')
                    if nr[0]*away[0]+nr[1]*away[1]+nr[2]*away[2]>0:faces+=[[a,b,c],[a,c,d]]
                    else:faces+=[[a,c,b],[a,d,c]]
        summary['lip '+n.split(' | ')[0][:18]]=(len(faces)-tri0)
    summary['icicles on lips']=iced
    # ledges, cornices and sills open to the sky: narrow flat tops, a drop beside them
    fine=.07
    for n in ledges:
        tris,tags,x0,x1,z0,z1=_select(estate,[n],.4)
        X0=math.floor(x0/fine)*fine;Z0=math.floor(z0/fine)*fine;nx=int((x1-X0)/fine)+2;nz=int((z1-Z0)/fine)+2
        top,what=_raster(tris,X0,Z0,fine,fine,nx,nz,-1e9,tags)
        # The open observing dome has fitted rib caps, not rasterised ledges.
        ceiling=3.1 if n.startswith('22 | ') else 12
        cand={k:y for k,y in top.items() if what[k][0]==n and what[k][1] not in SNOW_PAINTS and 1.0<=y<=ceiling}
        seen=set();tri0=len(cap_f);count=0
        for k0 in cand:
            if k0 in seen:continue
            comp={k0:cand[k0]};stack=[k0];seen.add(k0)
            while stack:
                i,j=stack.pop()
                for di,dj in ((1,0),(-1,0),(0,1),(0,-1)):
                    q=(i+di,j+dj)
                    if q in cand and q not in seen and abs(cand[q]-cand[(i,j)])<=.04:seen.add(q);comp[q]=cand[q];stack.append(q)
            if len(comp)<6 or len(comp)>4000:continue
            # narrow: every cell within 0.3 m of an edge; open: a real drop at some edge
            edge=[k for k in comp if any((k[0]+a,k[1]+b) not in comp for a,b in ((1,0),(-1,0),(0,1),(0,-1)))]
            drop=any(top.get((k[0]+a,k[1]+b),-9)<comp[k]-.3 for k in edge for a,b in ((1,0),(-1,0),(0,1),(0,-1)))
            if not drop:continue
            es=set(edge);wide=False
            for (i,j) in comp:
                if not any((i+a,j+b) in es for a in range(-6,7) for b in range(-6,7) if a*a+b*b<=36):wide=True;break
            if wide:continue
            cap_cells(comp,X0,Z0,fine,fine,.045,seed+count,cap_v,cap_f);count+=1
        summary['ledges '+n.split(' | ')[0]]=(count,len(cap_f)-tri0)
    return summary,lipsq

def smooth_normals(verts,faces):
    acc=[[0.,0.,0.] for _ in verts]
    for a,b,c in faces:
        A,B,C=verts[a],verts[b],verts[c]
        u=[B[k]-A[k] for k in range(3)];v=[C[k]-A[k] for k in range(3)]
        n=[u[1]*v[2]-u[2]*v[1],u[2]*v[0]-u[0]*v[2],u[0]*v[1]-u[1]*v[0]]
        for q in (a,b,c):
            for k in range(3):acc[q][k]+=n[k]
    out=[]
    for n in acc:
        L=math.sqrt(sum(c*c for c in n)) or 1;out.append([round(n[0]/L,3),round(n[1]/L,3),round(n[2]/L,3)])
    return out

def supported_snow(layout, name, vertices, faces):
    """Trim whole decorative islands, preserving the six-vertex groups used by SnowShedding."""
    rough = [p['at'] for p in layout['props'] if p['model'] in ('FirewoodStack', 'Sleigh')]
    links = {}
    for face in faces:
        for i in face:
            links.setdefault(i, set()).update(face)
    drop = set()
    while links:
        seed = next(iter(links))
        island, pending = set(), [seed]
        while pending:
            i = pending.pop()
            if i in links:
                island.add(i)
                pending.extend(links.pop(i))
        x,y,z = vertices[seed]
        # ClockTower.Strip replaces the original turret after this bake.
        turret = abs(x)<2 and -30.2<z<-26 and y>4
        # The glass dome has no eave underneath its crown.
        dome = name == 'Grounds icicles' and (x-17)**2+(z+10.7)**2 < 1.5**2 and y>4
        # The height raster can bridge empty space at the ends of logs and runners.
        over_prop = any(abs(x-px)<1.6 and abs(z-pz)<1.6 for px,pz in rough)
        # A single isolated raster quad has no supporting lip of its own.
        fleck = name == 'Grounds snow caps' and (len(island)<=4 or (over_prop and len(island)<24))
        if turret or dome or fleck:
            drop.update(island)
    keep = [i for i in range(len(vertices)) if i not in drop]
    index = {old:new for new,old in enumerate(keep)}
    return [vertices[i] for i in keep], [[index[i] for i in f] for f in faces if f[0] in index]


def build(layout,cab,estate=None):
    """[(name, material, vertices, triangles, normals)], and a short summary."""
    estate=estate or W.estate(lambda n:not any(w in n.lower() for w in ('sky','aurora','cirrus','lunar','horizon')))
    allt=[t for tris in estate.values() for _,t in tris]
    cv,cf=[],[];summary={}
    # the estate's rails and fences, by the boxes the server has for them
    boxes={}
    for c in cab['colliders']:
        nm=c.get('name')
        if nm in('Garden rail','Express yard fence'):boxes.setdefault(nm,[]).append(c)
    def inbox(t,c,g=.12):
        x,y,z=c['center'];w,h,d=c['size']
        return all(abs(p[0]-x)<=w/2+g and abs(p[2]-z)<=d/2+g and y-h/2-.05<=p[1]<=y+h/2+.25 for p in t)
    seed=1
    for nm,cs in boxes.items():
        for c in cs:
            t=[t for t in allt if inbox(t,c)]
            summary[nm]=summary.get(nm,0)+cap(t,.065,seed,.045,ymin=c['center'][1]-c['size'][1]/2+.3,verts=cv,faces=cf);seed+=1
    # The annex stair rails are indoors. Its broad walnut roof is neither a
    # narrow ledge nor a snow-painted gable, so give that slab its own cap.
    annex=[t for m,t in estate.get('21 | Postal archive shell',[]) if m=='Walnut' and min(p[1] for p in t)>3.55]
    summary['Archive annex']=snow_frames.annex(annex,cv,cf)
    seed+=2  # Keep the existing variation on the props after the two old rail runs.
    THICK={'Bench':.055,'Sled':.07,'Sleigh':.09,'Signpost':.06,'FirewoodStack':.085,'FreightPile':.08,'LuggageCart':.06}
    for p in layout['props']:
        if p['model']=='MailSacks':
            summary['Mail sacks']=cap(W.placed_prop(p,layout),.023,seed,.02,ymin=layout['ground']+.58,verts=cv,faces=cf)
        if p['model'] not in THICK:continue
        t=W.placed_prop(p,layout)
        # A signpost's boards are hung by the client (Mod/Signposts.cs), which takes the model's own off: only the pole's head is capped.
        if p['model']=='Signpost':
            foot=min(v[1] for f in t for v in f);t=[f for f in t if min(v[1] for v in f)>foot+2.5]
        summary[p['model']]=summary.get(p['model'],0)+cap(t,THICK[p['model']]*p.get('scale',1),seed,.065 if p['model'] in ('FreightPile','LuggageCart','Sleigh','FirewoodStack') else .055,ymin=layout['ground']+.12,verts=cv,faces=cf);seed+=1
    iv,ifc=[],[];ev,ef=[],[]
    covered=cover_map(estate)
    eave_summary,lipsq=eaves(estate,ev,ef,iv,ifc,cv,cf,covered=covered)
    summary.update(eave_summary)
    before=len(cf)
    snow_frames.frames(estate,cv,cf)
    summary['Roof ribs']=len(cf)-before
    summary['Garden lamps']=snow_frames.lanterns(cab,cv,cf)
    roofs=[n for n in estate if n.split(' | ')[0] in BUILDINGS]
    for n in roofs:
        t=[t for _,t in estate[n]]
        # The dome's panes are removed by VenueModel. Hang ice only from
        # the solid oak perimeter, never in the opening over the telescope.
        if n.startswith('22 | '):
            rnd=random.Random(22)
            start=len(iv)
            for (x,z),(u,v) in zip(snow_frames.DOME,snow_frames.DOME[1:]):
                length=math.hypot(u-x,v-z)
                d=rnd.uniform(.22,.5)
                while d<length-.18:
                    a,b=x+(u-x)*d/length,z+(v-z)*d/length
                    if not covered(a,b,3.2,n):
                        _icicle(iv,ifc,a,3.2,b,rnd.uniform(.16,.47),rnd.uniform(.033,.056),rnd)
                    d+=rnd.uniform(.24,.78)
            summary['icicles 22']=(len(iv)-start)//6
            continue
        summary['icicles '+n.split(' | ')[0]]=icicles(t,iv,ifc,sum(map(ord,n))+7,limit=90,avoid=lipsq,covered=lambda x,z,y,n=n:covered(x,z,y,n))
    cv,cf=supported_snow(layout,'Grounds snow caps',cv,cf)
    iv,ifc=supported_snow(layout,'Grounds icicles',iv,ifc)
    ev,ef=supported_snow(layout,'Grounds eave snow',ev,ef)
    parts=[('Grounds snow caps','Fresh snow',cv,cf,smooth_normals(cv,cf)),('Grounds icicles','Frost star',iv,ifc,smooth_normals(iv,ifc)),
           ('Grounds eave snow','Fresh snow',ev,ef,smooth_normals(ev,ef))]
    return parts,summary
