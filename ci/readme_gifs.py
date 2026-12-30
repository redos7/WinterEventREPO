"""The pictures of the Thunderstore page: one place that says from which commit they are shown.

Thunderstore shows only pictures with a full public address, so Mod/THUNDERSTORE_README.md links docs/gifs/ on
raw.githubusercontent.com at one fixed commit: a later change of a file never alters a page that is already published.

  python3 ci/readme_gifs.py            sets the last commit that touched docs/gifs (commit and push the pictures first)
  python3 ci/readme_gifs.py <commit>   sets that one
  python3 ci/readme_gifs.py --check    changes nothing; says whether every picture is there and all name the same commit
  python3 ci/readme_gifs.py --online   as --check, and asks GitHub for every picture (after the push)
"""
import re
import subprocess
import sys
import urllib.request
from pathlib import Path

README = Path('Mod/THUNDERSTORE_README.md')
RAW = 'https://raw.githubusercontent.com/redos7/WinterEventREPO/'
LINK = re.compile(re.escape(RAW) + r'([^/\s)]+)/(docs/gifs/[\w.-]+)')
UNSET = 'GIFS_COMMIT'


def git(*args):
    return subprocess.run(['git', *args], capture_output=True, text=True)


def problems(text, online=False):
    found = LINK.findall(text)
    commits = sorted({c for c, _ in found})
    if not found:
        return ['no picture from docs/gifs in the README']
    if len(commits) != 1:
        return [f'the pictures come from different commits: {commits}']
    if commits[0] == UNSET:
        return [f'the commit of the pictures is not set yet ({UNSET}): push docs/gifs, then run python3 ci/readme_gifs.py']
    bad = []
    if not re.fullmatch(r'[0-9a-f]{40}', commits[0]):
        bad.append(f'not a full commit: {commits[0]}')
    for _, path in found:
        # (Unknown where the history is cut short, as on GitHub's own machines: then only --online can tell.)
        if git('cat-file', '-e', commits[0]).returncode == 0 and git('cat-file', '-e', f'{commits[0]}:{path}').returncode:
            bad.append(f'{path} is not in {commits[0][:8]}')
        if online:
            try:
                with urllib.request.urlopen(f'{RAW}{commits[0]}/{path}', timeout=30) as r:
                    kind = r.headers.get('content-type', '')
                    if kind.split(';')[0] != {'gif': 'image/gif', 'jpg': 'image/jpeg'}[path.rsplit('.', 1)[1]]:
                        bad.append(f'{path} is served as {kind}')
            except OSError as e:
                bad.append(f'{path}: {e}')
    return bad


if __name__ == '__main__':
    text = README.read_text(encoding='utf-8')
    asked = sys.argv[1] if len(sys.argv) > 1 else ''
    if not asked.startswith('--'):
        commit = git('rev-parse', '--verify', f'{asked}^{{commit}}').stdout.strip() if asked else git('log', '-1', '--format=%H', '--', 'docs/gifs').stdout.strip()
        if not commit:
            raise SystemExit('No such commit.' if asked else 'docs/gifs has never been committed.')
        text = LINK.sub(lambda m: f'{RAW}{commit}/{m[2]}', text)
        README.write_text(text, encoding='utf-8')
        print(f'{len(LINK.findall(text))} pictures from {commit}')
    bad = problems(text, asked == '--online')
    if bad:
        raise SystemExit('\n'.join(bad))
    print('pictures: all right')
