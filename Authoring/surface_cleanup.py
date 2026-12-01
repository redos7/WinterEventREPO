"""Trim overlapping painted triangles in the same plane without changing their UV layout."""
from collections import defaultdict
from math import hypot
from meshio_cabaret import Vector


def trim_painted_faces(part):
    return trim_faces(part,zip(part.f,part.mi))

def trim_architecture(part):
    # Later mouldings and inlays cover earlier structural faces. Clear glazing comes last.
    faces=sorted(reversed(list(zip(part.f,part.mi))),key=lambda f:part.mats[f[1]] in ('WindowGlass','Stemware'))
    triangles=(( (face[0],face[i],face[i+1]), material) for face,material in faces for i in range(1,len(face)-1))
    return trim_faces(part,triangles)

def trim_faces(part,triangles):
    def xy(index):
        p=part.v[index]
        return p[(axis+1)%3],p[(axis+2)%3]

    def bounds(poly):
        u,v=zip(*(xy(i) for i in poly))
        return min(u),max(u),min(v),max(v)

    def shared_area(a,b):
        # Two convex polygons share area only if every edge separates their
        # projections by less than the combined widths. Ignore adjoining seams.
        aa=[xy(i) for i in a];bb=[xy(i) for i in b]
        for shape in (aa,bb):
            for i,(x,y) in enumerate(shape):
                dx=x-shape[i-1][0];dy=y-shape[i-1][1]
                width=hypot(dx,dy)
                if width<1e-8:continue
                u=[p*dy-q*dx for p,q in aa];v=[p*dy-q*dx for p,q in bb]
                if min(max(u),max(v))-max(min(u),min(v))<=.000015*width:return False
        return True

    def interpolate(a,b,t):
        if t<=.000001:return a
        if t>=.999999:return b
        i=len(part.v)
        channels=[(part.v,False)]
        if hasattr(part,'source_uv'):channels.extend([(part.source_uv,False),(part.source_normals,True)])
        for values,normalize in channels:
            mixed=Vector(values[a]).lerp(Vector(values[b]),t)
            values.append(mixed.normalized() if normalize else mixed)
        return i

    def subtract(poly,cutter):
        if not shared_area(poly,cutter):return [poly]
        outside=[]
        for i,c in enumerate(cutter):
            u,v=xy(c);x,y=xy(cutter[(i+1)%3]);ox,oy=xy(cutter[(i+2)%3])
            dx=x-u;dy=y-v
            sign=1 if dx*(oy-v)-dy*(ox-u)>0 else -1
            def side(j):
                a,b=xy(j)
                return sign*(dx*(b-v)-dy*(a-u))
            inside=[];removed=[]
            for j,b in enumerate(poly):
                a=poly[j-1];sa,sb=side(a),side(b)
                if (sa<0)!=(sb<0):
                    cut=interpolate(a,b,sa/(sa-sb))
                    inside.append(cut);removed.append(cut)
                (inside if sb>=0 else removed).append(b)
            if len(removed)>=3:outside.append(removed)
            poly=inside
            if len(poly)<3:break
        return outside

    planes=defaultdict(list);result=[];materials=[];touched=0
    for tri,material in triangles:
        a,b,c=(Vector(part.v[i]) for i in tri)
        normal=(b-a).cross(c-a).normalized()
        if normal.length<.5:continue
        axis=max(range(3),key=lambda i:abs(normal[i]))
        normal=normal*(1 if normal[axis]>0 else -1)
        plane=tuple(round(x,4) for x in normal)+(round(normal.dot(a),4),)
        box=bounds(tri);pieces=[tri]
        for old,ob in planes[plane]:
            if min(ob[1],box[1])-max(ob[0],box[0])<.000015 or min(ob[3],box[3])-max(ob[2],box[2])<.000015:continue
            pieces=[fragment for poly in pieces for fragment in subtract(poly,old)]
            if not pieces:break
        # The union of the old polygons and the trimmed face still covers tri.
        planes[plane].append((tri,box))
        if pieces!=[tri]:touched+=1
        for poly in pieces:
            for i in range(1,len(poly)-1):
                indices=(poly[0],poly[i],poly[i+1])
                a,b,c=(Vector(part.v[j]) for j in indices)
                if (b-a).cross(c-a).length>2e-10:
                    result.append(indices);materials.append(material)
    part.f=result;part.mi=materials
    print(part.name,'trimmed',touched,'overlapping source triangles')
