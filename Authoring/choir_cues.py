"""Small original percussion and phrase cues, separate from the five tuned bells."""
import math
from pathlib import Path
import random
import struct
import wave

SR = 32000
OUT = Path(__file__).resolve().parents[1] / "Audio"
tau = 2*math.pi

def cue(name, duration, notes, peak):
    rng = random.Random(name)
    sound = [0.0] * round(duration*SR)
    for start, pitch, decay, volume in notes:
        attack = round(start*SR)
        for i in range(len(sound)-attack):
            t = i/SR
            phase = tau*pitch*t
            tone = math.sin(phase) + .33*math.sin(phase*2.008) + .16*math.sin(phase*3.67)
            wood = (rng.random()*2-1) * math.exp(-t*194) * .39
            sound[attack+i] += (tone*math.exp(-t/decay)+wood)*min(t/.002,1)*volume
    # A short, quiet reflection keeps the wooden cue in the same space as the bells.
    delay = int(.043*SR)
    for i in range(delay,len(sound)):
        sound[i] += .16*sound[i-delay]
    scale = peak*32767/max(map(abs,sound))
    with wave.open(str(OUT/("foley-choir-"+name+".wav")), "wb") as out:
        out.setparams((1,2,SR,0,"NONE",""))
        out.writeframes(b"".join(struct.pack("<h",round(x*scale*min(1,(len(sound)-i)/420))) for i,x in enumerate(sound)))

if __name__ == "__main__":
    cue("baton", .24, [(0,1210,.019,1),(.074,1615,.024,.74)],.51)
    cue("retry", .37, [(0,342,.047,.94),(.092,208,.056,1)],.61)
    cue("round", .75, [(0,880,.11,.65),(.083,1108.73,.11,.66),(.174,1318.51,.12,.87)],.50)
