def do_mailrush():
 def route(x,z,h):
  target=[x,0,z-68];t=tick
  while flat(pos(a),target)>.23:
   if tick>t+450:raise AssertionError(('mail',a,pos(a),target))
   drive(a,target,add(pos(a),*h),sprint=flat(pos(a),target)>2)
   b=5-a;f=pos(b);back=[186.1 if f[0]>186.6 and f[2]>-71.2 else 181.6,0,-72.84]
   drive(b,back,sprint=flat(f,back)>2)
   loop()
  stop(5-a);drive(a,hand=add(pos(a),*h))
 def sack(i):
  x=prop(i)[0]
  walk(a,186,-3.62);walk(a,186,-.54);walk(a,x-1.12,-.54);walk(2,x+1.12,-.54)
  for u in (a,2):drive(u,face=prop(i))
  wait(.18)
  for u in (a,2):act(u,'prop_grab',prop=i,point=add(prop(i),x=-.18 if u==a else .18,y=.24))
  t=tick;high=0; x=prop(i)[0]
  helper=5-a;assist=False;arrived=None
  while tick-t<1580:
   m=mix(pos(a),pos(2),.5)
   if flat(m,[192.5,0,-63.94])<.24:
    if not high:high=1;arrived=tick
    if prop(i)[1]>2.19:high=60
   h=([x,3.65,-70] if tick-t<98 else [192.5,2.62,-61.55] if high>59 else [192.5,3.38,-63.76] if high else [m[0]+.46,3.41,m[2]+.35])
   if high>59:
    # Carry it high across the lip before setting it down in the wagon.
    h=[192.5,3.13,-62.35] if prop(i)[2]<-62.72 else [192.5,2.87,-61.42]
   if tick%50<=1:notice('sack',prop(i),m,high,pl[a]['grab'],pl[2]['grab'])
   for u in (a,2):drive(u,[192.5+(-1.12 if u==a else 1.12),0,-63.94] if tick-t>141 else None,add(h,x=-.18 if u==a else .18),.72)
   if arrived and tick-arrived>245:
    if pl[helper]['grab']==i:
     drive(helper,[192.48,0,-64.21],add(h,y=.05))
    elif not assist:
     near_sack=[192.48,0,-65.04]
     if flat(pos(helper),near_sack)>.21:drive(helper,near_sack,sprint=True)
     else:
      assist=True;drive(helper,face=prop(i));wait(.17)
      act(helper,'prop_grab',prop=i,point=add(prop(i),y=.15,z=-.16))
   if prop(i)[2]>-62.15 and prop(i)[1]>1.03:
    for u in (a,2,helper):release(u)
    return
   loop()
  raise AssertionError(('sack',prop(i),pos(a),pos(2),pl[a]['grab'],pl[2]['grab']))
 def ready():
  edge=None;best=[]
  for k,v in enumerate(state()['parcels']):
   if v['st']==1:
    x,y,z=prop(v['prop'])
    if 179.12<x<184.49 and y<1.6 and abs(z+70)<.56:
     if x<182.94:best.append((y,-abs(181.6-x),k))
     if v['kind']!=4:edge=k
  return max(best)[2] if best else edge
 walk(3,188.76,-6.93);walk(2,202,-8.25);walk(2,191.85,-8.25);walk(2,187,1.85)
 a=1
 for attempt in range(24):
  if pos(a)[0]>186.42 and pos(a)[2]>-71.42:walk(a,186.4,-3.65)
  walk(a,181.6,-3.65)
  until(lambda:ready()!=None,18)
  k=ready();v=state()['parcels'][k];i=v['prop'];q=prop(i);prev=state()['delivered']
  notice('parcel',prev,v,q,run['remaining'])
  if v['kind']==4:sack(i)
  else:
   if abs(q[0]-pos(a)[0])>.96:walk(a,q[0]+.21,-3.38,rad=.28)
   drive(a,face=prop(i));wait(.14)
   for attempt in range(3):
    act(a,'prop_grab',prop=i,point=add(prop(i),y=.10,z=-.055))
    for j in range(13):
     loop()
     if pl[a]['grab']==i:break
    if pl[a]['grab']==i:break
    walk(a,prop(i)[0]+.14,-3.29,rad=.31)
   if pl[a]['grab']!=i:continue
   f=prop(i);hold(a,[f[0],2.47,f[2]],.46);hold(a,[pos(a)[0]+1.36,2.31,pos(a)[2]],.42)
   if v['reg'] or v['smudge']:
    route(186.12,-6.36,[1.36,1.47,0])
    for retry in range(3):
     if retry:
      grab(a,i);hold(a,[187,2.15,-76],.55)
     hold(a,[186.98,2.24,-75.93],.44)
     hold(a,[186.98,1.20,-75.93],.7)
     notice('desk',prop(i),pos(a),pl[a]['grab'])
     release(a);wait(.56)
     if state()['pad']==k:break
    notice('pad',prop(i),state()['pad'])
    assert state()['pad']==k
    if v['reg'] and not v['stamp']:
     for _ in range(14):
      if state()['clock'][0]==state()['dial']:break
      before=state()['dial'];press(3,1 if (state()['clock'][0]-before)%12<=6 else 0,.1);until(lambda:state()['dial']!=before,1.2)
     press(3,2,.24)
    grab(a,i);hold(a,[186.98,2.29,-75.93],.4);hold(a,[187.54,2.35,-74.35],.42)
   else:route(186.22,-3.53,[1.32,1.18,0])
   for turn in range(4):
    dest=state()['parcels'][k]['go']
    if dest==4:route(192.52,4.18,[.4,1.14,1.26])
    else:
     z=-6.6+3.4*dest;route(197.88,z,[.59,1.23,0])
    if state()['parcels'][k]['go']==dest:break
    notice('reroute',dest,state()['parcels'][k]['go'])
   if dest==4:hold(a,[192.5,1.85,-61.66],.96)
   else:
    hold(a,[198.44,3.62,z-68],.47);hold(a,[199.5,3.35,z-68],.7);hold(a,[199.5,2.92,z-68],.26)
    # A parcel can snag the front lip of a cubby. Lift it clear before letting go.
    for retry in range(3):
     box=p['boxes'][dest]
     if all(lo+.065<coord<hi-.065 for lo,coord,hi in zip(box['min'],prop(i),box['max'])):break
     notice('recenter',dest,prop(i),pos(a),pl[a]['grab'])
     assert pl[a]['grab']==i
     hold(a,[198.48,3.67,z-68],.66)
     hold(a,[199.55,3.55,z-68],.81)
     hold(a,[199.53,3.04,z-68],.44)
   notice('dest',dest,prop(i),pos(a),pl[a]['grab'])
   release(a)
  wait(.36);until(lambda:state()['delivered']==prev+1 or state()['parcels'][k]['st']==0,1.7)
  a=5-a
