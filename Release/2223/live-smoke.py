from pathlib import Path
import json,time,uuid,os,subprocess
control=Path('/Users/server/repomods-luxon/native-live/control')
room='Screen2223-check-'+str(int(time.time()));identity={'app':'99515094-45b7-4c98-ab70-a448c548c83d','version':'v0.5.4.net3.native1','room':room}
def rpc(action,**extra):
 rid=str(uuid.uuid4())+'.json';f=control/'inbox'/rid;tmp=f.with_suffix('.tmp');tmp.write_text(json.dumps(dict(identity,action=action,**extra)));tmp.rename(f)
 for _ in range(100):
  out=control/'outbox'/rid
  if out.exists():
   r=json.loads(out.read_text());assert r.get('ok'),r;return r
  time.sleep(.1)
 raise RuntimeError('control reply timeout '+action)
created=False;proc=None
try:
 rpc('create');created=True;rpc('open');actor=Path('/tmp/'+room+'.actor')
 env=dict(os.environ,NATIVE_PROBE_HOST='62.238.48.69',NATIVE_PROBE_PORT='27000',NATIVE_PROBE_NAME_SERVER='1',NATIVE_PROBE_ROOM=room)
 proc=subprocess.Popen(['/Users/server/.dotnet/dotnet','/tmp/screen-smoke-out/ScreenSmoke.dll',str(actor)],env=env)
 for _ in range(300):
  if actor.exists():rpc('role',actor=int(actor.read_text()),role='host');break
  if proc.poll() is not None:raise RuntimeError('probe exited before role')
  time.sleep(.1)
 result=proc.wait(timeout=100);assert result==0,'smoke failed'
finally:
 if proc is not None and proc.poll() is None:proc.terminate();proc.wait(timeout=5)
 if created:
  rpc('close')
  for _ in range(50):
   r=next((r for r in json.loads((control/'state.json').read_text())['rooms'] if r['room']==room),None)
   if not r or not r['players']:break
   time.sleep(.1)
  if r and not r['players']:rpc('delete');print('Removed own empty test room',room)
  elif r:print('Own test room remains occupied; not deleting',room)
