import os,sys,time,json,subprocess,shutil,hashlib
from pathlib import Path
root=Path('/Users/server/repomods-screen-controls'); evidence=root/'Release/2223/verified';evidence.mkdir(exist_ok=True)
diag=Path('/Users/server/repomods-luxon/native-client-diagnostic');probe=Path('/Users/server/repomods-luxon/native-server/probe')
cases=[('youtube',['--outdoor-check','screen'],{'RED_SCREEN_PAUSE':'5'}),('plex',['--outdoor-check','screen'],{'RED_SCREEN_PAUSE':'5','RED_SCREEN_PLEX':'plex0000000011','RED_SCREEN_PLEX_ENV':'/Users/server/.openclaw/workspace/discord-plex-watch/.env'}),('roles',['--roles-only'],{}),('props',['--props-only','--props-shipped'],{}),('quests',['--quest-only'],{})]
lock=Path('/tmp/red-stand.lock');lock.mkdir()
try:
 for name,args,extra in cases:
  if len(sys.argv)>1 and name not in sys.argv[1:]:continue
  print('START '+name,flush=True);start=time.time();shutil.copyfile('/tmp/screen-probe-out/ClientView.dll',diag/'plugin/ClientView.dll')
  with (evidence/(name+'-runner.log')).open('w') as out:
   p=subprocess.run([sys.executable,str(probe/'client_view_test.py'),'--graphics','--source',str(root),'--world-binary','/tmp/red-screen-target/release/red-native-world','--luxon-binary','/tmp/screen-luxon']+args,env=dict(os.environ,**extra),stdout=out,stderr=subprocess.STDOUT)
  for f in ['game.log','world.log','luxon.log','result.json']:
   if (diag/f).exists():shutil.copyfile(diag/f,evidence/(name+'-'+f))
  data=json.loads((diag/'result.json').read_text()) if (diag/'result.json').exists() else {}
  result={'case':name,'exit':p.returncode,'seconds':round(time.time()-start,1),'result':data,'dll':hashlib.sha256((root/'Mod/bin/Release/netstandard2.1/StarlightCabaret.dll').read_bytes()).hexdigest()}
  with (evidence/'results.jsonl').open('a') as f:f.write(json.dumps(result)+'\n')
  print('END '+json.dumps(result),flush=True)
  if p.returncode:break
finally:lock.rmdir()
