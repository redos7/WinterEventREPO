"""Bake the lettering's three Windows/D3D11 shaders (text, boards, glow) with the game's Unity version (6000.3.28f1) and Windows support.
The text shader is TextMeshPro's own Distance Field shader with the lettering's effects added (make_text_shader.py); its TMP sources
are taken from the editor's TMP Essential Resources at build time, not kept here.
usage: python3 build.py [--editor /path/to/Unity.app] [--work scratch-dir]"""
import argparse, hashlib, json, shutil, subprocess, tarfile, tempfile
from pathlib import Path
source = Path(__file__).resolve().parent
p = argparse.ArgumentParser(description=__doc__)
p.add_argument('--editor', type=Path, default=Path('/Users/server/unity-editors/6000.3.28f1/6000.3.28f1/Unity.app'))
p.add_argument('--work', type=Path)
a = p.parse_args()
version = '6000.3.28f1'
scratch = Path(a.work or tempfile.mkdtemp(prefix='cabaret-lettering-shaders-')).resolve()
scratch.mkdir(parents=True, exist_ok=True)
marker = scratch / '.cabaret-lettering-build'
if any(scratch.iterdir()) and not marker.is_file(): raise SystemExit('Choose an empty directory or a previous lettering build directory')
marker.touch()
shutil.copytree(source / 'Assets', scratch / 'Assets', dirs_exist_ok=True)
for sub in ('Packages', 'ProjectSettings'): (scratch / sub).mkdir(exist_ok=True)
(scratch / 'Packages/manifest.json').write_text('{"dependencies":{"com.unity.modules.assetbundle":"1.0.0"}}')
(scratch / 'ProjectSettings/ProjectVersion.txt').write_text(f'm_EditorVersion: {version}\n')
# TMP's shader sources from the editor's own package
pkg = a.editor / 'Contents/Resources/PackageManager/BuiltInPackages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage'
tmp = scratch / 'tmp-src'; tmp.mkdir(exist_ok=True)
with tarfile.open(pkg) as t:
    paths = {m.name.split('/')[0]: None for m in t.getmembers()}
    for m in t.getmembers():
        if m.name.endswith('/pathname'):
            name = t.extractfile(m).read().decode().splitlines()[0]
            base = Path(name).name
            if base in ('TMP_SDF.shader', 'TMPro.cginc', 'TMPro_Properties.cginc'):
                data = t.extractfile(m.name.rsplit('/', 1)[0] + '/asset').read()
                (tmp / base).write_bytes(data)
for inc in ('TMPro.cginc', 'TMPro_Properties.cginc'): shutil.copyfile(tmp / inc, scratch / 'Assets' / inc)
subprocess.run(['python3', str(source / 'make_text_shader.py'), str(tmp / 'TMP_SDF.shader'), str(scratch / 'Assets')], check=True)
unity = a.editor / 'Contents/MacOS/Unity'
log = scratch / 'build.log'
subprocess.run([str(unity), '-batchmode', '-nographics', '-quit', '-projectPath', str(scratch), '-buildTarget', 'Win64',
                '-executeMethod', 'LetteringBundle.Build', '-logFile', str(log)], cwd=scratch)
text = log.read_text(errors='replace')
if 'Lettering shader bundle ready: ' + version not in text:
    errs = [l for l in text.splitlines() if 'error' in l.lower() or 'Exception' in l][:25]
    raise SystemExit('Missing build result in ' + str(log) + '\n' + '\n'.join(e[:300] for e in errs))
out = source.parents[1] / 'Mod/LetteringShaders'; out.mkdir(exist_ok=True)
binary = out / 'starlight-lettering-d3d11'; shutil.copyfile(scratch / 'Bundles' / binary.name, binary)
h = lambda f: hashlib.sha256(f.read_bytes()).hexdigest()
inputs = [f for f in sorted((source / 'Assets').rglob('*')) if f.suffix in ('.shader', '.cginc', '.cs')] + [source / 'make_text_shader.py']
record = {'editor': version, 'target': 'StandaloneWindows64/D3D11', 'bundle': h(binary), 'tmp_sdf_source': h(tmp / 'TMP_SDF.shader'),
          'sources': {f.relative_to(source).as_posix(): h(f) for f in inputs}}
(out / 'build.json').write_text(json.dumps(record, indent=2) + '\n')
print(binary, binary.stat().st_size)
