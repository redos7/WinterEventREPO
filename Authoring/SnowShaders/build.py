"""Bake the snow's Windows/D3D11 bundle (2.25 drifts-b): the Snow surface shader, the Spindrift particle shader and the
wind-ripple normal map (Unity AI PATINA, 512 px), with the game's Unity version (6000.3.28f1) and Windows support.
usage: python3 build.py [--editor /path/to/Unity.app] [--work scratch-dir]"""
import argparse, hashlib, json, shutil, subprocess, tempfile
from pathlib import Path
source = Path(__file__).resolve().parent
p = argparse.ArgumentParser(description=__doc__)
p.add_argument('--editor', type=Path, default=Path('/Users/server/unity-editors/6000.3.28f1/6000.3.28f1/Unity.app'))
p.add_argument('--work', type=Path)
a = p.parse_args()
version = '6000.3.28f1'
scratch = Path(a.work or tempfile.mkdtemp(prefix='cabaret-snow-shaders-')).resolve()
scratch.mkdir(parents=True, exist_ok=True)
marker = scratch / '.cabaret-snow-build'
if any(scratch.iterdir()) and not marker.is_file(): raise SystemExit('Choose an empty directory or a previous snow build directory')
marker.touch()
shutil.copytree(source / 'Assets', scratch / 'Assets', dirs_exist_ok=True)
for sub in ('Packages', 'ProjectSettings'): (scratch / sub).mkdir(exist_ok=True)
(scratch / 'Packages/manifest.json').write_text('{"dependencies":{"com.unity.modules.assetbundle":"1.0.0"}}')
(scratch / 'ProjectSettings/ProjectVersion.txt').write_text(f'm_EditorVersion: {version}\n')
log = scratch / 'build.log'
subprocess.run([str(a.editor / 'Contents/MacOS/Unity'), '-batchmode', '-nographics', '-quit', '-projectPath', str(scratch), '-buildTarget', 'Win64',
                '-executeMethod', 'SnowBundle.Build', '-logFile', str(log)], cwd=scratch)
text = log.read_text(errors='replace')
if 'Snow shader bundle ready: ' + version not in text:
    errs = [l for l in text.splitlines() if 'error' in l.lower() or 'Exception' in l][:25]
    raise SystemExit('Missing build result in ' + str(log) + '\n' + '\n'.join(e[:300] for e in errs))
out = source.parents[1] / 'Mod/SnowShaders'; out.mkdir(exist_ok=True)
binary = out / 'starlight-snow-d3d11'; shutil.copyfile(scratch / 'Bundles' / binary.name, binary)
h = lambda f: hashlib.sha256(f.read_bytes()).hexdigest()
inputs = [f for f in sorted((source / 'Assets').rglob('*')) if f.suffix in ('.shader', '.cginc', '.cs', '.png')]
record = {'editor': version, 'target': 'StandaloneWindows64/D3D11', 'bundle': h(binary),
          'sources': {f.relative_to(source).as_posix(): h(f) for f in inputs}}
(out / 'build.json').write_text(json.dumps(record, indent=2) + '\n')
print(binary, binary.stat().st_size)
