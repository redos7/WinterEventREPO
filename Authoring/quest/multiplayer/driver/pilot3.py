def carry(a,i,dest,photo=False):
 f=prop(i)
 go(a,near(f,c if photo else pos(a),1.22),.29)
 grab(a,i)
 m=pos(a)
 ang=lambda t:atan2(t[0]-m[0],t[2]-m[2])
 angle=ang(f);goal=ang(dest)
 for attempt in range(2):
  t=tick
  left=(goal-angle+pi)%(2*pi)-pi
  if attempt:left-=2*pi*(1 if left>0 else -1)
  while tick-t<200:
   if prop(i)[1]>1.06 or tick-t>53:
    step=max(-.14,min(.14,left));angle+=step;left-=step
   h=add(m,1.24*sin(angle),.66,1.24*cos(angle))
   drive(a,hand=h);loop()
   if abs(left)<.01 and flat(prop(i),h)<.32 and prop(i)[1]>.89:break
  if flat(prop(i),h)<.45:break
  angle=ang(prop(i))
 def ahead(m):
  h=near(m,dest,1.27);h[1]=m[1]+.72;return h
 stopat=near(dest,c if photo else f,.9 if photo else 1.52)
 go(a,stopat,.29,hand=ahead,pace=.75)
 drive(a,hand=add(dest,y=-.3 if photo else .46))
 wait(1.38)
 notice('place',i,prop(i),dest,pl[a]['grab'])
 if photo:until(lambda:state()['photo']['placed'])
 else:release(a);wait(.95)
def do_kitchen():
 zone=p['zone'];low=zone['min'];z=centre(zone)[2]
 groups=[[[low[0]+x,low[1],z+.2] for x in (.3,.9,1.5)],[[low[0]+x,low[1],z-.2] for x in (.6,1.2)]]
 for j,k in enumerate(state()['recipe']):
  i=props[k];group=groups[j//3];dest=min(group,key=lambda b:abs(prop(i)[0]-b[0]));group.remove(dest)
  a=1+j%4;carry(a,i,dest);notice('recipe',state())
  if state()['done']!=j+1:raise AssertionError(('missed',prop(i),state()))
  go(a,[pos(a)[0],0,-120.78],.26);go(a,[178.4 if j%2==0 else 181.6,0,-122.62],.37)
def do_library():
 for j,i in enumerate(props):
  k=state()['wants'].index(j%4);zone=p['bins'][k]
  b=add(centre(zone),x=-.3 if j<4 else .3);b[1]=zone['min'][1];carry(1 if j%2==0 else 3,i,b)
def do_wardrobe():
 photo=p['photo']
 if not state()['photo']['placed']:
  # Match the public clue text to a spot, then operate the four symbol keys.
  clues={'Под картой отдыхает багаж': 0, 'Luggage rests beneath the map': 0, 'Пустые рукава возле картины': 1, 'Empty sleeves by the painting': 1, 'Под красным сиденьем': 2, 'Beneath the red seat': 2, 'Дверцы слева от портрета': 3, 'Twin doors left of the portrait': 3, 'Дверцы справа от портрета': 4, 'Twin doors right of the portrait': 4, 'За дверцей качается маятник': 5, 'A pendulum swings behind this door': 5, 'Ящик под букетом': 6, 'A drawer beneath the bouquet': 6, 'Край узора у ваших ног': 7, 'The edge of the pattern underfoot': 7, 'За зимним пейзажем': 8, 'Behind the winter landscape': 8, 'За спиной вашего двойника': 9, 'Behind your reflection': 9, 'Над дверцами справа от портрета': 10, 'Above the doors right of the portrait': 10, 'Над циферблатом': 11, 'Above the clock face': 11}
  while not state()['photo']['found']:
   current=state()['photo'];n=current['attempt']
   if current['riddle']:
    j=clues[current['riddle']]
    go(1,near(photo['spots'][j]['at'],c,.92),.26)
   else:
    k=current['entered']
    sign=current['trail'][-1-k if lvl=='hard' else k]['sign']
    j=len(photo['spots'])+sign
    go(1,near(photo['keys'][sign],c,1.36),.16)
    if k==0:shot('lock')
   wait(.22)
   act(1,'quest_press',button=j,begun=begun,attempt=n)
   until(lambda:state()['photo']['attempt']>n,4)
   wait(.34)
  shot('found')
  wait(1.1);carry(1,props[0],photo['frame'],True)
 face=state()['face'];weights=[0]*32;weights[face]=100
 for a,k in zip(A,state()['costumes']):
  if pl[a]['costume']!=k:act(a,'costume',preset=k)
  act(a,'expression',weights=weights)
def do_bridge():
 i=props[1];f=prop(i);x=f[0]-1.3;edge=c[2]-2.7
 go(1,[x,0,f[2]],.14);wait(.2);grab(1,i)
 h=add(f,y=.35)
 for b in [[f[0],.86,f[2]],add(c,y=.86),add(c,y=.25)]:
  t=tick
  while tick-t<920:
   load=prop(i);gap=dist(h,b)
   if gap<.01 and flat(load,b)<.11:break
   if flat(load,h)<.2 and load[1]>h[1]-.6:h=mix(h,b,min(1,.023/max(gap,.0001)))
   drive(1,[x,0,min(edge,h[2])],h);loop()
  notice('bridge',b,prop(i),pos(1),pl[1]['grab'])
 wait(.8);drive(1,hand=prop(i));wait(.1);release(1);wait(1.3)
 x=prop(i)[0]
 for a in A:
  go(a,[x,0,c[2]-3.2],.14)
  z=p['goal']['min'][2]+(2.9 if a<=2 else 1.6)
  go(a,[x,0,z],.19)
  go(a,[c[0]+(1.55 if a%2==0 else -1.55),0,z])
def do_chest():
 i=props[0];f=prop(i);goal=centre(p['zone']);team=sorted(A,key=lambda a:pos(a)[0])
 targets={a:f[0]+(k-1.5)*.8 for k,a in enumerate(team)}
 offsets={a:max(-.38,min(.38,(targets[a]-f[0])*.75)) for a in team}
 def group(z,h,pace=.45,jump=False):
  for a in team:
   drive(a,[targets[a],0,z],add(h,x=offsets[a]) if h else None,pace,jump=jump)
 def line():return sum(pos(a)[2] for a in A)/4
 def move(z,h):
  t=tick
  while max(abs(pos(a)[2]-z)+abs(pos(a)[0]-targets[a]) for a in A)>.12 and tick-t<230:
   group(z,h,.84);loop()
 move(f[2]-1.4,None);stop();wait(.3)
 for a in team:drive(a,face=f)
 wait(.23)
 for a in team:act(a,'prop_grab',prop=i,point=add(f,x=offsets[a],y=.25))
 for _ in range(125):
  group(f[2]-1.4,[f[0],1.94,f[2]]);loop()
 notice('hands',state(),prop(i),[pos(a) for a in A])
 assert all(pl[a]['grab']==i for a in A)
 for wall in [-95.5,-90.5,goal[2]+.75]:
  end=wall-.65 if wall<-88 else goal[2]-1.4
  t=tick
  while line()<end-.04 and tick-t<500:
   if not all(pl[a]['grab']==i for a in A): raise AssertionError(('lost grip',state(),prop(i),[pl[a]['grab'] for a in A],[pos(a) for a in A]))
   group(end,[goal[0],1.94,min(goal[2],line()+1.45)],.24 if prop(i)[1]>.91 and prop(i)[2]>line()+1.18 else 0);loop()
  for step in range(115):
   if prop(i)[2]>=min(wall+.59,goal[2]-.06) and prop(i)[1]>.91:break
   group(end,[goal[0],1.94,min(wall+.82,goal[2])],.35);loop()
  notice('wall',wall,prop(i),[pos(a) for a in A],state())
  if prop(i)[2]<wall-1.6:raise AssertionError(('dropped',state(),prop(i),[pl[a]['grab'] for a in A]))
  if wall<-88:
   for k in range(2):
    t=tick
    while tick-t<52:
     group(wall+.94,[goal[0],1.94,max(wall+1.08,line()+1.18)],.9,jump=tick-t<10);loop()
    if min(pos(a)[2] for a in A)>wall+.2:break
 for _ in range(36):
  group(goal[2]-1.4,[goal[0],1.47,goal[2]]);loop()
 for j in range(46):
  group(goal[2]-1.4,[goal[0],max(.72,1.47-j*.029),goal[2]]);loop()
 for a in A:release(a)
 notice('chest',prop(i),state())
