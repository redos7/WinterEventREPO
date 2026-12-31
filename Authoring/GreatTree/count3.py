# Third version: warm, with a body below (pleasant in the game, a little low end).
# The countdown in full resolution (the first ones had too little of it): 48 kHz, 24 bit, true stereo.
# Bells by modes (celesta bar + glass bowl, some sixty partials each, every one a beating pair with its own place and decay), a real strike, air up to 18 kHz,
# a room of three bands with early reflections, a sub one feels.
import numpy as np, wave, sys
R=48000; rng=np.random.default_rng(27); T=2*np.pi
def noise(n): return rng.standard_normal(n)
def band(x,lo,hi):
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/R); X*=1/(1+(lo/np.maximum(f,1))**6)*1/(1+(f/hi)**6); return np.fft.irfft(X,len(x))
def bell(f,sec=4.2,hard=.6,glass=.5,air=.5):
    n=int(sec*R); t=np.arange(n)/R; o=np.zeros((2,n)); modes=[]
    for k,r in enumerate((1,2.756,5.404,8.933,13.344,18.64,24.81)): modes.append((r,1/(1+k)**(1.9-.7*hard),1.5/(r**.62)))              # struck bar
    for k,r in enumerate((2.0,3.01,4.02,5.05,6.09,7.15)): modes.append((r,.20/(1+k)**1.1,1.25/(r**.45)))                                  # its resonator
    for k,r in enumerate((1.0,2.32,4.25,6.63,9.38,12.5,16.0,19.9)): modes.append((r*1.0021,glass*.42/(1+k)**.95,2.7/(r**.55)))              # the glass bowl
    for r in rng.uniform(9,30,22): modes.append((r,air*.020*rng.uniform(.4,1),rng.uniform(.05,.22)))                                       # splinters of light
    for r,g,d in modes:
        q=f*r
        if q>19000: continue
        for s in (-1,1):
            w=q*(1+s*rng.uniform(.0003,.0011)); p=rng.uniform(-1,1)*min(1,.25+r/9); l,m=np.cos((p+1)*np.pi/4),np.sin((p+1)*np.pi/4)
            y=.5*g*np.sin(T*w*t+rng.uniform(0,T))*np.exp(-t/(d*rng.uniform(.9,1.1))); o[0]+=y*l; o[1]+=y*m
    a=np.minimum(t/.0011,1); o*=a
    k=int(.05*R); h=np.stack([band(noise(k),2500,15000),band(noise(k),2500,15000)])*np.exp(-np.arange(k)/R/.0035)*(.10+.16*hard); w=band(noise(k),500,2200)*np.exp(-np.arange(k)/R/.007)*.10
    o[:,:k]+=h+w; o[:,-2000:]*=np.linspace(1,0,2000); return o
def tick(hi):                                   # a good clock: lever, plate, case
    n=int(.16*R); t=np.arange(n)/R; o=np.zeros((2,n))
    for f0,g,d in ((hi,.5,.006),(hi*1.51,.35,.004),(hi*2.63,.22,.0028),(hi*.37,.40,.014),(hi*.143,.30,.022)):
        for c in (0,1): o[c]+=g*np.sin(T*f0*(1+c*.004)*t+rng.uniform(0,T))*np.exp(-t/d)
    for c in (0,1): o[c]+=band(noise(n),3500,16000)*np.exp(-t/.0022)*.35+np.roll(band(noise(n),3500,14000)*np.exp(-t/.0016),int(.011*R))*.16
    return o*np.minimum(t/.0004,1)
def mono(x): return np.stack([x,x])
def warm(f,g=1,d=1.1):            # the body under a bell: felt on a long string, two octaves down; its second and third partial carry it on small speakers
    n=int(3.2*R); t=np.arange(n)/R; o=np.zeros((2,n))
    for k,a,q in ((1,1,d),(2,.42,d*.7),(3,.20,d*.5),(4,.07,d*.35)):
        for c in (0,1): o[c]+=a*np.sin(T*f*k*(1+(c-.5)*.0016)*t+k)*np.exp(-t/q)
    o*=np.minimum(t/.012,1); o[:,-2000:]*=np.linspace(1,0,2000); return o*g
def pulse(f=54,g=1): n=int(.9*R); t=np.arange(n)/R; x=np.sin(T*(f*t+4.5*np.exp(-t/.030)))*np.minimum(t/.004,1)*np.exp(-t/.20); return mono(np.tanh(1.6*x)/1.2*g)
def blow():
    n=int(6*R); t=np.arange(n)/R; x=np.sin(T*(36*t+20*np.exp(-t/.055)))*np.exp(-t/1.25); y=mono(np.tanh(1.9*x)*.85)
    for c in (0,1): y[c]+=band(noise(n),60,420)*np.exp(-t/.42)*1.5+band(noise(n),900,7000)*np.exp(-t/.12)*.35+band(noise(n),3000,16000)*np.minimum(t/.25,1)*np.exp(-t/1.1)*.10
    b=bell(73.42*2,6,.3,.9,.2); y[:,:b.shape[1]]+=b[:,:n]*.55; q=warm(73.42,1,2.2); y[:,:q.shape[1]]+=q*.62; return y*np.minimum(t/.003,1)
L=int(27*R); dry=np.zeros((2,L)); wet=np.zeros((2,L))
def put(x,at,g,pan=0,send=.30):
    i=int(at*R); x=x[:,:max(0,L-i)]; l,r=np.sqrt(2)*np.cos((pan+1)*np.pi/4),np.sqrt(2)*np.sin((pan+1)*np.pi/4)
    for c,k in ((0,l),(1,r)): dry[c,i:i+x.shape[1]]+=x[c]*g*k; wet[c,i:i+x.shape[1]]+=x[c]*g*k*send
D5,B4=587.33,493.88
for k in range(10):
    left=10-k; t0=.4+k; o=k%2
    put(tick(2350 if o else 1980),t0,.115,.22 if o else -.22,.35)
    if left>3: put(bell(B4 if o else D5,4.2,.32,.62,.26),t0,.140+.006*k,-.16 if o else .16); put(warm((B4 if o else D5)/4),t0,.046+.0025*k,0,.16); put(pulse(50),t0,.055,0,.03); put(bell((B4 if o else D5)*2,2.6,.3,.5,.6),t0+.004,.030,.3 if o else -.3,.6)
    else:
        f={3:739.99,2:880.0,1:1174.66}[left]; put(bell(f,5,.40,.78,.36),t0,.185+.026*(3-left),0,.40); put(warm({3:92.5,2:110.,1:146.83}[left],1,1.5),t0,.082+.016*(3-left),0,.16); put(bell(f/2,5,.3,.8,.2),t0,.10,0,.35); put(bell(f*1.4983,3,.3,.6,.8),t0+.006,.035,.35,.6)
    if left<=5: put(pulse(54),t0,.19+.045*(5-left),0,.05); put(pulse(48),t0+.31,.11+.03*(5-left),0,.05)
stop=.4+9+.96; up=.4+10+1.0
put(blow(),up,.60,0,.35)
S=[293.66,329.63,369.99,440,493.88,587.33,659.26,739.99,880,987.77,1174.66,1318.5,1479.98]; at=up+.95
for k,f in enumerate(S): put(bell(f,4.5,.38,.75,.42),at,.125+.003*k,(-1)**k*.5,.45); put(warm(f/4 if f/4>70 else f/2,1,.8),at,.034,(-1)**k*.2,.2); put(bell(f*2,2.5,.25,.5,.9),at+.012,.022,(-1)**(k+1)*.7,.7); at+=.62-.034*k
star=at+.38
for f,g in ((146.83,.11),(293.66,.10),(587.33,.13),(739.99,.105),(880,.105),(1174.66,.10),(1479.98,.055),(1760,.05),(2349.3,.03)): put(bell(f,7,.4,.95,.7),star+rng.random()*.022,g,rng.uniform(-.55,.55),.7)
put(pulse(44),star,.55,0,.1); put(warm(73.42,1,2.6),star,.20,0,.2); put(warm(110,1,2.4),star,.10,0,.2)
for k in range(90): put(bell(rng.choice([1174.66,1479.98,1760,2217.5,2349.3,2959.96,3520]),1.6,.35,.6,1.),star+.12+k*.052+rng.random()*.05,.017*np.exp(-k/42),rng.uniform(-1,1),.8)
# the room
n=int(3.6*R); t=np.arange(n)/R; out=dry.copy(); m=1<<int(np.ceil(np.log2(L+n)))
for c in (0,1):
    x=noise(n); ir=band(x,60,500)*np.exp(-t/.52)*1.1+band(x,500,4000)*np.exp(-t/.46)+band(x,4000,17000)*np.exp(-t/.27)*1.15; ir*=np.minimum(t/.030,1); ir=np.roll(ir,int(.024*R)); ir[:int(.024*R)]=0; ir/=np.sqrt((ir**2).sum())
    for d in np.sort(rng.uniform(.007,.070,14)): ir[int(d*R)]+=rng.choice([-1,1])*.16*np.exp(-d/.05)
    for s,g in ((c,.86),(1-c,.22)): out[c]+=np.fft.irfft(np.fft.rfft(wet[s],m)*np.fft.rfft(ir,m),m)[:L]*g
a,b,z=int(stop*R),int(up*R),int(.16*R); g=np.ones(L); g[a:a+z]=.5+.5*np.cos(np.linspace(0,np.pi,z)); g[a+z:b]=0; out*=g
out[:,-int(2*R):]*=np.linspace(1,0,int(2*R))**2
F=np.fft.rfftfreq(L,1/R); lift=lambda f0,db,w: 10**(db/20*np.exp(-(np.log2(np.maximum(F,1)/f0)/w)**2)); H=lift(105,1.0,1.0)*lift(3600,-2.2,.8)*lift(7500,-.8,.9)*1/(1+(22/np.maximum(F,1))**6)
out=np.stack([np.fft.irfft(np.fft.rfft(x)*H,L) for x in out]); out[:,a+z:b]=0; pk=np.abs(out).max(); out=np.tanh(out/pk*1.25)/np.tanh(1.25)*.84
i=np.clip(np.round(out.T*8388607+ (rng.random((L,2))-rng.random((L,2)))),-8388608,8388607).astype('<i4'); raw=i.reshape(-1,1).view(np.uint8).reshape(-1,4)[:,:3].tobytes()
w=wave.open('count-warm.wav','wb'); w.setnchannels(2); w.setsampwidth(3); w.setframerate(R); w.writeframes(raw); w.close()
def spec(x,name):
    X=np.abs(np.fft.rfft(x))**2; f=np.fft.rfftfreq(len(x),1/R); tot=X.sum(); print(name,' '.join('%d-%dk %.0f dB'%(lo,hi,10*np.log10(X[(f>=lo*1000)&(f<hi*1000)].sum()/tot+1e-12)) for lo,hi in ((0,1),(1,4),(4,8),(8,12),(12,16),(16,20))))
spec(out.mean(0),'new'); print('width %.2f'%(np.sqrt(((out[0]-out[1])**2).mean()/((out[0]+out[1])**2).mean())),'star %.1f s'%star)
