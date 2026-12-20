"""Stage one of three private real-time, four-guest audits on macOS."""
import argparse
import json
import os
from pathlib import Path
import re
import shutil
import signal
import subprocess as sp
import sys
import time
import zipfile


SOURCE = Path(__file__).resolve().parent
ROLES = 'ABCD'
PYTHON = sys.executable
DEFAULT_WINE = Path.home() / 'Applications/CrossOver.app/Contents/SharedSupport/CrossOver/bin/wine'


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    for flag, hint in (
        ('checkout', 'matching repository with Server/ and Mod/'),
        ('package', 'matching local mod ZIP or StarlightCabaret.dll'),
        ('adapter', 'private IPv4 loopback-only red-luxon-native executable'),
        ('game', 'clean Windows game folder with BepInEx 5 and no plugins'),
        ('work', 'short, nonexistent scratch directory on the game volume'),
    ):
        parser.add_argument('--'+flag, type=Path, required=True, help=hint)
    parser.add_argument('--wine', type=Path, default=DEFAULT_WINE)
    parser.add_argument('--bottle', default='Steam')
    parser.add_argument('--suite',choices=('r1','r2','r3','r4'),required=True)
    args = parser.parse_args()
    for key in ('checkout', 'package', 'adapter', 'game', 'work', 'wine'):
        setattr(args, key, getattr(args, key).expanduser().resolve())
    if sys.platform != 'darwin' or not __debug__:
        parser.error('Use macOS with Python assertions enabled')
    if args.work.exists() or len(os.fsencode(args.work/'run/state/bridge.sock')) >= 104:
        parser.error('Use a fresh, short work path such as /private/tmp/qa4-fresh')
    if any(src in args.work.parents for src in (args.checkout, args.game, SOURCE)):
        parser.error('Keep the work directory outside the checkout, clean game and harness')
    for path in (args.game/'REPO.exe', args.game/'winhttp.dll',
                 args.game/'BepInEx/core/BepInEx.dll', args.checkout/'Server/Cargo.lock',
                 args.checkout/'Server/luxon_main.cpp', args.checkout/'Server/data/cabaret.json',
                 args.checkout/'Mod/Grounds/terrain.json', args.checkout/'Mod/Grounds/StallCat.json', args.package, args.adapter, args.wine):
        if not path.is_file():
            parser.error(f'Missing {path}')
    if any((args.game/'BepInEx/plugins').rglob('*.dll')):
        parser.error('Use a clean game with no plugins')
    if not all(os.access(path, os.X_OK) for path in (args.wine, args.adapter)):
        parser.error('Both Wine and the test adapter need to be executable')
    return args


def write_local_settings(root):
    # The adapter uses this same app/version pair to create its persistent game.
    module = (root/'sim/luxon_main.cpp').read_text()
    for field in ('app', 'version'):
        match = re.search(r'^\s*' + field + r'\s*=\s*"([a-zA-Z0-9_.-]+)"', module, re.M)
        if not match:
            raise ValueError(f'Missing {field} in luxon_main.cpp')
        (root/'run'/('app-id' if field == 'app' else 'app-version')).write_text(match[1])
    config = 'Servers:\n'
    for i, name in enumerate(('NameServer', 'MasterServer', 'GameServer'), 42970):
        config += f'  {name}:\n    - port: {i}\n      external_address: 127.0.0.1:{i}\n'
    config += """EnableIPv6: false
MaxConnections: 260
MaxGamePeers: 61
TickTimeBudget: 5000
Regions:
  - europe
SettingsDatabase: settings.sqlite3
HTTP:
  enabled: false
  address: 127.0.0.1
  port: 5088
NoBanner: true
"""
    (root/'config.yml').write_text(config)


def install_mod(package, dst):
    dst.parent.mkdir(exist_ok=True)
    if package.name == 'StarlightCabaret.dll':
        shutil.copyfile(package, dst)
    else:
        with zipfile.ZipFile(package) as archive:
            [entry] = [n for n in archive.namelist() if Path(n).name == 'StarlightCabaret.dll']
            with archive.open(entry) as src, dst.open('xb') as out:
                shutil.copyfileobj(src, out)


def stage(args):
    root = args.work
    root.mkdir(mode=0o700, parents=True)
    os.chdir(root)
    os.environ.update(AUDIT_WINE=str(args.wine), AUDIT_BOTTLE=args.bottle,
                      CARGO_TARGET_DIR=str(root/'sim/target'))
    Path('run').mkdir()
    Path('driver').mkdir()
    shutil.copyfile(args.checkout/'Authoring/UnityAudit/player.py', 'player.py')
    for name in ('players.py','relay.py','serve.py','luxon_settings.py','check_pans.py','common.py',
                 'QuestRender.cs','fixture.py','weave.py','play.py','Check.cs','LiveTrain.csproj'):
        shutil.copyfile(SOURCE/name, Path('driver')/name if name in ('LiveTrain.csproj','Check.cs') else name)
    for script in SOURCE.glob('pilot*.py'):
        shutil.copyfile(script,script.name)
    shutil.copytree(args.checkout/'Server', 'sim', ignore=shutil.ignore_patterns('target', '.git', '__pycache__'))
    Path('Mod/Grounds').mkdir(parents=True)
    for asset in ['terrain.json','StallCat.json']:
        shutil.copyfile(args.checkout/'Mod/Grounds'/asset,Path('Mod/Grounds')/asset)
    shutil.copytree('sim/data', 'data')
    shutil.copy2(args.adapter, 'adapter')
    write_local_settings(root)
    index=int(args.suite[1])
    internal=42800+10*index
    public=43800+100*index
    settings=Path("config.yml")
    config=settings.read_text().replace("5088",str(5160+index))
    adapter=Path("serve.py")
    wrapper=adapter.read_text().replace("44300",str(public)).replace("329000",str(534300+1000*index))
    for i in range(3):
        config=config.replace(str(42970+i),str(internal+i))
        wrapper=wrapper.replace(str(42850+i),str(internal+i))
    settings.write_text(config)
    adapter.write_text(wrapper)
    probe=Path("driver/Check.cs")
    probe.write_text(probe.read_text().replace("44300",str(public)).replace("42850",str(internal)))
    sp.run([PYTHON,'-B','fixture.py'],check=True)
    prior=root.parent/'r3/sim'
    if args.suite != 'r3' and (prior/'target/release/red-native-world').is_file():
        for f in Path('sim/src').rglob('*.rs'):
            assert f.read_bytes()==(prior/f.relative_to('sim')).read_bytes()
        Path("sim/target/release").mkdir(parents=True)
        shutil.copy2(prior/'target/release/red-native-world','sim/target/release')
    else:
        cached=args.checkout/'Server/target'
        if cached.is_dir():sp.run(['cp','-cR',str(cached),'sim/target'],check=True)
        sp.run(['cargo', 'build', '--offline', '--locked', '--release', '--bin', 'red-native-world'],
               cwd='sim', check=True)
    sp.run(['cp', '-cR', args.game, 'A'], check=True)
    if any(path.is_symlink() for path in Path('A').rglob('*')):
        raise ValueError('Use a self-contained clean game without symbolic links')
    plugins = Path('A/BepInEx/plugins')
    install_mod(args.package, plugins/'StarlightCabaret.dll')
    sp.run(['dotnet', 'build', 'driver/LiveTrain.csproj', '-c', 'Release', '-v:q',
            '-p:UseSharedCompilation=false', f'-p:GameRoot={root}/A'], check=True)
    shutil.copyfile('driver/bin/Release/netstandard2.1/LiveTrain.dll', plugins/'LiveTrain.dll')
    for role in ROLES[1:]:
        sp.run(['cp', '-cR', 'A', role], check=True)



if __name__=='__main__':
    stage(arguments())
