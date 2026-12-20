"""Drive a real-time Aurora Loom session after starting four Windows players."""
from common import *
def current():
 return next((r for r in snap()['quest']['rooms'] if r['id']=='loom'),None)
def result():
 return next((r for r in snap()['quest']['results'] if r['room']=='loom'),None)
def play(label):
 level=label.split('-')[0]
 n=1 if 'solo' in label else 4
 prefix='loom-'+label+'-'+str(time.time_ns())
 (d/'phase.tmp').write_text(prefix)
 (d/'phase.tmp').replace(d/'phase')
 time.sleep(.06)
 print('START',prefix,flush=True)
 host('reset')
 host('difficulty',level=level)
 host('deal',size=n)
 cue(prefix+'-load','loom',state=True)
 time.sleep(.3)
 host('start',room='loom',team=1)
 waitfor(current,'room start')
 shots=[]
 def shot(tag,visual=True):
  name=prefix+'-'+tag
  cue(name,'loom',state=True,capture=visual)
  write(name+'-authority.json',snap()['quest'])
  shots.append(name)
 time.sleep(.73)
 shot('first')
 start=current()
 print('OPEN',str(start)[:530])
 seen=set()
 steps=[]
 for _ in range(20):
  if result():break
  s=current()['state']
  j=s['attempt']
  assert j not in seen
  seen.add(j)
  target=s['start']+int(s['duration']*(1-s['center'] if s['reverse'] else s['center'])+.5)
  early= 'miss' in label and j==1
  at=s["start"]+4 if early else target
  # Wait for the clock on the owning client. No server-side button injection.
  if j==1 and not early:
   waitfor(lambda:snap()['tick']>=s['start']+7,'first sweep',7)
   shot('needle')
  waitfor(lambda:snap()['tick']>=at-17,'beat',7)
  before=snap()['tick']
  for station in s['active']:
   name=prefix+'-'+str(j)+'-'+str(station)
   cue(name,'loom',actor=s['owners'][station],attempt=j,begun=start['begun'],when=at,act=dict(action='quest_press',button=station))
   log=read(d/(roles[actors.index(s['owners'][station])]+'.log'))
   assert (' TARGET '+name+' True' in log or ' STALE '+name in log),name
  waitfor(lambda:result() or current()['state']['attempt']>j or current().get('finale'),'next beat',5)
  end=current()
  after=snap()['tick']
  steps.append(dict(state=s,target=target,before=before,after=after,response=end))
  print('BEAT',j,s['round'],s['active'],target,before,after,end['state']['last'] if end else 'end',flush=True)
  if not end or end.get('finale') or result():break
  if (s['round'] in (s['rounds']//2-1,s['rounds']-2) and end['state']['round']>s['round']) or early:
   time.sleep(.25)
   shot('miss' if early else 'duet' if s['round']==s['rounds']-2 else 'mid')
 time.sleep(.60)
 shot('cloth')
 proof=waitfor(result,'result',12)
 time.sleep(.82)
 for test in range(20):
  name=prefix+'-verify'+str(test)
  cue(name,'loom',state=True)
  if all(proof in json.loads(read(d/(r+'-'+name+'.json')))['quest']['results'] for r in roles):break
  time.sleep(.27)
 else:raise AssertionError('Score did not arrive')
 shot('done',False)
 for r in roles:
  out=json.loads(read(d/(r+'-'+shots[-1]+'.json')))
  assert out['actor']==actors[roles.index(r)] and sorted(actors)==sorted(out['peers'])
  assert proof in out['quest']['results']
 assert proof['outcome']=='solved' and proof['points']>0 and proof['mistakes']>=int('miss' in label),proof
 assert len(steps[-1]['state']['active'])==min(n,2)
 waitfor(lambda:not current()['team'],'completion release',8)
 for test in range(24):
  time.sleep(.18)
  name=prefix+'-exit'+str(test)
  cue(name,'loom',state=True)
  observed=[json.loads(read(d/(r+'-'+name+'.json'))) for r in roles]
  if all(g['actor']==a and sorted(g['peers'])==sorted(actors) and g['quest']['results']==[proof] and not next(t for t in g['quest']['rooms'] if t['id']=='loom')['team'] and all(v.get('wing') is None for v in g['players'] if v['actor'] in actors) for g,a in zip(observed,actors)):break
 else:raise AssertionError('exit replication')
 write(name+'-authority.json',snap()['quest'])
 write('loom-'+label+'.json',dict(actors=actors,shots=shots,proof=proof,steps=steps,players=n,exit=name))
 (d/'phase.tmp').write_text('idle')
 (d/'phase.tmp').replace(d/'phase')
 print('PASS',label,proof,flush=True)
for label in sys.argv[2:]:
 play(label)
