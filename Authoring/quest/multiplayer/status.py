import sys,json,re,time
from pathlib import Path
def read(f):return f.read_text(encoding='utf-8-sig',errors='replace') if f.exists() else ''
for key in ('r3','r2','r1'):
 root=Path(key);r=root/'run'
 meta=read(root/'go.log').strip().splitlines()
 runs=[json.loads(l) for l in read(root/'attempts.jsonl').splitlines() if l.endswith('}')]
 done=len({v['job'] for v in runs if v['passed']})
 print(key,done,'ok',sum(not v['passed'] for v in runs),'fail', (read(Path('driver-'+key+'.log')).strip().splitlines() or ['loading'])[-1][:92])
 if not meta:
  print(' | '.join([(read(r/(c+'.log')).strip().splitlines() or ['.'])[-1][:48]for c in 'ABCD']))
 else:
  print(' ',meta[-1][:100],' (',int(time.time()-(root/'go.log').stat().st_mtime),'s )')
 problems=[v['job'] for v in runs if not v['passed'] and not (r/(v['job']+'.json')).exists()]
 if problems:print(' missing',dict(__import__('collections').Counter(problems)))
 if (r/'stop').exists():print('STOP',read(r/'players.log')[-189:])
