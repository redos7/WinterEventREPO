"""Check visible coplanar overlaps within the hall's architecture and the new hero meshes."""
from collections import defaultdict
from math import hypot
from pathlib import Path
from meshio_cabaret import Vector, accessor, read_glb

PREFIXES=('15 |','16 |','17 |','21 |','22 |','23 |','25 |','26 |','31 |','32 |','33 |','34 |','35 |','36 |','Glasswater creek','Frostline','Lunar mare','Passing cirrus','Auroral curtains','01 |','02 |','03 |','05 |','06 |','07 |','12 |','13 |','14 |','Parcel ',
          'Cabaret ribbon microphone','Cabaret chandelier','Noel decorated fir',
          'Tripo chamberstick','Carillon carved fireplace','Express platform button','Cabaret proscenium','Cabaret woven aisle','Noel Express permanent way','Excursion carriage','Excursion engine','Lantern snow shed','Blue ice arcade','Solstice bell crossing','Crossing bell ','Express wreath and lamps','Express fitted chassis','Express side rod ','Express coach fairy lights','Noel spoked driving wheel')
TOL=.00015

def overlaps(first,second):
    for polygon in (first,second):
        for i,(x,y) in enumerate(polygon):
            dx=x-polygon[i-1][0];dy=y-polygon[i-1][1]
            intervals=[[a*dy-b*dx for a,b in shape] for shape in (first,second)]
            a,b=intervals
            if min(max(a),max(b))-max(min(a),min(b)) <= TOL*hypot(dx,dy):return False
    return True

def verify(mesh,doc,data):
    planes=defaultdict(list)
    for pr in mesh['primitives']:
        vertices=accessor(doc,data,pr['attributes']['POSITION'])
        ids=[i for i, in accessor(doc,data,pr['indices'])]
        for i in range(0,len(ids),3):
            tri=[Vector(vertices[j]) for j in ids[i:i+3]]
            a,b,c=tri;cross=(b-a).cross(c-a)
            if cross.length<1e-8:continue
            normal=cross.normalized();axis=max(range(3),key=lambda j:abs(normal[j]))
            normal=normal*(1 if normal[axis]>0 else -1)
            plane=tuple(round(x,4) for x in normal)+(round(normal.dot(a),4),)
            xy=[(p[(axis+1)%3],p[(axis+2)%3]) for p in tri]
            u,v=zip(*xy);lo,hi,bot,top=min(u),max(u),min(v),max(v)
            for old,x0,x1,y0,y1 in planes[plane]:
                if min(hi,x1)-max(lo,x0)<=TOL or min(top,y1)-max(bot,y0)<=TOL:continue
                assert not overlaps(old,xy),f'Coplanar overlap in {mesh["name"]} near {tuple(a)}'
            planes[plane].append((xy,lo,hi,bot,top))

if __name__=='__main__':
    doc,data=read_glb(Path(__file__).resolve().parents[1]/'Map/StarlightCabaret.glb')
    meshes=[m for m in doc['meshes'] if m['name'].startswith(PREFIXES)]
    for m in meshes:verify(m,doc,data)
    print(f'{len(meshes)} exported meshes passed the coplanar triangle-overlap check at 0.15 mm tolerance.')
