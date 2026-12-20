def do_floor():
 o=p['origin'];n=p['cols'];rows=p['rows'];tile=p['tile']
 def at(x,y):return add(o,x=(x+.5)*tile,z=(y+.5)*tile)
 def proof(tag,half,width,row=None):
  guides={2,4} if half==0 else {1,3}
  for g in shot(tag):
   room=g['quest']['rooms'][idx];s=room['state']
   assert room['begun']==begun and room['level']=='hard' and s['half']==half and s['walkers']==2,(tag,g['actor'],room)
   players={v['actor']:v for v in g['players'] if v['actor'] in A}
   assert set(players)=={1,2,3,4} and all(v['wing']==idx for v in players.values()),(tag,g['actor'],'wing')
   assert {a for a,v in players.items() if v['position'][1]>2.2}==guides,(tag,g['actor'],'gallery')
   assert s['lamp_rows']==width and 0<=s['lamp']<=rows-2 and (row is None or s['lamp']==row),(tag,g['actor'],s)
  notice('FLOOR',tag,tick,'half',half,'lamp',state()['lamp'],'width',width,'guides',sorted(guides))
 if lvl=='hard':proof('lit',0,2)
 for a in [1,3,2,4]:
  safe=state()['safe'];half=state()['half']
  col=safe.index(1)
  go(a,[pos(a)[0],0,o[2]-.7]);go(a,[at(col,0)[0],0,o[2]-.7],.13)
  for y in range(rows):
   go(a,at(col,y),.14)
   col=min([x for x in range(n) if safe[y*n+x] and (y+1==rows or safe[(y+1)*n+x])],key=lambda x:abs(x-col))
   go(a,at(col,y),.14)
  end=p['goal']['min'][2]+.157;target=[at(col,0)[0],0,end]
  if a<=2:
   go(a,target,.092)
   go(a,[[158.8,157.4,158.,162.1,162.1,162.55,161.25][col],0,end],.136)
   shot('firstAcross' if half==0 else 'thirdAcross')
  else:
   untiltime=tick+150
   while state()['half']==half and tick<untiltime:
    drive(a,target);loop()
   stop(a);wait(.35)
   if a==3 and lvl!='hard':
    shot('swap')
   if a==3 and lvl=='hard':
    # All four are stationary at the swap. Allow the clients to receive each lamp transition.
    until(lambda:state()['half']==1 and not state().get('lamp_waiting') and state()['lamp_started']<=tick,6)
    wait(.2)
    proof('swap',1,2)
    for side,end,back in [('Far',rows-2,rows-3),('Near',0,1)]:
     until(lambda:state()['lamp_rows']==0 and state()['lamp']==end,13)
     wait(.42);proof('dark'+side,1,0,end)
     until(lambda:state()['lamp_rows']==2 and state()['lamp']==back,4)
     wait(.38);proof('relit'+side,1,2,back)
def do_mirrors():
 mirrors=p['mirrors'];n=len(mirrors)
 def around(a,b):
  f=pos(a);lane=f[2]
  if any(i!=a and min(f[0],b[0])-.45<pos(i)[0]<max(f[0],b[0])+.45 and abs(pos(i)[2]-f[2])<.45 for i in A):
   lane+=.66 if b[2]>f[2] else -.66
   go(a,[f[0],0,lane],.11)
  go(a,[b[0],0,lane],.16);go(a,b,.15);wait(.19)
 def turn(m):
  b=mirrors[m];a=4 if b[0]<c[0] else 1
  if dist(pos(a),b)>1.92:around(a,add(b,x=1 if a==4 else -1))
  old=state()['angle'][m]
  press(a,m,.14);until(lambda:state()['angle'][m]!=old)
 for m in range(n-1):
  for _ in range(3):
   if state()['lit']<=m:turn(m)
 if state()['lit']<n:
  for j in reversed(range(n)):
   for _ in range(1 if j==n-1 or (n-2-j)%2==0 else 3):turn(j)
 for a in [1,4]:
  go(a,[c[0]+(1.5 if pos(a)[0]>c[0] else -1.5),0,pos(a)[2]])
 plates=list(map(centre,p['plates']));assigned={}
 for a in [2,3]:
  b=min(plates,key=lambda x:flat(x,pos(a)));plates.remove(b);around(a,b);assigned[a]=b
 # Keep both actors centered until the server awards the hold.
 deadline=tick+550
 while tick<deadline:
  for a,b in assigned.items():drive(a,b,pace=.55)
  loop()
 raise AssertionError((state(),assigned,[pos(a) for a in A]))
def do_cellar():
 lamp=props[0];grab(1,lamp)
 for j,symbol in enumerate(state()['code']):
  i=state()['symbols'].index(symbol);b=p['buttons'][i];r=2+j%3;stable=0
  start=tick
  while stable<15:
   if tick-start>600:raise AssertionError((pos(1),pos(r),prop(lamp),b))
   if pl[1]['grab']!=lamp:
    notice('recover lamp',tick,pos(1),prop(lamp))
    go(1,near(prop(lamp),pos(1),1.24),.28)
    grab(1,lamp)
   f=pos(1);q=near(f,b,1.45);q[1]=2.11
   drive(1,near(b,f,2.8) if flat(f,b)>2.8 else None,q,.86)
   drive(r,near(b,pos(r),1.42) if flat(pos(r),b)>1.42 else None,face=b)
   loop()
   stable=stable+1 if flat(pos(r),b)<1.87 and dist(prop(lamp),b)<2.52 else 0
  stop(r);press(r,i)
