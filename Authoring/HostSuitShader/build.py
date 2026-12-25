"""The surfaces of the host's four suits.

build.py bundle                    the D3D11 bundle, into Mod/HostSuits
build.py look 1,2 turn,close,night,run   offline pictures (needs the rig dump and Pillow)

HOST_SCRATCH: a folder outside the repository for the Unity project; UNITY: the editor; HOST_RIG: rig.json.
"""
import fcntl, hashlib, json, os, shutil, struct, subprocess, sys, time
from pathlib import Path
import numpy as np
W = Path(__file__).resolve().parents[2]
P = Path(os.environ['HOST_SCRATCH']) / 'look'
D, O = P / 'data', P / 'out'
U = os.environ.get('UNITY', '/Users/server/unity-editors/6000.3.28f1/6000.3.28f1/Unity.app/Contents/MacOS/Unity')
for d in (P / 'Assets/Editor', P / 'Packages', P / 'ProjectSettings', D, O):
    d.mkdir(parents=True, exist_ok=True)
one = open(P / 'lock', 'w')
fcntl.flock(one, fcntl.LOCK_EX)          # one Unity at a time in this project
(P / 'Packages/manifest.json').write_text('{"dependencies":{"com.unity.modules.assetbundle":"1.0.0","com.unity.modules.imageconversion":"1.0.0","com.unity.modules.jsonserialize":"1.0.0","com.unity.modules.physics":"1.0.0"}}')
subprocess.run(['rsync', '-a', str(W / 'Authoring/HostSuitShader/Assets') + '/', str(P / 'Assets') + '/'], check=True)
shutil.copy(W / 'Authoring/FineryKinShader/Assets/Kin.cginc', P / 'Assets/Kin.cginc')
shutil.copy(W / 'Mod/FineryModel.cs', P / 'Assets/Editor/FineryModel.cs')
what = sys.argv[1]
if what != 'bundle':
    shutil.rmtree(P / 'Assets/Tex', ignore_errors=True)
if what == 'bundle' and (W / 'Authoring/HostSuitShader/Tex').exists():
    subprocess.run(['rsync', '-a', '--delete', '--exclude', '*.meta', str(W / 'Authoring/HostSuitShader/Tex') + '/', str(P / 'Assets/Tex') + '/'], check=True)
if what == 'look':
    for k in sys.argv[2].split(','):
        shutil.copy(W / f'Mod/HostSuits/suit{k}.bin', D)
        for n in ('albedo', 'normal', 'mask', 'glow'):
            f = W / f'Authoring/HostSuitShader/Tex/suit{k}_{n}.png'
            (D / f.name).unlink(missing_ok=True)
            if f.exists():
                shutil.copy(f, D)
    if not (D / 'rig-flat.json').exists():
        r = json.load(open(os.environ['HOST_RIG']))
        f = lambda a: np.array(a, float).round(6).ravel().tolist()
        ms = [dict(mesh=m['mesh'], active=m['active'], v=f(m['v']), n=f(m['n']), uv=[], tri=m['tri'], m=f(m['M'])) for m in r['meshes'] if 'grabber' not in m['mesh'] and 'shadow' not in m['mesh']]
        seen = {}
        for s in r['sockets']:
            seen.setdefault(s['name'], s)
        json.dump(dict(meshes=ms, sockets=[dict(name=s['name'], m=f(s['M'])) for s in seen.values()]), open(D / 'rig-flat.json', 'w'))
log = P / 'log.txt'
log.unlink(missing_ok=True)
t = time.time()
a = [U, '-batchmode', '-quit', '-projectPath', str(P), '-logFile', str(log)] + (['-nographics', '-buildTarget', 'Win64', '-executeMethod', 'HostLook.Bundle'] if what == 'bundle' else ['-executeMethod', 'HostLook.Look'])
for again in range(4):
    r = subprocess.run(a, env=dict(os.environ, FINERY_OUT=str(O), FINERY_DATA=str(D), FINERY_KINDS=sys.argv[2] if what == 'look' else '', FINERY_SHOTS=sys.argv[3] if len(sys.argv) > 3 else 'turn'), timeout=int(os.environ.get('HOST_TIMEOUT', 5400)))
    # On a busy machine the editor's own package server can be too slow to answer: not our fault, once more.
    if r.returncode == 0 or 'Unity Package Manager' not in log.read_text(errors='replace')[-3000:]:
        break
s = log.read_text(errors='replace').splitlines()
for q in [x for x in s if 'error CS' in x or 'SHADER' in x or 'Exception' in x or 'Shader error' in x or 'atal error' in x or 'compilation errors' in x][:16]:
    print(q[:260])
good = any('look done' in x or 'Finery built' in x for x in s) and r.returncode == 0
print('done' if good else 'NOT DONE', round(time.time() - t), 's')
if what == 'bundle' and good:
    to = W / 'Mod/HostSuits/host-suits-d3d11'
    shutil.copy(P / 'Bundles/host-suits-d3d11', to)
    print(to.stat().st_size, 'bytes')
    for f in sorted((P / 'Bundles').glob('tex-?')):
        shutil.copy(f, W / 'Mod/HostSuits' / f.name)
        print(f.name, f.stat().st_size, 'bytes')
    # What it was baked from: ci/package.py refuses to package anything else.
    sha = lambda f: hashlib.sha256(f.read_bytes()).hexdigest()
    src = W / 'Authoring/HostSuitShader'
    json.dump(dict(editor='6000.3.28f1', target='Windows/D3D11',
                   sources={f.relative_to(src).as_posix(): sha(f) for g in ('Assets/*.shader', 'Assets/*.cginc', 'Assets/Editor/*.cs', 'Tex/*.png') for f in sorted(src.glob(g))},
                   bundles={f.name: sha(f) for f in [to] + sorted((W / 'Mod/HostSuits').glob('tex-?'))}), open(W / 'Mod/HostSuits/build.json', 'w'), indent=1)
sys.exit(0 if good else 1)
