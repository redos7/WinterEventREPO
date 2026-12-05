from pathlib import Path
import json,socket,subprocess,time,argparse,tempfile
args=argparse.ArgumentParser(description='Verify a 90-degree throw on an isolated world, varying command delivery order.')
args.add_argument('world', type=Path, help='Directory containing red-native-world and data/cabaret.json')
src=args.parse_args().world.resolve()
work=tempfile.TemporaryDirectory(prefix='throw-order-')
q=Path(work.name)
state=q/'state'
data=json.loads((src/'data/cabaret.json').read_bytes())
# One existing gift within clear reach of the first arrival.
data['props'][0]['position']=[0,.2,data['arrivals'][0][2]+1.6]
file=q/'fixture.json';file.write_text(json.dumps(data))
with subprocess.Popen([str(src/'red-native-world'),str(state),str(file)],stdout=subprocess.DEVNULL,stderr=subprocess.PIPE,text=True) as proc:
 try:
  path=state/'bridge.sock'
  for _ in range(500):
   if path.exists() or proc.poll() is not None:break
   time.sleep(.01)
  if proc.poll() is not None:raise RuntimeError(proc.stderr.read())
  with socket.socket(socket.AF_UNIX,socket.SOCK_STREAM) as s:
   s.settimeout(4);s.connect(str(path))
   with s.makefile('rb') as f:
    i=0
    def call(op,**kw):
     global i
     i+=1;s.sendall(json.dumps({'v':1,'id':i,'command':dict(op=op,**kw)}).encode()+b'\n')
     a=json.loads(f.readline());assert a['id']==i and a['ok'],a;return a['data']
    print(call("status")['engine'])
    for scenario in ["input-before-throw","throw-before-input","next-input-lost"]:
     room="QA"+scenario.replace('-','');call("create",room=room);call("open",room=room,open=True);call("join",room=room,actor=1,name="test")
     def snap():return call("snapshot",room=room)
     seq=0
     def inp(yaw,pitch):
      global seq
      seq+=1;return call('input',room=room,actor=1,input={'seq':seq,'direction':[0,0],'yaw':yaw,'pitch':pitch})
     time.sleep(.22)
     inp(0,25);time.sleep(.03);call('action',room=room,actor=1,action={'action':'prop_grab','prop':0})
     for _ in range(30):
      inp(0,-10);time.sleep(.025)
     b=snap();assert b['players'][0]['grab']==0
     assert 'throw_aim' in b['implemented']
     if scenario=='input-before-throw':inp(90,-10)
     call('action',room=room,actor=1,action={'action':'prop_throw','strength':1,'aim':{'prop':0,'tick':b['tick'],'yaw':90,'pitch':-10}})
     if scenario=='throw-before-input':inp(90,-10)
     b=snap()  # start the five measured ticks after both submitted commands have returned
     a=b
     while a['tick']<b['tick']+5:
      time.sleep(.003);a=snap()
     d=[round(a['props'][0][k]-b['props'][0][k],4) for k in range(3)]
     print(scenario,'ticks',b['tick'],a['tick'],'dx,dy,dz',d)
     assert a['players'][0]['grab'] is None
     assert d[0]>.4 and abs(d[2])<.05
 finally:
  proc.terminate()
  proc.wait(timeout=5)
  work.cleanup()
