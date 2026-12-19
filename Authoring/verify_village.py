"""Check the shipped village art, its mesh counts and both train clearances."""
import gzip
import json
import struct
from pathlib import Path
from math import isfinite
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
        assert pages==(6 if filename=='winterplaces.bin' else 4)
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
                for tri in struct.iter_unpack('<15f',stream.read(vertices*20)):
                    assert all(map(isfinite,tri)),name
                    assert all(0<=tri[i+j]<=1 for i in (0,5,10) for j in (3,4)),name
                    area=cross(sub(tri[5:8],tri[:3]),sub(tri[10:13],tri[:3]))
                    assert dot(area,area)>1.e-20,name
                print(' ',name,vertices//3,'triangles')
        assert not counts and not stream.read(1)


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
    verify_clearance(places,route['lock']['stars']['line']['ride'])
