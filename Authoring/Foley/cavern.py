"""Render the two seamless, independent cavern ambiences. Python standard library."""
from array import array
from math import exp, pi, sin, cos, sqrt, tau
from pathlib import Path
from random import Random
import sys
import wave

RATE = 24000
OUT = Path(__file__).resolve().parents[2] / "Audio"
rng = Random(482355)


def write(name, samples):
    # Leave room for the clock chimes even when both beds crest together.
    rms = sqrt(sum(v*v for v in samples) / len(samples))
    gain = min(.134 / rms, .71 / max(map(abs, samples)))
    pcm = array("h", (round(s*gain*32767) for s in samples))
    if sys.byteorder != "little":
        pcm.byteswap()
    with wave.open(str(OUT / ("foley-tide-" + name + ".wav")), "wb") as output:
        output.setparams((1, 2, RATE, len(samples), "NONE", "PCM"))
        output.writeframes(pcm.tobytes())


def swell(track, start, length, hz, gain, attack=.4, drift=.3):
    # Wrapped partials keep their entire attack and release across the seam.
    offset, n = int(start*RATE), int(length*RATE)
    phase = rng.uniform(0, tau)
    speed = tau * hz / RATE
    for i in range(n):
        u = i/n
        f = u/attack if u < attack else (1-u)/(1-attack)
        envelope = .5-.5*cos(pi*f)
        v = sin(phase + speed*i + drift*sin(3*pi*u))
        track[(offset+i) % len(track)] += gain*v*envelope


def air():
    # A shifting band of air, free of subsonic rumble and high-frequency hiss.
    n = 37*RATE
    buf = array("d", [0])*n
    noise = [rng.uniform(-1, 1) for _ in range(n)]
    low = mid = high = rumble = 0.
    for i in range(-RATE, n):
        a = tau*i/n
        low += .067*(noise[i]-low)
        mid += .094*(low-mid)
        rumble += .019*(mid-rumble)
        high += (.169+.064*sin(3*a))*(noise[i]-high)
        if i >= 0:
            wind = .48+.14*sin(3*a)+.19*sin(5*a+1.7)+.07*cos(11*a)
            buf[i] = wind*((mid-rumble)+.12*(high-low))
    for j in range(6):
        start = j*37/6
        for freq, gain in [(55,.017), (110,.029), (164.814,.021), (220,.009), (329.628,.004)]:
            swell(buf,start+rng.random()*3,rng.uniform(10,16),freq+rng.uniform(-.29,.29),gain,drift=1.22)
    write("air",buf)


def glass():
    # Bowed overtones trail the brass clock's A and the glass gates' E.
    buf = array("d", [0])*(53*RATE)
    for time, hz in [(0,220), (4,329.628), (10,246.942), (17,293.665),
                     (22,164.814), (29,220), (34,277.183), (41,329.628), (47,164.814)]:
        for ratio, gain in [(1,.22), (1.003,.136), (2.001,.064), (3,.026), (4.006,.009)]:
            swell(buf,time+rng.random(),rng.uniform(9,15),ratio*hz,gain,drift=1.83)
    for j,(time,hz) in enumerate([(3,659.255),(5.7,987.767),(14,587.33),(19.3,440),
                                  (26,739.989),(35.4,554.365),(37,659.255),(48,880)]):
        for delay, strength in [(0,1),(.43,.33),(1.19,.18)]:
            for ratio, gain in [(1,.146),(2.011,.039),(2.739,.016),(4.063,.007)]:
                swell(buf,time+delay,5.3/sqrt(ratio),hz*ratio,strength*gain,.75 if j%3==0 else .025)
    write("glass",buf)


if __name__ == "__main__":
    air()
    glass()
