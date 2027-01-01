"""The unique costumes' shaders for the Windows client (Mod/Finery/finery-kin-d3d11), baked in a Unity project of their own; what they were
baked from is written beside them (build-kin.json).   python build.py <Unity editor>"""
import hashlib, json, os, shutil, subprocess, sys, tempfile
from pathlib import Path
editor = Path(sys.argv[1]).resolve(); src = Path(__file__).resolve().parent; mod = src.parents[1] / 'Mod'; work = Path(tempfile.mkdtemp(prefix='kin-shaders-'))
shutil.copytree(src / 'Assets', work / 'Assets'); shutil.copy(mod / 'FineryModel.cs', work / 'Assets/Editor/FineryModel.cs'); (work / 'Packages').mkdir(); (work / 'ProjectSettings').mkdir()
(work / 'Packages/manifest.json').write_text(json.dumps(dict(dependencies={'com.unity.modules.' + m: '1.0.0' for m in ('assetbundle', 'imageconversion', 'jsonserialize', 'physics')})))
log = work / 'build.log'; print(work, flush=True)
r = subprocess.run([str(editor), '-batchmode', '-quit', '-nographics', '-projectPath', str(work), '-buildTarget', 'Win64', '-executeMethod', 'KinLook.Bundle', '-logFile', str(log)], env=dict(os.environ, FINERY_OUT=str(work)))
text = log.read_text(errors='replace'); [print(line[:300]) for line in text.splitlines() if 'error CS' in line or line.startswith('SHADER') or 'Shader error' in line]
if r.returncode or 'Finery built ' not in text or any(line.startswith('SHADER') and ' Error ' in line for line in text.splitlines()): raise SystemExit('not baked: ' + str(log))
version = text.split('Finery built ')[1].splitlines()[0]; digest = lambda p: hashlib.sha256(p.read_bytes()).hexdigest(); bundle = mod / 'Finery/finery-kin-d3d11'; shutil.copyfile(work / 'Bundles/finery-kin-d3d11', bundle)
(bundle.with_name('build-kin.json')).write_text(json.dumps(dict(editor=version, target='Windows/D3D11', bundle=digest(bundle), sources={p.relative_to(src).as_posix(): digest(p) for p in sorted((src / 'Assets').rglob('*')) if p.is_file()}), indent=2) + '\n')
print(version, bundle.stat().st_size); shutil.rmtree(work, ignore_errors=True)
