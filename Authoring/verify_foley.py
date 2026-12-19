"""Check recording provenance, playability and the tuned cues, optionally in the DLL."""
from hashlib import sha256
from pathlib import Path
import json
import re
import sys
import wave

import numpy as np

from foley import HERE, OUT, TAKES, source


def verify():
    bank = json.loads((HERE / 'Foley/Bank.json').read_text())
    used = set().union(*(info['takes'] for info in bank.values()))
    for name in used:
        source(name)
    assert {p.stem for p in TAKES.glob('*.wav')} == {n for n in used if not n.startswith('@')}
    mod = HERE.parent / 'Mod'
    assembly = (mod/'bin/Release/netstandard2.1/StarlightCabaret.dll').read_bytes() if '--built' in sys.argv else None
    for path in mod.glob('*.cs'):
        code = path.read_text()
        for name in re.findall(r'EventFoley\.Effect\("([^"]+)"(?!\+)',code):
            assert 'foley-'+name in bank, (path,name)
        if path.name not in ('EventFoley.cs','ScreenVideo.cs'):
            assert 'AudioClip.Create(' not in code, path
    pitches = {}
    for prefix,start,notes in [
        ('winter-room-pipe',1,[523,587,659,784,880]),
        ('foley-beep',0,[523,659,784,1046]),
        ('foley-belfry',0,[440,494,554,659,740,880,988,1109])
    ]:
        pitches.update({prefix+str(i):hz for i,hz in enumerate(notes,start)})
    assert set(pitches) <= bank.keys()
    assert {p.stem for p in OUT.glob('foley-*.wav')} == {k for k in bank if k.startswith('foley-')}
    for key,info in bank.items():
        path = OUT/(key+'.wav')
        data = path.read_bytes()
        assert sha256(data).hexdigest() == info['sha256'], key
        if assembly:
            assert data in assembly, key
        with wave.open(str(path)) as f:
            rate = f.getframerate()
            assert (f.getnchannels(),f.getsampwidth()) == (1,2)
            x = np.frombuffer(f.readframes(f.getnframes()),'<i2').astype(float)
        assert 2100 < max(abs(x.min()),x.max()) < 31000, key
        assert abs(x[0])+abs(x[-1]) < 4, key
        if key=='winter-globe':
            assert len(x)==rate*12
        if key in pitches:
            sample=x[:round(.23*rate)]
            peak=np.abs(np.fft.rfft(sample*np.hanning(len(sample)),rate)).argmax()
            assert abs(peak-pitches[key])<4, (key,peak)
    print(len(bank),'cues,',len(used),'sources,',len(pitches),'pitches verified')


if __name__=='__main__':
    verify()
