"""Capture a flat and tilted test prop on an isolated floor from the packaged Rust world."""
from pathlib import Path
import json,socket,subprocess,time,itertools,sys,tempfile,zipfile,math,hashlib
out=Path(sys.argv[2]) if len(sys.argv)>2 else Path(__file__).with_name('server-contact.json')
with tempfile.TemporaryDirectory(prefix='prop-contact-', dir='/tmp') as scratch:
 root=Path(scratch)
 with zipfile.ZipFile(sys.argv[1]) as z:
  exe=root/'red-native-world'; exe.write_bytes(z.read('red-native-world'));exe.chmod(0o700)
  world=json.loads(z.read('data/cabaret.json'))
 world['colliders'].append(dict(name='SyncTestFloor',center=[20,29.5,-50],size=[22,1,12],yaw=0))
 for i,tilt in enumerate([0,30]):
  world['props'][i]=dict(kind='crate',mass=2,position=[18+4*i,31.8,-50],shape={'type':'box','size':[.6,.6,.6]},rotation=[0,0,math.sin(math.radians(tilt/2)),math.cos(math.radians(tilt/2))])
 mapfile=root/'test-map.json';mapfile.write_text(json.dumps(world))
 with tempfile.TemporaryDirectory(dir=root) as state,(root/'world.log').open('w') as log:
  p=subprocess.Popen([exe,state,mapfile],stdout=log,stderr=log)
  try:
   sock=Path(state)/'bridge.sock'
   for _ in range(240):
    if p.poll() is not None:raise RuntimeError((root/'world.log').read_text())
    if sock.exists():break
    time.sleep(.02)
   with socket.socket(socket.AF_UNIX,socket.SOCK_STREAM) as s:
    s.settimeout(4);s.connect(str(sock)); r=s.makefile('rb');ids=itertools.count(1)
    def call(op,**kw):
     i=next(ids);s.sendall((json.dumps({'v':1,'id':i,'command':dict(op=op,**kw)})+'\n').encode());a=json.loads(r.readline());assert a['ok'] and a['id']==i,a;return a['data']
    room='PropContact';snap=call('create',room=room);call('open',room=room,open=True)
    frames={int(snap['tick']):snap['props'][:2]}
    call('join',room=room,actor=1,name='Fixture')
    while max(frames)<80:
     snap=call('snapshot',room=room);frames[int(snap['tick'])]=snap['props'][:2];time.sleep(.002)
    out.write_text(json.dumps(frames));print('positions ticks',min(frames),max(frames),'count',len(frames),'first/last',frames[min(frames)],frames[max(frames)]);assert len(frames)==81
  finally:
   p.terminate();p.wait(timeout=5)
