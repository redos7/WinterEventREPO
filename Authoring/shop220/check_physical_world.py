"""Run against an unpacked world archive. Uses private temporary state and a local Unix socket."""
import argparse, json, math, socket, subprocess, tempfile, time
from pathlib import Path
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('world',type=Path,help='Directory containing red-native-world and data/cabaret.json')
world=parser.parse_args().world.resolve(); asset=world/'data/cabaret.json'; checks=[]
def run(folder,mapfile,exercise):
    with subprocess.Popen([str(world/'red-native-world'),str(folder),str(mapfile)], stdout=subprocess.DEVNULL,stderr=subprocess.PIPE,text=True) as process:
        try:
            path=folder/'bridge.sock'
            for i in range(240):
                if path.exists() or process.poll() is not None:break
                time.sleep(.025)
            assert process.poll() is None,process.stderr.read()
            with socket.socket(socket.AF_UNIX,socket.SOCK_STREAM) as sock:
                sock.settimeout(4);sock.connect(str(path)); replies=sock.makefile('rb');seq=0
                def call(op,want=None,**fields):
                    nonlocal seq
                    seq+=1;sock.sendall(json.dumps(dict(v=1,id=seq,command=dict(op=op,**fields))).encode()+b'\n')
                    ans=json.loads(replies.readline());assert ans['id']==seq
                    if want:assert ans.get('error')==want,ans
                    else:assert ans['ok'],(op,ans);return ans['data']
                ping=call('ping');assert 'physx' in str(ping['engine']).lower() and ping['tick_hz']==50,ping
                for kind in (range(4) if exercise else range(1)):
                    room='Goods'+str(kind)
                    def game(op,**fields):return call(op,room=room,**fields)
                    def act(actor,name,want=None,**fields):return game('action',actor=actor,action=dict(action=name,**fields),want=want)
                    state=game('create');assert 'festive_props' in state['implemented'] and state['festive']['prices']==[1,2,1,1]
                    game('open',open=True);game('join',actor=1,name='Buyer');game('join',actor=2,name='Guest')
                    time.sleep(.20)
                    if not exercise:
                        act(1,'festive_buy',kind=kind,physical=True,want='out_of_reach');continue
                    act(1,'festive_buy',kind=kind,physical=True);time.sleep(.16)
                    def snap():return game('snapshot')
                    state=snap(); player=state['players'][0]; eye=player['position'][:];eye[1]+=.65
                    row=state['festive']['items'][0];prop=row['prop'];slot=kind%3;p=state['props'][prop]
                    x,y,z=[p[i]-eye[i] for i in range(3)]
                    def aim(i,yaw,pitch):
                        game('input',actor=1,input=dict(seq=i,direction=[0.,0.],yaw=yaw,pitch=pitch))
                    aim(1,math.degrees(math.atan2(x,z)),math.degrees(math.atan2(-y,math.hypot(x,z))))
                    time.sleep(.05)
                    act(1,'prop_grab',prop=prop,point=p[:3])
                    def transfer(a,mode,**kwargs):return act(a,'festive_use',kind=kind,prop=prop,slot=slot,mode=mode,**kwargs)
                    transfer(1,'store');state=snap()
                    assert state['festive']['items'][0]['owner']==1 and state['festive']['items'][0]['slot']==slot and state['players'][0]['grab'] is None
                    transfer(2,'take',want='slot_changed')
                    aim(2,-90.,0.);transfer(1,'take');state=snap()
                    assert len(state['festive']['items'])==1 and state['festive']['items'][0]['owner']==0
                    checks.append((kind,prop,slot))
                    game('leave',actor=2);game('leave',actor=1)
        finally:
            process.terminate();process.wait(timeout=5)
with tempfile.TemporaryDirectory(prefix='festive-smoke-') as temp:
    temp=Path(temp)
    for fixture in (False,True):
        folder=temp/str(fixture);folder.mkdir(mode=0o700)
        if fixture:
            data=json.loads(asset.read_text()); data['arrivals'][0]=[17.85,1.,-25.]
            scenario=temp/'arrival-at-counter.json';scenario.write_text(json.dumps(data))
        else:scenario=asset
        run(folder,scenario,fixture)
print('PASS packaged world and map, local IPC, PhysX 50 Hz; four purchases, grab/store/foreign take rejection/retrieval; (kind,prop,slot)',checks)
