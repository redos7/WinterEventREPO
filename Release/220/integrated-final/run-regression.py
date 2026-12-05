import os,sys,time,json,subprocess,shutil,hashlib
from pathlib import Path
root=Path('/Users/server/repomods-220-merge')
evidence=root/'Release/220/integrated-final';evidence.mkdir(parents=True,exist_ok=True)
probe=Path('/Users/server/repomods-luxon/native-server/probe');diag=probe.parents[1]/'native-client-diagnostic'
world='/tmp/red-220-physics-resume-target/release/red-native-world';adapter='/tmp/red-shop-adapter-build/red-luxon-native'
def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
artifacts={'source_commit':subprocess.check_output(['git','-C',str(root),'rev-parse','HEAD'],text=True).strip(),'mod':sha(root/'Mod/bin/Release/netstandard2.1/StarlightCabaret.dll'),'world':sha(world),'adapter':sha(adapter)}
(evidence/'artifacts.json').write_text(json.dumps(artifacts,indent=2))
base='/tmp/220-final-probe-out/ClientView.dll'
cases=[
 ('general-audio','/tmp/cv220-audio/ClientView.dll',[],{}),
 ('roles',base,['--roles-only'],{}),
 ('props',base,['--props-only','--props-shipped'],{}),
 ('quests',base,['--quest-only'],{}),
 ('presence','/tmp/cv220-presence-committed/ClientView.dll',[],{'RED_PRESENCE':'1'}),
 ('shop','/tmp/cv220-shop/ClientView.dll',['--outdoor-check','stall','--arrive=18.4,0.6,-25'],{}),
 ('floor','/tmp/220-floor-probe-out/ClientView.dll',['--outdoor-check','difficulty'],{'RED_Q2183':'floor'}),
 ('dj',base,['--outdoor-check','djdesk','--arrive=-2.2,1.0,2.6'],{}),
 ('screen',base,['--outdoor-check','screen'],{'RED_SCREEN_SYNC_ONLY':'1','RED_SCREEN_PAUSE':'15'}),
 ('motion',base,['--comparison','native-feel'],{}),
]
cases.sort(key=lambda c: 0 if c[0]=='dj' else 1)
lock=Path('/tmp/red-stand.lock')
while True:
 try:lock.mkdir();break
 except FileExistsError:time.sleep(1)
try:
 (lock/'owner').write_text('220 integrated regression '+str(os.getpid()))
 for name,dll,args,extra in cases:
  if len(sys.argv)>1 and name not in sys.argv[1:]:continue
  print('START '+name,flush=True);start=time.time()
  shutil.copyfile(dll,diag/'plugin/ClientView.dll')
  with (evidence/(name+'-runner.log')).open('w') as out:
   proc=subprocess.run([sys.executable,str(probe/'client_view_test.py'),'--graphics','--source',str(root),'--world-binary',world,'--luxon-binary',adapter]+args,env=dict(os.environ,**extra),stdout=out,stderr=subprocess.STDOUT)
  for f in ['game.log','world.log','luxon.log','result.json']:
   if (diag/f).exists():shutil.copyfile(diag/f,evidence/(name+'-'+f))
  data=json.loads((diag/'result.json').read_text()) if (diag/'result.json').exists() else {}
  result={'case':name,'exit':proc.returncode,'seconds':round(time.time()-start,1),'result':data,'probe_sha256':sha(dll)}
  with (evidence/'results.jsonl').open('a') as out:out.write(json.dumps(result)+'\n')
  print('END '+json.dumps(result),flush=True)
  if proc.returncode or not data.get('ok'):raise SystemExit(1)
 print('BATCH PASS',flush=True)
finally:
 (lock/'owner').unlink(missing_ok=True);lock.rmdir()
