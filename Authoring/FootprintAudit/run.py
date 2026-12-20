"""Run the footprint survey in a disposable, already configured Unity player."""
from pathlib import Path
import argparse
import os
import re
import secrets
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / 'UnityAudit'))
from player import Player, wait_all


def supervise(command, game, output, *, timeout=600, quit_timeout=30):
    log = output / 'probe.log'

    def saved():
        try:
            lines = log.read_text(errors='replace').splitlines()
        except (FileNotFoundError, PermissionError):
            return False
        return 'SAVED' in lines or 'REQUEST_QUIT' in lines

    with (output / 'client.log').open('w') as console:
        child = Player(command, cwd=game, stdout=console, stderr=subprocess.STDOUT)
        elapsed = wait_all([child], timeout, saved=saved, quit_timeout=quit_timeout)

    print(f'Unity exited with status 0 after {elapsed:.1f}s')
    lines = log.read_text().splitlines()
    if lines[-3:] != ['SAVED', 'REQUEST_QUIT', 'QUITTING']:
        raise RuntimeError(f'Incomplete survey or shutdown. See {log}')
    result = next((line for line in lines if line.startswith('PROGRESS finished ')), '')
    match = re.match(r'PROGRESS finished (\d+) sites (\d+) cases', result)
    if not match or min(map(int, match.groups())) == 0:
        raise RuntimeError(f'Invalid survey counts in {log}')
    for name, count in zip(('sites.tsv', 'marks.tsv'), match.groups()):
        with (output / name).open('rb') as table:
            rows = 0
            for rows, row in enumerate(table, start=1):
                if not row.endswith(b'\n'):
                    raise RuntimeError(f'Truncated {name}')
            if rows != int(count) + 1:
                raise RuntimeError(f'Truncated {name}')
    with log.open('a') as fp:
        fp.write('DONE\n')
    print(result)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('game', type=Path, help='isolated REPO.exe directory')
    parser.add_argument('output', type=Path, help='survey directory containing prior.txt and faces.tsv')
    parser.add_argument('launcher', nargs=argparse.REMAINDER, help='optional Wine launcher and arguments')
    args = parser.parse_args()
    game, output = args.game.resolve(), args.output.resolve()
    for path in (game / 'REPO.exe', game / 'BepInEx/plugins/StarlightCabaret.dll',
                 output / 'prior.txt', output / 'faces.tsv'):
        if not path.is_file():
            parser.error(f'Missing {path}')
    for name in ('probe.log', 'client.log', 'marks.tsv', 'sites.tsv'):
        if (output / name).exists():
            parser.error(f'Use a fresh results directory to preserve {output / name}')
    subprocess.run(['dotnet', 'build', str(HERE / 'FootprintAudit.csproj'), '-c', 'Release',
                    '-p:GameRoot=' + str(game), '-p:UseSharedCompilation=false',
                    '-o', str(game / 'BepInEx/plugins')], check=True)
    log_name = 'footprints-' + secrets.token_hex(10) + '.log'
    command = [*args.launcher, './REPO.exe', '-batchmode', '-force-d3d11', '-screen-fullscreen', '0',
               '-screen-width', '1280', '-screen-height', '720', '-logFile', log_name,
               '-cabaretFootprintAudit', os.path.relpath(output, game)]
    print(f'Unity log: {game / log_name}', flush=True)
    supervise(command, game, output)


if __name__ == '__main__':
    try:
        main()
    except (RuntimeError, OSError, subprocess.SubprocessError) as error:
        sys.exit(str(error))
