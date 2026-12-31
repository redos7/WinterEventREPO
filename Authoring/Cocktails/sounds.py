"""The sounds of the bar, made by rule (no recording): glass, ice, pouring, the shaker, a coin, a brush on a drum, the last strokes of a clock.
   python3 sounds.py OUT      mono, 16 bit, 44100. Loops end where they begin.
"""
import pathlib, sys, wave
import numpy as np

R = 44100
rng = np.random.default_rng(1925)
t_ = lambda s: np.arange(int(s*R))/R
noise = lambda s: rng.standard_normal(int(s*R))

def band(x, lo, hi):
    """Only what lies between two pitches, soft at the edges."""
    f = np.fft.rfftfreq(len(x), 1/R); g = 1/(1+(lo/np.maximum(f, 1))**4)/(1+(f/hi)**4); return np.fft.irfft(np.fft.rfft(x)*g, len(x))
def ring(seconds, tones, start=.0008):
    """Struck things: (pitch, loudness, how long it rings)."""
    t = t_(seconds); x = sum(a*np.sin(2*np.pi*f*t+rng.uniform(0, 6.28))*np.exp(-t/d) for f, a, d in tones); return x*np.minimum(t/start, 1)
def put(x, y, at):
    i = int(at*R); n = min(len(y), len(x)-i)
    if n > 0: x[i:i+n] += y[:n]
    return x
def hump(s, up, down): t = t_(s); return np.minimum(t/up, 1)*np.exp(-np.maximum(t-up, 0)/down)
def looped(x, over=.12):
    n = int(over*R); a = np.linspace(0, 1, n); y = x[:-n].copy(); y[:n] = x[:n]*np.sqrt(a)+x[-n:]*np.sqrt(1-a); return y

def glass(pitch, seconds=.5, soft=1.):
    return ring(seconds, [(pitch, 1, .16*soft), (pitch*2.32, .55, .10*soft), (pitch*4.25, .32, .05*soft), (pitch*6.63, .18, .028)])+band(noise(seconds), 2500, 9000)*np.exp(-t_(seconds)/.004)*.35
def knock(seconds=.16): return band(noise(seconds), 120, 700)*np.exp(-t_(seconds)/.018)*2.2
def cube(k): return ring(.12, [(2100*k, .6, .012), (3650*k, .5, .009), (5900*k, .3, .006)])+band(noise(.12), 1800, 8000)*np.exp(-t_(.12)/.006)*.7
def bubbles(seconds, rate, lo, hi):
    """Water runs: single bubbles, each a short tone that rises."""
    x = np.zeros(int(seconds*R)); 
    for _ in range(int(seconds*rate)):
        d = rng.uniform(.008, .030); t = t_(d); f = rng.uniform(lo, hi); put(x, np.sin(2*np.pi*(f*t+f*.9*t*t/d*.35))*np.sin(np.pi*t/d)**2*rng.uniform(.2, 1), rng.uniform(0, seconds-d))
    return x

S = {}
x = np.zeros(int(.62*R)); 
for at, f in ((.03, 190), (.13, 240), (.25, 165)): d = .13; t = t_(d); put(x, np.sin(2*np.pi*(f*t+f*2.2*t*t))*np.sin(np.pi*t/d)**2, at)
S["bar_gulp"] = x+band(noise(.62), 300, 1400)*hump(.62, .05, .10)*.12
S["bar_empty"] = put(put(np.zeros(int(.9*R)), glass(1720, .8, 1.3), 0), knock()*.6, .002)
S["bar_set"] = put(put(np.zeros(int(.6*R)), knock(), 0), glass(1540, .5)*.45, .004)
S["bar_garnish"] = put(put(np.zeros(int(.4*R)), glass(2650, .35, .7)*.6, 0), glass(3120, .3, .6)*.35, .07)
x = np.zeros(int(.75*R)); 
for at, k in ((.0, 1), (.09, 1.14), (.17, .93), (.29, 1.22), (.36, 1.05), (.50, .97)): put(x, cube(k)*(1-at), at); put(x, glass(1900*k, .25, .5)*.22*(1-at), at)
S["bar_ice"] = x
x = np.zeros(int(1.12*R)); beat = 2*np.pi*3.571   # (seven swings in a loop of 1 s; the hands go up and down)
for k in range(7):
    for _ in range(9): put(x, cube(rng.uniform(.8, 1.35))*rng.uniform(.25, .9), k/7+rng.uniform(0, .05)+(.012 if k % 2 else 0))
    put(x, band(noise(.09), 500, 3800)*np.sin(np.pi*t_(.09)/.09)*.8, k/7+.015)
S["bar_shake"] = looped(x)
S["bar_pour"] = looped(bubbles(2.12, 260, 420, 1500)*.8+band(noise(2.12), 900, 5200)*.16)
x = np.zeros(int(1.62*R)); 
for k in range(6): put(x, glass(rng.uniform(2300, 2700), .24, .5)*rng.uniform(.25, .5), k*.25+rng.uniform(0, .02)); put(x, cube(rng.uniform(.9, 1.2))*.35, k*.25+.09)
S["bar_stir"] = looped(x+band(noise(1.62), 700, 2600)*.035)
x = np.zeros(int(1.3*R)); 
for at, a in ((0, 1), (.13, .55), (.21, .38), (.27, .28), (.315, .2), (.35, .15)): put(x, ring(.5, [(4210, .8, .13), (6730, .6, .09), (9120, .35, .06), (2870, .25, .05)])*a, at); put(x, glass(1980, .3, .6)*.25*a, at)
S["bar_coin"] = x
S["bar_slip"] = band(noise(.22), 1800, 9000)*hump(.22, .02, .05)*(.5+.5*np.sin(2*np.pi*38*t_(.22)))
S["bar_card"] = band(noise(.09), 2200, 9500)*hump(.09, .004, .014)
S["bar_cork"] = ring(.12, [(620, 1, .016), (980, .5, .010)])+band(noise(.12), 300, 1800)*np.exp(-t_(.12)/.008)*.7
n = 1.5; t = t_(n); S["bar_slide"] = band(noise(n), 260, 1900)*np.exp(-t/.55)*np.minimum(t/.03, 1)*(1+.35*np.sin(2*np.pi*27*t))+glass(1310, n, 2.5)*.10
x = np.zeros(int(3.6*R)); 
for k in range(30): put(x, glass(rng.uniform(1700, 2900), .6, 1.2)*rng.uniform(.25, .5), .02+k*.105+rng.uniform(0, .03))
S["bar_tower"] = x
n = 1.0; t = t_(n); S["bar_breath"] = band(noise(n), 700, 4200)*np.sin(np.pi*np.minimum(t/n, 1))**1.6
n = 1.5; t = t_(n); S["bar_fire"] = (band(noise(n), 90, 900)*1.3+band(noise(n), 900, 3600)*.35)*np.minimum(t/.05, 1)*np.exp(-np.maximum(t-.35, 0)/.33)*(1+.3*np.sin(2*np.pi*17*t))
n = .7; t = t_(n); S["bar_match"] = band(noise(n), 2200, 9000)*(hump(n, .015, .05)+.35*hump(n, .16, .16))+band(noise(n), 200, 900)*hump(n, .15, .14)*.5
x = band(noise(2.2), 3800, 12000)*np.sin(np.pi*t_(2.2)/2.2)*.10
for _ in range(46): put(x, ring(.10, [(rng.uniform(3200, 8800), 1, .012)])*rng.uniform(.15, .6), rng.uniform(.05, 1.95))
S["bar_frost"] = x
x = np.zeros(int(1.2*R)); 
for k in range(16): put(x, ring(.5, [(2093*2**(rng.choice([0, 2, 4, 7, 9, 12, 14])/12), 1, .11)])*rng.uniform(.15, .45), k*.045+rng.uniform(0, .03))
S["bar_glitter"] = x
x = np.zeros(int(.35*R)); 
for _ in range(7): put(x, band(noise(.03), 900, 6000)*np.exp(-t_(.03)/.004)*rng.uniform(.4, 1), rng.uniform(0, .22))
S["bar_ember"] = x
n = .34; t = t_(n); S["bar_brush"] = band(noise(n), 1500, 7500)*(np.sin(np.pi*np.minimum(t/.24, 1))**1.4*.8+np.exp(-((t-.215)/.012)**2)*1.1)+ring(n, [(188, .20, .05)])*(t > .20)
S["bar_chime"] = ring(3.2, [(392, 1, 1.0), (392*2.0, .6, .7), (392*2.76, .45, .45), (392*5.40, .22, .20), (392*8.93, .10, .08), (196, .35, 1.2)])

LOUD = dict(bar_card=.35, bar_slip=.4, bar_breath=.45, bar_ember=.45, bar_cork=.5, bar_stir=.5)
def main(out):
    out = pathlib.Path(out); total = 0
    for name, x in S.items():
        x = x-np.mean(x); x = x/np.max(np.abs(x))*LOUD.get(name, .8); loop = name in ("bar_shake", "bar_pour", "bar_stir")
        if not loop: k = min(len(x), int(.03*R)); x[-k:] *= np.linspace(1, 0, k); x[:32] *= np.linspace(0, 1, 32)
        with wave.open(str(out/(name+".wav")), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x*32767).astype("<i2").tobytes())
        total += len(x)*2; print(f"{name} {len(x)/R:.2f} s, loudness {20*np.log10(np.sqrt(np.mean(x**2))):.0f} dB"+(f", seam {abs(x[0]-x[-1]):.3f}" if loop else ""))
    print(len(S), "sounds,", total//1024, "kB")
if __name__ == "__main__": main(sys.argv[1])
