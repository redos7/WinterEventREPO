import json, re, shutil, sys
from pathlib import Path
root=Path(sys.argv[1])
for key in sys.argv[2:]:
 src=Path(key)
 target=root/key/'run';target.mkdir(parents=True,exist_ok=True)
 for pattern in ('*.json','*.jpg','?.log','?.failed','players.log','relay.log','world.log','serve.log','events.jsonl','ticks','floor-ticks','bindings.txt','processes.txt'):
  for file in (src/'run').glob(pattern):
   if file.name=='operator.json':continue
   out=target/file.name
   if out.exists() and file.stat().st_size==out.stat().st_size and file.stat().st_mtime_ns==out.stat().st_mtime_ns:continue
   shutil.copy2(file,target)
 for name in ['builds.json','go.log','attempts.jsonl','pan.log']:
  if (src/name).exists():shutil.copy2(src/name,target.parent)
 for c in 'ABCD':
  boot=(src/c/'BepInEx/LogOutput.log').read_text(errors='replace')
  raw=(src/c/f'twin-run-{c}.log').read_text(errors='replace')
  report='\n'.join(z for z in boot.splitlines() if 'Loading [Starlight Cabaret' in z or 'Loading [Room pair' in z)+'\n'
  report+='\n'.join(z for z in raw.splitlines() if re.search('Initialize engine version|QUEST PAYOFF |QUEST CUE |TimeoutDisconnect|Exception|assertion failed|error:|Log: Error|crash!!!|version:.*Unity|Quest wing ready:',z,re.I))+'\n'
  (target/(c+'-unity.log')).write_text(report)
