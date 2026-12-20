import sys,time,json,os,re
from pathlib import Path
d=Path(sys.argv[1])
roles="ABCD"
def read(path):
 try:return path.read_text(encoding="utf-8-sig")
 except FileNotFoundError:return ""
def write(name,data):
 p=d/name
 tmp=p.with_suffix('.part')
 tmp.write_text(json.dumps(data,ensure_ascii=False))
 tmp.replace(p)
def waitfor(fn,why,timeout=20):
 start=time.monotonic()
 while time.monotonic()-start < timeout:
  if ret:=fn():return ret
  if any((d/(r+'.failed')).exists() for r in roles): raise RuntimeError('Unity failure: '+why)
  time.sleep(.015)
 raise TimeoutError(why)
def ack(r,name):return read(d/(r+'.ack'))==name
def cue(name,room=None,**kw):
 item=dict(name=name,room=room,**kw)
 assert not any(ack(r,name) for r in roles),('duplicate cue',name)
 with (d/'events.jsonl').open('a') as out:out.write(json.dumps(item)+'\n')
 write('cue',item)
 waitfor(lambda:all(ack(r,name) for r in roles),'cue '+name,45)
def snap():
 return json.loads((d/'snapshot').read_text())
def host(verb,**kwargs):
 p=d/'ack'
 if p.exists(): p.unlink()
 write('operator.json',{'do':verb,**kwargs})
 reply=waitfor(lambda:read(p),'host '+verb)
 if reply!='ok':raise RuntimeError((verb,kwargs,reply))
 time.sleep(.12)
def mark(actor,pos):
 write('marks',[[actor,pos]])
 waitfor(lambda:not (d/'marks').exists(),'mark '+str(actor))
def join(r):
 m=re.search(r' JOIN (\d+) ',read(d/(r+'.log')))
 return int(m.group(1)) if m else None
actors=[waitfor(lambda:join(r),'join '+r,180) for r in roles]
if not all((d/(r+'-defs.json')).exists() for r in roles):
 cue('connect'+str(time.time_ns()),defs=True,state=True)
defs=json.loads((d/'A-defs.json').read_text(encoding='utf-8-sig'))['rooms']
assert len(defs)==23 and all(defs==json.loads((d/(r+'-defs.json')).read_text(encoding='utf-8-sig'))['rooms'] for r in roles)
print('LIVE',actors,len(defs),flush=True)
