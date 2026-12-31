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
# (2.29 rc) One packaging path, two flavours of the same DLL:
#   site         dist/StarlightCabaret-<ver>.zip — as before, plus plugins/StarlightCabaret.server.json (host from SITE_SERVER_HOST),
#                so the operator's own download joins his server with no cfg edits;
#   thunderstore dist/thunderstore/StarlightCabaret-<ver>.zip — neutral: no server, English README, CHANGELOG, no sidecar.
parser.add_argument('--flavour', choices=('site', 'thunderstore', 'all'), default='all')
args = parser.parse_args()
mod = Path('Mod')
project = mod / 'StarlightCabaret.csproj'
version = json.loads((mod / 'manifest.json').read_text())['version_number']
if not re.fullmatch(r'\d+\.\d+\.\d+', version) or version != ET.parse(project).findtext('.//Version'):
    raise SystemExit('Manifest and project must specify the same numeric release version')

dll = Path('ci/plugin/StarlightCabaret.dll')
record = dll.with_name('inputs.json')
# (2.28.0) The DLL passed GitHub's 100 MB file limit: it is committed as 45 MB parts and joined here (the joined file is ignored
# by git). The joined bytes are checked against inputs.json below like the DLL itself was.
PART = 45 * 1024 * 1024
parts = sorted(dll.parent.glob(dll.name + '.part*'))
if not args.build and parts:
    dll.write_bytes(b''.join(p.read_bytes() for p in parts))
# Verify the embedded renderer was baked from the shaders in this checkout, even on CI hosts
# without Unity. Rebuilding only the C# DLL must not bless a stale GPU program.
fire_src = Path('Authoring/Bonfire')
fire_bundle = mod / 'Bonfire/bonfire-d3d11'
fire_record = fire_bundle.with_name('build.json')
fire = json.loads(fire_record.read_text())
if (fire.get('editor') != '6000.3.28f1' or fire.get('target') != 'Windows/D3D11' or
    fire['bundle'] != hashlib.sha256(fire_bundle.read_bytes()).hexdigest() or
    fire['sources'] != {p.relative_to(fire_src).as_posix():hashlib.sha256(p.read_bytes()).hexdigest()
                        for p in (fire_src/'Assets').rglob('*') if p.is_file()}):
    raise SystemExit('Rebuild the bonfire shader with Authoring/Bonfire/build.py.')
suit_src = Path('Authoring/HostSuitShader')
suit_out = mod / 'HostSuits'
suits = json.loads((suit_out / 'build.json').read_text())
if (suits.get('editor') != '6000.3.28f1' or suits.get('target') != 'Windows/D3D11' or
    suits['sources'] != {p.relative_to(suit_src).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
                         for g in ('Assets/*.shader', 'Assets/*.cginc', 'Assets/Editor/*.cs', 'Tex/*.png') for p in suit_src.glob(g)} or
    suits['bundles'] != {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in [suit_out / 'host-suits-d3d11', *suit_out.glob('tex-?')]}):
    raise SystemExit("Rebuild the host's suits with Authoring/HostSuitShader/build.py bundle.")
shader_src = Path('Authoring/FestiveShaders')
bundle = mod / 'FestiveShaders/starlight-festive-d3d11'
bake_record = bundle.with_name('build.json')
bake = json.loads(bake_record.read_text())
if bake.get('editor') != '6000.3.28f1' or bake.get('target') != 'StandaloneWindows64/D3D11':
    raise SystemExit('Bake with the R.E.P.O. 0.5.4 editor (6000.3.28f1) and Windows Direct3D 11 target.')
shader_inputs = sorted(p for p in (shader_src/'Assets').rglob('*') if p.suffix in ('.shader','.cginc','.cs','.meta'))
if (bake['bundle'] != hashlib.sha256(bundle.read_bytes()).hexdigest() or
    bake['sources'] != {p.relative_to(shader_src).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in shader_inputs}):
    raise SystemExit('Shader build is stale. Run python3 Authoring/FestiveShaders/build.py before packaging.')
sky_src = Path('Authoring/LibrarySky')
sky_bundle = mod / 'LibrarySky/library-sky'
sky_record = sky_bundle.with_name('build.json')
sky = json.loads(sky_record.read_text())
sky_inputs = [p for p in (sky_src/'Assets').rglob('*') if p.suffix in ('.shader', '.cginc', '.cs')]
if (sky.get('editor') != '6000.3.28f1' or sky.get('target') != 'Windows/D3D11' or sky['bundle'] != hashlib.sha256(sky_bundle.read_bytes()).hexdigest() or
    sky['sources'] != {p.relative_to(sky_src).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in sky_inputs}):
    raise SystemExit('Library sky is stale. Run python3 Authoring/LibrarySky/build.py before packaging.')
# The lettering's shaders (2.25 signs): the same rule for their own bundle (Authoring/LetteringShaders/build.py).
letter_src = Path('Authoring/LetteringShaders'); letter_bundle = mod / 'LetteringShaders/starlight-lettering-d3d11'
letter_bake = json.loads(letter_bundle.with_name('build.json').read_text())
letter_inputs = sorted(p for p in (letter_src/'Assets').rglob('*') if p.suffix in ('.shader','.cginc','.cs')) + [letter_src/'make_text_shader.py']
if (letter_bake.get('editor') != '6000.3.28f1' or letter_bake['bundle'] != hashlib.sha256(letter_bundle.read_bytes()).hexdigest() or
    letter_bake['sources'] != {p.relative_to(letter_src).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in letter_inputs}):
    raise SystemExit('Lettering shader build is stale. Run python3 Authoring/LetteringShaders/build.py before packaging.')
# (2.37) The New Year's pieces, one rule for all: a bundle is packed only if it was baked from the shaders in this checkout.
new_year = {'Goods': 'Goods', 'StallShow': 'StallShow', 'Fireworks': 'GuestFireworks', 'GuideStar': 'GuideStar', 'GreatTree': 'GreatTree', 'Fox': 'fox', 'LiquidShaders': 'LiquidShaders'}
for folder, source in new_year.items():
    bake = json.loads((mod / folder / 'build.json').read_text())
    def fresh(name, digest):
        beside = Path('Authoring') / source
        return any(p.is_file() and hashlib.sha256(p.read_bytes()).hexdigest() == digest for p in (beside / name, beside / 'Shaders' / name))
    if (bake.get('editor') != '6000.3.28f1' or not all(fresh(n, d) for n, d in bake['sources'].items()) or
        not any(hashlib.sha256(p.read_bytes()).hexdigest() == bake['bundle'] for p in (mod / folder).iterdir() if p.is_file())):
        raise SystemExit(f'Mod/{folder}: the shader bundle is stale. Rebuild it with Authoring/{source}/build.py.')
if args.build:
    subprocess.run(['dotnet', 'build', str(project), '-c', 'Release', '--no-incremental', '-p:UseSharedCompilation=false'], check=True)
    shutil.copyfile(mod / 'bin/Release/netstandard2.1' / dll.name, dll)
    for p in parts: p.unlink()
    data = dll.read_bytes()
    for i in range(0, len(data), PART): dll.with_name(f'{dll.name}.part{i // PART:02d}').write_bytes(data[i:i + PART])

sources = [p for p in mod.rglob('*.cs') if not {'bin', 'obj'}.intersection(p.parts)]
join_art = [*mod.joinpath("StageProps").glob("*.glb"), *mod.joinpath("Drinks").glob("*.glb"), *mod.joinpath("SkyArt").glob("*.png"), *mod.joinpath("TreeDecor").glob("*.glb"), *mod.joinpath("Grounds").glob("*.glb"), mod / "Grounds/layout.json", mod / "Grounds/StallCat.json", mod / "Venue/extras.json", mod / "Venue/rooms.json", *mod.joinpath('JoinArt').glob('*.png'), *mod.joinpath('JoinArt').glob('*.wav')]
loading_sprites = ('Foreground', 'Midground', 'Background', 'Engine', 'Wagon', 'Wheel', 'CarryingWheel', 'SideRod', 'Steam', 'Track', 'DepotDoor', 'DepotInterior', 'Forest',
                   'ClockHand', 'HallDoor', 'SashLight', 'Glow', 'Firework')
loading_art = [*(mod / 'LoadingArt' / (name + '.png') for name in loading_sprites), *mod.joinpath('NoticeArt').glob('*.png')]
inputs = sorted([project, dll, fire_bundle, fire_record, sky_bundle, sky_record, bundle, bake_record, letter_bundle, letter_bundle.with_name("build.json"), *mod.joinpath("FestiveSurfaces").glob("*.png"), *mod.joinpath("FireArt").glob("*.png"), *mod.joinpath("FestiveFonts").glob("*.ttf"), mod / "FestiveFonts/LICENSES.txt", *join_art, *loading_art, Path('Map/StarlightCabaret.glb'), Path('Map/QuestWing.glb'), *Path('Map').glob('QuestWing2.glb'), Path('Mod/Quest/wing.json'), Path('Mod/Quest/stationmaster.bin'), mod / 'Lang/strings.json', *Path('Audio').glob('*.wav'), *Path('Players/Christmas').glob('*.glb'), Path('Players/Christmas/SkinPortraits.png'), *sources])
inputs.extend(mod / 'Grounds' / name for name in ('terrain.json', 'crawlway.json', 'snowmask.png', 'tunnel.json', 'TunnelWood.png'))
inputs.extend(mod / 'Places' / name for name in ('places.json','KuzmaAndVarya.jpg','songbird.bin','winterplaces.bin','moondoor.bin','dawn.bin','dawn-bird.bin','midnight.bin'))
inputs.extend([Path('Server/data/dawn.json'), mod / 'Finery/kin5.bin', mod / 'Finery/portrait5.png', mod / 'Finery/kin6.bin', mod / 'Finery/portrait6.png'])
clock_src = Path('Authoring/Midnight')
clock_bundle = mod / 'Midnight/midnight-d3d11'
clock_record = clock_bundle.with_name('build.json')
clock = json.loads(clock_record.read_text())
if (clock['editor'] != '6000.3.28f1' or clock['target'] != 'Windows/D3D11' or
    clock['bundle'] != hashlib.sha256(clock_bundle.read_bytes()).hexdigest() or
    clock['sources'] != {p.relative_to(clock_src).as_posix():hashlib.sha256(p.read_bytes()).hexdigest()
                         for p in (clock_src/'Assets').rglob('*') if p.is_file()}):
    raise SystemExit('Rebuild the clock square and uniform shaders with Authoring/Midnight/build.py.')
inputs.extend([clock_bundle, clock_record])
inputs.append(Path('Server/data/snow_roofs.json'))
inputs.append(Path('Server/data/library.json'))
inputs.append(Path('Server/data/library_stairs.json'))
inputs.append(Path('Server/data/clock_tunnel.json'))
inputs.append(Path('Server/data/hour_workshop.json'))
inputs.extend([*Path('Map').glob('Prison*.glb'), Path('Server/data/prison_escape.json'), Path('Server/data/prison_bench.json'), Path('Server/data/prison.json'), *mod.joinpath('Prison').glob('*.bin'), *mod.joinpath('Prison').glob('*.png')])
inputs.extend(p for folder in new_year for p in (mod / folder).iterdir() if p.is_file() and not p.name.startswith('.'))
inputs.extend([Path('Server/data/great_tree.json'), mod / 'Grounds/tunnel.json'])
inputs = sorted(set(inputs))
hashes = {p.as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(inputs)}
if args.build:
    record.write_text(json.dumps(hashes, indent=2) + '\n')
elif json.loads(record.read_text()) != hashes:
    raise SystemExit('Build inputs changed. Run python3 ci/package.py --build and commit ci/plugin.')

def package(out, readme, extras):
    out.mkdir(parents=True, exist_ok=True)
    with ZipFile(out / f'StarlightCabaret-{version}.zip', 'w', ZIP_DEFLATED) as archive:
        archive.write(readme, 'README.md')
        for name in ('manifest.json', 'icon.png'):
            archive.write(mod / name, name)
        archive.write(dll, 'plugins/' + dll.name)
        archive.write(mod / 'FestiveFonts/LICENSES.txt', 'LICENSES-fonts.txt')
        # (2.29) MIT licence and notices from the repository root (identical to main's), asset provenance / AI disclosure.
        for source, name in ((Path('LICENSE'), 'LICENSE'), (Path('THIRD_PARTY_NOTICES.md'), 'THIRD_PARTY_NOTICES.md'), (mod / 'ASSETS.md', 'ASSETS.md')):
            if not source.exists(): raise SystemExit(f'{source} missing')
            archive.write(source, name)
        for source, name in extras:
            archive.write(source, name)

if args.flavour in ('site', 'all'):
    # The site's server address is not kept in the repository: CI passes it as the repository variable
    # SITE_SERVER_HOST (and optional SITE_SERVER_PORT); locally SITE_SERVER_FILE may name a JSON file outside the repo
    # with the shape of ci/site-server.example.json. Placeholder hosts are refused so a neutral build never ships as "site".
    import os
    if os.environ.get('SITE_SERVER_FILE'):
        server = json.loads(Path(os.environ['SITE_SERVER_FILE']).read_text())
    else:
        server = dict(json.loads(Path('ci/site-server.example.json').read_text()), host=os.environ.get('SITE_SERVER_HOST', ''))
        if os.environ.get('SITE_SERVER_PORT'): server['port'] = int(os.environ['SITE_SERVER_PORT'])
    host = str(server.get('host', '')).strip().lower().rstrip('.')
    if not host or host.split('.')[-1] in ('example', 'test', 'invalid', 'localhost') or not 1 <= int(server.get('port', 27000)) <= 65533:
        raise SystemExit('site flavour: set SITE_SERVER_HOST (CI: repository variable) or SITE_SERVER_FILE; a real host and a port 1-65533')
    sidecar = Path('dist/site-server.json'); sidecar.parent.mkdir(parents=True, exist_ok=True)
    sidecar.write_text(json.dumps(server, indent=2) + '\n')
    package(Path('dist'), mod / 'README.md', [(sidecar, 'plugins/StarlightCabaret.server.json')])
# Thunderstore refuses a package whose README.md or CHANGELOG.md is longer than this (characters; its validation/markdown.py). Ours passed
# that with 2.34.9x: its zip carries the newest versions, whole ones, and the address of the rest. The file in the repository stays complete.
THUNDERSTORE_TEXT = 100_000
def thunderstore_changelog(text, most=THUNDERSTORE_TEXT - 5_000):
    if len(text) <= most:
        return text
    head, *versions = re.split(r'(?m)^(?=## )', text)
    rest = '## Older versions\n\n[The whole changelog](https://github.com/redos7/WinterEventREPO/blob/main/Mod/CHANGELOG.md)\n'
    kept = head
    for version in versions:
        if len(kept) + len(version) + len(rest) > most:
            break
        kept += version
    if kept == head:
        raise SystemExit('Mod/CHANGELOG.md: the newest version alone is too long for Thunderstore')
    return kept + rest
if args.flavour in ('thunderstore', 'all'):
    page = (mod / 'THUNDERSTORE_README.md').read_text(encoding='utf-8')
    if len(page) > THUNDERSTORE_TEXT or 'GIFS_COMMIT' in page and args.flavour == 'thunderstore':
        raise SystemExit('Mod/THUNDERSTORE_README.md: too long, or the commit of its pictures is not set (python3 ci/readme_gifs.py)')
    if len(json.loads((mod / 'manifest.json').read_text(encoding='utf-8'))['description']) > 250:
        raise SystemExit('Mod/manifest.json: Thunderstore allows 250 characters of description')
    news = Path('dist/thunderstore-changelog.md'); news.parent.mkdir(parents=True, exist_ok=True)
    news.write_text(thunderstore_changelog((mod / 'CHANGELOG.md').read_text(encoding='utf-8')), encoding='utf-8')
    package(Path('dist/thunderstore'), mod / 'THUNDERSTORE_README.md', [(news, 'CHANGELOG.md')])
print(f'version={version}')
