import pathlib,tempfile,zipfile,hashlib,json,subprocess,socket,time,math,itertools,sys
base=pathlib.Path(__file__).parent
def pct(items,n):return sorted(items)[int((len(items)-1)*n/100)]
# Usage: python3 load_world.py <unpacked-red-native-world-directory> [report.json]
# Same AF_UNIX workload as 2.21.3: per 20 ms send n inputs and query one complete room snapshot.
binary_dir=pathlib.Path(sys.argv[1]).resolve()
out=pathlib.Path(sys.argv[2]) if len(sys.argv)>2 else base/'world-load.json'
with tempfile.TemporaryDirectory(prefix='wl-') as t:
 root=pathlib.Path(t); exe=binary_dir/'red-native-world'; mp=binary_dir/'data'/'cabaret.json'
 meta=dict(binary_sha256=hashlib.sha256(exe.read_bytes()).hexdigest(),map_sha256=hashlib.sha256(mp.read_bytes()).hexdigest(),mode='original_map',samples=400,warmup_samples=10)
 trace=[]
 for n in (1,10,30,60):
  state=root/f'state-{n}'; log=(root/f'load-{n}-world.log').open('w'); proc=subprocess.Popen([exe,state,mp],stdout=log,stderr=log)
  try:
   endpoint=state/'bridge.sock'
   for _ in range(800):
    if endpoint.exists() or proc.poll() is not None:break
    time.sleep(.005)
   if not endpoint.exists():raise RuntimeError((root/f'load-{n}-world.log').read_text())
   with socket.socket(socket.AF_UNIX,socket.SOCK_STREAM) as s:
    s.connect(str(endpoint));s.settimeout(12); f=s.makefile('rb'); ids=itertools.count(1); room='LoadTiming';seqs=itertools.count(1)
    def batch(*commands):
     reqs=[(next(ids),c) for c in commands]; s.sendall(b''.join(json.dumps(dict(v=1,id=i,command=c),separators=(',',':')).encode()+b'\n' for i,c in reqs));r=[]
     for i,c in reqs:
      rep=json.loads(f.readline()); assert rep['ok'] and rep['id']==i,(c,rep);r.append(rep['data'])
     return r
    batch(dict(op='create',room=room),dict(op='open',room=room,open=True))
    for i in range(n):batch(dict(op='join',room=room,actor=i+1,name=f'Test{i}'))
    time.sleep(.25)
    delays=[]; ages=[]; ticks=[]; stamps=[];beg=time.perf_counter()
    for seq in range(1,401):
     commands=[dict(op='input',room=room,actor=a+1,input=dict(seq=seq,direction=[math.sin(a*.5),math.cos(a*.5)],yaw=0)) for a in range(n)]
     deadline=beg+.020*(seq-1);time.sleep(max(0,deadline-time.perf_counter()))
     st=time.perf_counter(); replies=batch(*commands,dict(op='snapshot',room=room))
     sc=replies[-1];assert len(sc['players'])==n and len(sc['props'])==131
     if seq>10:delays.append((time.perf_counter()-st)*1000);ticks.append(sc['tick']);stamps.append(time.perf_counter());ages.extend(seq-p['ack'] for p in sc['players'])
    actual=(ticks[-1]-ticks[0])/((len(ticks)-1)*.020)
    info=batch(dict(op='status'))[0]
    row=dict(tick_hz_reported=info["tick_hz"], measured_wall_hz=round((ticks[-1]-ticks[0])/(stamps[-1]-stamps[0]),3),players=n,props=131,rate_hz=round(actual,3),batch_responses_p50_ms=round(pct(delays,50),3),batch_responses_p99_ms=round(pct(delays,99),3),batch_responses_max_ms=round(max(delays),3),ack_age_p99_samples=pct(ages,99),ack_age_max_samples=max(ages),world_p99_us=info['step_p99_us'],world_max_us=info['step_max_us'],physics_errors=info['physics_errors'])
    trace.append(row);out.write_text(json.dumps(dict(**meta,runs=trace),indent=2));print(json.dumps(row),flush=True)
  finally:
   if proc.poll() is None:proc.terminate()
   proc.wait(timeout=8);log.close()
