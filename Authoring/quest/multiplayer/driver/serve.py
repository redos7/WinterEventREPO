import sys,subprocess,time,os,shutil,json,signal
from pathlib import Path
root=Path.cwd()
run=root/sys.argv[1]
run.mkdir(exist_ok=True)
os.chdir(run)
Path("control").mkdir(exist_ok=True)
Path('control/rooms.json').write_text('[{"room":"WinterCheck","requested_open":true}]')
shutil.copy(root/'config.yml','config.yml')
procs=[]
def start(key,*args):
 p=subprocess.Popen(args,stdout=open(key+'.log','w'),stderr=subprocess.STDOUT)
 procs.append(p)
 return p
def stop(*a):
 for item in procs[::-1]:
  if item.poll()==None:item.terminate()
 for item in procs[::-1]:
  try:item.wait(10)
  except subprocess.TimeoutExpired:item.kill();item.wait(5)
def interrupted(*_):
 raise SystemExit(1)
signal.signal(signal.SIGTERM,interrupted);signal.signal(signal.SIGINT,interrupted)
try:
 world=start('world',root/'sim/target/release/red-native-world','state',root/'data/cabaret.json')
 for _ in range(600):
  if Path('state/bridge.sock').exists():break
  if world.poll()!=None:raise Exception('world startup')
  time.sleep(.025)
 if not Path('state/bridge.sock').exists():raise TimeoutError('world startup')
 if not Path('settings.sqlite3').exists():
  p=start('bootstrap',root/'adapter',run/'state/bridge.sock')
  for i in range(140):
   if Path('settings.sqlite3').exists():break
   if p.poll()!=None:raise Exception('bootstrap')
   time.sleep(.05)
  time.sleep(.7)
  p.terminate();p.wait(8)
  procs.remove(p)
  subprocess.run([sys.executable,root/'luxon_settings.py','settings.sqlite3','--capacity','60'],check=True)
  time.sleep(.4)
 adapter=start('adapter',root/'adapter',run/'state/bridge.sock')
 for _ in range(80):
  if adapter.poll()!=None:raise RuntimeError('adapter startup')
  sockets=subprocess.run(['/usr/sbin/lsof','-nP','-a','-p',str(adapter.pid),'-iUDP'],text=True,capture_output=True,timeout=5).stdout
  endpoints={r.split()[-1] for r in sockets.splitlines()[1:] if r.strip()}
  if endpoints=={'127.0.0.1:42850','127.0.0.1:42851','127.0.0.1:42852'}:break
  time.sleep(.1)
 else:raise RuntimeError('expected three loopback UDP endpoints')
 Path('bindings.txt').write_text(sockets)
 relay=start('relay',sys.executable,root/'relay.py',run,'44300','42850','329000')
 for _ in range(100):
  if 'ready' in Path('relay.log').read_text():break
  if relay.poll()!=None:raise RuntimeError('relay failed to start')
  time.sleep(.05)
 else:raise RuntimeError('relay timeout')
 print(run,'live',flush=True)
 while not Path('stop').exists():
  if any(c.poll()!=None for c in procs):raise RuntimeError('test server exited before stop')
  time.sleep(.20)
 for p in procs:
  if p.args[0]==sys.executable:
   if p.wait(6)!=0:raise RuntimeError('relay failed')
finally:stop()
