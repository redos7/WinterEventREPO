"""The count, the finale and the small show of the great tree in full resolution: 48 kHz, true stereo, 16 bit with dither (NumPy).

    python3 Authoring/GreatTree/finale_sounds.py [NAME...] [count-finale.wav]      -> Mod/GreatTree/tree_*.wav (the mod reads them itself: its own loader knows one ear only)

Bells by modes (celesta bar and glass bowl, some sixty partials each, every one a beating pair with its own place and decay), a real strike, air up to
18 kHz, a room of three bands with early reflections, a sub one feels: and under each bell a warm body: the functions of the count (count3.py). No voice, no word, no recording,
no known tune. All in D. GreatTree.cginc and GreatTreeFinale.cs hold the same times."""
import re, sys, wave, zlib
from functools import lru_cache
from pathlib import Path
import numpy as np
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

bell_=bell
@lru_cache(None)
def bell(f,sec=4.2,hard=.6,glass=.5,air=.5,n=0):       # (the same bell twice is struck twice, a third time it is the first again)
    return bell_(f,sec,hard,glass,air)
turns={}
def ring(f,sec=4.2,hard=.6,glass=.5,air=.5): k=(round(f,2),sec,hard,glass,air); turns[k]=turns.get(k,-1)+1; return bell(round(f,2),sec,hard,glass,air,turns[k]%2)
BLOW,RISE,TOP,STAR,MUSIC,BEAT=1.0,1.3,9.8,10.35,12.4,.47; LAST=MUSIC+64*BEAT
D=lambda n:293.665*2**(n/12)                          # n half tones over the D of the middle
class Piece:
    def __init__(s,sec): s.L=int(sec*R); s.dry,s.wet=np.zeros((2,s.L)),np.zeros((2,s.L))
    def put(s,x,at,g,pan=0,send=.30):
        i=int(at*R); x=x[:,:max(0,s.L-i)]; l,r=np.sqrt(2)*np.cos((pan+1)*np.pi/4),np.sqrt(2)*np.sin((pan+1)*np.pi/4)
        for c,k in ((0,l),(1,r)): s.dry[c,i:i+x.shape[1]]+=x[c]*g*k; s.wet[c,i:i+x.shape[1]]+=x[c]*g*k*send
    def gain(s,at,g): e=np.interp(np.arange(s.L)/R,at,g); s.dry*=e; s.wet*=e
    def out(s,loud,sec=3.6):
        """With the room; its loudest quarter seconds lie at `loud` dB, peaks rounded, never cut."""
        n=int(sec*R); t=np.arange(n)/R; out=s.dry.copy(); m=1<<int(np.ceil(np.log2(s.L+n)))
        for c in (0,1):
            x=noise(n); ir=band(x,60,500)*np.exp(-t/.52)*1.1+band(x,500,4000)*np.exp(-t/.46)+band(x,4000,17000)*np.exp(-t/.27)*1.15; ir*=np.minimum(t/.030,1); ir=np.roll(ir,int(.024*R)); ir[:int(.024*R)]=0; ir/=np.sqrt((ir**2).sum())
            for d in np.sort(rng.uniform(.007,.070,14)): ir[int(d*R)]+=rng.choice([-1,1])*.16*np.exp(-d/.05)
            for a,g in ((c,.86),(1-c,.22)): out[c]+=np.fft.irfft(np.fft.rfft(s.wet[a],m)*np.fft.rfft(ir,m),m)[:s.L]*g
        F=np.fft.rfftfreq(s.L,1/R); lift=lambda f0,db,w: 10**(db/20*np.exp(-(np.log2(np.maximum(F,1)/f0)/w)**2)); H=lift(105,1.0,1.0)*lift(3600,-2.4,.8)*lift(7500,-.8,.9)/(1+(22/np.maximum(F,1))**6); out=np.stack([np.fft.irfft(np.fft.rfft(x)*H,s.L) for x in out])
        k=R//4; w=np.sort((out[:,:s.L//k*k].reshape(2,-1,k)**2).mean((0,2)))[-max(2,s.L//k//24):].mean(); out*=10**((loud-10*np.log10(w))/20); return np.where(np.abs(out)>.7,np.sign(out)*(.7+.28*np.tanh((np.abs(out)-.7)/.28)),out)
MADE={}
def sound(f): MADE[f.__name__]=f; return f

@sound
def tree_hush():
    """The wind of the yard runs out, one long low breath is drawn in, a few bells sink."""
    p=Piece(6); n=p.L; t=np.arange(n)/R; u=t/6; w=np.stack([band(noise(n),200,2600),band(noise(n),200,2600)])*(1-u)**1.5*(1+.35*np.sin(T*.7*t)); p.put(w/np.abs(w).max(),0,.20)
    b=np.stack([band(noise(n),50,480),band(noise(n),50,480)])*np.sin(np.pi*np.clip((t-1.6)/4.3,0,1))**2.2; p.put(b/np.abs(b).max(),0,.34)
    for k,m in enumerate((24,19,16,14,12,9,7,4,2,0)): p.put(ring(D(m),3.5,.3,.8,.6)*(1-k/14),.15+.34*k,.085,(-1)**k*.5,.7)
    y=p.out(-24); y[:,-int(.4*R):]*=np.linspace(1,0,int(.4*R)); return y
@sound
def tree_lever():
    """The great lever, to be looped while hands are on it: soft oak that gives, a warm rope over a wheel, one low wooden notch a second. Nothing dry."""
    n=int(4.6*R); t=np.arange(n)/R; o=np.zeros((2,n))
    for c in (0,1): g=np.cumsum(74+7*np.sin(T*.43*t+c)+4*np.sin(T*1.1*t))/R; o[c]=band(np.tanh(2.2*np.sin(T*g)*(.5+.5*np.sin(T*.5*t+.6*c)**2)),60,420)*.30+band(noise(n),120,700)*(.5+.5*np.sin(T*.5*t+c)**2)*.10
    for k in range(5):
        i=int((.5+k)*R)-int(.02*R); m=min(int(.5*R),n-i)
        if m>0: q=np.arange(m)/R; o[:,i:i+m]+=np.stack([np.sin(T*118*q)*.55+np.sin(T*231*q)*.22]*2)*np.minimum(q/.012,1)*np.exp(-q/.09)
    k=int(.6*R); y=o[:,:n-k].copy(); w=np.linspace(0,np.pi/2,k); y[:,:k]=o[:,:k]*np.sin(w)+o[:,n-k:]*np.cos(w); return y/np.abs(y).max()*.32
# ---- the count and the finale are a piece of our own for orchestra and glass (finale_music.py renders it with MuseScore_General into count-finale.wav:
# no voice). Its second 10.4 is the finale's nought: here it is cut there and the far fire is laid under it.
PIECE=Path(sys.argv.pop()) if len(sys.argv)>1 and sys.argv[-1].endswith(".wav") else None
@lru_cache(None)
def piece(path=None):
    w=wave.open(path or str(PIECE)); assert (w.getframerate(),w.getnchannels(),w.getsampwidth())==(R,2,3); b=np.frombuffer(w.readframes(w.getnframes()),np.uint8).reshape(-1,2,3).astype(np.int32); x=(b[...,0]|b[...,1]<<8|b[...,2]<<16); return (np.where(x>=1<<23,x-(1<<24),x)/8388608.).T
@sound
def tree_count(): return piece()[:,int(.4*R):int(10.4*R)].copy()
BOOMS=((13.34,0.62),(13.34,0.62),(15.22,0.7),(15.22,0.7),(16.16,0.66),(16.16,0.66),(17.335,0.66),(17.335,0.66),(18.04,0.82),(18.04,0.82),(19.92,0.88),(19.92,0.88),(20.86,0.66),(20.86,0.66),(22.27,0.58),(22.27,0.58),(22.975,0.88),(22.975,0.88),(24.15,0.86),(24.15,0.86),(25.09,0.62),(25.09,0.62),(25.795,0.92),(25.795,0.92),(26.5,0.62),(26.5,0.62),(27.44,1.05),(27.44,1.05),(28.85,0.55),(28.85,0.55),(30.26,0.5),(30.26,0.5),(31.2,1),(31.2,1),(32.14,0.85),(33.08,0.72),(33.08,0.72),(34.96,0.95),(34.96,0.95),(35.665,0.9),(35.665,0.9),(36.37,0.7),(36.37,0.7),(36.84,1),(36.84,1),(37.31,0.92),(37.31,0.92),(37.78,0.74),(37.78,0.74),(38.25,0.8),(38.25,0.8),(38.72,1),(38.72,1),(39.19,0.95),(39.19,0.95),(39.542,0.74),(39.542,0.74),(39.895,0.92),(39.895,0.92),(40.248,0.8),(40.248,0.8),(40.6,1),(40.6,1),(40.953,0.98),(40.953,0.98),(41.305,0.86),(41.305,0.86),(41.657,0.92),(41.657,0.92),(42.48,1.55),(42.51,1.02),(42.51,1.02),(42.58,1.08),(42.58,1.08),(42.65,1),(42.65,1),(43.78,0.95),(43.78,0.95),(44.13,0.85),(44.13,0.85))
# Paper streamers (GreatTreeStreamers.volleys): a soft pop with a body, no crack; then a breath of paper while they fall, dark and without any grain.
def pops(y,at):
    p=Piece(y.shape[1]/R)
    for sec,size in at:
        m=int(.5*R); t=np.arange(m)/R; p.put(np.stack([band(noise(m),70,190),band(noise(m),70,190)])*np.exp(-t/.075)*np.minimum(t/.004,1)*2.2+np.stack([band(noise(m),220,1300),band(noise(m),220,1300)])*np.exp(-t/.035)*np.minimum(t/.004,1)*.8,sec,.5*size,-.35,.25); p.put(np.stack([band(noise(m),70,190),band(noise(m),70,190)])*np.exp(-t/.075)*np.minimum(t/.004,1)*2.2+np.stack([band(noise(m),220,1300),band(noise(m),220,1300)])*np.exp(-t/.035)*np.minimum(t/.004,1)*.8,sec+.03,.5*size,.35,.25)
        m=int(7*R); t=np.arange(m)/R; p.put(np.stack([band(noise(m),900,3200),band(noise(m),900,3200)])*np.minimum(t/1.2,1)*np.exp(-t/2.4)*(.75+.25*np.sin(t*2.3)),sec+.5,.012*size,0,.1)
    q=p.out(-35); n=min(y.shape[1],q.shape[1]); y[:,:n]+=q[:,:n]; return y
# The fire over the houses is HEARD (RED, 31 Dec: «не слышно салюта»): every shell of TreeSky.score with the guests' fireworks' own voices (Audio/salute_*): the tube
# and its hiss, the report that opens it, crackle and falling gold after the large ones; the pair left and right never quite together. The piece steps back for a moment under each.
ROOT=Path(__file__).resolve().parents[2]
@lru_cache(None)
def voice(name):
    w=wave.open(str(ROOT/"Audio"/f"salute_{name}.wav")); assert w.getnchannels()==1 and w.getsampwidth()==2; x=np.frombuffer(w.readframes(w.getnframes()),"<i2")/32768.; r=w.getframerate()
    if name in ("boom","pop","volley"): X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/r); X*=10**(-9/20/(1+(f/170)**4))/(1+(48/np.maximum(f,1))**6); x=np.fft.irfft(X,len(x))      # (the bass drum has that room already; a shell is heard by its crack and its roll)
    return x/np.abs(x).max(),r
def report(own,sharp=1.,roll=1.):                  # what one hears of a shell forty metres up: the crack, its body, and the roll that runs off over the roofs
    m=int(2.4*R); t=np.arange(m)/R; o=np.zeros((2,m)); c0,b0=own.standard_normal(m),own.standard_normal(m)
    for c in (0,1):
        w=own.standard_normal(m); o[c]=band(c0+.35*w,900,7500)*np.exp(-t/.026)*1.5*sharp+band(b0+.35*w,260,1500)*np.exp(-t/.085)*2.1+band(w,150,900)*np.minimum(t/.05,1)*np.exp(-t/.55)*(.75+.25*np.sin(T*(6+2*own.random())*t+own.uniform(0,T)))*.62*roll
    o*=np.minimum(t/.0008,1); return o/np.abs(o).max()
def said(name,pitch,sec=9.,soft=.25):
    x,r=voice(name); m=int(min(len(x)/r/pitch,sec)*R); y=np.interp(np.arange(m)*r*pitch/R,np.arange(len(x)),x); k=min(m,int(soft*R)); y[m-k:]*=np.linspace(1,0,k); return y
def score():
    text=(ROOT/"Mod/GreatTreeFinale.cs").read_text(); text=text[text.index("[] score ="):]; text=text[:text.index("};")]; found=re.findall(r'\(([\d.]+)f, "(\w+)", (-?[\d.]+)f, ([\d.]+)f, ([\d.]+)f, "\w+", "\w+", ([\d.]+)f',text); assert len(found)>90; return [(float(a),k,float(x),float(up),float(far),float(size)) for a,k,x,up,far,size in found]
# One voice for every kind of shell, one ear, at its loudest second: the mod plays each from where that shell opens (GreatTreeFinale.cs TreeSkySound; RED: the rule for any firework).
# STRONG is how loud each is against the others; the C# has the same numbers.
STRONG=dict(ball=1.02,flower=1.10,double=1.18,willow=1.25,crown=1.45,fan=.40,lift=.18)
def shell(kind):
    own=np.random.default_rng(zlib.crc32(("sky "+kind).encode())); n=int({"ball":2.0,"flower":2.6,"double":3.0,"willow":4.4,"crown":7.0,"fan":1.0,"lift":1.4}[kind]*R); y=np.zeros(n)
    def put(x,at,g): i=int(at*R); x=x[:n-i]; y[i:i+len(x)]+=x*g
    if kind=="lift": put(said("lift",1.1,1.4),0,1)
    elif kind=="fan": put(said("thump",1.05),0,.34); put(said("puff",1.),.02,.12)
    else:
        put(report(own,{"ball":1.1,"double":1.05,"flower":1}.get(kind,.8),{"ball":.6,"crown":1.8}.get(kind,1.1))[0],0,.92)
        if kind=="ball": put(said("pop",1.02),0,.60)
        elif kind=="flower": put(said("boom",1.06),0,.52); put(said("pop",.92),0,.34)
        elif kind=="double": put(said("boom",.98),0,.56); put(said("pop",1.1),.03,.40); put(said("crackle",1.),.62,.26)
        elif kind=="crown": put(said("boom",.80),0,.95); put(said("volley",.95),.02,.55); put(said("glitter",.95),.9,.34); put(said("glitter",1.03),1.5,.30)
        else: put(said("boom",.90),0,.55); put(said("glitter",1.),.7,.24)
    # The wood answers, softly; then it has gone.
    ir=int(1.8*R); t=np.arange(ir)/R; h=band(own.standard_normal(ir),90,2600)*np.exp(-t/.42)*np.minimum(t/.05,1); h/=np.sqrt((h**2).sum()); h=np.roll(h,int(.09*R)); h[:int(.09*R)]=0; m=1<<int(np.ceil(np.log2(n+ir)))
    if kind not in ("fan","lift"): y=y+.24*np.fft.irfft(np.fft.rfft(y,m)*np.fft.rfft(h,m),m)[:n]
    k=int((.12 if kind=="fan" else .35 if kind=="lift" else .7)*R); y[-k:]*=np.cos(np.linspace(0,np.pi/2,k))**2; return y/np.abs(y).max()
def when(at,x,up,far): return at+np.hypot(np.hypot(x,far+14),up)/335
def salute(y):                                   # what is left in the piece: it steps back under every shell
    n=y.shape[1]; duck=np.zeros(n)
    def under(at,deep,back):
        i=int(at*R); m=min(int(1.2*R),n-i); t=np.arange(m)/R; duck[i:i+m]=np.maximum(duck[i:i+m],deep*np.minimum(t/.006,1)*np.exp(-t/back))
    for at,kind,x,up,far,size in score(): under(when(at,x,up,far)-.03,*{"fan":(.12,.10),"ball":(.28,.16),"flower":(.34,.20),"double":(.38,.22),"crown":(.5,.5)}.get(kind,(.36,.24)))
    y=y*(1-duck)*np.interp(np.arange(n)/R,(12.9,13.4,44.5,46),(1,MUSIC_UNDER,MUSIC_UNDER,1)); return np.where(np.abs(y)>.8,np.sign(y)*(.8+.17*np.tanh((np.abs(y)-.8)/.17)),y)
MUSIC_UNDER=.70
@sound
def tree_finale():
    y=piece()[:,int(10.4*R):].copy(); n=y.shape[1]
    # The shells over the houses open on the beat (TreeSky.score: seconds, size). Here only their weight in the drum; what one hears of them comes from the sky itself.
    p=Piece(n/R)
    for k,(at,size) in enumerate(BOOMS):
        m=int(1.9*R); t=np.arange(m)/R; p.put(np.stack([band(noise(m),28,150),band(noise(m),28,150)])*np.exp(-t/.34)*np.minimum(t/.012,1)*2.0+np.stack([band(noise(m),150,700),band(noise(m),150,700)])*np.exp(-t/.16)*np.minimum(t/.008,1)*.16,at,.15*size,(-1)**k*.5,.6)
    f=p.out(-25); y[:,:f.shape[1]]+=f[:,:n]; y=pops(y,((10.35,.8),(19.92,.7),(34.96,.8),(42.98,1.25),(43.10,1.0))); return salute(y)
@sound
def tree_show(): return pops(piece(str(PIECE.with_name("show.wav")))[:,:40*R].copy(),((29.06,.8),))          # (show_music.py: harp, celesta, strings; nought is the show's first second)

if __name__=="__main__":
    for kind in ("ball","flower","double","willow","crown","fan","lift"):
        if sys.argv[1:] and "sky" not in sys.argv[1:]: break
        x=shell(kind); q=32000; X=np.fft.rfft(x); m=int(len(x)*q/R); X=X[:m//2+1]*np.clip((15400-np.fft.rfftfreq(m,1/q))/900,0,1); x=np.fft.irfft(X,m)*m/len(x); x*=.97/np.abs(x).max(); d=np.random.default_rng(1)
        with wave.open(str(ROOT/"Audio"/f"salute_sky_{kind}.wav"),"wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(q); w.writeframes(np.clip(np.round(x*32767+d.random(m)-d.random(m)),-32768,32767).astype("<i2").tobytes())
        print("salute_sky_"+kind,round(m/q,1),"s")
    out=Path(__file__).resolve().parents[2]/"Mod/GreatTree"
    for name in [n for n in sys.argv[1:] if n!="sky"] or ([] if sys.argv[1:] else MADE):
        rng=np.random.default_rng(zlib.crc32(name.encode())); bell.cache_clear(); turns.clear(); x=MADE[name](); i=np.clip(np.round(x.T*32767+(rng.random(x.T.shape)-rng.random(x.T.shape))),-32768,32767).astype("<i2")
        with wave.open(str(out/(name+".wav")),"wb") as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(R); w.writeframes(i.tobytes())
        X=np.abs(np.fft.rfft(x.mean(0)))**2; f=np.fft.rfftfreq(x.shape[1],1/R); print(f"{name:12} {x.shape[1]/R:5.1f} s  peak {20*np.log10(np.abs(x).max()):5.1f} dB ", " ".join("%d-%dk %.0f"%(a,b,10*np.log10(X[(f>=a*1000)&(f<b*1000)].sum()/X.sum()+1e-12)) for a,b in ((0,1),(1,4),(4,8),(8,12),(12,16),(16,20))))
