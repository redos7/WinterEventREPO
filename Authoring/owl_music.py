"""Short glass pin tones, a swinging bell and the clockwork owl's winding song."""
import numpy as np
from owl_sounds import rate, save
from bell_score import THEME, BEAT


def strike(track, start, key, volume, partials, fall):
    out = track[int(start*rate):]
    t = np.arange(len(out))/rate
    phase = 2*np.pi*440 * 2**(key/12) * t
    for ratio, level in partials:
        out += volume*level*np.sin(ratio*phase)*np.exp(-fall*t*(.83+.17*ratio))*(1-np.exp(-440*t))


def make():
    glass = [(1,1),(2.002,.23),(3.99,.19),(5.18,.045)]
    bell = [(1,1),(1.008,.37),(2.43,.23),(4.18,.09)]
    pin = np.zeros(rate)
    strike(pin,0,5,1,glass,7)
    save("pin",pin)
    ring = np.zeros(rate*3)
    for i in range(4):
        strike(ring, .023+.306*i, 2,.53**i,bell,3.4)
    save("teabell",ring)
    # The same casting for the hanging bells and the slower audible clue.
    bronze = [(1,1),(1.004,.21),(2.01,.24),(2.398,.14),(3.045,.075),(4.18,.04)]
    bell_note = np.zeros(rate*3)
    strike(bell_note,0,THEME[0],1,bronze,2.48)
    save("bronze",bell_note)
    lesson = np.zeros(rate*6)
    for i,key in enumerate(THEME):
        strike(lesson,BEAT*i,key,1,bronze,2.48)
    save("listen",lesson)

    # A music-box waltz. The six notes return at double speed over a softer bass.
    dance = np.zeros(15*rate)
    tune = (*THEME, 9,5,7,9,12,9, 7,10,14,19,17,14, 12,9,7,5,0,2,
            *THEME, 19,17,14,12,9,5)
    for i,key in enumerate(tune):
        at = .50 + i*BEAT/2
        root = (5,5,2,2,7,7,0,0,5,2,7,5)[i//3]
        strike(dance,at,key,.86,glass,4.26)
        strike(dance,at,root-24 if i%3==0 else root-12+7,.48 if i%3==0 else .24,bronze,3)
        if i%3==2 and i+1<len(tune):
            strike(dance,at+.185,key+12,.19,glass,6)
    strike(dance,13.45,17,.47,bronze,2.9)
    save("carousel",dance*np.minimum(1,np.arange(len(dance))[::-1]/(.45*rate)))
    music = np.zeros(rate*10)
    rng = np.random.default_rng(145)
    for i in range(13):
        k = int(rate*(.011+.053*i))
        v = np.arange(1270)/rate
        music[k:k+len(v)] += (.28*rng.normal(size=len(v))+.41*np.sin(12540*v))*np.exp(-121*v)
    for i,key in enumerate([*THEME,9,7,5,0,2,5,9,12,14,19,17,12,9,7,5,0,5,9,12,17]):
        start = .78+.302*i
        strike(music,start,key,.7,glass,3.8)
        if i%4==0:
            strike(music,start,key-24,.38,bell,2.8)
        if i%4==3:
            strike(music,start+.159,key+7,.22,glass,5)
    starfall(glass,bronze)
    save("dawn", music*np.minimum(1,np.arange(len(music))[::-1]/(.44*rate)))


def starfall(glass,bronze):
    # Short pawl and celesta answers, then a compound-time sleigh song.
    catch=np.zeros(rate*2)
    strike(catch,0,-14,.46,bronze,27)
    strike(catch,.061,9,.87,glass,4.4)
    strike(catch,.184,16,.56,glass,5.7)
    save('catch',catch)
    delivery_song(glass,bronze)
    rise=np.zeros(rate*2)
    for i,key in enumerate([12,16,19,24,28]):
        strike(rise,.079*i,key,.81**i,glass,4.5)
    save('leap',rise)
    tune=np.zeros(rate*18)
    rng=np.random.default_rng(1047)
    bars=[(5,[5,9,12,17,16,12]), (2,[14,12,9,5,9,12]),
          (7,[7,11,14,19,17,14]), (0,[12,7,4,0,4,7]),
          (5,[9,12,17,21,17,16]), (2,[14,9,5,2,5,9]),
          (7,[11,14,19,17,14,11]), (0,[12,16,19,24,21,19]),
          (5,[17,12,9,12,14,17]), (7,[19,17,14,11,7,2]),
          (0,[4,7,12,16,12,7]), (5,[5,9,12,17,21,24])]
    for bar,(root,melody) in enumerate(bars):
        for i,note in enumerate(melody):
            at=1.11+(bar*6+i)*.215
            strike(tune,at,note,.67 if i%3==0 else .42,glass,4.5)
            if i%3==0:
                strike(tune,at,root-24+(7 if i else 0),.51,bronze,2.75)
            elif i%3==1:
                strike(tune,at,root-5,.21,glass,5)
            if i in (0,2,3,5):
                k=int(at*rate)
                t=np.arange(2400)/rate
                grain=rng.normal(size=len(t))
                tune[k:k+len(t)]+=.029*(grain-np.roll(grain,1))*np.exp(-28*t)
    strike(tune,16.66,17,.6,bronze,3)
    strike(tune,16.66,5,.38,glass,3)
    save('starfall',tune*np.minimum(1,np.arange(len(tune))[::-1]/(.42*rate)))


def delivery_song(glass,bronze):
    rng=np.random.default_rng(7255)
    t=np.arange(rate*2)/rate
    gust=np.convolve(rng.normal(size=len(t)),np.ones(11)/11,mode='same')
    toss=gust*np.exp(-((t-.24)/.192)**2)*.33
    for i,key in enumerate([19,17,14,9]):
        strike(toss,.07+i*.133,key,.19,glass,8)
    save('toss',toss)
    crown=np.zeros(rate*16)
    notes=[5,12,14,17,16,12,9,7, 2,9,12,14,12,9,7,5,
           7,11,14,19,17,14,9,7, 5,9,12,17,21,24,17,12]
    for i,pitch in enumerate(notes):
        at=.47+i*.442
        strike(crown,at,pitch,.46 if i%2 else .71,glass,2.93)
        if i%2==0: strike(crown,at+.21,pitch+12,.127,bronze,4)
        if i%4==0:
            root=[5,0,2,5,7,0,5,5][i//4]
            for dist in [0,7,12]:
                u=np.arange(int(rate*2.05))/rate
                k=int((at-.21)*rate)
                v=2*np.pi*440*2**((root+dist-24)/12)*u
                crown[k:k+len(u)] += .174*np.sin(u*np.pi/2.05)**1.4*(np.sin(v)+.31*np.sin(v*2.005))
    save('north',crown*np.minimum(1,np.arange(len(crown))[::-1]/(.85*rate)))


if __name__=='__main__':
    make()
