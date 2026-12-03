"""What stands along the express's line: lanterns on the dark stretches and spruces on the outer side of the loop.
Reads the line from Server/data/cabaret.json and writes `line_lamps` and the spruces marked `line` into
Mod/Grounds/layout.json (run Server/export_map.py --props-only afterwards: the server's colliders come from there).
    python3 Authoring/line_dressing.py
"""
import json,math,pathlib,random
root=pathlib.Path(__file__).resolve().parents[1]
m=json.loads((root/'Server/data/cabaret.json').read_text());path=m['express_path'];bounds=m['bounds']
layout_path=root/'Mod/Grounds/layout.json';layout=json.loads(layout_path.read_text())
n=len(path);along=[0.0]
for i in range(n):along.append(along[-1]+math.dist(path[i],path[(i+1)%n]))
length=along[-1]
def at(s):
 s%=length;i=max(0,min(n-1,next(k for k in range(n) if along[k+1]>=s)));a,b=path[i],path[(i+1)%n];t=(s-along[i])/max(1e-6,along[i+1]-along[i])
 return [a[k]+(b[k]-a[k])*t for k in range(3)]
def frame(s):
 here,ahead=at(s),at(s+1.5);wx,wz=ahead[0]-here[0],ahead[2]-here[2];d=math.hypot(wx,wz) or 1;wx,wz=wx/d,wz/d
 # The line runs round the estate clockwise seen from above: the outside is on the left of the way one travels.
 return here,(wx,wz),(-wz,wx)
# Lanterns: nine metres apart on the stretches that had no light of their own (the audit of 2.16), 1.75 m out from the middle of the track.
lamps=[]
for a,b in ((88,124),(146,194),(216,262)):
 count=round((b-a)/9);
 for k in range(count+1):
  s=a+(b-a)*k/count;here,way,out=frame(s);lamps.append([round(here[0]+out[0]*1.75,3),round(here[1],3),round(here[2]+out[1]*1.75,3)])
layout['line_lamps']=lamps
# Spruces: in twos and threes on the outside, five to seven and a half metres from the track, clear of everything that stands already.
rng=random.Random(216);trees=[t for t in layout['trees'] if not t.get('line')];taken=[t['at'] for t in trees]+[p['at'] for p in layout['props']]+[list(l) for l in layout['lamps']]+[[l[0],l[2]] for l in lamps]
track=[(p[0],p[2]) for p in path];added=[]
s=62.0
while s<270:
 here,way,out=frame(s)
 for k in range(rng.choice((2,3,3))):
  off=5.0+rng.random()*2.6;slide=(rng.random()-.5)*5.0;x=here[0]+out[0]*off+way[0]*slide;z=here[2]+out[1]*off+way[1]*slide
  if not (bounds[0]+1.5<x<bounds[2]-1.5 and bounds[1]+1.5<z<bounds[3]-1.5):continue
  if min(math.hypot(x-tx,z-tz) for tx,tz in track)<4.4:continue
  if any(math.hypot(x-q[0],z-q[1])<2.4 for q in taken):continue
  tree=dict(at=[round(x,2),round(z,2)],kind=rng.choice((0,1,1,2)),turn=rng.randrange(360),scale=round(.82+rng.random()*.5,2),line=True);added.append(tree);taken.append(tree['at'])
 s+=11+rng.random()*7
layout['trees']=trees+added
layout_path.write_text(json.dumps(layout,indent=1)+'\n')
print(len(lamps),'lanterns along the line;',len(added),'spruces outside it (',len(trees),'elsewhere )')
