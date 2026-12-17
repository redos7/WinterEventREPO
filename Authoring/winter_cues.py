"""Rebuild the five mono proximity cues using only the Python standard library."""
import array
from math import exp, pi, sin, tau, tanh
from pathlib import Path
import random
import sys
import wave

RATE = 32000
AUDIO = Path(__file__).resolve().parents[1] / 'Audio'


def render(name, seconds, compose, room):
    samples = [0.] * round(seconds * RATE)
    rng = random.Random(name)
    compose(samples, rng)
    # Diffuse early returns in stone, timber or open snow. Keep the direct
    # sound centred so Unity can place the entire source in the listener's mix.
    direct = samples.copy()
    for j in range(13):
        delay = .033 + (.027 + .0025*j)*j + rng.uniform(-.01, .01)
        offset = int(RATE*delay)
        gain = room * (.23 if j % 2 else -.19) * exp(-delay*3.4)
        low = 0.
        for i in range(len(samples)-offset):
            low += .44 * (direct[i]-low)
            samples[i+offset] += gain*low
    peak = max(map(abs, samples))
    pcm = array.array('h')
    for i, x in enumerate(samples):
        fade = min(1, i/(.016*RATE), (len(samples)-1-i)/(.55*RATE))
        pcm.append(round(27800 * fade * tanh(1.6*x/peak)))
    if sys.byteorder == 'big':
        pcm.byteswap()
    with wave.open(str(AUDIO / ('winter-' + name + '.wav')), 'wb') as out:
        out.setparams((1, 2, RATE, 0, 'NONE', ''))
        out.writeframes(pcm.tobytes())


def ring(track, start, hz, level, decay, attack=.003):
    first = round(start*RATE)
    for i in range(min(len(track)-first, int(7*decay*RATE))):
        t = i/RATE
        track[first+i] += level * (1-exp(-t/attack)) * exp(-t/decay) * sin(tau*hz*t)


def breath(track, rng, start, duration, level, lo, hi):
    # Swept band of noise. Short durations double as beater and feather sounds.
    first = round(start*RATE)
    low = high = 0.
    for i in range(min(len(track)-first, round(duration*RATE))):
        u = i/(duration*RATE)
        n = rng.uniform(-1, 1)
        low += lo*(n-low)
        high += hi*(1-.38*u)*(n-high)
        track[first+i] += level*(high-low)*sin(pi*u)**2


def tone(note):
    return 196 * 2**(note/12)


def glass(track, rng, at, note, amp):
    hz = tone(note)
    # Slightly split glass modes keep the decay moving after each strike.
    for ratio, weight, decay in [(1, 1, .83), (1.0024, .42, .62), (2.72, .24, .35),
                                 (4.13, .15, .17), (6.38, .081, .085)]:
        ring(track, at, hz*ratio, weight*amp, decay)
    ring(track, at+.019, hz/2, amp*.7, 1.05, .093)
    breath(track, rng, at, .046, .66*amp, .16, .92)


def ice(track, rng):
    # Mirror EstateFrost.SingingIce. Ascend, answer, open out, then resolve.
    for i, note in enumerate([7, 12, 16, 19, 21, 26, 28]):
        glass(track, rng, .32+.46*i, note, 1-.049*i)
        glass(track, rng, 4.02+.34*(6-i), note, .6)
        glass(track, rng, 6.84+.55*abs(i-3), note, .47)
        glass(track, rng, 9.12+.103*i, note, .48)
        breath(track, rng, .46*i, .69, 1.2, .014, .126)
    for at, note in [(.29, 0), (3.82, -3), (6.75, -5), (9.05, 0)]:
        ring(track, at, tone(note-12), .51, 1.12, .12)
        ring(track, at, tone(note+7), .24, .86, .28)


def foyer(track, rng):
    # Steel tines and a quiet, short sound from the music box mechanism.
    def pluck(at, note, gain):
        for mode, amount, decay in [(1, 1, .43), (2.005, .27, .24), (3.91, .083, .11), (5.48, .064, .039)]:
            ring(track, at, tone(note)*mode, gain*amount, decay, .0018)
        ring(track, at, 286, .14*gain, .022)
        breath(track, rng, at-.009, .023, gain*.61, .052, .84)

    for i, note in enumerate([19, 21, 23, 26, 28, 26]):
        pluck(1.35+.43*i, note, .9)
        pluck(4.79+.43*i, [24, 23, 21, 19, 16, 14][i], .78)
        pluck(8.23+.215*i, [12, 16, 19, 24, 28, 31][i], .66)
    for i, bass in enumerate([0, 7, 12, 9, 5, 12, 4, 7, 0, 7, 12, 0]):
        pluck(.49+.86*i, bass, .43)
    pluck(9.52, 24, .94)
    pluck(9.56, 19, .54)


def sleigh(track, rng):
    # Paired footfalls at the stag's .69 s stride, followed by loose bells.
    # Each shell has a stable, inharmonic set of modes. The pellet
    # rattles off it several times as the harness changes direction.
    shells = [(1362, 1.68, 2.91), (1853, 1.46, 2.68), (2297, 1.79, 2.19),
              (3019, 1.42, 1.95), (3767, 1.37, 2.05), (4475, 1.38, 1.72)]
    for step in range(18):
        beat = .45+.69*step
        gain = sin(pi*beat/13)**.8
        for j, offset in enumerate([.0, .098, .293, .423]):
            at = beat + offset
            hit = gain * [1, .56, .43, .78][j]
            ring(track, at, 112+7*j, hit*.35, .055)
            ring(track, at, 294-13*j, hit*.13, .023)
            breath(track, rng, at, .084, .93*hit, .017, .21)
        for offset, accent in [(.023, .93), (.149, .36), (.362, .76), (.49, .25)]:
            for base, second, third in shells:
                if rng.random() < .15:
                    continue
                at = beat + offset + rng.uniform(-.019, .07)
                strength = gain*accent*rng.uniform(.3, .93)
                for bounce in range(3):
                    level = strength*(.65**bounce)
                    hz = base*rng.uniform(.997, 1.003)
                    decay = rng.uniform(.067, .163)
                    ring(track, at, hz, .22*level, decay, .00075)
                    ring(track, at, second*hz, .19*level, decay*.66, .0006)
                    ring(track, at, third*hz, .11*level, decay*.28, .0004)
                    breath(track, rng, at, .026, level*.64, .41, .98)
                    at += rng.uniform(.014, .047)
        breath(track, rng, beat, .55, gain*.72, .005, .08)
    for t, note in [(1.73, 12), (4.49, 19), (7.25, 16), (10.01, 12)]:
        ring(track, t, tone(note), .14, 1.14, .089)


def flock(track, rng):
    # Follow the leader and two followers through their power strokes. Solve
    # for the quarter cycle, then use the flight path's climb to gate glides.
    for i, (delay, lane) in enumerate([(0, 0), (.444, -1), (.548, 1)]):
        rate = 4.28+.097*i
        for flap in range(48):
            t = (flap+.25-.21*i)/rate
            for _ in range(4):
                t = (flap+.25-.21*i-.128*sin(3*t+i))/rate
            if t < .52 or t > 10.15:
                continue
            climb = .236*(t-5)-.662*sin(t*1.74+.47*lane)+.203*lane*sin(t*1.07+pi/2)
            drive = sin(4.03*t+.57*i)+.42*climb
            effort = max(0, min(1, (drive+.42)*1.48))
            gain = effort**2*(3-2*effort) * min(1, t, 10.71-t)/(1+.35*i)
            breath(track, rng, t+delay-.061, .126, .81*gain, .021, .193)
            breath(track, rng, t+delay+.009, .093, .18*gain, .075, .52)
    calls = [(1.2, 1730, .29), (2.09, 1390, .233), (3.68, 1610, .256),
             (4.82, 1430, .32), (5.24, 1850, .208), (7.23, 1410, .33),
             (8.07, 1750, .25), (9.78, 1460, .312), (10.54, 1570, .24)]
    for j, (start, base, length) in enumerate(calls):
        syllables = [(0, length, 1.)]
        if j%3:
            syllables.append((length+.043, length*.55, rng.uniform(.82, 1.14)))
        if j in (2, 6):
            syllables.extend([(length*2+.078*k, .057, 1.2-.06*k) for k in range(3)])
        for offset, duration, pitch in syllables:
            phase = 0
            first = round((start+offset)*RATE)
            gain = rng.uniform(.36, .77)
            breath(track, rng, start+offset, duration, gain*.27, .12, .69)
            for i in range(round(duration*RATE)):
                u = i/(duration*RATE)
                hz = pitch*base*(1+.097*sin(1.42*pi*u)-.093*u+.017*sin(42*u)*u)
                phase += tau*hz/RATE
                track[first+i] += gain*sin(pi*u)**1.6*(sin(phase)+.09*sin(2*phase)+.021*sin(3*phase))


def wind(track, rng):
    # Broad wind with a moving resonance and dry grains riding up the vortex.
    low = mid = high = previous = current = 0.
    for i in range(len(track)):
        t = i/RATE
        n = rng.uniform(-1, 1)
        low += .006*(n-low)
        mid += (.044+.014*sin(t*1.36))*(n-mid)
        high += .29*(n-high)
        gust = (.74+.19*sin(t*2.53)+.07*sin(6.4*t))*sin(pi*i/len(track))**1.23
        f = tau*(298+74*sin(t*1.21)+26*sin(t*2.87))/RATE
        previous, current = current, (1.994-f*f)*current-.994*previous+.001*n
        track[i] = gust*(1.82*low + .46*mid + .055*high + .28*gust*current)
    for i in range(165):
        at = rng.uniform(.6, 12.13)
        breath(track, rng, at, rng.uniform(.009, .059), rng.uniform(.018, .105), .18, .93)
    for j, t in enumerate([2.3, 4.84, 7.27, 8.69, 9.21, 9.82]):
        breath(track, rng, t-.47, 1.49, .71, .031, .167)
        ring(track, t, tone([19, 24, 26, 28, 26, 19][j]), .029, .55, .104)


if __name__ == '__main__':
    render('ice', 12.8, ice, 1.16)
    render('foyer', 12.3, foyer, .69)
    render('flock', 11.9, flock, .47)
    render('sleigh', 12.95, sleigh, .39)
    render('wind', 12.8, wind, .33)
