"""Rebuild the offline gallery from the verified results."""
from pathlib import Path
import csv,json
root=Path(__file__).resolve().parent
def load(path):return json.loads((root/path).read_text())
cases=list(csv.DictReader((root/'results.csv').open()))
pictures=load('gallery.json')
assert len(cases)==len(pictures)
for row,art in zip(cases,pictures):
 assert row['room']+'-'+row['level']==art['case']
 row.update(art)
 key='r'+str(row['group'])
 proof=load(key+'/run/'+row['case']+'.json')
 row['exit']=proof.get('exit',proof['shots'][-1])
 assert '-exit' in row['exit']
cases.sort(key=lambda x:('easy','normal','hard').index(x['level']))
page=(root/'dashboard.html.in').read_text().replace('__DATA__',json.dumps(cases,ensure_ascii=False).replace('</','<\\/'))
(root/'index.html').write_text(page)
(root/'builds.json').write_text(json.dumps({r:load(r+'/builds.json') for r in ('r1','r2','r3','r4') if (root/r/'builds.json').is_file()},indent=2)+'\n')
