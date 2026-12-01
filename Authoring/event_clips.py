"""glTF clips for inspecting individual R.E.P.O. event animations in DCC tools."""
from math import sin, cos, radians, sqrt


def add_event_clips(nodes, accessor):
    by_name={node['name']:i for i,node in enumerate(nodes)}
    clips=[]
    def clip(name):
        result=dict(name=name,channels=[],samplers=[]);clips.append(result);return result
    def track(clip,name,path,times,values):
        n=by_name[name]
        inp=accessor([(t,) for t in times],'f','SCALAR',5126,None)
        out=accessor(values,'ffff' if path=='rotation' else 'fff','VEC4' if path=='rotation' else 'VEC3',5126,None)
        clip['channels'].append(dict(sampler=len(clip['samplers']),target=dict(node=n,path=path)))
        clip['samplers'].append(dict(input=inp,output=out,interpolation='LINEAR'))
    def spin(axis,deg):
        half=radians(deg)/2
        return tuple((sin(half) if i==axis else 0) for i in range(3))+(cos(half),)
    def pos(name):return nodes[by_name[name]]['translation']
    def hidden(name):nodes[by_name[name]]['scale']=[0,0,0]
    box=clip('Midnight Post | Open the recovered music box')
    track(box,'Music chest lid','rotation',[0,.3,.9,9],[spin(0,v) for v in [0,-13,-79,-79]])
    name='Clockwork carousel';x,y,z=pos(name)
    track(box,name,'translation',[0,.35,1.3,9],[(x,y+h,z) for h in [-.64,-.64,.14,.14]])
    track(box,name,'scale',[0,.35,.40,9],[(s,)*3 for s in [0,0,1,1]])
    track(box,name,'rotation',list(range(11)),[spin(1,-67*t) for t in range(11)])
    hidden(name)
    scope=clip('Observatory | Turn the telescope')
    track(scope,'Turning telescope','rotation',[0,.5,1.4,1.9,3],[spin(1,d) for d in [72,36,36,0,0]])
    shower=clip('Observatory | Northern meteor shower')
    for i in range(9):
        name='Meteor '+str(i);x,y,z=pos(name);start=.24+.78*i
        track(shower,name,'translation',[0,start,start+1.65],[(x,y,z),(x,y,z),(x+5.6,y-3.4,z)])
        track(shower,name,'scale',[0,start,start+.18,start+1.47,start+1.65],[(s,)*3 for s in [0,0,1,1,0]])
        hidden(name)
    encore=clip('Cabaret | Candlelight encore')
    for i in range(12):
        name=f'Audience star {i+1:02}';x,y,z=pos(name);start=.01+(2-i//4)*.83+(i%4)*.14
        track(encore,name,'scale',[0,start,start+3.25,start+6.5],[(s,)*3 for s in [0,0,1.4,0]])
        track(encore,name,'translation',[0,start,start+3.25,start+6.5],[(x,h,z) for h in [1.38,1.38,2.23,1.38]])
        hidden(name)
    departure=clip('Winterglass | Last train and luggage door')
    name='Winterglass locomotive';x,y,z=pos(name)
    track(departure,name,'translation',[0,1.275,2.55,3.825,5.1,7,8.275,9.55,10.825,12.1],
          [(x+5.7*t,y,z) for t in [0,.15625,.5,.84375,1,1,.84375,.5,.15625,0]])
    name='Lost luggage screen';x,y,z=pos(name)
    track(departure,name,'translation',[0,4.5,5.2,5.9,12.1],[(x+t,y,z) for t in [0,0,1.525,3.05,3.05]])
    globe=clip('Keeper room | Wind the snowglobe')
    track(globe,'Keepsake village','rotation',[0,4,8,12],[spin(1,d) for d in [0,-120,-240,-360]])
    signal=clip('Icehouse | Trace the moonlight')
    for i,(length,angle) in enumerate([(2.54,0),(3.3,90),(3,0),(4.58,-90)]):
        name='Moonbeam '+str(i);start=.1+1.5*i
        hidden(name)
        track(signal,name,'scale',[0,start,start+.2,7],[(0,0,0),(0,0,0),(length,1,1),(length,1,1)])
        track(signal,name,'rotation',[0,7],[spin(1,angle)]*2)
        if i:
            face=-45 if i==3 else 45
            track(signal,'Prism mirror '+str(i),'rotation',[0,start-.35,start,7],[spin(1,d) for d in [face-90,face-90,face,face]])
    return clips
