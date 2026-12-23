"""Build the standalone still water bundle with Windows support in an isolated Unity project."""
import argparse, json, hashlib, tempfile, shutil, subprocess
from pathlib import Path
parser = argparse.ArgumentParser()
parser.add_argument('editor',type=Path,help='Unity editor executable')
args=parser.parse_args()
source=Path(__file__).resolve().parent
out=source.parents[1]/'Mod/StillWater'
work=Path(tempfile.mkdtemp(prefix='still-water-'))
shutil.copytree(source/'Assets',work/'Assets')
(work/'Packages').mkdir()
(work/'Packages/manifest.json').write_text('{"dependencies":{"com.unity.modules.assetbundle":"1.0.0"}}')
(work/'ProjectSettings').mkdir()
print(work,flush=True)
subprocess.run([str(args.editor.resolve()),'-batchmode','-quit','-nographics','-projectPath',str(work),
    '-buildTarget','Win64','-executeMethod','BuildWater.Build','-logFile',str(work/'build.log')],check=True)
version=(work/'build.log').read_text().split('Still water built ')[1].splitlines()[0]
out.mkdir(parents=True,exist_ok=True)
binary=out/'still-water'
shutil.copyfile(work/'Bundles/still-water',binary)
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
record=dict(editor=version,target='Windows/D3D11',bundle=digest(binary),
    sources={p.relative_to(source).as_posix():digest(p) for p in sorted((source/'Assets').rglob('*')) if p.is_file()})
(out/'build.json').write_text(json.dumps(record,indent=2)+'\n')
print(version,binary.stat().st_size)
