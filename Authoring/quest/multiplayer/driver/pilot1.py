def do_telegraph():
 for b in state()['code']:
  a=2 if b<3 else 4
  go(a,add(p['buttons'][b],x=-.9));wait(.20);press(a,b)
def do_boiler():
 owners=state()['owners'];v=p['valves']
 target=[near(b,pos(a),1) for b,a in zip(v,owners)]
 untiltime=tick+225
 while tick<untiltime:
  if all(flat(pos(a),b)<.27 for a,b in zip(owners,target)):break
  for a,b in zip(owners,target):drive(a,b)
  loop()
 stop();wait(.25)
 top=state()['band'][1];coupled=state().get('coupled',0)
 last=[0]*4
 while tick-begun<87*50:
  h=state()['pressure'];n=len(h)
  for i,a in enumerate(owners):
   if h[i]>=top-(6 if coupled else 3) and (not coupled or h[(i+1)%n]<=54 or min(h)>=54 or h[i]>61) and tick-last[i]>13:
    last[i]=tick;press(a,i,0);break
  loop()
def approach(a,b,k=1.2):
 if flat(pos(a),b)>k+.12:go(a,near(b,pos(a),k),rad=.16)
 wait(.14)
def do_voyage():
 for j,b in enumerate(state()['code']):
  until(lambda:state()['passed']>j,110)
  press(1+j%4,b,.51)
def do_photolab():
 for i in range(35):
  s=state()['show'];b=state()['symbols'].index(s);a=2 if b in [0,1,5] else 4
  approach(a,p['buttons'][b],1.3)
  if state()['show']==s:press(a,b)
  until(lambda:state()['show']!=s,15)
def do_greenhouse():
 cols=p['cols'];rows=p['rows'];s=state()
 def path(cell,entry,seen):
  if cell in seen:return
  y,x=divmod(cell,cols);o=[5,3,7][s['shape'][cell]]
  for out,dc,dr,back in [(1,1,0,4),(2,0,1,8),(8,0,-1,2)]:
   mask=entry|out
   for k in range(4):
    t=(s['turn'][cell]+k)%4
    if ((o<<t)|(o>>(4-t)))&mask==mask:break
   else:continue
   if x+dc==cols and y==s['leave']:return [(cell,k)]
   if 0<=y+dr<rows and x+dc<cols:
    if r:=path(cell+dc+dr*cols,back,seen|{cell}):return r+[(cell,k)]
 for b,k in path(s['enter']*cols,4,set()):
  if not k:continue
  a=1+((b%cols)*3+2)//(cols-1)
  go(a,add(p['tiles'][b],z=-.8));wait(.17)
  for j in range(k):press(a,b,.16)
def do_memory():
 def op(b):
  a=1+b%4
  go(a,add(p['drawers'][b],z=-1));wait(.16)
  press(a,b,.23)
  until(lambda:state()['drawers'][b]!=-1,1.5)
  return state()['drawers'][b]
 live=[i for i,b in enumerate(state()['drawers']) if b!=-2]
 seen={i:op(i) for i in live}
 wait(1.25)
 for k in range(len(live)//2):
  l=[i for i in seen if seen[i]==k]
  if not all(state()['drawers'][i]>=0 for i in l):
   for i in l:op(i)
def do_belfry():
 for _ in range(20):
  s=state();notes=[];prev=-1
  while not state()['listening']:
   q=state()
   if q['beat']!=prev and q['cue'] is not None and q['cue']>=0:notes.append(q['cue'])
   prev=q['beat'];loop()
  notice('bells',notes,s['round'],state())
  assert len(notes)==s['round']+s['first']
  for b in notes:
   a=s['owners'][b];approach(a,p['bells'][b]);press(a,b,.17)
  until(lambda:not state()['listening'],3)
def do_safe():
 for _ in range(80):
  s=state();a=s['vault'];man=s['manual'];serial=s['serial'];odd=int(serial[4])%2==1
  m=next((q for q in s['modules'] if not q['done']),None)
  if not m:return
  dest=add(p['buttons'][0],x=.95,z=.45)
  if flat(pos(a),dest)>.3:
   go(a,dest,.15);wait(.35)
  k=m['kind']
  if k=='wires':
   colors=m['colors'];last=len(colors)-1;b=min(last,man[k]['else'])
   for when,color,cut in man[k]['rules']:
    count=colors.count(color)
    if [count==0,colors[-1]==color,count>1,count==1,odd][when]:
     b=last-colors[::-1].index(color) if cut==11 else colors.index(color) if cut==12 else min(last,cut);break
  elif k=='lamps':
   row=man[k][int(len(man[k])>1 and any(ch in 'АЕ' for ch in serial[:2]))]
   b=5+m['lamps'].index(row[m['seq'][m['entered']]])
  elif k=='symbols':
   keys=m['keys'];col=next(c for c in man[k] if set(keys)<=set(c))
   b=9+next(keys.index(v) for v in col if v in keys and keys.index(v) not in m['pressed'])
  elif k=='levers':
   want=man[k]['rows'][m['lamp']]
   b=next((i+13 for i,x in enumerate(want) if m['up'][i]!=(1-x if man[k]['flip'] and not odd else x)),16)
  else:
   diff=(next(v for row,v in man['tumbler']['rows'] if row[0]==serial[0])-m['pos'])%20
   b=19 if not diff else 17 if diff<=10 else 18
  press(a,b,.27)
  if k!='tumbler':until(lambda:m not in state()['modules'],2.5)
