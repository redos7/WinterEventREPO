"""A two-part owl call for the forest post, mono PCM16. Run with python3 Authoring/owl_call.py."""
from math import tau, sin, exp
from pathlib import Path
from random import Random
import struct
import wave

RATE = 24000


def call():
    noise = Random(197)
    samples = [0.] * int(RATE * 2.1)
    for onset, duration, hz, gain in [(0, .43, 491, .83), (.56, .16, 519, .42), (.81, .85, 432, 1)]:
        phase = breath = 0
        for n in range(int(duration * RATE)):
            t = n/RATE
            u = t/duration
            phase += tau*(hz+38*sin(3.87*u)-65*exp(-24*u)+3*sin(tau*t*12))/RATE
            env = sin(u*tau*.5)**1.15 * (.94+.06*sin(tau*14*t))
            breath += .16*(noise.uniform(-1,1)-breath)
            tone = sin(phase)+.113*sin(2*phase+.32)+.027*sin(3*phase)
            samples[int(onset*RATE)+n] += gain*env*(tone+.116*breath)
    for lag, level in ((.12,.137),(.213,.081),(.356,.044)):
        k=round(lag*RATE)
        for j in range(len(samples)-1,k-1,-1):
            samples[j]+=samples[j-k]*level
    return samples


if __name__ == '__main__':
    audio=call()
    path=Path(__file__).resolve().parents[1]/'Audio/places-owl.wav'
    with wave.open(str(path),'wb') as out:
        out.setparams((1,2,RATE,0,'NONE',''))
        out.writeframes(struct.pack('<%dh'%len(audio),*(round(x*20100) for x in audio)))
