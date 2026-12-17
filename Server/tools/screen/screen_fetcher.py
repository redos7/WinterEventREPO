#!/usr/bin/env python3
"""The stage screen's fetcher (2.19): streams the host's YouTube and VK Video videos to the hall's screen, in short segments.

The world (screen_video.rs) lists what it needs in <screen-dir>/requests.json: every queued video's id, and for the
one on the screen the segment its playhead is at. This process says what it has made in <screen-dir>/status.json
(rewritten at least every two seconds: its `alive` is how the world knows the fetcher is there): for each video its
facts and which segments exist. For each video:

  1. yt-dlp reads the facts (live streams, premieres, age-restricted, private and members-only videos and anything
     longer than --max-minutes are refused with a reason the host's console puts in words) and picks the picture
     (720p or less, H.264 or VP9) and the sound;
  2. two yt-dlp downloads (picture, sound; no cookies, no account, no user configuration) write the source files
     into the cache at full speed, kept for seeks;
  3. ffmpeg reads them while they are still coming (piped from here) and makes 2-second segments as it goes:
     the picture as WebM VP8 (decoded in software by Unity on every platform, Wine included), at most 1280x720 and
     30 fps, a key frame at every segment's start; the sound as Opus (48 kHz stereo, 20 ms packets), which this
     process cuts into the same 2-second segments (.opk: a small header, then the packets; the client decodes them
     with the game's own Opus decoder, one stream across segments, so the sound has no seams);
  4. a segment is published (<cache>/public/<id>-<profile>/v00012.webm and a00012.opk) once both halves are there,
     never rewritten; the world is told, and the playhead may run up to it.

A video starts within seconds: the first segments exist long before the download ends. A seek beyond what is made
starts the encoder again at the seek point (from the cached source). One encoder runs at a time, at low priority:
the video on the screen first, then the start of the next queued ones. The cache keeps at most --cache-gb; the
least recently wanted videos that no room needs go first.

Only the id from requests.json is used (an 11-character YouTube id, vk<owner>_<video> in digits, plex<10 digits>),
checked again here; the address yt-dlp gets is built here from it, and every program runs from an absolute path with
an argument list, never through a shell.

VK Video (2.30): yt-dlp runs with its VK extractor only (a VK page that hands over to another site is refused, so a
link never makes this process fetch anything but VK and VK's own media hosts), without cookies or an account, so
only videos anybody may watch play; it goes out directly (--yt-dlp-proxy is YouTube's; VK has --vk-proxy; with --vk-dns doh
the fetcher resolves VK's names itself and reaches an address-only proxy such as Cloudflare WARP's, see VkRelay). VK gives
the picture and the sound together: one download feeds both halves of the encoder. HLS and DASH are written as they
come (the encoder starts at once); a plain MP4 is encoded only once it is whole (its index may be at its end). --serve serves public/ over HTTP (the stand; in production the
edge's nginx caches it, see the 2.19 notes).
"""
import argparse, http.server, json, os, random, re, shutil, signal, struct, subprocess, sys, threading, time
from pathlib import Path
from plex_library import PlexLibrary

VK_ID = r'vk-?[1-9][0-9]{0,14}_[1-9][0-9]{0,14}'
IDS = r'(?:[A-Za-z0-9_-]{11}|plex[0-9]{10}|%s)' % VK_ID
ID = re.compile(r'^%s\Z' % IDS)  # \Z: no newline after it either
PROFILE = 'v1'  # in every segment folder's name: a new encoding gets new folders, and nothing stale is served
SEG = 2.0
RATE, PACKET = 48000, 960  # Opus at 48 kHz, 20 ms packets
PREFETCH = 4  # segments made ahead of time for queued videos
SERVED = re.compile(r'^/screen/(%s-[a-z0-9]{1,16})/([va]\d{5}\.(?:webm|opk))$' % IDS)
ERRORS = {'live', 'upcoming', 'age_restricted', 'private', 'members_only', 'unavailable', 'too_long', 'download_failed', 'convert_failed', 'no_space', 'timeout', 'failed', 'no_formats', 'geo_blocked', 'plex_unavailable', 'plex_unsupported', 'login_required', 'unreachable'}
# yt-dlp's words for the refusals the host should read as such.
REFUSALS = [
    (re.compile(r'private video', re.I), 'private'),
    (re.compile(r'sign in to confirm your age|age[- ]restricted|inappropriate for some users', re.I), 'age_restricted'),
    (re.compile(r'members[- ]only|join this channel|available to this channel.s members', re.I), 'members_only'),
    (re.compile(r'live event will begin|premieres in|premiere will begin', re.I), 'upcoming'),
    (re.compile(r'not (?:made )?available in your country|blocked it in your country', re.I), 'geo_blocked'),
    (re.compile(r'video unavailable|has been removed|this video is unavailable|account associated with this video has been terminated', re.I), 'unavailable'),
]
# VK's words (yt-dlp's VK extractor, English pages): checked before the shared ones above.
VK_REFUSALS = [
    (re.compile(r'only available for registered users|login required|log ?in to|sign in|account credentials|--cookies', re.I), 'login_required'),
    (re.compile(r'access denied|private|restricted by (?:its|the) (?:owner|privacy)|hidden by', re.I), 'private'),
    (re.compile(r'not available in your (?:region|country)', re.I), 'geo_blocked'),
    (re.compile(r'does not exist|has been deleted|was deleted|been removed|removed from public access|no longer available|temporarily unavailable|not found|unsupported url|no suitable extractor', re.I), 'unavailable'),
    (re.compile(r'unable to download|timed out|connection (?:refused|reset)|name or service not known|nodename nor servname|ssl|network is unreachable|no route to host|proxy', re.I), 'unreachable'),
]


def is_vk(vid):
    return vid.startswith('vk')


def source_url(vid):
    """The address yt-dlp gets, built from the checked id only."""
    if is_vk(vid):
        owner, video = vid[2:].split('_')
        return 'https://vk.com/video%d_%d' % (int(owner), int(video))
    return 'https://www.youtube.com/watch?v=' + vid


def vk_proxy_url(a):
    """What yt-dlp gets as --proxy for VK: --vk-proxy as given, or with --vk-dns doh the fetcher's own relay (below)."""
    if getattr(a, 'vk_dns', None) == 'doh':
        with RELAY_LOCK:
            relay = getattr(a, '_vk_relay', None)
            if relay is None:
                relay = a._vk_relay = VkRelay(getattr(a, 'vk_proxy', None))
        return relay.url
    return getattr(a, 'vk_proxy', None)


def yt_dlp_args(a, vid):
    """Per source: YouTube through --yt-dlp-proxy (if any); VK with its extractor only, through --vk-proxy (if any)."""
    if is_vk(vid):
        proxy = vk_proxy_url(a)
        return ['--use-extractors', 'vk', '--fixup', 'never', '--hls-use-mpegts'] + (['--proxy', proxy] if proxy else [])
    return proxy_args(a)


# ---- VK through a proxy that cannot resolve names (2.30, the server: Cloudflare WARP's local proxy).
# WARP's SOCKS port only works with addresses (socks5h is dropped), and the home DNS answers vk.com with a block page.
# With --vk-dns doh the fetcher runs a tiny SOCKS5 relay on 127.0.0.1 (a random port and a random login made per
# process, so no other program can use it). yt-dlp talks socks5h to it for every request it makes (pages, API,
# manifests, media hosts: one --proxy covers them all); the relay takes VK's own names only, resolves them with
# DNS-over-HTTPS at 1.1.1.1 (asked through the upstream proxy, so the local DNS is never used) and dials the upstream
# proxy with the address. TLS stays end to end between yt-dlp and VK, so SNI, Host and the certificate check are the
# real name's. Anything else is refused: other names, address literals, ports other than 443/80, private answers.
VK_HOSTS = ('vk.com', 'vk.ru', 'vkvideo.ru', 'vk.me', 'vkontakte.ru', 'userapi.com', 'vkuser.net', 'vkuservideo.net',
            'vkuseraudio.net', 'vkuserlive.net', 'vk-cdn.net', 'vk-portal.net', 'okcdn.ru', 'mycdn.me')
DOH = ('1.1.1.1', '1.0.0.1')
RELAY_LOCK = threading.Lock()
HOSTNAME = re.compile(r'^(?=.{1,253}\Z)(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}\Z')


def vk_host(name):
    """True for VK's own names (the domains above and their subdomains), nothing else."""
    name = name.lower().rstrip('.') if isinstance(name, str) else ''
    return bool(HOSTNAME.match(name)) and any(name == d or name.endswith('.' + d) for d in VK_HOSTS)


def doh_answer(body, name):
    """A DoH JSON answer -> ([public IPv4 addresses], ttl). Raises OSError when there is no usable address."""
    import ipaddress
    try:
        data = json.loads(body)
    except ValueError:
        raise OSError('dns: not a DoH answer for ' + name)
    if not isinstance(data, dict) or data.get('Status') != 0:
        raise OSError('dns: %s not found (status %s)' % (name, data.get('Status') if isinstance(data, dict) else '?'))
    ips, ttl = [], 3600
    for r in data.get('Answer') or []:
        if not isinstance(r, dict) or r.get('type') != 1:
            continue  # CNAMEs: the A records that follow them are what counts
        try:
            ip = ipaddress.IPv4Address(str(r.get('data')))
        except ValueError:
            continue
        if ip.is_global:  # never a loopback/private/link-local answer: the relay must not reach into this machine's networks
            ips.append(str(ip))
            ttl = min(ttl, int(r.get('TTL') or 0) if str(r.get('TTL', '')).isdigit() else 60)
    if not ips:
        raise OSError('dns: no public address for ' + name)
    return ips, max(60, ttl)


def socks_connect(proxy, host, port, timeout=20):
    """A TCP connection to host (an IPv4 address) through a socks5:// proxy, or direct when proxy is None."""
    import socket, urllib.parse
    if not proxy:
        return socket.create_connection((host, port), timeout=timeout)
    u = urllib.parse.urlsplit(proxy)
    if u.scheme != 'socks5' or not u.hostname or not u.port:
        raise OSError('vk relay: the upstream must be socks5://host:port')
    s = socket.create_connection((u.hostname, u.port), timeout=timeout)
    try:
        def take(n):
            b = b''
            while len(b) < n:
                c = s.recv(n - len(b))
                if not c:
                    raise OSError('proxy closed the connection')
                b += c
            return b
        user, pw = urllib.parse.unquote(u.username or ''), urllib.parse.unquote(u.password or '')
        s.sendall(b'\x05\x01' + (b'\x02' if user else b'\x00'))
        if take(2) != b'\x05' + (b'\x02' if user else b'\x00'):
            raise OSError('proxy refused the login method')
        if user:
            s.sendall(b'\x01' + bytes([len(user)]) + user.encode() + bytes([len(pw)]) + pw.encode())
            if take(2)[1] != 0:
                raise OSError('proxy refused the login')
        s.sendall(b'\x05\x01\x00\x01' + socket.inet_aton(host) + struct.pack('>H', port))
        head = take(4)
        if head[1] != 0:
            raise OSError('proxy could not reach %s:%d (socks reply %d)' % (host, port, head[1]))
        take({1: 4, 4: 16}.get(head[3], 0) + 2 if head[3] != 3 else take(1)[0] + 2)
        s.settimeout(None)
        return s
    except BaseException:
        s.close()
        raise


class VkRelay:
    def __init__(self, upstream, resolver=None):
        import secrets, socket
        self.upstream = upstream
        self.resolver = resolver or self.doh
        self.cache = {}  # name -> (ips, until)
        self.user, self.password = secrets.token_hex(8), secrets.token_hex(16)
        self.server = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self.server.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        self.server.bind(('127.0.0.1', 0))
        self.server.listen(64)
        self.url = 'socks5h://%s:%s@127.0.0.1:%d' % (self.user, self.password, self.server.getsockname()[1])
        threading.Thread(target=self.accept, daemon=True).start()
        log('vk relay: names over DoH (%s), out through %s' % (DOH[0], upstream or 'direct'))

    def doh(self, name):
        import ssl
        last = None
        for server in DOH:
            try:
                s = ssl.create_default_context().wrap_socket(socks_connect(self.upstream, server, 443), server_hostname=server)
                with s:
                    s.settimeout(15)
                    s.sendall(('GET /dns-query?name=%s&type=A HTTP/1.1\r\nHost: %s\r\nAccept: application/dns-json\r\nConnection: close\r\n\r\n' % (name, server)).encode())
                    raw = b''
                    while len(raw) < 1 << 16:
                        c = s.recv(1 << 14)
                        if not c:
                            break
                        raw += c
                head, _, body = raw.partition(b'\r\n\r\n')
                if not head.startswith(b'HTTP/1.1 200'):
                    raise OSError('dns: %s answered %r' % (server, head[:40]))
                if b'chunked' in head.lower():
                    out, rest = b'', body
                    while rest:
                        size, _, rest = rest.partition(b'\r\n')
                        n = int(size.split(b';')[0] or b'0', 16)
                        if not n:
                            break
                        out, rest = out + rest[:n], rest[n + 2:]
                    body = out
                return doh_answer(body.decode('utf-8', 'replace'), name)
            except (OSError, ValueError) as e:
                last = e
        raise OSError(str(last))

    def resolve(self, name):
        hit = self.cache.get(name)
        if hit and hit[1] > time.time():
            return hit[0]
        ips, ttl = self.resolver(name)
        self.cache[name] = (ips, time.time() + ttl)
        return ips

    def accept(self):
        while True:
            try:
                c, _ = self.server.accept()
            except OSError:
                return
            threading.Thread(target=self.handle, args=(c,), daemon=True).start()

    def handle(self, c):
        import hmac
        up = None
        try:
            c.settimeout(30)
            def take(n):
                b = b''
                while len(b) < n:
                    x = c.recv(n - len(b))
                    if not x:
                        raise OSError('closed')
                    b += x
                return b
            ver, n = take(2)
            if ver != 5 or 2 not in take(n):
                c.sendall(b'\x05\xff')
                return
            c.sendall(b'\x05\x02')
            take(1)
            user = take(take(1)[0])
            pw = take(take(1)[0])
            if not (hmac.compare_digest(user, self.user.encode()) & hmac.compare_digest(pw, self.password.encode())):
                c.sendall(b'\x01\x01')
                return
            c.sendall(b'\x01\x00')
            ver, cmd, _, atyp = take(4)
            if atyp != 3:  # names only: an address would skip the allowlist
                take({1: 4, 4: 16}.get(atyp, 0) + 2)
                c.sendall(b'\x05\x08\x00\x01' + bytes(6))
                return
            name = take(take(1)[0]).decode('ascii', 'replace').lower().rstrip('.')
            port = struct.unpack('>H', take(2))[0]
            if cmd != 1 or port not in (443, 80) or not vk_host(name):
                log('vk relay: refused', name[:80], port)
                c.sendall(b'\x05\x02\x00\x01' + bytes(6))
                return
            try:
                ips = self.resolve(name)
            except OSError as e:
                log('vk relay: cannot resolve', name, '-', str(e)[:120])
                c.sendall(b'\x05\x04\x00\x01' + bytes(6))
                return
            for ip in ips[:3]:
                try:
                    up = socks_connect(self.upstream, ip, port)
                    break
                except OSError as e:
                    log('vk relay:', name, ip, '-', str(e)[:120])
            if up is None:
                c.sendall(b'\x05\x04\x00\x01' + bytes(6))
                return
            c.sendall(b'\x05\x00\x00\x01' + bytes(6))
            c.settimeout(None)
            t = threading.Thread(target=self.pipe, args=(up, c), daemon=True)
            t.start()
            self.pipe(c, up)
            t.join(60)
        except (OSError, ValueError):
            pass
        finally:
            for s in (c, up):
                if s is not None:
                    try:
                        s.close()
                    except OSError:
                        pass

    @staticmethod
    def pipe(src, dst):
        import socket
        try:
            while True:
                b = src.recv(1 << 16)
                if not b:
                    break
                dst.sendall(b)
        except OSError:
            pass
        try:
            dst.shutdown(socket.SHUT_WR)
        except OSError:
            pass


def vk_pick(formats, height_cap=720):
    """VK's formats -> (picture, sound, streamable). Separate DASH/HTTPS picture+sound first (the YouTube way), then a
    combined HLS stream (one download for both halves), then a combined plain MP4 (encoded once it is whole)."""
    def tall(f):
        h = f.get('height') or 0
        return 0 < h <= height_cap
    def none(c):
        return c == 'none'
    streams = [f for f in formats if f.get('format_id') and f.get('protocol') in ('https', 'http_dash_segments', 'm3u8_native')]
    pictures = [f for f in streams if not none(f.get('vcodec')) and f.get('vcodec') and none(f.get('acodec')) and tall(f)
                and str(f.get('vcodec')).startswith(('avc1', 'vp09', 'vp9', 'hvc1', 'hev1', 'av01'))]
    sounds = [f for f in streams if none(f.get('vcodec')) and f.get('acodec') and not none(f.get('acodec'))]
    if pictures and sounds:
        picture = max(pictures, key=lambda f: (f.get('height') or 0, (f.get('fps') or 30) <= 31, str(f.get('vcodec')).startswith('avc1'), f.get('tbr') or 0))
        sound = max(sounds, key=lambda f: (f.get('acodec') == 'opus', f.get('abr') or f.get('tbr') or 0))
        return picture, sound, True
    both = [f for f in streams if not none(f.get('vcodec')) and not none(f.get('acodec')) and tall(f)]
    for protocol, streamable in (('m3u8_native', True), ('https', False)):
        found = [f for f in both if f.get('protocol') == protocol]
        if found:
            f = max(found, key=lambda f: (f.get('height') or 0, f.get('tbr') or 0))
            return f, f, streamable
    raise Refused('no_formats')


ENV = {'PATH': '/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin', 'HOME': os.environ.get('HOME', '/tmp'), 'LANG': 'en_US.UTF-8'}


def log(*words):
    print(time.strftime('%H:%M:%S'), *words, file=sys.stderr, flush=True)


def write_json(path, value):
    temp = path.with_name(path.name + '.%d.tmp' % os.getpid())
    with open(temp, 'w') as f:
        json.dump(value, f, separators=(',', ':'))
    os.replace(temp, path)


def clean_title(text):
    text = ''.join(' ' if ord(c) < 32 or 127 <= ord(c) < 160 else c for c in str(text or ''))
    return ' '.join(text.split())[:100]


def nice_fps(fps):
    """A whole frame rate of 30 or less, so that two seconds are a whole number of frames (key frames on the grid)."""
    try:
        fps = float(fps or 30)
    except (TypeError, ValueError):
        fps = 30.
    if fps > 31:
        fps /= 2
    return max(10, min(30, int(round(fps))))


def ranges(indices):
    out = []
    for k in sorted(indices):
        if out and out[-1][1] == k:
            out[-1][1] = k + 1
        else:
            out.append([k, k + 1])
    return out


NICE = 5


def proxy_args(a):
    # --yt-dlp-proxy: YouTube refuses data-centre addresses; a rented server sends yt-dlp out through home instead.
    return ['--proxy', a.yt_dlp_proxy] if getattr(a, 'yt_dlp_proxy', None) else []


def spawn(argv, **kw):
    return subprocess.Popen(['/usr/bin/nice', '-n', str(NICE)] + argv, env=ENV, start_new_session=True, **kw)


def kill(p):
    if p is not None and p.poll() is None:
        try:
            os.killpg(p.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass


class Refused(Exception):
    def __init__(self, reason, detail=''):
        super().__init__(reason)
        self.reason = reason if reason in ERRORS else 'failed'
        self.detail = detail


class Video:
    def __init__(self, vid):
        self.id = vid
        self.key = vid + '-' + PROFILE
        self.state = 'resolving'
        self.error = ''
        self.title = ''
        self.duration = 0.
        self.fps = 30
        self.seg = SEG  # seconds a segment: a whole number of frames (another source may cut longer ones)
        self.formats = None  # (video format id, audio format id)
        self.have = set()
        self.used = time.time()
        self.download = None
        self.failures = 0
        self.ended = False  # an encoder reached the end: `duration` is what it made
        self.streamable = True  # False: a source that is encoded only once it is whole (VK's plain MP4)


class Download:
    """The picture and the sound, each from its own yt-dlp, into the cache at full speed."""
    def __init__(self, fetcher, video):
        self.dir = fetcher.cache / 'src' / video.id
        self.dir.mkdir(parents=True, exist_ok=True)
        self.files = [self.dir / 'v.src', self.dir / 'a.src']
        if video.formats == ('plex', 'plex'):
            # A local NAS path, or an http URL of the file on Plex (kept a string: Path() would fold its '//').
            src = video.plex_file if str(video.plex_file).startswith('http') else Path(video.plex_file)
            self.files = [src, src]
            self.processes = [None, None]
            self.complete, self.failed = True, False
            return
        done = self.dir / 'complete'
        self.processes = [None, None]
        self.failed = False
        if video.formats[0] == video.formats[1] and video.formats[0] not in ('local', 'plex'):
            self.files = [self.files[0], self.files[0]]
        if done.exists() and all(f.exists() for f in self.files):
            self.complete = True
            return
        self.complete = False
        for f in self.files:
            f.unlink(missing_ok=True)
        if video.formats == ('local', 'local'):
            # A test source (--local): already whole.
            for f, ext in zip(self.files, ('v', 'a')):
                shutil.copyfile(Path(fetcher.a.local) / ('%s.%s' % (video.id, ext)), f)
            done.write_text('ok')
            self.complete = True
            return
        url = source_url(video.id)  # built from the checked id only
        pairs = list(zip(video.formats, self.files))
        if video.formats[0] == video.formats[1]:
            # Picture and sound in one stream (VK): one download, read twice.
            self.files = [self.files[0], self.files[0]]
            pairs = pairs[:1]
        self.processes = [spawn([fetcher.a.yt_dlp, '--ignore-config'] + yt_dlp_args(fetcher.a, video.id) + ['--no-playlist', '--no-warnings', '--no-part', '--no-mtime', '--no-progress',
                                 '--socket-timeout', '20', '--retries', '5', '--max-filesize', '3G', '-f', fmt, '-o', str(f), '--', url],
                                stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
                          for fmt, f in pairs]
        if len(self.processes) == 1:
            self.processes = self.processes * 2
        threading.Thread(target=self.watch, args=(done, video.id), daemon=True).start()

    def watch(self, done, vid):
        codes = []
        for p in dict.fromkeys(self.processes):  # one download read twice is waited for once
            tail = p.stderr.read()[-400:].decode('utf-8', 'replace')
            codes.append(p.wait())
            if codes[-1] != 0:
                log(vid, 'download failed:', tail.replace('\n', ' | ')[-200:])
        if all(c == 0 for c in codes) and all(f.exists() and f.stat().st_size > 0 for f in self.files):
            done.write_text('ok')
            self.complete = True
        else:
            self.failed = True

    def running(self, i):
        p = self.processes[i]
        return p is not None and p.poll() is None

    def stop(self):
        for p in self.processes:
            kill(p)


class Run:
    """One ffmpeg from segment k0 on: picture segments by its segment muxer, sound as Ogg Opus on its output, cut here."""
    def __init__(self, fetcher, video, k0, limit=None):
        self.f, self.v, self.k0, self.limit = fetcher, video, k0, limit
        self.next = k0  # the next segment this run will publish
        self.serial = random.getrandbits(31)
        self.tmp = fetcher.cache / 'tmp' / ('%s-%d' % (video.key, self.serial))
        self.tmp.mkdir(parents=True, exist_ok=True)
        self.out = fetcher.cache / 'public' / video.key
        self.out.mkdir(parents=True, exist_ok=True)
        self.done_v, self.done_a = set(), set()
        self.stopped = False
        self.ended = None  # the return code once it is over
        self.started = time.time()
        self.first = None  # seconds to its first published segment
        dl = video.download
        pipes = k0 == 0 and not dl.complete
        self.seg = seg = video.seg
        # The run's first sample; a segment's sound is the packets from its edge to the next one's (whole 20 ms
        # packets: where seg*RATE is not a multiple of them, each segment starts at the packet nearest its time).
        self.s0 = round(k0 * seg * RATE)
        start = k0 * seg
        a = fetcher.a
        argv = [a.ffmpeg, '-nostdin', '-hide_banner', '-v', 'error']
        fds = []
        sound_skip = []
        if pipes:
            # From the start while the download is still coming: the growing files through pipes (ffmpeg would
            # otherwise look for the end of a file that is not there yet).
            for i in range(2):
                r, w = os.pipe()
                fds.append((r, w))
                argv += ['-i', 'pipe:%d' % r]
        else:
            # (No -ss at 0: ffmpeg 9 seeking an AAC source to 0 drops its first 21 ms, measured: the sound runs early.)
            # The sound is seeked a second early and cut exactly on its output: an input seek of a sound lands up to
            # a frame late (measured on the sync source: -ss 6 put every click 16 ms early and lost the first one).
            v_src, a_src = dl.files
            plex_in = getattr(video, 'plex_in', [])
            argv += (['-ss', '%.3f' % start] if start > 0 else []) + getattr(video, 'plex_hw', []) + plex_in + ['-i', str(v_src)]
            pre = max(0., start - 1.)
            argv += (['-ss', '%.3f' % pre] if pre > 0 else []) + plex_in + ['-i', str(a_src)]
            sound_skip = ['-ss', '%.3f' % (start - pre)] if start > 0 else []
        until = ['-t', '%.3f' % (limit * seg)] if limit else []
        gop = 'expr:gte(t,n_forced*%g)' % seg
        argv += until + ['-map', '0:v:0', '-an', '-sn', '-dn', '-map_metadata', '-1',
                 '-vf', (getattr(video, "plex_filter", None) or "scale=w='min(1280,iw)':h='min(720,ih)':force_original_aspect_ratio=decrease:force_divisible_by=2,fps=%d,format=yuv420p" % video.fps),
                 '-c:v', 'libvpx', '-deadline', 'realtime', '-cpu-used', str(a.cpu_used), '-threads', str(a.threads),
                 '-b:v', '%dk' % a.video_kbps, '-maxrate', '%dk' % int(a.video_kbps * 1.4), '-bufsize', '%dk' % int(a.video_kbps * 2),
                 '-force_key_frames', gop, '-auto-alt-ref', '0', '-lag-in-frames', '0',
                 '-f', 'segment', '-segment_format', 'webm', '-segment_time', '%g' % seg, '-segment_start_number', str(k0), '-reset_timestamps', '1',
                 '-segment_list', str(self.tmp / 'list.csv'), '-segment_list_type', 'csv', str(self.tmp / 'v%05d.webm'),
                 ] + sound_skip + until + ['-map', ('1:%d' % video.plex_audio) if getattr(video, 'plex_audio', None) is not None else '1:a:0', '-vn', '-sn', '-dn', '-map_metadata', '-1', '-af', 'aresample=%d' % RATE, '-ac', '2', '-ar', str(RATE),
                 '-c:a', 'libopus', '-b:a', '%dk' % a.audio_kbps, '-frame_duration', '20', '-application', 'audio', '-f', 'ogg', 'pipe:1']
        self.p = spawn(argv, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=open(self.tmp / 'ffmpeg.log', 'wb'), pass_fds=[r for r, _ in fds])
        for i, (r, w) in enumerate(fds):
            os.close(r)
            threading.Thread(target=self.pump, args=(i, w), daemon=True).start()
        self.cutter = threading.Thread(target=self.sound, daemon=True)
        self.cutter.start()
        threading.Thread(target=self.pictures, daemon=True).start()
        log(video.id, 'encoder from segment', k0, '(pipes)' if pipes else '(cache)', 'limit %d' % limit if limit else '')

    def pump(self, i, w):
        """Feed ffmpeg a source file as yt-dlp writes it; the end when the download has ended and all is read."""
        dl, path = self.v.download, self.v.download.files[i]
        try:
            with os.fdopen(w, 'wb') as out:
                while path.exists() is False and not self.stopped:
                    time.sleep(0.05)
                with open(path, 'rb') as src:
                    while not self.stopped:
                        block = src.read(1 << 18)
                        if block:
                            out.write(block)
                            continue
                        if not dl.running(i):
                            block = src.read()
                            if block:
                                out.write(block)
                            break
                        time.sleep(0.05)
        except (BrokenPipeError, OSError):
            pass

    def sound(self):
        """Ogg Opus from ffmpeg, cut at the segments' edges (Run.edge), each segment written as an .opk."""
        stream, preskip, packets, k = self.p.stdout, None, [], self.k0
        pending = b''
        headers = 0
        try:
            while True:
                head = stream.read(27)
                if len(head) < 27 or head[:4] != b'OggS':
                    break
                lacing = stream.read(head[26])
                body = stream.read(sum(lacing))
                at = 0
                for n in lacing:
                    pending += body[at:at + n]
                    at += n
                    if n < 255:
                        if headers < 2:
                            if headers == 0 and pending[:8] == b'OpusHead':
                                preskip = struct.unpack_from('<H', pending, 10)[0]
                            headers += 1
                        else:
                            packets.append(pending)
                            if len(packets) == self.edge(k + 1) - self.edge(k):
                                self.write_sound(k, packets, preskip)
                                packets, k = [], k + 1
                        pending = b''
            # The last, shorter segment only when the encoder reached the end (a stopped one's would be cut short).
            if packets and self.p.wait() == 0 and not self.stopped:
                self.write_sound(k, packets, preskip)
        except Exception as e:  # a broken stream ends the run; the scheduler starts another
            log(self.v.id, 'sound cut failed:', type(e).__name__, str(e)[:120])

    def edge(self, k):
        """The run's packet that segment k's sound starts with."""
        return round((k * self.seg * RATE - self.s0) / PACKET)

    def write_sound(self, k, packets, preskip):
        if self.limit and k >= self.k0 + self.limit:
            return
        start = self.s0 + self.edge(k) * PACKET - (preskip or 0)  # the first sample of the first packet, in the video's samples
        body = struct.pack('<4sIIqqIHHI', b'RSO1', k, self.serial, start, self.s0, RATE, 2, PACKET, len(packets))
        body += b''.join(struct.pack('<H', len(p)) + p for p in packets)
        self.publish('a%05d.opk' % k, body=body)
        self.done_a.add(k)
        self.f.made(self, k)

    def pictures(self):
        """The segment muxer's list says when a picture segment is whole."""
        listed, seen = self.tmp / 'list.csv', 0
        while True:
            over = self.p.poll() is not None
            try:
                lines = listed.read_text().splitlines()
            except FileNotFoundError:
                lines = []
            for line in lines[seen:]:
                name = line.split(',')[0]
                m = re.match(r'^v(\d{5})\.webm$', name)
                if m:
                    k = int(m.group(1))
                    if not self.limit or k < self.k0 + self.limit:
                        self.publish(name, source=self.tmp / name)
                        self.done_v.add(k)
                        self.f.made(self, k)
            seen = len(lines)
            if over:
                break
            time.sleep(0.1)
        self.ended = self.p.wait()
        self.cutter.join(10)
        self.f.run_over(self)

    def publish(self, name, body=None, source=None):
        target = self.out / name
        if target.exists():
            if source:
                source.unlink(missing_ok=True)
            return
        if source:
            os.chmod(source, 0o644)
            os.replace(source, target)
        else:
            temp = self.tmp / (name + '.tmp')
            temp.write_bytes(body)
            os.chmod(temp, 0o644)
            os.replace(temp, target)

    def stop(self):
        self.stopped = True
        kill(self.p)


class Fetcher:
    def __init__(self, a):
        self.a = a
        self.plex = PlexLibrary(getattr(a, "plex_env", None), getattr(a, "plex_read_files", False), getattr(a, "plex_sections", None))
        self.screen = Path(a.screen_dir)
        self.cache = Path(a.cache)
        for d in (self.screen, self.cache / 'public', self.cache / 'tmp', self.cache / 'src'):
            d.mkdir(parents=True, exist_ok=True)
        os.chmod(self.screen, 0o700)
        shutil.rmtree(self.cache / 'tmp', ignore_errors=True)
        (self.cache / 'tmp').mkdir()
        self.videos = {}  # id -> Video
        self.wanted = []  # [(id, screen, from)]
        self.lock = threading.RLock()
        self.run = None
        self.resolving = set()
        self.stop = threading.Event()
        self.changed = True
        self.last_written = 0.
        self.times = {}  # id -> when it went on the screen, for the log's time to first segments
        self.streamable = {}  # id -> False for a source encoded only once it is whole

    # ---- the world's side
    def read_requests(self):
        try:
            data = json.loads((self.screen / 'requests.json').read_text())
            wanted = []
            for w in data.get('videos', [])[:200]:
                vid = w.get('id') if isinstance(w, dict) else None
                if isinstance(vid, str) and ID.match(vid):
                    k = w.get('from')
                    wanted.append((vid, w.get('screen') is True, k if isinstance(k, int) and 0 <= k < 100000 else None))
        except FileNotFoundError:
            wanted = []
        except Exception as e:
            log('requests.json unreadable:', type(e).__name__)
            return
        with self.lock:
            if wanted != self.wanted:
                log('wanted:', ' '.join('%s%s' % (v, '@%s' % k if s else '') for v, s, k in wanted) or '-')
                for vid, screen, _ in wanted:
                    if screen and not any(v == vid and s for v, s, _ in self.wanted):
                        self.times[vid] = time.time()
                self.wanted = wanted
                self.changed = True
            now = time.time()
            for vid, _, _ in wanted:
                if vid not in self.videos:
                    self.videos[vid] = Video(vid)
                    self.load_made(self.videos[vid])
                self.videos[vid].used = now

    def load_made(self, v):
        folder = self.cache / 'public' / v.key
        if folder.is_dir():
            names = {p.name for p in folder.iterdir()}
            v.have = {int(n[1:6]) for n in names if n.startswith('v') and n.endswith('.webm') and 'a%s.opk' % n[1:6] in names}

    def write_status(self, force=False):
        now = time.time()
        with self.lock:
            if not force and not self.changed and now - self.last_written < 2:
                return
            videos = {}
            for vid, _, _ in self.wanted:
                v = self.videos.get(vid)
                if not v:
                    continue
                entry = {'state': v.state, 'title': v.title}
                if v.state == 'error':
                    entry['error'] = v.error
                elif v.state == 'ready':
                    entry.update(duration=v.duration, key=v.key, seg=v.seg, have=ranges(v.have)[:64])
                videos[vid] = entry
            body = {'films': self.plex.catalog(), 'schema': 2, 'alive': now, 'base': self.a.base_url, 'videos': videos, 'sources': ['youtube', 'vk']}
            self.changed = False
            self.last_written = now
        write_json(self.screen / 'status.json', body)

    # ---- facts
    def resolve(self, v):
        try:
            if v.id in self.plex.catalog():
                try:
                    v.plex_file, duration, v.plex_audio = self.plex.source(v.id)
                except ValueError as e:
                    raise Refused('plex_unsupported' if 'Dolby Vision' in str(e) else 'plex_unavailable')
                v.plex_hw, v.plex_filter = self.plex.video_options(v.id)
                v.plex_in = self.plex.input_options()
                facts = (clean_title(self.plex.catalog()[v.id]), duration, 24, ('plex', 'plex'))
            else:
                facts = self.facts(v.id)
            with self.lock:
                v.title, v.duration, v.fps, v.formats = facts
                v.streamable = self.streamable.pop(v.id, True)
                v.state = 'ready'
                self.changed = True
            log(v.id, 'facts: %r, %.0f s, formats %s, %d fps' % (v.title, v.duration, '+'.join(v.formats), v.fps))
        except Refused as r:
            log(v.id, 'refused:', r.reason, r.detail.replace('\n', ' | ')[-200:])
            with self.lock:
                v.state, v.error = 'error', r.reason
                self.changed = True
        except Exception as e:
            log(v.id, 'facts failed:', type(e).__name__, str(e)[:200])
            with self.lock:
                v.state, v.error = 'error', 'failed'
                self.changed = True
        finally:
            with self.lock:
                self.resolving.discard(v.id)

    def facts(self, vid):
        if self.a.local and (Path(self.a.local) / (vid + '.json')).is_file():
            # A test source: <local>/<id>.json (title, duration, fps), <id>.v and <id>.a.
            facts = json.loads((Path(self.a.local) / (vid + '.json')).read_text())
            return clean_title(facts['title']), float(facts['duration']), nice_fps(facts.get('fps')), ('local', 'local')
        url = source_url(vid)  # built from the checked id only
        p = spawn([self.a.yt_dlp, '--ignore-config'] + yt_dlp_args(self.a, vid) + ['--no-playlist', '--no-warnings', '--socket-timeout', '20', '-J', '--', url],
                  stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        try:
            out, err = p.communicate(timeout=90)
        except subprocess.TimeoutExpired:
            kill(p)
            raise Refused('timeout')
        text = err.decode('utf-8', 'replace')
        if p.returncode != 0:
            for pattern, reason in (VK_REFUSALS if is_vk(vid) else []) + REFUSALS:
                if pattern.search(text):
                    raise Refused(reason, text[-300:])
            raise Refused('unavailable' if 'ERROR' in text else 'download_failed', text[-300:])
        info = json.loads(out)
        return self.judge(vid, info)

    def judge(self, vid, info):
        """yt-dlp's facts of a video -> (title, duration, fps, (picture, sound)), or Refused."""
        title = clean_title(info.get('title'))
        if is_vk(vid) and ((info.get('extractor_key') or 'VK') != 'VK' or info.get('_type') in ('url', 'url_transparent', 'playlist')):
            raise Refused('unavailable', 'not a VK video: %s' % info.get('extractor_key'))
        live = info.get('live_status')
        if info.get('is_live') or live in ('is_live', 'post_live'):
            raise Refused('live')
        if live == 'is_upcoming':
            raise Refused('upcoming')
        if (info.get('age_limit') or 0) >= 18:
            raise Refused('age_restricted')
        availability = info.get('availability')
        if availability == 'private':
            raise Refused('private')
        if availability in ('premium_only', 'subscriber_only', 'needs_auth'):
            raise Refused('members_only')
        duration = float(info.get('duration') or 0)
        if duration <= 0:
            raise Refused('unavailable')
        if duration > self.a.max_minutes * 60:
            raise Refused('too_long')
        if is_vk(vid):
            picture, sound, streamable = vk_pick(info.get('formats') or [])
            self.streamable[vid] = streamable
            return title, duration, nice_fps(picture.get('fps')), (str(picture['format_id']), str(sound['format_id']))
        formats = [f for f in info.get('formats') or [] if f.get('protocol') == 'https' and f.get('format_id') and not str(f['format_id']).endswith('-drc')]
        pictures = [f for f in formats if f.get('vcodec') not in (None, 'none') and f.get('acodec') in (None, 'none')
                    and 0 < (f.get('height') or 0) <= 720 and str(f.get('vcodec', '')).startswith(('avc1', 'vp09', 'vp9'))]
        sounds = [f for f in formats if f.get('acodec') not in (None, 'none') and f.get('vcodec') in (None, 'none')]
        if not pictures or not sounds:
            raise Refused('no_formats')
        # The tallest picture up to 720 lines; at a height, 30 fps over 60 (half the decoding), H.264 over VP9.
        picture = max(pictures, key=lambda f: (f.get('height') or 0, (f.get('fps') or 30) <= 31, str(f.get('vcodec')).startswith('avc1'), f.get('tbr') or 0))
        sound = max(sounds, key=lambda f: (f.get('acodec') == 'opus', f.get('abr') or f.get('tbr') or 0))
        return title, duration, nice_fps(picture.get('fps')), (str(picture['format_id']), str(sound['format_id']))

    # ---- what the encoder tells
    def made(self, run, k):
        with self.lock:
            v = run.v
            if k in run.done_v and k in run.done_a and k not in v.have:
                v.have.add(k)
                self.changed = True
                if run.first is None:
                    run.first = time.time() - run.started
                    since = time.time() - self.times.get(v.id, run.started)
                    log(v.id, 'first segment %d after %.1f s of encoding (%.1f s since it went on the screen)' % (k, run.first, since))
                if k >= run.next:
                    run.next = k + 1

    def run_over(self, run):
        with self.lock:
            v = run.v
            made = sorted(run.done_v & run.done_a)
            took = time.time() - run.started
            span = (made[-1] - made[0] + 1) * v.seg if made else 0
            log(v.id, 'encoder from %d over (code %s): %d segments in %.1f s (%.1fx real time)%s' % (run.k0, run.ended, len(made), took, span / max(took, .1), ' stopped' if run.stopped else ''))
            if run.ended == 0 and not run.stopped and not run.limit:
                # It reached the end: what it made is the video's length, and a half without the other is filled.
                last_v, last_a = max(run.done_v, default=-1), max(run.done_a, default=-1)
                for k in sorted(run.done_v - run.done_a):
                    run.write_sound(k, [], 0)
                end = max(last_v, 0)
                if last_v >= 0:
                    v.duration = min(v.duration, (end + 1) * v.seg) if v.duration else (end + 1) * v.seg
                    v.have = {k for k in v.have if k <= end}
                    v.ended = True
                    self.changed = True
                del last_a
            elif run.ended not in (0, None) and not run.stopped:
                v.failures += 1
                try:
                    tail = (run.tmp / 'ffmpeg.log').read_text(errors='replace')[-300:].replace('\n', ' | ')
                except OSError:
                    tail = ''
                log(v.id, 'encoder failed:', tail[-200:])
                if v.failures >= 4:
                    v.state, v.error = 'error', 'convert_failed'
                    self.changed = True
            if run.limit and v.download and not v.download.complete:
                v.download.stop()  # only its start was wanted ahead of time
                v.download = None
            if self.run is run:
                self.run = None
        shutil.rmtree(run.tmp, ignore_errors=True)

    # ---- the plan, four times a second
    def segments(self, v):
        return int((v.duration + v.seg - 1e-6) // v.seg) if v.duration > 0 else 0

    def frontier(self, v, start):
        n = self.segments(v)
        k = start
        while k < n and k in v.have:
            k += 1
        return k if k < n else None

    def plan(self):
        with self.lock:
            for vid, _, _ in self.wanted:
                v = self.videos[vid]
                if v.state == 'resolving' and vid not in self.resolving and len(self.resolving) < 2:
                    self.resolving.add(vid)
                    threading.Thread(target=self.resolve, args=(v,), daemon=True).start()
            wanted = {vid for vid, _, _ in self.wanted}
            # Downloads of videos nobody wants any more stop; their files stay in the cache for a while.
            for v in self.videos.values():
                if v.id not in wanted and v.download and not v.download.complete:
                    v.download.stop()
                    v.download = None
            run = self.run
            if run and run.v.id not in wanted:
                run.stop()
                return
            screen = next(((self.videos[vid], k or 0) for vid, s, k in self.wanted if s and self.videos[vid].state == 'ready'), None)
            if screen:
                v, start = screen
                self.ensure_download(v)
                if v.download is None:
                    return
                frontier = self.frontier(v, start)
                if run and run.v is not v:
                    if run.limit or frontier is not None:
                        run.stop()  # the screen's video first
                    return
                if frontier is None:
                    if run and frontier is None and all(k in v.have for k in range(run.next, min(run.next + 6, self.segments(v)))):
                        run.stop()  # all made from here to the end
                    return
                if run:
                    # Keep it while it will reach the frontier soon; otherwise start again where the playhead needs it.
                    if run.next <= frontier and frontier - run.next <= 5:
                        return
                    if run.next > frontier:  # a hole behind the encoder (made from elsewhere): fill it later
                        if frontier >= start + 6:
                            return
                    run.stop()
                    return
                if not v.streamable and not v.download.complete:
                    if v.download.failed:
                        v.state, v.error = 'error', 'download_failed'
                        self.changed = True
                    return  # a plain MP4: encoded once it is whole
                if frontier > 0 and not v.download.complete:
                    if v.download.failed:
                        v.state, v.error = 'error', 'download_failed'
                        self.changed = True
                    return  # a seek into what is not downloaded yet: from the cache once it is all there
                if v.failures >= 4:
                    return
                limit = None
                if v.formats == ('plex', 'plex'):
                    # Refill in batches once less than 30 s remains; never encode past the 60 s horizon.
                    if frontier >= start + 15:
                        return
                    limit = max(1, min(30, start + 30 - frontier))
                self.run = Run(self, v, frontier, limit=limit)
                return
            if run:
                return
            # Nothing on the screen needs the encoder: make the start of the queued videos ahead of time.
            for vid, _, _ in self.wanted:
                v = self.videos[vid]
                if v.state != 'ready' or v.failures >= 4:
                    continue
                n = min(PREFETCH, self.segments(v))
                if all(k in v.have for k in range(n)):
                    continue
                self.ensure_download(v)
                if v.download and not v.download.failed and (v.streamable or v.download.complete):
                    self.run = Run(self, v, 0, limit=n)
                    return
                if v.download and not v.streamable and not v.download.complete:
                    continue  # still coming whole: the next one meanwhile
                return

    def ensure_download(self, v):
        if v.download is None or v.download.failed and v.failures < 4:
            if v.download is not None:
                v.failures += 1
            if self.free() < self.a.min_free_gb:
                v.state, v.error = 'error', 'no_space'
                self.changed = True
                return
            v.download = Download(self, v)

    def free(self):
        return shutil.disk_usage(str(self.cache)).free / (1 << 30)

    # ---- the cache
    def trim(self):
        """Keep the cache under its cap: the least recently wanted videos no room needs go first."""
        def size(path):
            return sum(f.stat().st_size for f in path.rglob('*') if f.is_file()) if path.exists() else 0
        with self.lock:
            wanted = {vid for vid, _, _ in self.wanted}
            busy = {self.run.v.id} if self.run else set()
        known = {}
        for folder in (self.cache / 'public').iterdir():
            match = re.match(r'^(%s)-[a-z0-9]{1,16}$' % IDS, folder.name)
            if folder.is_dir() and match:
                known.setdefault(match.group(1), []).append(folder)
        for folder in (self.cache / 'src').iterdir():
            if folder.is_dir() and ID.match(folder.name):
                known.setdefault(folder.name, []).append(folder)
        sizes = {vid: sum(size(f) for f in folders) for vid, folders in known.items()}
        total, cap = sum(sizes.values()), self.a.cache_gb * (1 << 30)
        def last(vid):
            v = self.videos.get(vid)
            return v.used if v else min((f.stat().st_mtime for f in known[vid]), default=0)
        for vid in sorted(known, key=last):
            if total <= cap and self.free() >= self.a.min_free_gb:
                break
            if vid in wanted or vid in busy:
                continue
            for folder in known[vid]:
                shutil.rmtree(folder, ignore_errors=True)
            total -= sizes[vid]
            with self.lock:
                self.videos.pop(vid, None)
            log(vid, 'evicted from the cache (%.0f MB)' % (sizes[vid] / 1e6))

    def serve(self, where):
        host, port = where.rsplit(':', 1)
        public = self.cache / 'public'
        plex = self.plex
        poster_lock = threading.Lock()

        class Segments(http.server.BaseHTTPRequestHandler):
            protocol_version = 'HTTP/1.1'

            def answer(self, body):
                poster = re.fullmatch(r'/screen/(plex[0-9]{10})-v1/poster.jpg', self.path.split('?')[0])
                if poster:
                    path = public / (poster.group(1) + '-v1') / 'poster.jpg'
                    try:
                        with poster_lock:
                            if not path.exists() or time.time() - path.stat().st_mtime > 86400:
                                data = plex.poster(poster.group(1))
                                path.parent.mkdir(parents=True, exist_ok=True)
                                tmp = path.with_suffix('.tmp'); tmp.write_bytes(data); tmp.replace(path)
                            data = path.read_bytes()
                        self.send_response(200); self.send_header('Content-Type', 'image/jpeg')
                        self.send_header('Content-Length', str(len(data))); self.send_header('Cache-Control', 'public, max-age=3600'); self.end_headers()
                        if body: self.wfile.write(data)
                    except Exception:
                        self.send_response(404); self.send_header('Content-Length', '0'); self.end_headers()
                    return
                m = SERVED.match(self.path.split('?')[0])
                path = public / m.group(1) / m.group(2) if m else None
                try:
                    data = path.read_bytes() if path else None
                except OSError:
                    data = None
                if data is None:
                    self.send_response(404)
                    self.send_header('Content-Length', '0')
                    self.send_header('Cache-Control', 'no-store')
                    self.end_headers()
                    return
                self.send_response(200)
                self.send_header('Content-Type', 'video/webm' if path.suffix == '.webm' else 'application/octet-stream')
                self.send_header('Content-Length', str(len(data)))
                # A segment never changes once it is there.
                self.send_header('Cache-Control', 'public, max-age=86400, immutable')
                self.end_headers()
                if body:
                    self.wfile.write(data)

            def do_GET(self):
                self.answer(True)

            def do_HEAD(self):
                self.answer(False)

            def log_message(self, *args):
                pass
        server = http.server.ThreadingHTTPServer((host, int(port)), Segments)
        server.daemon_threads = True
        threading.Thread(target=server.serve_forever, daemon=True).start()
        log('serving', public, 'on', where)

    def main(self):
        log('screen fetcher: screen dir', self.screen, 'cache', self.cache, 'base', self.a.base_url, 'cap %g GB' % self.a.cache_gb, 'max %d min' % self.a.max_minutes)
        signal.signal(signal.SIGTERM, lambda *_: self.stop.set())
        signal.signal(signal.SIGINT, lambda *_: self.stop.set())
        if self.a.serve:
            self.serve(self.a.serve)
        trimmed = 0.
        while not self.stop.is_set():
            self.read_requests()
            try:
                self.plan()
            except Exception as e:
                log('plan failed:', type(e).__name__, str(e)[:200])
            try:
                self.write_status()
            except OSError as e:
                log('status.json:', e)
            if time.time() - trimmed > 60:
                trimmed = time.time()
                try:
                    self.trim()
                except OSError as e:
                    log('trim:', e)
            self.stop.wait(0.25)
        with self.lock:
            if self.run:
                self.run.stop()
            for v in self.videos.values():
                if v.download:
                    v.download.stop()
        try:
            self.write_status(force=True)
        except OSError:
            pass


def main():
    p = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    p.add_argument('--config', help='JSON file with any of the options below (keys with underscores)')
    p.add_argument('--screen-dir', help="the world's <state>/screen directory")
    p.add_argument('--cache', help='where the sources and the segments live (public/ is what clients fetch)')
    p.add_argument('--base-url', help='where clients fetch public/ from, ending in /screen/')
    p.add_argument('--serve', help='host:port: serve public/ over HTTP under /screen/')
    p.add_argument('--max-minutes', type=float, default=60)
    p.add_argument('--cache-gb', type=float, default=8)
    p.add_argument('--min-free-gb', type=float, default=10)
    p.add_argument('--threads', type=int, default=4)
    p.add_argument('--cpu-used', type=int, default=8)
    p.add_argument('--video-kbps', type=int, default=1800)
    p.add_argument('--audio-kbps', type=int, default=128)
    p.add_argument('--nice', type=int, default=5, help='how far below normal the downloads and the encoder run')
    p.add_argument('--plex-env', help='server-only env file containing PLEX_TOKEN and optional PLEX_BASE_URL')
    p.add_argument('--local', help='a folder of test sources (<id>.json, <id>.v, <id>.a) used instead of YouTube for those ids')
    p.add_argument('--yt-dlp-proxy', help='proxy URL for YouTube downloads only (e.g. socks5://127.0.0.1:1080)')
    p.add_argument('--vk-proxy', help='proxy URL for VK Video downloads only (default: direct)')
    p.add_argument('--vk-dns', choices=['doh'], help="doh: VK's names are resolved over DNS-over-HTTPS (1.1.1.1) by the fetcher's own local relay and --vk-proxy (socks5://, e.g. Cloudflare WARP's 127.0.0.1:40000) is dialled by address")
    p.add_argument('--plex-read-files', action='store_true', help='read the file path Plex reports (fetcher on the same disks as Plex); default: read films from Plex over HTTP')
    p.add_argument('--plex-sections', type=lambda s: [x for x in s.split(',') if x], help='only these Plex movie library ids (comma-separated; config: a list)')
    def tool(name):
        # Homebrew first (macOS hosts as before), then the usual Linux places.
        return next((d + '/' + name for d in ('/opt/homebrew/bin', '/usr/local/bin', '/usr/bin') if os.access(d + '/' + name, os.X_OK)), '/usr/bin/' + name)
    p.add_argument('--yt-dlp', default=tool('yt-dlp'))
    p.add_argument('--ffmpeg', default=tool('ffmpeg'))
    a = p.parse_args()
    if a.config:
        for k, v in json.loads(Path(a.config).read_text()).items():
            if not hasattr(a, k):
                raise SystemExit('unknown config key: ' + k)
            if getattr(a, k) is None or getattr(a, k) == p.get_default(k):
                setattr(a, k, v)
    for need in ('screen_dir', 'cache', 'base_url'):
        if not getattr(a, need):
            raise SystemExit('--' + need.replace('_', '-') + ' is required')
    if not re.match(r'^https?://[^\s"\'<>\\?#%]+/$', a.base_url):
        raise SystemExit('--base-url must be an http(s) folder ending in /')
    for tool in (a.yt_dlp, a.ffmpeg):
        if not os.path.isabs(tool) or not os.access(tool, os.X_OK):
            raise SystemExit('not an absolute executable: ' + tool)
    if a.vk_dns not in (None, 'doh'):
        raise SystemExit('--vk-dns must be doh')
    if a.vk_dns and a.vk_proxy and not re.match(r'^socks5://(?:[^@/\s]+@)?[^/@\s:]+:[0-9]+/?$', a.vk_proxy):
        raise SystemExit('with --vk-dns doh, --vk-proxy must be socks5://host:port (the relay asks it by address)')
    global NICE
    NICE = max(0, min(19, a.nice))
    Fetcher(a).main()


if __name__ == '__main__':
    main()
