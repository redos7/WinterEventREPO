from pathlib import Path
from argparse import ArgumentParser
import time,json,socket,subprocess,itertools,tempfile,math,heapq
qa=Path.cwd()
if not __debug__:
    raise SystemExit("Run without Python optimization so that all checks execute.")
parser=ArgumentParser()
parser.add_argument('world',type=Path)
parser.add_argument('--jitter',action='store_true')
inputs=parser.add_mutually_exclusive_group()
inputs.add_argument('--cadence-ms',type=int,help='Send idle inputs and suppress B for N ms each second')
inputs.add_argument('--follow-b',action='store_true',help='Drive B input from completed player frames')
args=parser.parse_args()
world=args.world.resolve()
jitter=args.jitter
if args.cadence_ms is not None and not 0<=args.cadence_ms<=980:
    parser.error('--cadence-ms must be between 0 and 980')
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
        seq_b=itertools.count(1)
        gap_ticks=((args.cadence_ms or 0)+19)//20
        if args.cadence_ms is not None:
            print('idle inputs 50 Hz, B suppresses last',gap_ticks,'ticks per second,',gap_ticks*20,'ms',flush=True)
        def idle(actor,counter):
            call('input',actor=actor,input=dict(seq=next(counter),direction=[0,0],yaw=0))
        def look(yaw=0,pitch=0,turn=0):
            k=math.radians(turn)/2
            call('input',actor=1,input=dict(seq=next(seq),direction=[0,0],yaw=yaw,pitch=pitch,pull=[(i-2.5)*.34,1.1,-73.4],turn=[0,0,math.sin(k),math.cos(k)]))
        def act(kind,**kw):call('action',actor=1,action=dict(action=kind,**kw))
        old=None;last=-1;queue=[];order=itertools.count();nums={'A':0,'B':0}
        reliable={'A':0,'B':0}
        def pump():
            global old,last,sc
            sc=call('snapshot')
            tick=sc['tick']
            if tick!=last:
                last=tick
                d=sc['drinks']
                spill=old is not None and any(a['spilt']>b['spilt'] for a,b in zip(d,old))
                if spill:
                    for cup,(current,previous) in enumerate(zip(d,old)):
                        if current['spilt']>previous['spilt']:
                            due=current.get('spill_at')
                            print('spill',tick,'cup',cup,'spill_at',due,'delta_ticks',due-tick if due is not None else None,flush=True)
                packet=dict(tick=tick,epoch=sc['epoch'],revision=sc['revision'],poses=[sc['props'][r['prop']][:7] for r in d[:6]],spill=spill)
                if d!=old or tick%10==0:packet['set']=dict(drinks=d)
                old=d
                for client,ms in [('A',10),('B',85)]:
                    if jitter and 'set' not in packet and (tick+ms)%7==0:continue
                    extra=(tick*13+ms*7)%19 if jitter else 0
                    due=time.monotonic()+(ms+extra)/1000
                    if 'set' in packet:
                        # Two snapshots can arrive back-to-back after a server hitch.
                        # Preserve reliable delivery order even when jitter reverses them.
                        due=reliable[client]=max(reliable[client],due)
                    heapq.heappush(queue,(due,next(order),client,dict(packet,rtt=ms*2)))
            while queue and queue[0][0]<=time.monotonic():
                _,_,client,p=heapq.heappop(queue)
                file=qa/client/'tmp-msg'
                file.write_text(json.dumps(p,separators=(',',':')))
                file.replace(qa/client/('msg'+str(nums[client])))
                nums[client]+=1
        last_input=-1
        paused=False
        pulse=qa/'B'/'pulse'
        previous_pulse=0
        last_b=None
        def run(t,repeat=None):
            global last_input,paused,previous_pulse,last_b
            end=time.monotonic()+t;prev=-1
            while time.monotonic()<end:
                pump()
                if repeat and prev!=last:repeat();prev=last
                if (args.cadence_ms is not None or args.follow_b) and last_input!=last:
                    last_input=last
                    if repeat is None:idle(1,seq)
                    if args.follow_b:
                        stamp=pulse.stat().st_mtime_ns if pulse.exists() else 0
                        if stamp!=previous_pulse:
                            previous_pulse=stamp
                            if last_b is not None and last-last_b>=6:
                                print('B frame input gap',last_b,last,(last-last_b)*20,'ms',flush=True)
                            idle(2,seq_b)
                            last_b=last
                        time.sleep(.002)
                        continue
                    suppress=last%50>=50-gap_ticks
                    if suppress!=paused:
                        print('B idle inputs','paused' if suppress else 'resumed','tick',last,flush=True)
                        paused=suppress
                    if not suppress:idle(2,seq_b)
                time.sleep(.002)
        run(1)
        if args.follow_b and last_b is None:raise RuntimeError('B did not send frame pulses, check -spillPulse')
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
        proc.terminate()
        try:proc.wait(5)
        except subprocess.TimeoutExpired:
            proc.kill();proc.wait(5)
            raise
