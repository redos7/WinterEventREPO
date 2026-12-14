from pathlib import Path
import time,json,socket,subprocess,itertools,tempfile,sys,math,heapq
qa=Path.cwd()
world=Path(sys.argv[1]).resolve()
jitter='--jitter' in sys.argv
for client in 'AB':
    assert (qa/client/'events.txt').exists() and not (qa/client/'msg0').exists()

with tempfile.TemporaryDirectory(dir='/private/tmp') as tmp:
    path=Path(tmp)
    cfg=json.loads((world/'data/cabaret.json').read_text())
    for i in range(6):
        cfg['drinks'][i]=[(i-2.5)*.34,.035,cfg['arrivals'][0][2]+1.45]
    (path/'map.json').write_text(json.dumps(cfg))
    proc=subprocess.Popen([world/'red-native-world',path/'state',path/'map.json'],stdout=open('server.log','w'),stderr=subprocess.STDOUT)
    try:
        addr=path/'state/bridge.sock'
        for _ in range(500):
            if addr.exists():break
            if proc.poll()!=None:raise RuntimeError(Path('server.log').read_text())
            time.sleep(.01)
        s=socket.socket(socket.AF_UNIX,socket.SOCK_STREAM);s.settimeout(4);s.connect(str(addr))
        f=s.makefile('rb');ids=itertools.count(1)
        def call(op,**kw):
            s.sendall(json.dumps(dict(v=1,id=next(ids),command=dict(op=op,room='Spill',**kw))).encode()+b'\n')
            a=json.loads(f.readline())
            if not a['ok']:raise Exception(op,kw,a['error'])
            return a['data']
        call('create');call('open',open=True)
        for actor in [1,2]:call('join',actor=actor,name='Guest'+str(actor))
        seq=itertools.count(1)
        def look(yaw=0,pitch=0,turn=0):
            k=math.radians(turn)/2
            call('input',actor=1,input=dict(seq=next(seq),direction=[0,0],yaw=yaw,pitch=pitch,pull=[(i-2.5)*.34,1.1,-73.4],turn=[0,0,math.sin(k),math.cos(k)]))
        def act(kind,**kw):call('action',actor=1,action=dict(action=kind,**kw))
        old=None;last=-1;queue=[];order=itertools.count();nums={'A':0,'B':0}
        def pump():
            global old,last,sc
            sc=call('snapshot')
            tick=sc['tick']
            if tick!=last:
                last=tick
                d=sc['drinks']
                spill=old is not None and any(a['spilt']>b['spilt'] for a,b in zip(d,old))
                if spill:print('spill',tick,[i for i,a in enumerate(d) if a['spilt']],flush=True)
                packet=dict(tick=tick,epoch=sc['epoch'],revision=sc['revision'],poses=[sc['props'][r['prop']][:7] for r in d[:6]],spill=spill)
                if d!=old or tick%10==0:packet['set']=dict(drinks=d)
                old=d
                for client,ms in [('A',10),('B',85)]:
                    # Jitter stays below a tick so reliable drink updates retain their order.
                    if jitter and 'set' not in packet and (tick+ms)%7==0:continue
                    extra=(tick*13+ms*7)%19 if jitter else 0
                    heapq.heappush(queue,(time.monotonic()+(ms+extra)/1000,next(order),client,dict(packet,rtt=ms*2)))
            while queue and queue[0][0]<=time.monotonic():
                _,_,client,p=heapq.heappop(queue)
                file=qa/client/'tmp-msg'
                file.write_text(json.dumps(p,separators=(',',':')))
                file.replace(qa/client/('msg'+str(nums[client])))
                nums[client]+=1
        def run(t,repeat=None):
            end=time.monotonic()+t;prev=-1
            while time.monotonic()<end:
                pump()
                if repeat and prev!=last:repeat();prev=last
                time.sleep(.002)
        run(1)
        print('initial',sc['players'][0]['position'],[sc['props'][r['prop']][:3] for r in old[:6]],[r['sips'] for r in old[:6]],flush=True)
        for i in [5,0,1,2,3,4]:
            k=old[i]['prop']
            look();act('prop_grab',prop=k)
            run(.50,look)
            assert old[i]['sips']==3,(i,old[i])
            if i%2==0:
                run(.65,lambda:look(turn=95))
                act('prop_release')
            else:
                act('prop_throw',strength=.6,aim=dict(prop=k,tick=last,yaw=0,pitch=-10))
            run(.45)
            print('cup',i,'thrown',old[i]['thrown'],'owner',old[i]['owner'],'sips',old[i]['sips'],flush=True)
            assert old[i]['spilt']==1 and old[i]['sips']==0 and old[i]['thrown']==bool(i%2)
        run(.65)
    finally:
        proc.terminate();proc.wait(5)
