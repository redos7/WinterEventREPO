def toss(a,i,mag,yaw,pitch):
 strength=(mag/(14*(.3/(1.2 if rid=='curling' else .4))**.75)-.25)/.75
 assert 0<=strength<=1
 act(a,'prop_throw',strength=strength,aim=dict(prop=i,tick=tick,yaw=yaw,pitch=pitch))
 until(lambda:pl[a]['grab'] is None)
 stop(a)
def do_curling():
 x=p['x'];line=p['hog_near'];tee=p['tee']
 for attempt in range(15):
  until(lambda:state()['up'] is not None,10)
  s=state();turn=s['up'];a=(1 if s['up_side']==0 else 3)+(s['next']//2)%2
  i=props[turn];f=prop(i);way=1 if s['up_side']==0 else -1
  notice('turn',s['end'],turn,a,s['score'],s['delivered'],f)
  if flat(pos(a),f)>2.1:go(a,add(f,z=1.13),.35)
  grab(a,i)
  offset=[-.57,.72,-1.19,1.42,-.02,.42][turn]
  stand=[x+offset,0,line-5.18];target=add(stand,y=.19,z=2.32)
  def hand(m):
   return [m[0],.31,m[2]+1.12]
  hold(a,[f[0],2.28,f[2]],.72)
  go(a,stand,.15,hand=lambda m:[m[0],2.36,m[2]+1.13],pace=.82)
  hold(a,add(target,y=1.44),.66)
  t=tick
  while tick-t<57:
   drive(a,stand,target,brake=.11,yaw=0)
   loop()
  drive(a,hand=target,yaw=0);wait(.46)
  at=prop(i)
  assert at[2]>-116.84 and pl[a]['grab']==i,(at,pl[a]['grab'],target)

  v=sqrt(.24*(tee-at[2]+.05))
  notice('up',a,i,pos(a),at,v,pl[a]['velocity'])
  await_end=tick+1110
  await_start=tick
  toss(a,i,v,0,0)
  b=a-1 if a%2==0 else a+1
  while state().get('up')==turn:
   if tick>await_end:raise TimeoutError((state(),prop(i),pos(a)))
   drive(a,[x-1.9*way,0,line-6.44],brake=.24)
   if tick-await_start<42:
    drive(b,[x+offset+.57,0,prop(i)[2]+1.08],sprint=True,brake=.19)
   else:
    drive(b,[x-1.06*way,0,line-6.84],sprint=pos(b)[2]>-117,brake=.15)
   loop()
  stop();notice('land',i,prop(i),state()['score'],state()['swept'])
  wait(.18)
def do_range():
 line=p['field']['min'][2]-.35
 for attempt in range(15):
  hit=state()['hit'];b=centre(p['targets'][state()['order'][hit]])
  a=1+hit%4
  i=min([i for i in props if prop(i)[2]<line-.2],key=lambda i:flat(prop(i),pos(a)))
  if flat(pos(a),prop(i))>1.98:go(a,near(prop(i),pos(a),1.19))
  grab(a,i)
  stand=[b[0],0,line-.45]
  f=prop(i);m=pos(a)
  hold(a,[f[0],2.49,f[2]],.58)
  hold(a,[m[0],2.56,m[2]+1.09],.58)
  go(a,stand,.16,hand=lambda m:add(m,y=1.04,z=1.09))
  h=add(stand,y=1.61,z=1.04)
  drive(a,hand=h,yaw=0);wait(.92)
  start=prop(i);l=flat(start,b)
  assert flat(start,h)<.18,(start,h)
  lo,hi=3.,11.
  for _ in range(20):
   v=(lo+hi)*.5;y=start[1];x=0;vx=vy=v/sqrt(2)
   while y>.39:
    vx*=.996;vy=(vy-.1962)*.996;x+=.02*vx;y+=.02*vy
   x+=(.39-y)/vy*vx
   if x<l:lo=v
   else:hi=v
  notice('shot',hit,a,i,b,start,v)
  toss(a,i,v,degrees(atan2(b[0]-start[0],b[2]-start[2])),-45)
  wait(.64)
  starttick=tick
  while prop(i)[2]>line and tick-starttick<100:
   if prop(i)[1]<.65:notice('down',prop(i));break
   loop()
  wait(1.48);notice('hit',state(),prop(i))
  go(a,[158.2+1.2*(a-1),0,-145.73],.32,timeout=5)
