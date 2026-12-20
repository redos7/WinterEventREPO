def do_snowman():
 ring=centre(p['build']);ring[1]=0
 crew=[1,3,4];first=w['snow']['first']
 centers=[add(ring,x=-3,z=-2.6),add(ring,x=3,z=-2.6),add(ring,x=-3,z=2)]
 sizes=state()['sizes'];ids=[]
 def rad(i):return w['snow']['lumps'][i-first][0]*.01
 for j in range(162):
  for k,a in enumerate(crew):
   dest=add(centers[k],z=-1.4)
   drive(a,dest,sprint=flat(pos(a),dest)>1.75)
  e=pos(2);drive(2,add(ring,x=5.25,z=-3.55),sprint=True)
  loop()
  if all(flat(pos(a),add(centers[k],z=-1.4))<.25 for k,a in enumerate(crew)) and pos(2)[1]<1.5:break
 stop()
 for a in crew:drive(a,pitch=60)
 wait(.33)
 for a in crew:act(a,'snow_make')
 wait(1.4)
 for a in crew:
  candidates=[j+first for j,row in enumerate(w['snow']['lumps']) if row[1]==1 and row[0]<=14 and j+first not in ids]
  i=min(candidates,key=lambda i:flat(pos(a),prop(i)))
  ids.append(i);grab(a,i)
 notice('packed',ids,[prop(i) for i in ids])
 t=tick;ready=set()
 while len(ready)<3:
  if tick-t>1300:raise TimeoutError(('roll',[(pos(a),prop(i),rad(i),pl[a]['grab']) for a,i in zip(crew,ids)]))
  for k,(a,i) in enumerate(zip(crew,ids)):
   m=pos(a);load=prop(i);r=rad(i)
   threshold=sizes[k]-.011-(.03*flat(load,ring)+.009 if not k else 0)
   # In the optional tolerance check the player stops rolling at the lower limit.
   if os.getenv('SNOW_EDGE') and k==1:threshold=sizes[k]-state()['tol']-.001
   if k in ready or r>=threshold:
    if k not in ready:notice('rolled',a,i,r,sizes[k],prop(i),flat(load,ring));ready.add(k)
    if k==0:drive(a,hand=[load[0],r+.09,load[2]])
    if k>0:
     h=near(m,ring,1.2);h[1]=1.47;drive(a,hand=h)
    continue
   angle=1.57*(tick-t)/50
   target=add(centers[k],x=1.4*sin(angle),z=-1.4*cos(angle))
   h=near(m,target,1+r);h[1]=load[1]
   drive(a,target,h,.75)
  if len(ready)==3:break
  loop()
 for k,(a,i) in enumerate(zip(crew,ids)):
  t=tick
  while len(state()['man'])<=k:
   if tick-t>660:raise TimeoutError(('stack',k,state(),pos(a),prop(i),pl[a]['grab']))
   m=pos(a);b=prop(ids[k-1]) if k else ring;r=rad(i);load=prop(i)
   if pl[a]['grab']!=i:
    if flat(load,m)>2:go(a,near(load,m,1.36))
    grab(a,i);continue
   stand=near(b,m,1.15+r)
   if k==0:
    h=[b[0],r+(.36 if r>=sizes[0] and flat(load,b)>.27 else 0),b[2]]
    if flat(load,m)<.83 and flat(load,b)>1.0:
     stand=near(b,load,flat(load,b)+1.27)
   else:
    top=b[1]+rad(ids[k-1])+r+.12
    h=mix(load,b,.35) if load[1]<top+.16 and flat(load,b)>.18 else b.copy()
    h[1]=top+(.32 if flat(load,b)>.15 else 0)
   drive(a,stand,h,.82)
   if flat(load,b)<(.18 if not k else .075) and (not k or abs(load[1]-r-b[1]-rad(ids[k-1]))<.07):
    release(a);wait(.65)
   loop()
  notice('man',state(),[prop(i) for i in ids])
  if pl[a]['grab']==i:release(a)
  go(a,near(ring,pos(a),3.13),.34)
 wait(.36);shot('stacked')
 base=prop(ids[0]);mid=prop(ids[1]);head=prop(ids[2]);rb,rm,rh=state()['man'];f=state()['face']
 face=p['faces'][f] if isinstance(f,int) else add(base,x=2)
 dx,_,dz=near([0,0,0],add(face,x=-base[0],z=-base[2]),1)
 slots=[add(head,y=rh+.18),add(head,x=dx*(rh+.16),z=dz*(rh+.16)),add(head,x=dx*(rh+.12),y=-rh*.8,z=dz*(rh+.12)),add(mid,x=dx*(rm+.17),y=.06,z=dz*(rm+.17)),add(mid,x=-dz*(rm+.26),z=dx*(rm+.26))]
 def circle(a,goal,held):
  t=tick
  while flat(pos(a),goal)>.28:
   if tick-t>440:raise TimeoutError(('circle',a,pos(a),goal))
   m=pos(a);delta=lambda b:atan2(b[0]-base[0],b[2]-base[2])
   angle=delta(m);dif=(delta(goal)-angle+pi)%(2*pi)-pi
   dest=goal
   if abs(dif)>1.3:
    ang=angle+(.88 if dif>0 else -.88)
    dest=add(base,x=2.17*sin(ang),z=2.17*cos(ang))
   h=near(m,base,.88);h[1]=2.36 if kind==0 else 1.72
   drive(a,dest,h if held else None,sprint=flat(m,dest)>1.94);loop()
  stop(a)
 for kind in state()['wants']:
  i=props[kind];s=slots[kind]
  for attempt in range(3):
   if kind in state()['worn']:break
   a=2;load=prop(i)
   if kind==4:
    # Approach from outside so this 90 cm prop cannot be pinned under our own feet.
    circle(a,near(base,load,flat(base,load)+1.18),False)
   elif flat(load,base)>1.95:circle(a,add(load,x=2.75) if load[1]>2 else near(load,base,1.14),False)
   else:circle(a,near(base,load,1.65),False)
   grab(a,i,add(prop(i),y=.07))
   if kind==4:
    # Lift before walking, then turn the long axis tangent to the middle ball.
    # Wait for the physical prop to enter the attachment zone before letting go.
    hold(a,add(near(pos(a),base,1.06),y=1.12),.7)
    s=near(mid,pos(a),rm+.27);s[1]=mid[1]
    circle(a,near(base,s,1.96),True)
    angle=atan2(s[0]-mid[0],s[2]-mid[2])
    turn=[0,sin(angle/2),0,cos(angle/2)]
    t=tick;quiet=0;last=prop(i);lasttick=t
    while tick-t<140:
     drive(a,hand=s,turn=turn);loop()
     if tick>lasttick:
      loc=prop(i)
      speed=dist(last,loc)*50/(tick-lasttick)
      quiet=quiet+tick-lasttick if dist(loc,mid)<rm+.46 and speed<1.2 else 0
      last,lasttick=loc,tick
      if quiet>=8:break
    notice('broom',s,prop(i),'actor',pos(a),'settled',quiet,'took',tick-t)
    release(a);wait(.64);continue
   circle(a,near(base,s if kind else pos(a),1.66),True)
   if not kind:hold(a,add(s,y=.39),.66)
   hold(a,s,.84);notice('dress',kind,s,prop(i),pl[a]['grab'])
   release(a);wait(.64)
  assert kind in state()['worn'],state()
 wait(.35);shot('dressed')
