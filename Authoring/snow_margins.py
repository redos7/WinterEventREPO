"""Snow fitted to the Frostline deck and the observatory's exposed corners."""
from math import ceil, cos, dist, floor, hypot, sin


def _ease(x):
    t=max(0.,min(1.,x))
    return t*t*(3-2*t)


def _observatory(world, vertices, faces):
    # The glazing and tiles follow an octagon, but the walking slab is a
    # rectangle. Bring the field up to its four exposed triangular corners.
    slab,=[c for c in world['colliders'] if c['name']=='Wing floor' and c['center'][::2]==[17,-10.75]]
    x,_,z=slab['center']
    walls=[c for c in world['colliders'] if c['name']=='Observatory glazing' and c['yaw']%90]
    assert len(walls)==4
    for wall in walls:
        mx,_,mz=wall['center']
        sx,sz=(1 if mx<x else -1),(1 if mz<z else -1)
        cx,cz=x-sx*slab['size'][0]/2,z-sz*slab['size'][2]/2
        # Each wall centre sits halfway between its two intercepts.
        a,b=2*abs(mx-cx),2*abs(mz-cz)
        ids={}
        def index(p):
            if p not in ids:
                ids[p]=len(vertices)
                vertices.append(p)
            return ids[p]
        for j in range(-12,ceil(8*b)+9):
            row=[]
            for i in range(-12,ceil(8*a)+9):
                u,v=i/8,j/8
                # Distance from the diagonal glazing, positive outdoors.
                d=(a*b-max(0,u)*b-max(0,v)*a)/hypot(a,b)
                wave=sin(2.6*u+1.7*v+cx)+.45*cos(3.5*v-3*u+cz)
                height=.085+.022*wave+.046*_ease(1-d)
                # A low rounded bank down to the field at the north and east
                # edges. The lounge wall and station apron meet the other two.
                out=hypot(min(0,u) if sx<0 else 0,min(0,v) if sz<0 else 0)
                height-=(height+.344)*_ease(out/(1.06+.085*wave))
                # Let the low toe overlap the apron snow by a hand span.
                # Round the crest so it meets the angled boards smoothly.
                cut=min(d,u if sx>0 else 1,v+.21 if sz>0 else 1)
                limit=.022+.87*cut
                blend=max(0.,.115-abs(height-limit))
                height=max(-.344,min(height,limit)-blend*blend/.46)
                row.append((cx+sx*u,round(height,4),cz+sz*v))
                if i>-12 and j>-12:
                    k=len(row)-1
                    tile=last[k-1],last[k],row[k],row[k-1]
                    if max(p[1] for p in tile)<=-.31:continue
                    p,q,r,s=map(index,tile)
                    if sx==sz:faces.extend(([p,r,q],[p,s,r]))
                    else:faces.extend(([p,q,r],[p,r,s]))
            last=row


def add_margins(field, world):
    """Extend Grounds drifts, sharing its snow paint, normals and physics."""
    from snow_caps import smooth_normals
    path=world['express_path']
    deck=next(m for m in world['meshes'] if m['name']=='Frostline road deck')
    v=deck['vertices']
    n=len(path)
    # The fitted deck, including the tight bends adjusted in export_map.py,
    # has one separate quad per span of slate, ballast and fresh snow.
    assert len(v)==12*n and len(deck['triangles'])==6*n
    vertices=[];faces=[]
    for slate in (True,False):
        rows=[]
        s=0.
        for i,p in enumerate(path):
            if i:s+=dist(p,path[i-1])
            # Start at the outside edge and work back towards the ballast.
            k=4*i+(0 if slate else 8*n)
            a,b=(v[k],v[k+3]) if slate else (v[k+3],v[k])
            x,y,z=a
            # Fade to bare stone at both portals of the lantern shed, at
            # the sleigh crossing and at the campfire trail through the rail.
            clear=min(max(75-i,i-95),abs(s-52)-2.1,abs(s-194)-1.95)
            if slate:
                # Keep the existing platform and its approaches unobstructed.
                clear=min(clear,max(13.5-x,x-33.5,-53-z,z+14)-.7)
            fade=_ease(clear/1.55)
            # Broad scallops from the plough, finer ripples from the wind.
            w=.5+.26*sin(.44*s+x*.17)+.16*cos(1.18*s-z*.22)+.08*sin(2.35*s)
            if slate:
                width=min(.46+.28*w,dist(a,b)-1.03)
                crest=width*(.102+.044*w)
            else:
                width=dist(a,b)
                crest=.041+.032*w
            row=[]
            for t,h in ((0,0),(.12,.50),(.4,1),(.65,.67),(.84,.23),(1,0)):
                f=t*width/dist(a,b)
                # Bury the edge by the bare tread, but show only a hairline
                # of slate between the ridge and the adjoining embankment.
                height=-.011+(crest+.011)*h*fade if t else -.004
                row.append((round(x+(b[0]-x)*f,5),round(y+height,5),round(z+(b[2]-z)*f,5)))
            rows.append((row,fade))
        # End sections and both long edges sink into the deck. Omit spans
        # entirely inside clear zones, including their hidden collision.
        ids={}
        def index(q):
            if q not in ids:
                ids[q]=len(vertices)
                vertices.append(q)
            return ids[q]
        for (a,u),(b,w) in zip(rows,rows[1:]+rows[:1]):
            if u==w==0:continue
            for j in range(len(a)-1):
                h,k,l,m=map(index,(a[j],b[j],b[j+1],a[j+1]))
                if slate:faces.extend(([h,l,k],[h,m,l]))
                else:faces.extend(([h,k,l],[h,l,m]))
    _observatory(world,vertices,faces)
    offset=len(field['vertices'])
    field['vertices'].extend(vertices)
    field['triangles'].extend([[offset+a,offset+b,offset+c] for a,b,c in faces])
    field['normals'].extend(smooth_normals(vertices,faces))
    assert len(field['vertices'])<65535


def verify_margins(field,deck,border):
    """Return open edges buried under a real verge, never the central rail bed."""
    # Each triangular gap outside the octagonal glazing has walkable snow.
    # Probes across the same windows on the tiled side must stay clear.
    v=field['vertices']
    local=[(v[p],v[q],v[r]) for p,q,r in field['triangles']
           if 12<v[p][0]<22 and -15<v[p][2]<-6]
    def depth(x,z):
        for (a,h,b),(c,k,d),(e,l,f) in local:
            det=(c-a)*(f-b)-(d-b)*(e-a)
            u=((x-a)*(f-b)-(z-b)*(e-a))/det
            w=((z-b)*(c-a)-(x-a)*(d-b))/det
            if min(u,w,1-u-w)>=-1e-6 and (y:=h+u*(k-h)+w*(l-h))>0:
                return y
        return 0.
    for x,z in ((13.32,-7.85),(20.75,-7.77),(20.64,-13.79),(13.32,-13.8)):
        assert .02<depth(x,z)<.18, ('bare corner outside observatory',x,z)
    for x,z in ((14.,-8.75),(20.,-8.75),(20.,-12.7),(14.,-12.7)):
        assert depth(x,z)==0, ('snow through observatory floor',x,z)

    v=deck['vertices']
    n=len(deck['triangles'])//3
    cells={}
    for face in deck['triangles'][:n]+deck['triangles'][2*n:]:
        tri=[v[j] for j in face]
        x,_,z=zip(*tri)
        for i in range(floor(min(x)),floor(max(x))+1):
            for j in range(floor(min(z)),floor(max(z))+1):
                cells.setdefault((i,j),[]).append(tri)

    def buried(point):
        x,y,z=point
        for (a,h,b),(c,k,d),(e,l,f) in cells.get((floor(x),floor(z)),()):
            det=(c-a)*(f-b)-(d-b)*(e-a)
            u=((x-a)*(f-b)-(z-b)*(e-a))/det
            w=((z-b)*(c-a)-(x-a)*(d-b))/det
            if min(u,w,1-u-w)<-.0002:continue
            gap=h+u*(k-h)+w*(l-h)-y
            if .003<=gap<=.016:return True
        return False

    edges={(p,q) for p,q in border if buried(p) and buried(q)}
    assert len(edges)>1000 and len(field['vertices'])<65535, 'missing Frostline banks or overflowing snow mesh'
    return edges
