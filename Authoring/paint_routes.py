"""Run with the same dependencies as paint_village.py to bake the other places.
The regular layout generator also writes references to this file's packed meshes.
"""
from pathlib import Path
import gzip, tempfile
from paint_village import (build_baker,PAINT,WOOD,BRASS,BULB,SNOW,FROST,VELVET,ENAMEL,ALLOY,STONE,
                            FUR,SIDING,PALETTE,FOLDER,bake,u32)
import places

MASONRY,BARK,TILE,STARFIELD,PLANET=range(17,22)
PALETTE.update({
    'Bark':(0x874735,BARK,.67),'Coals':(0xff5515,BULB,.8),
    'Down':(0xaba5b7,FUR,.97),'Fresh snow':(0xdfefff,SNOW,.81),
    'Hemp':(0xdbab70,VELVET,.97),'Ivory':(0xffebc4,PAINT,1.2),
    'Icicle':(0x97cdfa,FROST,.71),'Oak':(0xb06b46,WOOD,1),
    'OakLight':(0xe8a970,WOOD,1.06),'Quill':(0x4c5261,FUR,1.05),
    'Snow face':(0xfff5e3,FUR,1.21),'Spruce shadow':(0x174640,PAINT,.65),
    'Ice blue':(0x75c8eb,FROST,.84),'Slate tile':(0x657597,TILE,.98),
    'Stove brick':(0xba5840,MASONRY,.99),'Tunnel slate':(0x495671,STONE,.72),
    'Warm copper':(0xe68850,BRASS,1.18),'Moon shadow':(0x172348,ENAMEL,1),
    'Planet vermilion':(0xe44e3e,PLANET,1.42),'Polar blue':(0x33bde7,PLANET,1.34),
    'Starlit':(0x1f3261,STARFIELD,1.21),'Night pine':(0x124244,SIDING,1.19),
    'Plum':(0x76345e,VELVET,1.1),'Wool':(0x932444,VELVET,1.13),
    'Vellum':(0xffe2ab,PAINT,1.42),'Ruby':(0xf83031,ENAMEL,1.16),
    'Frosted silver':(0xc7e1f9,ALLOY,1.3),'Glacier':(0x88bbff,PLANET,1.1),
    'Midnight':(0x1c2e5d,PAINT,1.16),'Tanned leather':(0xa7492c,VELVET,1.02),
    'Soft gold':(0xffd063,PAINT,1.21),'Forest cloth':(0x26817d,VELVET,.96),
    'Mint glass':(0x3cfdd9,BULB,1),'Lantern red':(0xfe3016,BULB,.9),
    'Night steel':(0x424e6a,ALLOY,1.18),'Celestial':(0xffd16b,PLANET,1.24),
})
def lights(key,lamps):
    def lamp(q):
        return (*q['at'],*q.get('colour',(1,.565,.245)),q['level']*.94,q['reach'])
    result=[lamp(q) for q in lamps[key]]
    amber=(1,.601,.269)
    ice=(.29,.65,1.)
    def add(x,y,z,power,reach,col=amber):result.append((x,y,z,*col,power,reach))
    if key=='boiler':
        add(-4.9,-2.27,-24.71,1.48,3.6)
        add(-5.72,-3.26,-24.23,1.11,1.76,(1,.24,.05))
        add(3.49,-2.24,-23.51,1.35,2.82,(.44,.68,1))
        add(2.06,-1.96,-23.41,1.23,3.43,(.71,.31,.78))
        add(5.33,-2.22,-17.766,.89,3.13)
        add(3.27,-1.926,-16.98,1.08,3.38,ice)
        add(4.31,-2.39,-18.88,.72,2.52)
        add(-2.6,-2.22,-16.3,.38,2.43)
        add(-.69,-2.27,-18.22,1.71,3.61)
        add(-.91,-2.08,-14.2,1.03,3.63,ice)
    if key=='owlpost':
        add(38.72,6.72,-20.34,1.71,3.49)
        add(38.87,7.11,-23.77,2.19,3.69)
        add(41.15,1.241,-31.94,.78,1.64)
        add(39.9,6.05,-20.61,1.18,2.61,(1,.34,.1))
    if key=='rooftops':
        add(-.936,5.46,-39.57,1.91,3.07,ice)
        add(-9.826,5.349,-30.454,1.18,2.31)
        add(.571,6.124,-30.523,1.01,2.62)
    return result

def render(sheets,lamps):
    from surface_overlap import trim_parts
    for name,parts in sheets.items():
        trim_parts(parts,name)
    groups=[([(key,sheets[key])],size,3,22,lights(key,lamps)) for key,size in
            [('boiler',4096),('owlpost',3072),('rooftops',3072)]]
    moving=[(k,v) for k,v in sheets.items() if k not in lamps and '.flight.air.' not in k]
    groups.append((moving,3072,4,26))
    # Keep the landscape out of the small mechanical parts' texture budget.
    flight=[(k,v) for k,v in sheets.items() if '.flight.air.' in k]
    groups.append(([(k,v) for k,v in flight if not k.endswith('.terrain')],2048,4,24))
    groups.append(([(k,v) for k,v in flight if k.endswith('.terrain')],2048,2,8))
    with tempfile.TemporaryDirectory() as temp:
        exe=Path(temp)/'bake'
        build_baker(exe)
        raw=u32(len(groups))+b''.join(bake(exe,*g) for g in groups)
        path=FOLDER/'winterplaces.bin'
        path.write_bytes(gzip.compress(raw,compresslevel=5,mtime=0))
        print(path,path.stat().st_size,len(sheets),'meshes')

if __name__=='__main__':places.main(bake_routes=render)
