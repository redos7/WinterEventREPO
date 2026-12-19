"""Mechanical and musical cues for the Winterglass service routes. Run with Python 3."""
from math import tau, sin, exp
from pathlib import Path
from random import Random
import wave
import struct

RATE = 24000


def cue(clock):
    noise=Random(515)
    duration=4.12 if clock else 2.68
    samples=[0.]*int(RATE*duration)
    # A three-note response to the three knocks on the pipe. Inharmonic partials
    # ring for longer on the clock bells than on a damp length of copper.
    for k,onset in enumerate([0,.32,.81] if clock else [.07,.304,.64]):
        hz=[659.25,493.88,783.99][k] if clock else [174,179,173][k]
        for j in range(round(RATE*onset),len(samples)):
            t=j/RATE-onset
            for multiple,amount,decay in [(1,.68,1),(2.019,.214,2),(2.76,.119,6),(4.15,.079,5),(5.39,.05,11)]:
                samples[j]+=amount*sin(tau*t*hz*multiple)*exp(-(1.6 if clock else 10)*decay*t)*min(1,t*390)
            samples[j]+=noise.uniform(-.23,.23)*exp(-236*t)
    if not clock:
        low=high=0.
        for j in range(RATE*4//5,len(samples)):
            t=j/RATE-.8
            air=noise.uniform(-1,1)
            low+=.14*(air-low)
            high+=.72*(air-high)
            samples[j]+=(high-low+.08*sin(tau*t*(811-78*t)))*min(1,t*6)*exp(-2.12*t)*.72
    for delay,gain in [(.076,.163),(.168,.111),(.309,.052)]:
        offset=round(delay*RATE)
        for i in range(len(samples)-1,offset-1,-1):samples[i]+=samples[i-offset]*gain
    scale=23500/max(map(abs,samples))
    return b''.join(struct.pack('<h',round(v*scale*min(1,(len(samples)-i)/1150))) for i,v in enumerate(samples))


def railway_cue(name):
    """A detent, four tuned glass bells and a double whistle with a breathy attack."""
    rng=Random(367)
    samples=[0.]*round(RATE*dict(dial=.44,stars=3.52,whistle=2.23,points=.58,departure=2.3,arrival=3.6)[name])
    if name=='whistle':
        for start,length in [(0,.24),(.399,.81)]:
            for j in range(int(length*RATE)):
                t=j/RATE
                breath=min(1,t*19,(length-t)*6)
                phase=t+.00189*exp(-t*26)+.000134*sin(32*t)
                samples[round(start*RATE)+j]+=breath*(rng.uniform(-.052,.052)+sum(
                    vol*sin(tau*hz*phase) for hz,vol in [(661,.49),(887,.25),(1002,.14),(1328,.091)]))
    elif name=='points':
        # Iron lever, a short rattle as the switch travels and a lower latch.
        for onset,freq,level in [(0,394,.77),(.089,643,.25),(.122,716,.22),(.189,312,1.)]:
            for j in range(round(onset*RATE),len(samples)):
                t=j/RATE-onset
                samples[j]+=level*(rng.uniform(-.46,.46)*exp(-t*69)+sum(
                    v*sin(tau*freq*k*t)*exp(-decay*t) for k,v,decay in
                    [(1,.49,23),(2.77,.37,27),(4.67,.21,43)]))
    else:
        notes={'dial':[(0,784)],'stars':[(0,587.33),(.151,739.99),(.33,880),(.586,1174.66)],
               'departure':[(0,985.5),(.209,987.77)],
               'arrival':[(0,659.25),(.203,830.61),(.4,987.77),(.795,1318.51),(.802,659.25)]}[name]
        for start,hz in notes:
            for j in range(round(start*RATE),len(samples)):
                t=j/RATE-start
                click=rng.uniform(-.33,.33)*exp(-t*230)
                samples[j]+=click+sum(amp*sin(tau*hz*m*t)*exp(-t*d*(7 if name=='dial' else 1))*min(1,t*295)
                    for amp,m,d in [(.53,1,1.65),(.19,2.015,2.44),(.13,3.416,4.3),(.096,5.03,13)])
    for delay,vol in [(.064,.159),(.131,.105),(.235,.064)]:
        offset=round(delay*RATE)
        for j in range(len(samples)-1,offset-1,-1):samples[j]+=vol*samples[j-offset]
    scale=22800/max(map(abs,samples))
    return b''.join(struct.pack('<h',round(v*scale*min(1,(len(samples)-j)/600))) for j,v in enumerate(samples))


def special_cue(name):
    rng=Random(815)
    length={'punch':.48,'twelve':5.1,'railbeat':2.4}[name]
    samples=[0.]*round(length*RATE)
    if name=='twelve':
        # Slightly detuned partials of two clock hammers.
        for onset,note in [(0,659.25),(.54,493.88),(1.08,554.37),(1.75,329.63)]:
            for j in range(round(onset*RATE),len(samples)):
                t=max(0,j/RATE-onset)
                samples[j]+=min(1,220*t)*sum(v*sin(tau*note*k*t)*exp(-d*t)
                    for k,v,d in [(1,.7,1.28),(1.003,.27,1.64),(2.011,.3,2.11),(2.41,.17,3.37),(4.022,.12,6)])
    else:
        # Pair of axles on rail joints, or spring, paper and steel.
        beats=([(i*.6+dt,92+i%2*5,level) for i in range(4) for dt,level in [(.026,1),(.162,.76)]]
               if name=='railbeat' else [(.02,1124,.18),(.173,531,1),(.252,894,.54)])
        for onset,hz,level in beats:
            for j in range(round(onset*RATE),len(samples)):
                t=max(0,j/RATE-onset)
                samples[j]+=level*(rng.uniform(-.54,.54)*exp(-t*82)+sum(v*sin(tau*hz*k*t)*exp(-d*t)
                    for k,v,d in [(1,.64,32),(2.26,.22,54),(7.3,.19,75)]))
        if name=='railbeat':
            low=0
            for j in range(len(samples)):
                t=j/RATE
                low=.87*low+.13*rng.uniform(-1,1)
                samples[j]+=.087*sin(tau*55*t)+low*(.31+.128*sin(tau*t/.3))
    scale=22500/max(map(abs,samples))
    return b''.join(struct.pack('<h',round(v*scale*min(1,j/84,(len(samples)-j)/360))) for j,v in enumerate(samples))


def village_cue(name):
    # Clockwork warbles and an original four-bar music-box waltz in D.
    samples=[0.]*round((1.16 if name=='bird' else 6.0)*RATE)
    rng=Random(231)
    if name=='bird':
        for start,hz,span in [(0,1200,.179),(.194,1520,.216),(.448,1770,.397)]:
            for j in range(round(span*RATE)):
                t=j/RATE
                phase=tau*hz*(t+.14*t*t/span)+1.42*sin(t*114)
                samples[j+round(start*RATE)]+=(sin(phase)+.19*sin(2*phase))*min(1,t*87,(span-t)*19)*.48
        for j in range(round(.23*RATE)):
            t=j/RATE
            samples[j]+=rng.uniform(-.55,.55)*exp(-(t%.061)*124)
    else:
        def chime(beat,note,level):
            start=round((.084+beat*.414)*RATE)
            hz=440*2**((note-69)/12)
            for j in range(start,len(samples)):
                t=(j-start)/RATE
                samples[j]+=level*min(1,t*277)*sum(a*sin(tau*hz*k*t)*exp(-d*t)
                    for a,k,d in [(1,1,3.36),(.31,2.009,4.5),(.147,3.13,7.8),(.09,5.28,19)])
        for j,(bass,third,fifth) in enumerate([(50,66,69),(47,62,66),(43,59,62),(50,66,69)]):
            chime(3*j,bass,.47)
            for beat in (1,2):
                chime(3*j+beat,third,.207)
                chime(3*j+beat,fifth,.177)
        for beat,note in [(0,74),(.5,76),(1,78),(2,81),(3,83),(4,78),(4.5,76),(5,74),
                          (6,79),(6.5,81),(7,83),(8,81),(8.5,76),(9,78),(10,74),(11,86)]:
            chime(beat,note,.63)
    scale=22400/max(map(abs,samples))
    return b''.join(struct.pack('<h',round(v*scale*min(1,j/55,(len(samples)-j)/2400))) for j,v in enumerate(samples))


if __name__=='__main__':
    for name in ('valve','midnight','dial','stars','whistle','points','departure','arrival','punch','twelve','railbeat','bird','foxes'):
        with wave.open(str(Path(__file__).resolve().parents[1]/'Audio'/f'places-{name}.wav'),'wb') as out:
            out.setparams((1,2,RATE,0,'NONE','not compressed'))
            out.writeframes(village_cue(name) if name in ('bird','foxes') else
                            special_cue(name) if name in ('punch','twelve','railbeat') else
                            cue(name=='midnight') if name in ('valve','midnight') else railway_cue(name))
