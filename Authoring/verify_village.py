"""Check the shipped village and library art, the furniture and both train clearances."""
import gzip
import json
import struct
from pathlib import Path
from math import hypot, isfinite, tau
from io import BytesIO
from PIL import Image
from places import cross, sub, dot

ROOT = Path(__file__).resolve().parents[1]
assets = ROOT / 'Mod/Places'


def verify_art(data):
    counts = {k:data['night'][k] for k in ('engine','coach','rod','route')}
    village = data['village']
    counts.update({k:village[k] for k in ('town','shade','bell','dance')})
    counts.update({'bird'+str(i):c for i,c in enumerate(village['birds'])})
    verify_bundle('songbird.bin',counts)


def verify_bundle(filename,counts):
    counts=counts.copy()
    with gzip.open(assets/filename,'rb') as stream:
        def number():
            return struct.unpack('<I',stream.read(4))[0]
        pages=number()
        assert pages=={'winterplaces.bin':7,'songbird.bin':4,'moondoor.bin':16}[filename]
        for page in range(pages):
            with Image.open(BytesIO(stream.read(number()))) as tex:
                tex.load()
                assert tex.mode=='RGB' and max(tex.size)<=4096
                print('Sheet',page,tex.size)
            for _ in range(number()):
                name=stream.read(stream.read(1)[0]).decode()
                vertices=number()
                expected=counts.pop(name)
                assert vertices>0 and vertices%3==0,name
                assert expected is None or vertices==expected*3,name
                packed=stream.read(vertices*20)
                if filename=='moondoor.bin':
                    verify_star_tide(name,packed)
                for tri in struct.iter_unpack('<15f',packed):
                    assert all(map(isfinite,tri)),name
                    assert all(0<=tri[i+j]<=1 for i in (0,5,10) for j in (3,4)),name
                    area=cross(sub(tri[5:8],tri[:3]),sub(tri[10:13],tri[:3]))
                    assert dot(area,area)>1.e-20,name
                print(' ',name,vertices//3,'triangles')
        assert not counts and not stream.read(1)


def verify_star_tide(name,packed):
    """Check the swept clearances of the clock and both skies."""
    if name not in ('rose','abyssOrbit','undertow','gear','sky','roofEast','roofWest'):
        return
    points = [(x,y,z) for x,y,z,u,v in struct.iter_unpack('<5f',packed)]
    if name=='rose':
        # The wind rose turns inside the face of the clock.
        assert all(y<.046 and hypot(x,z-3.8)<1.474 for x,y,z in points),name
    elif name in ('abyssOrbit','undertow'):
        assert all(-44<y<-7 and hypot(x,z)<3.3 for x,y,z in points),name
    elif name=='gear':
        assert all(hypot(x,y)>2.01 for x,y,z in points),name
    elif name=='sky':
        assert all(3.2-1e-4<=y<24 for x,y,z in points),name
    else:
        from pocket_room import DEPTH, HALF_WIDTH
        side=1 if name=='roofEast' else -1
        for x,y in ((side*HALF_WIDTH,3.22),(0,5.5)):
            for z in (0,DEPTH):
                assert any(abs(x-a)+abs(y-b)+abs(z-c)<1e-4 for a,b,c in points),name


def verify_library():
    from places import Shape
    from pocket_room import DEPTH, HALF_WIDTH
    from moon_desk import desk
    from moon_furnishings import reading_nook, tall_clock, telescope
    from moon_tree import tree
    verify_bundle('moondoor.bin',dict.fromkeys((
        'frame','library','study','birds','hour','minute','pendulum','vermilion','azure',
        'luna','chains','rose','roofEast','roofWest','whale','sky','stars','gallery',
        'eclipse','abyss','abyssOrbit','spiral','archive','blueSpiral','abyssSky',
        'flights','paradox','gear','tideHand','inversion','undertow')))
    footprints = json.loads((ROOT/'Server/data/library.json').read_text())
    makers = (desk,reading_nook,telescope,tree,tall_clock)
    assert len(footprints)==len(makers)
    for build,box in zip(makers,footprints):
        group = Shape()
        build(group,[])
        x,y,z = zip(*(v for p in group.parts.values() for v in p['v']))
        offset = DEPTH-7 if build==desk else 0
        bounds = (min(x),min(z)+offset,max(x),max(z)+offset)
        # Allow trim, padded edges and small gaps beside the angled furniture.
        for i,(edge,limit) in enumerate(zip(bounds,box)):
            assert -.005 <= (edge-limit)*(1 if i<2 else -1) <= .16, (build.__name__,bounds,box)
        left,front,right,back=box
        assert -HALF_WIDTH<=left<right<=HALF_WIDTH and 0<front<back<=DEPTH
        assert left>=1.9 or right<=-1.9 or front>=6.7, (build.__name__,'runner blocked')
        assert 0<=min(y)<.1 and max(y)<2.65, (build.__name__,'floor or flock clearance')
    print('All five furniture groups fit their footprints and leave the runner clear.')
    verify_archive()


def verify_archive():
    from moon_stairs import DATA, TRACK, TURN, TURNS, FLOOR, polar, solids
    from moon_archive import archive
    from moon_descent import PATH, DEPTH, FLIGHTS, walk
    from moon_inversion import inversion, upper_walk, SEGMENTS
    import numpy as np
    boxes=json.loads(DATA.read_text())
    _,_,fixtures=archive()
    _,_,village,destinations=inversion()
    assert boxes==solids(fixtures,village),'Rebake moondoor.bin and library_stairs.json together'
    path=json.loads(PATH.read_text())
    assert path==walk(destinations),'Host walk and staircase differ'
    assert abs(min(y for x,y,z in path)-FLOOR+DEPTH)<1e-5
    # Intersect a vertical ray with the local +Y faces of all oriented boxes
    # in both spirals, on every landing and along both branches and the loop.
    u,v,w,width,h,d,a,b=np.asarray(boxes).T
    assert np.all(np.minimum(np.minimum(width,h),d)>0)
    assert np.count_nonzero(b)==2*36*TURNS+FLIGHTS+20+3*SEGMENTS
    a,b=np.radians(a),np.radians(b)
    ca,sa,cb,sb=np.cos(a),np.sin(a),np.cos(b),np.sin(b)
    def probe(x,y,z):
        side=(x-u)*ca-(z-w)*sa
        run=(x-u)*sa+(z-w)*ca
        # Use the upward-facing plane even for the high side of a bend.
        along=(run-np.sign(cb)*h*.5*sb)/cb
        hit=(abs(side)<=width/2+1e-6)&(abs(along)<=d/2+1e-6)
        tops=(v+h*.5*abs(cb)-along*sb)[hit]
        assert np.any(abs(tops-y)<.01),('unsupported step',x,y,z)
        assert np.all((tops<=y+.01)|(tops-h[hit]/abs(cb[hit])>y+1.9)),('blocked step',x,y,z)
    for turn in np.linspace(0,TURNS,8*36*TURNS+1):
        probe(*polar(tau*turn,TRACK,-TURN*turn))
    count=0
    for start,end in zip(path,path[1:]):
        samples=1+int(np.linalg.norm(np.subtract(start,end))/.04)
        for p in np.linspace(start,end,samples+1):
            probe(*p)
            count+=1
        # Check directly inside each ramp end. A player capsule bridges
        # narrow seams that point probes and footstep rays can miss.
        if abs(start[1]-end[1])>2.9:
            for t in (.0002,.9998):
                probe(*(start+np.subtract(end,start)*t))
                count+=1
    print(len(boxes),'solids,',np.count_nonzero(b),'ramps and',len(fixtures),'archive fixtures verified.')
    print(count,'floor samples on the abyss route down to',round(FLOOR-DEPTH,2),'m.')
    # Measure the actual tilted slabs along the local up vector. Project
    # points into each box and check standing capsule clearance as well.
    from moon_descent import WELL_Z
    def clearance(p,up):
        x,y,z=p
        def local(lift):
            dx=x-u
            dy=FLOOR+y+lift*up[1]-v
            dz=WELL_Z+z+lift*up[2]-w
            run=dx*sa+dz*ca
            return (abs(dx*ca-dz*sa)-width*.5,abs(dy*cb+run*sb)-h*.5,abs(run*cb-dy*sb)-d*.5)
        assert min(np.maximum.reduce(local(0)))<.006,('missing surface',p)
        for lift in (.205,.55,.9,1.25,1.5):
            assert min(sum(np.maximum(0,m)**2 for m in local(lift)))>.193**2,('blocked capsule',p,lift)
    for x,y,z,r,angle in [(14.1,-12,-6.9,2.34,np.pi/2),(0,-DEPTH,-14.8,3.813,np.pi)]:
        for a0 in np.linspace(0,angle,161):
            up=(0,np.cos(a0),np.sin(a0))
            for dx in (-.79,0,.79):
                clearance((x+dx,y+r*(1-up[1]),z-r*up[2]),up)
    route=upper_walk()[SEGMENTS+1:]
    for p,q in zip(route,route[1:]):
        for x,y,z in np.linspace(p,q,1+int(np.linalg.norm(np.subtract(p,q))/.1)):
            clearance((x,y-DEPTH,z),(0,-1,0))
    for y in np.linspace(-9.66,-8.4,20):clearance((14.1,y,-9.24),(0,0,1))
    print('Wall, both turns and the ceiling circuit have support and standing clearance.')


def verify_clearance(places,ride):
    x,_,z=ride['dock']
    end=z+2*ride['radius']
    solids=[c for c in places['colliders'] if c['name'].startswith('Places boiler ')
            and z<c['center'][2]<end and c['center'][1]<-.9]
    assert solids
    for c in solids:
        px,_,pz=c['center']
        w,_,d=c['size']
        assert c['yaw']==0 and abs(px-x)+w*.5<ride['straight']*.5,c
        assert pz-d*.5>z+1.2 and pz+d*.5<end-1.2,c
    print(len(solids),'collision boxes clear the train on both straights')


if __name__=='__main__':
    places=json.loads((assets/'places.json').read_text())
    route=next(p['route'] for p in places['places'] if p['id']=='boiler')
    verify_art(route['miniature'])
    verify_library()
    verify_clearance(places,route['lock']['stars']['line']['ride'])
