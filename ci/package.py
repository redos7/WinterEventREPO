"""Run with --build to refresh the distributable DLL on a machine with R.E.P.O. installed."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import xml.etree.ElementTree as ET
from zipfile import ZIP_DEFLATED, ZipFile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--build', action='store_true')
args = parser.parse_args()
mod = Path('Mod')
project = mod / 'StarlightCabaret.csproj'
version = json.loads((mod / 'manifest.json').read_text())['version_number']
if not re.fullmatch(r'\d+\.\d+\.\d+', version) or version != ET.parse(project).findtext('.//Version'):
    raise SystemExit('Manifest and project must specify the same numeric release version')

dll = Path('ci/plugin/StarlightCabaret.dll')
record = dll.with_name('inputs.json')
if args.build:
    subprocess.run(['dotnet', 'build', str(project), '-c', 'Release', '--no-incremental', '-p:UseSharedCompilation=false'], check=True)
    shutil.copyfile(mod / 'bin/Release/netstandard2.1' / dll.name, dll)

sources = [p for p in mod.rglob('*.cs') if not {'bin', 'obj'}.intersection(p.parts)]
join_art = [*mod.joinpath("StageProps").glob("*.glb"), *mod.joinpath("Drinks").glob("*.glb"), *mod.joinpath("SkyArt").glob("*.png"), *mod.joinpath("TreeDecor").glob("*.glb"), *mod.joinpath("Grounds").glob("*.glb"), mod / "Grounds/layout.json", mod / "Venue/extras.json", *mod.joinpath('JoinArt').glob('*.png'), *mod.joinpath('JoinArt').glob('*.wav')]
loading_sprites = ('Foreground', 'Midground', 'Background', 'Engine', 'Wagon', 'Wheel', 'CarryingWheel', 'SideRod', 'Steam', 'Track', 'DepotDoor', 'DepotInterior', 'Forest',
                   'ClockHand', 'HallDoor', 'SashLight', 'Glow', 'Firework')
loading_art = [mod / 'LoadingArt' / (name + '.png') for name in loading_sprites]
inputs = sorted([project, dll, *mod.joinpath("FireArt").glob("*.png"), *join_art, *loading_art, Path('Map/StarlightCabaret.glb'), Path('Map/QuestWing.glb'), *Path('Map').glob('QuestWing2.glb'), Path('Mod/Quest/wing.json'), *Path('Audio').glob('*.wav'), *Path('Players/Christmas').glob('*.glb'), Path('Players/Christmas/SkinPortraits.png'), *sources])
hashes = {p.as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in inputs}
if args.build:
    record.write_text(json.dumps(hashes, indent=2) + '\n')
elif json.loads(record.read_text()) != hashes:
    raise SystemExit('Build inputs changed. Run python3 ci/package.py --build and commit ci/plugin.')

out = Path('dist')
out.mkdir(exist_ok=True)
with ZipFile(out / f'StarlightCabaret-{version}.zip', 'w', ZIP_DEFLATED) as archive:
    for name in ('README.md', 'manifest.json', 'icon.png'):
        archive.write(mod / name, name)
    archive.write(dll, 'plugins/' + dll.name)
print(f'version={version}')
