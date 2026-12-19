"""Edit Unity AI recordings into embedded PCM16. Run with Python 3 and NumPy."""
from functools import lru_cache
from hashlib import sha256
import json
from pathlib import Path
import wave

import numpy as np

from bell_score import BEAT, THEME

HERE = Path(__file__).resolve().parent
OUT = HERE.parent / 'Audio'
TAKES = HERE / 'Foley/Takes'
RATE = 32000
manifest = {}


@lru_cache(None)
def source(key):
    # Existing Unity AI exports (steps, coin and whistle) live in the game bank.
    path = (OUT if key.startswith('@') else TAKES) / (key.lstrip('@') + '.wav')
    if not key.startswith('@'):
        info = json.loads(path.with_suffix('.wav.unityai.json').read_text())
        assert info['generator']['name'] == 'unity-ai' and info['modality'] == 'Sound'
        assert info['output']['sha256'] == sha256(path.read_bytes()).hexdigest(), key
    with wave.open(str(path)) as wav:
        assert wav.getsampwidth() == 2
        data = np.frombuffer(wav.readframes(wav.getnframes()), '<i2')
        return data.reshape(-1, wav.getnchannels()).mean(axis=1), wav.getframerate()


@lru_cache(128)
def cut(key, rate, start, stop, speed, low, high):
    data, hz = source(key)
    data = data[round(start*hz):round(stop*hz) if stop else None]
    # Reject handling rumble, DC and content above the new Nyquist limit.
    freq = np.fft.rfftfreq(len(data), 1/hz)
    top = min(rate*.475/speed, high)
    band = np.clip((freq-low*.4)/(.6*low), 0, 1)*np.clip((top-freq)/(.15*top), 0, 1)
    data = np.fft.irfft(np.fft.rfft(data)*band, n=len(data))
    data = np.interp(np.arange(0, len(data), speed*hz/rate), np.arange(len(data)), data)
    assert np.max(abs(data)) > 1, key
    return data / np.max(abs(data))


class Cue:
    def __init__(self, key, seconds, rate=RATE):
        self.key, self.rate = key, rate
        self.x = np.zeros(round(rate*seconds))
        self.sources = set()

    def add(self, take, at=0, gain=1, start=0, stop=0, speed=1,
            attack=.003, release=.037, low=62, high=14500, length=None):
        self.sources.add(take)
        offset = round(at*self.rate)
        sample = cut(take, self.rate, start, stop, speed, low, high)
        n = min(len(self.x)-offset, len(sample), round((length or 99)*self.rate))
        assert n > 0, (self.key, take)
        part = sample[:n].copy()
        for region, duration in ((part, attack), (part[::-1], release)):
            count = min(n, round(duration*self.rate))
            region[:count] *= np.linspace(0, 1, count)
        self.x[offset:offset+n] += gain * part
        return self

    def note(self, at, pitch, gain=1, length=1.6):
        # The isolated glass strike sustains at 842 Hz. Shift the whole take
        # including the mallet and overtones so the ear puzzles stay in tune.
        return self.add('glass', at, gain, .019, speed=pitch/842, low=250,
                        high=5600, length=length, release=min(length*.49, .26))

    def phrase(self, at, beat, notes, base=440, gain=1, tail=1.15):
        for i, key in enumerate(notes):
            self.note(at+i*beat, base*2**(key/12), gain, tail)
        return self

    def save(self, peak=.72, rms=.105):
        x = self.x
        x *= min(peak / np.max(abs(x)), rms / np.sqrt(np.mean(x*x)))
        pcm = np.rint(x*32767).astype('<i2')
        path = OUT / (self.key+'.wav')
        with wave.open(str(path), 'wb') as f:
            f.setparams((1, 2, self.rate, 0, 'NONE', 'not compressed'))
            f.writeframes(pcm.tobytes())
        manifest[self.key] = dict(takes=sorted(self.sources), sha256=sha256(path.read_bytes()).hexdigest())


def rooms():
    for name, duration, trim in [
            ('march',4.56,.17), ('roll',4,.02), ('silk',2.23,.23),
            ('toast',4.94,.17), ('golden',1.61,.012), ('pop',.79,.014),
            ('paper',6.12,.24), ('sky',5.1,.055), ('stamp',2,.16),
            ('cuckoo',4.79,0), ('wheel',9.08,.012)]:
        cue = Cue('winter-room-'+name, duration).add(name, start=trim, low=100, high=11900)
        if name == 'stamp':
            cue.add('punch', .62, .72, .04)
        if name == 'sky':
            cue.phrase(.06,.169,[5,12,16,19,21,28,31,33],196,.37)
        if name == 'paper':
            cue.add('page',4.79,.59).add('safe',5.07,.36,.055,.12)
        if name == 'roll':
            cue.add('march',3.25,.64,.174,.66)
        cue.save(.72,.092)
    for i,pitch in enumerate([523.25,587.33,659.25,784,880],1):
        Cue('winter-room-pipe'+str(i),2.85).note(0,pitch,1,2.85).save()
    globe = Cue('winter-globe',12).add('globe',gain=.79,low=95,high=11500)
    globe.add('gust',.21,.28,speed=.8,low=185)
    globe.add('wind',.9,.17,speed=1.07,attack=1.55,release=2.55)
    globe.phrase(1.12,.32,[0,4,7,12,14,16,14,12,7,9,12,7,4,2,0],523.25,.27)
    globe.phrase(6.33,.51,[4,7,12,9,7,4,2,0],523.25,.22)
    globe.add('tick',10.50,.16,.114,.22)
    globe.save(.86)
    box = Cue('winter-foyer',12.3).add('foyer',gain=.19,attack=.44,release=.52)
    box.phrase(1.35,.43,[19,21,23,26,28,26],196)
    box.phrase(4.79,.43,[24,23,21,19,16,14],196,.78)
    box.phrase(8.23,.215,[12,16,19,24,28,31],196,.66)
    box.phrase(.49,.86,[0,7,12,9,5,12,4,7,0,7,12,0],196,.43)
    box.note(9.52,784,.93).save()
    ice = Cue('winter-ice',12.8).add('ice',gain=.55)
    for i,key in enumerate([7,12,16,19,21,26,28]):
        for t,v in [(.32+.46*i,1), (4.02+.34*(6-i),.6), (6.84+.55*abs(i-3),.47), (9.12+.103*i,.48)]:
            ice.note(t,196*2**(key/12),v)
    ice.save()
    birds = Cue('winter-flock',11.9)
    birds.add('flock',.11).add('wings',1,.42).add('bird',4.75,.37)
    birds.add('flock',6.2,.78,speed=.93).add('wings',7.2,.45,speed=1.17).save()
    wind = Cue('winter-wind',12.8)
    wind.add('wind',speed=.84,attack=1.9,release=2.07).add('gust',8.47,.54).save()
    sleigh = Cue('winter-sleigh',12.95)
    for j in range(18):
        sleigh.add('sleigh',.27+j*.69, .6 if j%2 else .85, .165, .76, 1+j%4*.04)
    sleigh.save()


def game():
    def fx(key,seconds):
        return Cue('foley-'+key,seconds)
    for key,length,trim in [
            ('bolt',.39,.23),('snip',.19,.058),('bang',.95,.012),('gust',1.4,.064),
            ('win',1.6,.012),('knock',.25,.014),('clack',.30,.035),('miss',.70,.02),
            ('break',.96,.014),('buzz',.48,.014),('thud',.35,.055),('page',.4,.214),
            ('crack',1.24,.015),('clang',1.56,.075),('slam',.61,.022),('rumble',3.2,.12),
            ('puff',.22,.027),('joint',.16,.016),('pour',.84,.126),('swish',.32,.084)]:
        fx(key,length).add(key,start=trim,high=11700).save(.77,.102)
    fx('splash',.57).add('pour',start=.358,speed=1.24).add('pour',.023,.54,.39,.8,.72).add('pop',.05,.24).save()
    fx('handbell',1.3).add('bell',start=.056,speed=.76).save()
    fx('coin',1.16).add('@route-coin-reward',speed=1.09).save()
    fx('whistle',2.36).add('@whistle',release=.25).save()
    fx('brake',1.48).add('arrival',start=1.12,low=950,attack=.046,release=.065).save(.48,.075)
    fx('board',1.55).note(0,1568).add('bell',.018,.31,.064).save()
    fx('ding',1.2).note(0,1318).add('bell',0,.27,.176,.43).save()
    fx('flap',.16).add('page',start=.248,speed=1.38).save()
    fx('seal',.33).add('stamp',start=.195,stop=.48).add('thud',.02,.61,.066).save()
    fx('clock',.085).add('tick',start=.117,release=.016).save(.54)
    fx('tick',1).add('tick',0,1,.116,.256).add('tick',.5,.77,.324,.475).save(.52)
    fx('safe',.07).add('safe',start=.058,stop=.118,release=.02).save(.52)
    fx('open',1.6).add('open',start=.104).add('golden',.47,.52).save()
    fx('snowman',1.5).add('golden',speed=.89).add('sleigh',.06,.38,.163,.89).save()
    fx('brush',1.95).add('brush',start=.035).save(.49,.076)
    fx('slide',2.9).add('slide',start=.036).save(.56,.083)
    for i,hz in enumerate([523,659,784,1046]):
        fx('beep'+str(i),.35).note(0,hz,1,.34).save(.57)
    for i,hz in enumerate([440,493.9,554.4,659.3,740,880,987.8,1108.7]):
        fx('belfry'+str(i),1.8).note(0,hz,1,1.8).add('bell',0,.15,.068,.45,hz/880).save(.73)
    for i in range(4):
        fx('creak'+str(i),.35+.12*i).add('creak',start=[.11,.31,.24,.05][i],
                                           speed=1.17-i*.12,low=117).save()
    fx('snow',.51).add('@snow-01',speed=.92).add('thud',.01,.75,.059).save()
    fx('pok',.32).add('thud',start=.06,speed=1.48).add('@snow-03',.014,.64,speed=1.28).save()
    # Short slap transients cut from the paper and wood takes. Offset the
    # overlapping hands and taper their levels at the end of each reaction.
    for kind in ['applause','cheer']:
        cue = fx(kind,1.66)
        for i,at in enumerate([0,.06,.094,.16,.24,.27,.32,.39,.43,.5,.52,.59,.68,.73,
                               .76,.81,.9,.92,.96,1.04,1.11,1.19,1.22,1.32,1.44]):
            gain = min(1,(1.55-at)*2)*(.97 if i%2 else .69)
            cue.add('page',at,gain,.272,.39,.81+.16*(i%4),low=340)
            cue.add('knock',at+.006,.54*gain,.016,.11,1.14+.21*(i%3),low=400)
        if kind=='cheer':
            cue.add('win',.018,1.26,.011, speed=1.06)
        cue.save(.7,.084)
    for name,key,t,trim in [('bite','bite',.34,.106),('paper','paperbag',.5,.021),('toast','grill',.46,.017)]:
        Cue('shop-'+name,t,24000).add(key,start=trim).save()
    Cue('ui-confirm',.45,24000).add('confirm',start=.013,speed=.95).save(.52)
    for ground,step in [('wood','@wood-01'),('snow','@snow-02')]:
        for j in [1,2]:
            part = Cue('stall-cat-'+ground+str(j),.16,44100)
            part.add('paws',start=.106 if j==1 else .617,low=155)
            if ground=='snow':
                part.add(step,0,1.3,.025*j,speed=1.44)
            part.save(.29,.047)
        Cue('stall-cat-land-'+ground,.39,44100).add(step,speed=1.31).add('paws',.04,.78,1.08).save(.49)
    Cue('stall-cat-charm',.54,44100).add('sleigh',start=.167,speed=1.24).save(.46)
    Cue('stall-cat-brush',.4,44100).add('brush',start=.328,low=255,high=3600,attack=.074,release=.1).save(.32,.049)


def routes():
    def place(key,seconds):
        return Cue('places-'+key,seconds,24000)
    for key,seconds,trim in [
            ('arrival',3.6,.085), ('departure',2.3,.015), ('dial',.44,.032),
            ('points',.58,.064), ('punch',.48,.029), ('railbeat',2.4,.012),
            ('bird',1.16,.012), ('wings',3,.24), ('owl',2.1,.12)]:
        place(key,seconds).add(key,start=trim).save()
    place('bell',5.5).add('bronze').save()
    place('whistle',2.23).add('@whistle',release=.39).save()
    valve=place('valve',2.68).add('valve',.54,.54)
    for t in [.07,.304,.64]:
        valve.add('joint',t,1,.023,.185,speed=1.17)
    valve.save()
    for key,duration,notes in [
            ('midnight',4.12,[(0,659.25),(.32,493.88),(.81,783.99)]),
            ('twelve',5.1,[(0,659.25),(.54,493.88),(1.08,554.37),(1.75,329.63)]),
            ('stars',3.52,[(0,587.33),(.151,739.99),(.33,880),(.586,1174.66)])]:
        cue=place(key,duration)
        for t,hz in notes:
            cue.note(t,hz,1,2.85).add('bell',t,.19,.061,.8,hz/735)
        cue.save()
    foxes=place('foxes',6)
    for beat,midi in [(0,74),(.5,76),(1,78),(2,81),(3,83),(4,78),(4.5,76),(5,74),
                      (6,79),(6.5,81),(7,83),(8,81),(8.5,76),(9,78),(10,74),(11,86)]:
        foxes.note(.084+beat*.414,440*2**((midi-69)/12))
    foxes.save()
    place('starpost',8).phrase(.115,.248,[2,9,14,18,21,26,23,21,18,14,9,14,18,21,26],220).save()
    place('pin',1).note(0,587.33).save()
    place('teabell',3).add('bell',start=.063,speed=.64).save()
    place('bronze',3).note(0,587.33,1,2.94).add('bell',0,.16,.062,.63).save()
    place('listen',6).phrase(0,BEAT,THEME).save()
    place('dawn',10).add('dial',0,.33).phrase(.78,.302,[
        *THEME,9,7,5,0,2,5,9,12,14,19,17,12,9,7,5,0,5,9,12,17]).save()
    place('carousel',15).phrase(.5,BEAT/2,[
        *THEME,9,5,7,9,12,9,7,10,14,19,17,14,12,9,7,5,0,2,*THEME,19,17,14,12,9,5]).save()
    place('catch',2).add('safe',0,.54,.05,.12).note(.061,740).note(.184,1108).save()
    place('leap',2).phrase(0,.079,[12,16,19,24,28]).add('swish',0,.34).save()
    place('toss',2).add('swish').phrase(.07,.133,[19,17,14,9],gain=.66).save()
    north=place('north',16)
    north.phrase(.47,.442,[5,12,14,17,16,12,9,7,2,9,12,14,12,9,7,5,
                            7,11,14,19,17,14,9,7,5,9,12,17,21,24,17,12])
    north.phrase(.26,1.768,[5,0,2,5,7,0,5,5],110,.45).save()
    ride=place('starfall',18).add('sleigh',0,.33)
    bars=[(5,[5,9,12,17,16,12]),(2,[14,12,9,5,9,12]),
          (7,[7,11,14,19,17,14]),(0,[12,7,4,0,4,7]),
          (5,[9,12,17,21,17,16]),(2,[14,9,5,2,5,9]),
          (7,[11,14,19,17,14,11]),(0,[12,16,19,24,21,19]),
          (5,[17,12,9,12,14,17]),(7,[19,17,14,11,7,2]),
          (0,[4,7,12,16,12,7]),(5,[5,9,12,17,21,24])]
    for i,(root,notes) in enumerate(bars):
        at=1.11+i*6*.215
        ride.phrase(at,.215,notes).phrase(at,.645,[root,root+7],110,.61)
    ride.note(16.66,1174).note(16.66,587,.76).save()


def carriage():
    # Original carriage waltz. Each pair gives MIDI pitch and beats.
    score = json.loads((HERE/'Foley/Waltz.json').read_text())
    box = Cue('foley-waltz',30,24000)
    for bar, data in enumerate(score):
        start = bar*1.875
        beat = 0
        for midi,duration in data['line']:
            box.note(start+beat*.625,440*2**((midi-69)/12),.82,1.36)
            beat += duration
        for i,midi in enumerate(data['harmony']):
            box.note(start+i*.625,440*2**((midi-69)/12),.68 if i==0 else .35,1.48)
    box.save(.52,.079)


def build():
    rooms()
    game()
    routes()
    carriage()
    used = set().union(*(clip['takes'] for clip in manifest.values()))
    missing = {p.stem for p in TAKES.glob('*.wav')} - used
    assert not missing, missing
    (HERE/'Foley/Bank.json').write_text(json.dumps(manifest,indent=2,sort_keys=True)+'\n')
    print(len(manifest),'recorded effects and cues exported')


if __name__ == '__main__':
    build()
