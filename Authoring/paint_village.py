"""Regenerate places.json and bake the village, its toys and the midnight train.
Requires a C++17 compiler, Python with NumPy and Pillow. No editor or lightmap server.
"""
from pathlib import Path
import gzip, io, os, struct, subprocess, tempfile
import numpy as np
from PIL import Image

ROOT=Path(__file__).resolve().parents[1]
FOLDER=ROOT/'Mod/Places'
PAINT,WOOD,BRASS,BULB,PANE,SNOW,FROST,VELVET,ENAMEL,ALLOY,ROOF,SKY,LAKE,STONE,FUR,SIDING,BREAD=range(17)
PALETTE={
    'Chestnut':(0xba6e43,WOOD,1.16),'Walnut':(0x784138,WOOD,1.03),
    'Post blue':(0x39678d,WOOD,1),'Post green':(0x197265,WOOD,1),
    'Post iron':(0x42405a,ALLOY,.82),'Orbit brass':(0xffbd50,BRASS,.87),
    'Post brass':(0xe59946,BRASS,.92),'Moon enamel':(0xfff4c5,BULB,.8),
    'Wine velvet':(0xc23444,VELVET,1.03),'Sealing wax':(0xdf4537,ENAMEL,1),
    'Night enamel':(0x213457,ENAMEL,1),'Post lamp':(0xffad41,BULB,.6),
    'Star glass':(0xffb546,BULB,.58),'Vellum':(0xffc577,PAINT,1),
    'Moon snow':(0xe1f2ff,SNOW,.94),'Village snow':(0xb4d2f0,SNOW,1.27),
    'Frost flagstone':(0x6893bf,FROST,1),'Moonlit ice':(0x6098db,FROST,.98),
    'Grotto ice':(0x4a87be,FROST,.67),'Grotto ice deep':(0x33528c,FROST,.5),
    'Crystal glass':(0x97f4ff,FROST,.8),'Aurora blue':(0x58b8ed,ENAMEL,.85),
    'Aurora violet':(0x9676de,ENAMEL,.85),'Polar blue':(0x45cffc,FROST,.8),
    'Spring enamel':(0x32ad76,ENAMEL,1),'Signal green':(0x58ebbb,BULB,.6),
    'Fox fur':(0xff773b,FUR,1.23),'Porcelain cream':(0xffedcd,FUR,1.19),
    'Owl pupil':(0x15121c,PAINT,1),'Cave sky':(0x151637,SKY,.46),'Night lake':(0x162a45,LAKE,.25),
    'Window glass':(0xffdd8b,PANE,1.32),'Patina':(0x367571,ALLOY,1.1),
    'Cream':(0xffe1ad,PAINT,1.11),'Ribbon':(0xbb264a,VELVET,1.11),
    'Rose siding':(0xb53644,SIDING,1.29),'Spruce siding':(0x1a625d,SIDING,1.29),
    'Blue siding':(0x325482,SIDING,1.29),'Brioche':(0xde9044,BREAD,1.24),
    'Copper':(0xb4592e,BRASS,1.32),'Evergreen':(0x145148,PAINT,.79),
    'Fir tip':(0x207167,PAINT,.82),'Cranberry':(0xe13a41,ENAMEL,.86),
    'Glaze':(0xffecbf,ENAMEL,1),'Cocoa':(0x743727,PAINT,1.15),
    'Peach':(0xff9279,FUR,1),'Ink':(0x192343,PAINT,1.06),
    'Cream trim':(0xf4c98a,WOOD,1),'Roof slate':(0x325271,ROOF,.84),
    'Granite':(0x615b71,STONE,1),'Porch boards':(0xb97850,SIDING,1.2),
    'Footpath':(0x91b4db,STONE,1.11),'Gilt':(0xffda7f,BRASS,1.13),
}
def lights():
    amber=(1,.586,.24)
    flame=(1,.452,.175)
    glow=[]
    def add(x,y,z,col,power,r):glow.append((x,y,z,*col,power,r))
    for x,z in ((-7.27,-2.36),(-1.3,-6.7),(4.67,-2.36)):
        add(x,-1.93,z-.385,(1,.72,.454),2.17,3.87)
        add(x,-1.836,z+1.48,amber,1.29,2.73)
        add(x,-1.82,z+2.66,amber,1.4,3.257)
        for k in (-1,1):
            for d in (-1,1):add(x+k*1.53,-2.51,z+2.46*d,flame,1.44,2.55)
            add(x+k*2.59,-2.34,z+.933,flame,1.38,2.57)
            add(x+k*1.621,-2.211,z-.81,amber,.47,1.38)
            add(x+k*.947,-2.461,z+2.45,amber,.347,1.137)
    for k in (-1,1):
        add(-1.3+k*1.904,-1.52,4.218,amber,2.41,3.32)
        add(-1.3+k*1.964,-2.361,-1.517,(.39,.573,1),.684,3.3)
    for j in range(6):
        a=j*np.pi/3
        add(-1.3+1.06*np.sin(a),-1.77,-1.45+1.06*np.cos(a),amber,.846,2.86)
    return glow

def u32(val):return struct.pack('<I',val)
def render_faces(exe,tris,pieces,palette,size,rays,mode,lamps):
    raw=struct.pack('<4i',size,rays,mode,len(palette))
    raw+=b''.join(struct.pack('<iif',*row) for row in palette.values())
    raw+=u32(len(lamps))+b''.join(struct.pack('<8f',*q) for q in lamps)
    raw+=u32(len(tris))+tris.tobytes()+u32(pieces)
    output=subprocess.run([exe],input=raw,stdout=subprocess.PIPE,check=True).stdout
    uvsize=len(tris)*24
    coords=np.frombuffer(output[:uvsize],dtype='<f4').reshape(-1,3,2)
    assert np.isfinite(coords).all() and coords.min()>=0 and coords.max()<=1
    img=Image.frombytes('RGB',(size,size),output[uvsize:])
    return coords,img

def bake(exe,items,size,mode,rays,lamps=None,casters=()):
    objects=[]
    for index,(name,parts) in enumerate(items):
        for part in parts:
            m=list(PALETTE).index(part['material'])
            tri=np.array(part['triangles'])
            pn=np.hstack([part['vertices'],part['normals']])[tri]
            a,b,c=pn[:,:,:3].transpose(1,0,2)
            assert np.isfinite(pn).all() and (np.linalg.norm(np.cross(b-a,c-a),axis=1)>1e-10).all(), (name,part['material'])
            rows=np.empty((len(tri),20),dtype='<f4')
            rows[:,:18]=pn.reshape(-1,18)
            rows.view('<i4')[:,18:]=(index,m)
            objects.append(rows)
    # Adjacent rooms can cast shadows into a page without consuming atlas
    # space. Keep these faces last, in the receiving mesh's coordinates.
    visible=sum(len(part) for part in objects)
    for target,parts,offset in casters:
        index=next(i for i,(name,_) in enumerate(items) if name==target)
        for part in parts:
            tri=np.asarray(part['triangles'])
            rows=np.zeros((len(tri),20),dtype='<f4')
            rows[:,:18].reshape(-1,3,6)[:,:,:3]=np.asarray(part['vertices'])[tri]+offset
            rows.view('<i4')[:,18:]=(index,-1)
            objects.append(rows)
    tris=np.vstack(objects)
    if lamps is None:lamps=lights() if mode==0 else []
    coords,img=render_faces(exe,tris,len(items),PALETTE,size,rays,mode,lamps)
    coords,tris=coords[:visible],tris[:visible]
    jpg=io.BytesIO()
    img.save(jpg,format='JPEG',subsampling=0,quality=95)
    image=jpg.getvalue()
    result=u32(len(image))+image+u32(len(items))
    for idx,(name,parts) in enumerate(items):
        ids=tris.view('<i4')[:,18]==idx
        verts=tris[ids,:18].reshape(-1,3,6)[:,:,:3]
        packed=np.concatenate((verts,coords[ids]),axis=2).astype('<f4')
        assert np.isfinite(packed).all()
        result+=bytes([len(name)])+name.encode()+u32(len(verts)*3)+packed.tobytes()
    return result

def build_baker(exe):
    subprocess.run([os.environ.get('CXX','c++'),'-O3','-std=c++17','-ffp-contract=off','-pthread',
                        str(Path(__file__).with_name('village_bake.cpp')),'-o',exe],check=True)

def paint(data):
    v=data['village']
    n=data['night']
    tiny=[(key,v[key]) for key in ('dance','shade','bell')]+[('bird'+str(i),b) for i,b in enumerate(v['birds'])]
    groups=[([('town',v['town'])],4096,0,28),(tiny,2048,1,28),
            ([(k,n[k]) for k in ('engine','coach','rod')],2048,1,20),([('route',n['route'])],2048,2,8)]
    with tempfile.TemporaryDirectory() as temp:
        exe=Path(temp)/'bake'
        build_baker(exe)
        raw=u32(len(groups))+b''.join(bake(exe,*g) for g in groups)
        path=FOLDER/'songbird.bin'
        path.write_bytes(gzip.compress(raw,compresslevel=6,mtime=0))
        print(path,path.stat().st_size)

if __name__=='__main__':
    from places import main
    main(paint)
