import os,json,time,subprocess as sp,sys
from pathlib import Path
rooms='telegraph boiler memory belfry photolab greenhouse loom voyage safe chest cellar kitchen mirrors curling bridge floor library warehouse range scales snowman wardrobe mailrush'.split()
group=sys.argv[1];level={'r3':'hard','r2':'normal','r4':'normal','r1':'easy'}[group]
for _ in range(360):
 if Path(group,"builds.json").exists():break
 time.sleep(1)
os.chdir(group)
d=Path('run')
def joined():
 return all((d/(c+'.log')).exists() and ' JOIN ' in (d/(c+'.log')).read_text(encoding='utf-8-sig') for c in 'ABCD')
def healthy():
 if (d/'stop').exists() or any(d.glob('?.failed')):raise RuntimeError(group+' stopped')
for i in range(450):
 healthy()
 if joined():break
 time.sleep(1)
else:raise RuntimeError('Unity lobby timeout')
def attempt(room,n):
 healthy()
 job=room+'-'+level; report=d/(job+'.json')
 if report.exists():return True
 print(time.strftime('%H:%M:%S'),group,job,n,flush=True)
 mode=['weave.py','run',level] if room=='loom' else ['play.py','run',job]
 start=time.time_ns()
 with open('go.log','a') as out:
  try:rc=sp.run([sys.executable,'-Bu',*mode],stdout=out,stderr=sp.STDOUT,timeout=660).returncode
  except sp.TimeoutExpired:rc=124
 time.sleep(.1)
 ok=report.exists()
 with open('attempts.jsonl','a') as f:f.write(json.dumps(dict(job=job,start=start,stop=time.time_ns(),rc=rc,passed=ok))+'\n')
 if not ok:print('FAILED',group,job,flush=True)
 return ok
todo=sys.argv[2:] or rooms
for room in todo:
 assert room in rooms
 for n in range(1,3):
  if attempt(room,n):break
  if (d/'stop').exists() or any(d.glob('?.failed')):
   print('Aborting group after client shutdown',group,flush=True)
   sys.exit(1)
  if room in ['wardrobe','loom']:break
  if (d/'hold-retry').exists():break
print('REMAINING',group,[r for r in todo if not (d/(r+'-'+level+'.json')).exists()],flush=True)
