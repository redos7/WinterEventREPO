"""Original soft flight strokes and the village postbox's three-address celesta."""
from pathlib import Path
import wave
import numpy as np

rate = 24000
out = Path(__file__).resolve().parents[1] / 'Audio'


def save(name, clip):
    pcm = (clip / np.max(np.abs(clip)) * 24600).astype('<i2')
    with wave.open(str(out / ('places-' + name + '.wav')), 'wb') as f:
        f.setparams((1, 2, rate, 0, 'NONE', ''))
        f.writeframes(pcm.tobytes())


def wings():
    rng = np.random.default_rng(9328)
    t = np.arange(rate * 3) / rate
    def flutter(size):
        return np.convolve(rng.normal(size=len(t)), np.hanning(size), mode='same') / np.sqrt(size)
    noise = flutter(140) - .45 * flutter(57) + .11 * flutter(16)
    clip = np.zeros_like(t)
    for i in range(8):
        a = .192 + i*.338
        clip += (np.exp(-((t-a)/.055)**2)+.42*np.exp(-((t-a-.142)/.041)**2)) * noise * (1-.091*i)
    save('wings', clip)


def starpost():
    t = np.arange(rate * 8) / rate
    clip = np.zeros_like(t)
    for i, note in enumerate([2, 9, 14, 18, 21, 26, 23, 21, 18, 14, 9, 14, 18, 21, 26]):
        s = np.maximum(t - .248*i - .115, 0)
        hz = 220*2**(note/12)
        attack = 1-np.exp(-s*140)
        for factor, weight, tail in [(1,1,1.58),(2.005,.16,2.8),(3.93,.14,5.6),(6.14,.045,8)]:
            clip += np.sin(np.pi*2*hz*factor*s)*weight*attack*np.exp(-tail*s)
        if i in (0, 4, 9, 12):
            clip += .38*np.sin(np.pi*hz*s)*(1-np.exp(-s*9))*np.exp(-s*1.5)
    save('starpost', clip * np.minimum(1, (8-t)*2))


if __name__ == '__main__':
    wings()
    starpost()
