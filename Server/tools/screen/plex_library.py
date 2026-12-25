"""Server-only Plex access: the HOSTER'S OWN Plex. Credentials and file paths never enter the room snapshot.

Configuration (film side only; the game server has none of it):
  PLEX_TOKEN, PLEX_BASE_URL (default http://localhost:32400): secrets, from the process environment (e.g. a root-only
      systemd EnvironmentFile) or from the env file named by screen.json "plex_env". No Plex configured = no Plex films;
      YouTube and the rest of the server work as before.
  screen.json "plex_read_files": false (default) = ffmpeg reads each film from Plex over HTTP (works wherever Plex is);
      true = read the file path Plex reports, for a fetcher on the same disks as Plex.
  screen.json "plex_sections": [ids] = only these movie libraries (default: every movie library).
"""
import json
import os
import sys
import threading
import time
import unicodedata
import urllib.request
from pathlib import Path

class PlexLibrary:
    def __init__(self, env_file, read_files=False, sections=None):
        self.env_file = env_file
        self.read_files = bool(read_files)
        self.sections = {str(x) for x in sections} if sections else None
        self.titles = {}
        self.sources = {}
        self.lock = threading.Lock()
        if self.configured():
            threading.Thread(target=self.refresh, daemon=True).start()

    def configured(self):
        try:
            return bool(self.env().get('PLEX_TOKEN'))
        except OSError:
            return False

    def env(self):
        env = {k: os.environ[k] for k in ('PLEX_TOKEN', 'PLEX_BASE_URL', 'PLEX_STREAM_FILES') if os.environ.get(k)}
        if not self.env_file:
            return env
        for line in Path(self.env_file).read_text().splitlines():
            if '=' in line and not line.lstrip().startswith('#'):
                k, v = line.split('=', 1)
                env[k.strip()] = v.strip().strip('\"\'')
        return env

    def remote(self):
        # Default: ffmpeg reads the film's original file from Plex over HTTP (seekable by Range), so the fetcher needs no
        # access to Plex's disks. plex_read_files (same machine/disks as Plex) reads the reported path; an env file's
        # PLEX_STREAM_FILES=1 forces HTTP either way (older deployments).
        return self.env().get('PLEX_STREAM_FILES') == '1' or not self.read_files

    def input_options(self):
        """ffmpeg options before each -i of a Plex source (none when the file is local)."""
        if not self.remote():
            return []
        return ['-headers', 'X-Plex-Token: ' + self.env()['PLEX_TOKEN'] + '\r\n', '-reconnect', '1', '-reconnect_delay_max', '5']

    def request(self, path, binary=False):
        env = self.env()
        base = env.get('PLEX_BASE_URL', 'http://localhost:32400').rstrip('/')
        req = urllib.request.Request(base + path, headers={'X-Plex-Token': env['PLEX_TOKEN'], 'Accept': 'application/json'})
        with urllib.request.urlopen(req, timeout=20) as response:
            return response.read(2_000_001) if binary else json.load(response)['MediaContainer']

    def refresh(self):
        while True:
            try:
                titles = {}
                for section in self.request('/library/sections').get('Directory', []):
                    if section.get('type') != 'movie':
                        continue
                    key = str(section['key'])
                    if not key.isdigit() or (self.sections is not None and key not in self.sections):
                        continue
                    for film in self.request('/library/sections/' + key + '/all').get('Metadata', []):
                        rk = str(film.get('ratingKey', ''))
                        if rk.isdigit() and len(rk) <= 10:
                            titles['plex' + rk.zfill(10)] = str(film.get('title', 'Фильм')) + (' (' + str(film['year']) + ')' if film.get('year') else '') + (' · 4K' if film.get('Media') and all(self.over(m) for m in film['Media']) else '')
                with self.lock:
                    self.titles = titles
            except Exception:
                pass  # Missing NAS/Plex must not stop YouTube or expose credentials in exception URLs.
            time.sleep(60)

    @staticmethod
    def over(media):
        """Above 1080p: 58-84 Mbit/s to fetch and ten bits to turn into eight; the hall shows 720 lines anyway."""
        return int(media.get('width') or 0) > 1920 or int(media.get('height') or 0) > 1088

    def catalog(self):
        with self.lock:
            return dict(self.titles)

    def poster(self, vid):
        if vid not in self.catalog():
            raise ValueError('unknown film')
        key = str(int(vid[4:]))
        data = self.request('/photo/:/transcode?width=120&height=180&minSize=1&upscale=0&url=%2Flibrary%2Fmetadata%2F' + key + '%2Fthumb', binary=True)
        if len(data) > 2_000_000 or not data.startswith(b'\xff\xd8'):
            raise ValueError('invalid poster')
        return data

    def source(self, vid):
        if vid not in self.catalog():
            raise ValueError('unknown film')
        md = self.request('/library/metadata/' + str(int(vid[4:])) )['Metadata'][0]
        # (Of several copies of a film the first one not above 1080p.)
        part = next((m for m in md['Media'] if not self.over(m)), md['Media'][0])['Part'][0]
        if self.remote():
            key = str(part.get('key', ''))
            if not key.startswith('/library/parts/'):
                raise ValueError('film unavailable on NAS')
            path = self.env().get('PLEX_BASE_URL', 'http://localhost:32400').rstrip('/') + key
        else:
            path = Path(part['file'])
        if not isinstance(path, str) and not path.is_file():
            for form in ('NFD', 'NFC'):
                other = Path(unicodedata.normalize(form, str(path)))
                if other.is_file():
                    path = other
                    break
        if not isinstance(path, str) and not path.is_file():
            raise ValueError('film unavailable on NAS')
        streams = part.get('Stream', [])
        audio = next((s for s in streams if s.get('streamType') == 2 and s.get('selected')), None)
        if audio is None:
            audio = next((s for s in streams if s.get('streamType') == 2), None)
        video = next((s for s in streams if s.get('streamType') == 1), {})
        # DV profile 5 needs a different color conversion; other HDR uses the validated VideoToolbox path.
        if video.get('DOVIProfile') == 5:
            raise ValueError('Dolby Vision profile 5 is not supported')
        self.sources[vid] = video
        return str(path), float(md['duration']) / 1000, int(audio['index']) if audio else None

    def video_options(self, vid):
        v = self.sources.get(vid, {})
        width, height = int(v.get('width', 1920)), int(v.get('height', 1080))
        hdr = v.get('colorTrc') in ('smpte2084', 'arib-std-b67')
        if not hdr and width <= 1920:
            return [], None
        scale = min(1280 / width, 720 / height)
        w, h = max(2, int(width * scale) // 2 * 2), max(2, int(height * scale) // 2 * 2)
        tone = ':color_primaries=bt709:color_transfer=bt709:color_matrix=bt709' if hdr else ''
        if sys.platform != 'darwin':
            # No VideoToolbox off macOS: decode, tone-map (zimg) and scale in software.
            if hdr:
                # Shrink FIRST: the colours of a 4K picture are nine times the work, on one thread (8 cores: 0.7x real time, now 1.25x).
                return [], f'zscale=w={w}:h={h}:f=spline36,zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p,fps=24'
            return [], f'scale={w}:{h},format=yuv420p,fps=24'
        fmt = 'p010le' if int(v.get('bitDepth', 8)) > 8 else 'nv12'
        return ['-hwaccel', 'videotoolbox', '-hwaccel_output_format', 'videotoolbox_vld'], f'scale_vt=w={w}:h={h}{tone},hwdownload,format={fmt},format=yuv420p,fps=24'
