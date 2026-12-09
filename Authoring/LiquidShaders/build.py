"""Bake the two Windows/D3D11 liquid shaders with a locally installed Unity editor and Windows support."""
import argparse, hashlib, json, shutil, subprocess, tempfile
from pathlib import Path

source = Path(__file__).resolve().parent
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--editor-version', default='6000.3.28f1')
parser.add_argument('--editor-path',type=Path,help='Optional path to the matching Unity executable or macOS .app')
parser.add_argument('--work', type=Path, help='Optional reusable scratch directory for Unity imports')
args = parser.parse_args()
scratch = Path(args.work or tempfile.mkdtemp(prefix='cabaret-shader-build-')).resolve()
if scratch == source or source in scratch.parents or scratch in source.parents:
    raise SystemExit('Use a separate scratch project')
scratch.mkdir(parents=True,exist_ok=True)
marker=scratch/'.cabaret-shader-build'
if any(scratch.iterdir()) and not marker.is_file():
    raise SystemExit('Choose an empty directory or a previous liquid shader build directory')
marker.touch()
shutil.copytree(source/'Assets',scratch/'Assets',dirs_exist_ok=True)
for sub in ('Packages','ProjectSettings'): (scratch/sub).mkdir(exist_ok=True)
(scratch/'Packages/manifest.json').write_text('{"dependencies":{"com.unity.modules.assetbundle":"1.0.0"}}')
(scratch/'ProjectSettings/ProjectVersion.txt').write_text(f'm_EditorVersion: {args.editor_version}\n')
if args.editor_path:
    path=args.editor_path.resolve()
    # The Unity CLI expects the application bundle on macOS, even if the user supplied its executable.
    path=next((p for p in (path,*path.parents) if p.suffix=='.app'),path)
    editor=['--editor-path',str(path)]
else:
    editor=['--editor-version',args.editor_version]
cmd=['unity','run',str(scratch),*editor,'--timeout','360','--','-nographics','-buildTarget','Win64','-executeMethod','LiquidBundle.Build','-logFile',str(scratch/'build.log')]
subprocess.run(cmd,check=True,cwd=scratch)
log=(scratch/'build.log').read_text()
if 'Liquid shader bundle ready: '+args.editor_version not in log: raise SystemExit('Missing build result in '+str(scratch/'build.log'))
out=source.parents[1]/'Mod/LiquidShaders'
out.mkdir(exist_ok=True)
binary=out/'starlight-liquid-d3d11'; shutil.copyfile(scratch/'Bundles'/binary.name,binary)
hash_file=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
inputs=[p for p in sorted((source/'Assets').rglob('*')) if p.suffix in ('.shader','.cginc','.cs','.meta')]
record={'editor':args.editor_version,'target':'StandaloneWindows64/D3D11','bundle':hash_file(binary),
        'sources':{p.relative_to(source).as_posix():hash_file(scratch/p.relative_to(source)) for p in inputs}}
(out/'build.json').write_text(json.dumps(record,indent=2)+'\n')
print(binary,binary.stat().st_size)
