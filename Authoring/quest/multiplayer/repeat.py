"""Re-run a completed room on its original server without losing the previous evidence."""
import json,sys,os,time,subprocess
from pathlib import Path
group,room=sys.argv[1:]
level={'r4':'normal','r1':'easy','r2':'normal','r3':'hard'}[group]
assert 'REMAINING' in Path('driver-'+group+'.log').read_text()
target=Path(group,'run',room+'-'+level+'.json')
saved=None
if target.exists():
 info=json.loads(target.read_text())
 uid=info.get('prefix',info['shots'][0].rsplit('-',1)[0])
 saved=target.with_name(uid+'-previous.json')
 assert not saved.exists()
 target.rename(saved)
try:
 with open('driver-'+group+'.log','a') as log:
  subprocess.run([sys.executable,'-Bu','suite.py',group,room],stdout=log,stderr=subprocess.STDOUT,check=True)
finally:
 if saved and not target.exists():saved.rename(target)
print(group,room,'complete' if target.exists() and (not saved or saved.exists()) else 'needs review')
