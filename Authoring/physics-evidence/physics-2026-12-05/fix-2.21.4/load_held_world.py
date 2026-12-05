"""Reproduce a controlled 60-holder workload against the socket of an actual packaged server.
Pass an unpacked directory containing red-native-world and data/cabaret.json, then output.json.
First thirty players walk off their spawn positions. The next thirty reuse them.
Every player grabs a distinct cube through the public room protocol; no private server mutation.
"""
import hashlib, itertools, json, math, pathlib, socket, subprocess, sys, tempfile, time
src=pathlib.Path(sys.argv[1]).resolve(); out=pathlib.Path(sys.argv[2]).resolve()
exe=src/'red-native-world'; shipped=src/'data/cabaret.json'; mp=json.loads(shipped.read_bytes())
def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def q(a,p): return sorted(a)[int((len(a)-1)*p/100)]
pts=[[-7.5+3*(i%6),8.55,-42+6*(i//6)] for i in range(30)]
mp['arrivals']=pts
mp['quest']=None  # This synthetic arrangement replaces the quest's required prop kinds.
# Remove only synthetic overflow anchors; participants reuse each primary anchor twice.
mp['colliders'].extend([dict(name='QA overflow blocker',center=[0,1,-23.8],size=[22,2,19],yaw=0),
                        dict(name='QA raised deck',center=[0,7.9,-30],size=[22,.2,35],yaw=0)])
mp['props']=[dict(kind='crate',shape=dict(type='box',size=[.34,.34,.34]),
                  mass=.7,position=[x,8.17,z+offset]) for offset in [2.8,-1.4] for x,y,z in pts]
events=[]; modern=None
with tempfile.TemporaryDirectory(prefix='hold60-') as d:
 root=pathlib.Path(d); model=root/'map.json'; model.write_text(json.dumps(mp,separators=(',',':'))); state=root/'st'
 log=(root/'world.log').open('w'); p=subprocess.Popen([exe,state,model],stdout=log,stderr=log)
 try:
  end=state/'bridge.sock'
  for _ in range(600):
   if end.exists() or p.poll() is not None: break
   time.sleep(.01)
  if not end.exists():raise RuntimeError((root/'world.log').read_text())
  with socket.socket(socket.AF_UNIX,socket.SOCK_STREAM) as s:
   s.connect(str(end));s.settimeout(10);f=s.makefile('rb');ids=itertools.count(1);room='Load60Hands'
   def rpc(*commands):
    requests=[(next(ids),c) for c in commands]
    s.sendall(b''.join(json.dumps(dict(v=1,id=i,command=c),separators=(',',':')).encode()+b'\n' for i,c in requests))
    result=[]
    for i,c in requests:
     raw=f.readline();r=json.loads(raw);assert r['id']==i and r['ok'],(i,c,r);result.append((r['data'],len(raw)))
    return result
   def cmd(op,**fields):return dict(op=op,room=room,**fields)
   def input(a,seq,direction=(0,0),yaw=0,pitch=0,**extra):return cmd('input',actor=a,input=dict(seq=seq,direction=direction,yaw=yaw,pitch=pitch,**extra))
   def snap():return rpc(cmd('snapshot'))[0][0]
   def join(a):return rpc(cmd('join',actor=a,name=f'Holder{a}'))
   rpc(cmd('create'),cmd('open',open=True))
   for a in range(1,31): join(a)
   t0=time.perf_counter()
   for seq in range(1,40):
    time.sleep(max(0,t0+(seq-1)*.02-time.perf_counter()))
    rpc(*[input(a,seq,(0,1)) for a in range(1,31)])
   rpc(*[input(a,40) for a in range(1,31)])
   for a in range(31,61):join(a)
   time.sleep(.18)
   before=snap(); assert len(before['players'])==60
   modern='throw_aim' in before['implemented']
   players={pl['actor']:pl for pl in before['players']}
   aims={}; points={}
   for a in range(1,61):
    pos=players[a]['position']; eye=[pos[0],pos[1]+.65,pos[2]]; point=before['props'][a-1][:3]; dx,dy,dz=[x-y for x,y in zip(point,eye)]
    yaw,pitch=math.degrees(math.atan2(dx,dz)),-math.degrees(math.atan2(dy,math.hypot(dx,dz)))
    aims[a]=yaw,pitch;points[a]=[eye[0],eye[1]-.1,eye[2]+(1.4 if a<=30 else -1.4)]
   rpc(*[input(a,41,yaw=aims[a][0],pitch=aims[a][1]) for a in range(1,61)])
   rpc(*[cmd('action',actor=a,action=dict(action='prop_grab',prop=a-1,point=before['props'][a-1][:3])) for a in range(1,61)])
   t0=time.perf_counter(); stamps=[];ticks=[];delays=[];ages=[];sizes=[];holds=[];payloads=[]
   for sample in range(1,401):
    seq=sample+41; commands=[]
    for a in range(1,61):
     x,y,z=points[a]; t=sample*.05 + a*.31; commands.append(input(a,seq,yaw=aims[a][0],pitch=aims[a][1],pull=[x+.18*math.sin(t),y+.1*math.cos(t),z],turn=[0,0,0,1]))
    time.sleep(max(0,t0+(sample-1)*.02-time.perf_counter()));start=time.perf_counter(); replies=rpc(*commands,cmd('snapshot'));endtm=time.perf_counter()
    world,size=replies[-1];held=sum(pl['grab']==pl['actor']-1 for pl in world['players']); hands=sum('hand_prop' in pl and pl['hand_prop'][0]==pl['actor']-1 and pl['hand_prop'][15]>>1==1 for pl in world['players'])
    assert held==60 and hands==(60 if modern else 0),(sample,held,hands)
    if sample>10:
     holds.append(held);payloads.append(hands);stamps.append(endtm); ticks.append(world['tick']); sizes.append(size);delays.append((endtm-start)*1000);ages.extend(seq-pl['ack'] for pl in world['players'])
   info=rpc(dict(op='status'))[0][0]
   row=dict(binary_sha256=sha(exe),shipped_map_sha256=sha(shipped),fixture_sha256=sha(model),players=60,distinct_props_held_min=min(holds),owner_payloads_per_snapshot_min=min(payloads),owner_payloads_per_snapshot_max=max(payloads),props=len(world['props']),sample_count=len(stamps),configured_hz=info['tick_hz'],measured_wall_hz=round((ticks[-1]-ticks[0])/(stamps[-1]-stamps[0]),3),scheduled_hz=round((ticks[-1]-ticks[0])/((len(ticks)-1)*.02),3),step_p99_us=info['step_p99_us'],step_max_us=info['step_max_us'],snapshot_reply_median_bytes=q(sizes,50),batch_p50_ms=round(q(delays,50),3),batch_p99_ms=round(q(delays,99),3),batch_max_ms=round(max(delays),3),ack_age_p99_samples=q(ages,99),ack_age_max_samples=max(ages),physics_errors=info['physics_errors'])
   out.write_text(json.dumps(row,indent=2)+'\n');print(json.dumps(row),flush=True)
 finally:
  if p.poll() is None:p.terminate()
  p.wait(timeout=5);log.close()
