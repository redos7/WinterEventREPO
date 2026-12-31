# The small show every ten minutes: the tune of the finale by harp, celesta and strings, 40 s, soft. Made out of finale.py.
# After the last stroke (the count stays, what comes after it is made anew): our own short piece for orchestra and glass, D major, 38 s.
# 0 blow and ring of light | 1.0-8.9 three comets, thirteen tiers, faster and higher | 8.95 half a breath | 9.4 the star: the theme, ten bars at 100 | 33.4 last chord, snow of glass
# Instruments: MuseScore_General (MIT) by fluidsynth, each family by itself; glass, blow, sub and room by count3.py's functions.
import numpy as np, struct, subprocess, wave, os, sys
src=open('count3.py').read().split("L=int(27*R)")[0]; exec(src)
LV=[4.2,2.0,2.6,.4,1.2]
SF=os.environ.get('MUSESCORE_GENERAL','MuseScore_General.sf3'); TOT=42.0; L=int(TOT*R); hum=np.random.default_rng(5)
def vlq(n):
    b=[n&127]; n>>=7
    while n: b.append((n&127)|128); n>>=7
    return bytes(reversed(b))
class Part:
    def __init__(s,prog,drum=False,bank=0): s.ev=[]; s.prog=prog; s.ch=9 if drum else 0
    def note(s,t,m,d,v,loose=.007):
        t=max(0,t+hum.uniform(-loose,loose)); v=int(np.clip(v+hum.uniform(-4,4),1,127)); s.ev.append((t,1,bytes([0x90|s.ch,m,v]))); s.ev.append((t+d,0,bytes([0x80|s.ch,m,0])))
    def cc(s,t,n,v): s.ev.append((max(0,t),0,bytes([0xB0|s.ch,n,int(np.clip(v,0,127))])))
    def swell(s,t0,t1,a,b,p=1.4):
        for k in range(int((t1-t0)/.04)+1): u=min(1,k*.04/(t1-t0)); s.cc(t0+k*.04,11,a+(b-a)*u**p)
    def render(s,name):
        e=sorted(s.ev,key=lambda x:(x[0],x[1])); d=b'\x00'+bytes([0xC0|s.ch,s.prog])+b'\x00\xFF\x51\x03'+struct.pack('>I',1000000)[1:]; last=0
        for t,_,m in e: k=int(round(t*960)); d+=vlq(k-last)+m; last=k
        d+=vlq(960)+b'\xFF\x2F\x00'; f=f'show-{name}.mid'; open(f,'wb').write(b'MThd'+struct.pack('>IHHH',6,0,1,960)+b'MTrk'+struct.pack('>I',len(d))+d)
        subprocess.run(['fluidsynth','-ni','-q','-g','0.6','-R','0','-C','0','-r',str(R),'-O','s24','-T','wav','-F',f'show-{name}.wav',SF,f],check=True,capture_output=True)
        x=np.frombuffer(subprocess.run(['ffmpeg','-loglevel','error','-i',f'show-{name}.wav','-ac','2','-f','f32le','-'],capture_output=True).stdout,'<f4').reshape(-1,2).T; o=np.zeros((2,L)); n=min(L,x.shape[1]); o[:,:n]=x[:,:n]; os.remove(f); os.remove(f'show-{name}.wav'); return o
D2,A2,D3=38,45,50; STAR=3.4; MUSIC=6.0; B=.47; BAR=4*B; END=MUSIC+12*BAR; TIERAT=[.3+8.5*((2.55+12.5*(k/12)*(1.10-.10*k/12)-1)/15.6)**(1/1.12) for k in range(13)]
trem=Part(44); strs=Part(48); vln=Part(48); low=Part(43); cel=Part(42); horn=Part(60); trp=Part(56); brs=Part(61); timp=Part(47); tub=Part(14); glo=Part(9); cst=Part(8); harp=Part(46); kit=Part(48,True)
for k,m in enumerate((62,69,74,78,81,86,90)): cst.note(.35+.42*k,m,1.8,44+3*k,.01); glo.note(.35+.42*k+.01,m+12 if m<85 else m,1.6,26+2*k,.01); harp.note(.35+.42*k,m-12,1.6,44+3*k,.01)
# --- the star: a held chord and a call of horns and trumpets that leads into the tune
for p in (strs,vln,brs,horn,trp,low,cel): p.cc(STAR-.05,11,118)
for m in (57,62,66,69,74): strs.note(STAR,m,2.0,108)
for m in (81,86): vln.note(STAR,m,1.95,104)
for m in (54,57,62): brs.note(STAR,m,1.9,104)
for m in (38,50): low.note(STAR,m,2.0,112); cel.note(STAR,m+12,2.0,100)
timp.note(STAR,38,2,118,.002); tub.note(STAR,74,4,110,.002); tub.note(STAR,62,4,96,.002); kit.note(STAR,49,4,116,.002); kit.note(STAR,36,1,112,.002)
q=(MUSIC-STAR)/4.36
for k,m,d in ((1.36,69,.5),(1.86,74,.5),(2.36,78,1),(3.36,81,.9)): horn.note(STAR+k*q,m-12,d*q*.95,112); trp.note(STAR+k*q,m,d*q*.95,98); cst.note(STAR+k*q,m+12,.8,80)
for k in range(8): timp.note(MUSIC-.47+k*.0585,A2,.2,50+7*k,.002)
# --- the tune: sixteen bars of 1.88 s, four pictures of four bars
S=lambda bar,beat: MUSIC+((bar-1)*4+(beat-1))*B
chords={1:(38,(57,62,66,69)),2:(37,(57,61,64,69)),3:(35,(54,59,62,66)),4:(43,(55,59,62,67)),5:(42,(57,62,66,69)),6:(43,(59,62,67,71)),7:(40,(55,59,62,64)),8:(45,(57,61,64,69)),
9:(43,(59,62,67,71)),10:(42,(57,62,66,69)),11:(40,(55,59,62,67)),12:(45,(57,62,64,69)),13:(38,(57,62,66,69)),14:(35,(55,59,62,67)),15:(34,(53,58,62,65)),16:(36,(55,60,64,67)),17:(38,(57,62,66,69))}
theme=[(1,1,69,1),(1,2,74,1.5),(1,3.5,76,.5),(1,4,78,1),(2,1,76,2),(2,3,73,1),(2,4,69,1),(3,1,71,1),(3,2,74,1.5),(3,3.5,76,.5),(3,4,78,1),(4,1,79,2),(4,3,78,1),(4,4,76,1),
(5,1,78,1),(5,2,81,2),(5,4,79,.5),(5,4.5,78,.5),(6,1,83,2),(6,3,81,1),(6,4,79,1),(7,1,79,1.5),(7,2.5,78,.5),(7,3,76,1),(7,4,71,1),(8,1,73,1),(8,2,76,1),(8,3,81,2),
(9,1,83,3),(9,4,81,1),(10,1,81,2),(10,3,78,2),(11,1,79,3),(11,4,78,1),(12,1,76,2),(12,3,76,1),(12,4,81,1),
(13,1,81,1),(13,2,86,1.5),(13,3.5,88,.5),(13,4,90,1),(14,1,86,2),(14,3,83,1),(14,4,79,1),(15,1,82,1),(15,2,86,1.5),(15,3.5,89,1.5),(16,1,88,2),(16,3,91,1),(16,4,88,1),(17,1,90,9.4)]
theme=[x for x in theme if x[0]<13]+[(13,1,86,9.4)]; chords={k:v for k,v in chords.items() if k<13}; chords[13]=(38,(57,62,66,69))
part=lambda bar: (bar-1)//4
for bar,beat,m,d in theme:
    p=part(bar); a=S(bar,beat); L_=d*B*1.03; hi=m if p<3 else m
    if p==0: vln.note(a,m,L_,92); horn.note(a,m-12,L_*.96,78); cst.note(a,m+12 if m<85 else m,.9,72)
    elif p==1: vln.note(a,m,L_,96); vln.note(a,m-12,L_,82); horn.note(a,m-12,L_*.96,104); trp.note(a,m-12,L_*.92,70); glo.note(a,m+12 if m<85 else m,.9,58)
    elif p==2: vln.note(a,m,L_,104); vln.note(a,min(96,m+12),L_,84); strs.note(a,m-12,L_,92); horn.note(a,m-12,L_*.96,92)
    elif bar<13: vln.note(a,m,L_,116); vln.note(a,m-12,L_,108); horn.note(a,m-24 if m>88 else m-12,L_*.96,114); trp.note(a,m-12,L_*.94,100); brs.note(a,m-24,L_*.94,96); glo.note(a,min(m+12,96) if m<85 else m,.9,72)
for bar,(r,ch) in chords.items():
    a=S(bar,1); p=min(3,part(bar)); last=bar==13; d=4*B*1.02 if not last else 4.4; v=(74,84,90,102)[p]
    for m in ch: strs.note(a,m,d,v)
    for m in (r,r+12): low.note(a,m if m>28 else m+12,d*.98,(84,96,96,112)[p])
    if not last:                                                             # what drives it: quavers of the celli, in the second and fourth picture with their octave
        for k in range(8): pz=r+12 if k%4 in (0,3) else ch[k%3]; cel.note(a+k*B/2,pz,B*.40,(78,92,74,104)[p]+(10 if k%4==0 else 0)-(6 if k%2 else 0),.004)
        if p in (1,3):
            for k in (0,3,4,6): 
                for m in ch[:3]: brs.note(a+k*B/2,m,B*.42,(66,0,0,84)[0 if p==1 else 3]+(8 if k==0 else 0),.004)
    tr={38:38,37:45,35:47,43:43,42:42,40:40,45:45,34:46,36:48}[r]
    for k,vv in ((0,100),) if p==0 else ((0,104),(4,84)) if p in (1,2) else ((0,116),(3,84),(4,98),(6,88)):
        if not last: timp.note(a+k*B/2,tr,.9,vv,.003)
    if bar in (4,8,12,16):
        for k in range(16): timp.note(S(bar,3)+k*B/8,A2 if bar!=16 else 48,.2,42+4.6*k,.003)
    if bar%2 or p==3: tub.note(a,{38:74,37:73,35:71,43:74,42:74,40:71,45:73,34:70,36:72}[r],3.5,(78,86,88,104)[p],.002)
    if p==2:                                                                 # the waterfall: celesta, glockenspiel and harp fall through three octaves, bar by bar
        fall=sorted({m+12*o for m in ch for o in (0,1,2)},reverse=True)[:12]
        for k in range(16): m=fall[k%len(fall)]; cst.note(a+k*B/4,min(96,m+(12 if m<84 else 0)),.7,78-1.6*(k%12),.003); harp.note(a+k*B/4+.01,m,.9,82-1.5*(k%12),.003); (glo.note(a+k*B/4,min(m+12,100),.6,48-(k%12),.003) if k%2==0 else None)
    elif not last:
        run=[m+24 for m in ch]+[ch[1]+36]
        for k in range(8): m=run[(k*2+bar)%5]; cst.note(a+k*B/2,m-12,.7,(58,64,0,76)[p],.004); harp.note(a+k*B/2,m-24,.7,(60,58,0,66)[p],.004); (glo.note(a+k*B/2,m,.6,(46,50,0,62)[p],.004) if k%2==0 else None)
    if bar in (9,13,17): kit.note(a,49,4,{9:92,13:108,17:122}[bar],.002)
    if bar in (5,15): kit.note(a,57,4,84,.002)
    if p==3 or bar in (5,9): kit.note(a,36,1,{17:122}.get(bar,102),.002)
DM=[n for n in range(48,108) if n%12 in (2,4,6,7,9,11,1)]; CL=[n for n in range(48,108) if n%12 in (0,2,4,6,7,9,11)]     # D major; over C its own scale with F sharp
for a,lo,sc in ((S(4,3.4),62,DM),(S(8,3.2),59,DM),(S(12,3.2),62,DM)):
    i0=min(range(len(sc)),key=lambda q:abs(sc[q]-lo))
    for k in range(17): harp.note(a+k*.040,sc[i0+k],1.1,70+k,.002)
for m in (54,57,62): brs.note(END,m,4.2,112)
for m in (69,74,78): trp.note(END,m,3.9,108)
for m in (57,62,66): horn.note(END,m,4.2,116)
for m in (78,86): vln.note(END,m,4.4,112)
for m in (50,57): cel.note(END,m,4.4,108)
timp.note(END,38,2,124,.002); tub.note(END,62,4,104,.002)
for k in range(int(3.0/.06)): timp.note(END+.5+k*.06,38,.2,70*(1-k*.06/3.0)+12,.004)
for p,x in ((strs,(96,104,112,122)),(vln,(100,106,116,124)),(brs,(100,100,100,120)),(horn,(100,116,108,124)),(trp,(90,96,96,120)),(low,(100,110,112,122)),(cel,(108,114,104,122))):
    p.swell(STAR-.05,STAR,84,84); p.swell(S(1,1)-.05,S(1,1),86,86); p.swell(S(5,1)-.05,S(5,1),94,94); p.swell(S(9,1)-.05,S(9,1),102,102); p.swell(END-.05,END,104,104); p.swell(END+1.0,END+4.4,104,12,.8)
for k,m in enumerate([98,93,90,86,93,90,86,81,90,86,81,78,86,81,78,74,81,74]): cst.note(END+.9+k*.23,m-12 if m>96 else m,1.6,50-1.4*k,.01); glo.note(END+.9+k*.23,min(m,96),1.4,30-1*k,.01)
tub.note(END+5.0,62,4,52)
stems=dict(trem=(trem,.95,0,.30),strs=(strs,1.0,-.08,.34),vln=(vln,1.05,-.22,.34),low=(low,1.05,.18,.16),cel=(cel,.85,.22,.22),horn=(horn,1.00,-.18,.42),trp=(trp,.40,.20,.36),brs=(brs,.52,.10,.34),timp=(timp,.95,.05,.26),tub=(tub,.62,.28,.45),glo=(glo,.44,-.30,.42),cst=(cst,.74,.26,.40),harp=(harp,.75,-.34,.36),kit=(kit,.80,0,.32))
for n_,k_ in dict(brs=0,trp=0,kit=0,timp=.16,tub=.40,horn=.30,low=.62,cel=.60,cst=1.25,harp=1.35,glo=.9).items(): p_,g_,a_,b_=stems[n_]; stems[n_]=(p_,g_*k_,a_,min(.6,b_*1.2))
dry=np.zeros((2,L)); wet=np.zeros((2,L))
def lay(x,g,pan,send):
    l,r=np.sqrt(2)*np.cos((pan+1)*np.pi/4),np.sqrt(2)*np.sin((pan+1)*np.pi/4)
    for c,k in ((0,l),(1,r)): dry[c]+=x[c]*g*k; wet[c]+=x[c]*g*k*send
for n,(p,g,pan,send) in stems.items():
    x=p.render(n); pk=np.abs(x).max(); print(f'{n} peak {20*np.log10(pk+1e-9):.0f}',end='  '); lay(x,g*3.0,pan,send)
gl=np.zeros((2,L)); gw=np.zeros((2,L))
def put(x,at,g,pan=0,send=.3):
    i=int(at*R); x=x[:,:max(0,L-i)]; l,r=np.sqrt(2)*np.cos((pan+1)*np.pi/4),np.sqrt(2)*np.sin((pan+1)*np.pi/4)
    for c,k in ((0,l),(1,r)): gl[c,i:i+x.shape[1]]+=x[c]*g*k; gw[c,i:i+x.shape[1]]+=x[c]*g*k*send
for f,g in ((587.33,.10),(880,.08),(1174.66,.08),(1760,.045)): put(bell(f,7,.4,.95,.5),STAR,g,rng.uniform(-.5,.5),.6)
for k in range(80): put(bell(rng.choice([1174.66,1479.98,1760,2217.5,2349.3,2959.96,3520]),1.5,.3,.6,.8),STAR+.1+k*.05+rng.random()*.04,.016*np.exp(-k/40),rng.uniform(-1,1),.7)
for a,g in ((STAR,.16),(END,.22)): put(pulse(48),a,g,0,.05)
def room(x,T60,pre=.026,g=.9):
    n=int(T60*1.5*R); t=np.arange(n)/R; m=1<<int(np.ceil(np.log2(L+n))); o=np.zeros((2,L)); k=T60/6.9
    for c in (0,1):
        z=noise(n); ir=band(z,70,500)*np.exp(-t/k/1.05)+band(z,500,4000)*np.exp(-t/k)+band(z,4000,15000)*np.exp(-t/k*1.9); ir*=np.minimum(t/.035,1); ir=np.roll(ir,int(pre*R)); ir[:int(pre*R)]=0; ir/=np.sqrt((ir**2).sum())
        for d in np.sort(rng.uniform(.009,.085,16)): ir[int(d*R)]+=rng.choice([-1,1])*.13*np.exp(-d/.06)
        for s,q in ((c,.85),(1-c,.25)): o[c]+=np.fft.irfft(np.fft.rfft(x[s],m)*np.fft.rfft(ir,m),m)[:L]*q*g
    return o
orch=dry+room(wet,2.3); glass=gl+room(gw,2.6)
print(); ref=np.sqrt((orch[:,int(STAR*R):int(END*R)]**2).mean()); rg=np.sqrt((glass[:,int(STAR*R):int((STAR+4)*R)]**2).mean()); mix=orch*(.155/ref)+glass*.95
F=np.fft.rfftfreq(L,1/R); lift=lambda f0,db,w: 10**(db/20*np.exp(-(np.log2(np.maximum(F,1)/f0)/w)**2)); H=lift(85,1.2,1.0)*lift(330,-1.6,.7)*lift(3300,-1.4,.7)*lift(9500,1.6,1.0)/(1+(24/np.maximum(F,1))**6); mix=np.stack([np.fft.irfft(np.fft.rfft(x)*H,L) for x in mix])
# the line of loudness: blow softer than the star, the star the first summit, bar 8 the second, the last chord the highest
T=np.arange(L)/R; g=np.interp(T,[0,STAR,MUSIC,S(5,1),S(9,1),END,TOT],[2,0,0,.3,.6,1.2,1.2]); mix*=10**(g/20)
Hs=10**(4.5/20/(1+(5200/np.maximum(F,1))**4)); mix=np.stack([np.fft.irfft(np.fft.rfft(x)*Hs,L) for x in mix])
out=mix[:,:int(40*R)]
env=np.sqrt(np.convolve((out**2).mean(0),np.ones(4800)/4800,'same')); thr=.23; gain=np.where(env>thr,(env/thr)**-.42,1); gain=np.convolve(gain,np.ones(2400)/2400,'same'); out*=gain; out[:,-int(3*R):]*=np.linspace(1,0,int(3*R))**1.5
pk=np.abs(out).max(); print('peak before',round(float(pk),2)); out=np.tanh(out*1.05/max(.9,pk)*1.15)/np.tanh(1.15)*.40
w=wave.open('show.wav','wb'); w.setnchannels(2); w.setsampwidth(3); w.setframerate(R); q=np.clip(np.round(out.T*8388607),-8388608,8388607).astype('<i4'); w.writeframes(q.reshape(-1,1).view(np.uint8).reshape(-1,4)[:,:3].tobytes()); w.close()
m=out.mean(0); n=R//2; print(' '.join('%.0f'%(20*np.log10(np.sqrt((m[i:i+n]**2).mean())+1e-5)) for i in range(0,len(m)-n,n)))
