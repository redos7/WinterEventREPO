"""Shapes, sheets, stills and the shaders' bundle of the treats of the stall.
usage: python3 build.py art                     shapes and sheets into Mod/Goods
       python3 build.py look "name:room:turn[:up] ..." [--film name:room]   stills with the real shaders (needs a screen, no game running)
       python3 build.py bundle                  the Windows/D3D11 bundle into Mod/Goods
The game's Unity version, 6000.3.28f1; --editor gives its path, --work a folder that is kept between runs (it is much quicker then)."""
import argparse, hashlib, json, os, shutil, subprocess, sys, time
from pathlib import Path
here = Path(__file__).resolve().parent; mod = here.parents[1] / 'Mod'; version = '6000.3.28f1'
p = argparse.ArgumentParser(); p.add_argument('what', choices=['art', 'look', 'bundle']); p.add_argument('shots', nargs='?', default=''); p.add_argument('--film', default='')
p.add_argument('--editor', type=Path, default=Path.home() / f'unity-editors/{version}/{version}/Unity.app'); p.add_argument('--work', type=Path, default=Path('/tmp/goods-unity')); p.add_argument('--out', type=Path, default=Path('/tmp/goods-look')); a = p.parse_args()
if a.what == 'art':
    for f in ('models.py', 'sheets.py'): subprocess.run([sys.executable, str(here / f)], check=True, cwd=here)
    sys.exit()
work = a.work.resolve(); work.mkdir(parents=True, exist_ok=True); mark = work / '.goods-unity'
if any(work.iterdir()) and not mark.is_file(): raise SystemExit('Choose an empty folder or one of an earlier run')
mark.touch(); a.out.mkdir(parents=True, exist_ok=True)
for sub in ('Assets/Editor', 'Packages', 'ProjectSettings'): (work / sub).mkdir(parents=True, exist_ok=True)
for f in (here / 'Assets').rglob('*'):
    if f.is_file(): t = work / 'Assets' / f.relative_to(here / 'Assets'); (t.read_bytes() == f.read_bytes() if t.exists() else False) or shutil.copyfile(f, t)
shutil.copyfile(mod / 'GoodsModels.cs', work / 'Assets/Editor/GoodsModels.cs')
(work / 'Packages/manifest.json').write_text(json.dumps({'dependencies': {f'com.unity.modules.{m}': '1.0.0' for m in ('assetbundle', 'imageconversion', 'jsonserialize', 'physics')}}))
(work / 'ProjectSettings/ProjectVersion.txt').write_text(f'm_EditorVersion: {version}\n')
log = work / 'build.log'; log.unlink(missing_ok=True); t = time.time()
call = [str(a.editor / 'Contents/MacOS/Unity'), '-batchmode', '-quit', '-projectPath', str(work), '-logFile', str(log)]
call += ['-nographics', '-buildTarget', 'Win64', '-executeMethod', 'GoodsBundle.Build'] if a.what == 'bundle' else ['-executeMethod', 'GoodsLook.Look']
r = subprocess.run(call, cwd=work, env=dict(os.environ, GOODS_DATA=str(mod / 'Goods'), GOODS_OUT=str(a.out), GOODS_SHOTS=a.shots, GOODS_FILM=a.film))
text = log.read_text(errors='replace'); said = [l for l in text.splitlines() if 'GOODS ' in l or 'error CS' in l or 'Shader error' in l]
for l in dict.fromkeys(said): print(l[:300])
good = ('Goods bundle ready: ' + version if a.what == 'bundle' else 'goods look done') in text and r.returncode == 0
print('exit', r.returncode, 'done' if good else 'NOT DONE, see ' + str(log), round(time.time() - t), 's')
if not good: sys.exit(1)
if a.what == 'bundle':
    out = mod / 'Goods/goods-d3d11'; shutil.copyfile(work / 'Bundles/goods-d3d11', out); h = lambda f: hashlib.sha256(f.read_bytes()).hexdigest()
    sources = {f.relative_to(here).as_posix(): h(f) for f in sorted((here / 'Assets').rglob('*')) if f.suffix in ('.shader', '.cginc', '.cs')}
    (mod / 'Goods/build.json').write_text(json.dumps({'editor': version, 'target': 'StandaloneWindows64/D3D11', 'bundle': h(out), 'sources': sources}, indent=2) + '\n'); print(out, out.stat().st_size)
