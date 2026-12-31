"""Would Thunderstore take this zip? Its own checks (thunderstore-io/Thunderstore 19c0473b, repository/package_upload.py and validation/), and ours.

  python3 ci/check_thunderstore.py dist/thunderstore/StarlightCabaret-X.Y.Z.zip [--online]

--online also asks Thunderstore whether the dependencies exist and this version is still free, and GitHub for every picture. Nothing is sent up.
"""
import json
import re
import struct
import sys
import urllib.error
import urllib.request
from pathlib import Path
from zipfile import BadZipFile, ZipFile

TEAM = 'redos7'
MOST_MB, MOST_FILES, MOST_TEXT, MOST_ICON = 500, 10_000, 100_000, 6 * 1024 * 1024  # (500 is the default in the code; the site itself says 10 GB)
HOSTS = {'github.com', 'raw.githubusercontent.com', 'creativecommons.org'}  # what the page may link to: never the address of a server


def ask(url):
    try:
        with urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'Mozilla/5.0'}), timeout=30) as r:
            return r.status, r.headers.get('content-type', '').split(';')[0]
    except urllib.error.HTTPError as e:
        return e.code, ''


def check(path, online):
    bad = []
    path = Path(path)
    if not path.name.lower().endswith('.zip'):
        bad.append('not a .zip')
    if path.stat().st_size > MOST_MB * 1024 * 1024:
        bad.append(f'{path.stat().st_size / 1e6:.0f} MB is more than {MOST_MB} MiB: check the limit on the site before uploading')
    try:
        z = ZipFile(path)
        if z.testzip():
            return bad + ['the zip is damaged']
    except BadZipFile:
        return bad + ['not a readable zip']
    names = [i.filename for i in z.infolist()]
    if len(names) > MOST_FILES:
        bad.append(f'{len(names)} files, at most {MOST_FILES}')
    if len({n.lower() for n in names}) != len(names):
        bad.append('two files of the same name')
    if any(re.search(r'^(\.\.|/|\\)|/\.\.|//|\./|\\\.\.|\\\\|\.\\|/\\|\\/', n) for n in names):
        bad.append('a file with an unsafe path')
    if not any(i.header_offset == 0 for i in z.infolist()):
        bad.append('something stands before the zip in the file')
    for need in ('manifest.json', 'icon.png', 'README.md'):
        if need not in names:
            bad.append(f'{need} is missing at the root')
    if bad:
        return bad
    icon = z.read('icon.png')
    if icon[:8] != b'\x89PNG\r\n\x1a\n' or struct.unpack('>II', icon[16:24]) != (256, 256) or len(icon) > MOST_ICON:
        bad.append('icon.png must be a PNG of 256 x 256')
    texts = {}
    for name in ('README.md', 'CHANGELOG.md'):
        if name in names:
            raw = z.read(name)
            try:
                texts[name] = raw.decode('utf-8')
            except UnicodeDecodeError:
                bad.append(f'{name} is not UTF-8')
                continue
            if raw.startswith(b'\xef\xbb\xbf'):
                bad.append(f'{name} begins with a byte order mark')
            if len(texts[name]) > MOST_TEXT:
                bad.append(f'{name}: {len(texts[name])} characters, at most {MOST_TEXT}')
    m = json.loads(z.read('manifest.json').decode('utf-8'))
    if not re.fullmatch(r'[a-zA-Z0-9]([a-zA-Z0-9_]*[a-zA-Z0-9])?', m['name']) or len(m['name']) > 128:
        bad.append('manifest: name')
    if not re.fullmatch(r'(0|[1-9]\d*)(\.(0|[1-9]\d*)){2}', m['version_number']) or len(m['version_number']) > 16:
        bad.append('manifest: version_number')
    if len(m['description']) > 250 or len(m['website_url']) > 1024 or not re.match(r'https?://|$', m['website_url']):
        bad.append('manifest: description (250) or website_url')
    if len(m['dependencies']) > 1000 or not all(re.fullmatch(r'\w+-\w+-\d+\.\d+\.\d+', d) for d in m['dependencies']):
        bad.append('manifest: dependencies')
    # ours
    if any(n.lower().endswith('starlightcabaret.server.json') for n in names):
        bad.append("THIS IS THE SITE'S ZIP: it carries the server's address (plugins/StarlightCabaret.server.json). Take the one from dist/thunderstore")
    if 'plugins/StarlightCabaret.dll' not in names:
        bad.append('plugins/StarlightCabaret.dll is missing')
    if f'## {m["version_number"]}' not in texts.get('CHANGELOG.md', ''):
        bad.append(f'the changelog says nothing of {m["version_number"]}')
    links = re.findall(r'https?://([^/\s)]+)([^\s)]*)', texts.get('README.md', ''))
    if {h for h, _ in links} - HOSTS:
        bad.append(f'README links to other places: {sorted({h for h, _ in links} - HOSTS)}')
    if 'GIFS_COMMIT' in texts.get('README.md', ''):
        bad.append('the commit of the pictures is not set (python3 ci/readme_gifs.py)')
    elif online:
        for h, p in links:
            code, kind = ask(f'https://{h}{p}')
            if code != 200 or h.startswith('raw.') and not kind.startswith('image/'):
                bad.append(f'https://{h}{p}: {code} {kind}')
    if online:
        for d in m['dependencies']:
            team, name, version = d.rsplit('-', 2)
            if ask(f'https://thunderstore.io/api/experimental/package/{team}/{name}/{version}/')[0] != 200:
                bad.append(f'Thunderstore does not know {d}')
        if ask(f'https://thunderstore.io/api/experimental/package/{TEAM}/{m["name"]}/{m["version_number"]}/')[0] != 404:
            bad.append(f'{TEAM}-{m["name"]}-{m["version_number"]} exists already: a version can be uploaded only once')
    print(f'{path.name}: {path.stat().st_size / 1e6:.0f} MB, {len(names)} files, {m["name"]} {m["version_number"]}; ' + ', '.join(f'{k} {len(v)} characters' for k, v in texts.items()))
    return bad


if __name__ == '__main__':
    files = [a for a in sys.argv[1:] if not a.startswith('--')]
    if len(files) != 1:
        raise SystemExit(__doc__)
    found = check(files[0], '--online' in sys.argv)
    print('\n'.join('NO: ' + b for b in found) or 'YES: Thunderstore would take it')
    raise SystemExit(bool(found))
