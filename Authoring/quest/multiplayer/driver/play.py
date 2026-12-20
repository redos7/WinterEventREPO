from common import *
from math import hypot,dist,atan2,degrees,sqrt,sin,cos,pi
import traceback,itertools,random
def phase(name):
 t=d/'phase.tmp';t.write_text(name);t.replace(d/'phase')
def notice(*a):
 print(round((time.monotonic()-t0),2),*a,flush=True)
def flat(a,b):return hypot(a[0]-b[0],a[2]-b[2])
def mix(a,b,k):return [i*(1-k)+j*k for i,j in zip(a,b)]
def centre(zone):return mix(zone['min'],zone['max'],.5)
def add(a,x=0,y=0,z=0):return [a[0]+x,a[1]+y,a[2]+z]
def near(a,b,length):return mix(a,b,length/max(.0001,flat(a,b)))
def pos(a):return pl[a]['position']
def prop(i):return w['props'][i][:3]
def state():return run.get('state') or {}
def neutral():return {'direction':[0,0],'yaw':0}
def refresh():
 global w,pl,run,tick
 w=snap();tick=w['tick'];pl={v['actor']:v for v in w['players']};run=w['quest']['rooms'][idx]
def results():return w['quest']['results']
class Done(Exception):pass
def loop():
 write('pilot',ctrl)
 old=tick
 while True:
  time.sleep(.011)
  refresh()
  if tick>old:break
  if time.monotonic()-t0>600:raise TimeoutError('server')
 if run.get('finale') or results():raise Done
 if tick>begun+50*(limit+4):raise TimeoutError('run')
 if (rid,lvl)!=('floor','hard') and not shots[1:] and tick>begun+50*midtime and all(pl[a]['grab'] is None for a in A):shot('mid')
def wait(s):
 end=tick+int(50*s)
 while tick<end:loop()
def until(f,timeout=5):
 end=tick+timeout*50
 while not f():
  if tick>end:raise TimeoutError(str(state())[:600])
  loop()
def stop(a=None):
 for i in ([a] if a else A):ctrl[i]=neutral()
def drive(a,target=None,hand=None,pace=1,face=None,brake=.11,**kw):
 m=pos(a);v=pl[a]['velocity']
 inp=neutral()
 if target is not None:
  dx=target[0]-m[0]-v[0]*brake;dz=target[2]-m[2]-v[2]*brake
  factor=min(1.02,pace/max(.001,hypot(dx,dz)))
  inp['direction']=[dx*factor,dz*factor];inp['yaw']=degrees(atan2(dx,dz))
 if hand is not None:
  inp.update(pull=hand,turn=[0,0,0,1])
  if not face:face=hand
 if face is not None:
  inp.update(yaw=degrees(atan2(face[0]-m[0],face[2]-m[2])),pitch=degrees(atan2(m[1]+.6-face[1],max(.01,flat(face,m)))))
 inp.update(kw);ctrl[a]=inp
def go(a,target,rad=.23,hand=None,timeout=9,**kw):
 end=tick+timeout*50
 while flat(pos(a),target)>rad:
  if tick>end:raise TimeoutError(('walk',a,pos(a),target,pl[a]['grab'],state()))
  drive(a,target,hand(pos(a)) if callable(hand) else hand,**kw);loop()
 drive(a,hand=hand(pos(a)) if callable(hand) else hand)
 write('pilot',ctrl)
def act(a,action,**kw):
 name=prefix+'-a'+str(next(serial))
 write('pilot',ctrl)
 cue(name,rid,actor=a,act=dict(action=action,**kw))
 if action=='quest_press':
  r=roles[actors.index(a)]
  if ' TARGET '+name+' True' not in read(d/(r+'.log')):raise AssertionError(('aim',name,a,kw,pos(a),state()))
 refresh()
def press(a,b,delay=.24):
 act(a,'quest_press',button=b);wait(delay)
def grab(a,i,point=None,auto=True):
 for attempt in range(3):
  if auto:
   drive(a,face=prop(i));wait(.21)
  act(a,'prop_grab',prop=i,point=point)
  for _ in range(13):
   loop()
   if pl[a]['grab']==i:return
  if flat(pos(a),prop(i))>2.35:go(a,near(prop(i),pos(a),1.25))
 raise AssertionError(('grab',a,i,pos(a),prop(i),pl[a]['grab']))
def release(a):
 if pl[a]['grab']!=None:
  act(a,'prop_release')
  until(lambda:pl[a]['grab']==None,3)
 stop(a)
def shot(tag,visual=True):
 name=prefix+'-'+tag
 cue(name,rid,state=True,capture=visual)
 refresh()
 observed=[json.loads(read(d/(r+'-'+name+'.json'))) for r in roles]
 for i,g in enumerate(observed):
  assert g['actor']==actors[i] and sorted(g['peers'])==list(A)
 write(name+'-authority.json',{'tick':tick,'quest':w['quest'],'players':w['players'],'props':{i:prop(i) for i in props}})
 shots.append(name)
 return observed
def play(room,level):
 global prefix,rid,idx,rd,p,c,props,lvl,A,ctrl,serial,shots,begun,limit,t0,midtime,team
 t0=time.monotonic();start=time.time_ns()
 rid=room;lvl=level
 prefix=room+'-'+level+'-'+str(start)
 idx=next(i for i,x in enumerate(defs) if x['id']==room)
 rd=defs[idx];p=rd['puzzle'];c=rd['center'];props=rd['props']
 A=tuple(sorted(actors));ctrl={};stop();serial=itertools.count(1);shots=[]
 write('pilot',ctrl);phase(prefix)
 notice('START',prefix)
 host('reset');host('difficulty',level=level)
 for a in A:host('assign',actor=a,team=1 if rid!='curling' or a<3 else 2)
 for t in range(24):
  name=prefix+'-lobby'+str(t)
  cue(name,rid,state=True)
  gs=[json.loads(read(d/(r+'-'+name+'.json'))) for r in roles]
  if all(not g['quest']['results'] and not g['quest']['rooms'][idx]['team'] and all(v.get('wing') is None for v in g['players']) for g in gs):break
  time.sleep(.2)
 else:raise AssertionError('lobby reset did not arrive')
 cue(prefix+'-load',rid,state=True)
 time.sleep(.32)
 deadline=time.monotonic()+165
 while True:
  try:host('start',room=rid,team=1);break
  except RuntimeError as e:
   if rid!='voyage' or e.args[0][-1]!='train_away' or time.monotonic()>deadline:raise
   time.sleep(3)
 if rid=='curling':host('start',room=rid,team=2)
 time.sleep(.57);refresh()
 begun=run['begun'];limit=run['limit']
 midtime={'curling':50,'voyage':18,'wardrobe':4,'telegraph':1,'memory':3,'greenhouse':4,'mirrors':4,'safe':6,'photolab':4,'boiler':6}.get(rid,9)
 notice('OPEN',run,[pos(a) for a in A])
 for n in range(8):
  gs=shot('first'+str(n))
  if all(g['quest']['rooms'][idx].get('begun')==begun for g in gs):break
  time.sleep(.25);shots.clear()
 else:raise AssertionError('start')
 attempts=0
 try:
  globals()['do_'+rid]()
  wait(6)
 except Done:pass
 stop();write('pilot',ctrl);refresh()
 if rid=='floor' and lvl=='hard':
  for tag in ['lit','swap','darkFar','relitFar','darkNear','relitNear']:
   assert prefix+'-'+tag in shots,('missing floor proof',tag)
 if run.get('finale'):shot('finale')
 waitfor(lambda:snap()['quest']['results'],'result',9)
 time.sleep(.85)
 shot('celebration')
 for n in range(24):
  gs=shot('verify'+str(n),False)
  if all(g['quest']['results']==results() for g in gs):break
  time.sleep(.21)
 else:raise AssertionError('replication')
 proof=results();notice('RESULT',prefix,proof)
 waitfor(lambda:not snap()['quest']['rooms'][idx]['team'],'completion release',8)
 for n in range(24):
  time.sleep(.18)
  gs=shot('exit'+str(n),False)
  if all(g['quest']['results']==proof and not g['quest']['rooms'][idx]['team'] and all(v.get('wing') is None for v in g['players'] if v['actor'] in actors) for g in gs):break
 else:raise AssertionError('exit replication')
 assert len(proof)==(2 if rid=='curling' else 1) and all(x['room']==rid and x['level']==level for x in proof) and any(x['outcome']=='solved' and x['points']>0 for x in proof),proof
 suffix='-edge' if os.getenv('SNOW_EDGE') else ''
 write(room+'-'+level+suffix+'.json',dict(prefix=prefix,actors=actors,shots=shots,proof=proof,begun=begun,finish=tick,wall=[start,time.time_ns()],limit=limit))
 notice('PASS',room,level)
for module in sorted(Path(__file__).parent.glob('pilot*.py')):exec(module.read_text())
if __name__=='__main__':
 for job in sys.argv[2:]:
  try:play(*job.split('-'))
  except Exception as e:
   traceback.print_exc();notice('FAILED',job,str(e)[:440])
   stop();write('pilot',ctrl)
   if any((d/(r+'.failed')).exists() for r in roles):break
  finally:phase('idle')
