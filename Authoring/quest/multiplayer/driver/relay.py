"""Per-player loopback datagram relay for Unity WAN audits. Opaque payloads."""
import heapq,json,math,random,selectors,socket,sys,time,signal
from pathlib import Path
from collections import defaultdict,Counter
d=Path(sys.argv[1])
front,back,seed=map(int,sys.argv[2:])
ip='127.0.0.1'
sel=selectors.DefaultSelector()
store={}
sessions={}
streams={}
q=[]
seq=0

running=True
def stop(*_):
 global running
 running=False
signal.signal(signal.SIGTERM,stop)
class Stream:
 def __init__(self,key,code):
  self.key=key
  self.random=random.Random(seed+code)
  self.order=self.last=0
  self.counts=defaultdict(Counter)
  streams[key]=self
 def packet(self,data,sock,peer,now):
  global seq
  self.order+=1
  stats=self.counts[case]
  stats['seen']+=1
  stats['bytes']+=len(data)
  if self.random.random()<.03:
   stats['lost']+=1
   return
  delay=self.random.uniform(48,72)/1000
  seq+=1
  heapq.heappush(q,(now+delay,seq,data,sock,peer,self.order,now,self,stats))
def bind(i,j,channel):
 frontport=front+i*10+j
 s=socket.socket(socket.AF_INET,socket.SOCK_DGRAM)
 s.bind((ip,frontport));s.setblocking(False)
 a=Stream(channel+'.up',i*10+j*2)
 b=Stream(channel+'.down',i*10+j*2+1)
 def incoming(payload,peer,now):
  key=frontport,peer
  if key not in sessions:
   up=socket.socket(socket.AF_INET,socket.SOCK_DGRAM)
   up.bind((ip,0));up.connect((ip,back+j));up.setblocking(False)
   sel.register(up,selectors.EVENT_READ,lambda data,_,t:b.packet(data,s,peer,t))
   sessions[key]=up
   print('connected',channel,frontport,'to',back+j,flush=True)
  a.packet(payload,sessions[key],None,now)
 sel.register(s,selectors.EVENT_READ,incoming)
for i,r in enumerate('ABCD'):
 for j,k in enumerate(['name','master','game']):bind(i,j,r+'.'+k)
def dump():
 totals={}
 for k,c in streams.items():
  for phase,v in c.counts.items():
   totals.setdefault(phase,{})[k]=dict(v)
 tmp=d/'net.tmp'
 tmp.write_text(json.dumps(dict(seed=seed,ms=60,jitter=12,loss=.03,queue=len(q),cases=totals)))
 tmp.replace(d/'network.json')
print('ready',front,back,seed,flush=True)
nextCheck=nextReport=0
case='startup'
while running or q:
 now=time.monotonic()
 if now>=nextCheck and running:
  if (d/'stop').exists():running=False
  if (d/'phase').exists():
   phase=(d/'phase').read_text().strip()
   if phase and case!=phase:
    case=phase
    print('case',case,time.time_ns(),flush=True)
  nextCheck=now+.025
 if now>=nextReport:
  dump();nextReport=now+1
 while q and q[0][0]<=now:
  due,_,data,s,peer,idx,start,c,v=heapq.heappop(q)
  t=time.monotonic()
  if peer:s.sendto(data,peer)
  else:s.send(data)
  delay=round((t-start)*1000)
  v['ms'+str(delay)]+=1
  v['delivered']+=1
  if idx<c.last:v['reordered']+=1
  c.last=max(c.last,idx)
 timeout=max(0,min(.02,q[0][0]-time.monotonic())) if q else .02
 if not running:
  time.sleep(timeout)
  continue
 for key,_ in sel.select(timeout):
  try:data,peer=key.fileobj.recvfrom(65535)
  except (BlockingIOError,ConnectionRefusedError):continue
  key.data(data,peer,time.monotonic())
dump()
print('drained',len(q),flush=True)
