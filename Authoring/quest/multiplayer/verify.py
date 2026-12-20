"""Validate room, input, peer, clock, picture, result and transport evidence. No Unity install required."""
from pathlib import Path
import sys,csv,statistics,json,re,hashlib,subprocess
from collections import Counter
from floor import verify_floor
if not __debug__:raise RuntimeError("Run without -O")
root=Path(__file__).resolve().parent
roles='ABCD'
extra=(root/'r4/builds.json').exists()
levels='easy normal hard'.split()+(['normal'] if extra else [])
# The fourth session replaces the four timing and display checks that needed a fresh group.
retest={'floor','cellar','kitchen','belfry'} if extra else set()
def selected(g,room):
 return (g!=2 or room not in retest) and (g!=4 or room in retest)

partial='--partial' in sys.argv
def read(p):return p.read_text(encoding='utf-8-sig')
def data(p):return json.loads(read(p))
def table(p,rows):
 with (root/p).open('w',newline='') as out:
  writer=csv.DictWriter(out,fieldnames=list(rows[0]));writer.writeheader();writer.writerows(rows)
def elapsed(x):return round(x,3)
def verify():
 stem=''
 rows=[];links=[];views=[];art=[];attempts=[];counts=Counter()
 builds=[data(root/f'r{g}'/'builds.json') for g in range(1,len(levels)+1)]
 for b in builds:
  assert b['commit']=='3c6e8ec1142dce4b73da3cd4ab93c027b43343d5' and b['version']=='2.34.3' and not b['patched']
  assert b['dll']=='81a8b45761414233427522509fd222a4a26e50bedd051b4bdd2c4fa7ffbd80d2'
  assert sorted(b['peers'])==list(roles) and all(x['release']==b['dll'] for x in b['peers'].values())
  assert len({x['probe'] for x in b['peers'].values()})==1
  assert len(b['source'])==67 and all(b[k]==builds[0][k] for k in ('world','game','engine','source','adapter','nativeMap','package'))
 for g,level in enumerate(levels,1):
  path=root/f'r{g}'/'run'
  defs=data(path/'A-defs.json')['rooms']
  assert all(data(path/(r+'-defs.json'))['rooms']==defs for r in roles) and len(defs)==23
  connection=data(path/'network.json')
  assert (connection['ms'],connection['jitter'],connection['loss'])==(60,12,.03)
  assert connection['seed']==534300+g*1000
  if not partial:
   assert connection['queue']==0 and 'drained 0' in read(path/'relay.log')
   if extra and g==2:
    assert 'stalled during shutdown' in read(path/'players.log')
    assert sorted(p.name for p in path.glob('?.failed'))==['B.failed']
    assert 'Lost network session' in read(path/'B.failed')
   else:
    assert 'All four players exited normally' in read(path/'players.log')
    assert not list(path.glob('?.failed'))
  ticks=[tuple(map(int,line.split())) for line in read(path/'ticks').splitlines()]
  assert all(b[0]==a[0]+5 and b[1]>a[1] for a,b in zip(ticks,ticks[1:]))
  if not partial and g!=4:
   checks=read(path.parent/'pan.log')
   assert 'failures=0' in checks and checks.strip().endswith('PASS')
  runlog=read(path.parent/'go.log').splitlines()
  launches=[(m[1],i+1) for i,line in enumerate(runlog) if (m:=re.search(r'(?:^| )START (\S+)',line))]
  number=Counter()
  records=[json.loads(l) for l in read(path.parent/'attempts.jsonl').splitlines()]
  if not partial:
   assert len(launches)==len(records)
   assert {t for t,l in launches}==set(connection['cases'])-{'idle','startup'}
   assert len({t for t,l in launches})==len(records)
  for j,(meta,(tag,ln)) in enumerate(zip(records,launches)):
   job=meta['job']
   assert tag.startswith(job+'-')
   number[job]+=1
   status='INTERRUPTED' if meta.get('interrupted') else 'FAILED'
   if meta['passed']:
    if partial and not (path/(job+'.json')).exists():continue
    win=data(path/(job+'.json'))
    status='PASS' if win['shots'][0].startswith(tag+'-') else 'REPEATED'
    if status=='REPEATED':assert (path/(tag+'-previous.json')).exists()
    if not selected(g,job.split('-')[0]):status='REPEATED'
   lines=(launches[j+1][1]-1 if j+1<len(launches) else len(runlog))
   traffic=connection['cases'][tag]
   attempts.append(dict(case=job,attempt=number[job],status=status,log=str(path.parent.relative_to(root)/'go.log'),start_line=ln,end_line=lines,seconds=round((meta['stop']-meta['start'])/1e9,2),packets=sum(x['seen'] for x in traffic.values()),lost=sum(x.get('lost',0) for x in traffic.values()),id=tag))
  logs={r:read(path/(r+'.log')) for r in roles}
  floorlogs={r:'\n'.join(l for l in log.splitlines() if ' FLOOR ' in l) for r,log in logs.items()}
  logs={r:'\n'.join(l for l in log.splitlines() if ' PAN ' not in l and ' FLOOR ' not in l) for r,log in logs.items()}
  actors=[int(re.search(r' JOIN (\d+) ',logs[r])[1]) for r in roles]
  assert sorted(actors)==[1,2,3,4]
  payoffs={}
  for r in roles:
   pathlog=path/(r+'-unity.log')
   if pathlog.exists():
    raw=read(pathlog)
    assert 'Loading [Starlight Cabaret 2.34.3]' in raw and 'Initialize engine version: 6000.3.28f1' in raw
    if extra and g==2 and r=='B':
     assert 'TimeoutDisconnect' in raw and 'Lost network session' in raw
     raw=raw.replace('ROOM FAIL System.Exception: Lost network session: Disconnected','')
    assert 'Exception' not in raw and 'crash!!!' not in raw.lower(),(g,r)
    payoffs[r]=re.findall(r'QUEST PAYOFF (\w+) (solved|failed)',raw)
   else:assert partial
  frames={};events={};bad=[];inputs={};targets={}
  for r,log in logs.items():
   # One extra run lost B after all 23 initial room exits. Bound the failed session precisely.
   if extra and g==2 and r=='B':
    failure=int(re.search(r'(\d+) FAIL System.Exception: Lost network session',log)[1])*1000000
    assert log.count(' FAIL ')==1 and ' NET Disconnected' in log
    assert records[-1]['job']=='floor-normal' and not records[-1]['passed']
    assert records[-1]['start']<failure<records[-1]['stop'] and all(m['stop']<failure for m in records[:-1])
   else:
    if not partial:assert re.search(r' END \d+ \d+\s*$',log),(g,r)
    assert ' FAIL ' not in log
   assert ' RENDER ERROR' not in log
   assert len(re.findall(r' JOIN ',log))==1
   clock=[(int(x),float(y),int(z)) for x,y,z in re.findall(r'(?m)^(\d+) TIME ([0-9.]+) \d+ \d+ (\d+)',log)]
   assert all(b[1]>=a[1]-.0001 for a,b in zip(clock,clock[1:]))
   inputs[r]=clock
   for k,v in re.findall(r' VISUAL (\S+) (.+)',log):frames[r,k]=json.loads(v)
   for k,a,cmd in re.findall(r' ACT (\S+) (\d+) (.+)',log):
    assert k not in events and actors[roles.index(r)]==int(a)
    events[k]=(r,json.loads(cmd))
   for k,v in re.findall(r' TARGET (\S+) (\w+)',log):targets[k]=v=='True'
   for when,detail in re.findall(r'(\d+) REJECT (.+)',log):bad.append((int(when),r,detail))
  for idx,rd in enumerate(defs):
   room=rd['id'];case=room+'-'+level;p=path/(case+'.json')
   if not selected(g,room) or (partial and not p.exists()):continue
   test=data(p);shots=test['shots'];prefix=test.get('prefix',shots[0].rsplit('-',1)[0])
   assert prefix.startswith(case+'-') and test['actors']==actors
   proof=[test['proof']] if room=='loom' else test['proof']
   assert len(proof)==(2 if room=='curling' else 1)
   assert all(x['room']==room and x['level']==level for x in proof)
   assert any(x['outcome']=='solved' and x['points']>0 for x in proof)
   for i,r in enumerate(roles):
    if r in payoffs:
     team=2 if room=='curling' and actors[i]>2 else 1
     want='solved' if next(z for z in proof if z['team']==team)['outcome']=='solved' else 'failed'
     assert (rd['puzzle']['type'],want) in payoffs[r],(case,r,want)
   def server(name):
    s=data(path/(name+'-authority.json'));return s.get('quest',s)
   active=server(shots[0])['rooms'][idx];beg=active['begun']
   assert active['id']==room and active['level']==level and active['team']==1
   if room=='loom':shots=shots+[test['exit']]
   assert '-exit' in shots[-1] and server(shots[-1])['results']==proof and not server(shots[-1])['rooms'][idx]['team']
   check=next(name for name in reversed(shots) if ('-done' if room=='loom' else '-verify') in name)
   for i,r in enumerate(roles):
    snapshot=data(path/(r+'-'+check+'.json'))
    assert snapshot['quest']['results']==proof and snapshot['actor']==actors[i] and sorted(snapshot['peers'])==[1,2,3,4]

   def guest(r,name):return data(path/(r+'-'+name+'.json'))
   for r in roles:
    lobby=guest(r,prefix+'-load')
    assert sorted(lobby['peers'])==[1,2,3,4]
    if partial and lobby['quest']['results']:print('Late lobby',case,r)
    else:assert not lobby['quest']['results'],(case,r)
    assert all(v.get('wing') is None for v in lobby['players'])
   first=[guest(r,shots[0]) for r in roles];last=[guest(r,shots[-1]) for r in roles]
   for view in first+last:assert sorted(view['peers'])==[1,2,3,4]
   for i in range(4):
    assert actors[i]==first[i]['actor']==last[i]['actor']
    assert not last[i]['quest']['rooms'][idx]['team']
    leaving=[v for v in last[i]['players'] if v['actor'] in actors]
    assert len(leaving)==4 and all(v.get('wing') is None for v in leaving)
    assert last[i]['motorTick']>first[i]['motorTick'] and last[i]['clock']>first[i]['clock']
    if room!='voyage':
     assert all(p['wing']==idx for p in first[i]['players'] if p['actor'] in actors)
    f=first[i]['quest']['rooms'][idx]
    assert (f['begun'],f['level'],f['id'],f['team'])==(beg,level,room,1)
    assert last[i]['quest']['results']==proof and last[i]['seq']>first[i]['seq'] and last[i]['tick']>first[i]['tick']
   if room!='loom':
    seen=[{p['actor']:p['ack'] for p in data(path/(name+'-authority.json'))['players']} for name in (shots[0],shots[-1])]
    assert all(seen[1][a]>seen[0][a] for a in actors),(case,seen)
   else:
    assert test['players']==4 and len(test['steps'][-1]['state']['active'])==2
    assert all(b['motorTick']>a['motorTick'] for a,b in zip(first,last))
   finish=test.get('finish',max(g['tick'] for g in last))
   points=ticks[beg//5:finish//5+1]
   assert len(points)>10 and points[0][0]<=beg and points[-1][0]>finish-5
   start=points[0][1]/1000;end=points[-1][1]/1000
   duration=(end-start)/1000;hz=(points[-1][0]-points[0][0])/duration
   gap=max(b[1]-a[1] for a,b in zip(points,points[1:]))/1000
   if not 49.8<hz<50.2:print('Check clock',case,hz,gap)
   if not partial:assert 49.8<hz<50.2,(case,hz)
   cmd=Counter(v[1]['action'] for k,v in events.items() if k.startswith(prefix+'-'))
   good=sum(1 for k in targets if k.startswith(prefix+'-') and targets[k])
   assert good==cmd['quest_press'],case
   rejected=[(r,m) for t,r,m in bad if start<=t<=end]
   if not partial:assert not rejected,(case,rejected)
   if rejected:print('Inspect',case,Counter(v for r,v in rejected))
   flows=connection['cases'][prefix];summary=Counter()
   for r in roles:
    for direction in ['up','down']:
     q=Counter(flows[r+'.game.'+direction]);summary.update(q)
     assert q['lost']>0 and q['seen']==q['lost']+q['delivered'] and q['delivered']>0,(case,r,direction)
     assert sum(v for k,v in q.items() if k.startswith('ms') and 48<=int(k[2:]))==q['delivered'],(case,r,direction)
     links.append(dict(case=case,player=r,direction=direction,**{k:q[k] for k in ('seen','lost','delivered','reordered','bytes')}))
   counts.update(summary)
   ms=sum(v*int(k[2:]) for k,v in summary.items() if k.startswith('ms'))/summary['delivered']
   rtts=[];captures=[]
   for i,r in enumerate(roles):
    stats=[z for x,y,z in inputs[r] if start<=x<=end]
    assert len(stats)>6
    rtts.extend(stats)
    for name in shots:
     if re.fullmatch('(?:exit|verify|done)[0-9]*',name.split('-')[-1]):continue
     assert (r,name) in frames,(case,r,name)
     marker=frames[r,name]
     jpg=path/(r+'-'+name+'.jpg')
     assert marker['room']==room and marker['actor']==actors[i] and jpg.stat().st_size==marker['bytes']
     if name==shots[0]:assert marker['playing'],(r,name)
     assert marker['visible']>0 and marker['luma'][1]-marker['luma'][0]>8,(r,name)
     views.append(dict(case=case,player=r,image=str(jpg.relative_to(root)),visible=marker['visible'],audio=len(marker['audio']),tick=marker['tick']))
     if not i:captures.append(name)
   assert shots[0] in captures
   if room in ('snowman','wardrobe','floor'):
    state=server(check)['rooms'][idx]['state']
    assert all(guest(r,check)['quest']['rooms'][idx]['state']==state for r in roles),(case,'room state mismatch')
    if room=='snowman':
     assert state['right']==3 and state['held']==2 and sorted(state['wants'])==sorted(state['worn'])
     assert len(state['man'])==len(state['sizes'])==3
     assert all(abs(x-y)<=state['tol']+1e-6 for x,y in zip(state['man'],state['sizes']))
     makers=[actors[roles.index(r)] for k,(r,action) in events.items() if k.startswith(prefix+'-') and action['action']=='snow_make']
     assert sorted(makers)==[1,3,4]
     assert any(k.startswith(prefix+'-') and actors[roles.index(r)]==2 and act['action']=='prop_grab' for k,(r,act) in events.items())
     print(case,'radii',state['man'],'target',state['sizes'])
    if room=='wardrobe':
     p=state['photo']
     assert p['placed'] and p['found'] and len(p['trail'])==p['entered']==p['need']==g+1
     assert p['attempt']==2*p['need']+1
     presses=sorted((a['attempt'],a['button']) for k,(r,a) in events.items() if k.startswith(prefix+'-') and a['action']=='quest_press')
     buttons=[v['spot'] for v in p['trail']]
     order=p['trail'][::-1] if level=='hard' else p['trail']
     buttons.extend(len(rd['puzzle']['photo']['spots'])+v['sign'] for v in order)
     assert presses[:-1]==list(enumerate(buttons)) and len(presses)==p['attempt']
     print(case,'tags',p['need'],'presses',len(presses))
    if room=='floor':
     assert state['arrived']==state['walkers']==2 and state['half']==1
     windows=verify_floor(path,test,floorlogs,actors)
     if windows:
      if '--write' in sys.argv or partial:table('windows.csv',windows)
      else:assert list(csv.DictReader((root/'windows.csv').open()))==[{k:str(v) for k,v in x.items()} for x in windows]
   if room=='chest':
    result=server(check)['rooms'][idx]['state']
    assert result['placed']==result['total']==1
    carriers={actors[roles.index(r)] for k,(r,a) in events.items() if k.startswith(prefix+'-') and a['action']=='prop_grab' and a['prop']==rd['props'][0]}
    assert carriers==set(actors) and result['carriers']==4
    assert any('hands' in l and "'hands': 4" in l for l in runlog[next(i for i,l in enumerate(runlog) if 'START '+prefix in l):][:6])
   if room=='mailrush':
    result=server(check)['rooms'][idx]['state']
    assert result['delivered']==result['total'] and all(v['st']==2 for v in result['parcels'])
    print(case,result['delivered'],'parcels')
   if room=='curling':
    last_state=[server(s)['rooms'][idx].get('state') for s in shots]
    finals=[x for x in last_state if x and x.get('over')]
    assert finals and finals[-1]['delivered']==(6 if level=='easy' else 12) and not any(finals[-1]['gone']),case
    print(case,'deliveries',finals[-1]['delivered'],'score',finals[-1]['score'],finals[-1]['ends_scored'])
   for i,r in enumerate(roles):
    beats=re.findall(r' BEAT '+room+' '+str(beg)+r' ([0-9.,]+) (\w+) (\w+) (\w+)',logs[r])
    assert len(beats)==1 and beats[0][3]=='True',(case,r,beats)
    # The release names the object after the puzzle type. The probe looks it up by room ID.
    if rd['puzzle']['type']==room:assert beats[0][1]=='True',(case,r,beats)
    if room!='loom':
     board=frames[r,prefix+'-celebration']['board']
     for result in proof:
      if '+'+str(result['points'])+'<' not in board:
       if partial:print('Check board',case,r,str(board)[:56])
       else:raise AssertionError((case,r,board))
   rows.append(dict(room=room,title=rd['title'],level=level,team_points='/'.join(str(x['points']) for x in proof),game_seconds=proof[-1]['seconds'],wall_s=elapsed(duration),start_tick=beg,end_tick=finish,hz=elapsed(hz),longest_5_ticks_ms=elapsed(gap),min_inputs=min(b['seq']-a['seq'] for a,b in zip(first,last)),actions=cmd.total(),targeted=good,rejections=len(rejected),packets=summary['seen'],lost=summary['lost'],loss_pct=elapsed(summary['lost']*100/summary['seen']),one_way_ms=elapsed(ms),peer_rtt_ms=statistics.median(rtts),views=4*len(captures),actors=' '.join(map(str,actors)),case_id=prefix))
   art.append(dict(case=case,title=rd['title'],match=proof,photos=captures,group=g))
 print(len(rows),'solves',len(links),'directions',len(views),'captures')
 print('Actions',sum(q['actions'] for q in rows),'targets',sum(q['targeted'] for q in rows),'hz',min(q['hz'] for q in rows),max(q['hz'] for q in rows),'max 5 ticks ms',max(q['longest_5_ticks_ms'] for q in rows))
 print({x:counts[x] for x in ['seen','lost','delivered','reordered']},'loss',counts['lost']/counts['seen']*100,'latency',sum(int(k[2:])*v for k,v in counts.items() if k.startswith('ms'))/counts['delivered'])
 if not partial:assert len(rows)==len(set(x['case'] for x in art))==69 and len(links)==8*len(rows) and len(views)==sum(q['views'] for q in rows)
 if '--write' in sys.argv or partial:
  table('attempts.csv',attempts);table(stem+'results.csv',rows);table(stem+'links.csv',links);table(stem+'views.csv',views)
  (root/(stem+'gallery.json')).write_text(json.dumps(art))
 if not partial:
  assert sum(x['status']=='PASS' for x in attempts)==69
  for name,items in [('attempts',attempts),('links',links),('views',views)]:
   assert list(csv.DictReader((root/(name+'.csv')).open()))==[{k:str(v) for k,v in x.items()} for x in items]
  assert data(root/'gallery.json')==art
  assert list(csv.DictReader((root/(stem+'results.csv')).open()))==[{k:str(v) for k,v in x.items()} for x in rows]
  if '--seal' in sys.argv:
   manifest=root/'checksums.sha256'
   with manifest.open('x') as output:
    for f in sorted(root.rglob('*')):
     if f!=manifest and f.is_file() and f.name!='.DS_Store':
      output.write(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+str(f.relative_to(root))+'\n')
  if '--write' not in sys.argv:
   for line in read(root/'checksums.sha256').splitlines():
    digest,name=line.split('  ',1);assert hashlib.sha256((root/name).read_bytes()).hexdigest()==digest,name
   subprocess.run(['ffmpeg','-nostdin','-hide_banner','-v','error','-xerror','-pattern_type','glob','-i',str(root/'r?/run/*.jpg'),'-f','null','-'],check=True)
   print('File integrity and image decoding passed')
if __name__=='__main__':
 verify()
