def walk(a,x,z,hand=None,jump=False,rad=.17,timeout=11,pace=1):
 target=[x,0,z-68]
 start=tick
 while flat(pos(a),target)>rad:
  m=pos(a)
  if tick-start>timeout*50:raise TimeoutError(('walk',a,pos(a),target,pl[a]['grab'],state()))
  sprint=flat(m,target)>2.15 and (hand is None or z>-9)
  drive(a,target,add(m,*hand) if hand else None,pace,sprint=sprint,jump=jump and tick-start<9,brake=.116)
  loop()
 drive(a,hand=add(pos(a),*hand) if hand else None)
 write('pilot',ctrl)
def hold(a,h,s):
 drive(a,hand=h);wait(s)
def do_warehouse():
 free=list(props)
 for j,(z,y) in enumerate([(-71.67,.3),(-71.67,.9),(-71.04,.3)]):
  a=j+2;b=[159.4,y,z];i=min(free,key=lambda i:flat(prop(i),b));free.remove(i)
  f=prop(i);go(a,near(f,pos(a),1.19),.15);wait(.18)
  grab(a,i,add(prop(i),y=.29))
  height=y+.52;lift=.37
  def move(m,goal):
   nonlocal lift
   delta=m[1]-prop(i)[1]
   if abs(delta)<.23:lift=max(.18,min(.67,lift+.046*delta))
   drive(a,goal,add(m,y=lift+.29),pace=.63);loop()
  stand=add(b,z=1.34)
  t=tick
  while prop(i)[1]<height-.08 and tick-t<125:move([f[0],height,f[2]],None)
  t=tick
  while flat(pos(a),stand)>.12 and tick-t<200:
   h=near(pos(a),b,min(1.15,flat(pos(a),b)));h[1]=height;move(h,stand)
  for k in range(40):move([b[0],height,z],None)
  for k in range(64):move([b[0],max(y-.04,height-k*.014),z],None)
  hold(a,add(prop(i),y=.29),.09);release(a);wait(.5)
  notice('crate',i,b,prop(i))
  go(a,[pos(a)[0],0,-68.8],.28)
 go(1,[159.4,0,-69.96],.17)
 t=tick
 while tick-t<850:
  drive(1,[159.4,0,-71.67],jump=(tick-t)%48<11,pace=.73)
  loop()
  if dist(pos(1),p['button'])<2.22:
   press(1,0,.33)
 raise AssertionError((pos(1),[prop(i) for i in props]))
def do_scales():
 a=4
 def weigh(k,on):
  i=86+k;f=prop(i);x=203.99+(k%3)*.82 if on else 195.+k*2
  z=-36.68+k//3*.91 if on else -30.
  walk(a,f[0],-31.65 if on else -34.32,rad=.23)
  grab(a,i);hold(a,[f[0],2.28,f[2]],.71)
  dz=-1.7 if on else 1.65
  hold(a,[pos(a)[0],2.37,pos(a)[2]+dz],.62)
  walk(a,x,-34.32 if on else -31.65,hand=[0,1.38,dz])
  hold(a,[x,1.24,z-68],.83);release(a);wait(.4)
  notice('weigh',k,on,prop(i),state()['right'])
  assert (abs(prop(i)[0]-205)<1.5 and abs(prop(i)[2]+104.5)<1.5)==on
 if lvl=='easy':
  def mount(actor,x):
   walk(actor,207.5,-34.25);walk(actor,207.42,-37.42);walk(actor,x,-37.51,jump=True,rad=.23)
  def off(actor,z):
   walk(actor,207.6,-37.53,jump=True);walk(actor,208.2,z)
  bits=0;vals=state()['values'];extra=0
  walk(2,194,-33.6)
  mount(3,204.06)
  if state()['cargo']>=170:
   mount(2,204.98);extra=1
  else:weigh(4,True);bits=16
  mount(4,205.9);wait(1);notice('crew',state())
  until(lambda:state()['stage']>0,9)
  off(4,-34.5)
  if extra:off(2,-39.8)
  for j in (1,2):
   s=state();target=s['cargo']+s['target']+(s['ice']-8 if j==2 else 0)
   def kg(b):return sum(v for k,v in enumerate(vals) if b>>k&1)
   choice=min(((b,n) for b in range(64) for n in (1,2)),key=lambda y:10*max(0,abs(kg(y[0])+60*y[1]-target)-8)+4*(bits^y[0]).bit_count()+(y[1]-1))
   want,count=choice;notice('target',j,target,choice)
   for k in range(6):
    if (bits^want)>>k&1:weigh(k,bool(want>>k&1))
   bits=want
   if count==2:mount(4,205.77)
   wait(.8);notice('loaded',state())
   until(lambda:state()['stage']!=j,36)
   if count==2:off(4,-34.5)
  return
 if lvl!='easy':
  for r in [2,3]:
   walk(r,190.71,-33);walk(r,190.71,-45.5);walk(r,205-r,-45.5)
 bits=0;vals=state()['values'] if lvl!='hard' else []
 if lvl=='hard':
  for k in range(6):
   before=state()['right'];weigh(k,True);bits|=1<<k;vals.append(state()['right']-before)
 for j in range(3):
  s=state();aim=s['cargo']+s['target']-60
  def total(b):return sum(v for i,v in enumerate(vals) if b>>i&1)
  def fits(b):return total(b)==aim if j<2 else 0<=total(b)-aim<=max(0,s['ice']-(6.3*(bits^b).bit_count()+9)*s['melt'])
  best=min(filter(fits,range(64)),key=lambda b:(b^bits).bit_count() if j<2 else -total(b))
  notice('scale',j,vals,bits,best,aim)
  for k in range(6):
   if (best^bits)>>k&1:weigh(k,bool(best>>k&1))
  bits=best
  walk(a,207.4,-34.2);walk(a,207.4,-37.38);walk(a,205.6,-37.38,jump=True)
  wait(1.1);notice('loaded',pos(a),state())
  until(lambda:state()['stage']!=j,50)
  walk(a,207.4,-37.38,jump=True);walk(a,207.4,-34.2)
