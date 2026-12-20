"""Run with the same dependencies as paint_village.py to bake the other places.
The regular layout generator also writes references to this file's packed meshes.
"""
from pathlib import Path
import gzip, tempfile
from paint_village import (build_baker,PAINT,WOOD,BRASS,BULB,SNOW,FROST,VELVET,ENAMEL,ALLOY,STONE,
                            FUR,SIDING,SKY,PALETTE,FOLDER,bake,u32)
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
    # Give the deep vault its own lightmap. The station page reduces the
    # density below -3.72 m, where previously only buried faces existed.
    deep='boiler.undertide'
    moving=[(k,v) for k,v in sheets.items() if k not in lamps and '.flight.air.' not in k and k!=deep]
    groups.append((moving,3072,4,26))
    # Keep the landscape out of the small mechanical parts' texture budget.
    flight=[(k,v) for k,v in sheets.items() if '.flight.air.' in k]
    groups.append(([(k,v) for k,v in flight if not k.endswith('.terrain')],2048,4,24))
    groups.append(([(k,v) for k,v in flight if k.endswith('.terrain')],2048,2,8))
    groups.append(([(deep,sheets[deep])],2048,2,22,lights('boiler',lamps)))
    with tempfile.TemporaryDirectory() as temp:
        exe=Path(temp)/'bake'
        build_baker(exe)
        raw=u32(len(groups))+b''.join(bake(exe,*g) for g in groups)
        path=FOLDER/'winterplaces.bin'
        path.write_bytes(gzip.compress(raw,compresslevel=5,mtime=0))
        print(path,path.stat().st_size,len(sheets),'meshes')

def paint_door():
    """A separate lightmap so nothing from the grove is baked into the library."""
    from pocket_room import pocket_room
    from moon_sky import gallery, firmament, eclipse
    from moon_whale import whale
    from moon_abyss import abyss
    from moon_archive import archive
    from moon_stairs import spiral, write_solids, FLOOR, AXIS_Z
    from moon_descent import galleries, write_walk, WELL_Z, SCALE
    from moon_paradox import paradox
    from moon_inversion import inversion
    from surface_overlap import trim_parts
    PALETTE.update({
        'Peacock velvet':(0x107383,VELVET,1.51),
        'Port velvet':(0x961739,VELVET,1.12),
        'Marigold':(0xffab31,VELVET,1.35),
        'Honey silk':(0xffc36e,PAINT,1.15),
        'Cave sky':(0x151637,SKY,1.44),
        # Matches the library finishes at the end of Finish in village_bake.cpp.
        'Opaline':(0xffc45b,22,1.45),'Honey glass':(0xef7325,22,1.33),
        'Moonstone':(0xffdc82,23,1.78),'Astrolabe carpet':(0xb02944,24,1.92),
        'Dial ivory':(0xffe1a7,25,2.2),
        'Uranography':(0x203262,26,3.6),
        'Rail brass':(0xf7bc60,27,1.82),
        'Lapis':(0x3b6195,28,1.08),'Sodalite':(0x213654,28,1.08),
    })
    sheets,lamps=pocket_room()
    # The birds are authored relative to the pivot used in PocketLibrary.cs.
    px,py,pz=sheets.pop('pivot')
    flock_lamps=[(x-px,y-py,z-pz,*light) for x,y,z,*light in lamps]
    stacks,deep_lamps=abyss()
    hall,archive_lamps,furniture=archive()
    stair,stair_lamps=spiral()
    lower,lower_lamps=spiral(lower=True)
    for part in lower.parts.values():
        part['v']=[(x*SCALE,y*SCALE,(z-AXIS_Z)*SCALE) for x,y,z in part['v']]
    lower_lamps=[(x*SCALE,y*SCALE,(z-AXIS_Z)*SCALE,*light) for x,y,z,*light in lower_lamps]
    flights,flight_lamps=galleries()
    halls,hall_lamps,gear,hand=paradox()
    islands,island_lamps,island_boxes,island_walk=inversion()
    stacks.update(blueSpiral=lower,flights=flights,paradox=halls,
                  gear=gear,tideHand=hand,inversion=islands)
    sheets['archive']=places.draw_parts(hall)
    sheets['spiral']=places.draw_parts(stair)
    bay,bay_lamps=gallery()
    sky,stars=firmament()
    for key,shape in dict(stacks,whale=whale(),gallery=bay,sky=sky,stars=stars,eclipse=eclipse()).items():
        sheets[key]=places.draw_parts(shape)
    for name,parts in sheets.items():
        trim_parts(parts,name)
    # The assemblies are separate for texture density, but the stairs cast
    # real shadows onto both floors. Moving parts do not leave frozen shadows.
    hall_offset=(0,FLOOR,AXIS_Z)
    stair_offset=(0,-FLOOR,-AXIS_Z)
    study_shadows=[('library',sheets[other],(0,0,0)) for other in ('spiral','study')]
    furniture_shadows=[('study',sheets[other],(0,0,0)) for other in ('spiral','library')]
    stair_shadows=[('spiral',sheets['library'],(0,0,0)),('spiral',sheets['study'],(0,0,0)),
                   ('spiral',sheets['archive'],hall_offset)]
    well_offset=(0,0,WELL_Z-AXIS_Z)
    archive_shadows=[('archive',sheets['spiral'],stair_offset),('archive',sheets['blueSpiral'],well_offset)]
    lower_shadows=[('blueSpiral',sheets['archive'],(0,0,AXIS_Z-WELL_Z)),
                   ('blueSpiral',sheets['flights'],(0,0,0))]
    flight_shadows=[('flights',sheets['blueSpiral'],(0,0,0)),('flights',sheets['paradox'],(0,0,0))]
    hall_shadows=[('paradox',sheets['flights'],(0,0,0))]
    # Soft, cool spill from the windows and warm pools beneath the lamps.
    for k in (-1,1):
        lamps.append((k*3.19,1.56,3.91,.196,.758,1,1.59,3.36))
        lamps.append((k*2.78,2.74,3.94,1,.578,.243,1.77,3.29))
    lamps.append((-1.21,1.48,2.81,1,.631,.328,2.13,3.13))
    for x,y,z,r,g,b,power,reach in stair_lamps:
        if y>-.25:lamps.append((x,y,z,r,g,b,power*.68,reach))
        if y<FLOOR+1.8:archive_lamps.append((x,y-FLOOR,z-AXIS_Z,r,g,b,power*.81,reach))
    archive_lamps.extend([
        (-1.74,2.69,1.25,1,.536,.221,4.3,5.72),
        (1.68,2.746,-1.12,.276,.635,1,4.12,5.84),
        (0,.94,WELL_Z-AXIS_Z,.14,.755,1,2.16,3.28)])
    for x,z in ((0,1),(0,-1),(-1,0),(1,0)):
        archive_lamps.append((4.14*x,1.29,4.14*z,1,.556,.248,1.53,2.68))
        archive_lamps.append((3.13*x,2.92,3.13*z,.314,.584,1,1.95,4.39))
    stair_lamps.extend([(-.94,1.07,2.31,.342,.817,1,1.87,3.5),
                        (-1.59,FLOOR+1.42,AXIS_Z+1.11,1,.548,.268,1.85,3.32)])
    with tempfile.TemporaryDirectory() as temp:
        exe=Path(temp)/'bake'
        build_baker(exe)
        birds=sheets.pop('birds')
        moving=[(k,sheets.pop(k)) for k in ('hour','minute','pendulum','vermilion','azure')]
        def take(*names):
            return [(k,sheets.pop(k)) for k in names]
        pages=[(take('study'),3072,8,44,lamps,furniture_shadows),
               ([('birds',birds)],512,4,24,flock_lamps),
               (moving,448,4,16,[(0,.2,-.64,1,.68,.29,.83,1.96)]),
               (take('whale'),1536,5,24,[(0,-2.7,.5,.52,.85,1,3,6)]),
               (take('abyss'),2048,6,12,deep_lamps),
               (take('abyssOrbit','undertow'),1536,6,16,deep_lamps),
               (take('abyssSky'),3072,11,1),
               (take('blueSpiral'),2048,9,28,lower_lamps,lower_shadows),
               (take('flights'),4096,10,24,flight_lamps+hall_lamps+lower_lamps,flight_shadows),
               (take('paradox','gear','tideHand'),3072,10,28,hall_lamps+flight_lamps,hall_shadows),
               (take('inversion'),4096,10,24,island_lamps),
               (take('gallery'),1024,6,24,bay_lamps),
               (take('sky','stars','eclipse'),2048,7,12),
               (take('spiral'),2048,9,36,stair_lamps,stair_shadows),
               (take('archive'),4096,10,40,archive_lamps,archive_shadows)]
        pages.insert(0,(list(sheets.items()),4096,8,40,lamps,study_shadows))
        raw=u32(len(pages))+b''.join(bake(exe,*page) for page in pages)
        path=FOLDER/'moondoor.bin'
        path.write_bytes(gzip.compress(raw,compresslevel=5,mtime=0))
        write_solids(furniture,island_boxes)
        write_walk(island_walk)
        print(path,path.stat().st_size)

if __name__=='__main__':
    import sys
    if '--moon-door' in sys.argv: paint_door()
    else: places.main(bake_routes=render)
