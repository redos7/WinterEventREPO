"""Verify original Unity AI receipts and the mastered sounds embedded in a packaged client."""
import argparse
import hashlib
import json
from pathlib import Path
import wave
from zipfile import ZIP_DEFLATED, ZipFile

here = Path(__file__).resolve().parent
root = here.parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('zip', type=Path)
parser.add_argument('--wav-pack', type=Path, help='Also write a standalone pack of the verified in-game sounds')
args = parser.parse_args()
spec = json.loads((here / 'cues.json').read_text())
masters = json.loads((here / 'mastering.json').read_text())['tracks']
sha = lambda b: hashlib.sha256(b).hexdigest()
with ZipFile(args.zip) as z:
    assert z.testzip() is None, 'Corrupt client ZIP'
    dll = z.read('plugins/StarlightCabaret.dll')
assert dll == (root / 'ci/plugin/StarlightCabaret.dll').read_bytes()
jobs = set()
provenance = {}
for name, cue in spec['cues'].items():
    raw = here / 'raw' / (name + '.wav')
    receipt = json.loads(raw.with_suffix('.wav.unityai.json').read_text())
    assert receipt['generator']['name'] == 'unity-ai' and receipt['modelId'] == spec['model']
    assert receipt['prompt'] == cue['prompt'] and receipt['params']['duration'] == cue['duration']
    assert receipt['params']['loop'] == cue.get('loop', False)
    assert receipt['output']['sha256'] == sha(raw.read_bytes()) == masters[name]['source_sha256']
    jobs.add(receipt['jobId'])
    mastered = root / 'Audio' / ('fx_festive_' + name + '.wav')
    audio = mastered.read_bytes()
    assert sha(audio) == masters[name]['sha256']
    assert audio in dll, 'Missing WAV in plugin: ' + name
    provenance[mastered.name] = {
        'model': receipt['modelName'], 'job': receipt['jobId'], 'asset': receipt['assetId'],
        'unity_credits_charged': receipt['pointsCost'], 'original_sha256': receipt['output']['sha256'],
        'mastered_sha256': sha(audio), 'duration_s': masters[name]['duration_s'], 'loop': cue.get('loop', False),
    }
    with wave.open(str(mastered)) as w:
        assert (w.getnchannels(), w.getsampwidth(), w.getframerate()) == (1, 2, 44100)
        assert w.getnframes() > 0 and w.getcomptype() == 'NONE'
    print(name, 'verified', round(masters[name]['duration_s'], 3), 's')
assert len(jobs) == len(spec['cues']), 'Expected a separate generation for each cue'
if args.wav_pack:
    with ZipFile(args.wav_pack, 'w', ZIP_DEFLATED) as pack:
        for name in provenance:
            pack.write(root / 'Audio' / name, name)
        pack.writestr('unity-ai-sources.json', json.dumps(provenance, indent=2) + '\n')
