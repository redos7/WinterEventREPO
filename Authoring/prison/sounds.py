"""The mine's recordings from their takes: trimmed, brought to one loudness, 16-bit mono.  python3 Authoring/prison/sounds.py"""
import pathlib, re, subprocess
ROOT = pathlib.Path(__file__).resolve().parents[2]; TAKES = ROOT / 'Authoring/Foley/Takes'; FF = '/opt/homebrew/bin/ffmpeg'
# name: (from, to) in seconds of the take, and the loudness wanted (LUFS)
CUTS = dict(coal=(.034, .73, -21), heavy=(.030, 1.2, -20), stone=(.004, .75, -21), chute=(.055, 2.5, -20), hopper=(.195, 1.1, -21), keys=(.13, 1.5, -22), step=(.012, .5, -21),
            jaw=(.030, .5, -21), squeak=(.03, .90, -22), pipe=(.004, 1.72, -21), mug=(.13, 1.2, -21), drip=(.028, .6, -24), air=(0, 99, -32))
CUTS['break'] = (.028, 1.45, -20)


def loud(path):
    told = subprocess.run([FF, '-hide_banner', '-i', path, '-af', 'ebur128=peak=sample', '-f', 'null', '-'], capture_output=True, text=True).stderr
    return float(re.findall(r'I:\s+(-?[\d.]+) LUFS', told)[-1]), float(re.findall(r'Peak:\s+(-?[\d.]+) dBFS', told)[-1])


for name, (start, end, want) in sorted(CUTS.items()):
    take, out = TAKES / f'prison-{name}.wav', ROOT / f'Audio/foley-prison-{name}.wav'
    level, peak = loud(take)
    gain = min(want - level, 4 - peak)
    chain = f'atrim={start}:{end},asetpts=PTS-STARTPTS,volume={gain:.1f}dB,alimiter=limit=0.89:attack=1:release=30:level=0' + ('' if name == 'air' else f',afade=t=out:st={end - start - .1:.3f}:d=0.1')
    subprocess.run([FF, '-y', '-loglevel', 'error', '-i', take, '-af', chain, '-ac', '1', '-ar', '44100', '-c:a', 'pcm_s16le', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', out], check=True)
    print(f'{name:7} {level:6.1f} -> {loud(out)[0]:6.1f} LUFS, peak {loud(out)[1]:5.1f}, {out.stat().st_size // 1024} kB')
