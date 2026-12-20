"""Run four room probes in disposable A–D profiles until the suite's stop cue."""
import json
import os
from pathlib import Path
import re
import signal
import subprocess
import sys
import time

from player import Player, stop_all, wait_all

folder = Path(sys.argv[1]).resolve()
wine = Path(os.environ['AUDIT_WINE'])
reports = [folder / (role + '.log') for role in 'ABCD']


def stopping():
    # The failed Unity process may never return from Application.Quit.
    # Raising here makes wait_all reap this session's own clients immediately.
    for role in 'ABCD':
        marker = folder / (role + '.failed')
        if marker.exists():
            raise RuntimeError(f'Unity client {role} failed. See {marker}')
    try:
        return json.loads((folder / 'cue').read_text()).get('name') == 'stop'
    except (FileNotFoundError, json.JSONDecodeError):
        return False


if any(p.exists() for p in reports) or stopping():
    sys.exit('Use a fresh room audit directory')
def interrupted(*_):
    raise SystemExit(1)


signal.signal(signal.SIGTERM, interrupted)
players = []
try:
    for role in 'ABCD':
        if role != 'A':
            time.sleep(4)
        directory = Path(role).resolve()
        (directory / 'check-task').write_text(os.path.relpath(folder, directory))
        command = [wine, '--bottle', os.environ['AUDIT_BOTTLE'], './REPO.exe', '-batchmode', '--winter-pair',
                   '-force-d3d11', '-screen-fullscreen', '0', '-screen-width', '640',
                   '-screen-height', '360', '-logFile', f'twin-{folder.name}-{role}.log']
        with (folder / (role + '-wine.log')).open('w') as output:
            players.append(Player(command, cwd=directory, env=dict(os.environ, WINEDLLOVERRIDES='winhttp=n,b'),
                                  stdout=output, stderr=subprocess.STDOUT))
    wait_all(players, timeout=14400, saved=stopping)
finally:
    stop_all(players)
for path in reports:
    text = path.read_text()
    if ' FAIL ' in text or not re.search(r' END \d+ \d+\n\Z', text):
        raise RuntimeError(f'Incomplete room report in {path}')
print('All four players exited normally')
